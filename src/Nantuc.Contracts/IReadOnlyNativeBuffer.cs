namespace Nantuc.Contracts;

/// <summary>
/// Интерфейс для чтение нативного буфера
/// </summary>
public interface IReadOnlyNativeBuffer
{
    /// <summary>
    /// Длина буфера
    /// </summary>
    nuint Length { get; }
    /// <summary>
    /// индексатор буфера
    /// </summary>
    byte this[nuint index] { get; }

    void CopyTo(Span<byte> destination, nuint start, nuint length);
    void CopyTo(Span<byte> destination, int start, int length);
    void CopyTo(Span<byte> destination, nuint length);
    void CopyTo(Span<byte> destination, int length);
    void CopyTo(Span<byte> destination);
}
