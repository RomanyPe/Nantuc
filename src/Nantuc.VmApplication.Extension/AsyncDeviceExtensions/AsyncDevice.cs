using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.DeviceSystem;
using Nantuc.Kernel.PortBusSystem;
using Nantuc.Kernel.ProcessorSystem;
using Nantuc.Kernel.RamSystem;
using System.Diagnostics;
using System.Drawing;

namespace Nantuc.VmApplication.Extensions.AsyncDeviceExtensions;

/// <summary>
/// Вычислительное устройство: собственные ОЗУ и процессор, плюс блок портов ввода-вывода.
/// Реализует <see cref="IPortController"/>, поэтому может быть зарегистрировано на <see cref="PortBus"/>.
/// </summary>
/// <remarks>
/// <para>
/// Устройство не является потокобезопасным: одновременно выполнять <see cref="Run"/>,
/// <see cref="DebugRun"/> или пошаговые методы из разных потоков нельзя. <see cref="Stop"/>
/// и <see cref="WakeProcessor"/> можно вызывать из другого потока - они сигналят
/// внутренний <see cref="ReusableWakeSignal"/> и очередь команд процессора.
/// </para>
/// </remarks>
/// <remarks>
/// Создаёт устройство с собственной ОЗУ и процессором.
/// </remarks>
/// <param name="portBus">Общая шина портов ввода-вывода.</param>
/// <param name="size">Размер ОЗУ.</param>
/// <param name="processorFaultPolicy">Политика обработки сбоев процессора.</param>
public sealed class AsyncDevice(PortBus portBus, RamSize size, IProcessorPolicy processorFaultPolicy) : IPortController
{
	private const uint MASK_TO_WAIT = 0xFFFF;

	private ReusableWakeSignal _wakeSignal = new();
	private readonly DeviceCore _core = new(portBus, size, processorFaultPolicy);
	private CancellationTokenSource? _stopCts;
	private long _stepCounter = 0;

	public IReadOnlyNativeBuffer NativeReadOnlyBuffer => _core.NativeReadOnlyBuffer;
	public bool IsRunning => _core.IsRunning;
	public ulong MaxRamSize => _core.MaxRamSize;
	public long StepCount => Volatile.Read(ref _stepCounter);

	public void Dispose()
	{
		_core.Dispose();
		var wakeSignal = Interlocked.Exchange(ref _wakeSignal!, null);
		if (wakeSignal is not null)
		{
			wakeSignal.Set();
			wakeSignal.Dispose();
		}
		GC.SuppressFinalize(this);
	}

	~AsyncDevice()
	{
		_core.Dispose();
		var wakeSignal = Interlocked.Exchange(ref _wakeSignal!, null);
		if (wakeSignal is not null)
		{
			wakeSignal.Set();
			wakeSignal.Dispose();
		}
	}


	/// <summary>
	/// Запускает программу в блокирующем режиме до её завершения или сбоя.
	/// </summary>
	/// <param name="start">Адрес первой инструкции.</param>
	/// <param name="limit">Лимит шагов; <see langword="null"/> - без ограничения. При превышении генерируется <see cref="BiosStatus.InfinityLoop"/>.</param>
	/// <param name="showTimer"><see langword="true"/>, чтобы замерить время выполнения через <see cref="Stopwatch"/>.</param>
	/// <param name="onLaunch">Необязательный колбэк, вызываемый перед запуском.</param>
	/// <param name="onEnd">Необязательный колбэк, получающий результат замера времени (или <see langword="null"/>, если таймер не включён).</param>
	/// <returns>Диагностические данные о последнем сбое/остановке.</returns>
	public async ValueTask<ProcessorResult> Run(ulong startIndex,
					long? limit,
					bool showTimer,
					CancellationToken ctx = default)
	{
		GlobalInit(startIndex);

		using var stopCts = new CancellationTokenSource();
		using var linked = CancellationTokenSource.CreateLinkedTokenSource(ctx, stopCts.Token);

		Interlocked.Exchange(ref _stopCts, stopCts);

		long? startTimestamp = showTimer ? Stopwatch.GetTimestamp() : null;

		if (limit.HasValue)
			await RunSimulationLoopWithLimit(limit.Value, linked.Token).ConfigureAwait(false);
		else
			await RunSimulationLoop(linked.Token).ConfigureAwait(false);
		var timeSpan = CreateTimeSimulationResult(startTimestamp);

		Interlocked.CompareExchange(ref _stopCts, null, stopCts);
		return new(_core.GetLastFault(), timeSpan, Volatile.Read(ref _stepCounter));
	}

