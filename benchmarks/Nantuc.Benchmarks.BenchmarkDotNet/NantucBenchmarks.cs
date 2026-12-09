using BenchmarkDotNet.Attributes;
using Nantuc.Common;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Emulator;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Project;

namespace Nantuc.Benchmarks.BenchmarkDotNet;

[MediumRunJob]
[Config(typeof(NantucBenchmarkConfig))]   // ← ДОБАВЛЕНО: колонки + exporter
public class NantucBenchmarks
{
    private VmHost _host = null!;
    private int _deviceId;
    private BenchCase _case = null!;

    [ParamsSource(nameof(Cases))]
    public BenchCase Case { get; set; } = null!;

    public static IEnumerable<BenchCase> Cases =>
        [.. SourceCasesNantucC.AllCases, .. SourceCasesNanasm.AllCases];

    [GlobalSetup]
    public void GlobalSetup()
    {
        _host = VmHostFactory.CreateDefault();
        var spec = DeviceSpec.Create(ramSize: RamSize.MB64, name: "ConsoleVM");
        _deviceId = _host.Emulator.RegisterDevice(spec, sector: 0);
        _case = Case;

        var res = _host.Project
            .Compile(_case.ProgramText, ProjectBuilder.BaseAddressProgram, true, _case.Language);
        if (!res.Success)
            throw new InvalidOperationException(
                $"Compilation failed for '{_case.Name}':\n{string.Join("\n", res.Errors ?? [])}");

        var ctx = _host.Emulator.GetDeviceContext(_deviceId)!;
        if (!ctx.TryLoadProgram(res.Program, 0, out var error))
            throw new InvalidOperationException($"Failed to load program for '{_case.Name}': {error}");

        long steps = 0;
        ctx.Run(new LaunchOptions(ShowTimer: true, OnEnd: r => steps = r.Steps));
        NantucStatsStore.StepsPerCase[_case.Name] = steps;
    }

    [GlobalCleanup]
    public void GlobalCleanup() => _host?.Dispose();

    [Benchmark]
    public long RunVm()
    {
        var ctx = _host.Emulator.GetDeviceContext(_deviceId)!;
        long steps = 0;
        ctx.Run(new LaunchOptions(ShowTimer: true, OnEnd: r => steps = r.Steps));
        NantucStatsStore.StepsPerCase[_case.Name] = steps;
        return steps;
    }
}