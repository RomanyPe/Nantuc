namespace Nantuc.Hosting.Extensions.Emulation.IO;

/// <summary>
/// Приёмник блочной записи для <see cref="BulkMemoryDevice"/>.
/// Представляет ОЗУ устройства, в которое устройство блочной записи пишет само.
/// </summary>
public interface IBulkMemoryTarget
{
    /// <summary>Размер целевой памяти в байтах.</summary>
    ulong Length { get; }

    /// <summary>
    /// Пытается записать блок байтов по указанному адресу.
    /// </summary>
    /// <param name="address">Адрес начала записи.</param>
    /// <param name="data">Записываемые байты.</param>
    /// <param name="error">Описание ошибки, если запись не удалась; иначе <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если блок записан; иначе <see langword="false"/>.</returns>
    bool TryWrite(ulong address, ReadOnlySpan<byte> data, out string? error);
}
