using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.Expression;

public partial class ExpressionGenerator
{
    // ============================================================
    // Присваивание в контексте выражения: результат (новое значение)
    // остаётся в targetReg. Покрывает все lvalue-формы и compound-op.
    // ============================================================
    internal static ArrayAccessNode? GetArrayAccessTarget(AssignmentNode assign)
        => assign.LValue as ArrayAccessNode
           ?? (assign.IndexExpr != null
               ? new ArrayAccessNode(assign.Name ?? "", assign.IndexExpr)
               : null);

    internal void CheckConstTarget(AssignmentNode assign)
    {
        // arr[i] = ...
        if (GetArrayAccessTarget(assign) is { } arrAcc)
        {
            if (IsArrayAccessElementConst(arrAcc))
                _asm.ErrorReporter.Throw(ErrorCode.CodeGen_AssignmentToConst,
                    DiagnosticData.Of(arrAcc.ArrayName ?? arrAcc.Target?.NameNode ?? ""));
            return;
        }

        // *ptr = ...  (ptr - любое выражение, не только IdentifierNode)
        if (assign.LValue is DereferenceNode deref)
        {
            if (TryGetBasePointerName(deref.Operand) is { } ptrName
                && _varAccessor.IsPointedConst(ptrName))
            {
                _asm.ErrorReporter.Throw(ErrorCode.CodeGen_AssignmentToConst, DiagnosticData.Of(ptrName));
            }
            return;
        }

        // obj.f = ...
        if (assign.LValue is MemberAccessNode member)
        {
            var (_, field, _) = ResolveMemberAccessType(member);
            if (field.IsArray)
                _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                    DiagnosticData.Of($"assignment to array field '{member.FieldName}'"));
            if (field.IsConst)
                _asm.ErrorReporter.Throw(ErrorCode.CodeGen_AssignmentToConst, DiagnosticData.Of(member.FieldName));
            return;
        }

