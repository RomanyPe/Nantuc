namespace Nantuc.Kernel.DeviceSystem;

public partial class Device
{
    public void LoadProgram(ReadOnlySpan<byte> program, ulong loadAddress) 
        => _core.LoadProgram(program, loadAddress);

    public bool TryLoadProgram(ReadOnlySpan<byte> program, ulong loadAddress)
        => _core.TryLoadProgram(program, loadAddress);

    public void LoadData(ReadOnlySpan<byte> program, ulong startAddress, ulong length) 
        => _core.LoadData(program, startAddress, length);

    public bool TryLoadData(ReadOnlySpan<byte> program, ulong startAddress, ulong length)
        => _core.TryLoadData(program, startAddress, length);

    public void ResetMemoryRam() => _core.ResetMemoryRam();
}