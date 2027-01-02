using Nantuc.Hosting.Emulation.Abstraction;
using System.Text;

namespace Nantuc.Hosting.Extensions.Emulation.IO;

/// <summary>
/// Устройство выбора массива-источника для <see cref="BulkMemoryDevice"/>.
/// </summary>
/// <remarks>
/// <para>
/// Хранит реестр массивов, зарегистрированных хостом. Массив можно зарегистрировать
/// с автоматически выданным ID (начиная с 0) и/или с именем. Текущий массив
/// выбирается либо программно (<see cref="TrySelect(uint)"/>,
/// <see cref="TrySelect(string)"/>), либо через порты устройства
/// (<see cref="ArraySelectorPortLayout"/>): по ID или по имени в UTF-8.
/// </para>
/// <para>
/// Устройство реализует <see cref="IMemoryArraySelector"/>, поэтому
/// <see cref="BulkMemoryDevice"/> может получать выбранный массив напрямую.
/// Вместо этого устройства можно подставить любую другую реализацию
/// <see cref="IMemoryArraySelector"/>.
/// </para>
/// </remarks>
public sealed class MemoryArraySelectorDevice : PortControlBase, IMemoryArraySelector
{
    private readonly object _sync = new();
    private readonly Dictionary<uint, MemoryArrayEntry> _arraysById = new();
    private readonly Dictionary<string, uint> _idsByName = new(StringComparer.Ordinal);
    private readonly CyclicByteBuffer _idBuffer = new(ArraySelectorPortLayout.ValueBytes);
    private readonly List<byte> _nameBuffer = new();

    private uint? _selectedId;
    private byte _mode = ArraySelectorPortLayout.IdMode;
    private byte _status = ArraySelectorPortLayout.StatusNone;
    private string? _lastError;

    private readonly record struct MemoryArrayEntry(
        string? Name,
        ReadOnlyMemory<byte> Array);

    /// <summary>Количество зарегистрированных массивов.</summary>
    public int Count
    {
        get
        {
            lock (_sync)
                return _arraysById.Count;
        }
    }

    /// <summary>ID выбранного массива; <see langword="null"/>, если массив не выбран.</summary>
    public uint? SelectedId
    {
        get
        {
            lock (_sync)
                return _selectedId;
        }
    }

    /// <summary>Имя выбранного массива; <see langword="null"/>, если имя не задано или массив не выбран.</summary>
    public string? SelectedName
    {
        get
        {
            lock (_sync)
                return _selectedId is uint id && _arraysById.TryGetValue(id, out MemoryArrayEntry entry)
                    ? entry.Name
                    : null;
        }
    }

    /// <summary>Описание последней ошибки выбора; <see langword="null"/>, если ошибки нет.</summary>
    public string? LastError
    {
        get
        {
            lock (_sync)
                return _lastError;
        }
    }

    /// <summary>
    /// Регистрирует массив с автоматически выданным ID (первый свободный ID,
    /// начиная с 0).
    /// </summary>
    /// <param name="array">Данные массива.</param>
    /// <param name="name">Необязательное уникальное имя для выбора по имени.</param>
    /// <returns>Выданный ID массива.</returns>
    /// <exception cref="ArgumentException">Имя уже занято другим массивом.</exception>
    public uint RegisterArray(ReadOnlyMemory<byte> array, string? name = null)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        name = NormalizeName(name);

