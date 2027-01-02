using Nantuc.Hosting.Emulation;

namespace Nantuc.Hosting.Extensions.Emulation.IO;

/// <summary>
/// Адаптер <see cref="DeviceContext"/> к <see cref="IBulkMemoryTarget"/>: позволяет
/// <see cref="BulkMemoryDevice"/> писать блоки непосредственно в ОЗУ устройства.
/// </summary>
/// <remarks>
/// Используется <see cref="DeviceContext.TryLoadData"/>: он пишет байты в ОЗУ,
/// не меняя указатель кучи, поэтому запись можно выполнять из обработчика порта
/// во время исполнения программы. Контекст не потокобезопасен: запись должна
/// выполняться из потока, исполняющего целевое устройство, либо при его остановке.
/// </remarks>
/// <remarks>Создаёт приёмник для ОЗУ указанного устройства.</remarks>
/// <param name="context">Контекст целевого устройства.</param>
public sealed class DeviceContextMemoryTarget(DeviceContext context) : IBulkMemoryTarget
{
    private readonly DeviceContext _context = context ?? throw new ArgumentNullException(nameof(context));

    /// <summary>Контекст целевого устройства.</summary>
    public DeviceContext Context => _context;

    /// <inheritdoc />
    public ulong Length => _context.RamSize;

    /// <inheritdoc />
    public bool TryWrite(ulong address, ReadOnlySpan<byte> data, out string? error)
    {
        try
        {
            return _context.TryLoadData(data, address, (ulong)data.Length, out error);
        }
        catch (Exception ex) when (ex is ObjectDisposedException or ArgumentOutOfRangeException or InvalidOperationException)
        {
            error = ex.Message;
            return false;
        }
    }
}
