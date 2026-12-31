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
        "return", "break", "continue", "goto",
    ];

    /// <summary>Типы данных, модификаторы хранения и прочие ключевые слова.</summary>
    public static FrozenSet<string> BuiltinTypes { get; } =
    [
        "int", "char", "void", "byte", "ushort", "ulong", "short", "long", "uint",
    ];

    public static FrozenSet<string> TypeQualifiers { get; } =
    [
        "const", "extern",
    ];

    /// <summary>Ключевые слова, не являющиеся ни типами, ни квалификаторами.</summary>
    public static FrozenSet<string> MiscKeywords { get; } =
    [
        "struct", "sizeof", "asm",
    ];

    /// <summary>
    /// Поддерживаемые директивы препроцессора (без ведущего <c>#</c>).
    /// Единый source of truth для парсера, подсветки и генератора синтаксисов.
    /// </summary>
    public static FrozenSet<string> Directives { get; } =
    [
        "include", "define", "undef",
        "if", "ifdef", "ifndef", "elif", "else", "endif",
        "pragma",
    ];

    public static FrozenSet<char> Punctuation { get; } =
        ['(', ')', '{', '}', '[', ']', ';', ',', '.', ':'];

    /// <summary>Символы, которые лексер считает операторами.</summary>
    public static FrozenSet<char> Operators { get; } =
        ['+', '-', '*', '/', '%', '=', '!', '<', '>', '&', '|', '^', '~', '#', '?'];

    // Агрегат для подсветки / лексера — оставляем, чтобы не ломать существующие места.
    public static FrozenSet<string> TypeAndStorageKeywords { get; } =
        BuiltinTypes.Union(TypeQualifiers).Union(MiscKeywords).ToFrozenSet();


    /// <summary>Все ключевые слова языка (объединение категорий для лексера/компилятора).</summary>
    public static FrozenSet<string> Keywords { get; } =
        ControlFlowKeywords.Union(TypeAndStorageKeywords).ToFrozenSet();

    /// <summary>Регекс для распознавания всех ключевых слов (для лексера).</summary>
    public static Regex KeywordRegex { get; } = WordRegexBuilder.Build(Keywords);

    /// <summary>Регекс для подсветки управляющих конструкций.</summary>
    public static Regex ControlFlowRegex { get; } = WordRegexBuilder.Build(ControlFlowKeywords);

    /// <summary>Регекс для подсветки типов и модификаторов.</summary>
    public static Regex TypeAndStorageRegex { get; } = WordRegexBuilder.Build(TypeAndStorageKeywords);

    /// <summary>Регекс для распознавания директив препроцессора (с ведущим <c>#</c>).</summary>
    public static Regex DirectiveRegex { get; } = new(@"#\s*" + WordRegexBuilder.Build(Directives));
}