        // x = ...
        if (!string.IsNullOrEmpty(assign.Name) && _varAccessor.IsConst(assign.Name))
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_AssignmentToConst, DiagnosticData.Of(assign.Name));
    }

    /// <summary>
    /// Ищет идентификатор-указатель в основании выражения:
    /// bp, (bp + k), (k + bp), (bp - k), (T*)bp + k, (T*)&x -> x, **pp (для проверки const).
    /// </summary>
    private static string? TryGetBasePointerName(ASTNode operand) => operand switch
    {
        IdentifierNode id => id.Name,
        BinaryOpNode bin when bin.Operator == "+" || bin.Operator == "-" =>
            TryGetBasePointerName(bin.Left) ?? TryGetBasePointerName(bin.Right),
        CastNode cast => TryGetBasePointerName(cast.Operand),
        DereferenceNode deref => TryGetBasePointerName(deref.Operand),
        ArrayAccessNode arr => arr.ArrayName ?? (arr.Target != null ? TryGetBasePointerName(arr.Target) : null),
        _ => null,
    };

    private void GenerateAssignmentExpr(AssignmentNode assign, RegType targetReg)
    {
        CheckConstTarget(assign);

        if (assign.CompoundOp != null && assign.CompoundOp != "=")
        {
            GenerateCompoundAssignmentExpr(assign, targetReg);
            return;
        }

        // arr[i] = value / obj.field[i] = value
        if (GetArrayAccessTarget(assign) is { } arrAcc)
        {
            GenerateExpression(assign.Value, targetReg);
            int slot = SaveRegToStack(targetReg);
            if (targetReg != Regs.Scratch0) _asm.EmitMov(Regs.Scratch0, targetReg);
            StoreR0ToArrayAccess(arrAcc);
            RestoreRegFromStack(slot, targetReg);

            OpCodeSize size = GetArrayAccessElemSize(arrAcc);
            _asm.EmitCastToType(targetReg, size, IsArrayAccessElemSigned(arrAcc));
            return;
        }

        // *ptr = value
        if (assign.LValue is DereferenceNode deref)
        {
            GenerateExpression(assign.Value, targetReg);
            int slot = SaveRegToStack(targetReg);
            GenerateExpression(deref.Operand, Regs.Scratch0);

            OpCodeSize size = GetPointedSize(deref.Operand);
            bool signed = IsPointedSigned(deref.Operand);

            RestoreRegFromStack(slot, Regs.Scratch1);
            _asm.EmitCastToType(Regs.Scratch1, size, signed);
            _asm.EmitStoreInd(Regs.Scratch1, Regs.Scratch0, size);
            if (targetReg != Regs.Scratch1) _asm.EmitMov(targetReg, Regs.Scratch1);
            return;
        }

        // obj.field = value
        if (assign.LValue is MemberAccessNode member)
        {
            GenerateExpression(assign.Value, targetReg);
            int slot = SaveRegToStack(targetReg);
            GenerateMemberAddress(member, Regs.Scratch0);

            var (_, field, _) = ResolveMemberAccessType(member);
            OpCodeSize size = CodeGenUtils.GetSizeForType(field.ValueType, _asm.ErrorReporter);
            bool signed = CodeGenUtils.IsSignedType(field.ValueType);

            RestoreRegFromStack(slot, Regs.Scratch1);
            _asm.EmitCastToType(Regs.Scratch1, size, signed);
            _asm.EmitStoreInd(Regs.Scratch1, Regs.Scratch0, size);
            if (targetReg != Regs.Scratch1) _asm.EmitMov(targetReg, Regs.Scratch1);
            return;
        }

        // x = value
        GenerateSimpleAssignment(assign.Name, assign.Value, targetReg);
    }

    /// <summary>
    /// Присваивание простому идентификатору: <c>x = value</c>.
    ///
    /// ИНВАРИАНТ: после возврата <paramref name="targetReg"/> содержит
    /// каноническое значение типа приёмника (см. комментарий
    /// "register уже канонический" в <see cref="VariableAccessor.LoadToRegister"/>).
    ///
    /// Для register-allocated приёмника значение генерируется СРАЗУ
    /// в home-регистр и CAST-ится ДО копирования в targetReg. Раньше
    /// <c>StoreFromRegister(..., alreadyCanonical: true)</c> копировал
    /// «сырое» 64-битное значение в home-регистр, а последующий CAST
    /// чинил только targetReg — home-регистр оставался неканоническим,
    /// и следующий <c>LoadToRegister(x)</c> возвращал мусор в старших битах.
    /// </summary>
    private void GenerateSimpleAssignment(string name, ASTNode value, RegType targetReg)
    {
        // === Register-allocated приёмник: home-регистр ===
        if (_funcCtx.VarMap.TryGetValue(name, out var vloc) && vloc.IsRegister)
        {
            RegType homeReg = vloc.Register;

            OpCodeSize size = vloc.IsPointer ? OpCodeSize.S64 : vloc.TypeSize;
            bool signed = !vloc.IsPointer && vloc.IsSigned;

            if (homeReg == targetReg)
            {
                // Совпадает: одна точка CAST — и home-регистр, и targetReg
                // обновляются одной инструкцией.
                GenerateExpression(value, targetReg);
                if (!IsCanonicalValue(value, vloc))
                    _asm.EmitCastToType(targetReg, size, signed);
                return;
            }

            // Разные: генерируем в homeReg, CAST-им его (инвариант
            // «register всегда канонический»), затем MOV в targetReg.
            GenerateExpression(value, homeReg);
            if (!IsCanonicalValue(value, vloc))
                _asm.EmitCastToType(homeReg, size, signed);
            _asm.EmitMov(targetReg, homeReg);
            return;
        }

        // === Стек / глобал ===
        // STORE.* физически усекает значение при записи в память,
        // поэтому отдельная канонизация home-регистра не нужна
        // (его и нет). CAST-им только targetReg — он содержит
        // результат выражения для вызывающего кода.
        OpCodeSize dstSize = OpCodeSize.S64;
        bool dstSigned = false;

        if (_funcCtx.VarMap.TryGetValue(name, out var loc))
        {
            if (!loc.IsPointer) { dstSize = loc.TypeSize; dstSigned = loc.IsSigned; }
        }
        else if (_globalMem.Contains(name))
        {
            var g = _globalMem.GetInfo(name)!.Value;
            if (!g.IsPointer)
            {
                dstSize = CodeGenUtils.GetSizeForType(g.Type, _asm.ErrorReporter);
                dstSigned = g.IsSigned;
            }
        }

        GenerateExpression(value, targetReg);
        _varAccessor.StoreFromRegister(name, targetReg, alreadyCanonical: false);
        _asm.EmitCastToType(targetReg, dstSize, dstSigned);
    }

    // ------------------------------------------------------------
    // Compound: arr[i] op= rv, *p op= rv, obj.f op= rv, x op= rv
    // ------------------------------------------------------------
    private void GenerateCompoundAssignmentExpr(AssignmentNode assign, RegType targetReg)
    {
        string baseOp = assign.CompoundOp!.TrimEnd('=');

        if (GetArrayAccessTarget(assign) is { } arrAcc)
        {
            OpCodeSize size = GetArrayAccessElemSize(arrAcc);
            bool signed = IsArrayAccessElemSigned(arrAcc);
            GenerateCompoundIndirectExpr(
                reg => ComputeArrayAccessAddress(arrAcc, reg),
                size, signed, baseOp, assign.Value, targetReg,
                GetArrayAccessElemStepBytes(arrAcc));
            return;
        }

        if (assign.LValue is DereferenceNode deref)
        {
            OpCodeSize size = GetPointedSize(deref.Operand);
            bool signed = IsPointedSigned(deref.Operand);
            GenerateCompoundIndirectExpr(
                reg => GenerateExpression(deref.Operand, reg),
                size, signed, baseOp, assign.Value, targetReg,
                GetLValueStepBytes(deref));
            return;
        }

        if (assign.LValue is MemberAccessNode member)
        {
            var (_, field, _) = ResolveMemberAccessType(member);
            OpCodeSize size = CodeGenUtils.GetSizeForType(field.ValueType, _asm.ErrorReporter);
            bool signed = CodeGenUtils.IsSignedType(field.ValueType);
            GenerateCompoundIndirectExpr(
                reg => GenerateMemberAddress(member, reg),
                size, signed, baseOp, assign.Value, targetReg,
                GetLValueStepBytes(member));
            return;
        }

        GenerateCompoundIdentExpr(assign.Name, baseOp, assign.Value, targetReg);
    }

    /// <summary>
    /// addrReg = computeAddress(); old = [addr]; v = rvalue; [addr] = old op v; targetReg = new.
    /// step != 1 - когда значение LValue само указатель (*pp += 1).
    /// </summary>
    private void GenerateCompoundIndirectExpr(
        Action<RegType> computeAddress, OpCodeSize size, bool isSigned,
        string baseOp, ASTNode rvalue, RegType targetReg, long step)
    {
        RegType addrReg = (targetReg != Regs.Scratch1) ? Regs.Scratch1 : Regs.Scratch2;
        computeAddress(addrReg);
        int addrSlot = SaveRegToStack(addrReg);

        _asm.EmitLoadInd(Regs.Scratch0, addrReg, size);
        _asm.EmitCastToType(Regs.Scratch0, size, isSigned);
        int oldSlot = SaveRegToStack(Regs.Scratch0);

        GenerateExpression(rvalue, Regs.Scratch0);

        if (step > 1 && baseOp is "+" or "-")
            _asm.EmitMultiplyByConstant(Regs.Scratch0, (int)step, Regs.AddrScratch);

        RestoreRegFromStack(oldSlot, Regs.Scratch1);
        EmitBinaryOperation(baseOp, Regs.Scratch1, Regs.Scratch0);
        _asm.EmitCastToType(Regs.Scratch1, size, isSigned);

        RestoreRegFromStack(addrSlot, Regs.Scratch2);
        _asm.EmitStoreInd(Regs.Scratch1, Regs.Scratch2, size);

        if (targetReg != Regs.Scratch1) _asm.EmitMov(targetReg, Regs.Scratch1);
    }

    private void GenerateCompoundIdentExpr(string name, string baseOp, ASTNode rvalue, RegType targetReg)
    {
        OpCodeSize size = OpCodeSize.S64;
        bool signed = false;
        if (_funcCtx.VarMap.TryGetValue(name, out var loc))
        { size = loc.TypeSize; signed = loc.IsSigned; }
        else if (_globalMem.Contains(name))
        {
            var g = _globalMem.GetInfo(name)!.Value;
            if (!g.IsPointer)
            {
                size = CodeGenUtils.GetSizeForType(g.Type, _asm.ErrorReporter);
                signed = g.IsSigned;
            }
        }

        if (_varAccessor.TryGetRegister(name, out RegType xReg))
        {
            RegType temp = (xReg != Regs.Scratch0) ? Regs.Scratch0 : Regs.Scratch1;
            GenerateExpression(rvalue, temp);
            EmitBinaryOperation(baseOp, xReg, temp);
            _asm.EmitCastToType(xReg, size, signed);
            if (targetReg != xReg) _asm.EmitMov(targetReg, xReg);
            return;
        }

        _varAccessor.LoadToRegister(name, targetReg);
        int slot = SaveRegToStack(targetReg);
        GenerateExpression(rvalue, Regs.Scratch0);
        RestoreRegFromStack(slot, Regs.Scratch1);
        EmitBinaryOperation(baseOp, Regs.Scratch1, Regs.Scratch0);
        _asm.EmitCastToType(Regs.Scratch1, size, signed);
        _varAccessor.StoreFromRegister(name, Regs.Scratch1);
        if (targetReg != Regs.Scratch1) _asm.EmitMov(targetReg, Regs.Scratch1);
    }
}
