namespace Nantuc.Diagnostics;

/// <summary>
/// Исключения компилятора
/// </summary>
/// <param name="errorCode">код ошибки</param>
/// <param name="message">сообщение с ошиибки</param>
/// <param name="sourceSpan">отладочная информация об участке исходного кода</param>
public class CodeException(ErrorCode errorCode, string message, SourceSpan sourceSpan = default) : Exception(message)
{
    /// <summary>
    /// Код ошибки ввиде <c>enum</c>
    /// </summary>
    public ErrorCode ErrorCode { get; } = errorCode;
    /// <summary>
    /// Код ошибки ввиде <c>int</c>
    /// </summary>
    public int NumericCode => (int)ErrorCode;

    /// <summary>
    /// Участок исходного кода, в котором возникла ошибка. Пустой span означает,
    /// что место ошибки неизвестно (например, ошибка возникла вне исходника).
    /// </summary>
    public SourceSpan SourceSpan { get; } = sourceSpan;
}
