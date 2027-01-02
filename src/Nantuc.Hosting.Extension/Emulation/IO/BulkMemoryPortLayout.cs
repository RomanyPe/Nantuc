namespace Nantuc.Hosting.Extensions.Emulation.IO;

/// <summary>
/// Раскладка портов устройства блочной записи <see cref="BulkMemoryDevice"/>.
/// Устройство занимает 8 байт (минимальный размер сектора).
/// </summary>
public static class BulkMemoryPortLayout
{
    /// <summary>Минимальный размер окна портов устройства.</summary>
    public const ulong WindowSize = 8;

    /// <summary>
    /// Адрес назначения в ОЗУ. Значение принимается побайтово: 8 байт little-endian
    /// в кольцевом буфере (9-й байт перезаписывает самый старый).
    /// </summary>
    public const ulong TargetAddress = 0;

    /// <summary>
    /// Длина блока в байтах. Значение принимается побайтово так же, как
    /// <see cref="TargetAddress"/>.
    /// </summary>
    public const ulong Length = 1;

    /// <summary>Запись любого значения запускает копирование выбранного массива в ОЗУ.</summary>
    public const ulong Trigger = 2;

    /// <summary>
    /// Только чтение: статус последней попытки копирования
    /// (<see cref="BulkMemoryTransferStatus"/> в виде байта). Запись игнорируется.
    /// </summary>
    public const ulong Status = 3;

    /// <summary>Количество байт, из которых собираются адрес и длина (размер <see cref="ulong"/>).</summary>
    public const int ValueBytes = 8;

    /// <summary>Псевдоним для <see cref="TargetAddress"/>.</summary>
    public const ulong TargetAddressPort = TargetAddress;

    /// <summary>Псевдоним для <see cref="Length"/>.</summary>
    public const ulong LengthPort = Length;

    /// <summary>Псевдоним для <see cref="Trigger"/>.</summary>
    public const ulong TriggerPort = Trigger;

    /// <summary>Псевдоним для <see cref="Status"/>.</summary>
    public const ulong StatusPort = Status;
}
