using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.Expression;

public partial class ExpressionGenerator
{
    // ============================================================
    // Бинарные операции: + - * / % & | ^ << >> == != < > <= >= && ||
    // ============================================================
    private void GenerateBinaryOp(BinaryOpNode binop, RegType targetReg)
    {
        if (TryGenerateSpecialBinaryOp(binop, targetReg))
            return;
        if (TryGenerateConstantFolded(binop, targetReg))
            return;
        if (TryGenerateLeftRegisterOptimized(binop, targetReg))
            return;
        if (TryGenerateRightRegisterOptimized(binop, targetReg))
            return;

        GenerateGeneralBinaryOp(binop, targetReg);
    }

    private bool TryGenerateSpecialBinaryOp(BinaryOpNode binop, RegType targetReg)
    {
        if (CodeGenUtils.IsComparisonOperator(binop.Operator))
        {
            GenerateComparisonAsValue(binop, targetReg);
            return true;
        }
        if (binop.Operator == ",")
        {
            GenerateExpression(binop.Left, Regs.Scratch0);
            GenerateExpression(binop.Right, targetReg);
            return true;
        }
        if (binop.Operator == "&&" || binop.Operator == "||")
        {
            GenerateLogicalAndOr(binop, targetReg);
            return true;
        }
        return false;
    }

    private bool TryGenerateConstantFolded(BinaryOpNode binop, RegType targetReg)
    {
        if (binop.Left is not NumberNode l || binop.Right is not NumberNode r)
            return false;

        long folded = ComputeConstant(l.Value, r.Value, binop.Operator, _asm.ErrorReporter);
        _asm.EmitLdi(targetReg, (ulong)folded);
        return true;
    }

    // Оптимизация: targetReg совпадает с регистром левого операнда
    private bool TryGenerateLeftRegisterOptimized(BinaryOpNode binop, RegType targetReg)
    {
        if (binop.Left is not IdentifierNode leftId
            || !_varAccessor.TryGetRegister(leftId.Name, out var leftReg)
            || leftReg != targetReg)
            return false;

        RegType temp = (targetReg != Regs.Scratch1) ? Regs.Scratch1 : Regs.Scratch2;
        RegType rightOperandReg = ResolveRightOperandRegister(binop, targetReg, temp);

        GenerateExpression(binop.Right, rightOperandReg);
        ApplyPointerArithmeticScaling(binop.Operator, binop.Left, binop.Right, targetReg, rightOperandReg);
        EmitBinaryOperation(binop.Operator, targetReg, rightOperandReg);
        return true;
    }

    // Оптимизация: targetReg совпадает с регистром правого операнда (только для коммутативных)
    private bool TryGenerateRightRegisterOptimized(BinaryOpNode binop, RegType targetReg)
    {
        if (binop.Right is not IdentifierNode rightId
            || !_varAccessor.TryGetRegister(rightId.Name, out var rightReg)
            || rightReg != targetReg
            || !IsCommutativeOperator(binop.Operator))
            return false;

        RegType temp = (targetReg != Regs.Scratch0) ? Regs.Scratch0 : Regs.Scratch1;
        GenerateExpression(binop.Left, temp);
        ApplyPointerArithmeticScaling(binop.Operator, binop.Left, binop.Right, temp, targetReg);
        EmitBinaryOperation(binop.Operator, targetReg, temp);
        return true;
    }

    private static bool IsCommutativeOperator(string op)
        => op is "+" or "*" or "&" or "|" or "^";

    /// <summary>
    /// Возвращает home-регистр простого правого операнда, если его можно читать напрямую,
    /// иначе <paramref name="fallback"/>.
    /// </summary>
    private RegType ResolveRightOperandRegister(
        BinaryOpNode binop, RegType excludedReg, RegType fallback)
    {
        if (binop.Right is IdentifierNode simpleRightId
            && _varAccessor.TryGetRegister(simpleRightId.Name, out var simpleRightHome)
            && simpleRightHome != excludedReg
            && !PointerScalingMutatesRight(binop))
            return simpleRightHome;

        return fallback;
    }

    private void GenerateGeneralBinaryOp(BinaryOpNode binop, RegType targetReg)
    {
        // Общий случай: выбираем регистр для левого операнда с проверкой алиасинга
        RegType lReg = MayAliasWithExpr(targetReg, binop.Right) ? Regs.Scratch0 : targetReg;
        RegType rReg = (lReg != Regs.Scratch1) ? Regs.Scratch1 : Regs.Scratch2;

        GenerateExpression(binop.Left, lReg);

        // Простой правый операнд (имя/константа/sizeof) не затирает lReg -
        // стековый save/restore не нужен.
        if (IsSimpleOperand(binop.Right))
        {
            EmitSimpleRightBinaryOp(binop, lReg, rReg, targetReg);
            return;
        }

        EmitSavedRightBinaryOp(binop, lReg, rReg, targetReg);
    }

