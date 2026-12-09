using Nantuc.Benchmarks.Core;
using Nantuc.Contracts;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Emulator;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Project;
using System.Runtime;

namespace Nantuc.Benchmarks;

public class BenchRunner(VmHost host, int deviceId, BenchCase benchCase)
{
    private readonly VmHost _host = host;
    private readonly int _deviceId = deviceId;
    private readonly BenchCase _case = benchCase;
    private readonly List<double> _mipsLogs = [];
    private readonly List<double> _elapsedSecondsLogs = [];
    private readonly List<long> _stepsLogs = [];

    public BenchCase Case => _case;
    public IReadOnlyList<double> MipsLogs => _mipsLogs;
    public IReadOnlyList<double> ElapsedSecondsLog => _elapsedSecondsLogs;
    public IReadOnlyList<long> StepsLogs => _stepsLogs;
    public bool IsPrepared { get; private set; } = false;

    /// <summary>Пиковая скорость: максимум выполненных инструкций / минимальное время.</summary>
    public double PeakMips => _elapsedSecondsLogs.Count == 0
        ? 0
        : StepsOnce / Stats.Min(_elapsedSecondsLogs) / 1_000_000.0;

    /// <summary>Число инструкций в одном прогоне (должно быть стабильно).</summary>
    public long StepsOnce => _stepsLogs.Count == 0 ? 0 : _stepsLogs[0];

    /// <summary>Средне-квадратичное число инструкций за прогон.</summary>
    public double StepsVariance => _stepsLogs.Count < 2
        ? 0
        : _stepsLogs.Select(s => (double)s).ToList().ComputeVariance();

    public CompilationResult? Program { get; private set; }

    public bool TryPrepare()
    {
        IsPrepared = false;

        CompilationResult res = _host.Project.Compile(_case.ProgramText, ProjectBuilder.BaseAddressProgram, true, _case.Language);
        if (!res.Success)
        {
            foreach (var err in res.Errors ?? [])
                Console.WriteLine(err.Message);
            return false;
        }
        var ctx = _host.Emulator.GetDeviceContext(_deviceId)!;
        Program = res;

        if (!ctx.TryLoadProgram(res.Program, 0, out string? errorMath))
        {
            Console.WriteLine($"Ошибка при загрузке программы для метрики блока {_case.Name}");
            Console.WriteLine(errorMath);
            Console.ReadLine();
            return false;
        }
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
        IsPrepared = true;
        return true;
    }

    private static void Metric(TimeSpan resEl, long countSteps, List<double> elapsed, List<double> mips, List<long> steps)
    {
        mips.Add(countSteps / resEl.TotalSeconds / 1_000_000.0);
        elapsed.Add(resEl.TotalSeconds);
        steps.Add(countSteps);
    }

    public void RunOnce() => Launch(_mipsLogs, _elapsedSecondsLogs, _stepsLogs, _host.Emulator.GetDeviceContext(_deviceId)!);
    public void Warmup() => Launch([], [], [], _host.Emulator.GetDeviceContext(_deviceId)!);

    public static void Launch(
        List<double> log, List<double> logTime, List<long> logSteps, DeviceContext launchMode)
    {
        var opt = new LaunchOptions(ShowTimer: true);
        var res = launchMode.Run(opt);
        Metric(res.Elapsed, res.Steps, logTime, log, logSteps);
    }
}

file static class ListExtensions
{
    extension(IReadOnlyList<double> v)
    {
        public double ComputeVariance()
        {
            if (v.Count < 2) return 0;
            double avg = v.Average();
            return v.Sum(x => (x - avg) * (x - avg)) / (v.Count - 1);
        }
    }
}