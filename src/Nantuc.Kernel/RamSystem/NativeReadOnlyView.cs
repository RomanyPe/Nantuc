using Nantuc.Contracts;

namespace Nantuc.Kernel.RamSystem;

/// <summary>
/// Публичное read-only представление над <see cref="NativeMemoryBuffer"/>:
/// проверяет границы и состояние освобождения при каждом обращении.
/// </summary>
public class NativeReadOnlyView(NativeMemoryBuffer buffer) : IReadOnlyNativeBuffer
{
    /// <summary>
    /// Размер буфера в байтах.
    /// </summary>
    public nuint Length
    {
        get
        {
            ObjectDisposedException.ThrowIf(buffer.IsDisposed, buffer);
            return buffer.Length;
        }
    }

    /// <summary>
    /// Индексированный доступ к байту буфера.
    /// </summary>
    /// <param name="index">Смещение в байтах.</param>
    /// <returns>Значение байта.</returns>
    /// <exception cref="ObjectDisposedException">Если буфер уже освобождён.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="index"/> вне диапазона.</exception>
    public byte this[nuint index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, buffer.Length);
            ObjectDisposedException.ThrowIf(buffer.IsDisposed, buffer);
            return buffer[index];
        }
    }

    public void CopyTo(Span<byte> destination, nuint start, nuint length)
        => buffer.CopyTo(destination, start, length);

    public void CopyTo(Span<byte> destination, int start, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        buffer.CopyTo(destination, (nuint)start, (nuint)length);
    }

    public void CopyTo(Span<byte> destination, nuint length)
        => buffer.CopyTo(destination, 0, length);

    public void CopyTo(Span<byte> destination, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        buffer.CopyTo(destination, 0, (nuint)length);
    }

    public void CopyTo(Span<byte> destination)
        => buffer.CopyTo(destination, 0, (nuint)destination.Length);
}