	private static TimeSpan CreateTimeSimulationResult(long? startTimestamp)
	{
		return startTimestamp != null
			? Stopwatch.GetElapsedTime(startTimestamp.Value)
			: TimeSpan.Zero;
	}

	private void GlobalInit( ulong startIndex)
	{
		_core.ThrowIfDisposed();
		ThrowIfRun();
		startIndex = startIndex.AlignUp(8UL);
		_stepCounter = 0;
		_core.Processor.Reset();
		_core.Processor.LaunchProgramm(startIndex);
	}
	/// <summary>
	/// Запускает программу в режиме отладки с задержкой между шагами и колбэком на каждый шаг.
	/// </summary>
	/// <param name="start">Адрес первой инструкции.</param>
	/// <param name="stepLimit">Максимальное число шагов; по достижении генерируется <see cref="BiosStatus.InfinityLoop"/>.</param>
	/// <param name="delay">Задержка между шагами в миллисекундах; <c>0</c> - без задержки.</param>
	/// <param name="onLaunch">Необязательный колбэк, вызываемый перед запуском.</param>
	/// <param name="onStep">Необязательный колбэк, получающий снимок состояния процессора после каждого шага.</param>
	/// <param name="onEnd">Необязательный колбэк, вызываемый после остановки.</param>
	/// <returns>Диагностические данные о последнем сбое/остановке.</returns>
	public async ValueTask<ProcessorResult> DebugRun(ulong start,
						long stepLimit,
						int delay,
						Action<ProcessorSnapshot>? onStep,
						CancellationToken ctx = default)
	{
		GlobalInit(start);
		bool useSleepMode = delay != 0;

		using var stopCts = new CancellationTokenSource();
		using var linked = CancellationTokenSource.CreateLinkedTokenSource(ctx, stopCts.Token);

		Interlocked.Exchange(ref _stopCts, stopCts);

		await RunSimulationLoopDebug(delay, useSleepMode, stepLimit, onStep, linked.Token)
				.ConfigureAwait(false);

		Interlocked.CompareExchange(ref _stopCts, null, stopCts);
		return new(_core.GetLastFault(), TimeSpan.Zero, Volatile.Read(ref _stepCounter));
	}

	/// <summary>
	/// Инициализирует процессор на указанный адрес без запуска цикла исполнения -
	/// удобно для ручного пошагового выполнения.
	/// </summary>
	/// <param name="start">Адрес первой инструкции; <see langword="null"/> - старт с конца ОЗУ.</param>
	/// <param name="onLaunch">Необязательный колбэк, вызываемый перед инициализацией.</param>
	public void RunStep(ulong? start)
	{
		GlobalInit(start ?? 0);
	}


	/// <summary>
	/// Останавливает исполнение: ставит в очередь процессора статус завершения и команду пробуждения.
	/// </summary>
	/// <remarks>Безопасно вызывать из другого потока.</remarks>
	public void Stop()
	{
		_core.Stop();
		_wakeSignal.Set();

		var cts = Volatile.Read(ref _stopCts);
		if (cts is null) return;

		try { cts.Cancel(); }
		catch (ObjectDisposedException) { /* Run уже завершился между чтением и Cancel - штатно */ }
	}

	private void RequestStop()
	{
		_core.Stop();
		_wakeSignal.Set();
	}

	private async ValueTask RunSimulationLoop(CancellationToken token)
	{
		while (_core.Processor.IsRunning)
		{
			if (token.IsCancellationRequested)
			{
				RequestStop();
				await Step().ConfigureAwait(false);
				break;
			}
			await Step().ConfigureAwait(false);
		}
	}

	private async ValueTask RunSimulationLoopWithLimit( long limit, CancellationToken token)
	{
		while (_core.Processor.IsRunning)
		{
			if (token.IsCancellationRequested)
			{
				RequestStop();
				await Step().ConfigureAwait(false);
				break;
			}
			if (_stepCounter >= limit)
			{
				_core.Processor.EnqueueBiosStatus(BiosStatus.InfinityLoop);
				_wakeSignal.Set();
				await Step().ConfigureAwait(false);
				break;
			}
			await Step().ConfigureAwait(false);
		}
	}

