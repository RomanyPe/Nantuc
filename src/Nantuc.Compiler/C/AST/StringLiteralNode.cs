namespace Nantuc.Compiler.C.AST;

// ============================================================
// Строковый литерал "..." в позиции выражения.
//
// Значение узла - адрес статической строки в секции данных
// (см. StringLiteralPool). Элемент строки - char, а char в Nantuc C
// занимает 2 байта (S16, UTF-16 code unit), поэтому литерал хранится
// как последовательность char-ов, без завершающего NUL: его добавляет
// кодогенератор.
// ============================================================
public class StringLiteralNode(string text) : ASTNode
{
    /// <summary>Раскрытые escape-последовательности; каждый char - один элемент будущего char[].</summary>
    public string Text { get; } = text;

    /// <summary>Количество char-ов в литерале, без NUL-терминатора.</summary>
    public int Length => Text.Length;

    public override string NameNode => nameof(StringLiteralNode);
}
