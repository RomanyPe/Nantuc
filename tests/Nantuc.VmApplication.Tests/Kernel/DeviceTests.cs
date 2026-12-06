using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.DeviceSystem;
using Nantuc.Kernel.Managers;

namespace Nantuc.Tests.Kernel;

/// <summary>
/// Публичный контракт <see cref="Device"/>: загрузка программы, запуск,
/// пошаговое исполнение, порты и освобождение ресурсов.
/// </summary>
public class DeviceTests
{
    [Fact]
    public void Run_ExecutesProgramAndReturnsEndProgram()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        using var device = manager.CreateDevice(RamSize.KB1, IProcessorPolicy.Default);
        var program = new ProgramBuilder()
            .EmitImm(OpCode.LDI, 42, RegType.r0)
            .Emit(OpCode.END)
            .ToArray();
        device.LoadProgram(program, 0);

        ProcessorFault fault = device.Run(
            startIndex: 0,
            stepLimit: 100,
            showTimer: false,
            onLaunch: null,
            onEnd: null);

        Assert.Equal(BiosStatus.EndProgram, fault.Status);
        Span<ulong> registers = stackalloc ulong[32];
        device.CopyRegisters(registers);
        Assert.Equal(42UL, registers[(int)RegType.r0]);
    }

    [Fact]
    public void Run_NegativeStepLimit_ThrowsBeforeInitializingDevice()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        using var device = manager.CreateDevice(RamSize.KB1, IProcessorPolicy.Default);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => device.Run(0, stepLimit: -1, showTimer: false, onLaunch: null, onEnd: null));

        Assert.False(device.IsRunning);
        Assert.Equal(0, device.StepCount);
    }

    [Fact]
    public void DebugRun_NegativeArguments_ThrowBeforeInitializingDevice()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        using var device = manager.CreateDevice(RamSize.KB1, IProcessorPolicy.Default);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => device.DebugRun(0, stepLimit: -1, delay: 0, onLaunch: null, onStep: null, onEnd: null));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => device.DebugRun(0, stepLimit: 1, delay: -1, onLaunch: null, onStep: null, onEnd: null));

        Assert.False(device.IsRunning);
    }

    [Fact]
    public void LoadProgram_OutOfBounds_ThrowsInvalidOperationException()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        using var device = manager.CreateDevice(RamSize.KB1, IProcessorPolicy.Default);

        Assert.Throws<InvalidOperationException>(
            () => device.LoadProgram(new byte[8], device.MaxRamSize - 4));
        Assert.False(device.TryLoadProgram(new byte[8], device.MaxRamSize - 4));
    }

    [Fact]
    public void LoadProgram_InitializesHeapAfterProgramEnd()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        using var device = manager.CreateDevice(RamSize.KB1, IProcessorPolicy.Default);
        var program = new ProgramBuilder()
            .EmitImm(OpCode.LDI, 1, RegType.r0)
            .Emit(OpCode.END)
            .ToArray();

        device.LoadProgram(program, 0);

        Span<ulong> registers = stackalloc ulong[32];
        device.CopyRegisters(registers);
        Assert.Equal(24UL, registers[(int)RegType.rHP]);
    }

    [Fact]
    public void StepAndBatchStep_AdvanceProgramAndCountOnlyRunningSteps()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        using var device = manager.CreateDevice(RamSize.KB1, IProcessorPolicy.Default);
        var program = new ProgramBuilder()
            .EmitImm(OpCode.LDI, 7, RegType.r0)
            .Emit(OpCode.END)
            .ToArray();
        device.LoadProgram(program, 0);
        device.RunStep(start: 0, onLaunch: null);

        device.Step();
        Assert.Equal(1, device.StepCount);
        Assert.True(device.IsRunning);

        device.BatchStep(1);

        Assert.False(device.IsRunning);
        Assert.Equal(1, device.StepCount);
        Span<ulong> registers = stackalloc ulong[32];
        device.CopyRegisters(registers);
        Assert.Equal(7UL, registers[(int)RegType.r0]);
    }

    [Fact]
    public void StepDebug_InvokesCallbackBeforeExecutingStep()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        using var device = manager.CreateDevice(RamSize.KB1, IProcessorPolicy.Default);
        var program = new ProgramBuilder()
            .EmitImm(OpCode.LDI, 7, RegType.r0)
            .Emit(OpCode.END)
            .ToArray();
        device.LoadProgram(program, 0);
        device.RunStep(start: 0, onLaunch: null);
        ulong callbackIp = ulong.MaxValue;

        device.StepDebug(snapshot => callbackIp = snapshot.GetRegister(RegType.rIP));

        Assert.Equal(0UL, callbackIp);
        Span<ulong> registers = stackalloc ulong[32];
        device.CopyRegisters(registers);
        Assert.Equal(16UL, registers[(int)RegType.rIP]);
    }

    [Fact]
    public void ReadWritePort_AreBoundsCheckedWithoutThrowing()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        using var device = manager.CreateDevice(RamSize.KB1, IProcessorPolicy.Default);

        device.WritePort(0, 0xAB);
        device.WritePort(100, 0xCD);

        Assert.Equal(0xAB, device.ReadPort(0));
        Assert.Equal(0, device.ReadPort(100));
    }

    [Fact]
    public void RunStep_ThenRun_ThrowsBecausePreviousRunIsStillActive()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        using var device = manager.CreateDevice(RamSize.KB1, IProcessorPolicy.Default);
        device.RunStep(start: 0, onLaunch: null);

        Assert.True(device.IsRunning);
        Assert.Throws<InvalidOperationException>(
            () => device.Run(0, stepLimit: 10, showTimer: false, onLaunch: null, onEnd: null));
    }

    [Fact]
    public void Dispose_IsIdempotentAndSavedReadOnlyViewThrowsObjectDisposed()
    {
        using var manager = new ManagerDevices(PortSize.B64, DevicePortSize.B8);
        var device = manager.CreateDevice(RamSize.KB1, IProcessorPolicy.Default);
        var view = device.NativeReadOnlyBuffer;

        device.Dispose();
        device.Dispose();

        Assert.Throws<ObjectDisposedException>(() => view.Length);
        Assert.Throws<ObjectDisposedException>(() => view[0]);
        Assert.Throws<ObjectDisposedException>(() => device.LoadProgram([], 0));
        Assert.Throws<ObjectDisposedException>(
            () => device.Run(0, stepLimit: 1, showTimer: false, onLaunch: null, onEnd: null));
    }
}
