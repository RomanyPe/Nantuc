// git-commit-changelog.cs
//
// Скрипт для dotnet-script.
//
// Берёт последнюю задокументированную (не [Unreleased]) секцию из CHANGELOG.md,
// использует её как текст коммита, делает `git add .`, коммитит, пушит и ставит тег.
// Текст коммита (и `-m MSG`, если задан) также используется как аннотация тега.
//
// Запуск:
//   dotnet script git-commit-changelog.cs
//   dotnet script git-commit-changelog.cs -- -m "extra" -t -S
//
// Требования:
//   - .NET SDK (для dotnet-script)
//   - codemetrics в PATH
//   - git-репозиторий с remote по умолчанию origin

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

static class Program
{
    // ---------- настройки ----------
    static string Changelog = "CHANGELOG.md";
    static bool IncludeUnreleased = false;
    static string Remote = "origin";
    static string Branch = "";
    static string ExtraMsg = "";
    static bool DryRun = false;
    static bool NoPush = false;
    static bool ForceTag = false;
    static bool SignTag = false;

    static readonly List<string> CleanupPaths = [];

    // ---------- очистка временных файлов ----------
    private static void Cleanup()
    {
        foreach (var p in CleanupPaths)
        {
            try
            {
                if (File.Exists(p)) File.Delete(p);
                else if (Directory.Exists(p)) Directory.Delete(p, true);
            }
            catch { /* ignore */ }
        }
    }

    // ---------- основной сценарий ----------
    public static int Execute(string[] args)
    {
        Changelog = Environment.GetEnvironmentVariable("CHANGELOG") ?? "CHANGELOG.md";

        var iu = Environment.GetEnvironmentVariable("INCLUDE_UNRELEASED");
        IncludeUnreleased = !string.IsNullOrEmpty(iu) && iu != "0";

        Remote = Environment.GetEnvironmentVariable("REMOTE") ?? "origin";
        Branch = Environment.GetEnvironmentVariable("BRANCH") ?? "";

        try
        {
            var parseResult = ParseArgs(args);
            if (parseResult.HasValue) return parseResult.Value;
            return Run();
        }
        finally
        {
            Cleanup();
        }
    }

