using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.Expression;

namespace Nantuc.Compiler.C.CodeGenerator.FunctionCtx;

// ============================================================
// Оценка максимальной глубины ExpressionSaveDepth по AST.
// Чистая функция: состояние не хранит, зависимостей нет.
//
// Оценка повторяет решения кодогенератора: для простых операндов
// save-area не используется (см. ExpressionGenerator.IsSimpleOperand).
// Для вызовов по имени нужна таблица функций, иначе такой вызов
// консервативно считается косвенным (аргументы сохраняются).
// ============================================================
public static class SaveDepthEstimator
{
    public static int Estimate(ASTNode? node) => new Walker(null).Estimate(node);

    internal static int Estimate(ASTNode? node, IReadOnlyDictionary<string, FunctionNode>? functions)
        => new Walker(functions).Estimate(node);

    private sealed class Walker(IReadOnlyDictionary<string, FunctionNode>? functions)
    {
        private const int SaveSlot = 1;

        public int Estimate(ASTNode? node) => node switch
        {
            null => 0,

            // ----- Выражения -----
            BinaryOpNode b => BinaryDepth(b),
            TernaryNode t => Max(Depth(t.Condition), Depth(t.WhenTrue), Depth(t.WhenFalse)),
            UnaryOpNode u => Depth(u.Operand),
            AssignmentNode a => AssignmentDepth(a),
            FunctionCallNode fc => FunctionCallDepth(fc),
            IndirectCallNode ic => IndirectCallDepth(ic),
            ArrayAccessNode aa => aa.Target == null
                ? Depth(aa.Index)
                : Max(Depth(aa.Index), SaveSlot + Depth(aa.Target)),
            // Вычисление адреса вложенного поля/элемента может сохранять индекс.
            MemberAccessNode ma => Depth(ma.Object)
                                   + (ma.Object is ArrayAccessNode or MemberAccessNode ? SaveSlot : 0),
            DereferenceNode d => Depth(d.Operand),
            AddressOfNode ao => Depth(ao.Operand),
            IncrementNode inc => 2 * SaveSlot + Depth(inc.Target),

            // ----- Инструкции -----
            IfNode i => Max(Depth(i.Condition), Depth(i.ThenBlock), Depth(i.ElseBlock)),
            WhileNode w => Max(Depth(w.Condition), Depth(w.Body)),
            ForNode f => Max(Depth(f.Init), Depth(f.Condition), Depth(f.Increment), Depth(f.Body)),
            DoWhileNode d => Max(Depth(d.Body), Depth(d.Condition)),
            ReturnNode r => Depth(r.Value),
            ComputedGotoNode g => Depth(g.Target),
            VariableNode v => Max(Depth(v.Initializer), MaxDepth(v.ArrayInitializer)),
            BlockNode blk => MaxDepth(blk.Statements),
            CastNode c => Depth(c.Operand),

            _ => 0,
        };

        private int Depth(ASTNode? n) => Estimate(n);

        private int MaxDepth(IReadOnlyList<ASTNode>? nodes)
            => nodes is null or { Count: 0 } ? 0 : nodes.Max(Depth);

        private static int Max(params int[] values)
            => values.Length == 0 ? 0 : values.Max();

        private int BinaryDepth(BinaryOpNode b)
        {
            int left = Depth(b.Left);
            int right = Depth(b.Right);

            // &&/||/запятая вычисляются последовательно, слот не держится.
            if (b.Operator is "&&" or "||" or ",") return Math.Max(left, right);

            // Сравнение держит слот, только если левый операнд не простой.
            // Обычная бинарная операция - только если не простой правый.
            bool needsSlot = CodeGenUtils.IsComparisonOperator(b.Operator)
                ? !ExpressionGenerator.IsSimpleOperand(b.Left)
                : !ExpressionGenerator.IsSimpleOperand(b.Right);

            return needsSlot ? SaveSlot + Math.Max(left, right) : Math.Max(left, right);
        }

        private int AssignmentDepth(AssignmentNode a)
        {
            bool compound = a.CompoundOp != null && a.CompoundOp != "=";

            // arr[i] = v / arr[i] op= v: кодогенератор сохраняет и значение,
            // и индекс (а в выражении - ещё и результат присваивания).
            if (a.LValue is ArrayAccessNode aa)
                return 3 * SaveSlot + Max(Depth(aa.Index), Depth(aa.Target), Depth(a.Value));

            if (a.IndexExpr != null)
                return 3 * SaveSlot + Max(Depth(a.IndexExpr), Depth(a.Value));

            // *p = v / o.f = v / *p op= v / o.f op= v
            if (a.LValue is MemberAccessNode or DereferenceNode)
                return compound
                    ? 3 * SaveSlot + Max(Depth(a.LValue), Depth(a.Value))
                    : Max(Depth(a.Value), SaveSlot + Depth(a.LValue));

            // x op= v - slow path держит слот при вычислении rvalue
            if (compound) return SaveSlot + Depth(a.Value);

            // x = v - без слотов
            return Depth(a.Value);
        }

        private int FunctionCallDepth(FunctionCallNode fc)
        {
            int regCount = Math.Min(fc.Arguments.Count, 4);
            int argsDepth = MaxDepth(fc.Arguments);

            // Вызов по имени переменной кодогенератор трактует как косвенный
            // (аргументы всегда сохраняются). Неизвестное имя - тоже косвенный.
            if (functions is null || !functions.ContainsKey(fc.Name))
                return regCount + argsDepth;

            // Прямой вызов: save-area нужна только если среди r0..r3
            // есть не простой аргумент.
            for (int i = 0; i < regCount; i++)
                if (!ExpressionGenerator.IsSimpleOperand(fc.Arguments[i]))
                    return regCount + argsDepth;

            return argsDepth;
        }

        private int IndirectCallDepth(IndirectCallNode ic)
            => Math.Min(ic.Arguments.Count, 4)
               + SaveSlot
               + Max(MaxDepth(ic.Arguments), Depth(ic.Callee));
    }
}
