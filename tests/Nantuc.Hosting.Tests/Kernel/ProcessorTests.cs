using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.PortBusSystem;
using Nantuc.Kernel.ProcessorSystem;
using Nantuc.Kernel.RamSystem;

namespace Nantuc.Tests.Kernel;

/// <summary>
/// Прямые тесты исполнения инструкций <see cref="Processor"/>: арифметика,
/// память, стек, ветвления, сбои и снимки состояния.
/// </summary>
/// <remarks>
/// <para>
/// После перехода <see cref="MemoryBus"/> на Try-паттерн:
/// </para>
/// <list type="bullet">
///   <item><description>
///     <c>TryRead*</c>/<c>TryWrite*</c> возвращают <c>bool</c>, значение — через
///     <c>out</c>-параметр.
///   </description></item>
///   <item><description>
///     Выравнивание адреса больше не проверяется в runtime — это контракт
///     вызывающего кода, зафиксированный через <see cref="System.Diagnostics.Debug.Assert"/>.
///     Поэтому тесты, ожидавшие <see cref="BiosStatus.AlignmentFault"/> от процессора,
///     удалены: в Release такой доступ проходит без ошибки, а в Debug роняет
///     процесс на assert.
///   </description></item>
///   <item><description>
///     Runtime-ошибки <c>Try*</c> (сейчас — только <see cref="BiosStatus.SegmentationFault"/>
///     при выходе за границы ОЗУ) по-прежнему поднимаются через
///     <see cref="MemoryBus.UpdateAndReadStatus"/> и попадают в
///     <see cref="ProcessorFault"/>.
///   </description></item>
/// </list>
/// </remarks>
public class ProcessorTests
{
	private static Processor CreateProcessor(MemoryBus ram)
		=> new(ram, new PortBus(PortSize.B64, DevicePortSize.B8), IProcessorPolicy.Default);

