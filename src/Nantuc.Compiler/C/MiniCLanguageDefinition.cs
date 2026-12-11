using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace Nantuc.Compiler.C;

/// <summary>
/// Централизованное описание языка C, используемое компилятором и инструментами.
///
/// Паттерны регексов строятся из специализированных коллекций ключевых слов,
/// а общий набор <see cref="Keywords"/> формируется их объединением (единый source of truth).
/// </summary>
public static class NantucCLanguageDefinition
{
    /// <summary>Управляющие конструкции (ветвления, циклы, переходы).</summary>
    public static FrozenSet<string> ControlFlowKeywords { get; } =
    [
        "if", "else", "do", "while", "for",
        "return", "break", "continue",
    ];

    /// <summary>Типы данных, модификаторы хранения и прочие ключевые слова.</summary>
    public static FrozenSet<string> TypeAndStorageKeywords { get; } =
    [
        "int", "char", "void", "struct", "byte", "ushort", "ulong",
        "short", "long", "uint", "const", "extern", "sizeof", "asm",
    ];

    /// <summary>Все ключевые слова языка (объединение категорий для лексера/компилятора).</summary>
    public static FrozenSet<string> Keywords { get; } =
        ControlFlowKeywords.Union(TypeAndStorageKeywords).ToFrozenSet();

    public static FrozenSet<char> Punctuation { get; } =
        ['(', ')', '{', '}', '[', ']', ';', ',', '.', ':'];

    /// <summary>Символы, которые лексер считает операторами.</summary>
    public static FrozenSet<char> Operators { get; } =
        ['+', '-', '*', '/', '%', '=', '!', '<', '>', '&', '|', '^', '~', '#'];

    /// <summary>Регекс для распознавания всех ключевых слов (для лексера).</summary>
    public static Regex KeywordRegex { get; } = WordRegexBuilder.Build(Keywords);

    /// <summary>Регекс для подсветки управляющих конструкций.</summary>
    public static Regex ControlFlowRegex { get; } = WordRegexBuilder.Build(ControlFlowKeywords);

    /// <summary>Регекс для подсветки типов и модификаторов.</summary>
    public static Regex TypeAndStorageRegex { get; } = WordRegexBuilder.Build(TypeAndStorageKeywords);
}