	private async ValueTask RunSimulationLoopDebug(int delay,
												   bool useSleepMode,
												   long stepLimit,
												   Action<ProcessorSnapshot>? onStep, 
												   CancellationToken token)
	{
		while (_core.Processor.IsRunning)
		{
			if (token.IsCancellationRequested)
			{
				RequestStop();
				await Step().ConfigureAwait(false);
				break;
			}

			onStep?.Invoke(_core.Processor.CurrentProcessorSnapshot);

			if (_stepCounter >= stepLimit)
			{
				_core.Processor.EnqueueBiosStatus(BiosStatus.InfinityLoop);
				_wakeSignal.Set();
				await Step().ConfigureAwait(false);
				break;
			}

			await Step().ConfigureAwait(false);

			if (useSleepMode)
				await Task.Delay(delay, CancellationToken.None).ConfigureAwait(false);
		}
	}
	public async ValueTask Step()
	{
		_core.Processor.Step();

		if (_core.Processor.IsSleeping)
		{
		   await ProcessorSleepWaitAsync();
		}
		else if (_core.Processor.IsRunning)
		{
			Volatile.Write(ref _stepCounter,_stepCounter + 1);
		}

		if ((_stepCounter & MASK_TO_WAIT) == 0)
		{
			await Task.Yield();
		}
	}

	public async ValueTask BatchStep(int count)
	{
		for (int i = 0; _core.Processor.IsRunning && i < count; i++)
			await Step();

	}

	private async ValueTask ProcessorSleepWaitAsync()
	{
		await _wakeSignal.WaitAsync(_core.ProcessorPolicy.SleepWaitTimeout);
	}
	public byte ReadPort(ulong offset)
		=> _core.ReadPort(offset);

	public void WritePort(ulong offset, byte value)
		=> _core.WritePort(offset, value);

	public void WakeProcessor()
	{
		_core.WakeProcessor();
		_wakeSignal.Set();
	}

	/// <summary>
	/// Ставит в очередь процессора внешнюю команду и будит его.
	/// </summary>
	/// <remarks>Безопасно вызывать из другого потока.</remarks>
	public void EnqueueExternalCommand(uint instruction)
	{
		_core.EnqueueExternalCommand(instruction);
		_wakeSignal.Set();
	}

	/// <summary>
	/// Выполняет один шаг процессора и вызывает колбэк со снимком его состояния.
	/// </summary>
	/// <param name="OnStep">Необязательный колбэк, получающий снимок после шага.</param>
	/// <remarks>Если процессор не запущен, метод ничего не делает.</remarks>
	public async ValueTask StepDebug(Action<ProcessorSnapshot>? OnStep)
	{
		if (!_core.Processor.IsRunning) return;

		OnStep?.Invoke(_core.Processor.CurrentProcessorSnapshot);
		await Step();
	}

	/// <summary>
	/// Выполняет заданное количество шагов процессора, опционально вызывая колбэк после каждого.
	/// </summary>
	/// <param name="count">Количество шагов.</param>
	/// <param name="OnStep">Необязательный колбэк, получающий снимок после каждого шага.</param>
	/// <remarks>Если процессор не запущен, метод ничего не делает.</remarks>
	public async ValueTask BatchStepDebug(int count, Action<ProcessorSnapshot>? OnStep)
	{
		if (!_core.Processor.IsRunning) return;
		bool needLog = OnStep != null;
		for (int i = 0; _core.Processor.IsRunning && i < count; i++)
		{
			if (needLog)
			{
				OnStep!.Invoke(_core.Processor.CurrentProcessorSnapshot);
			}
			await Step();
		}
	}

	public ProcessorFault GetLastFault() 
		=> _core.GetLastFault();

	public void LoadProgram(ReadOnlySpan<byte> program, ulong loadAddress)
		=> _core.LoadProgram(program, loadAddress);

	public bool TryLoadProgram(ReadOnlySpan<byte> program, ulong loadAddress)
		=> _core.TryLoadProgram(program, loadAddress);
	public void ResetMemoryRam() => 
		_core.ResetMemoryRam();

	public void CopyRegisters(Span<ulong> destination)
		=> _core.CopyRegisters(destination);

	private void ThrowIfRun()
	{
		if (_core.IsRunning)
			throw new InvalidOperationException(
				"A second Run operation was started on this AsyncDevice " +
				"instance before the previous operation completed.");
	}
}