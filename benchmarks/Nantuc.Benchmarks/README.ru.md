# Nantuc.Benchmarks - README

> Консольный бенчмарк виртуальной машины Nantuc: измеряет MIPS (million instructions per second), стабильность, JIT/warmup impact и статистику по серии прогонов на типовых нагрузках (память, ALU, вызовы, стек, битовые операции, умножение, ветвления, рекурсия, указатели, структуры, сортировка). Каждый алгоритм измеряется **дважды**: один раз - из **Nantuc C** (`SourceCasesNantucC`), второй - из рукописной программы на **Nanasm** (`SourceCasesNanasm`), всего 28 кейсов.  
> `Nantuc.Benchmarks` ссылается на `Nantuc.Benchmarks.Core`, а он - на `[Nantuc.VmApplication.Extensions](../../src/Nantuc.VmApplication.Extension/README.ru.md)` (транзитивно на `VmApplication`, `Compiler`, `Kernel`); `Core` также используют `Nantuc.Benchmarks` и `Nantuc.Benchmarks.BenchmarkDotNet`.  
> [← Корень](../../README.ru.md), [VmApplication](../../src/Nantuc.VmApplication/README.ru.md), [Extensions](../../src/Nantuc.VmApplication.Extension/README.ru.md), [Kernel](../../src/Nantuc.Kernel/README.ru.md), [Compiler](../../src/Nantuc.Compiler/README.ru.md)