    private void EmitSimpleRightBinaryOp(
        BinaryOpNode binop, RegType lReg, RegType rReg, RegType targetReg)
    {
        // Если правый операнд уже в регистре, используем его напрямую (без MOV),
        // кроме случая, когда pointer-арифметика умножит его на месте.
        RegType rightOperandReg = ResolveRightOperandRegister(binop, lReg, rReg);

        GenerateExpression(binop.Right, rightOperandReg);
        ApplyPointerArithmeticScaling(binop.Operator, binop.Left, binop.Right, lReg, rightOperandReg);
        EmitBinaryOperation(binop.Operator, lReg, rightOperandReg);

        if (lReg != targetReg) _asm.EmitMov(targetReg, lReg);
    }

    private void EmitSavedRightBinaryOp(
        BinaryOpNode binop, RegType lReg, RegType rReg, RegType targetReg)
    {
        RegType addrReg = Regs.Scratch4;
        int saveOffset = _funcCtx.TotalLocalSize + _funcCtx.ExpressionSaveDepth * 8;
        _asm.EmitLdi(addrReg, (ulong)saveOffset);
        _asm.EmitAdd(addrReg, RegType.rSP);
        _asm.EmitStoreInd(lReg, addrReg, OpCodeSize.S64);

        _funcCtx.ExpressionSaveDepth++;
        GenerateExpression(binop.Right, rReg);
        _funcCtx.ExpressionSaveDepth--;

        _asm.EmitLdi(addrReg, (ulong)saveOffset);
        _asm.EmitAdd(addrReg, RegType.rSP);
        _asm.EmitLoadInd(lReg, addrReg, OpCodeSize.S64);

        ApplyPointerArithmeticScaling(binop.Operator, binop.Left, binop.Right, lReg, rReg);
        EmitBinaryOperation(binop.Operator, lReg, rReg);

        if (lReg != targetReg) _asm.EmitMov(targetReg, lReg);
    }
    /// <summary>
    /// Консервативная проверка: может ли выражение прочитать значение из указанного регистра.
    /// Используется для предотвращения затирания home-регистра переменной, которая ещё нужна.
    /// </summary>
    private bool MayAliasWithExpr(RegType reg, ASTNode? expr)
    {
        return expr switch
        {
            null => false,
            IdentifierNode id => _varAccessor.TryGetRegister(id.Name, out var r) && r == reg,
            BinaryOpNode b => MayAliasWithExpr(reg, b.Left) || MayAliasWithExpr(reg, b.Right),
            UnaryOpNode u => MayAliasWithExpr(reg, u.Operand),
            CastNode c => MayAliasWithExpr(reg, c.Operand),
            ArrayAccessNode aa => MayAliasWithExpr(reg, aa.Index)
                                || (aa.Target != null
                                    ? MayAliasWithExpr(reg, aa.Target)
                                    : (_varAccessor.TryGetRegister(aa.ArrayName ?? "", out var ar) && ar == reg)),
            MemberAccessNode ma => MayAliasWithExpr(reg, ma.Object),
            DereferenceNode d => MayAliasWithExpr(reg, d.Operand),
            AddressOfNode ao => MayAliasWithExpr(reg, ao.Operand),
            IncrementNode inc => MayAliasWithExpr(reg, inc.Target),
            TernaryNode t => MayAliasWithExpr(reg, t.Condition)
                             || MayAliasWithExpr(reg, t.WhenTrue)
                             || MayAliasWithExpr(reg, t.WhenFalse),
            AssignmentNode => true,// Присваивание внутри выражения может читать/писать что угодно
            FunctionCallNode or IndirectCallNode => true,// Вызов может читать любые регистры (через сохранение/восстановление)
            _ => false,
        };
    }
    private void GenerateComparisonAsValue(BinaryOpNode binop, RegType targetReg)
    {
        EmitComparisonOperands(binop.Left, binop.Right);

        bool isUnsigned = !IsExpressionSigned(binop.Left) || !IsExpressionSigned(binop.Right);

        string trueLabel = _getLabel();
        string endLabel = _getLabel();

        _asm.EmitLdi(targetReg, 0);
        GenerateComparisonJump(binop.Operator, trueLabel, endLabel, isUnsigned);
        _asm.MarkLabel(trueLabel);
        _asm.EmitLdi(targetReg, 1);
        _asm.MarkLabel(endLabel);
    }

    /// <summary>Pointer-арифметика умножит правый операнд на месте (нельзя брать home-регистр).</summary>
    private bool PointerScalingMutatesRight(BinaryOpNode binop)
        => binop.Operator is "+" or "-"
           && TryGetPointerElemSize(binop.Left, out int elemSize) && elemSize > 1
           && !TryGetPointerElemSize(binop.Right, out _);

