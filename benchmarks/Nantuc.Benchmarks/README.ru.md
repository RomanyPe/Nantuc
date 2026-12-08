# Nantuc.Benchmarks - README

> Консольный бенчмарк виртуальной машины Nantuc: измеряет MIPS (million instructions per second), стабильность, JIT/warmup impact и статистику по серии прогонов на типовых нагрузках (память, ALU, вызовы, стек, битовые операции, умножение, ветвления, рекурсия, указатели, структуры, сортировка). Каждый алгоритм измеряется **дважды**: один раз - из **Nantuc C** (`SourceCasesNantucC`), второй - из рукописной программы на **Nanasm** (`SourceCasesNanasm`), всего 28 кейсов.  
> Зависит от `[Nantuc.VmApplication.Extensions](../../src/Nantuc.VmApplication.Extension/README.ru.md)` (транзитивно - от `VmApplication`, `Compiler`, `Kernel`).  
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

1. Печатает прогресс-бар (`PrintProgress`) и пишет полный лог в `logs/result_Benchmark_Logs_YYYY-MM-DD_HH-mm-ss.txt`.
2. Создаёт `VmHost` через `VmHostFactory.CreateDefault`, регистрирует одну `Device` (RAM 64 MiB) на `sector 0`.
3. Гоняет **28 фиксированных программ** - 14 программ на **Nantuc C** (`SourceCasesNantucC.cs`) и 14 программ на **Nanasm** для тех же алгоритмов (`SourceCasesNanasm.cs`), с именами `<Case>` и `<Case>_Asm`. Каждая программа выполняется `WarmupRuns=5` + `Runs=20` раз.
4. Собирает MIPS, elapsed, steps по каждому прогону, считает статистику (`Stats`/`StatsResult`): mean, median, trimmed mean, перцентили, CV, skewness, JIT-impact.
5. Принимает аргументы командной строки: `-r <N>` (прогонов на кейс), `-w <N>` (прогонов warmup на кейс) и `-d` (добавлять дизассемблер каждой программы в лог).

Модуль - образец того, **как использовать `VmApplication` для измерений**: он не трогает `Kernel` напрямую, только через `VmHost`/`DeviceContext`, и показывает, что публичного API хватает для бенчмарка без хаков. Сравнение пар `X` и `X_Asm` показывает цену **C-фронтенда/кодогенерации** поверх той же VM.

Ключевые роли:
- **`Program.cs`** - точка входа + массив кейсов (28 записей, C и `_Asm` вперемешку) + форматирование вывода.
- **`SourceCasesNantucC.cs`** - 14 Nantuc C-программ как `public const string ...Mc` (`callMc`, `mathMc`, `aluTput1Mc`, `aluTput4Mc`, `aluTputMixedMc`, `memoryMc`, `bitOpsMc`, `mulMc`, `branchMc`, `divModMc`, `recursionMc`, `pointerMc`, `structMc`, `sortMc`).
- **`SourceCasesNanasm.cs`** - те же 14 алгоритмов, написанные вручную на Nanasm (`LDI`/`CMP`/`JZ`/`MOV`/`ADD`/`MULT_INT`/`CALL`/`STORE_IND.64`/...), с теми же константами.
- **`BenchRunner`** - раннер на один `BenchCase`: подготовка (`TryPrepare`), warmup, `RunOnce`, накопление логов и вычисление `PeakMips`/`StepsOnce`/`StepsVariance`.
- **`BenchCase`** - `record` с именем, текстом программы, числом прогонов, прогонов warmup, `Language` (`NantucC`/`Nanasm`) и (неиспользуемым) `ExpectedInstructions`.
- **`Stats`** / **`StatsResult`** - статистика: mean, median, перцентили, IQR, CV, trimmed mean, geometric mean, skewness, half-means.

## Дерево локального проекта

Namespace - `Nantuc.Benchmarks` (все файлы в одной папке):

