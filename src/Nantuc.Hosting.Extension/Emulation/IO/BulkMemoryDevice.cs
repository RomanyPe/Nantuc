using Nantuc.Hosting.Emulation;
using Nantuc.Hosting.Emulation.Abstraction;

namespace Nantuc.Hosting.Extensions.Emulation.IO;

/// <summary>
/// Устройство блочной записи: копирует выбранный массив в ОЗУ целевого устройства.
/// </summary>
/// <remarks>
/// <para>
/// Раскладка портов - <see cref="BulkMemoryPortLayout"/>: адрес назначения (0),
/// длина (1), триггер (2) и статус только для чтения (3).
/// </para>
/// <para>
/// Адрес и длина передаются побайтово в один порт: устройство хранит 8 байт
/// в кольцевом буфере и собирает из них little-endian значение (<see cref="ulong"/>).
/// После восьмого байта значение готово; девятый байт перезаписывает младший и т.д.
/// Поэтому для каждого нового значения нужно записать все 8 байт.
/// </para>
/// <para>
/// Запись в порт триггера (любым значением) заставляет устройство само выполнить
/// копирование: массив берётся у <see cref="IMemoryArraySelector"/>, начиная с
/// нулевого элемента, и записывается в ОЗУ через <see cref="IBulkMemoryTarget"/>.
/// Конкретная система выбора массива подменяется через <see cref="Selector"/>.
/// </para>
/// <para>
/// Устройство рассчитано на синхронный вызов из обработчика порта (тот же поток,
/// что исполняет целевую программу), и не является потокобезопасным.
/// </para>
/// </remarks>
public sealed class BulkMemoryDevice : PortControlBase
{
    private readonly IBulkMemoryTarget _target;
    private readonly CyclicByteBuffer _targetAddress = new(BulkMemoryPortLayout.ValueBytes);
    private readonly CyclicByteBuffer _length = new(BulkMemoryPortLayout.ValueBytes);
    private IMemoryArraySelector _selector;

    /// <summary>
    /// Создаёт устройство, пишущее в ОЗУ устройства, представленного контекстом.
    /// </summary>
    /// <param name="target">Контекст целевого устройства.</param>
    /// <param name="selector">Система выбора массива-источника.</param>
    public BulkMemoryDevice(DeviceContext target, IMemoryArraySelector selector)
        : this(new DeviceContextMemoryTarget(target ?? throw new ArgumentNullException(nameof(target))), selector)
    {
    }

    /// <summary>
    /// Создаёт устройство с произвольными приёмником записи и системой выбора массива.
    /// </summary>
    /// <param name="target">Приёмник блочной записи (ОЗУ устройства).</param>
    /// <param name="selector">Система выбора массива-источника.</param>
    public BulkMemoryDevice(IBulkMemoryTarget target, IMemoryArraySelector selector)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _selector = selector ?? throw new ArgumentNullException(nameof(selector));
    }

    /// <summary>Приёмник блочной записи.</summary>
    public IBulkMemoryTarget Target => _target;

    /// <summary>
    /// Система выбора массива. Можно заменить во время работы, чтобы подменить
    /// механизм выбора массива; значение не может быть <see langword="null"/>.
    /// </summary>
    public IMemoryArraySelector Selector
    {
        get => _selector;
        set => _selector = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Текущий адрес назначения, собранный из кольцевого буфера.</summary>
    public ulong TargetAddress => _targetAddress.ReadUInt64LittleEndian();

    /// <summary>Текущая длина блока, собранная из кольцевого буфера.</summary>
    public ulong Length => _length.ReadUInt64LittleEndian();

    /// <summary>Статус последней попытки копирования.</summary>
    public BulkMemoryTransferStatus LastTransferStatus { get; private set; }

    /// <summary>Описание последней ошибки копирования; <see langword="null"/> при успехе.</summary>
    public string? LastError { get; private set; }

    /// <summary>Суммарное количество байт, успешно записанных в ОЗУ.</summary>
    public ulong BytesTransferred { get; private set; }

    /// <summary>Количество запусков копирования (включая неуспешные).</summary>
    public long TransferCount { get; private set; }

    /// <inheritdoc />
    public override byte ReadPort(ulong offset)
    {
        return offset == BulkMemoryPortLayout.Status
            ? (byte)LastTransferStatus
            : (byte)0;
    }

    /// <inheritdoc />
    public override void WakeProcessor() { }

    /// <inheritdoc />
    public override void WritePort(ulong offset, byte value)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        switch (offset)
        {
            case BulkMemoryPortLayout.TargetAddress:
                _targetAddress.Write(value);
                break;

            case BulkMemoryPortLayout.Length:
                _length.Write(value);
                break;

            case BulkMemoryPortLayout.Trigger:
                Transfer();
                break;
        }
    }

    private void Transfer()
    {
        TransferCount++;

        ReadOnlyMemory<byte> source;
        try
        {
            if (!_selector.TryGetSelectedArray(out source))
            {
                SetStatus(BulkMemoryTransferStatus.NoArraySelected,
                    "No memory array is selected.");
                return;
            }
        }
        catch (Exception ex)
        {
            SetStatus(BulkMemoryTransferStatus.WriteFailed,
                $"Memory array selection failed: {ex.Message}");
            return;
        }

        ulong length = Length;
        if (length == 0)
        {
            SetStatus(BulkMemoryTransferStatus.Success, null);
            return;
        }

        if (length > (ulong)source.Length)
        {
            SetStatus(BulkMemoryTransferStatus.SourceOutOfBounds,
                $"Requested {length} bytes, but the selected array contains only {source.Length} bytes.");
            return;
        }

        ulong address = TargetAddress;
        ulong targetLength;
        try
        {
            targetLength = _target.Length;
        }
        catch (Exception ex)
        {
            SetStatus(BulkMemoryTransferStatus.WriteFailed,
                $"Cannot read the target memory size: {ex.Message}");
            return;
        }

        if (address > targetLength || length > targetLength - address)
        {
            SetStatus(BulkMemoryTransferStatus.TargetOutOfBounds,
                $"Block [{address}, {address} + {length}) does not fit into target memory of {targetLength} bytes.");
            return;
        }

        bool written;
        string? error;
        try
        {
            written = _target.TryWrite(address, source.Span[..(int)length], out error);
        }
        catch (Exception ex)
        {
            SetStatus(BulkMemoryTransferStatus.WriteFailed,
                $"Block write failed: {ex.Message}");
            return;
        }

        if (!written)
        {
            SetStatus(BulkMemoryTransferStatus.WriteFailed,
                error ?? "The target rejected the block write.");
            return;
        }

        BytesTransferred += length;
        SetStatus(BulkMemoryTransferStatus.Success, null);
    }

    private void SetStatus(BulkMemoryTransferStatus status, string? error)
    {
        LastTransferStatus = status;
        LastError = error;
    }
}
