using Nantuc.Common;
using Nantuc.Compiler.C.AST;

namespace Nantuc.Compiler.C.CodeGenerator;

/// <summary>
/// Сбор регистров, упомянутых в inline asm функции: bridge-регистры и bare-locks.
/// Они резервируются для RA и учитываются при маппинге scratch-ролей.
/// </summary>
internal static class InlineAsmAnalysis
{
    public static HashSet<RegType> CollectReservedRegisters(BlockNode body)
    {
        var result = new HashSet<RegType>();
        Visit(body, result);
        return result;
    }

    private static void Visit(ASTNode? node, HashSet<RegType> result)
    {
        if (node is null) return;

        if (node is InlineAsmNode asmNode)
        {
            foreach (var operand in asmNode.Operands)
                result.Add(operand.Register);
        }

        foreach (var child in node.Children)
            Visit(child, result);
    }
}
