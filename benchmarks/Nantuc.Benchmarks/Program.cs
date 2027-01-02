using Nantuc.Benchmarks.Core;
using Nantuc.Common;
using Nantuc.Hosting;
using Nantuc.Hosting.Emulation;
using Nantuc.Hosting.Extensions.Disassembler;
using Nantuc.Hosting.Project;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace Nantuc.Benchmarks;

internal class Program
{
    // ─────────── Режим и опции ───────────
    private enum OutputMode { Quiet, Normal, Verbose }

    private static int _runs = 40;
    private static int _runsWarmup = 40;
    private static bool _diz = false;
    private static OutputMode _mode = OutputMode.Normal;
    private static bool _isolate = false;
    private static int _parallel = 1;
    private static bool _csv = false;
    private static string? _childName = null;
    private static string? _jsonPath = null;

    // ─────────── DTO для изоляции и сводки ───────────
    private sealed record ChildResult(
        string Name,
        bool IsAsm,
        int Runs,
        int Warmup,
        long StepsOnce,
        double[] ElapsedSeconds,
        double[] Mips,
        string? Disassembly);

    private sealed record BenchSummary(
         string GroupName,
         bool IsAsm,
         double TrimmedMips,
         double PeakMips,
         double CvPercent,
         double NsPerInstr,
         double TotalSeconds,   // сумма elapsed по всем прогонам
         double MeanSeconds,    // среднее на прогон
         double MinSeconds,
         double MaxSeconds,
         long StepsOnce);

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    // ─────────── Точка входа ───────────
    private static int Main(string[] args)
    {
        ParseArgs(args);

        if (_childName is not null)
            return RunChildMode();

        if (_isolate && _diz)
            Console.Error.WriteLine(
                "Внимание: -d в режиме --isolate работает через ChildResult.Disassembly.");

        var cases = AllCases(_runs, _runsWarmup);
        return _isolate ? RunParentIsolated(cases) : RunParentInProcess(cases);
    }

