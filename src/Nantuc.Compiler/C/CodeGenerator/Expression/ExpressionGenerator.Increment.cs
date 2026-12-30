using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.Expression;

public partial class ExpressionGenerator
{
    // ============================================================
    // ++x / x++ / --x / x-- (идентификатор, arr[i], *p, obj.f)
    // ============================================================
    internal void GenerateIncrement(IncrementNode node, RegType targetReg)
    {
        // Проверка константности
        switch (node.Target)
        {
            case IdentifierNode id when _varAccessor.IsConst(id.Name):
                _asm.ErrorReporter.Throw(ErrorCode.CodeGen_IncrementOfConst, DiagnosticData.Of(id.Name));
                break;
            case ArrayAccessNode arr when IsArrayAccessElementConst(arr):
                _asm.ErrorReporter.Throw(ErrorCode.CodeGen_IncrementOfConst,
                    DiagnosticData.Of(arr.ArrayName ?? arr.Target?.NameNode ?? arr.NameNode));
                break;
            case DereferenceNode dr when dr.Operand is IdentifierNode p && _varAccessor.IsPointedConst(p.Name):
                _asm.ErrorReporter.Throw(ErrorCode.CodeGen_IncrementOfConst, DiagnosticData.Of(p.Name));
                break;
            case MemberAccessNode mem:
                var (_, memField, _) = ResolveMemberAccessType(mem);
                if (memField.IsArray)
                    _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                        DiagnosticData.Of($"increment of array field '{mem.FieldName}'"));
                if (memField.IsConst)
                    _asm.ErrorReporter.Throw(ErrorCode.CodeGen_IncrementOfConst, DiagnosticData.Of(mem.FieldName));
                break;
        }

