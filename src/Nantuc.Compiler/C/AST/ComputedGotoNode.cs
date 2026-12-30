namespace Nantuc.Compiler.C.AST;

/// <summary>Вычисляемый переход (<c>goto *expr;</c>).</summary>
public class ComputedGotoNode(ASTNode target) : ASTNode
{
    public ASTNode Target { get; set; } = target;
    public override string NameNode => nameof(ComputedGotoNode);

    public override IEnumerable<ASTNode> Children => [Target];
}
