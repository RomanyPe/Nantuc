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
            StepCount++;
        }
    }

    public void Step(ref long localSteps)
    {
        _processor.Step();

        if (_processor.IsSleeping)
        {
            HandleSleepAndSync(ref localSteps);
        }
        else if (_processor.IsRunning)
        {
            localSteps++;
            if ((localSteps & StepSyncMask) == 0)
            {
                StepCount = localSteps;
            }
        }
    }

    public void BatchStep(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        long stepCounter = StepCount;
        for (int i = 0; _processor.IsRunning && i < count; i++)
            Step(ref stepCounter);
        StepCount = stepCounter;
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
