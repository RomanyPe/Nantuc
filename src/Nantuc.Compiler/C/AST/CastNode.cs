namespace Nantuc.Compiler.C.AST;

public class CastNode(string typeName, int pointerLevel, ASTNode operand) : ASTNode
{
    public string TypeName { get; set; } = typeName;

    /// <summary>Количество '*' в приведении: (int*)p - 1, (int**)p - 2.</summary>
    public int PointerLevel { get; set; } = pointerLevel;

    public bool IsPointer => PointerLevel > 0;
    public ASTNode Operand { get; set; } = operand;
    public override string NameNode => nameof(CastNode);

    public override IEnumerable<ASTNode> Children => [Operand];
}
