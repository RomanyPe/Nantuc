using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.FunctionGen;

// ============================================================
// Сбор пользовательских меток функции и проверка ссылок на них.
//
// Метки в Nantuc C имеют область видимости функции (как в C):
// одна и та же метка может быть определена в разных функциях, но
// не дважды в одной. Имена меток не конфликтуют с переменными и
// функциями - это отдельное пространство имён.
//
// Каждой метке сразу выдаётся уникальное ассемблерное имя, чтобы
// одинаковые пользовательские имена из разных функций не слились
// в одной секции кода.
// ============================================================
internal static class FunctionLabelCollector
{
    public static Dictionary<string, string> Collect(
        FunctionNode func,
        Func<string> getAsmLabel,
        ErrorReporter er)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        var references = new HashSet<string>(StringComparer.Ordinal);

        Walk(func.Body);

        foreach (string name in references)
        {
            if (!labels.ContainsKey(name))
                er.Throw(ErrorCode.CodeGen_UndefinedLabel,
                    DiagnosticData.Of(name),
                    DiagnosticData.Of(func.Name));
        }

        return labels;

        void Walk(ASTNode? node)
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
                    return;

                case LabelNode label:
                    if (labels.ContainsKey(label.Name))
                        er.Throw(ErrorCode.CodeGen_DuplicateLabel,
                            DiagnosticData.Of(label.Name),
                            DiagnosticData.Of(func.Name));
                    labels[label.Name] = getAsmLabel();
                    return;

                case GotoNode goTo:
                    references.Add(goTo.Target);
                    return;

                case ComputedGotoNode computed:
                    Walk(computed.Target);
                    return;

                case LabelAddressNode address:
                    references.Add(address.Label);
                    return;

                case BlockNode block:
                    foreach (var statement in block.Statements) Walk(statement);
                    return;

                case IfNode ifNode:
                    Walk(ifNode.Condition);
                    Walk(ifNode.ThenBlock);
                    Walk(ifNode.ElseBlock);
                    return;

                case WhileNode whileNode:
                    Walk(whileNode.Condition);
                    Walk(whileNode.Body);
                    return;

                case ForNode forNode:
                    Walk(forNode.Init);
                    Walk(forNode.Condition);
                    Walk(forNode.Increment);
                    Walk(forNode.Body);
                    return;

                case DoWhileNode doWhile:
                    Walk(doWhile.Body);
                    Walk(doWhile.Condition);
                    return;

                case ReturnNode returnNode:
                    Walk(returnNode.Value);
                    return;

                case VariableNode variable:
                    Walk(variable.Initializer);
                    if (variable.ArrayInitializer is not null)
                        foreach (var item in variable.ArrayInitializer) Walk(item);
                    return;

                case InlineAsmNode inlineAsm:
                    foreach (var operand in inlineAsm.Operands)
                        Walk(operand.Value);
                    return;

                case AssignmentNode assignment:
                    Walk(assignment.LValue);
                    Walk(assignment.IndexExpr);
                    Walk(assignment.Value);
                    return;

                case BinaryOpNode binary:
                    Walk(binary.Left);
                    Walk(binary.Right);
                    return;

                case UnaryOpNode unary:
                    Walk(unary.Operand);
                    return;

                case CastNode cast:
                    Walk(cast.Operand);
                    return;

                case ArrayAccessNode arrayAccess:
                    Walk(arrayAccess.Index);
                    return;

                case AddressOfNode addressOf:
                    Walk(addressOf.Operand);
                    return;

                case DereferenceNode dereference:
                    Walk(dereference.Operand);
                    return;

                case MemberAccessNode member:
                    Walk(member.Object);
                    return;

                case IncrementNode increment:
                    Walk(increment.Target);
                    return;

                case FunctionCallNode call:
                    foreach (var argument in call.Arguments) Walk(argument);
                    return;

                case IndirectCallNode indirect:
                    Walk(indirect.Callee);
                    foreach (var argument in indirect.Arguments) Walk(argument);
                    return;

                case SizeofExprNode sizeofExpr:
                    Walk(sizeofExpr.Operand);
                    return;
            }
        }
    }
}
