using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;

namespace Nantuc.Compiler.C.CodeGenerator.Expression;

public partial class ExpressionGenerator
{
    // ============================================================
    // Генерация условий (для if/while/for/тернарного оператора)
    // ============================================================
    public void GenerateCondition(ASTNode condition, string? trueLabel, string? falseLabel)
    {
        if (condition is BinaryOpNode logical && (logical.Operator == "&&" || logical.Operator == "||"))
        {
            if (logical.Operator == "&&")
            {
                GenerateCondition(logical.Left, null, falseLabel);
                GenerateCondition(logical.Right, trueLabel, falseLabel);
            }
            else
            {
                GenerateCondition(logical.Left, trueLabel, null);
                GenerateCondition(logical.Right, trueLabel, falseLabel);
            }
            return;
        }

        if (condition is BinaryOpNode binop && CodeGenUtils.IsComparisonOperator(binop.Operator))
        {
            EmitComparisonOperands(binop.Left, binop.Right);

            bool isUnsigned = !IsExpressionSigned(binop.Left) || !IsExpressionSigned(binop.Right);
            GenerateComparisonJump(binop.Operator, trueLabel, falseLabel, isUnsigned);
            return;
        }

        // Общий случай: сравнение с нулём
        GenerateExpression(condition, Regs.Scratch0);
        _asm.EmitLdi(Regs.Scratch1, 0);
        _asm.EmitCmp(Regs.Scratch0, Regs.Scratch1);

        if (trueLabel != null && falseLabel != null)
        {
            _asm.EmitJnz(trueLabel);
            _asm.EmitJmp(falseLabel);
        }
        else if (trueLabel != null) _asm.EmitJnz(trueLabel);
        else if (falseLabel != null) _asm.EmitJz(falseLabel);
    }

    /// <summary>
    /// Вычисляет операнды сравнения с минимальным числом сохранений.
    /// Если левый операнд простой (константа/имя/sizeof), сначала считаем правый
    /// в r1, затем левый в r0 или прямо в home-регистре - без save-area.
    /// Иначе - консервативный путь через стек (правый может затереть r0..r4).
    /// </summary>
    private void EmitComparisonOperands(ASTNode left, ASTNode right)
    {
        if (IsSimpleOperand(left))
        {
            GenerateExpression(right, Regs.Scratch1);

            if (left is IdentifierNode lid && _varAccessor.TryGetRegister(lid.Name, out var leftReg))
            {
                // home-регистры переменных - r5..r26, вызовы их не затирают
                _asm.EmitCmp(leftReg, Regs.Scratch1);
                return;
            }

            GenerateExpression(left, Regs.Scratch0);
            _asm.EmitCmp(Regs.Scratch0, Regs.Scratch1);
            return;
        }

        GenerateExpression(left, Regs.Scratch0);
        int slot = SaveRegToStack(Regs.Scratch0);
        GenerateExpression(right, Regs.Scratch0);
        RestoreRegFromStack(slot, Regs.Scratch1);
        _asm.EmitCmp(Regs.Scratch1, Regs.Scratch0);
    }

    private void GenerateComparisonJump(string op, string? trueLabel, string? falseLabel, bool isUnsigned)
    {
        if (trueLabel != null && falseLabel == null)
        {
            string skip = _getLabel();
            GenerateComparisonJump(op, trueLabel, skip, isUnsigned);
            _asm.MarkLabel(skip);
            return;
        }
        if (falseLabel != null && trueLabel == null)
        {
            // Консервативный путь: «jump-if-true на skip; jump false; skip:».
            // Для инвертируемых условий достаточно одного перехода на false,
            // т.к. true падает в следующий блок.
            if (TryEmitInverseJump(op, isUnsigned, falseLabel)) return;

            string skip = _getLabel();
            GenerateComparisonJump(op, skip, falseLabel, isUnsigned);
            _asm.MarkLabel(skip);
            return;
        }
        if (trueLabel == null && falseLabel == null) return;

        EmitBranchForBothLabels(op, trueLabel!, falseLabel!, isUnsigned);
    }

    private void EmitBranchForBothLabels(
        string op, string trueLabel, string falseLabel, bool isUnsigned)
    {
        switch (op)
        {
            case "==":
                _asm.EmitJz(trueLabel);
                _asm.EmitJmp(falseLabel);
                break;
            case "!=":
                _asm.EmitJnz(trueLabel);
                _asm.EmitJmp(falseLabel);
                break;
            case "<":
                EmitLessThanBranch(trueLabel, falseLabel, isUnsigned);
                break;
            case ">":
                EmitGreaterThanBranch(trueLabel, falseLabel, isUnsigned);
                break;
            case "<=":
                EmitLessOrEqualBranch(trueLabel, falseLabel, isUnsigned);
                break;
            case ">=":
                EmitGreaterOrEqualBranch(trueLabel, falseLabel, isUnsigned);
                break;
        }
    }

    private void EmitLessThanBranch(string trueLabel, string falseLabel, bool isUnsigned)
    {
        if (isUnsigned) _asm.EmitJb(trueLabel); else _asm.EmitJl(trueLabel);
        _asm.EmitJmp(falseLabel);
    }

    private void EmitGreaterThanBranch(string trueLabel, string falseLabel, bool isUnsigned)
    {
        if (isUnsigned) _asm.EmitJa(trueLabel); else _asm.EmitJg(trueLabel);
        _asm.EmitJmp(falseLabel);
    }

    private void EmitLessOrEqualBranch(string trueLabel, string falseLabel, bool isUnsigned)
    {
        if (isUnsigned) _asm.EmitJa(falseLabel); else _asm.EmitJg(falseLabel);
        _asm.EmitJmp(trueLabel);
    }

    private void EmitGreaterOrEqualBranch(string trueLabel, string falseLabel, bool isUnsigned)
    {
        if (isUnsigned) _asm.EmitJb(falseLabel); else _asm.EmitJl(falseLabel);
        _asm.EmitJmp(trueLabel);
    }

    /// <summary>Один переход при ложном условии (для ==, !=, &lt;=, &gt;=).</summary>
    private bool TryEmitInverseJump(string op, bool isUnsigned, string falseLabel)
    {
        switch (op)
        {
            case "==": _asm.EmitJnz(falseLabel); return true;
            case "!=": _asm.EmitJz(falseLabel); return true;
            case "<=":
                if (isUnsigned) _asm.EmitJa(falseLabel); else _asm.EmitJg(falseLabel);
                return true;
            case ">=":
                if (isUnsigned) _asm.EmitJb(falseLabel); else _asm.EmitJl(falseLabel);
                return true;
            default: return false;   // для < и > нет JGE/JLE
        }
    }
}
