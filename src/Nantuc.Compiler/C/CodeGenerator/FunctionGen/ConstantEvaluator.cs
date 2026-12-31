using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.Expression;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.FunctionGen;

// ============================================================
// Свёртка константных выражений для инициализаторов данных.
// Чистые функции - не хранят состояние, зависят только от таблицы
// структур и ErrorReporter.
// ============================================================
internal static class ConstantEvaluator
{
    public static long Evaluate(
        ASTNode node,
        Dictionary<string, StructLayout> structTable,
        ErrorReporter er) => node switch
        {
            NumberNode num => num.Value,
            UnaryOpNode { Operator: "-" } u => -Evaluate(u.Operand, structTable, er),
            UnaryOpNode { Operator: "+" } u => Evaluate(u.Operand, structTable, er),
            UnaryOpNode { Operator: "~" } u => ~Evaluate(u.Operand, structTable, er),
            UnaryOpNode { Operator: "!" } u => Evaluate(u.Operand, structTable, er) == 0 ? 1 : 0,
            BinaryOpNode bin => EvaluateBinary(bin, structTable, er),
            TernaryNode ternary => Evaluate(ternary.Condition, structTable, er) != 0
                ? Evaluate(ternary.WhenTrue, structTable, er)
                : Evaluate(ternary.WhenFalse, structTable, er),
            SizeofTypeNode st => EvaluateSizeof(st, structTable, er),
            _ => er.Throw<long>(ErrorCode.NotSupported,
                     DiagnosticData.Of($"Non-constant initializer in array: {node.NameNode}")),
        };

    private static long EvaluateBinary(
        BinaryOpNode bin,
        Dictionary<string, StructLayout> structTable,
        ErrorReporter er)
    {
        if (bin.Operator == ",")
        {
            Evaluate(bin.Left, structTable, er);
            return Evaluate(bin.Right, structTable, er);
        }

        // Логические операторы и сравнения дают 0/1; правую часть
        // сокращённой логики не вычисляем, как и в C.
        if (bin.Operator is "&&" or "||")
        {
            bool left = Evaluate(bin.Left, structTable, er) != 0;
            if (bin.Operator == "&&")
                return left && Evaluate(bin.Right, structTable, er) != 0 ? 1 : 0;
            return left || Evaluate(bin.Right, structTable, er) != 0 ? 1 : 0;
        }

        long leftValue = Evaluate(bin.Left, structTable, er);
        long rightValue = Evaluate(bin.Right, structTable, er);

        if (CodeGenUtils.IsComparisonOperator(bin.Operator))
        {
            return bin.Operator switch
            {
                "==" => leftValue == rightValue ? 1 : 0,
                "!=" => leftValue != rightValue ? 1 : 0,
                "<" => leftValue < rightValue ? 1 : 0,
                ">" => leftValue > rightValue ? 1 : 0,
                "<=" => leftValue <= rightValue ? 1 : 0,
                ">=" => leftValue >= rightValue ? 1 : 0,
                _ => 0,
            };
        }

        return ExpressionGenerator.ComputeConstant(leftValue, rightValue, bin.Operator, er);
    }

    public static long EvaluateSizeof(
        SizeofTypeNode st,
        Dictionary<string, StructLayout> structTable,
        ErrorReporter er)
    {
        if (st.IsPointer) return 8;
        if (structTable.TryGetValue(st.TypeName, out var layout)) return layout.Size;
        if (CodeGenUtils.IsPrimitiveType(st.TypeName))
            return CodeGenUtils.GetSizeInBytes(
                CodeGenUtils.GetSizeForType(st.TypeName, er), er);

        er.Throw(ErrorCode.CodeGen_UnknownTypeSize, DiagnosticData.Of(st.TypeName));
        return 0;
    }
}
