using Nantuc.Compiler.C.AST;

namespace Nantuc.Compiler.C.CodeGenerator.RegistersAlloc;

// ============================================================
// AST-анализ переменных: CollectAddressTakenVars - имена x,
// к которым применён &x (такие переменные не участвуют в
// регистровой раскраске).
//
// Def/use-анализ выполняется в CfgBuilder по базовым блокам,
// поэтому отдельного линейного прохода здесь больше нет.
// ============================================================
internal static class VariableAccessAnalyzer
{
    // ------------------------------------------------------------
    // Проход 1: &x
    // ------------------------------------------------------------
    public static HashSet<string> CollectAddressTakenVars(BlockNode body)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        Walk(body);
        return result;

        void Walk(ASTNode? node)
        {
            if (node is null) return;

            if (node is AddressOfNode { Operand: IdentifierNode id })
            {
                result.Add(id.Name);
                return;
            }

            foreach (var child in node.Children)
                Walk(child);
        }
    }
}