        lock (_sync)
        {
            if (name != null && _idsByName.ContainsKey(name))
                throw new ArgumentException($"A memory array named '{name}' is already registered.", nameof(name));

            uint id = 0;
            while (_arraysById.ContainsKey(id))
                id++;

            AddEntry(id, name, array);
            return id;
        }
    }

    /// <summary>
    /// Пытается зарегистрировать массив с указанным ID.
    /// </summary>
    /// <param name="id">ID массива.</param>
    /// <param name="array">Данные массива.</param>
    /// <param name="name">Необязательное уникальное имя для выбора по имени.</param>
    /// <returns><see langword="true"/>, если массив зарегистрирован; иначе <see langword="false"/>
    /// (ID или имя уже заняты).</returns>
    public bool TryRegisterArray(uint id, ReadOnlyMemory<byte> array, string? name = null)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        name = NormalizeName(name);

        lock (_sync)
        {
            if (_arraysById.ContainsKey(id))
                return false;
            if (name != null && _idsByName.ContainsKey(name))
                return false;

            AddEntry(id, name, array);
            return true;
        }
    }

    /// <summary>
    /// Удаляет массив из реестра. Если удалён выбранный массив, выбор сбрасывается.
    /// </summary>
    /// <param name="id">ID массива.</param>
    /// <returns><see langword="true"/>, если массив был зарегистрирован и удалён.</returns>
    public bool UnregisterArray(uint id)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        lock (_sync)
        {
            if (!_arraysById.TryGetValue(id, out MemoryArrayEntry entry))
                return false;

            _arraysById.Remove(id);
            if (entry.Name != null)
                _idsByName.Remove(entry.Name);

            if (_selectedId == id)
            {
                _selectedId = null;
                _status = ArraySelectorPortLayout.StatusNone;
                _lastError = null;
            }

            return true;
        }
    }

    /// <summary>
    /// Выбирает массив по ID. Если ID не найден, выбор сбрасывается.
    /// </summary>
    /// <param name="id">ID массива.</param>
    /// <returns><see langword="true"/>, если массив выбран.</returns>
    public bool TrySelect(uint id)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        lock (_sync)
        {
            if (!_arraysById.ContainsKey(id))
            {
                _selectedId = null;
                _status = ArraySelectorPortLayout.StatusError;
                _lastError = $"Memory array with id {id} is not registered.";
                return false;
            }

            _selectedId = id;
            _status = ArraySelectorPortLayout.StatusSelected;
            _lastError = null;
            return true;
        }
    }

    /// <summary>
    /// Выбирает массив по имени. Если имя не найдено, выбор сбрасывается.
    /// </summary>
    /// <param name="name">Имя массива.</param>
    /// <returns><see langword="true"/>, если массив выбран.</returns>
    public bool TrySelect(string name)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(name);

        lock (_sync)
        {
            if (!_idsByName.TryGetValue(name, out uint id))
            {
                _selectedId = null;
                _status = ArraySelectorPortLayout.StatusError;
                _lastError = $"Memory array named '{name}' is not registered.";
                return false;
            }

            _selectedId = id;
            _status = ArraySelectorPortLayout.StatusSelected;
            _lastError = null;
            return true;
        }
    }

    /// <summary>Сбрасывает текущий выбор массива.</summary>
    public void ClearSelection()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        lock (_sync)
        {
            _selectedId = null;
            _status = ArraySelectorPortLayout.StatusNone;
            _lastError = null;
        }
    }

    /// <inheritdoc />
    public bool TryGetSelectedArray(out ReadOnlyMemory<byte> array)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        lock (_sync)
        {
            if (_selectedId is uint id && _arraysById.TryGetValue(id, out MemoryArrayEntry entry))
            {
                array = entry.Array;
                return true;
            }

            array = default;
            return false;
        }
    }

    /// <inheritdoc />
    public override byte ReadPort(ulong offset)
    {
        if (offset != ArraySelectorPortLayout.Status)
            return 0;

        lock (_sync)
            return _status;
    }

    /// <inheritdoc />
    public override void WakeProcessor() { }

    /// <inheritdoc />
    public override void WritePort(ulong offset, byte value)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        lock (_sync)
        {
            switch (offset)
            {
                case ArraySelectorPortLayout.Data:
                    if (_mode == ArraySelectorPortLayout.IdMode)
                    {
                        _idBuffer.Write(value);
                    }
                    else if (_nameBuffer.Count < ArraySelectorPortLayout.MaxNameBytes)
                    {
                        _nameBuffer.Add(value);
                    }
                    break;

                case ArraySelectorPortLayout.Commit:
                    CommitSelection();
                    break;

                case ArraySelectorPortLayout.Mode:
                    _mode = value == ArraySelectorPortLayout.IdMode
                        ? ArraySelectorPortLayout.IdMode
                        : ArraySelectorPortLayout.NameMode;
                    _idBuffer.Reset();
                    _nameBuffer.Clear();
                    break;

                case ArraySelectorPortLayout.Reset:
                    _mode = ArraySelectorPortLayout.IdMode;
                    _idBuffer.Reset();
                    _nameBuffer.Clear();
                    _selectedId = null;
                    _status = ArraySelectorPortLayout.StatusNone;
                    _lastError = null;
                    break;
            }
        }
    }

    private void CommitSelection()
    {
        if (_mode == ArraySelectorPortLayout.IdMode)
        {
            uint id = _idBuffer.ReadUInt32LittleEndian();
            if (_arraysById.ContainsKey(id))
            {
                _selectedId = id;
                _status = ArraySelectorPortLayout.StatusSelected;
                _lastError = null;
            }
            else
            {
                _selectedId = null;
                _status = ArraySelectorPortLayout.StatusError;
                _lastError = $"Memory array with id {id} is not registered.";
            }
            return;
        }

        if (_nameBuffer.Count == 0)
        {
            _selectedId = null;
            _status = ArraySelectorPortLayout.StatusError;
            _lastError = "Memory array name is empty.";
            return;
        }

        string name = Encoding.UTF8.GetString(_nameBuffer.ToArray());
        _nameBuffer.Clear();

        if (_idsByName.TryGetValue(name, out uint nameId))
        {
            _selectedId = nameId;
            _status = ArraySelectorPortLayout.StatusSelected;
            _lastError = null;
        }
        else
        {
            _selectedId = null;
            _status = ArraySelectorPortLayout.StatusError;
            _lastError = $"Memory array named '{name}' is not registered.";
        }
    }

    private void AddEntry(uint id, string? name, ReadOnlyMemory<byte> array)
    {
        _arraysById.Add(id, new MemoryArrayEntry(name, array));
        if (name != null)
            _idsByName.Add(name, id);
    }

    private static string? NormalizeName(string? name)
        => string.IsNullOrEmpty(name) ? null : name;

    /// <inheritdoc />
    protected override void OnDispose()
    {
        lock (_sync)
        {
            _arraysById.Clear();
            _idsByName.Clear();
            _nameBuffer.Clear();
            _idBuffer.Reset();
            _selectedId = null;
        }
    }
}
