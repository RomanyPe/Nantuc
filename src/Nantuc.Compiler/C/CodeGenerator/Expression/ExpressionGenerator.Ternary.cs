using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;

namespace Nantuc.Compiler.C.CodeGenerator.Expression;

public partial class ExpressionGenerator
{
    // ============================================================
    // Тернарный оператор: condition ? whenTrue : whenFalse.
    //
    // Вычисляется только одна ветвь (короткое замыкание): условие
    // проверяется через GenerateCondition, затем исполняется
    // соответствующая ветвь в targetReg. Результат - значение выбранной
    // ветви без материализации 0/1.
    // ============================================================
    private void GenerateTernary(TernaryNode ternary, RegType targetReg)
    {
        string trueLabel = _getLabel();
        string falseLabel = _getLabel();
        string endLabel = _getLabel();

        GenerateCondition(ternary.Condition, trueLabel, falseLabel);

        _asm.MarkLabel(trueLabel);
        GenerateExpression(ternary.WhenTrue, targetReg);
        _asm.EmitJmp(endLabel);

        _asm.MarkLabel(falseLabel);
        GenerateExpression(ternary.WhenFalse, targetReg);

        _asm.MarkLabel(endLabel);
    }
}
