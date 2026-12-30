using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.Expression;

namespace Nantuc.Compiler.C.CodeGenerator.Statement;

public partial class StatementGenerator
{
    // ============================================================
    // Compound-присваивания: arr[i] op= rv, *p op= rv, obj.f op= rv, x op= rv.
    // ============================================================
    private void GenerateCompoundAssignment(AssignmentNode assign)
    {
        string baseOp = assign.CompoundOp!.TrimEnd('=');

        if (ExpressionGenerator.GetArrayAccessTarget(assign) is { } arrAcc)
        {
            GenerateCompoundArrayElement(arrAcc, baseOp, assign.Value);
            return;
        }
        if (assign.LValue is DereferenceNode d) { GenerateCompoundDeref(d, baseOp, assign.Value); return; }
        if (assign.LValue is MemberAccessNode m) { GenerateCompoundMember(m, baseOp, assign.Value); return; }
        GenerateCompoundIdent(assign.Name, baseOp, assign.Value);
    }

    private void GenerateCompoundArrayElement(ArrayAccessNode arrAcc, string baseOp, ASTNode rvalue)
    {
        GenerateCompoundIndirect(
            reg => _exprGen.ComputeArrayAccessAddress(arrAcc, reg),
            _exprGen.GetArrayAccessElemSize(arrAcc),
            _exprGen.IsArrayAccessElemSigned(arrAcc),
            baseOp, rvalue,
            _exprGen.GetArrayAccessElemStepBytes(arrAcc));
    }

    private void GenerateCompoundDeref(DereferenceNode deref, string baseOp, ASTNode rvalue)
    {
        var (size, signed) = _types.GetPointed(deref.Operand);
        GenerateCompoundIndirect(
            reg => _exprGen.GenerateExpression(deref.Operand, reg),
            size, signed, baseOp, rvalue,
            _exprGen.GetLValueStepBytes(deref));
    }

    private void GenerateCompoundMember(MemberAccessNode member, string baseOp, ASTNode rvalue)
    {
        var (size, signed) = _types.GetField(member);
        GenerateCompoundIndirect(
            reg => _exprGen.GenerateMemberAddress(member, reg),
            size, signed, baseOp, rvalue,
            _exprGen.GetLValueStepBytes(member));
    }

    private void GenerateCompoundIdent(string name, string baseOp, ASTNode rvalue)
    {
        // Fast path: переменная уже в регистре
        if (_varAccessor.TryGetRegister(name, out RegType xReg))
        {
            RegType temp = (xReg != Regs.Scratch0) ? Regs.Scratch0 : Regs.Scratch1;
            _exprGen.GenerateExpression(rvalue, temp);
            _exprGen.EmitBinaryOperation(baseOp, xReg, temp);
            if (_funcCtx.VarMap.TryGetValue(name, out var loc))
                _asm.EmitCastToType(xReg, loc.TypeSize, loc.IsSigned);
            return;
        }

        // Slow path: через память
        _varAccessor.LoadToRegister(name, Regs.Scratch0);
        int slot = _exprGen.SaveRegToStack(Regs.Scratch0);
        _exprGen.GenerateExpression(rvalue, Regs.Scratch0);
        _exprGen.RestoreRegFromStack(slot, Regs.Scratch1);
        _exprGen.EmitBinaryOperation(baseOp, Regs.Scratch1, Regs.Scratch0);
        _varAccessor.StoreFromRegister(name, Regs.Scratch1);
    }

    /// <summary>
    /// Универсальная compound-операция для *ptr, obj.field, arr[i].
    /// computeAddress должен записать адрес LValue в переданный регистр (≠ r0).
    /// step != 1 нужен, когда значение LValue - указатель (*pp += 1).
    /// </summary>
    private void GenerateCompoundIndirect(
        Action<RegType> computeAddress, OpCodeSize size, bool isSigned,
        string baseOp, ASTNode rvalue, long step)
    {
        computeAddress(Regs.Scratch1);
        int addrSlot = _exprGen.SaveRegToStack(Regs.Scratch1);

        _asm.EmitLoadInd(Regs.Scratch0, Regs.Scratch1, size);
        _asm.EmitCastToType(Regs.Scratch0, size, isSigned);
        int valSlot = _exprGen.SaveRegToStack(Regs.Scratch0);

        _exprGen.GenerateExpression(rvalue, Regs.Scratch0);

        if (step > 1 && baseOp is "+" or "-")
            _asm.EmitMultiplyByConstant(Regs.Scratch0, (int)step, Regs.AddrScratch);

        _exprGen.RestoreRegFromStack(valSlot, Regs.Scratch1);
        _exprGen.EmitBinaryOperation(baseOp, Regs.Scratch1, Regs.Scratch0);
        _asm.EmitCastToType(Regs.Scratch1, size, isSigned);

        _exprGen.RestoreRegFromStack(addrSlot, Regs.Scratch2);
        _asm.EmitStoreInd(Regs.Scratch1, Regs.Scratch2, size);
    }
}
