using Nantuc.Common;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Nantuc.Kernel.DeviceSystem;

public partial class Device
{
    /// <summary>
    /// Копирует текущие значения регистров процессора в указанный буфер.
    /// </summary>
    public void CopyRegisters(Span<ulong> destination)
        => _core.CopyRegisters(destination);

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

        return new(_core.GetLastFault(), timeSpan, _stepCounter);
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

        return new(_core.GetLastFault(), TimeSpan.Zero, _stepCounter);
    }

    /// <summary>
    /// Останавливает исполнение: ставит в очередь статус завершения и команду пробуждения.
    /// </summary>
    /// <remarks>Безопасно вызывать из другого потока.</remarks>
    public void Stop()
    {
        _core.Stop();
        _wakeSignal.Set();
    }

    /// <summary>
    /// Сбрасывает процессор: останавливает исполнение, очищает регистры и очереди команд.
    /// </summary>
    public void ClearRegisters()
        => _core.ClearRegisters();
        
    

    /// <summary>
    /// Возвращает диагностические данные о последнем сбое/остановке процессора.
    /// </summary>
    public ProcessorFault GetLastFault() => 
        _core.GetLastFault();

    // --- internal -------------------------------------------------------

    private static TimeSpan CreateTimeSimulationResult(long? startTimestamp)
    {
        return startTimestamp != null
            ? Stopwatch.GetElapsedTime(startTimestamp.Value)
            : TimeSpan.Zero;
    }

    private void RunSimulationLoop()
    {
        long localSteps = _stepCounter;

        while (_processor.IsRunning)
        {
            _processor.Step();

            if (_processor.IsSleeping)
            {
                HandleSleepAndSync(ref localSteps);
            }
            else if (_processor.IsRunning)
            {
                localSteps++;
                if ((localSteps & 0xFFF) == 0)
                {
                    Volatile.Write(ref _stepCounter, localSteps);
                }
            }
        }

        Volatile.Write(ref _stepCounter, localSteps);
    }

    private void RunSimulationLoopWithLimit(long stepLimit)
    {
        long localSteps = _stepCounter;

        while (_processor.IsRunning)
        {
            if (localSteps >= stepLimit)
            {
                _processor.EnqueueBiosStatus(BiosStatus.InfinityLoop);
                _processor.Step();
                break;
            }

            _processor.Step();

            if (_processor.IsSleeping)
            {
                HandleSleepAndSync(ref localSteps);
            }
            else if (_processor.IsRunning)
            {
                localSteps++;
                if ((localSteps & 4095) == 0)
                {
                    Volatile.Write(ref _stepCounter, localSteps);
                }
            }
        }

        Volatile.Write(ref _stepCounter, localSteps);
    }

    private void RunSimulationLoopDebug(int delay,
                                        bool useSleepMode,
                                        long stepLimit,
                                        Action<ProcessorSnapshot>? onStep)
    {

        while (_processor.IsRunning)
        {
            onStep?.Invoke(_processor.CurrentProcessorSnapshot);

            if (_stepCounter >= stepLimit)
            {
                _processor.EnqueueBiosStatus(BiosStatus.InfinityLoop);
                _processor.Step();
                break;
            }

            Step();

            if (useSleepMode) Thread.Sleep(delay);
        }
    }


    private void GlobalInit(ulong startIndex)
    {
        _core.ThrowIfDisposed();
        ThrowIfRun();
        _stepCounter = 0;
        _wakeSignal.Reset();
        _processor.Reset();
        _processor.LaunchProgramm(startIndex);
    }

    private void ThrowIfRun()
    {
        if (_core.IsRunning)
            throw new InvalidOperationException(
                "A second Run operation was started on this Device " +
                "instance before the previous operation completed.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ProcessorSleepWait()
    {
        _wakeSignal.Wait(_core.ProcessorPolicy.SleepWaitTimeout);
        _wakeSignal.Reset();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void HandleSleepAndSync(ref long localSteps)
    {
        Volatile.Write(ref _stepCounter, localSteps);
        ProcessorSleepWait();
    }

}
