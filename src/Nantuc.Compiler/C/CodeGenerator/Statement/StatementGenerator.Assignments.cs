using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.Expression;

namespace Nantuc.Compiler.C.CodeGenerator.Statement;

public partial class StatementGenerator
{
    // ============================================================
    // Простые присваивания (lhs = rhs).
    // ============================================================
    private void GenerateAssignment(AssignmentNode assign)
    {
        _exprGen.CheckConstTarget(assign);

        if (assign.CompoundOp != null && assign.CompoundOp != "=")
        {
            GenerateCompoundAssignment(assign);
            return;
        }

        // Порядок важен: сначала специализированные LValue-формы,
        // потом - оптимизации для простого имени.
        if (ExpressionGenerator.GetArrayAccessTarget(assign) is { } arrAcc)
        {
            GenerateArrayAssignment(assign, arrAcc);
            return;
        }
        switch (assign.LValue)
        {
            case DereferenceNode d:
                GenerateDerefAssignment(assign, d); return;
            case MemberAccessNode m:
                GenerateMemberAssignment(assign, m); return;
        }
        if (TryGenerateRegisterFastPath(assign)) return;
        if (TryGenerateRegisterBinaryFastPath(assign)) return;
        if (TryGenerateDeadLeftBinaryFastPath(assign)) return;

        GenerateSimpleAssignment(assign);
    }

    private void GenerateArrayAssignment(AssignmentNode assign, ArrayAccessNode arrAcc)
    {
        _exprGen.GenerateExpression(assign.Value, Regs.Scratch0);          // value -> r0
        _exprGen.StoreR0ToArrayAccess(arrAcc);
    }

    private void GenerateDerefAssignment(AssignmentNode assign, DereferenceNode deref)
    {
        _exprGen.GenerateExpression(assign.Value, Regs.Scratch0);
        int slot = _exprGen.SaveRegToStack(Regs.Scratch0);

        _exprGen.GenerateExpression(deref.Operand, Regs.Scratch0);
        OpCodeSize size = _types.GetPointedSize(deref.Operand);

        _exprGen.RestoreRegFromStack(slot, Regs.Scratch1);
        _asm.EmitStoreInd(Regs.Scratch1, Regs.Scratch0, size);
    }

    private void GenerateMemberAssignment(AssignmentNode assign, MemberAccessNode member)
    {
        _exprGen.GenerateExpression(assign.Value, Regs.Scratch0);
        int slot = _exprGen.SaveRegToStack(Regs.Scratch0);

        _exprGen.GenerateMemberAddress(member, Regs.Scratch0);
        OpCodeSize size = _types.GetFieldSize(member);

        _exprGen.RestoreRegFromStack(slot, Regs.Scratch1);
        _asm.EmitStoreInd(Regs.Scratch1, Regs.Scratch0, size);
    }

    /// <summary>x = <простое значение> где x - в регистре. Пропускаем коалесцированные копии.</summary>
    private bool TryGenerateRegisterFastPath(AssignmentNode assign)
    {
        // Сюда доходят только простые имена: arr[i]/*p/obj.f уже обработаны выше.
        // (Парсер кладёт LValue = IdentifierNode и для простого x = ..., поэтому
        // проверять LValue здесь нельзя - иначе fast-path мёртв.)
        if (!_funcCtx.VarMap.TryGetValue(assign.Name, out var regLoc) || !regLoc.IsRegister) return false;

        // Coalescing: x = y где оба в одном регистре -> ничего не эмитим
        if (_funcCtx.Allocation.ElideCopies.Contains(assign)) return true;

        if (assign.Value is not (NumberNode or IdentifierNode)) return false;
        _exprGen.GenerateExpression(assign.Value, regLoc.Register);
        if (!_exprGen.IsCanonicalValue(assign.Value, regLoc))
            _asm.EmitCastToType(regLoc.Register, regLoc.TypeSize, regLoc.IsSigned);
        return true;
    }
    /// <summary>x = x &lt;op&gt; expr где x - в регистре.</summary>
    private bool TryGenerateRegisterBinaryFastPath(AssignmentNode assign)
    {
        if (!_funcCtx.VarMap.TryGetValue(assign.Name, out var loc) || !loc.IsRegister) return false;

        // Только x = x op expr - читаем x до записи, безопасно
        if (assign.Value is BinaryOpNode binop
            && binop.Left is IdentifierNode id
            && id.Name == assign.Name
            && binop.Operator is ("+" or "-" or "*" or "/"))
        {
            RegType xReg = loc.Register;

            if (binop.Right is NumberNode { Value: 1 })
            {
                if (binop.Operator == "+") _asm.EmitInc(xReg); else _asm.EmitDec(xReg);
                _asm.EmitCastToType(xReg, loc.TypeSize, loc.IsSigned);
                return true;
            }

            RegType temp = (xReg != Regs.Scratch0) ? Regs.Scratch0 : Regs.Scratch1;
            _exprGen.GenerateExpression(binop.Right, temp);
            _exprGen.EmitBinaryOperation(binop.Operator, xReg, temp);
            _asm.EmitCastToType(xReg, loc.TypeSize, loc.IsSigned);
            return true;
        }

        return false;
    }

    /// <summary>
    /// x = a op b, где a - в регистре и умирает после чтения: считаем результат
    /// прямо в домашнем регистре a (он больше не нужен) и одним MOV пишем в x.
    /// Без этого пришлось бы делать MOV a -&gt; r0 и MOV r0 -&gt; x.
    /// </summary>
    private bool TryGenerateDeadLeftBinaryFastPath(AssignmentNode assign)
    {
        if (assign.Value is not BinaryOpNode binop) return false;
        if (binop.Operator is "==" or "!=" or "<" or ">" or "<=" or ">=" or "&&" or "||" or ",") return false;
        if (binop.Left is not IdentifierNode left) return false;
        // Если правый операнд простой, обычный путь и так не делает спилл
        // и читает правый home-регистр напрямую - dead-left путь был бы хуже.
        if (ExpressionGenerator.IsSimpleOperand(binop.Right)) return false;
        if (!_funcCtx.Allocation.DeadAfterUse.Contains(left)) return false;
        if (!_varAccessor.TryGetRegister(left.Name, out var leftReg)) return false;
        if (!_funcCtx.VarMap.TryGetValue(assign.Name, out var dst) || !dst.IsRegister) return false;
        if (dst.Register == leftReg) return false;

        _exprGen.GenerateExpression(binop, leftReg);
        _varAccessor.StoreFromRegister(assign.Name, leftReg);
        return true;
    }
    private void GenerateSimpleAssignment(AssignmentNode assign)
    {
        _exprGen.GenerateExpression(assign.Value, Regs.Scratch0);
        bool canonical = _funcCtx.VarMap.TryGetValue(assign.Name, out var loc)
                         && _exprGen.IsCanonicalValue(assign.Value, loc);
        _varAccessor.StoreFromRegister(assign.Name, Regs.Scratch0, canonical);
    }
}