    // ─────────── Набор кейсов ───────────
    private static BenchCase[] AllCases(int runs, int warmup) =>
    [
        new BenchCase("Call",            SourceCasesNantucC.callMc,           runs, warmup),
        new BenchCase("Call_Asm",        SourceCasesNanasm.callMc,            runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("Math",            SourceCasesNantucC.mathMc,           runs, warmup),
        new BenchCase("Math_Asm",        SourceCasesNanasm.mathMc,            runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("AluTput1",        SourceCasesNantucC.aluTput1Mc,       runs, warmup),
        new BenchCase("AluTput1_Asm",    SourceCasesNanasm.aluTput1Mc,        runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("AluTput4",        SourceCasesNantucC.aluTput4Mc,       runs, warmup),
        new BenchCase("AluTput4_Asm",    SourceCasesNanasm.aluTput4Mc,        runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("AluTputMixed",    SourceCasesNantucC.aluTputMixedMc,   runs, warmup),
        new BenchCase("AluTputMixed_Asm",SourceCasesNanasm.aluTputMixedMc,    runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("Memory",          SourceCasesNantucC.memoryMc,         runs, warmup),
        new BenchCase("Memory_Asm",      SourceCasesNanasm.memoryMc,          runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("BitOps",          SourceCasesNantucC.bitOpsMc,         runs, warmup),
        new BenchCase("BitOps_Asm",      SourceCasesNanasm.bitOpsMc,          runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("Mul",             SourceCasesNantucC.mulMc,            runs, warmup),
        new BenchCase("Mul_Asm",         SourceCasesNanasm.mulMc,             runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("Branch",          SourceCasesNantucC.branchMc,         runs, warmup),
        new BenchCase("Branch_Asm",      SourceCasesNanasm.branchMc,          runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("DivMod",          SourceCasesNantucC.divModMc,         runs, warmup),
        new BenchCase("DivMod_Asm",      SourceCasesNanasm.divModMc,          runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("Recursion",       SourceCasesNantucC.recursionMc,      runs, warmup),
        new BenchCase("Recursion_Asm",   SourceCasesNanasm.recursionMc,       runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("Pointer",         SourceCasesNantucC.pointerMc,        runs, warmup),
        new BenchCase("Pointer_Asm",     SourceCasesNanasm.pointerMc,         runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("Struct",          SourceCasesNantucC.structMc,         runs, warmup),
        new BenchCase("Struct_Asm",      SourceCasesNanasm.structMc,          runs, warmup, Language: SourceLanguage.Nanasm),
        new BenchCase("Sort",            SourceCasesNantucC.sortMc,           runs, warmup),
        new BenchCase("Sort_Asm",        SourceCasesNanasm.sortMc,            runs, warmup, Language: SourceLanguage.Nanasm),
    ];

    // ─────────── Дочерний режим ───────────
    private static int RunChildMode()
    {
        if (_jsonPath is null)
        {
            Console.Error.WriteLine("В режиме --child обязателен --json <path>");
            return 4;
        }

        var bench = AllCases(_runs, _runsWarmup).FirstOrDefault(c => c.Name == _childName);
        if (bench is null)
        {
            Console.Error.WriteLine($"Неизвестный бенчмарк: {_childName}");
            return 2;
        }

        using var host = HostFactory.CreateDefault();
        int deviceId = host.Emulator.RegisterDevice(
            DeviceSpec.Create(ramSize: RamSize.MB64, name: "ConsoleVM"), 0);

        var runner = new BenchRunner(host, deviceId, bench);
        if (!runner.TryPrepare())
        {
            Console.Error.WriteLine($"prepare failed: {bench.Name}");
            return 3;
        }

        for (int i = 0; i < bench.WarmupRuns; i++) runner.Warmup();
        for (int i = 0; i < bench.Runs; i++) runner.RunOnce();

        string? disasm = (_diz && runner.Program is { } prog)
            ? prog.DisassembleToString()
            : null;

        var dto = new ChildResult(
            Name: bench.Name,
            IsAsm: bench.Language == SourceLanguage.Nanasm,
            Runs: bench.Runs,
            Warmup: bench.WarmupRuns,
            StepsOnce: runner.StepsOnce,
            ElapsedSeconds: [.. runner.ElapsedSecondsLog],
            Mips: [.. runner.MipsLogs],
            Disassembly: disasm);

        File.WriteAllText(_jsonPath, JsonSerializer.Serialize(dto, JsonOpts));
        return 0;
    }

    // ─────────── Родитель: in-process (как раньше) ───────────
    private static int RunParentInProcess(BenchCase[] cases)
    {
        using var host = HostFactory.CreateDefault();
        int deviceId = host.Emulator.RegisterDevice(
            DeviceSpec.Create(ramSize: RamSize.MB64, name: "ConsoleVM"), 0);

        var sb = new StringBuilder();
        var runners = cases.Select(c => new BenchRunner(host, deviceId, c)).ToArray();

        int totalSteps = runners.Sum(r => r.Case.WarmupRuns + r.Case.Runs);
        int globalStep = 0;
        var totalSw = Stopwatch.StartNew();

        for (int ti = 0; ti < runners.Length; ti++)
        {
            var runner = runners[ti];
            string name = runner.Case.Name;
            int testIndex = ti + 1;
            int testTotal = runners.Length;
            int phaseTotal = runner.Case.WarmupRuns + runner.Case.Runs;
            int phaseStep = 0;

            PrintTestHeader(testIndex, testTotal, name,
                runner.Case.WarmupRuns, runner.Case.Runs, totalSw);

            if (!runner.TryPrepare())
            {
                sb.AppendLine($"Test '{name}': prepare failed");
                globalStep += phaseTotal;
                PrintProgress(testIndex, testTotal, name, "fail", 0, 0,
                    phaseTotal, phaseTotal, globalStep, totalSteps,
                    forceNewLine: true, failed: true);
                continue;
            }

            for (int i = 0; i < runner.Case.WarmupRuns; i++)
            {
                runner.Warmup();
                phaseStep++; globalStep++;
                PrintProgress(testIndex, testTotal, name, "warm", i + 1, runner.Case.WarmupRuns,
                    phaseStep, phaseTotal, globalStep, totalSteps, totalSw);
            }

            for (int i = 0; i < runner.Case.Runs; i++)
            {
                runner.RunOnce();
                phaseStep++; globalStep++;
                PrintProgress(testIndex, testTotal, name, "run", i + 1, runner.Case.Runs,
                    phaseStep, phaseTotal, globalStep, totalSteps, totalSw);
            }

            PrintProgress(testIndex, testTotal, name, "done", phaseTotal, phaseTotal,
                phaseStep, phaseTotal, globalStep, totalSteps, totalSw, forceNewLine: true);

            AppendBenchReport(sb, name, runner.StepsOnce,
                runner.ElapsedSecondsLog, runner.MipsLogs,
                _diz ? runner.Program?.DisassembleToString() : null);
        }
        totalSw.Stop();

        var summaries = runners
            .Select(r => (r.Case,
                Summary: r.ElapsedSecondsLog.Count > 0 ? FromRunner(r) : null))
            .ToList();
        PrintSummary(sb, summaries);

        var runRows = runners
            .Select(r => (
                r.Case.Name, r.StepsOnce,
                (IReadOnlyList<double>)r.ElapsedSecondsLog,
                (IReadOnlyList<double>)r.MipsLogs))
            .ToList();
        SaveAndPrint(sb, runRows);
        return 0;
    }

    // ─────────── Родитель: изолированный ───────────
    private static int RunParentIsolated(BenchCase[] cases)
    {
        var sb = new StringBuilder();
        var results = new ChildResult?[cases.Length];
        var failed = new List<string>();
        var swTotal = Stopwatch.StartNew();
        var sem = new SemaphoreSlim(Math.Max(1, _parallel));

        Console.WriteLine(
            $"Изолированный запуск: {cases.Length} бенчмарков, параллельно {_parallel}, " +
            $"runs={_runs}, warmup={_runsWarmup}, d={_diz}");

        var tasks = cases.Select((c, i) => Task.Run(async () =>
        {
            await sem.WaitAsync();
            try
            {
                string tmp = AllocateChildJsonPath();
                var sw = Stopwatch.StartNew();
                try
                {
                    Console.WriteLine($"[run ] {c.Name}");
                    var psi = MakeChildPsi(c.Name, c.Runs, c.WarmupRuns, tmp);
                    using var p = Process.Start(psi)!;
                    string err = await p.StandardError.ReadToEndAsync();
                    await p.WaitForExitAsync();
                    sw.Stop();

                    if (p.ExitCode != 0)
                    {
                        failed.Add(c.Name);
                        Console.Error.WriteLine(
                            $"[fail] {c.Name} exit={p.ExitCode} ({sw.Elapsed.TotalSeconds:F1}s): {err.Trim()}");
                        return;
                    }

                    var dto = JsonSerializer.Deserialize<ChildResult>(
                        await File.ReadAllTextAsync(tmp), JsonOpts);
                    results[i] = dto;
                    Console.WriteLine($"[done] {c.Name} ({sw.Elapsed.TotalSeconds:F1}s)");
                }
                finally
                {
                    try { File.Delete(tmp); } catch { /* ignore */ }
                }
            }
            finally
            {
                sem.Release();
            }
        })).ToArray();

        Task.WaitAll(tasks);
        swTotal.Stop();

        for (int i = 0; i < cases.Length; i++)
        {
            var dto = results[i];
            if (dto is null) continue;
            AppendBenchReport(sb, dto.Name, dto.StepsOnce,
                dto.ElapsedSeconds, dto.Mips, dto.Disassembly);
        }

        var summaries = cases.Select((c, i) =>
        {
            var dto = results[i];
            return (Case: c, Summary: dto is null ? null : FromDto(dto));
        }).ToList();

        if (failed.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine($"FAILED: {string.Join(", ", failed)}");
        }
        PrintSummary(sb, summaries);

        var runRows = results
            .Where(d => d is not null)
            .Select(d => (
                d!.Name, d.StepsOnce,
                (IReadOnlyList<double>)d.ElapsedSeconds,
                (IReadOnlyList<double>)d.Mips))
            .ToList();
        SaveAndPrint(sb, runRows);

        Console.WriteLine($"Всего: {swTotal.Elapsed.TotalSeconds:F1}s " +
                          $"(успешно {cases.Length - failed.Count}/{cases.Length})");
        return failed.Count == 0 ? 0 : 1;
    }

    private static string AllocateChildJsonPath()
    {
        // Пробуем сначала каталог рядом с приложением (гарантированно пишем туда же
        // в SaveAndPrint → logs/*.txt), затем LocalAppData, затем %TEMP% как last resort.
        var candidates = new List<string>
    {
        Path.Combine(AppContext.BaseDirectory, "tmp"),
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Nantuc.Benchmarks", "tmp"),
        Path.Combine(Path.GetTempPath(), "Nantuc.Benchmarks", "tmp"),
    };

        var errors = new StringBuilder();
        foreach (var dir in candidates)
        {
            try
            {
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, $"nantuc_bench_{Guid.NewGuid():N}.json");

                // Pre-create: проверяем, что каталог пишется из родителя.
                // Дочерний процесс работает с тем же пользователем и теми же правами,
                // поэтому если родитель смог создать файл — ребёнок сможет перезаписать.
                File.WriteAllText(path, "");
                return path;
            }
            catch (Exception ex)
            {
                errors.AppendLine($"  {dir}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        throw new InvalidOperationException(
            "Не удалось создать временный файл для передачи результатов между процессами.\n" +
            "Попробованные каталоги:\n" + errors +
            "\nЕсли все они недоступны — вероятно, антивирус/EDR блокирует запись, " +
            "либо TEMP перенаправлен в read-only. Добавьте исключение для приложения " +
            "или запускайте без --isolate.");
    }
    private static ProcessStartInfo MakeChildPsi(string name, int runs, int warmup, string jsonPath)
    {
        var psi = new ProcessStartInfo
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };

        string? proc = Environment.ProcessPath;
        bool isDotnetHost = proc is null
            || Path.GetFileNameWithoutExtension(proc)
                .Equals("dotnet", StringComparison.OrdinalIgnoreCase);

        if (!isDotnetHost)
        {
            psi.FileName = proc!;
        }
        else
        {
            var dll = Assembly.GetEntryAssembly()?.Location;
            if (string.IsNullOrEmpty(dll))
                throw new InvalidOperationException(
                    "Single-file publish не поддержан для --isolate. " +
                    "Используйте apphost или --in-process (без --isolate).");

            psi.FileName = proc ?? "dotnet";
            psi.ArgumentList.Add("exec");
            psi.ArgumentList.Add(dll);
        }

        psi.ArgumentList.Add("--child"); psi.ArgumentList.Add(name);
        psi.ArgumentList.Add("-r"); psi.ArgumentList.Add(runs.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("-w"); psi.ArgumentList.Add(warmup.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--json"); psi.ArgumentList.Add(jsonPath);
        if (_diz) psi.ArgumentList.Add("-d");
        return psi;
    }

    // ─────────── Сводки ───────────
    private static BenchSummary FromRunner(BenchRunner r)
    {
        var m = StatsResult.From(r.MipsLogs);
        var e = StatsResult.From(r.ElapsedSecondsLog);
        double total = 0;
        var es = r.ElapsedSecondsLog;
        for (int i = 0; i < es.Count; i++) total += es[i];

        return new BenchSummary(
            GroupName: r.Case.Name.Replace("_Asm", "", StringComparison.Ordinal),
            IsAsm: r.Case.Name.EndsWith("_Asm", StringComparison.Ordinal),
            TrimmedMips: m.TrimmedMean10,
            PeakMips: r.PeakMips,
            CvPercent: m.CV * 100,
            NsPerInstr: e.Min * 1e9 / Math.Max(1, r.StepsOnce),
            TotalSeconds: total,
            MeanSeconds: e.Mean,
            MinSeconds: e.Min,
            MaxSeconds: e.Max,
            StepsOnce: r.StepsOnce);
    }

    private static BenchSummary FromDto(ChildResult d)
    {
        var m = StatsResult.From(d.Mips);
        var e = StatsResult.From(d.ElapsedSeconds);
        double total = 0;
        for (int i = 0; i < d.ElapsedSeconds.Length; i++) total += d.ElapsedSeconds[i];

        return new BenchSummary(
            GroupName: d.Name.Replace("_Asm", "", StringComparison.Ordinal),
            IsAsm: d.IsAsm,
            TrimmedMips: m.TrimmedMean10,
            PeakMips: d.StepsOnce / Math.Max(1e-9, e.Min) / 1_000_000.0,
            CvPercent: m.CV * 100,
            NsPerInstr: e.Min * 1e9 / Math.Max(1, d.StepsOnce),
            TotalSeconds: total,
            MeanSeconds: e.Mean,
            MinSeconds: e.Min,
            MaxSeconds: e.Max,
            StepsOnce: d.StepsOnce);

    }

    private static void PrintSummary(
        StringBuilder sb,
        IReadOnlyList<(BenchCase Case, BenchSummary? Summary)> all)
    {
        const string Suffix = "_Asm";

        var pairs = all
            .GroupBy(
                x => x.Case.Name.EndsWith(Suffix, StringComparison.Ordinal)
                    ? x.Case.Name[..^Suffix.Length]
                    : x.Case.Name,
                StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => (
                Name: g.Key,
                C: g.FirstOrDefault(x => !x.Case.Name.EndsWith(Suffix, StringComparison.Ordinal)).Summary,
                Asm: g.FirstOrDefault(x => x.Case.Name.EndsWith(Suffix, StringComparison.Ordinal)).Summary
            ))
            .ToList();

        // ── 1. Сводка по инструкциям и MIPS ──
        string sep1 = new('=', 124);
        string subSep1 = "  " + new string('─', 122);

        sb.AppendLine(sep1);
        sb.AppendLine("  SUMMARY   (MIPS: trim10 = устойчиво к JIT/GC; Asm/C = во сколько раз asm быстрее C)");
        sb.AppendLine("  Asm/C(t) ≈ Steps C/Asm × MIPS Asm/C — быстрый шаг даёт MIPS, меньший шаг даёт Steps; произведение даёт время");
        sb.AppendLine(sep1);
        sb.AppendLine($"  {"Benchmark",-15} {"C steps(M)",11} {"Asm steps(M)",13} {"Steps C/Asm",12} {"C MIPS",8} {"Asm MIPS",10} {"MIPS Asm/C",11} {"C CV%",7} {"Asm CV%",9} {"C ns/i",8} {"Asm ns/i",9}");
        sb.AppendLine(subSep1);

        foreach (var (name, c, a) in pairs)
        {
            string stepsRatio = FormatRatio(c?.StepsOnce, a?.StepsOnce);
            string mipsRatio = FormatRatio(a?.TrimmedMips, c?.TrimmedMips);

            sb.AppendLine(
                $"  {name,-15} " +
                $"{Num(c?.StepsOnce / 1e6, "F2"),11} " +
                $"{Num(a?.StepsOnce / 1e6, "F2"),13} " +
                $"{stepsRatio,12} " +
                $"{Num(c?.TrimmedMips),8} " +
                $"{Num(a?.TrimmedMips),10} " +
                $"{mipsRatio,11} " +
                $"{Num(c?.CvPercent),7} " +
                $"{Num(a?.CvPercent),9} " +
                $"{Num(c?.NsPerInstr, "F2"),8} " +
                $"{Num(a?.NsPerInstr, "F2"),9}");
        }
        sb.AppendLine(sep1);

        // ── 2. Сводка по общему времени ──
        string sep2 = new('=', 128);
        string subSep2 = "  " + new string('─', 126);

        sb.AppendLine();
        sb.AppendLine(sep2);
        sb.AppendLine("  SUMMARY: TOTAL TIME   (elapsed across runs; Asm/C(t) = C_total / Asm_total, >1 ⇒ Asm быстрее)");
        sb.AppendLine(sep2);
        sb.AppendLine($"  {"Benchmark",-15} {"C steps(M)",11} {"Asm steps(M)",13} {"C total(s)",11} {"Asm total(s)",13} {"C mean(s)",11} {"Asm mean(s)",12} {"C min(s)",10} {"Asm min(s)",11} {"Asm/C(t)",9}");
        sb.AppendLine(subSep2);

        foreach (var (name, c, a) in pairs)
        {
            string timeRatio = FormatRatio(c?.TotalSeconds, a?.TotalSeconds);

            sb.AppendLine(
                $"  {name,-15} " +
                $"{Num(c?.StepsOnce / 1e6, "F2"),11} " +
                $"{Num(a?.StepsOnce / 1e6, "F2"),13} " +
                $"{Num(c?.TotalSeconds, "F3"),11} " +
                $"{Num(a?.TotalSeconds, "F3"),13} " +
                $"{Num(c?.MeanSeconds, "F4"),11} " +
                $"{Num(a?.MeanSeconds, "F4"),12} " +
                $"{Num(c?.MinSeconds, "F4"),10} " +
                $"{Num(a?.MinSeconds, "F4"),11} " +
                $"{timeRatio,9}");
        }
        sb.AppendLine(sep2);
    }

    private static string FormatRatio(double? numerator, double? denominator)
    {
        if (numerator is > 0 && denominator is > 0)
            return $"{numerator.Value / denominator.Value:F2}x";
        return "-";
    }

    private static void AppendBenchReport(
        StringBuilder sb, string name, long steps,
        IReadOnlyList<double> elapsed, IReadOnlyList<double> mips,
        string? disassembly)
    {
        var e = StatsResult.From(elapsed);
        var m = StatsResult.From(mips);
        double peak = steps / Math.Max(1e-9, e.Min) / 1_000_000.0;
        double nsPer = e.Min * 1e9 / Math.Max(1, steps);

        double totalSec = 0;
        for (int i = 0; i < elapsed.Count; i++) totalSec += elapsed[i];

        sb.AppendLine($"Test '{name}':");
        sb.AppendLine();
        sb.AppendLine($"  Steps={steps,13:N0}  MIPS peak={peak,7:F1}  trim10={m.TrimmedMean10,7:F1}  " +
                      $"CV={m.CV * 100,4:F1}%  ns/i={nsPer,6:F2}");
        sb.AppendLine($"  Time total={totalSec,7:F3}s  mean={e.Mean,7:F4}s  " +
                      $"min={e.Min,7:F4}s  max={e.Max,7:F4}s");

        if (_mode == OutputMode.Quiet)
        {
            sb.AppendLine();
            return;
        }

        sb.AppendLine();

        if (_mode == OutputMode.Verbose)
        {
            sb.AppendLine("  Elapsed (s) per iteration:");
            AppendIterations(sb, elapsed, "F4");
            sb.AppendLine();

            sb.AppendLine("  Elapsed stats (s):");
            AppendStatsExtended(sb, e);
            sb.AppendLine();

            sb.AppendLine("  MIPS stats:");
            AppendStatsExtended(sb, m);
            sb.AppendLine();
        }
        else
        {
            sb.AppendLine("  Elapsed stats (s):");
            AppendStatsCompact(sb, e);
            sb.AppendLine();

            sb.AppendLine("  MIPS stats:");
            AppendStatsCompact(sb, m);
            sb.AppendLine();
        }

        double jit = e.SecondHalfMean == 0
            ? 0
            : (e.FirstHalfMean - e.SecondHalfMean) / e.SecondHalfMean * 100.0;
        sb.AppendLine($"  JIT impact: {jit:+0.0;-0.0;0}%  " +
                      $"(firstHalf={e.FirstHalfMean:F4}, secondHalf={e.SecondHalfMean:F4})");
        sb.AppendLine();

        if (_diz && disassembly is not null)
        {
            sb.AppendLine("  Disassembly:");
            sb.AppendLine(disassembly);
            sb.AppendLine();
        }
    }

    private static void AppendStatsCompact(StringBuilder sb, StatsResult s) =>
        sb.AppendLine($"    mean={s.Mean:F4}  median={s.Median:F4}  min={s.Min:F4}  " +
                      $"max={s.Max:F4}  trim10={s.TrimmedMean10:F4}  " +
                      $"CV={s.CV * 100:F2}%  N={s.N}");

    private static void AppendStatsExtended(StringBuilder sb, StatsResult s)
    {
        sb.AppendLine($"\t    mean:        {s.Mean,10:F4}");
        sb.AppendLine($"\t    trim 10%:    {s.TrimmedMean10,10:F4}");
        sb.AppendLine($"\t    trim 5%:     {s.TrimmedMean5,10:F4}");
        sb.AppendLine($"\t    median:      {s.Median,10:F4}");
        sb.AppendLine($"\t    gmean:       {s.GeometricMean,10:F4}");
        sb.AppendLine($"\t    min:         {s.Min,10:F4}");
        sb.AppendLine($"\t    p1:          {s.P1,10:F4}");
        sb.AppendLine($"\t    p5:          {s.P5,10:F4}");
        sb.AppendLine($"\t    p25:         {s.P25,10:F4}");
        sb.AppendLine($"\t    p75:         {s.P75,10:F4}");
        sb.AppendLine($"\t    p95:         {s.P95,10:F4}");
        sb.AppendLine($"\t    p99:         {s.P99,10:F4}");
        sb.AppendLine($"\t    max:         {s.Max,10:F4}");
        sb.AppendLine($"\t    range:       {s.Range,10:F4}");
        sb.AppendLine($"\t    IQR:         {s.IQR,10:F4}");
        sb.AppendLine($"\t    stddev:      {s.StdDev,10:F4}");
        sb.AppendLine($"\t    CV:          {s.CV * 100,10:F2}%");
        sb.AppendLine($"\t    skew:        {s.Skewness,10:F4}");
        sb.AppendLine($"\t    1st half:    {s.FirstHalfMean,10:F4}");
        sb.AppendLine($"\t    2nd half:    {s.SecondHalfMean,10:F4}");
        sb.AppendLine($"\t    N:           {s.N,10}");
    }

    private static void AppendIterations(StringBuilder sb, IReadOnlyList<double> logs, string format)
    {
        sb.AppendLine("\tIterations:");
        if (logs.Count == 0)
        {
            sb.AppendLine("\t\t<нет данных>");
            return;
        }
        for (int i = 0; i < logs.Count; i++)
            sb.Append("\t\t[")
              .Append((i + 1).ToString("D3"))
              .Append("] ")
              .AppendLine(logs[i].ToString(format, CultureInfo.InvariantCulture));
    }

    // ─────────── Сохранение отчёта ───────────
    private static void SaveAndPrint(
        StringBuilder sb,
        IReadOnlyList<(string Name, long Steps,
                       IReadOnlyList<double> Elapsed,
                       IReadOnlyList<double> Mips)> perRun)
    {
        Console.WriteLine();
        Console.WriteLine(sb.ToString());

        var time = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"result_Benchmark_Logs_{time}.txt");
        File.WriteAllText(path, sb.ToString());
        Console.WriteLine($"Логи сохранены: \"{path}\"");

        if (_csv)
        {
            var csvPath = Path.ChangeExtension(path, ".csv");
            var csv = new StringBuilder("test,iter,elapsed_s,mips,steps\n");
            foreach (var (name, steps, elapsed, mips) in perRun)
                for (int i = 0; i < elapsed.Count; i++)
                    csv.AppendLine(
                        $"{name},{i + 1}," +
                        $"{elapsed[i].ToString("F6", CultureInfo.InvariantCulture)}," +
                        $"{mips[i].ToString("F2", CultureInfo.InvariantCulture)}," +
                        $"{steps}");
            File.WriteAllText(csvPath, csv.ToString());
            Console.WriteLine($"CSV сохранён:   \"{csvPath}\"");
        }

        if (!Console.IsInputRedirected)
            Console.ReadLine();
    }

    // ─────────── Прогресс-бар ───────────
    private const int ProgressBarWidth = 24;

    private static void PrintTestHeader(int index, int total, string name,
        int warm, int runs, Stopwatch? totalSw = null)
    {
        if (Console.IsOutputRedirected) return;

        string elapsed = totalSw is null ? "" : $" elapsed {FormatTime(totalSw.Elapsed)}";
        Console.WriteLine();
        Console.WriteLine($"=== [{index}/{total}] {name}  (warmup={warm}, runs={runs}){elapsed} ===");
    }

    private static void PrintProgress(
        int testIndex, int testTotal, string test,
        string phase, int done, int phaseTotal,
        int phaseStep, int phaseStepsTotal,
        int globalStep, int globalTotal,
        Stopwatch? totalSw = null,
        bool forceNewLine = false,
        bool failed = false)
    {
        if (Console.IsOutputRedirected)
        {
            if (phaseStep % 10 == 0 || forceNewLine)
                Console.WriteLine(
                    $"[{testIndex}/{testTotal}] {test} {phase} {done}/{phaseTotal}");
            return;
        }

        double globalPct = globalTotal <= 0 ? 1.0 : (double)globalStep / globalTotal;
        double testPct = phaseStepsTotal <= 0 ? 1.0 : (double)phaseStep / phaseStepsTotal;

        int filled = Math.Clamp((int)Math.Round(globalPct * ProgressBarWidth), 0, ProgressBarWidth);
        string bar = new string('▓', filled) + new string('░', ProgressBarWidth - filled);

        string marker = failed ? "✗" : (phase == "done" ? "+" : "-");
        string phaseStr = phase is "done" or "fail"
            ? $"{phase,-4}"
            : $"{phase,-4} {done,3}/{phaseTotal,-3}";

        string eta = "";
        if (totalSw is not null && globalStep > 0 && globalStep < globalTotal)
        {
            double avgPerStep = totalSw.Elapsed.TotalSeconds / globalStep;
            var remain = TimeSpan.FromSeconds(avgPerStep * (globalTotal - globalStep));
            eta = $" | ETA {FormatTime(remain)}";
        }

        string line =
            $"{marker} [{testIndex,2}/{testTotal,-2}] {test,-13} | {phaseStr} " +
            $"| test {testPct,6:P1} | total {globalStep,4}/{globalTotal,-4} {globalPct,6:P1} " +
            $"{bar}{eta}";

        int width = SafeWindowWidth();
        if (line.Length < width) line = line.PadRight(width);
        else if (line.Length > width) line = line[..width];

        Console.Write('\r');
        Console.Write(line);

        if (forceNewLine) Console.WriteLine();
    }

    private static string FormatTime(TimeSpan t)
    {
        if (t.TotalHours >= 1) return $"{(int)t.TotalHours}h{t.Minutes:D2}m{t.Seconds:D2}s";
        if (t.TotalMinutes >= 1) return $"{t.Minutes}m{t.Seconds:D2}s";
        return $"{t.TotalSeconds:F1}s";
    }

    private static int SafeWindowWidth()
    {
        try { return Math.Max(60, Console.WindowWidth); }
        catch { return 140; }
    }

    // ─────────── Парсинг аргументов ───────────
    private static void ParseArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-r" when TryReadInt(args, ref i, out int runs):
                    _runs = runs; break;
                case "-w" when TryReadInt(args, ref i, out int warmup):
                    _runsWarmup = warmup; break;
                case "-d": _diz = true; break;
                case "-q": _mode = OutputMode.Quiet; break;
                case "-v": _mode = OutputMode.Verbose; break;
                case "--csv": _csv = true; break;
                case "--isolate": _isolate = true; break;
                case "--parallel" when TryReadInt(args, ref i, out int par):
                    _parallel = Math.Max(1, par); break;
                case "--json" when i + 1 < args.Length:
                    _jsonPath = args[++i]; break;
                case "--child" when i + 1 < args.Length:
                    _childName = args[++i]; break;
                case "--child":
                    Console.Error.WriteLine("--child требует имя бенчмарка.");
                    Environment.Exit(2); break;
                case "--json":
                    Console.Error.WriteLine("--json требует путь к файлу.");
                    Environment.Exit(2); break;
                default:
                    Console.Error.WriteLine($"Неизвестный аргумент: {args[i]}");
                    break;
            }
        }

        if (_runs <= 0) { Console.Error.WriteLine("-r должно быть > 0"); Environment.Exit(2); }
        if (_runsWarmup < 0) { Console.Error.WriteLine("-w должно быть >= 0"); Environment.Exit(2); }
    }

    private static bool TryReadInt(string[] args, ref int index, out int value)
    {
        value = 0;
        if (index + 1 >= args.Length)
        {
            Console.Error.WriteLine($"Не указано значение для флага {args[index]}.");
            return false;
        }
        string next = args[++index];
        if (!int.TryParse(next, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
        {
            Console.Error.WriteLine(
                $"Неверное значение для флага {args[index - 1]} ('{next}').");
            return false;
        }
        return true;
    }

    // ─────────── Утилиты ───────────
    private static string Num(double? v, string fmt = "F1") =>
        v is null ? "-" : v.Value.ToString(fmt, CultureInfo.InvariantCulture);
}