using BenchmarkDotNet.Attributes;
using Nantuc.Benchmarks.Core;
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
    public static IEnumerable<BenchCase> AllCasesNanasm { get; } =
    [
        new BenchCase("Call_Asm",         SourceCasesNanasm.callMc,         0, 0, SourceLanguage.Nanasm),
        new BenchCase("Math_Asm",         SourceCasesNanasm.mathMc,         0, 0, SourceLanguage.Nanasm),
        new BenchCase("AluTput1_Asm",     SourceCasesNanasm.aluTput1Mc,     0, 0, SourceLanguage.Nanasm),
        new BenchCase("AluTput4_Asm",     SourceCasesNanasm.aluTput4Mc,     0, 0, SourceLanguage.Nanasm),
        new BenchCase("AluTputMixed_Asm", SourceCasesNanasm.aluTputMixedMc, 0, 0, SourceLanguage.Nanasm),
        new BenchCase("Memory_Asm",       SourceCasesNanasm.memoryMc,       0, 0, SourceLanguage.Nanasm),
        new BenchCase("BitOps_Asm",       SourceCasesNanasm.bitOpsMc,       0, 0, SourceLanguage.Nanasm),
        new BenchCase("Mul_Asm",          SourceCasesNanasm.mulMc,          0, 0, SourceLanguage.Nanasm),
        new BenchCase("Branch_Asm",       SourceCasesNanasm.branchMc,       0, 0, SourceLanguage.Nanasm),
        new BenchCase("DivMod_Asm",       SourceCasesNanasm.divModMc,       0, 0, SourceLanguage.Nanasm),
        new BenchCase("Recursion_Asm",    SourceCasesNanasm.recursionMc,    0, 0, SourceLanguage.Nanasm),
        new BenchCase("Pointer_Asm",      SourceCasesNanasm.pointerMc,      0, 0, SourceLanguage.Nanasm),
        new BenchCase("Struct_Asm",       SourceCasesNanasm.structMc,       0, 0, SourceLanguage.Nanasm),
        new BenchCase("Sort_Asm",         SourceCasesNanasm.sortMc,         0, 0, SourceLanguage.Nanasm),
    ];
    public static IEnumerable<BenchCase> AllCasesNantucC { get; } =
    [
        new BenchCase("Call",         SourceCasesNantucC.callMc,            0, 0, SourceLanguage.NantucC),
        new BenchCase("Math",         SourceCasesNantucC.mathMc,            0, 0, SourceLanguage.NantucC),
        new BenchCase("AluTput1",     SourceCasesNantucC.aluTput1Mc,        0, 0, SourceLanguage.NantucC),
        new BenchCase("AluTput4",     SourceCasesNantucC.aluTput4Mc,        0, 0, SourceLanguage.NantucC),
        new BenchCase("AluTputMixed", SourceCasesNantucC.aluTputMixedMc,    0, 0, SourceLanguage.NantucC),
        new BenchCase("Memory",       SourceCasesNantucC.memoryMc,          0, 0, SourceLanguage.NantucC),
        new BenchCase("BitOps",       SourceCasesNantucC.bitOpsMc,          0, 0, SourceLanguage.NantucC),
        new BenchCase("Mul",          SourceCasesNantucC.mulMc,             0, 0, SourceLanguage.NantucC),
        new BenchCase("Branch",       SourceCasesNantucC.branchMc,          0, 0, SourceLanguage.NantucC),
        new BenchCase("DivMod",       SourceCasesNantucC.divModMc,          0, 0, SourceLanguage.NantucC),
        new BenchCase("Recursion",    SourceCasesNantucC.recursionMc,       0, 0, SourceLanguage.NantucC),
        new BenchCase("Pointer",      SourceCasesNantucC.pointerMc,         0, 0, SourceLanguage.NantucC),
        new BenchCase("Struct",       SourceCasesNantucC.structMc,          0, 0, SourceLanguage.NantucC),
        new BenchCase("Sort",         SourceCasesNantucC.sortMc,            0, 0, SourceLanguage.NantucC),
    ];

    private VmHost _host = null!;
    private int _deviceId;
    private BenchCase _case = null!;

    [ParamsSource(nameof(Cases))]
    public BenchCase Case { get; set; } = null!;

    public static IEnumerable<BenchCase> Cases =>
        [.. AllCasesNantucC, .. AllCasesNanasm];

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
        long steps = ctx.Run(new LaunchOptions(ShowTimer: true)).Steps;
        NantucStatsStore.StepsPerCase[_case.Name] = steps;
    }

    [GlobalCleanup]
    public void GlobalCleanup() => _host?.Dispose();

    [Benchmark]
    public long RunVm()
    {
        var ctx = _host.Emulator.GetDeviceContext(_deviceId)!;
        long steps = ctx.Run(new LaunchOptions(ShowTimer: true)).Steps;
        NantucStatsStore.StepsPerCase[_case.Name] = steps;
        return steps;
    }
}