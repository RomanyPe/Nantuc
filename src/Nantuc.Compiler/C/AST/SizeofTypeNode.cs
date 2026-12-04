namespace Nantuc.Compiler.C.AST;

public class SizeofTypeNode(string typeName, int pointerLevel) : ASTNode
{
    public string TypeName { get; set; } = typeName;

    /// <summary>Количество '*' в sizeof(T*): sizeof(int**) тоже 8.</summary>
    public int PointerLevel { get; set; } = pointerLevel;

    public bool IsPointer => PointerLevel > 0;
    public override string NameNode => nameof(SizeofTypeNode);

}