## Содержание
- [Об этом модуле](#об-этом-модуле)
- [Дерево локального проекта](#дерево-локального-проекта)
- [API](#api)
- [Примеры для API](#примеры-для-api)
- [Приближенность модуля к пользователю](#приближенность-модуля-к-пользователю)
- [Условия для просмотра бенчмарков](#условия-для-просмотра-бенчмарков)
- [Особенная информация](#особенная-информация)
- [Что исправить](#что-исправить)

## Об этом модуле

`Nantuc.Benchmarks` - это не библиотека, а **консольное приложение** (`<OutputType>Exe</OutputType>`), которое:

1. Печатает отчёты по тестам и сравнительную сводку, пишет полный отчёт в `logs/result_Benchmark_Logs_YYYY-MM-DD_HH-mm-ss.txt`, а с `--csv` - ещё и CSV по итерациям рядом с ним. Интерактивный in-process запуск также рисует прогресс-бар (`PrintProgress`); `--isolate` печатает строки `[run ]`/`[done]` вместо него.
2. Создаёт `VmHost` через `VmHostFactory.CreateDefault`, регистрирует одну `Device` (RAM 64 MiB) на `sector 0`; в `--isolate` каждый дочерний процесс создаёт свой `VmHost` и `Device` для одного кейса.
3. Гоняет **28 фиксированных программ** - 14 программ на **Nantuc C** (`SourceCasesNantucC.cs`) и 14 программ на **Nanasm** для тех же алгоритмов (`SourceCasesNanasm.cs`), с именами `<Case>` и `<Case>_Asm`. По умолчанию каждая программа выполняется `WarmupRuns=40` + `Runs=40` раз (значения по умолчанию в `Program`; см. примечание про `launchSettings.json` ниже).
4. Собирает MIPS, elapsed, steps по каждому измеряемому прогону, считает статистику (`Stats`/`StatsResult`): mean, median, trimmed means, перцентили, CV, skewness, JIT-impact; сводка также показывает steps, CV, ns/instruction, total/mean/min elapsed и отношения Asm/C.
5. Принимает аргументы командной строки: `-r <N>` (прогонов на кейс), `-w <N>` (прогонов warmup на кейс), `-d` (добавлять дизассемблер), `-q`/`-v` (режим вывода), `--csv`, `--isolate`, `--parallel <N>` и внутреннюю пару `--child <Name>`/`--json <path>`; см. таблицу ниже.

Модуль - образец того, **как использовать `VmApplication` для измерений**: он не трогает `Kernel` напрямую, только через `VmHost`/`DeviceContext`, и показывает, что публичного API хватает для бенчмарка без хаков. Сравнение пар `X` и `X_Asm` показывает цену **C-фронтенда/кодогенерации** поверх той же VM.

Ключевые роли:
- **`Program.cs`** - точка входа и диспетчер (`RunChildMode` / `RunParentIsolated` / `RunParentInProcess`) + массив `AllCases(...)` (28 записей, C и `_Asm` вперемешку) + разбор аргументов + отчёты, сводка и CSV.
- **`SourceCasesNantucC.cs`** (в `Nantuc.Benchmarks.Core`) - 14 Nantuc C-программ как `public const string ...Mc` (`callMc`, `mathMc`, `aluTput1Mc`, `aluTput4Mc`, `aluTputMixedMc`, `memoryMc`, `bitOpsMc`, `mulMc`, `branchMc`, `divModMc`, `recursionMc`, `pointerMc`, `structMc`, `sortMc`).
- **`SourceCasesNanasm.cs`** (в `Nantuc.Benchmarks.Core`) - те же 14 алгоритмов, написанные вручную на Nanasm (`LDI`/`CMP`/`JZ`/`MOV`/`ADD`/`MULT_INT`/`CALL`/`STORE_IND.64`/...), с теми же константами и тем же числом итераций, что и C-половина.
- **`BenchRunner`** - раннер на один `BenchCase`: подготовка (`TryPrepare`), warmup, `RunOnce`, накопление логов и вычисление `PeakMips`/`StepsOnce`/`StepsVariance`.
- **`BenchCase`** (в `Nantuc.Benchmarks.Core`) - `record` с именем, текстом программы, числом прогонов, прогонов warmup, `Language` (`NantucC`/`Nanasm`) и (неиспользуемым) `ExpectedInstructions`.
- **`Stats`** / **`StatsResult`** (в `Nantuc.Benchmarks.Core`) - статистика: mean, median, перцентили, IQR, CV, trimmed means, geometric mean, skewness, half-means; `StatsResult` - обёртка `readonly record struct`, вычисляющая свойства из хранимого списка при каждом обращении.

## Дерево локального проекта

Код разделён на CLI-проект `Nantuc.Benchmarks` и общую библиотеку `Nantuc.Benchmarks.Core` (её используют `Nantuc.Benchmarks` и `Nantuc.Benchmarks.BenchmarkDotNet`):

```
benchmarks/
├── Nantuc.Benchmarks/                       # net10.0, Exe; ссылка -> Nantuc.Benchmarks.Core
│   ├── Nantuc.Benchmarks.csproj
│   ├── Program.cs                           # Main-диспетчер + AllCases + аргументы + отчёты/сводка/CSV
│   ├── BenchRunner.cs                       # BenchRunner + ListExtensions.ComputeVariance
│   └── Properties/launchSettings.json       # профиль "Nantuc.Benchmarks": --isolate -q
└── Nantuc.Benchmarks.Core/                  # net10.0, библиотека; ссылка -> VmApplication.Extensions
    ├── Nantuc.Benchmarks.Core.csproj
    ├── SourceCasesNantucC.cs                # все 14 Nantuc C-источников (callMc...sortMc)
    ├── SourceCasesNanasm.cs                 # те же 14 алгоритмов на Nanasm (callMc...sortMc)
    ├── BenchCase.cs                         # record BenchCase(Name, ProgramText, Runs, WarmupRuns, Language, ExpectedInstructions?)
    ├── Stats.cs                             # static class Stats
    └── StatsResult.cs                       # readonly record struct StatsResult(IReadOnlyList<double> Values)
```

Замечания по организации:
- Пространства имён: `Nantuc.Benchmarks` у `Program`/`BenchRunner`; `Nantuc.Benchmarks.Core` у `BenchCase`, `Stats`, `StatsResult`, `SourceCasesNantucC`, `SourceCasesNanasm`.
- `BenchRunner.cs` содержит и `BenchRunner`, и file-local `ListExtensions` (extension `ComputeVariance`). Для навигации неудобно (grep `ComputeVariance` ведёт в файл с другим именем).
- `Program.cs` - уже не "монолит с источниками": все источники живут в `Nantuc.Benchmarks.Core`. Остались диспетчер `Main`, `AllCases`, `ParseArgs`, три пути выполнения, сборщики отчёта/сводки и `SaveAndPrint`. Дальнейшее расширение набора кейсов - через константу в `SourceCases*` + строку в `AllCases`.
- Половины C и Asm **арифметически не идентичны**: Nantuc C `int` - 32-битный (`OpCodeSize.S32`), и C-код сохраняет каждый промежуточный результат в переменную `int`, тогда как Nanasm-программы держат значения в полных 64-битных регистрах и используют `.64`-доступы к памяти. После сокращения итераций в v0.42.2 переполняются и различаются только **три** пары: `Math`, `Mul` и `DivMod` (значения - в [Особенной информации](#особенная-информация)); остальные 11 пар дают одинаковый результат.
- `BenchCase.ExpectedInstructions` так и не был подключён - это по-прежнему задел на будущее (см. [Что исправить, п.3](#что-исправить)).

## API

Проект - `Exe`, публичного API нет. Ниже - внутренняя структура, полезная для правок и расширения.

### Точка входа

`Program.Main(string[] args)` возвращает `int` и работает как диспетчер:

1. `ParseArgs(args)` разбирает все флаги и валидирует `-r`/`-w`.
2. Если задан `--child <Name>`, `RunChildMode()` выполняет только этот кейс и возвращает его код выхода.
3. Иначе строится `AllCases(_runs, _runsWarmup)` (28 кейсов: 14 C + 14 Asm; Asm-записи передают `Language: SourceLanguage.Nanasm`), и вызывается `RunParentIsolated(cases)` при `--isolate` или `RunParentInProcess(cases)` по умолчанию.
4. `RunParentInProcess` создаёт один `VmHost` через `VmHostFactory.CreateDefault()` и одну `Device` (`DeviceSpec.Create(RamSize.MB64, "ConsoleVM")`, `sector: 0`), создаёт `BenchRunner` на кейс, затем для каждого кейса делает `TryPrepare()`, цикл warmup, цикл измерений и `AppendBenchReport(...)`; в конце вызывает `PrintSummary` и `SaveAndPrint` и возвращает `0`.
5. `RunParentIsolated` запускает по одному дочернему процессу **того же бинарника** на кейс (через `MakeChildPsi`, ограничение - `--parallel`), читает обратно JSON `ChildResult`, собирает отчёты в исходном порядке кейсов, печатает сводку и вызывает `SaveAndPrint`; возвращает `0`, если все дочерние процессы успешны, иначе `1`.

`RunChildMode` (`--child <Name> --json <path>`) - внутренняя точка входа дочернего процесса: требует `--json` (иначе код выхода `4`), ищет кейс в `AllCases` (неизвестное имя -> код `2`), создаёт свои `VmHost`/`Device`, выполняет тот же цикл warmup/измерений, пишет `ChildResult` в camelCase JSON (`name`, `isAsm`, `runs`, `warmup`, `stepsOnce`, `elapsedSeconds`, `mips`, `disassembly`; последнее - `null` без `-d`) в `--json` и завершается (провал подготовки -> код `3`). Он не печатает отчёт по тесту, сводку и не пишет `logs/`. Родитель кладёт временный JSON в `Path.GetTempPath()` и удаляет его после чтения.

Флаги командной строки:

| Флаг | Значение | По умолчанию |
|---|---|---|
| `-r <N>` | Измеряемых прогонов на кейс | `40` |
| `-w <N>` | Прогонов warmup на кейс | `40` |
| `-d` | Добавлять `DisassembleToString()` в отчёт по кейсу (подавляется в `-q`; в `--isolate` передаётся дочернему процессу и возвращается через `ChildResult.Disassembly`) | выключен |
| `-q` | Quiet: на кейс только строки `Steps`/`MIPS` и `Time`, без подробной статистики, JIT и дизассемблера; сводка всё равно печатается | выключен (`Normal`) |
| `-v` | Verbose: список elapsed по итерациям + полная 21-строчная статистика для elapsed и MIPS | выключен (`Normal`) |
| `--csv` | Дополнительно писать CSV `test,iter,elapsed_s,mips,steps` рядом с текстовым логом | выключен |
| `--isolate` | Запускать каждый кейс в отдельном дочернем процессе того же бинарника | выключен (in-process) |
| `--parallel <N>` | Максимум одновременно запущенных дочерних процессов (только с `--isolate`); значения `< 1` приводятся к `1` | `1` |
| `--child <Name>` | Внутренний режим: выполнить один кейс и записать JSON | выключен |
| `--json <path>` | Внутренний: путь для JSON дочернего процесса (обязателен с `--child`) | нет |

`Normal` - режим по умолчанию, если не задан ни `-q`, ни `-v`; если заданы оба, действует последний. `--parallel` используется только с `--isolate` (иначе игнорируется), `--json` вне дочернего режима игнорируется.

Детали валидации и разбора (как в коде): числовое `-r <= 0` или `-w < 0` печатает ошибку в stderr и завершает работу с кодом `2`. Отсутствующее или нецелое значение `-r`, `-w` или `--parallel` диагностируется (сначала «не указано/неверное значение», затем «Неизвестный аргумент» через fallthrough), но **не** завершает запуск: остаётся прежнее значение или значение по умолчанию. Неизвестные флаги печатают `Неизвестный аргумент: <arg>` и иначе игнорируются. Отсутствующее значение `--child`/`--json` завершает работу с кодом `2`; `--child` без `--json` - с кодом `4`.

Флаги действуют на **все** 28 кейсов. Полный прогон по умолчанию - `28 × (40 + 40) = 2240` запусков VM; в `--isolate` это 28 дочерних процессов по умолчанию (`--parallel 1`), каждый со своими 80 запусками. Примечание: профиль `Nantuc.Benchmarks` в `Properties/launchSettings.json` передаёт `--isolate -q`, его используют `dotnet run`/Visual Studio, если не указать `--no-launch-profile` и не изменить профиль; значения по умолчанию в коде `Program` - in-process `Normal`, `-r 40 -w 40`.

Типичные команды (из корня репозитория; аргументы бенчмарка идут после `--`):

```powershell
# dotnet run применяет Properties/launchSettings.json -> --isolate -q
dotnet run --project benchmarks/Nantuc.Benchmarks -c Release

# in-process, режим Normal
dotnet run --project benchmarks/Nantuc.Benchmarks -c Release --no-launch-profile -- -r 5 -w 5

# изолированно, 2 дочерних процесса, Quiet
dotnet run --project benchmarks/Nantuc.Benchmarks -c Release -- --isolate --parallel 2 -q

# Verbose + дизассемблер + CSV, in-process
dotnet run --project benchmarks/Nantuc.Benchmarks -c Release --no-launch-profile -- -v -d --csv

# внутренний дочерний режим (один кейс, только JSON)
dotnet run --project benchmarks/Nantuc.Benchmarks -c Release --no-launch-profile -- --child Call --json out.json -r 2 -w 2
```

Тестовые программы (`public const string` в `SourceCasesNantucC.cs` / `SourceCasesNanasm.cs`):

| Кейс (C) | Кейс (Asm) | Что меряет |
|---|---|---|
| `Call` | `Call_Asm` | Вызов функции `sum(a, b)` в цикле, 50 000 итераций |
| `Math` | `Math_Asm` | `ADD` + `DEC` + loop, 80 000 итераций |
| `AluTput1` | `AluTput1_Asm` | 4× `ADD` в один регистр (r0), 50 000 итераций |
| `AluTput4` | `AluTput4_Asm` | 4× `ADD` в разные регистры (IRP), 50 000 итераций |
| `AluTputMixed` | `AluTputMixed_Asm` | `ADD`/`SUB`/`AND`/`OR` в разные регистры, 50 000 итераций |
| `Memory` | `Memory_Asm` | Заполнение массива `arr[25000]` + суммирование, 1× |
| `BitOps` | `BitOps_Asm` | `SHR`/`AND`/`OR`/`XOR`, 50 000 итераций |
| `Mul` | `Mul_Asm` | `MUL`, 80 000 итераций (32-битный C `int` против 64-битного регистра Asm) |
| `Branch` | `Branch_Asm` | `if ((r6 & 1) != 0)`, 50 000 итераций |
| `DivMod` | `DivMod_Asm` | `DIV` + `MOD`, 30 000 итераций |
| `Recursion` | `Recursion_Asm` | Рекурсия `down(500)` × 200 раз |
| `Pointer` | `Pointer_Asm` | Арифметика указателей, чтение/запись через `*(p + i)`; `arr[1000]` заполняется один раз + 40 проходов суммирования |
| `Struct` | `Struct_Asm` | Доступ к полям `struct Point` в массиве, `pts[1000]` × 15 |
| `Sort` | `Sort_Asm` | Пузырьковая сортировка `arr[200]`, 2× |

### `BenchRunner`

```csharp
public class BenchRunner(VmHost host, int deviceId, BenchCase benchCase)
{
    public BenchCase Case { get; }
    public IReadOnlyList<double> MipsLogs { get; }
    public IReadOnlyList<double> ElapsedSecondsLog { get; }
    public IReadOnlyList<long> StepsLogs { get; }
    public bool IsPrepared { get; private set; }
    public double PeakMips { get; }        // StepsOnce / Min(Elapsed) / 1e6; 0 если прогонов нет
    public long   StepsOnce { get; }        // StepsLogs[0]; 0 если прогонов нет
    public double StepsVariance { get; }    // выборочная дисперсия StepsLogs (file-local extension)
    public CompilationResult? Program { get; private set; }

    public bool TryPrepare();        // Compile(ProgramText, BaseAddressProgram, optimize: true, Case.Language) -> TryLoadProgram
    public void RunOnce();           // Launch(MipsLogs, ElapsedSecondsLog, StepsLogs, ctx)
    public void Warmup();            // Launch([], [], [], ctx) - лог отбрасывается
    public static void Launch(List<double> mips, List<double> elapsed,
                              List<long> steps, DeviceContext launchMode);
}
```

`TryPrepare` сбрасывает `IsPrepared`, вызывает `_host.Project.Compile(_case.ProgramText, ProjectBuilder.BaseAddressProgram, true, _case.Language)`, печатает ошибки компиляции в `Console.Error` и возвращает `false` при неудаче. При успехе программа загружается через `ctx.TryLoadProgram(res.Program, 0, out string? errorMath)` (ошибки загрузки тоже идут в stderr и дают `false`; `Console.ReadLine` больше нет), затем выполняются две принудительные компактирующие Gen2-сборки с компактификацией LOH (`GCSettings.LargeObjectHeapCompactionMode = CompactOnce`, между ними `WaitForPendingFinalizers`). `Program = res` присваивается до загрузки (см. [Что исправить, п.8](#что-исправить)). IR/peephole-оптимизатор **не применяется** (см. [Особенная информация](#особенная-информация)).

`Launch` запускает `launchMode.Run(new LaunchOptions(ShowTimer: true))` и получает `ProcessorResult` (`Fault`, `Elapsed`, `Steps`); колбэка `OnEnd` больше нет. `Metric` считает `Mips = Steps / Elapsed.TotalSeconds / 1e6` и добавляет MIPS, elapsed в секундах и steps в три списка. `Warmup` по-прежнему передаёт свежие пустые списки.

### `BenchCase`

```csharp
public record BenchCase(
    string Name,
    string ProgramText,
    int Runs,
    int WarmupRuns,
    SourceLanguage Language = SourceLanguage.NantucC,
    long? ExpectedInstructions = null);
```

`Language` выбирает фронтенд (`NantucC` или `Nanasm`) и передаётся в `Project.Compile`. `ExpectedInstructions` **не используется** ни в `BenchRunner`, ни в `Program.cs`. Это задел на будущее (сверка фактических шагов с ожидаемыми). См. [Что исправить, п.3](#что-исправить).

### Статистика

```csharp
public static class Stats
{
    public static double Mean(IReadOnlyList<double> v);
    public static double StdDev(IReadOnlyList<double> v);
    public static double Percentile(IReadOnlyList<double> v, double p);
    public static double Median(IReadOnlyList<double> v);
    public static double Min/Max/Sum/Range/IQR(IReadOnlyList<double> v);
    public static double CV(IReadOnlyList<double> v);                   // StdDev / Mean
    public static double TrimmedMean(IReadOnlyList<double> v, double trimPercent);
    public static double GeometricMean(IReadOnlyList<double> v);
    public static double Skewness(IReadOnlyList<double> v);
    public static double FirstHalfMean/SecondHalfMean(IReadOnlyList<double> v);
}

public readonly record struct StatsResult(IReadOnlyList<double> Values)
{
    public static StatsResult From(IReadOnlyList<double> v);   // new(v): хранит ссылку на список, без копии
    public int N { get; }
    // Вычисляются при каждом обращении:
    // Mean, Median, Min, Max, P1, P5, P25, P75, P95, P99,
    // StdDev, CV, IQR, Range, TrimmedMean5, TrimmedMean10,
    // GeometricMean, Skewness, FirstHalfMean, SecondHalfMean
}
```

- `StatsResult` теперь `readonly record struct`-обёртка над `IReadOnlyList<double> Values`. Каждое свойство вычисляется при каждом обращении и возвращает `0` для пустого списка; `From` - просто `new(v)`, поэтому последующие изменения исходного списка влияют на результат, а повторные чтения свойств повторяют сортировку/вычисления.
- `Percentile` - линейная интерполяция (rank-based, `rank = p/100 * (n-1)`), работает и для n=1 (возвращает единственный элемент); для пустого списка возвращает 0.
- `TrimmedMean` - отбрасывает `floor(n * trim/100)` с каждого конца; при `trimPercent <= 0` возвращает `Mean`, при `>= 50` или если после отбрасывания пусто - `Median`.
- `GeometricMean` - игнорирует `x <= 0` (защита от `log(0) = -inf`).
- `Skewness` - sample skewness с поправкой `n / ((n-1)(n-2))`; 0 при `n < 3` или нулевом stddev.
- `FirstHalfMean`/`SecondHalfMean` - для JIT-impact: средние первой и последней `n/2` прогонов (`n = count`; при нечётном count средний прогон игнорируется). Отчёт считает `JIT impact = (FirstHalfMean - SecondHalfMean) / SecondHalfMean * 100` по elapsed в секундах, при `SecondHalfMean == 0` печатается 0.

## Примеры для API

**Добавить свой кейс на C через `SourceCasesNantucC`:**

```csharp
// benchmarks/Nantuc.Benchmarks.Core/SourceCasesNantucC.cs
public const string myNewMc =
"""
int main() {
    int r0 = 0;
    int r1 = 1000000;
    while (r1 != 0) {
        r0 = r0 ^ r0;
        r1 = r1 - 1;
    }
    return r0;
}
""";

// Program.cs, в AllCases(int runs, int warmup):
new BenchCase("XorSelf", SourceCasesNantucC.myNewMc, runs, warmup)
```

**Добавить тот же алгоритм на Nanasm (пара превращается в `XorSelf` / `XorSelf_Asm`):**

```csharp
// benchmarks/Nantuc.Benchmarks.Core/SourceCasesNanasm.cs
public const string myNewMc =
"""
main:
    LDI r0, 0
    LDI r1, 1000000
    LDI r2, 0
loop:
    CMP r1, r2
    JZ done
    MOV r0, r0
    XOR r0, r0
    DEC r1
    JMP loop
done:
    END
""";

// Program.cs, в AllCases(int runs, int warmup):
new BenchCase("XorSelf_Asm", SourceCasesNanasm.myNewMc, runs, warmup,
              Language: SourceLanguage.Nanasm)
```

**Использовать `BenchRunner` в своём коде (не через `Program.Main`):**

```csharp
using Nantuc.Benchmarks;
using Nantuc.Benchmarks.Core;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Emulator;

using var host = VmHostFactory.CreateDefault();
int deviceId = host.Emulator.RegisterDevice(
    DeviceSpec.Create(RamSize.MB64, "Bench"), sector: 0);

var runner = new BenchRunner(host, deviceId,
    new BenchCase("MyCase", SourceCasesNantucC.myNewMc, Runs: 10, WarmupRuns: 3));

if (!runner.TryPrepare()) return;

for (int i = 0; i < 3; i++) runner.Warmup();
for (int i = 0; i < 10; i++) runner.RunOnce();

var mips = StatsResult.From(runner.MipsLogs);
Console.WriteLine($"Peak MIPS: {runner.PeakMips:F2}");
Console.WriteLine($"Median MIPS: {mips.Median:F2}");
Console.WriteLine($"Steps once: {runner.StepsOnce:N0}");
```

**Посчитать статистику без VM:**

```csharp
var samples = new[] { 100.0, 102.0, 99.0, 101.0, 103.0, 98.0, 500.0 };
var s = StatsResult.From(samples);
Console.WriteLine($"Median={s.Median:F2} Trim10={s.TrimmedMean10:F2} CV={s.CV*100:F2}%");
// Median=101.00 Trim10=157.57 CV=95.83% - при N=7 trim10 ничего не отбрасывает (floor(7*0.1)=0), выброс остаётся; медиана устойчива
```

**Дизассемблировать программу кейса:**

```csharp
if (runner.Program is { } comp)
    Console.WriteLine(comp.DisassembleToString());
```

Или запустите бенчмарк с `-d` в режиме `Normal`/`Verbose` (не в `-q`): тогда лог будет содержать дизассемблер всех успешно подготовленных программ; в `--isolate` он возвращается через `ChildResult.Disassembly`.

## Приближенность модуля к пользователю

**Средняя.** Это не библиотека, а "продукт" - образец использования и инструмент для оценки производительности VM. Конечному пользователю Nantuc C бенчмарк не нужен; автору ядра/компилятора - полезен для регрессий и для сравнения C vs Asm.

**Что стоит делать:**
- Выбирать режим измерения и режим выполнения осознанно: [свежая среда vs реальная работа](#условия-для-просмотра-бенчмарков), а также in-process vs `--isolate` (и `--parallel N`). Смесь даёт несравнимые числа.
- Запускать на **изолированной машине** (или хотя бы без нагрузки) - иначе affinity/priority не помогут.
- Помнить, что прогон по умолчанию - **2240 запусков VM** (28 кейсов × (40 + 40)). Для быстрой проверки сокращайте: `-r 3 -w 2` (и `-q`, чтобы меньше вывода), а `-d` используйте только когда нужен дизассемблер.
- Читать полный отчёт из `logs/` - интерактивная строка прогресса обрезается по ширине консоли и перезаписывается через `\r`; итоговый отчёт при этом печатается полностью.
- Расширять набор кейсов через `BenchCase` + `SourceCasesNantucC`/`SourceCasesNanasm` (в `Nantuc.Benchmarks.Core`) + запись в `AllCases`, а не через форк `BenchRunner`.
- Если позже появятся реальные правила оптимизации, пробросить `optimize` через `BenchCase` в `BenchRunner.TryPrepare` вместо жёсткого `true`; сейчас списки правил пусты, сравнивать нечего.
- При сравнении `X` с `X_Asm` учитывайте ширину целых: 32 бита у C и 64 у Asm - см. [Особенная информация](#особенная-информация).

**Что не стоит делать:**
- Ожидать, что `--isolate` уберёт JIT tiering внутри кейса или что его абсолютные числа совпадут с in-process / `--parallel 1`: изоляция процессов разделяет кейсы между собой; warmup всё ещё нужен, а параллельные дочерние процессы конкурируют за ядра CPU.
- Сравнивать MIPS между машинами - привязка к ядру, частота, JIT, GC, thermal throttling сильно влияют. Сравнивайте только в пределах одной сессии.
- Ожидать, что `optimize: true` изменит числа: списки правил оптимизатора сейчас пусты, поэтому это no-op и для Nantuc C, и для чистого Nanasm; IR-оптимизатор вообще не входит в путь `Compile`.
- Считать `Math`/`Math_Asm`, `Mul`/`Mul_Asm` и `DivMod`/`DivMod_Asm` одной и той же арифметикой: C-кейс переполняется на 32 битах, Asm-кейс - на 64.
- Использовать `PeakMips` как единственную метрику - он берёт `Min(Elapsed)`, что чувствительно к выбросам. `TrimmedMean10` из `MipsLogs` надёжнее.

## Условия для просмотра бенчмарков

Числа имеют смысл только вместе с условиями, в которых они получены. По умолчанию в `Program` один прогон - это 2240 запусков VM (`28 × (40 + 40)`), `-d` выключен, режим вывода - `Normal`, результаты пишутся в `logs/`; помните, что профиль `launchSettings.json` передаёт `--isolate -q` для `dotnet run`/IDE (см. выше). Используются два режима; **никогда не сводите их результаты в одну таблицу**.

### Свежая (холодная) среда - для чисел, которые можно публиковать

Чистое измерение: свежая загрузка ОС, нет интерактивного пользователя, холодный CPU.

- Перезагрузите ОС и дайте машине постоять без дела 5-10 минут: кэши страниц устаканятся, фоновая работа после загрузки (индексация, обновления, телеметрия) завершится, а CPU будет при температуре простоя.
- Не запускайте браузер, IDE, мессенджеры и всё прочее, что занимает ядра.
- Питание от сети, план "Высокая производительность" (`powercfg /setactive SCHEME_MIN` в Windows); turbo boost и thermal throttling не "разогреты".
- Фиксируйте версии: та же сборка Nantuc, тот же рантайм .NET, конфигурация `Release`, тот же бинарник.
- Не меняйте привязку к ядрам и приоритет под прогон: бенчмарк сам их не меняет.
- Запустите один раз сразу после загрузки - это ещё и первый запуск бинарника, поэтому JIT и файловый кэш стартуют холодными.

Так получаются самые высокие и воспроизводимые MIPS. Это "лабораторная" цифра: в реальной сессии будет медленнее.

### Реальная работа - для чисел, которые пользователь видит на самом деле

Бенчмарк просто запускается без привязки к состоянию ОС: посреди рабочего дня, с открытыми браузером и IDE, от батареи, после многих часов uptime.

- Запускайте когда удобно - без перезагрузки, ничего не закрывая.
- Не меняйте план питания, привязку и приоритет под прогон.
- Фиксируйте контекст: uptime, загрузку CPU, источник питания, что ещё работает.
- Сравнивайте только в пределах одной машины и сессии.

Эти числа невоспроизводимы и ниже, чем в холодной среде; они отвечают на вопрос "насколько быстро у меня сейчас", а не "насколько быстр Nantuc".

### Правила для обоих режимов

- Никогда не сравнивайте числа холодной среды с числами реальной работы или числа с разных машин: частота, affinity, JIT, GC и thermal throttling доминируют.
- Warmup - не замена свежей среде: он убирает эффекты JIT, но не фоновую нагрузку и не горячий CPU.
- Режим выполнения - часть условий: in-process делит один `VmHost`/`Device` и эффекты JIT/GC между кейсами; `--isolate` даёт каждому кейсу новый процесс (убирает взаимное влияние кейсов, добавляет накладные расходы на запуск процессов в общее время, но не убирает JIT tiering внутри кейса); `--parallel N` заставляет дочерние процессы конкурировать за ядра, поэтому абсолютные MIPS ниже, чем при `--parallel 1`. Не сравнивайте числа между этими режимами и значениями параллелизма.
- Фиксируйте условия (модель CPU, ОС, версию рантайма, план питания, uptime, что работало) рядом с результатами - без них числа нельзя сравнить. `logs/*.txt` содержит статистику, но не состояние машины.

## Особенная информация

### `optimize: true`, AST и IR

`BenchRunner.TryPrepare` вызывает `_host.Project.Compile(_case.ProgramText, ProjectBuilder.BaseAddressProgram, optimize: true, _case.Language)`. `Compile` проходит через `ProjectBuilder.Build` и при `optimize == true` вызывает `AstOptimizer.Optimize(combinedAst)`. Однако стандартный `VmCompilerOptimizator` создаёт `AstOptimizer` и `IROptimizer` с пустыми списками правил (в репозитории не зарегистрировано ни одного правила оптимизации), поэтому сейчас флаг ни на что не влияет ни для Nantuc C, ни для чистого Nanasm. **IR-оптимизатор не применяется**: бенчмарк использует `Compile` (прямо в ассемблер), а не `CompileToIR` + `IROptimizer`, поэтому числа отражают кодогенерацию без дополнительных оптимизаций; `optimize` - задел под будущие правила.

### C vs Asm: ширина целых и переполнение

В Nantuc C `int` - 32-битный. Программы на Nanasm используют полные 64-битные регистры и `.64`-операции с памятью. Алгоритмы одни и те же, но ширина арифметики разная. Каждый C-кейс хранит аккумулятор в `int`, поэтому результаты различаются там, где 64-битное значение не помещается в 32 бита:

| Case | Nantuc C (`int`, 32 бита) | Nanasm (`_Asm`, 64 бита) |
|---|---|---|
| `Math` | -1094927296 | 3200040000 |
| `Mul` | 3136001 | 7096352834281527809 |
| `DivMod` | 55107704 | 4350075000 |

Для остальных 11 кейсов значения помещаются в 32 бита и обе половины дают одинаковый результат (`Call` = 1250025000, `Memory` = 312487500 и т.д.). Держите разницу ширин в голове, когда сравниваете `X` и `X_Asm`: пара измеряет **накладные расходы C-фронтенда + аллокации регистров**, а не два идентичных потока инструкций. Та же 64-битная модель переполнения используется в эмуляции Python/Ruby в [OtherLangs](../OtherLangs/README.ru.md).

### `Stats` - почему несколько метрик

- `Mean` - чувствителен к выбросам (GC-паузы, thermal throttling).
- `Median` - устойчив, но не показывает "средний" сценарий.
- `TrimmedMean10` - компромисс: отбрасывает 10% сверху и снизу, игнорирует выбросы, показывает типичное значение. **Основная метрика** для отчёта.
- `CV` - коэффициент вариации; `CV < 5%` - стабильно, `CV > 15%` - шумно.
- `Skewness > 0` - хвост вправо (выбросы "медленные прогоны"); `< 0` - хвост влево.
- `FirstHalfMean`/`SecondHalfMean` - JIT/warmup: если `firstHalf > secondHalf` на 20%+, JIT ещё не прогрелся к концу warmup'а, стоит увеличить `WarmupRuns`.

### Вывод и формат лога

`Program.cs` использует:
- `PrintProgress` с `\r` и ANSI-символами `▓░+✗-` - при перенаправленном выводе `Console.IsOutputRedirected` пропускает прогресс-бар, но `Console.Clear()` в конце `Main` - **не** пропускает (см. [Что исправить, п.4](#что-исправить)).
- `AppendStatsExtended` - все 20 полей `StatsResult` в формате `\t    name: value`.
- `AppendIterations` - по одному значению на строку, формат `F4`.
- При `-d` - вывод `DisassembleToString()` для каждой программы сразу после её статистики.

Лог-файл: `logs/result_Benchmark_Logs_{yyyy-MM-dd_HH-mm-ss}.txt` в `AppDomain.CurrentDomain.BaseDirectory`. Содержит **всё**: прогресс только в консоли, в логе - времена по итерациям, оба блока статистики, строка JIT-impact и (при `-d`) полный дизассемблер каждой программы.

### Ограничения платформ

- **`Console.ReadLine()`** в конце `Main` - блокирует. В CI/headless процесс зависнет. См. [Что исправить, п.4](#что-исправить).
- `Console.Clear()` бросает `IOException` при перенаправленном выводе (см. [Что исправить, п.4](#что-исправить)).
- В Linux для поднятия приоритета до `High` нужен `sudo`.

### Что этот модуль не делает

- Не является библиотекой - это `Exe`.
- Не публикует результаты во внешнее хранилище (BenchmarkDotNet-style baseline) - только `logs/*.txt`.
- Не сравнивает версии Nantuc между собой - только измеряет текущую.
- Не фильтрует кейсы: `-r`/`-w`/`-d` - единственные флаги, все 28 кейсов запускаются всегда.
- Не использует `BenchmarkDotNet` - всё вручную, чтобы контролировать `LaunchOptions(ShowTimer: true)` и не зависеть от `VmHost` в чужом фреймворке.
- Не тестирует многопоточность - все кейсы однопоточные, один `Device` на всё.

## Что исправить

По убыванию серьёзности. Ссылки на файлы/методы.

1. **`BenchRunner.TryPrepare` - `Console.ReadLine()` в фейл-путях блокирует.**  
   Файл: `BenchRunner.cs`, `TryPrepare`, `Console.ReadLine()` после ошибки загрузки.  
   Тот же риск, что и в `Main`. В `Program.Main` фейл обрабатывается через `PrintProgress(..., failed: true)` и `continue`, а `BenchRunner` сам блокирует - несогласованно.  
   Фикс: убрать `Console.ReadLine()` из `TryPrepare`, вернуть `false` и дать вызывающему решать (в `Main` уже есть обработка).

2. **`BenchRunner.PeakMips`/`StepsOnce` - берёт `StepsLogs[0]`, а не минимум/медиану.**  
   Файл: `BenchRunner.cs`, свойства `PeakMips` и `StepsOnce`.  
   `StepsOnce = _stepsLogs[0]` - если первый прогон был с другим поведением (например, GC между `TryPrepare` и первым `RunOnce`), число шагов может отличаться от последующих. `PeakMips = StepsOnce / Min(Elapsed)` смешивает шаги одного прогона с временем другого.  
   Фикс: `StepsOnce` -> `_stepsLogs.Min()` (или `Median`), `PeakMips` -> `_stepsLogs.Zip(_elapsedSecondsLogs).Max(p => p.First / p.Second / 1e6)`.

3. **`BenchRunner.Warmup`/`RunOnce` - warmup пишет в пустые списки.**  
   Файл: `BenchRunner.cs`, методы `Warmup` и `RunOnce`.  
   `Warmup` вызывает `Launch([], [], [], ctx)` - `Metric` добавляет запись в пустые списки, которые сразу выбрасываются. Аллокация на каждый warmup-прогон (3 списка) - мелочь, но некрасиво.  
   Фикс: `Launch` с `onMetric: null` - не добавлять, если списки пустые, или отдельный overload без списков.

4. **`Program.Main` - `Console.Clear()` без `try/catch` и `Console.ReadLine()` в конце.**  
   Файл: `Program.cs`, `Main`: `Console.Clear();` после `totalSw.Stop()` и `Console.ReadLine();` в конце.  
   На headless (перенаправленный вывод, CI, некоторые терминалы) `Clear` бросает `IOException`; лог в этот момент ещё не записан (`Clear` стоит до `File.WriteAllText`), поэтому процесс падает, а результаты теряются; `ReadLine` вешает CI.  
   Фикс: `try { Console.Clear(); } catch (IOException) { /* ignore */ }` и пропускать `ReadLine`, когда `Console.IsInputRedirected`.

5. **`BenchCase.ExpectedInstructions` не используется.**  
   Файл: `BenchCase.cs` (поле) + `Program.cs` (все `new BenchCase(...)` без него) + `BenchRunner` (не читает).  
   Поле есть, но `BenchRunner` не сверяет фактические `StepsLogs` с ожидаемыми. Если VM выдаст аномальное число шагов (например, из-за бага в `Processor.Step`), бенчмарк это не заметит - MIPS будет "правильный", но шаги - нет.  
   Фикс: в `BenchRunner.RunOnce` после прогона: `if (_case.ExpectedInstructions is { } expected && steps[^1] != expected) Console.Error.WriteLine($"Steps mismatch: expected {expected}, got {steps[^1]}");`. Заполнить `ExpectedInstructions` для всех кейсов (значения можно взять из эталонного прогона).

6. **`Program.cs` - `PrintProgress` для `fail` передаёт `done=0, phaseTotal=0`.**  
   Файл: `Program.cs`, `Main`, ветка `if (!runner.TryPrepare())`:
   ```csharp
   PrintProgress(testIndex, testTotal, name, "fail", 0, 0,
                 phaseTotal, phaseTotal, globalStep, totalSteps, forceNewLine: true, failed: true);
   ```
   `done=0, phaseTotal=0` - в `phaseStr` не используется (`phase == "fail"` -> `$"{phase,-4}"`), но в `testPct = phaseStepsTotal <= 0 ? 1.0 : ...` - `phaseStepsTotal = phaseTotal > 0`, так что процент считается по `phaseStep/phaseTotal = 1.0`. Не баг, но параметры "0, 0" вводят в заблуждение - либо `phaseTotal, phaseTotal`, либо добавить комментарий.

7. **`Stats.Percentile`/`Median`/`TrimmedMean` - `OrderBy().ToArray()` на каждый вызов.**  
   Файл: `Stats.cs`, методы `Percentile`, `Median`, `TrimmedMean`.  
   `StatsResult.From` вызывает `Percentile` 10 раз, `Median` 1 раз, `TrimmedMean` 2 раза - итого 13 сортировок одного и того же массива. Для `n=20` незаметно, но при `n=1000` (если расширите `Runs`) - заметно.  
   Фикс: отсортировать один раз в `StatsResult.From` и передавать `ReadOnlySpan<double>`/отсортированный массив. Или кэшировать в локальной переменной внутри `From`.

8. **`BenchRunner.cs` - `ListExtensions` в том же файле.**  
   Файл: `BenchRunner.cs`, `file static class ListExtensions`.  
   `ComputeVariance` - единственный extension в проекте, лежит рядом с `BenchRunner`. Для навигации неудобно.  
   Фикс: вынести в `Stats.cs` как `public static double Variance(IReadOnlyList<double> v)` и не делать extension (extension на `IReadOnlyList<double>` - сомнительная практика, конфликтует с `System.Linq`).

9. **`Program.cs` - `Console.WriteLine($"Файл результатов...")` с кириллицей.**  
   Файл: `Program.cs`, конец `Main`.  
   В консоли Windows с кодовой страницей 866/1251 кириллица может отображаться кракозябрами, если не выставлен `Console.OutputEncoding = Encoding.UTF8`.  
   Фикс: `Console.OutputEncoding = System.Text.Encoding.UTF8;` в начале `Main` (или `Console.OutputEncoding = new UTF8Encoding(false)` для CI).

10. **`BenchRunner.TryPrepare` - `Program = res` до `TryLoadProgram`.**  
    Файл: `BenchRunner.cs`, `TryPrepare`:
    ```csharp
    var ctx = _host.Emulator.GetDeviceContext(_deviceId)!;
    Program = res;
    if (!ctx.TryLoadProgram(res.Program, 0, out string? errorMath)) { ... return false; }
    ```
    Если загрузка упала, `Program` уже установлен, а `IsPrepared = false`. Если вызывающий код смотрит на `Program`, он увидит "успешную" компиляцию, но программа не загружена.  
    Фикс: `Program = res` после успешной загрузки. Или задокументировать, что `Program` - результат компиляции, не загрузки.

11. **`BenchRunner.TryPrepare` - жёсткий `optimize: true`, нет IR и нет сравнения.**  
    Файл: `BenchRunner.cs`, `TryPrepare` + `BenchCase.cs`.  
    `optimize: true` захардкожен, а `BenchCase` позволяет выбрать язык, но не сравнить `optimize: true` с `false`; IR вообще не вызывается (см. [Особенная информация](#особенная-информация)).  
    Фикс: добавить в `BenchCase` флаг `OptimizeAst` (по умолчанию `true`) и, опционально, `RunIR` - чтобы можно было измерять эффект оптимизаций, а не только "голый" запуск.

12. **Нет фильтра кейсов: полный прогон - 700 запусков VM.**  
    Файл: `Program.cs`, массив `cases` + `ParseArgs`.  
    `-r` и `-w` меняют число прогонов сразу для всех кейсов; нельзя запустить только `Call`/`Call_Asm` или только C-половину. Для итераций это заставляет ждать все 28 кейсов.  
    Фикс: добавить `-c <name[,name]>` (фильтр по имени кейса, точное или по маске) и/или `-l c|asm` (фильтр по языку), применять их до создания `runners`.

13. **C- и Asm-кейсы измеряют разную ширину целых.**  
    Файл: `SourceCasesNantucC.cs`, `mulMc` (и все кейсы, где важно переполнение `int`) + `SourceCasesNanasm.cs`.  
    C `int` - 32-битный, а Asm-программы хранят значения в 64-битных регистрах. Поэтому `Mul` и `Mul_Asm` дают разные результаты и не являются равной парой.  
    Фикс: либо маскировать/усекать Asm-кейсы до 32 бит (`CASTS`/`CASTZ` в `int`), либо перевести C-кейсы на `long` - тогда пара сравнивает кодогенерацию, а не ширину.

---
