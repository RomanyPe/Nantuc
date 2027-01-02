namespace Nantuc.Hosting.Extensions.Emulation.IO;

/// <summary>
/// Раскладка портов устройства выбора массива <see cref="MemoryArraySelectorDevice"/>.
/// Устройство занимает 8 байт (минимальный размер сектора).
/// </summary>
public static class ArraySelectorPortLayout
{
    /// <summary>Минимальный размер окна портов устройства.</summary>
    public const ulong WindowSize = 8;

    /// <summary>
    /// Входные данные: в режиме ID - 4 байта little-endian кольцевого буфера,
    /// в режиме имени - очередной байт UTF-8 имени массива.
    /// </summary>
    public const ulong Data = 0;

    /// <summary>Запись любого значения применяет выборку по накопленным данным.</summary>
    public const ulong Commit = 1;

    /// <summary>
    /// Режим ввода: <see cref="IdMode"/> - выбор по числовому ID,
    /// любое другое значение - выбор по имени. Запись сбрасывает входной буфер.
    /// </summary>
    public const ulong Mode = 2;

    /// <summary>Запись любого значения сбрасывает ввод, выбор и возвращает режим ID.</summary>
    public const ulong Reset = 3;

    /// <summary>
    /// Только чтение: 0 - массив не выбран, 1 - выбран, 2 - последняя попытка
    /// выбора завершилась ошибкой. Запись игнорируется.
    /// </summary>
    public const ulong Status = 4;

    /// <summary>Режим выбора по ID.</summary>
    public const byte IdMode = 0;

    /// <summary>Режим выбора по имени (UTF-8).</summary>
    public const byte NameMode = 1;

    /// <summary>Количество байт, из которых собирается ID.</summary>
    public const int ValueBytes = 4;

    /// <summary>Максимальная длина имени массива, принимаемая через порты, в байтах UTF-8.</summary>
    public const int MaxNameBytes = 256;

    /// <summary>Статус: массив не выбран.</summary>
    public const byte StatusNone = 0;

    /// <summary>Статус: массив выбран.</summary>
    public const byte StatusSelected = 1;

    /// <summary>Статус: последняя попытка выбора завершилась ошибкой.</summary>
    public const byte StatusError = 2;
}
