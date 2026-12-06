using Nantuc.Common;

namespace Nantuc.Kernel.DeviceSystem;

public partial class Device
{
    public void RunStep(ulong? start, Action? onLaunch)
    {
        GlobalInit(onLaunch, start ?? 0);
    }

    public void Step()
    {
        _scope.Processor.Step();

        if (_scope.Processor.IsSleeping)
        {
            ProcessorSleepWait();
        }
        else if (_scope.Processor.IsRunning)
        {
            Volatile.Write(ref _stepCounter, _stepCounter + 1);
        }
    }

    public void BatchStep(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        for (int i = 0; _scope.Processor.IsRunning && i < count; i++)
            Step();

    }

    public void StepDebug(Action<ProcessorSnapshot>? OnStep)
    {
        if (!_scope.Processor.IsRunning) return;

        OnStep?.Invoke(_scope.Processor.CurrentProcessorSnapshot);
        Step();
    }

    public void BatchStepDebug(int count, Action<ProcessorSnapshot>? OnStep)
    {
        if (!_scope.Processor.IsRunning) return;
        bool needLog = OnStep != null;
        for (int i = 0; _scope.Processor.IsRunning && i < count; i++)
        {
            if (needLog)
            {
                OnStep!.Invoke(_scope.Processor.CurrentProcessorSnapshot);
            }
            Step();
        }
    }
}