    private void ApplyPointerArithmeticScaling(string op, ASTNode left, ASTNode right,
                                               RegType leftReg, RegType rightReg)
    {
        if (op != "+" && op != "-") return;

        bool leftIsPtr = TryGetPointerElemSize(left, out int leftSize);
        bool rightIsPtr = TryGetPointerElemSize(right, out int rightSize);

        if (leftIsPtr && !rightIsPtr)
        {
            if (leftSize > 1) _asm.EmitMultiplyByConstant(rightReg, leftSize, Regs.AddrScratch);
        }
        else if (rightIsPtr && !leftIsPtr && op == "+")
        {
            if (rightSize > 1) _asm.EmitMultiplyByConstant(leftReg, rightSize, Regs.AddrScratch);
        }
    }

    private bool TryGetPointerElemSize(ASTNode node, out int size)
    {
        size = 0;
        if (!TryResolveExprType(node, out string typeName)
            || !CodeGenUtils.IsPointerTypeName(typeName))
            return false;

        string elemType = CodeGenUtils.PeelPointer(typeName);
        size = elemType == "void" ? 1 : (int)GetTypeSizeBytes(elemType);
        return true;
    }

    internal void EmitBinaryOperation(string op, RegType dest, RegType src)
    {
        switch (op)
        {
            case "+": _asm.EmitAdd(dest, src); break;
            case "-": _asm.EmitSub(dest, src); break;
            case "*": _asm.EmitMultInt(dest, src); break;
            case "/": _asm.EmitDiv(dest, src); break;
            case "&": _asm.EmitAnd(dest, src); break;
            case "|": _asm.EmitOr(dest, src); break;
            case "^": _asm.EmitXOr(dest, src); break;
            case "<<": _asm.EmitShl(dest, src); break;
            case ">>": _asm.EmitShr(dest, src); break;
            case "%": _asm.EmitMod(dest, src); break;
            default:
                _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                    DiagnosticData.Of($"Unsupported operator in EmitBinaryOperation: {op}"));
                break;
        }
    }

    private void GenerateLogicalAndOr(BinaryOpNode binop, RegType targetReg)
    {
        string endLabel = _getLabel();
        string trueLabel = _getLabel();
        string falseLabel = _getLabel();

        // Если targetReg - домашний регистр переменной из правого операнда,
        // вычисление левого прямо в targetReg затрёт правый до его чтения.
        RegType leftReg = MayAliasWithExpr(targetReg, binop.Right) ? Regs.Scratch0 : targetReg;
        GenerateExpression(binop.Left, leftReg);
        _asm.EmitInstR(OpCode.TEST, leftReg, leftReg);
        if (binop.Operator == "&&") _asm.EmitJz(falseLabel); else _asm.EmitJnz(trueLabel);

        GenerateExpression(binop.Right, targetReg);
        _asm.EmitInstR(OpCode.TEST, targetReg, targetReg);
        if (binop.Operator == "&&") _asm.EmitJz(falseLabel); else _asm.EmitJnz(trueLabel);

        _asm.EmitLdi(targetReg, binop.Operator == "&&" ? 1UL : 0UL);
        _asm.EmitJmp(endLabel);

        _asm.MarkLabel(trueLabel);
        _asm.EmitLdi(targetReg, 1);
        _asm.EmitJmp(endLabel);

        _asm.MarkLabel(falseLabel);
        _asm.EmitLdi(targetReg, 0);

        _asm.MarkLabel(endLabel);
    }
    public static long ComputeConstant(long value1, long value2, string op, ErrorReporter errorReporter)
    {
        return op switch
        {
            "+" => value1 + value2,
            "-" => value1 - value2,
            "*" => value1 * value2,
            "/" => ComputeDiv(value1, value2, errorReporter),
            "%" => ComputeMod(value1, value2, errorReporter),
            "&" => value1 & value2,
            "|" => value1 | value2,
            "^" => value1 ^ value2,
            "<<" => value1 << (int)value2,
            ">>" => value1 >> (int)value2,
            _ => errorReporter.Throw<long>(ErrorCode.NotSupported, DiagnosticData.Of($"Unsupported operator: {op}")),
        };
    }

    private static long ComputeDiv(long a, long b, ErrorReporter er) =>
        b != 0 ? a / b : er.Throw<long>(ErrorCode.NotSupported, DiagnosticData.Of("Div on zero"));

    private static long ComputeMod(long a, long b, ErrorReporter er) =>
        b != 0 ? a % b : er.Throw<long>(ErrorCode.NotSupported, DiagnosticData.Of("Mod on zero"));
}
