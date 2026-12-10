namespace Nantuc.Kernel.DeviceSystem;

public partial class Device
{
    public void LoadProgram(ReadOnlySpan<byte> program, ulong loadAddress) 
        => _core.LoadProgram(program, loadAddress);

    public bool TryLoadProgram(ReadOnlySpan<byte> program, ulong loadAddress)
        => _core.TryLoadProgram(program, loadAddress);
    public void ResetMemoryRam() => _core.ResetMemoryRam();
}