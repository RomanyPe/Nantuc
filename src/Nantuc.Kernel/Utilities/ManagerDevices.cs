using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.BiosSystem;
using Nantuc.Kernel.ControllersData;
using System.Diagnostics.CodeAnalysis;

namespace Nantuc.Kernel.Utilities;

/// <summary>
/// Реестр устройств эмулятора: выделяет секторы портов, присваивает идентификаторы,
/// поддерживает переиспользование освобождённых слотов.
/// </summary>
/// <remarks>
/// <para>
/// Ёмкость реестра ограничена <see cref="PortBus.SectorCount"/>: каждому устройству
/// требуется собственный сектор портов. Идентификаторы выдаются монотонно и
/// переиспользуются вместе со слотами (освобождённый слот хранит свой <c>Id</c>).
/// </para>
/// <para>
/// Потокобезопасность операций не гарантируется; предполагается использование из
/// одного потока-координатора. Гарантируется лишь идемпотентность <see cref="Dispose"/>:
/// повторный (в т.ч. конкурентный) вызов безопасен.
/// </para>
/// <para>
/// Все публичные члены (кроме самого <see cref="Dispose"/>) после <see cref="Dispose"/>
/// бросают <see cref="ObjectDisposedException"/>.
/// </para>
/// </remarks>
public class ManagerDevices : IDisposable
{
    private sealed class DeviceEntry
    {
        public int Id;
        public string? Name;
        public uint Sector;
        public IPortController? Device;
        public bool IsFreed;

        public DeviceInfo CreateInfo() => new(Id, Sector, Name);

        public bool IsValid => !IsFreed && Device != null;
    }

    private readonly Dictionary<int, DeviceEntry> _devices;
    private readonly int _count;
    private readonly PortBus _portBus;
    private readonly Lock _disposeLock = new();
    private int _nextId = 0;
    private volatile bool _disposed = false;
    private int _liveCount;
    private bool _isDirty;

    /// <summary>
    /// Шина портов только для чтения/записи портов. Регистрация устройств
    /// выполняется исключительно через <see cref="TryAddDevice"/>/<see cref="RemoveDevice"/>.
    /// </summary>
    public PortBus PortBus
    {
        get
        {
            ThrowIfDisposed();
            return _portBus;
        }
    }

