namespace Nantuc.Compiler.C.AST;

public class StructDeclNode(string name, List<StructField> fields) : ASTNode
{
    public string Name { get; set; } = name;
    public List<StructField> Fields { get; } = fields;
    public override string NameNode => nameof(StructDeclNode);
}

// AST/StructField.cs
public sealed record StructField(
    string Type,          // "node" (без слова struct, как у VariableNode)
    string Name,
    int PointerLevel,     // 0, 1, 2...
    bool IsConst,         // const на сам указатель / на поле
    bool IsPointedConst,  // const на pointed-to type
    string? PointedType,
    int ArraySize = 0)    // > 0 для поля-массива: T name[ArraySize]
{
    public bool IsPointer => PointerLevel > 0;
    public bool IsArray => ArraySize > 0;

    /// <summary>"node", "node*", "node**", "int", ... — тип значения поля.</summary>
    public string ValueType => Type + new string('*', PointerLevel);
}
