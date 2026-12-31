namespace Nantuc.Compiler.C.AST;

/// <summary>
/// Тернарный условный оператор <c>condition ? whenTrue : whenFalse</c>.
/// </summary>
public class TernaryNode(ASTNode condition, ASTNode whenTrue, ASTNode whenFalse) : ASTNode
{
    public ASTNode Condition { get; set; } = condition;
    public ASTNode WhenTrue { get; set; } = whenTrue;
    public ASTNode WhenFalse { get; set; } = whenFalse;

    public override string NameNode => nameof(TernaryNode);

    public override IEnumerable<ASTNode> Children => [Condition, WhenTrue, WhenFalse];
}
