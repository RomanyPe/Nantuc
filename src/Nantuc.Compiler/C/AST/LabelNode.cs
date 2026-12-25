namespace Nantuc.Compiler.C.AST;

/// <summary>Именованная метка внутри функции (<c>name:</c>).</summary>
public class LabelNode(string name) : ASTNode
{
    public string Name { get; set; } = name;
    public override string NameNode => nameof(LabelNode);
}