    public ManagerDevices(PortSize ports, DevicePortSize portsOnDev)
    {
        _portBus = new PortBus(ports, portsOnDev);
        _devices = new((int)_portBus.SectorCount);
        _count = (int)_portBus.SectorCount;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    /// <summary>
    /// Количество живых (не освобождённых) устройств в реестре.
    /// </summary>
    public int Count
    {
        get
        {
            ThrowIfDisposed();
            if (!_isDirty) return _liveCount;
            int n = 0;
            foreach (var e in _devices.Values)
                if (e.IsValid) n++;
            _liveCount = n;
            _isDirty = false;
            return _liveCount;
        }
    }

    /// <summary>
    /// Создаёт новое вычислительное устройство с собственной ОЗУ и процессором.
    /// </summary>
    public Device CreateDevice(
        RamSize size,
        IProcessorPolicy processorFaultPolicy)
    {
        ThrowIfDisposed();
        return new Device(_portBus, size, processorFaultPolicy);
    }

    private DeviceEntry? FindEntry(int id)
    {
        if (id < 0 || id >= _count) return null;
        return _devices.TryGetValue(id, out var e) ? e : null;
    }

    private DeviceEntry? FindValid(int id)
    {
        var e = FindEntry(id);
        return e != null && e.IsValid ? e : null;
    }

    private DeviceEntry? FindFreeSlot()
    {
        foreach (var e in _devices.Values)
            if (e.IsFreed) return e;
        return null;
    }

    /// <summary>
    /// Возвращает снимок информации обо всех живых устройствах.
    /// </summary>
    public IReadOnlyList<DeviceInfo> GetAllDevices()
    {
        ThrowIfDisposed();
        List<DeviceInfo> res = [];
        foreach (var e in _devices.Values)
        {
            if (!e.IsValid) continue;
            res.Add(e.CreateInfo());
        }
        res.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        return res;
    }

    /// <summary>
    /// Возвращает контроллер живого устройства по идентификатору.
    /// </summary>
    public IPortController? GetDevice(int id)
    {
        ThrowIfDisposed();
        return FindValid(id)?.Device;
    }

    /// <summary>
    /// Пытается получить контроллер живого устройства, приведённый к типу <typeparamref name="T"/>.
    /// </summary>
    public bool TryGetDevice<T>(int id, [NotNullWhen(true)] out T? device)
        where T : class, IPortController
    {
        ThrowIfDisposed();
        if (FindValid(id)?.Device is T t)
        {
            device = t;
            return true;
        }
        device = null;
        return false;
    }

    /// <summary>
    /// Пытается добавить устройство в реестр, закрепив за ним указанный сектор портов.
    /// </summary>
    /// <exception cref="ObjectDisposedException">
    /// Реестр уже освобождён. Переданный <paramref name="device"/> при этом освобождается.
    /// </exception>
    /// <param name="device">при отказе если <see cref="IdState"/> не <see cref="IdState.Valid"/> 
    /// <paramref name="device"/> всегда вызывает очистку ресурсов
    /// </param>
    public IdState TryAddDevice(
        IPortController device,
        string? name,
        uint sector, out int id)
    {
        ArgumentNullException.ThrowIfNull(device);
        // Реестр освобождён: слот не будет выделен, поэтому устройство
        // освобождаем сами, чтобы не оставить его в подвешенном состоянии.
        if (_disposed)
        {
            device.Dispose();
            throw new ObjectDisposedException(nameof(ManagerDevices));
        }

        if (Count >= _count)
        {
            device.Dispose();
            id = -1;
            return IdState.NotAssigned;
        }

        if (!_portBus.IsFreeSector(sector))
        {
            device.Dispose();
            id = -2;
            return IdState.OutOfRange;
        }

        var slot = FindFreeSlot();
        if (slot == null && _nextId >= _count)
        {
            device.Dispose();
            id = -3;
            return IdState.NoFreeSlot;
        }

        if (!_portBus.RegisterDevice(device, sector))
        {
            device.Dispose();
            id = -4;
            return IdState.Rejected;
        }

        _isDirty = true;
        if (slot != null)
        {
            slot.Name = name;
            slot.Sector = sector;
            slot.Device = device;
            slot.IsFreed = false;
            id = slot.Id;
            return IdState.Valid;
        }

        int newId = _nextId++;
        _devices[newId] = new DeviceEntry
        {
            Id = newId,
            Name = name,
            Sector = sector,
            Device = device,
            IsFreed = false,
        };
        id = newId;
        return IdState.Valid;
    }

    /// <summary>
    /// Снимает устройство с регистрации: освобождает его сектор портов,
    /// освобождает контроллер и помечает слот как свободный (с сохранением <c>Id</c>).
    /// </summary>
    public bool RemoveDevice(int id)
    {
        ThrowIfDisposed();
        var e = FindValid(id);
        if (e == null) return false;
        _isDirty = true;
        _portBus.UnregisterDevice(e.Sector);
        e.Device?.Dispose();
        e.Device = null;
        e.Name = null;
        e.IsFreed = true;
        return true;
    }

    /// <summary>
    /// Переводит живое устройство на новый сектор портов.
    /// </summary>
    public bool ChangeSector(int id, uint newSector)
    {
        ThrowIfDisposed();
        var e = FindValid(id);
        if (e == null) return false;
        if (newSector >= _portBus.SectorCount) return false;

        if (!_portBus.RegisterDevice(e.Device!, newSector)) return false;

        _portBus.UnregisterDevice(e.Sector);
        e.Sector = newSector;
        return true;
    }

    /// <summary>
    /// Освобождает все зарегистрированные контроллеры и очищает реестр.
    /// </summary>
    /// <remarks>Повторный и конкурентный вызовы безопасны (идемпотентно).</remarks>
    public void Dispose()
    {
        lock (_disposeLock)
        {
            if (_disposed) return;
            _disposed = true;

            _isDirty = true;
            for (uint i = 0; i < _portBus.SectorCount; i++)
                _portBus.UnregisterDevice(i);

            foreach (var e in _devices.Values)
            {
                e.Device?.Dispose();
                e.Device = null;
                e.Name = null;
                e.IsFreed = true;
            }
            _devices.Clear();
            _nextId = 0;
        }
        GC.SuppressFinalize(this);
    }
}