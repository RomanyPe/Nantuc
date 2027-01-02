namespace Nantuc.Diagnostics;

/// <summary>
/// Политика исплючений
/// </summary>
public interface IErrorMessageProvider
{
    /// <summary>
    /// Стандартная реализация
    /// </summary>
    static IErrorMessageProvider Default { get; } = new DefaultErrorMessageProvider();
    /// <summary>
    /// Метод получения готовой строки с ошибкой в зависимости от <paramref name="code"/>
    /// </summary>
    /// <param name="code">код ошибки</param>
    /// <param name="args">аргументы</param>
    string GetMessage(ErrorCode code, params ReadOnlySpan<DiagnosticData> args);

    /// <summary>
    /// Получает сообщение об ошибке с учётом участка исходного кода.
    /// </summary>
    /// <remarks>
    /// Базовая реализация сохраняет поведение старых провайдеров и просто
    /// делегирует в <see cref="GetMessage(ErrorCode, ReadOnlySpan{DiagnosticData})"/>.
    /// Провайдеры, которые хотят использовать <see cref="SourceSpan"/> в тексте
    /// сообщения, переопределяют этот метод.
    /// </remarks>
    /// <param name="code">код ошибки</param>
    /// <param name="sourceSpan">участок исходного кода</param>
    /// <param name="args">аргументы</param>
    string GetMessage(ErrorCode code, SourceSpan sourceSpan, params ReadOnlySpan<DiagnosticData> args)
        => GetMessage(code, args);
}
