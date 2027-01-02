using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Nantuc.Diagnostics;

/// <summary>
/// Фасад над <see cref="IErrorMessageProvider"/> для удобного создания и выбрасывания
/// ошибок компилятора с локализованным сообщением.
/// </summary>
/// <remarks>
/// <para>
/// Инкапсулирует связку "получить текст сообщения по <see cref="ErrorCode"/> -> бросить
/// <see cref="CodeException"/>". Избавляет места вызова от повторяющегося кода
/// <c>throw new CodeException(code, provider.GetMessage(code, args))</c>.
/// </para>
/// <para>
/// Политика сообщений (<see cref="ErrorMessageProvider"/>) инициализируется один
/// раз в конструкторе и дальше используется только для чтения. Если требуется
/// горячая замена политики (например, в тестах), создавайте новый экземпляр
/// <see cref="ErrorReporter"/>. При этом <see cref="CurrentSourceSpan"/> - это
/// изменяемый контекст текущей позиции, который обновляют парсер, генератор кода
/// и ассемблер.
/// </para>
/// <para>
/// Оба метода помечены <see cref="DoesNotReturnAttribute"/> и
/// <see cref="MethodImplOptions.NoInlining"/>: компилятор знает, что управление
/// после вызова не возвращается (упрощает анализ потока управления в местах вызова),
/// а JIT не инлайнит холодный путь генерации исключения.
/// </para>
/// </remarks>
/// <param name="provider">
/// Провайдер сообщений об ошибках. Если передан <see langword="null"/>,
/// используется <see cref="IErrorMessageProvider.Default"/>.
/// </param>
public sealed class ErrorReporter(IErrorMessageProvider? provider)
{
    /// <summary>
    /// Текущая политика ошибок компилятора - провайдер, из которого берутся
    /// тексты сообщений для <see cref="ErrorCode"/>.
    /// </summary>
    /// <remarks>
    /// Никогда не <see langword="null"/>: при конструировании подставляется
    /// <see cref="IErrorMessageProvider.Default"/>, если аргумент не задан.
    /// </remarks>
    public IErrorMessageProvider ErrorMessageProvider { get; } = provider ?? IErrorMessageProvider.Default;

    /// <summary>
    /// Текущий участок исходного кода, который используется при создании
    /// <see cref="CodeException"/>. Устанавливается парсером, генератором кода
    /// и ассемблером на время обработки конкретного узла/инструкции.
    /// </summary>
    /// <remarks>
    /// Свойство изменяемое: это «окружащий» контекст для удобных мест вызова,
    /// которым не нужно передавать <see cref="SourceSpan"/> явно. Для вложенных
    /// областей используйте <c>AssemblerBase.PushSourceSpan</c>.
    /// </remarks>
    public SourceSpan CurrentSourceSpan { get; set; }

    /// <summary>
    /// Формирует сообщение по коду ошибки и выбрасывает <see cref="CodeException"/>.
    /// </summary>
    /// <param name="code">Код ошибки компилятора.</param>
    /// <param name="args">
    /// Аргументы для подстановки в шаблон сообщения. Передаются как
    /// <see cref="ReadOnlySpan{T}"/> без аллокации массива на горячем пути.
    /// </param>
    /// <exception cref="CodeException">
    /// Всегда выбрасывается. Содержит <paramref name="code"/> и сформированный текст сообщения.
    /// </exception>
    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Throw(ErrorCode code, params ReadOnlySpan<DiagnosticData> args)
    {
        var message = ErrorMessageProvider.GetMessage(code, CurrentSourceSpan, args);
        throw new CodeException(code, message, CurrentSourceSpan);
    }

    /// <summary>
    /// Формирует сообщение по коду ошибки и выбрасывает <see cref="CodeException"/>
    /// с явно указанным участком исходного кода.
    /// </summary>
    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Throw(ErrorCode code, SourceSpan sourceSpan, params ReadOnlySpan<DiagnosticData> args)
    {
        var message = ErrorMessageProvider.GetMessage(code, sourceSpan, args);
        throw new CodeException(code, message, sourceSpan);
    }

    /// <summary>
    /// Формирует сообщение по коду ошибки и выбрасывает <see cref="CodeException"/>,
    /// возвращая тип <typeparamref name="T"/> в сигнатуре - чтобы вызов можно было
    /// использовать в выражении, где ожидается значение (например,
    /// <c>return thrower.Throw&lt;Node&gt;(ErrorCode.UnexpectedToken);</c>),
    /// не заводя отдельную ветку с <see langword="throw"/>.
    /// </summary>
    /// <typeparam name="T">
    /// Тип, который "якобы" возвращается методом. Фактически управление не возвращается -
    /// тип нужен только для того, чтобы вызов подходил по типу в контексте выражения.
    /// </typeparam>
    /// <param name="code">Код ошибки компилятора.</param>
    /// <param name="args">
    /// Аргументы для подстановки в шаблон сообщения.
    /// </param>
    /// <exception cref="CodeException">
    /// Всегда выбрасывается. Содержит <paramref name="code"/> и сформированный текст сообщения.
    /// </exception>
    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public T Throw<T>(ErrorCode code, params ReadOnlySpan<DiagnosticData> args)
    {
        var message = ErrorMessageProvider.GetMessage(code, CurrentSourceSpan, args);
        throw new CodeException(code, message, CurrentSourceSpan);
    }

    /// <summary>
    /// Формирует сообщение по коду ошибки и выбрасывает <see cref="CodeException"/>
    /// с явно указанным участком исходного кода.
    /// </summary>
    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public T Throw<T>(ErrorCode code, SourceSpan sourceSpan, params ReadOnlySpan<DiagnosticData> args)
    {
        var message = ErrorMessageProvider.GetMessage(code, sourceSpan, args);
        throw new CodeException(code, message, sourceSpan);
    }
}
