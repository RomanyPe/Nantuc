// scripts/create-code-metrics.csx
//
// Отдельный скрипт для dotnet-script.
// Генерирует docs/METRICS.md и docs/Metrics/METRICS-*.md через codemetrics,
// нормализует абсолютные пути к корню репозитория.
//
// Запуск (из корня или из папки scripts):
//   dotnet script scripts/create-code-metrics.csx
//
// Требования:
//   - .NET SDK / dotnet-script
//   - codemetrics в PATH
//   - запуск внутри git-репозитория

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;

static class Program
{
    static readonly string[] Projects =
    [
        "src/Nantuc.CLI/Nantuc.CLI.csproj",
        "src/Nantuc.Common/Nantuc.Common.csproj",
        "src/Nantuc.Compiler/Nantuc.Compiler.csproj",
        "src/Nantuc.Contracts/Nantuc.Contracts.csproj",
        "src/Nantuc.Diagnostics/Nantuc.Diagnostics.csproj",
        "src/Nantuc.Kernel/Nantuc.Kernel.csproj",
        "src/Nantuc.VmApplication.Extension/Nantuc.VmApplication.Extensions.csproj",
        "src/Nantuc.VmApplication/Nantuc.VmApplication.csproj",
        "samples/Nantuc.Samples.Minimal/Nantuc.Samples.Minimal.csproj",
        "samples/Nantuc.Samples.Scratch/Nantuc.Samples.Scratch.csproj",
        "samples/Nantuc.Samples.InWeb/Nantuc.Samples.InWeb.csproj",
        "benchmarks/Nantuc.Benchmarks/Nantuc.Benchmarks.csproj",
        "benchmarks/Nantuc.Benchmarks.BenchmarkDotNet/Nantuc.Benchmarks.BenchmarkDotNet.csproj",
        "benchmarks/Nantuc.Benchmarks.Core/Nantuc.Benchmarks.Core.csproj",
        "tests/Nantuc.CLI.Tests/Nantuc.CLI.Tests.csproj",
        "tests/Nantuc.VmApplication.Tests/Nantuc.Tests.csproj",
    ];

    public static int Execute(string[] args)
    {
        var (gitRc, topLevel, _) = Capture("git", "rev-parse", "--show-toplevel");
        if (gitRc != 0 || string.IsNullOrWhiteSpace(topLevel))
        {
            Console.Error.WriteLine("error: не внутри git-репозитория");
            return 1;
        }
        Directory.SetCurrentDirectory(topLevel.Trim());

        if (Capture("codemetrics", "--version").Code != 2)
        {
            Console.Error.WriteLine("error: codemetrics не найден в PATH. Установите его или укажите полный путь.");
            return 1;
        }

        Directory.CreateDirectory("docs/Metrics");

        // Полный путь к корню репозитория с завершающим слешем
        string rootDir = Path.GetFullPath(Directory.GetCurrentDirectory())
                             .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                         + Path.DirectorySeparatorChar;

        // URI-вариант на случай ссылок вида file:///C:/...
        string rootUri = new Uri(rootDir).AbsoluteUri;

        void NormalizePaths(string markdownPath)
        {
            if (!File.Exists(markdownPath))
                return;

            string content = File.ReadAllText(markdownPath);

            // 1. URI-пути
            content = content.Replace(rootUri, string.Empty, StringComparison.OrdinalIgnoreCase);

            // 2. Обычные абсолютные пути к корню решения
            content = content.Replace(rootDir, string.Empty, StringComparison.OrdinalIgnoreCase);

            // 3. Обратные слеши Windows -> прямые
            content = content.Replace('\\', '/');

            File.WriteAllText(markdownPath, content);
        }

        int mrc = RunVisible("codemetrics", "Nantuc.slnx", "--format", "markdown", "--output", "docs/METRICS.md");
        if (mrc != 0)
        {
            Console.Error.WriteLine("error: codemetrics failed for Nantuc.slnx");
            return mrc;
        }
        NormalizePaths("docs/METRICS.md");

        foreach (var proj in Projects)
        {
            string name = Path.GetFileNameWithoutExtension(proj);
            string outputPath = $"docs/Metrics/METRICS-{name}.md";

            int rc = RunVisible("codemetrics", proj, "--format", "markdown",
                                "--output", outputPath);
            if (rc != 0)
            {
                Console.Error.WriteLine($"warning: не удалось сгенерировать метрики для {proj}");
                continue;
            }

            NormalizePaths(outputPath);
        }

        return 0;
    }

    static (int Code, string StdOut, string StdErr) Capture(string exe, params string[] args)
    {
        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        try
        {
            using var p = Process.Start(psi)!;
            string stdout = p.StandardOutput.ReadToEnd();
            string stderr = p.StandardError.ReadToEnd();
            p.WaitForExit();
            return (p.ExitCode, stdout, stderr);
        }
        catch (Win32Exception)
        {
            return (127, "", $"{exe}: command not found");
        }
    }

    static int RunVisible(string exe, params string[] args)
    {
        var (code, stdout, stderr) = Capture(exe, args);
        if (stdout.Length > 0) Console.Write(stdout);
        if (stderr.Length > 0) Console.Error.Write(stderr);
        return code;
    }
}

// ---------- точка входа dotnet-script ----------
Environment.Exit(Program.Execute(Args?.ToArray() ?? []));
