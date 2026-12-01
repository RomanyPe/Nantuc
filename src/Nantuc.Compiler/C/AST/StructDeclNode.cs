namespace Nantuc.Compiler.C.AST;

public class StructDeclNode(string name, List<(string type, string fieldName, bool isConst)> fields) : ASTNode
{
    public string Name { get; set; } = name;
    public List<(string type, string fieldName, bool isConst)> Fields { get; set; } = fields;
    public override string NameNode => nameof(StructDeclNode);
}