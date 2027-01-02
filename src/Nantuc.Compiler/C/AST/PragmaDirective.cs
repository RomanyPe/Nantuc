namespace Nantuc.Compiler.C.AST;

/// <summary>
/// Запись директивы <c>#pragma</c>, сохранённая препроцессором для будущей обработки.
/// </summary>
/// <remarks>
/// Пока <c>#pragma</c> не влияет на компиляцию: парсер только распознаёт директиву
/// и сохраняет её имя и аргументы в <see cref="ProgramNode.Pragmas"/>, чтобы
/// конкретные прагмы (<c>once</c>, <c>pack</c> и т.п.) можно было добавить позже
/// без изменения грамматики препроцессора.
/// </remarks>
/// <param name="Name">Первое слово после <c>#pragma</c>; пустая строка для «голой» директивы.</param>
/// <param name="Arguments">Остальные токены директивы, разделённые пробелом.</param>
/// <param name="Line">Строка, на которой расположен <c>#pragma</c>.</param>
/// <param name="Column">Колонка символа <c>#</c>.</param>
public sealed record PragmaDirective(string Name, string Arguments, int Line, int Column)
{
    /// <summary>Участок исходного кода директивы (файл, строка, колонка).</summary>
    public Nantuc.Diagnostics.SourceSpan SourceSpan { get; init; }
}
