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
        switch (node)
        {
            case null:
            case NumberNode:
            case StringLiteralNode:
            case IdentifierNode:
            case SizeofTypeNode:
            case BreakNode:
            case ContinueNode:
            case LabelNode:
            case GotoNode:
            case LabelAddressNode:
                return;

            case InlineAsmNode asmNode:
                foreach (var operand in asmNode.Operands)
                {
                    result.Add(operand.Register);
                    Visit(operand.Value, result);
                }
                return;

            case BlockNode block:
                foreach (var stmt in block.Statements) Visit(stmt, result);
                return;

            case IfNode ifNode:
                Visit(ifNode.Condition, result);
                Visit(ifNode.ThenBlock, result);
                Visit(ifNode.ElseBlock, result);
                return;

            case WhileNode whileNode:
                Visit(whileNode.Condition, result);
                Visit(whileNode.Body, result);
                return;

            case DoWhileNode doWhile:
                Visit(doWhile.Body, result);
                Visit(doWhile.Condition, result);
                return;

            case ForNode forNode:
                Visit(forNode.Init, result);
                Visit(forNode.Condition, result);
                Visit(forNode.Increment, result);
                Visit(forNode.Body, result);
                return;

            case ReturnNode returnNode:
                Visit(returnNode.Value, result);
                return;

            case ComputedGotoNode computed:
                Visit(computed.Target, result);
                return;

            case VariableNode variable:
                Visit(variable.Initializer, result);
                if (variable.ArrayInitializer is not null)
                    foreach (var item in variable.ArrayInitializer) Visit(item, result);
                return;

            case AssignmentNode assignment:
                Visit(assignment.Value, result);
                Visit(assignment.IndexExpr, result);
                Visit(assignment.LValue, result);
                return;

            case BinaryOpNode binary:
                Visit(binary.Left, result);
                Visit(binary.Right, result);
                return;

            case UnaryOpNode unary:
                Visit(unary.Operand, result);
                return;

            case CastNode cast:
                Visit(cast.Operand, result);
                return;

            case ArrayAccessNode arrayAccess:
                Visit(arrayAccess.Index, result);
                return;

            case AddressOfNode addressOf:
                Visit(addressOf.Operand, result);
                return;

            case DereferenceNode dereference:
                Visit(dereference.Operand, result);
                return;

            case MemberAccessNode member:
                Visit(member.Object, result);
                return;

            case IncrementNode increment:
                Visit(increment.Target, result);
                return;

            case FunctionCallNode call:
                foreach (var arg in call.Arguments) Visit(arg, result);
                return;

            case IndirectCallNode indirect:
                Visit(indirect.Callee, result);
                foreach (var arg in indirect.Arguments) Visit(arg, result);
                return;

            case SizeofExprNode sizeofExpr:
                Visit(sizeofExpr.Operand, result);
                return;
        }
    }
}