        switch (node.Target)
        {
            case IdentifierNode id: GenerateIncrementIdent(id.Name, node.Delta, node.IsPrefix, targetReg); break;
            case ArrayAccessNode arrAcc: GenerateIncrementArray(arrAcc, node.Delta, node.IsPrefix, targetReg); break;
            case DereferenceNode deref: GenerateIncrementDeref(deref, node.Delta, node.IsPrefix, targetReg); break;
            case MemberAccessNode member: GenerateIncrementMember(member, node.Delta, node.IsPrefix, targetReg); break;
            default:
                _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                    DiagnosticData.Of($"Increment target must be lvalue: {node.Target.NameNode}"));
                break;
        }
    }

    private void GenerateIncrementIdent(string name, int delta, bool isPrefix, RegType targetReg)
    {
        long step = GetIncrementStepBytes(name);

        OpCodeSize typeSize = OpCodeSize.S64;
        bool isSigned = false;
        if (_funcCtx.VarMap.TryGetValue(name, out var loc))
        { typeSize = loc.TypeSize; isSigned = loc.IsSigned; }
        else if (_globalMem.Contains(name))
        {
            var g = _globalMem.GetInfo(name)!.Value;
            if (!g.IsPointer)
            {
                typeSize = CodeGenUtils.GetSizeForType(g.Type, _asm.ErrorReporter);
                isSigned = g.IsSigned;
            }
        }

        // Fast path: переменная живёт в регистре
        if (_varAccessor.TryGetRegister(name, out RegType xReg))
        {
            if (!isPrefix) _asm.EmitMov(targetReg, xReg);
            EmitIncrementStep(xReg, delta, step, avoid1: targetReg);
            _asm.EmitCastToType(xReg, typeSize, isSigned);
            if (isPrefix && targetReg != xReg) _asm.EmitMov(targetReg, xReg);
            return;
        }

        // Slow path: через память
        _varAccessor.LoadToRegister(name, targetReg);
        if (!isPrefix)
        {
            RegType temp = (targetReg != Regs.Scratch0) ? Regs.Scratch0 : Regs.Scratch1;
            _asm.EmitMov(temp, targetReg);
            EmitIncrementStep(temp, delta, step, avoid1: targetReg);
            _varAccessor.StoreFromRegister(name, temp);
        }
        else
        {
            EmitIncrementStep(targetReg, delta, step, avoid1: targetReg);
            _asm.EmitCastToType(targetReg, typeSize, isSigned);
            _varAccessor.StoreFromRegister(name, targetReg);
        }
    }

    private void GenerateIncrementArray(ArrayAccessNode arrAcc, int delta, bool isPrefix, RegType targetReg)
        => GenerateIncrementIndirect(
            reg => ComputeArrayAccessAddress(arrAcc, reg),
            GetArrayAccessElemSize(arrAcc),
            IsArrayAccessElemSigned(arrAcc),
            GetArrayAccessElemStepBytes(arrAcc),
            delta, isPrefix, targetReg);

    private void GenerateIncrementDeref(DereferenceNode deref, int delta, bool isPrefix, RegType targetReg)
        => GenerateIncrementIndirect(
            reg => GenerateExpression(deref.Operand, reg),
            GetPointedSize(deref.Operand),
            IsPointedSigned(deref.Operand),
            GetLValueStepBytes(deref),
            delta, isPrefix, targetReg);

    private void GenerateIncrementMember(MemberAccessNode member, int delta, bool isPrefix, RegType targetReg)
    {
        var (_, field, _) = ResolveMemberAccessType(member);
        GenerateIncrementIndirect(
            reg => GenerateMemberAddress(member, reg),
            CodeGenUtils.GetSizeForType(field.ValueType, _asm.ErrorReporter),
            CodeGenUtils.IsSignedType(field.ValueType),
            GetLValueStepBytes(member),
            delta, isPrefix, targetReg);
    }

    /// <summary>
    /// Универсальный эмиттер ++/-- через адрес:
    /// computeAddress(addrReg); old = [addr]; new = old ± step; [addr] = new; targetReg = old/new.
    /// step != 1 нужен, когда lvalue - сам указатель (*pp, pp[i] для int **pp).
    /// </summary>
    private void GenerateIncrementIndirect(
        Action<RegType> computeAddress, OpCodeSize size, bool isSigned, long step,
        int delta, bool isPrefix, RegType targetReg)
    {
        RegType addrReg = (targetReg != Regs.Scratch2) ? Regs.Scratch2 : Regs.Scratch3;

        computeAddress(addrReg);
        int addrSlot = SaveRegToStack(addrReg);
        _asm.EmitLoadInd(targetReg, addrReg, size);
        _asm.EmitCastToType(targetReg, size, isSigned);

        if (!isPrefix)
        {
            RegType temp = (targetReg != Regs.Scratch0 && addrReg != Regs.Scratch0) ? Regs.Scratch0 : Regs.Scratch1;
            _asm.EmitMov(temp, targetReg);
            EmitIncrementStep(temp, delta, step, avoid1: targetReg);
            _asm.EmitCastToType(temp, size, isSigned);

            RestoreRegFromStack(addrSlot, addrReg);
            _asm.EmitStoreInd(temp, addrReg, size);
        }
        else
        {
            EmitIncrementStep(targetReg, delta, step, avoid1: targetReg);
            _asm.EmitCastToType(targetReg, size, isSigned);
            RestoreRegFromStack(addrSlot, addrReg);
            _asm.EmitStoreInd(targetReg, addrReg, size);
        }
    }

    private void EmitIncrementStep(RegType reg, int delta, long step, RegType avoid1)
    {
        if (step == 1)
        {
            if (delta > 0) _asm.EmitInc(reg); else _asm.EmitDec(reg);
            return;
        }

        RegType scratch =
            reg != Regs.Scratch0 && avoid1 != Regs.Scratch0 ? Regs.Scratch0 :
            reg != Regs.Scratch1 && avoid1 != Regs.Scratch1 ? Regs.Scratch1 : Regs.Scratch2;

        _asm.EmitLdi(scratch, (ulong)step);
        if (delta > 0) _asm.EmitAdd(reg, scratch); else _asm.EmitSub(reg, scratch);
    }

    private long GetIncrementStepBytes(string name)
    {
        if (_funcCtx.VarMap.TryGetValue(name, out var loc))
            return loc.IsPointer && loc.PointedType != null ? GetTypeSizeBytes(loc.PointedType) : 1;

        if (_globalMem.Contains(name))
        {
            var g = _globalMem.GetInfo(name)!.Value;
            if (g.IsPointer && g.PointedType != null) return GetTypeSizeBytes(g.PointedType);
        }
        return 1;
    }
}