    // ---------- основной сценарий ----------
    private static int Run()
    {
        // ---------- проверки ----------
        if (Capture("git", "rev-parse", "--git-dir").Code != 0)
        {
            Console.Error.WriteLine("error: не внутри git-репозитория");
            return 1;
        }

        if (Capture("codemetrics", "--version").Code != 2)
        {
            Console.Error.WriteLine("error: codemetrics не найден в PATH. Установите его или укажите полный путь.");
            return 1;
        }

        if (!File.Exists(Changelog))
        {
            Console.Error.WriteLine($"error: changelog не найден: {Changelog}");
            return 1;
        }

        if (string.IsNullOrEmpty(Branch))
        {
            var (code, stdout, _) = Capture("git", "rev-parse", "--abbrev-ref", "HEAD");
            if (code != 0) return 1;
            Branch = stdout.Trim();
            if (Branch == "HEAD")
            {
                Console.Error.WriteLine("error: detached HEAD, укажите ветку через -b BRANCH");
                return 1;
            }
        }

        if (SignTag)
        {
            if (Capture("git", "config", "user.signingKey").Code != 0)
            {
                Console.Error.WriteLine("warning: user.signingKey не настроен - git попытается использовать ключ по умолчанию");
                Console.Error.WriteLine("         для SSH-подписи: git config --global user.signingKey ~/.ssh/id_ed25519.pub");
                Console.Error.WriteLine("                         git config --global gpg.format ssh");
            }
        }

        // ---------- извлечение секции из changelog ----------
        string section = ExtractSection(Changelog, IncludeUnreleased);
        if (string.IsNullOrWhiteSpace(section))
        {
            Console.Error.WriteLine($"error: в {Changelog} не найдена секция версии");
            return 1;
        }

        // ---------- построение сообщения коммита ----------
        var sectionLines = section.Split('\n');
        string header = Regex.Replace(sectionLines[0], @"^##\s+", "");
        string body = sectionLines.Length > 1 ? string.Join("\n", sectionLines.Skip(1)) : "";

        var sb = new StringBuilder();
        sb.Append(header);
        if (body.Trim().Length > 0) sb.Append("\n\n").Append(body);
        if (ExtraMsg.Length > 0) sb.Append("\n\n").Append(ExtraMsg);
        string commitMsg = sb.ToString();

        // ---------- preview ----------
        Console.WriteLine($"=== changelog section ({Changelog}) ===");
        Console.WriteLine(section);
        Console.WriteLine();
        Console.WriteLine("=== commit message ===");
        Console.WriteLine(commitMsg);
        Console.WriteLine("======================");
        Console.WriteLine();

        if (DryRun)
        {
            Console.WriteLine("dry run: пропускаем git add/commit/push и тег");
            return 0;
        }

        // ---------- временный файл с сообщением ----------
        string tmpMsg = Path.GetTempFileName();
        CleanupPaths.Add(tmpMsg);
        File.WriteAllText(tmpMsg, commitMsg + "\n");

        // ---------- генерация метрик по проектам ----------
        Directory.CreateDirectory("docs/Metrics");

        // Получаем полный путь к корню репозитория с завершающим слешем
        string rootDir = Path.GetFullPath(Directory.GetCurrentDirectory())
                             .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                         + Path.DirectorySeparatorChar;

        // Также готовим URI-вариант на случай ссылок вида file:///C:/...
        string rootUri = new Uri(rootDir).AbsoluteUri;

        void NormalizePaths(string markdownPath)
        {
            if (!File.Exists(markdownPath))
                return;

            string content = File.ReadAllText(markdownPath);

            // 1. Заменяем URI-пути (если codemetrics формирует кликабельные ссылки)
            content = content.Replace(rootUri, string.Empty, StringComparison.OrdinalIgnoreCase);

            // 2. Заменяем обычные абсолютные пути к корню решения
            content = content.Replace(rootDir, string.Empty, StringComparison.OrdinalIgnoreCase);

            // 3. Приводим обратные слеши Windows к прямым (для единообразия в Git)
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

        string[] projects =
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

        foreach (var proj in projects)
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

        // ---------- stage / commit ----------
        int addRc = RunVisible("git", "add", ".");
        if (addRc != 0) return addRc;

        if (Capture("git", "diff", "--cached", "--quiet").Code == 0)
        {
            Console.WriteLine("nothing to commit: нет изменений в индексе");
        }
        else
        {
            Console.WriteLine("=== staged changes ===");
            RunVisible("git", "status", "--short");
            Console.WriteLine("======================");

            int crc = RunVisible("git", "commit", "-F", tmpMsg);
            if (crc != 0) return crc;

            var (c, stdout, _) = Capture("git", "rev-parse", "--short", "HEAD");
            if (c == 0) Console.WriteLine($"commit: {stdout.Trim()}");
        }

        if (NoPush)
        {
            Console.WriteLine("push и тег пропущены (-p)");
            return 0;
        }

        Console.WriteLine($"push -> {Remote}/{Branch}");
        int prc = RunVisible("git", "push", Remote, Branch);
        if (prc != 0) return prc;
        Console.WriteLine("done");

        // ---------- версия и тег ----------
        var match = Regex.Match(header, @"[0-9]+\.[0-9]+\.[0-9]+([-+][0-9A-Za-z.-]+)?");
        if (!match.Success)
        {
            Console.Error.WriteLine($"warning: не удалось извлечь версию из '{header}' - тег не создан");
            return 0;
        }
        string tag = "v" + match.Value;

        // ---------- ветка "перезаписать тег" ----------
        if (ForceTag)
        {
            bool localExists = Capture("git", "rev-parse", tag).Code == 0;

            var (lrc, lso, _) = Capture("git", "ls-remote", "--tags", Remote, $"refs/tags/{tag}");
            bool remoteExists = lrc == 0 && !string.IsNullOrWhiteSpace(lso);

            if (localExists || remoteExists)
            {
                Console.WriteLine($"tag {tag} уже существует - перезаписываем (--tag)");
                if (localExists)
                {
                    int d = RunVisible("git", "tag", "-d", tag);
                    if (d != 0) return d;
                }
                if (remoteExists)
                {
                    int d = RunVisible("git", "push", Remote, $":refs/tags/{tag}");
                    if (d != 0) return d;
                }
            }

            Console.WriteLine($"tagging: {tag}{(SignTag ? " (signed)" : "")}");
            if (!CreateTag(tag, tmpMsg)) return 1;
            int trc = RunVisible("git", "push", Remote, tag);
            if (trc != 0) return trc;
            VerifyTag(tag);
            Console.WriteLine($"done: {tag} (перезаписан)");
            Console.WriteLine($"-> GitHub Actions workflow запущен по push тега {tag}");
            return 0;
        }

        // ---------- ветка "обычное поведение" ----------
        if (Capture("git", "rev-parse", tag).Code == 0)
        {
            Console.WriteLine($"tag {tag} уже существует - пропускаем создание (workflow не запустится)");
            Console.WriteLine("  чтобы перезаписать: запустите с --tag");
            Console.WriteLine($"  или вручную: git tag -d {tag} && git push {Remote} :{tag} \\");
            Console.WriteLine($"               && git tag -a {tag} -F <файл-с-сообщением> && git push {Remote} {tag}");
        }
        else
        {
            Console.WriteLine($"tagging: {tag}{(SignTag ? " (signed)" : "")}");
            if (!CreateTag(tag, tmpMsg)) return 1;
            int trc = RunVisible("git", "push", Remote, tag);
            if (trc != 0) return trc;
            VerifyTag(tag);
            Console.WriteLine($"done: {tag}");
            Console.WriteLine($"-> GitHub Actions workflow запущен по push тега {tag}");
        }

        return 0;
    }

    // ---------- извлечение секции ----------
    private static string ExtractSection(string path, bool includeUnreleased)
    {
        var lines = File.ReadAllLines(path);
        var result = new List<string>();
        bool found = false;

        foreach (var line in lines)
        {
            if (line.StartsWith("## "))
            {
                if (found) break;
                if (line.Contains("Unreleased") && !includeUnreleased) continue;
                found = true;
                result.Add(line);
                continue;
            }
            if (found) result.Add(line);
        }

        for (int i = 0; i < result.Count; i++)
            result[i] = result[i].TrimEnd();

        while (result.Count > 0 && result[result.Count - 1].Length == 0)
            result.RemoveAt(result.Count - 1);

        return string.Join("\n", result);
    }

    // ---------- создание / верификация тега ----------
    private static bool CreateTag(string tag, string msgFile)
    {
        int rc = SignTag
            ? RunVisible("git", "tag", "-s", tag, "-F", msgFile, "--cleanup=verbatim")
            : RunVisible("git", "tag", "-a", tag, "-F", msgFile, "--cleanup=verbatim");
        return rc == 0;
    }

    private static void VerifyTag(string tag)
    {
        if (!SignTag) return;
        if (Capture("git", "verify-tag", tag).Code == 0)
        {
            Console.WriteLine("signature: verified locally");
        }
        else
        {
            Console.WriteLine("signature: could not verify locally");
            Console.WriteLine("  для SSH-подписи настройте gpg.ssh.allowedSignersFile");
        }
    }

    // ---------- парсинг аргументов ----------
    private static int? ParseArgs(string[] args)
    {
        int i = 0;
        while (i < args.Length)
        {
            string arg = args[i];

            if (arg == "--") { i++; break; }

            if (arg.StartsWith("--"))
            {
                switch (arg)
                {
                    case "--tag": ForceTag = true; i++; continue;
                    case "--sign": SignTag = true; i++; continue;
                    default:
                        Console.Error.WriteLine($"error: unknown option {arg}");
                        PrintUsage();
                        return 1;
                }
            }

            if (arg.Length >= 2 && arg[0] == '-' && arg[1] != '-')
            {
                int j = 1;
                while (j < arg.Length)
                {
                    char c = arg[j];

                    if (c == 'm' || c == 'r' || c == 'b')
                    {
                        string val;
                        if (j + 1 < arg.Length)
                        {
                            val = arg.Substring(j + 1);
                            j = arg.Length;
                        }
                        else if (i + 1 < args.Length)
                        {
                            val = args[++i];
                            j = arg.Length;
                        }
                        else
                        {
                            Console.Error.WriteLine($"error: option -{c} requires an argument");
                            return 1;
                        }

                        switch (c)
                        {
                            case 'm': ExtraMsg = val; break;
                            case 'r': Remote = val; break;
                            case 'b': Branch = val; break;
                        }
                    }
                    else
                    {
                        switch (c)
                        {
                            case 't': ForceTag = true; break;
                            case 'S': SignTag = true; break;
                            case 'n': DryRun = true; break;
                            case 'p': NoPush = true; break;
                            case 'h': PrintUsage(); return 0;
                            default:
                                Console.Error.WriteLine($"error: unknown option -{c}");
                                PrintUsage();
                                return 1;
                        }
                        j++;
                    }
                }
                i++;
                continue;
            }

            break;
        }

        return null;
    }

    private static void PrintUsage()
    {
        string name = "git-commit-changelog";
        Console.WriteLine($@"Usage: {name} [options]

Options:
  -m ""MSG""      Дописать текст в конец сообщения коммита (и аннотации тега)
  -r REMOTE     Git-remote для push (по умолчанию: origin)
  -b BRANCH     Ветка для push (по умолчанию: текущая)
  -t, --tag     Перезаписать существующий тег (удалить локальный и удалённый)
  -S, --sign    Подписать тег (git tag -s) для верификации на GitHub
  -n            Dry-run: показать сообщение, не коммитить и не пушить
  -p            Только коммит, без push и без тега
  -h            Эта справка

Environment:
  CHANGELOG            Путь к changelog-файлу (по умолчанию: CHANGELOG.md)
  INCLUDE_UNRELEASED   Если 1 - предпочесть секцию [Unreleased] (по умолчанию: 0)
  REMOTE, BRANCH       То же, что -r и -b");
    }

    // ---------- запуск процессов ----------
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