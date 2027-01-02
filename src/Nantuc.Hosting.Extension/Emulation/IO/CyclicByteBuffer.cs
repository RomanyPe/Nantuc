namespace Nantuc.Hosting.Extensions.Emulation.IO;

/// <summary>
/// Кольцевой буфер байтов для побайтового приёма значения через один порт.
/// </summary>
/// <remarks>
/// Каждая запись помещает байт в следующую позицию. Когда буфер заполнен,
/// очередной байт перезаписывает самый старый. Значение читается как
/// little-endian: первый записанный байт является младшим.
/// </remarks>
internal sealed class CyclicByteBuffer
{
    private readonly byte[] _bytes;
    private int _next;

    public CyclicByteBuffer(int size)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, sizeof(ulong));
        _bytes = new byte[size];
    }

    /// <summary>Количество байтов в буфере.</summary>
    public int Size => _bytes.Length;

    /// <summary>Записывает очередной байт, сдвигая позицию записи по кругу.</summary>
    public void Write(byte value)
    {
        _bytes[_next] = value;
        _next++;
        if (_next == _bytes.Length)
            _next = 0;
    }

    /// <summary>Собирает little-endian значение из всех байтов буфера.</summary>
    public ulong ReadUInt64LittleEndian()
    {
        ulong value = 0;
        for (int i = 0; i < _bytes.Length; i++)
            value |= (ulong)_bytes[i] << (i * 8);
        return value;
    }

    /// <summary>Собирает little-endian 32-битное значение из байтов буфера.</summary>
    public uint ReadUInt32LittleEndian() => (uint)ReadUInt64LittleEndian();

    /// <summary>Очищает буфер и возвращает позицию записи к началу.</summary>
    public void Reset()
    {
        Array.Clear(_bytes);
        _next = 0;
    }
}
