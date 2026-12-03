namespace Nantuc.Kernel.BiosSystem;

public partial class Device
{
    /// <summary>
    /// Загружает программу в ОЗУ устройства и инициализирует указатель кучи.
    /// </summary>
    public void LoadProgram(ReadOnlySpan<byte> program, ulong loadAddress)
    {
        ThrowIfDisposed();
        ulong ramLength = _scope.Ram.Length;
        ulong programLength = (ulong)program.Length;

        if (loadAddress > ramLength || programLength > ramLength - loadAddress)
            throw new InvalidOperationException(
                $"Failed to write the program to the address 0x{loadAddress:X}");

        _scope.Ram.LoadProgram(program, loadAddress);
        InitHeap(loadAddress, (ulong)program.Length);
    }

    /// <summary>
    /// Пытается загрузить программу в ОЗУ устройства.
    /// </summary>
    public bool TryLoadProgram(ReadOnlySpan<byte> program, ulong loadAddress)
    {
        if (Volatile.Read(ref _disposed) != 0) return false;

        ulong ramLength = _scope.Ram.Length;
        ulong programLength = (ulong)program.Length;

        if (loadAddress > ramLength || programLength > ramLength - loadAddress)
            return false;

        _scope.Ram.LoadProgram(program, loadAddress);
        InitHeap(loadAddress, (ulong)program.Length);
        return true;
    }

    private void InitHeap(ulong loadAddress, ulong length)
    {
        _scope.Processor.InitHeap(loadAddress, length);
    }

    /// <summary>
    /// Очищает ОЗУ устройства.
    /// </summary>
    public void ResetMemoryRam() => _scope.Ram.ClearMemory();
}