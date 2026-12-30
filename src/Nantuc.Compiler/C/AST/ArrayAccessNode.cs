namespace Nantuc.Compiler.C.AST;

public class ArrayAccessNode : ASTNode
{
    /// <summary>Индексация именованного массива/указателя: <c>arr[i]</c>.</summary>
    public ArrayAccessNode(string name, ASTNode index)
    {
        ArrayName = name;
        Index = index;
    }

    /// <summary>Индексация произвольного выражения: <c>obj.arr[i]</c>, <c>p->arr[i]</c>, <c>a[i][j]</c>.</summary>
    public ArrayAccessNode(ASTNode target, ASTNode index)
    {
        Target = target;
        Index = index;
    }

    /// <summary>Имя массива/указателя для простой формы <c>arr[i]</c>.</summary>
    public string? ArrayName { get; set; }

    /// <summary>Базовое выражение для индексации поля структуры или цепочки индексов.</summary>
    public ASTNode? Target { get; set; }

    public ASTNode Index { get; set; }

    public override string NameNode => nameof(ArrayAccessNode);

    public override IEnumerable<ASTNode> Children => NonNull(Target, Index);
}
