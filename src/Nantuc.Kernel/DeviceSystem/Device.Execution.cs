using Nantuc.Common;
using System.Diagnostics;

namespace Nantuc.Kernel.DeviceSystem;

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
    public ProcessorResult Run(ulong startIndex,
                              long? stepLimit,
                              bool showTimer)
    {
        if (stepLimit.HasValue)
            ArgumentOutOfRangeException.ThrowIfNegative(stepLimit.Value);

        GlobalInit(startIndex);

        long? startTimestamp = showTimer ? Stopwatch.GetTimestamp() : null;
        if (stepLimit.HasValue)
        {
            RunSimulationLoopWithLimit(stepLimit.Value);
        }
        else
        {
            RunSimulationLoop();
        }

        var timeSpan = CreateTimeSimulationResult(startTimestamp);

        return new(_scope.Processor.GetDiagnosticData(), timeSpan, _stepCounter);
    }

    /// <summary>
    /// Запускает программу в режиме отладки с задержкой и колбэком на каждый шаг.
    /// </summary>
    public ProcessorResult DebugRun(ulong start,
                                   long stepLimit,
                                   int delay,
                                   Action<ProcessorSnapshot>? onStep)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stepLimit);
        ArgumentOutOfRangeException.ThrowIfNegative(delay);

        GlobalInit(start);
        bool useSleepMode = delay != 0;
        RunSimulationLoopDebug(delay, useSleepMode, stepLimit, onStep);

        return new(_scope.Processor.GetDiagnosticData(), TimeSpan.Zero, _stepCounter);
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
    public ProcessorFault GetLastFault() => 
        _scope.Processor.GetDiagnosticData();

    // --- internal -------------------------------------------------------

    private static TimeSpan CreateTimeSimulationResult(long? startTimestamp)
    {
        return startTimestamp != null
            ? Stopwatch.GetElapsedTime(startTimestamp.Value)
            : TimeSpan.Zero;
    }

    private void RunSimulationLoop()
    {
        while (_scope.Processor.IsRunning)
            Step();
    }

    private void RunSimulationLoopWithLimit(long stepLimit)
    {
        while (_scope.Processor.IsRunning)
        {
            if (_stepCounter >= stepLimit)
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
            if (_stepCounter >= stepLimit)
            {
                _scope.Processor.EnqueueBiosStatus(BiosStatus.InfinityLoop);
                _scope.Processor.Step();
                break;
            }

            Step();

            if (useSleepMode) Thread.Sleep(delay);
        }
    }

    private void GlobalInit(ulong startIndex)
    {
        ThrowIfDisposed();
        ThrowIfRun();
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
