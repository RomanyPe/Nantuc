namespace Nantuc.Diagnostics;

/// <summary>
/// Участок исходного кода, к которому относится узел AST, элемент IR или
/// сгенерированная инструкция. Используется как отладочная информация:
/// позволяет указать конечному пользователю файл, строку и колонку ошибки.
/// </summary>
/// <remarks>
/// <para>
/// Позиции строк и колонок нумеруются с единицы. <see cref="StartOffset"/> и
/// <see cref="Length"/> — смещение и длина в символах исходного текста
/// (нумерация с нуля). Для синтетических узлов (например, элементов
/// строкового литерала) смещение может отсутствовать, но позиция строки и
/// колонки всё равно заполняется.
/// </para>
/// <para>
/// Значение по умолчанию (<see cref="Empty"/>) означает отсутствие
/// отладочной информации. Тип является значимым и неизменяемым.
/// </para>
/// </remarks>
public readonly record struct SourceSpan
{
    /// <summary>
    /// Создаёт участок исходного кода по позициям и (необязательно) смещению.
    /// </summary>
    /// <param name="fileName">Имя файла (как оно передано в парсер).</param>
    /// <param name="startLine">Начальная строка (с 1).</param>
    /// <param name="startColumn">Начальная колонка (с 1).</param>
    /// <param name="endLine">Конечная строка (с 1).</param>
    /// <param name="endColumn">Конечная колонка (с 1).</param>
    /// <param name="startOffset">Начальное смещение в символах (с 0).</param>
    /// <param name="length">Длина участка в символах.</param>
    public SourceSpan(
        string? fileName,
        int startLine,
        int startColumn,
        int endLine,
        int endColumn,
        int startOffset = 0,
        int length = 0)
    {
        FileName = fileName;
        StartLine = startLine;
        StartColumn = startColumn;
        EndLine = endLine;
        EndColumn = endColumn;
        StartOffset = startOffset;
        Length = length;
    }

    /// <summary>Имя файла исходного кода.</summary>
    public string? FileName { get; init; }

    /// <summary>Начальная строка (с 1).</summary>
    public int StartLine { get; init; }

    /// <summary>Начальная колонка (с 1).</summary>
    public int StartColumn { get; init; }

    /// <summary>Конечная строка (с 1).</summary>
    public int EndLine { get; init; }

    /// <summary>Конечная колонка (с 1).</summary>
    public int EndColumn { get; init; }

    /// <summary>Начальное смещение в символах (с 0).</summary>
    public int StartOffset { get; init; }

    /// <summary>Длина участка в символах.</summary>
    public int Length { get; init; }

    /// <summary>Начальное смещение (псевдоним <see cref="StartOffset"/>).</summary>
    public int Start => StartOffset;

    /// <summary>Конечное смещение (исключительное).</summary>
    public int End => StartOffset + Length;

    /// <summary>Конечное смещение (псевдоним <see cref="End"/>).</summary>
    public int EndOffset => End;

    /// <summary>Псевдоним <see cref="FileName"/>.</summary>
    public string? File => FileName;

    /// <summary>Псевдоним <see cref="StartLine"/>.</summary>
    public int Line => StartLine;

    /// <summary>Псевдоним <see cref="StartColumn"/>.</summary>
    public int Column => StartColumn;

    /// <summary>Пустой участок — отладочная информация отсутствует.</summary>
    public static SourceSpan Empty => default;

    /// <summary>Псевдоним <see cref="Empty"/>.</summary>
    public static SourceSpan None => default;

    /// <summary>Есть ли у участка хотя бы одна заполненная позиция.</summary>
    public bool HasValue =>
        !string.IsNullOrEmpty(FileName)
        || StartLine > 0
        || StartColumn > 0
        || Length > 0;

    /// <summary>Обратное к <see cref="HasValue"/>.</summary>
    public bool IsEmpty => !HasValue;

    /// <summary>Псевдоним <see cref="HasValue"/>.</summary>
    public bool IsKnown => HasValue;

    /// <summary>Псевдоним <see cref="IsEmpty"/>.</summary>
    public bool IsUnknown => IsEmpty;

    /// <summary>
    /// Создаёт участок по начальной позиции и длине в одной строке.
    /// </summary>
    public static SourceSpan FromStart(string? fileName, int line, int column, int offset, int length)
        => new(fileName, line, column, line, column + Math.Max(0, length), offset, length);

    /// <summary>
    /// Объединяет два участка: начало берётся из <paramref name="first"/>,
    /// конец — из <paramref name="second"/>. Если участки относятся к разным
    /// файлам, возвращается <paramref name="first"/>.
    /// </summary>
    public static SourceSpan Combine(SourceSpan first, SourceSpan second)
    {
        if (!first.HasValue) return second;
        if (!second.HasValue) return first;
        if (first.FileName is not null && second.FileName is not null
            && !string.Equals(first.FileName, second.FileName, StringComparison.Ordinal))
            return first;

        int startOffset = first.StartOffset;
        int endOffset = Math.Max(first.End, second.End);
        int length = endOffset > startOffset ? endOffset - startOffset : first.Length;

        return new SourceSpan(
            first.FileName ?? second.FileName,
            first.StartLine > 0 ? first.StartLine : second.StartLine,
            first.StartColumn > 0 ? first.StartColumn : second.StartColumn,
            second.EndLine > 0 ? second.EndLine : first.EndLine,
            second.EndColumn > 0 ? second.EndColumn : first.EndColumn,
            startOffset,
            length);
    }

    /// <summary>
    /// Человекочитаемая форма: <c>file:line:column</c> (и конечная позиция,
    /// если участок занимает больше одной точки).
    /// </summary>
    public override string ToString()
    {
        if (!HasValue) return "<unknown>";

        string file = string.IsNullOrEmpty(FileName) ? "<unknown>" : FileName!;
        if (StartLine <= 0) return file;

        string start = $"{file}:{StartLine}:{StartColumn}";
        if (EndLine == StartLine && EndColumn == StartColumn) return start;
        return EndLine > StartLine
            ? $"{start}-{EndLine}:{EndColumn}"
            : $"{start}-{EndColumn}";
    }
}
