using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.ControllersData;
using System.Diagnostics;

namespace Nantuc.Kernel.BiosSystem;

public partial class Device
{
    /// <summary>
    /// Копирует текущие значения регистров процессора в указанный буфер.
    /// </summary>
    public void CopyRegisters(Span<ulong> destination)
    {
        _scope.Processor.CopyRegisters(destination);
    }

    /// <summary>
    /// Запускает программу в блокирующем режиме до завершения или сбоя.
    /// </summary>
    public ProcessorFault Run(ulong startIndex,
                              long? limit,
                              bool showTimer,
                              Action? onLaunch,
                              Action<TimeSimulationResult>? onEnd)
    {
        GlobalInit(onLaunch, startIndex);

        long? startTimestamp = showTimer ? Stopwatch.GetTimestamp() : null;
        if (limit.HasValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(limit.Value);
            RunSimulationLoopWithLimit(limit.Value);
        }
        else
        {
            RunSimulationLoop();
        }

        TimeSimulationResult timeSpan = CreateTimeSimulationResult(startTimestamp);

        onEnd?.Invoke(timeSpan);
        return _scope.Processor.GetDiagnosticData();
    }

    /// <summary>
    /// Запускает программу в режиме отладки с задержкой и колбэком на каждый шаг.
    /// </summary>
    public ProcessorFault DebugRun(ulong start,
                                   long stepLimit,
                                   int delay,
                                   Action? onLaunch,
                                   Action<ProcessorSnapshot>? onStep,
                                   Action? onEnd)
    {
        GlobalInit(onLaunch, start);
        ArgumentOutOfRangeException.ThrowIfNegative(stepLimit);
        ArgumentOutOfRangeException.ThrowIfNegative(delay);
        bool useSleepMode = delay != 0;
        RunSimulationLoopDebug(delay, useSleepMode, stepLimit, onStep);

        onEnd?.Invoke();
        return _scope.Processor.GetDiagnosticData();
    }

    /// <summary>
    /// Останавливает исполнение: ставит в очередь статус завершения и команду пробуждения.
    /// </summary>
    /// <remarks>Безопасно вызывать из другого потока.</remarks>
    public void Stop()
    {
        _scope.Processor.EnqueueBiosStatus(BiosStatus.HostStopped);
        _scope.WakeSignal.Set();
    }

    /// <summary>
    /// Сбрасывает процессор: останавливает исполнение, очищает регистры и очереди команд.
    /// </summary>
    public void ClearRegisters()
    {
        _scope.Processor.Reset();
    }

    /// <summary>
    /// Возвращает диагностические данные о последнем сбое/остановке процессора.
    /// </summary>
    public ProcessorFault GetLastFault() => _scope.Processor.GetDiagnosticData();

    // --- internal -------------------------------------------------------

    private TimeSimulationResult CreateTimeSimulationResult(long? startTimestamp)
    {
        return startTimestamp != null
            ? new(Stopwatch.GetElapsedTime(startTimestamp.Value),
                  Interlocked.Read(ref _stepCounter))
            : new(TimeSpan.Zero, Interlocked.Read(ref _stepCounter));
    }

    private void RunSimulationLoop()
    {
        while (_scope.Processor.IsRunning)
            Step();
    }

    private void RunSimulationLoopWithLimit(long limit)
    {
        while (_scope.Processor.IsRunning)
        {
            if (Interlocked.Read(ref _stepCounter) >= limit)
            {
                _scope.Processor.EnqueueBiosStatus(BiosStatus.InfinityLoop);
                _scope.Processor.Step();
                break;
            }

            Step();
        }
    }

    private void RunSimulationLoopDebug(int delay,
                                        bool useSleepMode,
                                        long stepLimit,
                                        Action<ProcessorSnapshot>? onStep)
    {
        while (_scope.Processor.IsRunning)
        {
            onStep?.Invoke(_scope.Processor.CurrentProcessorSnapshot);
            if (Interlocked.Read(ref _stepCounter) >= stepLimit)
            {
                _scope.Processor.EnqueueBiosStatus(BiosStatus.InfinityLoop);
                _scope.Processor.Step();
                break;
            }

            Step();

            if (useSleepMode) Thread.Sleep(delay);
        }
    }

    private void GlobalInit(Action? onLaunch, ulong startIndex)
    {
        ThrowIfDisposed();
        ThrowIfRun();
        onLaunch?.Invoke();
        _stepCounter = 0;
        _scope.WakeSignal.Reset();
        _scope.Processor.Reset();
        _scope.Processor.LaunchProgramm(startIndex);
    }

    private void ThrowIfRun()
    {
        if (_scope.Processor.IsRunning)
            throw new InvalidOperationException(
                "A second Run operation was started on this Device " +
                "instance before the previous operation completed.");
    }

    private void ProcessorSleepWait()
    {
        _scope.WakeSignal.Wait(_processorPolicy.SleepWaitTimeout);
        _scope.WakeSignal.Reset();
    }
}