namespace Nantuc.Compiler.C.AST;

/// <summary>Прямой переход на метку (<c>goto name;</c>).</summary>
public class GotoNode(string target) : ASTNode
{
    public string Target { get; set; } = target;
    public override string NameNode => nameof(GotoNode);
}