	[Fact]
	public void LdiMovAdd_ExecuteAndUpdateRegisters()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.LDI, 10, RegType.r0)
			.EmitImm(OpCode.LDI, 32, RegType.r1)
			.Emit(OpCode.MOV, RegType.r2, RegType.r0)
			.Emit(OpCode.ADD, RegType.r2, RegType.r1)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.EndProgram, fault.Status);
		Assert.Equal(10UL, KernelTestHelpers.GetRegister(processor, RegType.r0));
		Assert.Equal(32UL, KernelTestHelpers.GetRegister(processor, RegType.r1));
		Assert.Equal(42UL, KernelTestHelpers.GetRegister(processor, RegType.r2));
		Assert.False(processor.IsRunning);
	}

	[Fact]
	public void StoreAndLoad_RoundTripThroughMemoryBus()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		const ulong value = 0x1122_3344_5566_7788;
		const ulong address = 0x100;
		var program = new ProgramBuilder()
			.EmitImm(OpCode.LDI, value, RegType.r0)
			.EmitImm(OpCode.STORE, address, RegType.r0, size: OpCodeSize.S64)
			.EmitImm(OpCode.LOAD, address, RegType.r1, size: OpCodeSize.S64)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.EndProgram, fault.Status);
		Assert.Equal(value, KernelTestHelpers.GetRegister(processor, RegType.r1));

		Assert.True(ram.TryReadInt64LE(address, out ulong storedValue));
		Assert.Equal(value, storedValue);
	}

	[Fact]
	public void Store_OutOfBounds_ReportsSegmentationFaultWithContext()
	{
		// Заменяет удалённый тест на misaligned STORE: остаётся единственный
		// runtime-detectable сбой доступа к памяти — выход за границы ОЗУ.
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.LDI, 1, RegType.r0)
			.EmitImm(OpCode.STORE, ram.Length, RegType.r0, size: OpCodeSize.S64)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.SegmentationFault, fault.Status);
		Assert.Equal(ram.Length, fault.FaultData);
		Assert.Equal(OpCode.STORE, fault.OpCode);
	}

	[Fact]
	public void UnknownOpCode_ReportsNotImplementedAndSnapshotDoesNotThrow()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		uint unknown = 0xFE;
		ram.WriteBytes(new ProgramBuilder().EmitWord(unknown).ToArray(), 0);
		processor.LaunchProgram(0);

		ProcessorSnapshot snapshot = processor.CurrentProcessorSnapshot;
		Assert.Equal(unknown, snapshot.RawInstruction);
		Assert.Equal((OpCode)unknown, snapshot.OpCode);
		Assert.Equal(BiosStatus.Success, snapshot.FetchStatus);

		processor.Step();

		ProcessorFault fault = processor.GetDiagnosticData();
		Assert.Equal(BiosStatus.NotImplementedOpCode, fault.Status);
		Assert.Equal((ulong)unknown, fault.FaultData);
		Assert.Equal((OpCode)unknown, fault.OpCode);
		Assert.Equal(0UL, fault.InstructionPointer);
	}

	[Theory]
	[InlineData(5UL, 5UL, true)]
	[InlineData(5UL, 6UL, false)]
	public void Jz_DependsOnZeroFlag(ulong left, ulong right, bool shouldBranch)
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		byte[] program = BuildBranchProgram(OpCode.JZ, left, right);
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.EndProgram, fault.Status);
		Assert.Equal(shouldBranch ? 0UL : 1UL,
			KernelTestHelpers.GetRegister(processor, RegType.r2));
	}

	[Theory]
	[InlineData(OpCode.JG, 7UL, 3UL, true)]
	[InlineData(OpCode.JG, 3UL, 7UL, false)]
	[InlineData(OpCode.JL, 3UL, 7UL, true)]
	[InlineData(OpCode.JL, 7UL, 3UL, false)]
	[InlineData(OpCode.JA, ulong.MaxValue, 1UL, true)]
	[InlineData(OpCode.JA, 1UL, ulong.MaxValue, false)]
	[InlineData(OpCode.JB, 1UL, ulong.MaxValue, true)]
	[InlineData(OpCode.JB, ulong.MaxValue, 1UL, false)]
	[InlineData(OpCode.JL, 0x8000_0000_0000_0000UL, 0x7FFF_FFFF_FFFF_FFFFUL, true)]
	[InlineData(OpCode.JG, 0x8000_0000_0000_0000UL, 0x7FFF_FFFF_FFFF_FFFFUL, false)]
	[InlineData(OpCode.JA, 0x8000_0000_0000_0000UL, 0x7FFF_FFFF_FFFF_FFFFUL, true)]
	[InlineData(OpCode.JB, 0x8000_0000_0000_0000UL, 0x7FFF_FFFF_FFFF_FFFFUL, false)]
	public void ConditionalBranches_UseSignedAndUnsignedFlagSemantics(
		OpCode branch,
		ulong left,
		ulong right,
		bool shouldBranch)
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		byte[] program = BuildBranchProgram(branch, left, right);
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.EndProgram, fault.Status);
		Assert.Equal(shouldBranch ? 0UL : 1UL,
			KernelTestHelpers.GetRegister(processor, RegType.r2));
	}

	[Fact]
	public void PushAndPop_RoundTripAndRestoreStackPointer()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.LDI, 42, RegType.r0)
			.Emit(OpCode.PUSH, RegType.r0)
			.Emit(OpCode.POP, RegType.r1)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.EndProgram, fault.Status);
		Assert.Equal(42UL, KernelTestHelpers.GetRegister(processor, RegType.r1));
		Assert.Equal(ram.Length, KernelTestHelpers.GetRegister(processor, RegType.rSP));
	}

	[Fact]
	public void CallAndRet_ReturnToCallerAndContinue()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var builder = new ProgramBuilder();
		int callImmediate = builder.EmitImmOffset(OpCode.CALL, 0);
		builder.Emit(OpCode.END);
		int functionAddress = builder.Position;
		builder.PatchUInt64(callImmediate, (ulong)functionAddress);
		builder.EmitImm(OpCode.LDI, 7, RegType.r0);
		builder.Emit(OpCode.RET);
		ram.WriteBytes(builder.ToArray(), 0);
		processor.LaunchProgram(0);

		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.EndProgram, fault.Status);
		Assert.Equal(7UL, KernelTestHelpers.GetRegister(processor, RegType.r0));
		Assert.Equal(ram.Length, KernelTestHelpers.GetRegister(processor, RegType.rSP));
	}

	[Fact]
	public void Ret_OnEmptyStack_ReportsStackUnderflow()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		ram.WriteBytes([(byte)OpCode.RET, 0, 0, 0], 0);
		processor.LaunchProgram(0);

		processor.Step();

		ProcessorFault fault = processor.GetDiagnosticData();
		Assert.Equal(BiosStatus.StackUnderflow, fault.Status);
		Assert.Equal(4UL, fault.FaultData);
		Assert.Equal(OpCode.RET, fault.OpCode);
	}

	[Fact]
	public void Push_WhenStackCollidesWithHeap_ReportsSegmentationFault()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.LDI, 1, RegType.r0)
			.Emit(OpCode.PUSH, RegType.r0)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);
		processor.InitRegHP(ram.Length - 4);

		processor.Step();
		processor.Step();

		ProcessorFault fault = processor.GetDiagnosticData();
		Assert.Equal(BiosStatus.SegmentationFault, fault.Status);
		Assert.Equal(ram.Length - 8, fault.FaultData);
		Assert.Equal(16UL, fault.InstructionPointer);
	}

	[Fact]
	public void Push_OutOfBounds_ReportsSegmentationFault()
	{
		// Runtime-detectable сбой стека: sp уходит за границу ОЗУ.
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.LDI, 1, RegType.r0)
			.Emit(OpCode.PUSH, RegType.r0)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);
		processor.InitRegHP(ram.Length - 4);

		processor.Step();
		processor.Step();

		ProcessorFault fault = processor.GetDiagnosticData();
		Assert.Equal(BiosStatus.SegmentationFault, fault.Status);
		Assert.Equal(OpCode.PUSH, fault.OpCode);
	}

	[Fact]
	public void DivByZero_ReportsDivOnZero()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.LDI, 10, RegType.r0)
			.EmitImm(OpCode.LDI, 0, RegType.r1)
			.Emit(OpCode.DIV, RegType.r0, RegType.r1)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.DivOnZero, fault.Status);
		Assert.Equal(32UL, fault.InstructionPointer);
		Assert.Equal(OpCode.DIV, fault.OpCode);
	}

	[Fact]
	public void EndProgram_StopsProcessorImmediately()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		ram.WriteBytes([(byte)OpCode.END, 0, 0, 0], 0);
		processor.LaunchProgram(0);

		processor.Step();

		ProcessorFault fault = processor.GetDiagnosticData();
		Assert.Equal(BiosStatus.EndProgram, fault.Status);
		Assert.Equal(OpCode.END, fault.OpCode);
		Assert.False(processor.IsRunning);
	}

	[Theory]
	[InlineData(BiosStatus.SegmentationFault)]
	[InlineData(BiosStatus.DivOnZero)]
	[InlineData(BiosStatus.StackUnderflow)]
	[InlineData(BiosStatus.EndProgram)]
	public void Abort_ReturnsRequestedStatusAndStops(BiosStatus status)
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.ABORT, (ulong)status)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		processor.Step();

		ProcessorFault fault = processor.GetDiagnosticData();
		Assert.Equal(status, fault.Status);
		Assert.Equal(OpCode.ABORT, fault.OpCode);
		Assert.Equal(0UL, fault.InstructionPointer);
		Assert.False(processor.IsRunning);
	}

	[Fact]
	public void Probe_SetsRegisterFromDevicePresenceWithoutTouchingDevice()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var bus = new PortBus(PortSize.B64, DevicePortSize.B8);
		var device = new FakePortController();
		Assert.True(bus.RegisterDevice(device, 2));
		var processor = new Processor(ram, bus, IProcessorPolicy.Default);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.LDI, 2 * 8 + 3, RegType.r0)
			.Emit(OpCode.PROBE, RegType.r0, RegType.r1)
			.EmitImm(OpCode.LDI, 3 * 8, RegType.r0)
			.Emit(OpCode.PROBE, RegType.r0, RegType.r2)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.EndProgram, fault.Status);
		Assert.Equal(1UL, KernelTestHelpers.GetRegister(processor, RegType.r1));
		Assert.Equal(0UL, KernelTestHelpers.GetRegister(processor, RegType.r2));
		Assert.Equal(0, device.ReadCount);
		Assert.Equal(0, device.WriteCount);
		Assert.Equal(0, device.WakeCount);
		Assert.Equal(0, device.DisposeCount);
	}

	[Fact]
	public void Halt_SleepsUntilExternalWakeCommand()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.Emit(OpCode.HALT)
			.Emit(OpCode.NOP)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		processor.Step();

		Assert.True(processor.IsSleeping);
		Assert.True(processor.IsRunning);
		Assert.Equal(BiosStatus.Success, processor.GetDiagnosticData().Status);

		processor.EnqueueExternalCommand((uint)OpCode.WAKE);
		processor.Step();
		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.EndProgram, fault.Status);
		Assert.False(processor.IsSleeping);
		Assert.False(processor.IsRunning);
	}

	[Fact]
	public void Snapshot_ExposesInstructionAndImmediateWithoutSideEffects()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.LDI, 0x1234, RegType.r0)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		ProcessorSnapshot snapshot = processor.CurrentProcessorSnapshot;

		Assert.Equal(
			KernelTestHelpers.Encode(OpCode.LDI, RegType.r0, size: OpCodeSize.S64),
			snapshot.RawInstruction);
		Assert.Equal(OpCode.LDI, snapshot.OpCode);
		Assert.Equal(RegType.r0, snapshot.FirstRegister);
		Assert.Equal(0x1234UL, snapshot.DataByInstruction);
		Assert.Equal(BiosStatus.Success, snapshot.FetchStatus);
		Assert.Equal(0UL, snapshot.DataFault);
		Assert.True(snapshot.IsRunning);
		Assert.Equal(0UL, snapshot.GetRegister(RegType.rIP));
	}

	[Fact]
	public void Snapshot_OutOfBounds_ReportsFetchStatusInsteadOfThrowing()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		processor.LaunchProgram(ram.Length);

		ProcessorSnapshot snapshot = processor.CurrentProcessorSnapshot;

		Assert.Equal(BiosStatus.SegmentationFault, snapshot.FetchStatus);
		Assert.Equal(ram.Length, snapshot.DataFault);
		Assert.Equal(0U, snapshot.RawInstruction);
	}


	[Fact]
	public void UnsafeOpCode_IsForbiddenByDefaultPolicy()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.STORE_UNSAFE, 0x100, RegType.r0, size: OpCodeSize.S64)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.UnsafeOpCodeForbidden, fault.Status);
		Assert.Equal(OpCode.STORE_UNSAFE, fault.OpCode);
	}

	[Fact]
	public void CopyRegisters_RequiresFullRegisterBuffer()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);

		Assert.Throws<ArgumentException>(() => processor.CopyRegisters(new ulong[31]));
		Assert.Throws<ArgumentException>(() => processor.CopyRegisters([]));

		Span<ulong> registers = stackalloc ulong[32];
		processor.CopyRegisters(registers);
		Assert.Equal(32, registers.Length);
	}

	[Fact]
	public void InitHeap_AlignsHeapPointer()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);

		processor.InitHeap(10, 5);
		Assert.Equal(16UL, KernelTestHelpers.GetRegister(processor, RegType.rHP));

		processor.InitRegHP(100);
		Assert.Equal(100UL, KernelTestHelpers.GetRegister(processor, RegType.rHP));
	}

	[Fact]
	public void LaunchProgram_InitializesStackFlagsAndRunningState()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		ram.WriteBytes([(byte)OpCode.NOP, 0, 0, 0], 0);

		processor.LaunchProgram(0);

		Assert.True(processor.IsRunning);
		Assert.False(processor.IsSleeping);
		Assert.Equal(0UL, KernelTestHelpers.GetRegister(processor, RegType.rIP));
		Assert.Equal(ram.Length, KernelTestHelpers.GetRegister(processor, RegType.rSP));
		Assert.Equal(0UL, KernelTestHelpers.GetRegister(processor, RegType.rFL));
	}

	[Fact]
	public void Reset_ClearsRegistersAndStopsExecution()
	{
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.LDI, 5, RegType.r0)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);
		processor.Step();

		processor.Reset();

		Assert.False(processor.IsRunning);
		Assert.False(processor.IsSleeping);
		Assert.Equal(BiosStatus.Success, processor.GetDiagnosticData().Status);
		Assert.Equal(0UL, KernelTestHelpers.GetRegister(processor, RegType.r0));
		Assert.Equal(0UL, KernelTestHelpers.GetRegister(processor, RegType.rSP));
		Assert.Equal(0UL, KernelTestHelpers.GetRegister(processor, RegType.rFL));
	}

	[Fact]
	public void SuccessfulMemoryAccess_DoesNotClobberFaultContext()
	{
		// Новый инвариант Try-паттерна: успешный доступ не трогает _lastStatus/_faultData.
		// Проверяем, что серия успешных LOAD/STORE не меняет диагностику после ошибки
		// (здесь ошибка — это OOB fetch, сделанный до старта программы).
		using var ram = new MemoryBus(RamSize.KB1);
		var processor = CreateProcessor(ram);
		var program = new ProgramBuilder()
			.EmitImm(OpCode.LDI, 0, RegType.r0)
			.EmitImm(OpCode.STORE, 0x100, RegType.r0, size: OpCodeSize.S64)
			.EmitImm(OpCode.LOAD, 0x100, RegType.r1, size: OpCodeSize.S64)
			.Emit(OpCode.END)
			.ToArray();
		ram.WriteBytes(program, 0);
		processor.LaunchProgram(0);

		// Зафиксировали "грязный" статус через OOB-доступ.
		Assert.False(ram.TryReadInt64LE(ram.Length, out _));
		BiosStatus dirtyStatus = ram.LastStatus;
		ulong dirtyFault = ram.FaultData;

		// Программа выполняется — все LOAD/STORE успешны — статус не должен меняться
		// до момента, когда мы его явно прочитаем.
		ProcessorFault fault = KernelTestHelpers.RunToCompletion(processor);

		Assert.Equal(BiosStatus.EndProgram, fault.Status);
		Assert.Equal(dirtyStatus, ram.LastStatus);
		Assert.Equal(dirtyFault, ram.FaultData);
	}

	private static byte[] BuildBranchProgram(OpCode branch, ulong left, ulong right)
	{
		var builder = new ProgramBuilder();
		builder.EmitImm(OpCode.LDI, left, RegType.r0);
		builder.EmitImm(OpCode.LDI, right, RegType.r1);
		builder.Emit(OpCode.CMP, RegType.r0, RegType.r1);
		int branchImmediate = builder.EmitImmOffset(branch, 0, RegType.r0);
		builder.EmitImm(OpCode.LDI, 1, RegType.r2);
		builder.Emit(OpCode.END);
		int takenAddress = builder.Position;
		builder.PatchUInt64(branchImmediate, (ulong)takenAddress);
		builder.EmitImm(OpCode.LDI, 0, RegType.r2);
		builder.Emit(OpCode.END);
		return builder.ToArray();
	}
}
