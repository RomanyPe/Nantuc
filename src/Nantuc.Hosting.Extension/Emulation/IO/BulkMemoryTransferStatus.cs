namespace Nantuc.Hosting.Extensions.Emulation.IO;

/// <summary>
/// Статус последней попытки блочной записи <see cref="BulkMemoryDevice"/>.
/// </summary>
public enum BulkMemoryTransferStatus : byte
{
    /// <summary>Копирование ещё не запускалось либо статус сброшен.</summary>
    None = 0,

    /// <summary>Блок успешно записан в ОЗУ.</summary>
    Success = 1,

    /// <summary>Массив не выбран: селектор не предоставил данные.</summary>
    NoArraySelected = 2,

    /// <summary>Запрошенная длина превышает размер выбранного массива.</summary>
    SourceOutOfBounds = 3,

    /// <summary>Адрес и длина выходят за границы целевой памяти.</summary>
    TargetOutOfBounds = 4,

    /// <summary>Целевая память отклонила запись или операция завершилась ошибкой.</summary>
    WriteFailed = 5,
}
