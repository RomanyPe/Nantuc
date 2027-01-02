namespace Nantuc.Hosting.Extensions.Emulation.IO;

/// <summary>
/// Источник данных для <see cref="BulkMemoryDevice"/>: предоставляет текущий
/// выбранный массив.
/// </summary>
/// <remarks>
/// Реализация может быть заменена: например, стандартное устройство
/// <see cref="MemoryArraySelectorDevice"/> или пользовательская система выбора
/// массива. <see cref="BulkMemoryDevice"/> не зависит от конкретной реализации.
/// </remarks>
public interface IMemoryArraySelector
{
    /// <summary>
    /// Пытается получить текущий выбранный массив.
    /// </summary>
    /// <param name="array">Выбранный массив либо пустое значение, если массив не выбран.</param>
    /// <returns><see langword="true"/>, если массив выбран; иначе <see langword="false"/>.</returns>
    bool TryGetSelectedArray(out ReadOnlyMemory<byte> array);
}
