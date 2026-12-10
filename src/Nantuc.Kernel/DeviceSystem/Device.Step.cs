using Nantuc.Common;

namespace Nantuc.Kernel.DeviceSystem;

public partial class Device
{
    public void RunStep(ulong? start)
    {
        GlobalInit(start ?? 0);
    }

    public void Step()
    {
        _processor.Step();

        if (_processor.IsSleeping)
        {
            ProcessorSleepWait();
        }
        else if (_processor.IsRunning)
        {
            Volatile.Write(ref _stepCounter, _stepCounter + 1);
        }
    }

    public void BatchStep(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        for (int i = 0; _processor.IsRunning && i < count; i++)
            Step();

    }

    public void StepDebug(Action<ProcessorSnapshot>? OnStep)
    {
        if (!_processor.IsRunning) return;

        OnStep?.Invoke(_processor.CurrentProcessorSnapshot);
        Step();
    }

    public void BatchStepDebug(int count, Action<ProcessorSnapshot>? OnStep)
    {
        if (!_processor.IsRunning) return;
        bool needLog = OnStep != null;
        for (int i = 0; _processor.IsRunning && i < count; i++)
        {
            if (needLog)
            {
                OnStep!.Invoke(_processor.CurrentProcessorSnapshot);
            }
            Step();
        }
    }
}
