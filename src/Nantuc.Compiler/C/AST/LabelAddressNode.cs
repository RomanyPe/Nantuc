namespace Nantuc.Compiler.C.AST;

/// <summary>Адрес метки (<c>&amp;&amp;name</c>) как значение-указатель.</summary>
public class LabelAddressNode(string label) : ASTNode
{
    public string Label { get; set; } = label;
    public override string NameNode => nameof(LabelAddressNode);
}