```
Nantuc.Benchmarks/
├── Nantuc.Benchmarks.csproj            # net10.0, Exe, ref -> VmApplication.Extensions
├── Program.cs                          # Main + массив BenchCase[] + вывод/прогресс
├── SourceCasesNantucC.cs               # все 14 Nantuc C-источников (callMc...sortMc)
├── SourceCasesNanasm.cs                # те же 14 алгоритмов на Nanasm (callMc...sortMc)
├── BenchRunner.cs                      # BenchRunner + ListExtensions.ComputeVariance
├── BenchCase.cs                        # record BenchCase(Name, ProgramText, Runs, WarmupRuns, Language, ExpectedInstructions?)
├── Stats.cs                            # static class Stats
└── StatsResult.cs                      # record struct StatsResult + From(...)
```

Замечания по организации:
- `BenchRunner.cs` содержит и `BenchRunner`, и file-local `ListExtensions` (extension `ComputeVariance`). Для навигации неудобно (grep `ComputeVariance` ведёт в файл с другим именем).
- `Program.cs` - уже не "монолит с источниками": все источники вынесены в `SourceCasesNantucC.cs`/`SourceCasesNanasm.cs`. Остаётся `Main` + `PrintTestHeader` / `PrintProgress` / `AppendStatsExtended` / `AppendIterations`. Дальнейшее расширение набора кейсов - через константу в `SourceCases*` + строку в массиве `cases`.
- Половины C и Asm **арифметически не идентичны**: Nantuc C `int` - 32-битный (`OpCodeSize.S32`), и C-код сохраняет каждый промежуточный результат в переменную `int`, тогда как Nanasm-программы держат значения в полных 64-битных регистрах и используют `.64`-доступы к памяти. На переполнении это меняет результат (`Mul` = 32-битное переполнение, `Mul_Asm` = 64-битное, см. [Особенная информация](#особенная-информация)); для остальных пар результаты совпадают.
- `BenchCase.ExpectedInstructions` так и не был подключён - это по-прежнему задел на будущее (см. [Что исправить, п.5](#что-исправить)).

## API

Проект - `Exe`, публичного API нет. Ниже - внутренняя структура, полезная для правок и расширения.

### Точка входа

`Program.Main()` (private static):

1. `ParseArgs(args)` - `-r`, `-w`, `-d`.
2. `VmHostFactory.CreateDefault()` -> `host`.
3. `host.Emulator.RegisterDevice(DeviceSpec.Create(RamSize.MB64, "ConsoleVM"), sector: 0)` -> `deviceId`.
4. Массив `BenchCase[]` (28 кейсов: 14 C + 14 Asm, `_runs=20`, `_runsWarmup=5`; Asm-записи передают `Language: SourceLanguage.Nanasm`).
5. Для каждого кейса: `new BenchRunner(host, deviceId, case)`, `TryPrepare()`, warmup, runs, сбор статистики; при `-d` дизассемблер добавляется в лог.
6. `Console.Clear()` (см. [Что исправить, п.4](#что-исправить)), `File.WriteAllText` в `logs/`, `Console.WriteLine`, `Console.ReadLine()`.

Флаги командной строки:

| Флаг | Значение | По умолчанию |
|---|---|---|
| `-r <N>` | Прогонов на кейс (измеряемых) | `20` |
| `-w <N>` | Прогонов warmup на кейс | `5` |
| `-d` | Добавлять дизассемблер каждой программы в лог | выключен |

Флаги действуют на **все** 28 кейсов: полный прогон по умолчанию - `28 × (5 + 20) = 700` запусков VM.

Тестовые программы (`public const string` в `SourceCasesNantucC.cs` / `SourceCasesNanasm.cs`):

| Кейс (C) | Кейс (Asm) | Что меряет |
|---|---|---|
| `Call` | `Call_Asm` | Вызов функции `sum(r0, r1)` в цикле, 3M итераций |
| `Math` | `Math_Asm` | `ADD` + `DEC` + loop, 3M итераций |
| `AluTput1` | `AluTput1_Asm` | 4× `ADD` в один регистр (r0), 800K итераций |
| `AluTput4` | `AluTput4_Asm` | 4× `ADD` в разные регистры (IRP), 800K итераций |
| `AluTputMixed` | `AluTputMixed_Asm` | `ADD`/`SUB`/`AND`/`OR` в разные регистры, 800K итераций |
| `Memory` | `Memory_Asm` | Заполнение массива `arr[25000]` + суммирование, 20× |
| `BitOps` | `BitOps_Asm` | `SHR`/`AND`/`OR`/`XOR`, 3M итераций |
| `Mul` | `Mul_Asm` | `MUL`, 3M итераций (32-битный C `int` против 64-битного регистра Asm) |
| `Branch` | `Branch_Asm` | `if ((r6 & 1) != 0)`, 500K итераций |
| `DivMod` | `DivMod_Asm` | `DIV` + `MOD`, 500K итераций |
| `Recursion` | `Recursion_Asm` | Рекурсия `down(500)` × 500 раз |
| `Pointer` | `Pointer_Asm` | Арифметика указателей, чтение/запись через `*(p + i)`, 1000 × 2000 |
| `Struct` | `Struct_Asm` | Доступ к полям `struct Point` в массиве, 1000 × 200 |
| `Sort` | `Sort_Asm` | Пузырьковая сортировка `arr[200]`, 50× |

### `BenchRunner`

```csharp
public class BenchRunner(VmHost host, int deviceId, BenchCase benchCase)
{
    public BenchCase Case { get; }
    public IReadOnlyList<double> MipsLogs { get; }
    public IReadOnlyList<double> ElapsedSecondsLog { get; }
    public IReadOnlyList<long> StepsLogs { get; }
    public bool IsPrepared { get; private set; }
    public double PeakMips { get; }        // StepsOnce / Min(Elapsed) / 1e6
    public long   StepsOnce { get; }        // StepsLogs[0]
    public double StepsVariance { get; }    // дисперсия StepsLogs (extension)
    public CompilationResult? Program { get; private set; }

    public bool TryPrepare();        // Compile(ProgramText, BaseAddressProgram, optimize: true, Case.Language) -> TryLoadProgram
    public void RunOnce();           // Launch(MipsLogs, ElapsedLog, StepsLogs, ctx)
    public void Warmup();            // Launch([], [], [], ctx) - лог отбрасывается
    public static void Launch(List<double> mips, List<double> elapsed,
                              List<long> steps, DeviceContext? ctx);
}
```

`TryPrepare` использует `_host.Project.Compile(_case.ProgramText, ProjectBuilder.BaseAddressProgram, optimize: true, _case.Language)`, затем `GC.Collect(2, GCCollectionMode.Forced, true)` + `GC.WaitForPendingFinalizers()`. Загрузка в устройство - через `ctx.TryLoadProgram(res.Program, 0, out string? errorMath)`. IR/peephole-оптимизатор **не применяется** (см. [Особенная информация](#особенная-информация)).

`Launch` запускает `ctx.Run(new LaunchOptions(ShowTimer: true, OnEnd: ...))`. В `OnEnd` считаются `Mips = Steps / Elapsed.TotalSeconds / 1e6`, добавляются в три списка.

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

`Language` выбирает фронтенд (`NantucC` или `Nanasm`) и передаётся в `Project.Compile`. `ExpectedInstructions` **не используется** ни в `BenchRunner`, ни в `Program.cs`. Это задел на будущее (сверка фактических шагов с ожидаемыми). См. [Что исправить, п.5](#что-исправить).

### Статистика

```csharp
public static class Stats
{
    public static double Mean(IReadOnlyList<double> v);
    public static double StdDev(IReadOnlyList<double> v);
    public static double Percentile(IReadOnlyList<double> v, double p);
    public static double Median(IReadOnlyList<double> v);
    public static double Min(Max/Sum/Range/IQR)(IReadOnlyList<double> v);
    public static double CV(IReadOnlyList<double> v);                   // StdDev / Mean
    public static double TrimmedMean(IReadOnlyList<double> v, double trimPercent);
    public static double GeometricMean(IReadOnlyList<double> v);
    public static double Skewness(IReadOnlyList<double> v);
    public static double FirstHalfMean(SecondHalfMean)(IReadOnlyList<double> v);
}

public record struct StatsResult(
    double Mean, double Median, double Min, double Max,
    double P1, double P5, double P25, double P75, double P95, double P99,
    double StdDev, double CV, double IQR, double Range,
    double TrimmedMean5, double TrimmedMean10,
    double GeometricMean, double Skewness,
    double FirstHalfMean, double SecondHalfMean, int N)
{
    public static StatsResult From(IReadOnlyList<double> v);
}
```

- `Percentile` - линейная интерполяция (rank-based, `rank = p/100 * (n-1)`), работает и для n=1 (возвращает единственный элемент).
- `TrimmedMean` - отбрасывает `floor(n * trim/100)` с каждого конца, возвращает `Median`, если после отбрасывания пусто.
- `GeometricMean` - игнорирует `x <= 0` (защита от `log(0) = -inf`).
- `Skewness` - sample skewness с поправкой `n / ((n-1)(n-2))`.
- `FirstHalfMean`/`SecondHalfMean` - для JIT-impact: разница между первой и второй половиной прогонов.

## Примеры для API

**Добавить свой кейс на C через `SourceCasesNantucC`:**

```csharp
// SourceCasesNantucC.cs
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

// Program.cs, в массиве cases:
new BenchCase("XorSelf", SourceCasesNantucC.myNewMc, Runs: _runs, WarmupRuns: _runsWarmup)
```

**Добавить тот же алгоритм на Nanasm (пара превращается в `XorSelf` / `XorSelf_Asm`):**

```csharp
// SourceCasesNanasm.cs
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

// Program.cs, в массиве cases:
new BenchCase("XorSelf_Asm", SourceCasesNanasm.myNewMc, Runs: _runs, WarmupRuns: _runsWarmup,
              Language: SourceLanguage.Nanasm)
```

**Использовать `BenchRunner` в своём коде (не через `Program.Main`):**

```csharp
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
// Median=101.00 Trim10=101.00 CV=95.11% - выброс 500 не влияет на медиану/trim
```

**Дизассемблировать программу кейса:**

```csharp
if (runner.Program is { } comp)
    Console.WriteLine(comp.DisassembleToString());
```

Или запустите бенчмарк с `-d`: тогда лог будет содержать дизассемблер всех 28 программ.

## Приближенность модуля к пользователю

**Средняя.** Это не библиотека, а "продукт" - образец использования и инструмент для оценки производительности VM. Конечному пользователю Nantuc C бенчмарк не нужен; автору ядра/компилятора - полезен для регрессий и для сравнения C vs Asm.

**Что стоит делать:**
- Выбирать режим измерения осознанно: [свежая среда vs реальная работа](#условия-для-просмотра-бенчмарков). Смесь обоих даёт несравнимые числа.
- Запускать на **изолированной машине** (или хотя бы без нагрузки) - иначе affinity/priority не помогут.
- Помнить, что прогон по умолчанию - **700 запусков VM** (28 кейсов × 25). Для быстрой проверки сокращайте: `-r 3 -w 2`, а `-d` используйте только когда нужен дизассемблер.
- На Linux для `PriorityClass.High` - `sudo`, иначе будет `[Предупреждение]` и обычный приоритет.
- Читать логи из `logs/` - консоль может обрезать вывод (`PrintProgress` пишет в одну строку с `\r`).
- Расширять набор кейсов через `BenchCase` + `SourceCasesNantucC`/`SourceCasesNanasm`, а не через форк `BenchRunner`.
- Для сравнения "с оптимизациями vs без" - добавьте флаг `optimize` в `BenchCase` и пробросьте его в `BenchRunner.TryPrepare` вместо жёсткого `true`.
- При сравнении `X` с `X_Asm` учитывайте ширину целых: 32 бита у C и 64 у Asm - см. [Особенная информация](#особенная-информация).

**Что не стоит делать:**
- Запускать бенчмарк в CI/headless - `Console.ReadLine()` в конце `Main` заблокирует процесс, а `Console.Clear()` может бросить.
- Сравнивать MIPS между машинами - привязка к ядру, частота, JIT, GC, thermal throttling сильно влияют. Сравнивайте только в пределах одной сессии.
- Ожидать, что `optimize: true` для Nantuc C - no-op: он **действительно** включает AST-оптимизации; no-op он является только для чистого Nanasm (C-кода, который можно оптимизировать, там нет).
- Считать `Mul` и `Mul_Asm` одной и той же арифметикой: C-кейс переполняется на 32 битах, Asm-кейс - на 64.
- Использовать `PeakMips` как единственную метрику - он берёт `Min(Elapsed)`, что чувствительно к выбросам. `TrimmedMean10` из `MipsLogs` надёжнее.

## Условия для просмотра бенчмарков

Числа имеют смысл только вместе с условиями, в которых они получены. По умолчанию один прогон - это 700 запусков VM (`28 × (5 + 20)`), дизассемблер (`-d`) выключен, а результаты пишутся в `logs/`. Используются два режима; **никогда не сводите их результаты в одну таблицу**.

### Свежая (холодная) среда - для чисел, которые можно публиковать

Чистое измерение: свежая загрузка ОС, нет интерактивного пользователя, холодный CPU.

- Перезагрузите ОС и дайте машине постоять без дела 5-10 минут: кэши страниц устаканятся, фоновая работа после загрузки (индексация, обновления, телеметрия) завершится, а CPU будет при температуре простоя.
- Не запускайте браузер, IDE, мессенджеры и всё прочее, что занимает ядра.
- Питание от сети, план "Высокая производительность" (`powercfg /setactive SCHEME_MIN` в Windows); turbo boost и thermal throttling не "разогреты".
- Фиксируйте версии: та же сборка Nantuc, тот же рантайм .NET, конфигурация `Release`, тот же бинарник.
- Не меняйте привязку к ядрам и приоритет под прогон: бенчмарк сам поднимает приоритет (в Linux для `PriorityClass.High` нужен `sudo`).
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
- Фиксируйте условия (модель CPU, ОС, версию рантайма, план питания, uptime, что работало) рядом с результатами - без них числа нельзя сравнить. `logs/*.txt` содержит статистику, но не состояние машины.

## Особенная информация

### `optimize: true`, AST и IR

`BenchRunner.TryPrepare` вызывает `_host.Project.Compile(_case.ProgramText, ProjectBuilder.BaseAddressProgram, optimize: true, _case.Language)`. `Compile` применяет **AST-оптимизации** (`ProjectBuilder.Build` -> `AstOptimizer`): для Nantuc C они реальны, для чистого Nanasm это no-op (объединённое AST C-кода пусто, парсится только ассемблерный текст). **IR-оптимизатор не применяется**: бенчмарк использует `Compile` (прямо в ассемблер), а не `CompileToIR` + `OptimizationIR`, поэтому числа отражают кодогенерацию после AST-оптимизаций, а не полностью оптимизированный конвейер.

### C vs Asm: ширина целых и `Mul`

В Nantuc C `int` - 32-битный. Программы на Nanasm используют полные 64-битные регистры и `.64`-операции с памятью. Алгоритмы одни и те же, но ширина арифметики разная, и это видно на переполнении:

- `Mul` (`mulMc`, C): `r0` - это `int`, поэтому значение усекается до 32 бит при каждом присваивании. `3^3 000 000` переполняется в `-1395659007`.
- `Mul_Asm` (`mulMc`, Nanasm): `r0` остаётся 64-битным значением регистра. То же произведение переполняется на 64 битах в `-3831642937220927743`.

Для всех кейсов без переполнения результаты пары совпадают. Держите разницу ширин в голове, когда сравниваете `X` и `X_Asm`: пара измеряет **накладные расходы C-фронтенда + аллокации регистров**, а не два идентичных потока инструкций. Тот же 64-битный результат, что и у `Mul_Asm`, даёт эмуляция Python/Ruby в [OtherLangs](../OtherLangs/README.ru.md).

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
