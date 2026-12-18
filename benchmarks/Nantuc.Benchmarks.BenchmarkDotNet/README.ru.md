# Nantuc.Benchmarks.BenchmarkDotNet - README

> Бенчмарк виртуальной машины Nantuc на базе **BenchmarkDotNet**: измеряет время выполнения и дополнительные статистики ВМ (шаги, MIPS, стабильность) на 28 кейсах - 14 программах на **Nantuc C** и 14 вручную написанных программах на **Nanasm** для тех же алгоритмов (вызовы, ALU, память, битовые операции, умножение, ветвления, деление, рекурсия, указатели, структуры, сортировка).  
> Зависит от `[Nantuc.Benchmarks.Core](../Nantuc.Benchmarks.Core/Nantuc.Benchmarks.Core.csproj)`, который ссылается на `[Nantuc.VmApplication.Extensions](../../src/Nantuc.VmApplication.Extension/README.ru.md)`; исходники кейсов и `Stats`/`StatsResult` общие с `Nantuc.Benchmarks`.  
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

`Nantuc.Benchmarks.BenchmarkDotNet` - это не библиотека, а **консольное приложение** (`<OutputType>Exe</OutputType>`), которое использует **BenchmarkDotNet** для измерения производительности виртуальной машины Nantuc. Это альтернатива ручному бенчмарку `[Nantuc.Benchmarks](../Nantuc.Benchmarks/README.ru.md)`: вся статистика, warmup, обработка выбросов и генерация отчётов делегированы BenchmarkDotNet.

Модуль:

1. Создаёт `VmHost` через `VmHostFactory.CreateDefault` и регистрирует одну `Device` (RAM 64 MiB) на `sector 0`.
2. Компилирует и загружает программу в `GlobalSetup` - **вне замера** - с учётом `Language` кейса (`NantucC` или `Nanasm`). Там же выполняет один прогревочный `ctx.Run` и запоминает число шагов.
3. Для каждого кейса из `Cases` (14 C + 14 Asm = 28) выполняет `[Benchmark]`-метод `RunVm`, который запускает ВМ один раз (`ctx.Run`), записывает число выполненных шагов в `NantucStatsStore.StepsPerCase` и возвращает его.
4. Выводит стандартный отчёт BenchmarkDotNet, добавляет собственные колонки ВМ, пишет `nantuc-vm-stats.txt` через `NantucStatsExporter` и сохраняет артефакты в `BenchmarkDotNet.Artifacts/`. Аллокации **не** измеряются по умолчанию: `[MemoryDiagnoser]` больше не применяется.

Ключевые роли:
- **`NantucBenchmarks.cs`** - класс бенчмарка с `[MediumRunJob]`, `[Config(typeof(NantucBenchmarkConfig))]`, `[ParamsSource]`, `GlobalSetup`/`GlobalCleanup` и `[Benchmark] RunVm`; здесь же объявлены `AllCasesNantucC` и `AllCasesNanasm`.
- **`NantucBenchmarkConfig.cs`** - `ManualConfig`, добавляющий `NantucColumnProvider` (собственные колонки ВМ) и `NantucStatsExporter`.
- **`NantucColumns.cs`** - собственные колонки: `Instructions`, `Peak MIPS`, `MIPS trim5%`, `MIPS trim10%`, `Median MIPS`, `ns / insn`, `MIPS CV %`, `JIT impact`.
- **`NantucStats.cs` / `NantucStatsExporter.cs`** - локальное для процесса хранилище шагов (`NantucStatsStore`), вспомогательные методы для имени кейса и ns/MIPS по итерациям, экспортёр `nantuc-vm-stats.txt`.
- **`BenchCase.cs`, `SourceCasesNantucC.cs`, `SourceCasesNanasm.cs`, `Stats.cs`, `StatsResult.cs`** - перенесены в общий проект `Nantuc.Benchmarks.Core` (используется и в `Nantuc.Benchmarks`, и здесь).
- **`Program.cs`** - точка входа: `BenchmarkRunner.Run<NantucBenchmarks>()`.

Модуль - образец того, **как использовать `VmApplication` совместно с BenchmarkDotNet**: он не трогает `Kernel` напрямую, только через `VmHost`/`DeviceContext`, и показывает, что публичного API хватает для бенчмарка без хаков.

## Дерево локального проекта

Namespace - `Nantuc.Benchmarks.BenchmarkDotNet`:

```
Nantuc.Benchmarks.BenchmarkDotNet/
├── Nantuc.Benchmarks.BenchmarkDotNet.csproj  # net10.0, Exe, BenchmarkDotNet 0.15.8, VSDiagnostics, ссылка -> Nantuc.Benchmarks.Core
├── Program.cs                                # BenchmarkRunner.Run<NantucBenchmarks>()
├── NantucBenchmarks.cs                       # класс бенчмарка ([MediumRunJob], [Config(...)], [ParamsSource]), списки кейсов
├── NantucBenchmarkConfig.cs                  # ManualConfig: column provider + exporter
├── NantucColumns.cs                          # 8 собственных колонок ВМ
├── NantucStats.cs                            # NantucStatsStore + вспомогательные методы
└── NantucStatsExporter.cs                    # пишет results/nantuc-vm-stats.txt

../Nantuc.Benchmarks.Core/
├── Nantuc.Benchmarks.Core.csproj
├── BenchCase.cs                              # record BenchCase(Name, ProgramText, Runs, WarmupRuns, Language, ExpectedInstructions?)
├── SourceCasesNantucC.cs                     # 14 Nantuc C-программ
├── SourceCasesNanasm.cs                      # те же 14 алгоритмов на Nanasm
├── Stats.cs                                  # статистические функции
└── StatsResult.cs                            # представление StatsResult над списком значений
```

Замечания по организации:
- `BenchCase`, исходники кейсов, `Stats` и `StatsResult` теперь живут в общем проекте `Nantuc.Benchmarks.Core` (с 0.36.0), поэтому этот модуль и ручной бенчмарк используют одни и те же кейсы и код статистики.
- В `BenchCase` снова есть `Runs`/`WarmupRuns` (и необязательный `ExpectedInstructions`), потому что их использует ручной бенчмарк. Этот модуль передаёт `0, 0` и не использует `ExpectedInstructions`; итерациями управляет сам BenchmarkDotNet.
- `NantucBenchmarks.AllCasesNantucC` и `NantucBenchmarks.AllCasesNanasm` - кэшированные статические свойства (`{ get; }`); `Cases` при каждом обращении собирает из них новый список.
- C- и Asm-половины **арифметически не идентичны**: `int` в Nantuc C - 32-битный, а программы на Nanasm используют 64-битные регистры и обращения к памяти через `.64`. Три пары дают разные результаты (`Math`, `Mul`, `DivMod`); остальные совпадают. См. [Особенная информация](#особенная-информация).

## API

Проект - `Exe`, публичного API нет. Ниже - внутренняя структура, полезная для правок и расширения.

### Точка входа

`Program.cs` (top-level statements):

```csharp
using BenchmarkDotNet.Running;
using Nantuc.Benchmarks.BenchmarkDotNet;

_ = BenchmarkRunner.Run<NantucBenchmarks>();
```

### `NantucBenchmarks`

```csharp
[MediumRunJob]                    // итераций меньше, чем у LongRunJob, но больше, чем у ShortRunJob
[Config(typeof(NantucBenchmarkConfig))]   // собственные колонки ВМ + экспортёр nantuc-vm-stats.txt
public class NantucBenchmarks
{
    public static IEnumerable<BenchCase> AllCasesNantucC { get; } = [ /* 14 C-кейсов */ ];
    public static IEnumerable<BenchCase> AllCasesNanasm { get; } = [ /* 14 Asm-кейсов */ ];

    [ParamsSource(nameof(Cases))]
    public BenchCase Case { get; set; } = null!;

    public static IEnumerable<BenchCase> Cases =>
        [.. AllCasesNantucC, .. AllCasesNanasm];

    [GlobalSetup]    public void GlobalSetup();
    [GlobalCleanup]  public void GlobalCleanup();

    [Benchmark]
    public long RunVm();
}
```

- `[MediumRunJob]` - джоб по умолчанию: быстрее `LongRunJob`, стабильнее `ShortRunJob`. Для финальных цифр используйте `[LongRunJob]`; для дымового прогона достаточно `[ShortRunJob]`.
- `[Config(typeof(NantucBenchmarkConfig))]` - добавляет собственные колонки ВМ из `NantucColumns.cs` и `NantucStatsExporter` (`nantuc-vm-stats.txt`).
- `[MemoryDiagnoser]` **не** применяется (атрибут удалён в 0.35.0). Прогон по умолчанию показывает статистику времени и собственные колонки ВМ, но не аллокации managed-памяти. Если аллокации нужны, добавьте `[MemoryDiagnoser]` обратно.
- `[ParamsSource]` - BenchmarkDotNet переберёт все 28 кейсов (14 C + 14 Asm). Параметр - это `BenchCase`; собственного `ToString()` у него больше нет, поэтому в отчёте используется сгенерированное record-представление всех полей (включая текст программы). Собственные колонки извлекают короткое имя кейса через `NantucStatsHelper.ExtractCaseName`.
- `GlobalSetup`:
  - создаёт `VmHost` и регистрирует устройство;
  - компилирует `Case.ProgramText` через `Compile(..., optimize: true, Case.Language)`;
  - при ошибке компиляции бросает `InvalidOperationException` с перечнем ошибок;
  - загружает программу через `ctx.TryLoadProgram(res.Program, 0, out error)`;
  - выполняет один не измеряемый прогревочный запуск (`ctx.Run(new LaunchOptions(ShowTimer: true)).Steps`) и сохраняет число шагов в `NantucStatsStore.StepsPerCase`.
- `GlobalCleanup` - освобождает `VmHost`.
- `RunVm`:
  - получает `DeviceContext`;
  - вызывает `ctx.Run(new LaunchOptions(ShowTimer: true))` и читает `.Steps` из возвращённого `ProcessorResult` (`Fault`, `Elapsed`, `Steps`);
  - обновляет `NantucStatsStore.StepsPerCase[_case.Name]` и возвращает `steps` (это также не даёт JIT выбросить вызов).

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

`BenchCase` живёт в `Nantuc.Benchmarks.Core` и не имеет собственного `ToString()`; сгенерированный record-метод включает все поля. `Language` передаётся в `Project.Compile` и выбирает фронтенд (`NantucC` / `Nanasm`). Этот модуль передаёт `Runs = 0`, `WarmupRuns = 0` и оставляет `ExpectedInstructions` равным `null` - итерациями управляет BenchmarkDotNet, а эти поля использует ручной бенчмарк.

### `SourceCasesNantucC` / `SourceCasesNanasm`

```csharp
public static class SourceCasesNantucC
{
    public const string callMc = """...""";
    // ... mathMc, aluTput1Mc, aluTput4Mc, aluTputMixedMc,
    //     memoryMc, bitOpsMc, mulMc, branchMc, divModMc,
    //     recursionMc, pointerMc, structMc, sortMc
}

public static class SourceCasesNanasm
{
    // те же 14 алгоритмов на Nanasm (callMc ... sortMc)
}

// NantucBenchmarks.cs
public static IEnumerable<BenchCase> AllCasesNantucC { get; } =
[
    new BenchCase("Call", SourceCasesNantucC.callMc, 0, 0, SourceLanguage.NantucC),
    new BenchCase("Math", SourceCasesNantucC.mathMc, 0, 0, SourceLanguage.NantucC),
    // ...
];

public static IEnumerable<BenchCase> AllCasesNanasm { get; } =
[
    new BenchCase("Call_Asm", SourceCasesNanasm.callMc, 0, 0, SourceLanguage.Nanasm),
    new BenchCase("Math_Asm", SourceCasesNanasm.mathMc, 0, 0, SourceLanguage.Nanasm),
    // ...
];
```

`NantucBenchmarks.Cases` объединяет два списка, поэтому в отчёте 28 строк.

| Кейс | Что меряет |
|---|---|
| `Call` / `Call_Asm` | Вызов функции `sum(r0, r1)` в цикле (50 000 итераций) |
| `Math` / `Math_Asm` | `ADD` + `DEC` + ветвление цикла (80 000 итераций) |
| `AluTput1` / `AluTput1_Asm` | 4× `ADD` в один регистр + цикл (50 000 итераций) |
| `AluTput4` / `AluTput4_Asm` | 4× `ADD` в разные регистры (IRP) + цикл (50 000 итераций) |
| `AluTputMixed` / `AluTputMixed_Asm` | `ADD`/`SUB`/`AND`/`OR` в разные регистры (50 000 итераций) |
| `Memory` / `Memory_Asm` | Заполнение массива `arr[25000]` и суммирование, 1 внешний проход |
| `BitOps` / `BitOps_Asm` | `SHR`/`AND`/`OR`/`XOR` (50 000 итераций) |
| `Mul` / `Mul_Asm` | `MULT_INT` (80 000 итераций); 32-битный `int` в C vs 64-битный регистр в Asm |
| `Branch` / `Branch_Asm` | `if ((r6 & 1) != 0)` - чёт/нечёт (50 000 итераций) |
| `DivMod` / `DivMod_Asm` | `DIV` + `MOD` (30 000 итераций) |
| `Recursion` / `Recursion_Asm` | Рекурсивный `down(500)` × 200 вызовов |
| `Pointer` / `Pointer_Asm` | Арифметика указателей `*(p + i)` по `arr[1000]` + 40 суммирующих проходов |
| `Struct` / `Struct_Asm` | Доступ к полям `struct Point` в `pts[1000]` (15 повторов) |
| `Sort` / `Sort_Asm` | Пузырьковая сортировка `int[200]` (2 повтора) |

## Примеры для API

**Добавить свой C-кейс:**

```csharp
// в benchmarks/Nantuc.Benchmarks.Core/SourceCasesNantucC.cs
public const string myCaseMc =
"""
int main() {
    int r0 = 0;
    int r6 = 1000000;
    while (r6 != 0) {
        r0 = r0 ^ r0;
        r6 = r6 - 1;
    }
    return r0;
}
""";

// в NantucBenchmarks.cs, внутри AllCasesNantucC:
new BenchCase("XorSelf", SourceCasesNantucC.myCaseMc, 0, 0, SourceLanguage.NantucC),
```

**Добавить тот же алгоритм на Nanasm:**

```csharp
// в benchmarks/Nantuc.Benchmarks.Core/SourceCasesNanasm.cs
public const string myCaseMc =
"""
main:
    LDI r0, 0
    LDI r6, 1000000
    LDI r2, 0
loop:
    CMP r6, r2
    JZ done
    XOR r0, r0
    DEC r6
    JMP loop
done:
    END
""";

// в NantucBenchmarks.cs, внутри AllCasesNanasm:
new BenchCase("XorSelf_Asm", SourceCasesNanasm.myCaseMc, 0, 0, SourceLanguage.Nanasm),
```

**Запустить только выбранные кейсы (через аргументы командной строки):**

```bash
cd benchmarks/Nantuc.Benchmarks.BenchmarkDotNet
dotnet run -c Release -- --filter *Call* *Memory*
```

`*Call*` совпадёт и с `Call`, и с `Call_Asm`; чтобы запустить только Asm-половину, используйте `--filter *_Asm*`, а чтобы только C-кейсы - перечислите их явно (`--filter Call Math`). Точные имена видны в любом предыдущем отчёте.

**Заменить Job на более точный:**

```csharp
// вместо [MediumRunJob]
[SimpleJob(RunStrategy.Throughput, launchCount: 3, warmupCount: 5, iterationCount: 10)]
// или
[LongRunJob]
```

**Запустить из кода (не через `Program.Main`):**

```csharp
using BenchmarkDotNet.Running;
using Nantuc.Benchmarks.BenchmarkDotNet;

var summary = BenchmarkRunner.Run<NantucBenchmarks>();
```

**Получить число шагов в отчёте:**

`RunVm` возвращает `long steps`, взятое из `ProcessorResult.Steps`. BenchmarkDotNet показывает его как `Result`, а собственная колонка `Instructions` и экспортёр `nantuc-vm-stats.txt` берут то же число шагов из `NantucStatsStore.StepsPerCase`. Основная метрика по-прежнему время выполнения.

## Приближенность модуля к пользователю

**Средняя.** Это инструмент для авторов ядра/компилятора VM, а не для конечных пользователей Nantuc C. BenchmarkDotNet даёт готовую статистику и отчёты, но требует понимания его модели (Job, Warmup, Iteration, Params).

**Что стоит делать:**
- Запускать в **Release**-конфигурации: `dotnet run -c Release`.
- Осознанно выбирать режим замера: [свежая среда vs реальная работа](#условия-для-просмотра-бенчмарков).
- Для точных цифр использовать `[LongRunJob]`; `[MediumRunJob]` (по умолчанию) - разумный компромисс, `[ShortRunJob]` даёт шумные результаты.
- Использовать `--filter` для выбора конкретных кейсов: полный прогон 28 кейсов с `MediumRunJob` заметно дольше одного in-process прохода.
- Смотреть артефакты в `BenchmarkDotNet.Artifacts/` (HTML/Markdown-отчёт, CSV, лог и `results/nantuc-vm-stats.txt`, если хранилище шагов заполнено).
- Помнить, что `GlobalSetup` выполняется **один раз** на кейс (включая один не измеряемый прогрев), а `RunVm` - много раз; состояние устройства сохраняется между итерациями (см. [Особенная информация](#особенная-информация)).

**Что не стоит делать:**
- Сравнивать MIPS между машинами - BenchmarkDotNet предупреждает о нестабильности, но привязка к ядру, частота, JIT, GC и thermal throttling всё равно влияют.
- Ожидать, что колонка параметра покажет только имя кейса - `BenchCase` использует сгенерированный record-`ToString()`, который включает текст программы и все поля.
- Гонять все 28 кейсов с `LongRunJob` "на всякий случай" - это заметно дольше и не даёт дополнительных выводов, если машина нестабильна.
- Запускать в CI без `--filter` и без ограничения времени.

## Условия для просмотра бенчмарков

Цифры что-то значат только вместе с условиями, в которых они получены. Используются два режима; **никогда не сводите их результаты в одну таблицу**.

### Свежая (холодная) среда - для цифр, которые можно публиковать

Чистый замер: свежая загрузка ОС, нет интерактивного пользователя, холодный CPU.

- Перезагрузите ОС и дайте машине постоять без дела 5-10 минут: кэши страниц улягутся, фоновая работа после загрузки (индексация, обновления, телеметрия) завершится, CPU выйдет на свою холостую температуру.
- Не запускайте браузер, IDE, мессенджеры и всё прочее, что занимает ядра.
- Питание от сети, схема «Высокая производительность» (`powercfg /setactive SCHEME_MIN` в Windows); turbo boost и thermal throttling не «разогреты».
- Фиксированные версии: та же сборка Nantuc, тот же рантайм .NET, конфигурация `Release`, тот же бинарник.
- Не меняйте привязку к ядрам и приоритет для прогона.
- Запускайте один раз, сразу после загрузки - BenchmarkDotNet стартует отдельный процесс на кейс, но состояние хоста (кэши, температура CPU, фоновая нагрузка) остаётся тем, что оставила загрузка.

Это даёт самые высокие и воспроизводимые цифры. Это «лабораторная» цифра: реальная сессия будет медленнее.

### Реальная работа - для цифр, которые действительно видит пользователь

Бенчмарк просто запускается без привязки к состоянию ОС: посреди рабочего дня, с открытым браузером и IDE, от батареи, после многих часов uptime.

- Запускайте когда удобно - без перезагрузки, ничего не закрывая.
- Не меняйте схему питания, привязку к ядрам и приоритет для прогона.
- Зафиксируйте контекст: uptime, загрузку CPU, источник питания, что ещё работает.
- Сравнивайте только в пределах одной машины и одной сессии.

Эти цифры невоспроизводимы и ниже, чем в холодной среде; они отвечают на вопрос «насколько быстро это у меня сейчас», а не «насколько быстр Nantuc». Собственные предупреждения BenchmarkDotNet (`[Host]`, `Outliers`, `StdDev`) подскажут, насколько шумной была сессия.

### Правила для обоих режимов

- Никогда не сравнивайте цифры холодной среды с цифрами реальной работы или цифры с разных машин: частота, привязка к ядрам, JIT, GC и thermal throttling доминируют.
- Warmup не заменяет свежую среду: BenchmarkDotNet убирает эффекты JIT, но не фоновую нагрузку и не горячий CPU.
- Записывайте условия (модель CPU, ОС, версию рантайма, схему питания, uptime, что было запущено) рядом с результатами - без них цифры нельзя сравнивать.

## Особенная информация

### `MediumRunJob` vs `ShortRunJob`/`LongRunJob`

`[MediumRunJob]` (текущий по умолчанию) - средний профиль: больше запусков и итераций, чем у `Job.ShortRun`, и меньше, чем у `Job.LongRun`. `[ShortRunJob]` быстрее, но даёт высокий разброс - подходит только для проверки, что бенчмарк работает. Для сравнения версий VM используйте `[MediumRunJob]` или `[LongRunJob]`.

### `GlobalSetup` и состояние устройства

`GlobalSetup` компилирует и загружает программу **один раз** на кейс, а затем выполняет один не измеряемый прогревочный `ctx.Run`. После этого `RunVm` вызывает `ctx.Run(...)` многократно на одном и том же `DeviceContext`. Это значит, что память устройства **не сбрасывается** между итерациями, а прогрев уже успел её изменить. Для кейсов, которые модифицируют память (`Memory`, `Pointer`, `Struct`, `Sort`), результаты могут зависеть от предыдущих прогонов (например, массив уже заполнен). Это соответствует поведению ручного бенчмарка `Nantuc.Benchmarks` (там тоже `RunOnce` вызывается многократно на одном контексте). Если нужна изоляция - добавляйте сброс состояния в начало программы или используйте отдельный `DeviceContext` на итерацию (но это уже за пределами `[Benchmark]`).

### `optimize: true` для Nantuc C и Nanasm

`GlobalSetup` вызывает `Compile(..., optimize: true, Case.Language)`. `ProjectBuilder.Build` передаёт C-AST в `AstOptimizer.Optimize` только при `optimize == true`, а `Compile` не применяет IR-оптимизации. Однако стандартный `VmCompilerOptimizator` создаёт пустой `AstOptimizer` без зарегистрированных правил, поэтому `optimize: true` сейчас фактически не даёт эффекта ни для Nantuc C, ни для Nanasm. **IR-оптимизатор не применяется вовсе**: бенчмарк использует `Compile` (прямой ассемблер), а не `CompileToIR` + `OptimizationIR`. То есть измеряется результат прямой кодогенерации, а не полностью оптимизированного конвейера.

### C vs Asm: ширина целых и `Mul`

`int` в Nantuc C - 32-битный; программы на Nanasm используют 64-битные регистры и обращения к памяти через `.64`. Алгоритмы те же, но ширина арифметики разная, и это видно в кейсах, где аккумулятор выходит за 32 бита. Значения ниже - арифметические результаты, вычисленные по текущим исходникам (это не тайминги и не значения, которые печатает `RunVm`: он возвращает число выполненных шагов):

| Кейс | Nantuc C, 32 бита | Nanasm, 64 бита |
|---|---|---|
| `Math` | -1094927296 | 3200040000 |
| `Mul` | 3136001 | 7096352834281527809 |
| `DivMod` | 55107704 | 4350075000 |

Остальные одиннадцать пар совпадают. Не читайте `X` vs `X_Asm` как чистое различие кодогенерации для этих трёх кейсов; для остальных это честное сравнение кодогенерации.

### Собственные колонки и `nantuc-vm-stats.txt`

`NantucBenchmarkConfig` добавляет `NantucColumnProvider` (8 всегда показываемых колонок) и `NantucStatsExporter`.

| Колонка | Формула в `NantucColumns.cs` |
|---|---|
| `Instructions` | `StepsOnce` - число шагов, сохранённое в `NantucStatsStore.StepsPerCase` для кейса |
| `Peak MIPS` | `StepsOnce * 1000 / MinElapsedNs` |
| `MIPS trim5%` / `MIPS trim10%` | `StepsOnce * 1000 / TrimmedMeanNs(5% или 10%)` |
| `Median MIPS` | `StepsOnce * 1000 / MedianNs` |
| `ns / insn` | `MeanElapsedNs / StepsOnce` |
| `MIPS CV %` | коэффициент вариации MIPS по итерациям, умноженный на 100 |
| `JIT impact` | `(FirstHalfMeanNs - SecondHalfMeanNs) / SecondHalfMeanNs * 100`; `0`, если меньше 2 замеров |

`StepsOnce` здесь - не отдельный замер первого прогона, а последнее значение, записанное в `NantucStatsStore.StepsPerCase` (сначала прогревом в `GlobalSetup`, затем каждым вызовом `RunVm`). Колонки берут наносекунды из `report.GetResultRuns().Nanoseconds`; MIPS считается как steps * 1000 / ns, а `MIPS CV %` намеренно использует CV именно MIPS-значений, а не elapsed.

`NantucStatsExporter` (`Name = "nantuc-vm-stats.txt"`) пишет один и тот же подробный текст в лог BenchmarkDotNet и в `Path.Combine(summary.ResultsDirectoryPath, "nantuc-vm-stats.txt")` (обычно `BenchmarkDotNet.Artifacts/results/nantuc-vm-stats.txt`). Для каждого кейса он печатает статистику Elapsed (ns) и MIPS - mean, trim 5%/10%, median, min/max, p1/p5/p25/p75/p95/p99, stddev, CV %, IQR, range, геометрическое среднее, skewness, N - плюс `Instructions / run`, `Peak MIPS`, `Trim10 MIPS`, `Median MIPS`, `ns / instruction` и `JIT/warmup impact`. Если `NantucStatsStore.StepsPerCase` в процессе экспорта пуст, экспортёр завершается, не создавая файл (см. [Что исправить](#что-исправить), п. 1).

### `GC.Collect` в `GlobalSetup`

Его нет: `GlobalSetup` компилирует, загружает программу и возвращается. BenchmarkDotNet сам выполняет сборку мусора между итерациями, поэтому явный `GC.Collect` здесь не нужен. (Ручной бенчмарк вызывает `GC.Collect` в `TryPrepare` для той же цели.)

### `LaunchOptions(ShowTimer: true)`

`GlobalSetup` и `RunVm` вызывают `ctx.Run(new LaunchOptions(ShowTimer: true))` и читают `.Steps` из возвращённого `ProcessorResult(Fault, Elapsed, Steps)`. Старого колбэка `OnEnd` больше нет (удалён в 0.36.0). `ShowTimer: true` заставляет ВМ измерить `Elapsed`; `Steps` - это счётчик шагов процессора, сбрасываемый при каждом `Run`. BenchmarkDotNet измеряет реальное время снаружи по своим длительностям итераций, а собственные колонки используют `Nanoseconds` из BDN, а не `Elapsed` ВМ. Если убрать `ShowTimer`, `Elapsed` будет нулевым, а `Steps` по-прежнему вернётся.

### Артефакты

BenchmarkDotNet сохраняет результаты в `BenchmarkDotNet.Artifacts/`:
- `results/*.md` - Markdown-отчёт;
- `results/*.csv` - CSV с метриками;
- `results/*.html` - HTML-отчёт;
- `*.log` - лог выполнения (в корне артефактов);
- `results/nantuc-vm-stats.txt` - подробная статистика ВМ (только если хранилище шагов в процессе экспорта заполнено).

### Пакет `Microsoft.VisualStudio.DiagnosticsHub.BenchmarkDotNetDiagnosers`

Пакет всё ещё указан в csproj, но код проекта больше не импортирует `Microsoft.VSDiagnostics` и не использует его атрибуты. Для CI и обычного запуска он не нужен; можно удалить, если не используете VS-диагностику.

### Что этот модуль не делает

- Не является библиотекой - это `Exe`.
- По умолчанию не измеряет аллокации managed-памяти - `[MemoryDiagnoser]` отсутствует.
- Не публикует baseline-результаты во внешнее хранилище.
- Не сравнивает версии Nantuc между собой - только измеряет текущую.
- Не тестирует многопоточность - все кейсы однопоточные, один `Device` на всё.

## Что исправить

По убыванию серьёзности.

1. **Собственные колонки и экспортёр зависят от статического хранилища, локального для процесса.**  
   Файлы: `NantucStats.cs` (`NantucStatsStore`), `NantucColumns.cs`, `NantucStatsExporter.cs`.  
   Шаги записываются в `GlobalSetup`/`RunVm` в процессе бенчмарка, а колонки и экспортёры вычисляются по `Summary` в процессе-хосте BenchmarkDotNet. При стандартном out-of-process toolchain хранилище `StepsPerCase` в хосте пусто, поэтому колонки на основе шагов вернут `N/A`, а экспортёр не создаст файл. Запуском это здесь не проверялось.  
   Фикс: передавать число шагов через данные результата BenchmarkDotNet (собственная метрика/диагностер/consumer), а не через статическое состояние процесса, либо использовать toolchain, где бенчмарк и Summary находятся в одном процессе.

2. **`RunVm` пишет в общий словарь шагов при каждом измеряемом вызове.**  
   Файл: `NantucBenchmarks.cs`, `[Benchmark] RunVm`: `NantucStatsStore.StepsPerCase[_case.Name] = steps;`.  
   Поиск и запись в concurrent-словаре входят в измеряемый метод, а на кейс сохраняется только последнее значение.  
   Фикс: записывать число шагов один раз (например, после прогрева в `GlobalSetup`) вне измеряемого пути или возвращать его без статических побочных эффектов.

3. **`_case = Case;` - избыточное присваивание.**  
   Файл: `NantucBenchmarks.cs`, `GlobalSetup`: поле `_case` инициализируется значением свойства `Case`, которое и так доступно.  
   Фикс: использовать `Case` напрямую в `GlobalSetup` и `RunVm` (или оставить поле, но убрать присваивание - оно ничего не даёт).

4. **Единственный target framework объявлен во множественном `<TargetFrameworks>`.**  
   Файл: `Nantuc.Benchmarks.BenchmarkDotNet.csproj` (строка 4). `<Nullable>` и `<ImplicitUsings>` уже включены, но свойство по-прежнему `<TargetFrameworks>net10.0</TargetFrameworks>`.  
   Фикс: заменить на `<TargetFramework>net10.0</TargetFramework>`.

5. **`Microsoft.VisualStudio.DiagnosticsHub.BenchmarkDotNetDiagnosers` - неиспользуемая зависимость.**  
   Файл: `Nantuc.Benchmarks.BenchmarkDotNet.csproj`.  
   Пакет всё ещё подключён, но в коде нет ни `using Microsoft.VSDiagnostics`, ни диагностических атрибутов. Он полезен только для диагностики в Visual Studio.  
   Фикс: удалить `PackageReference`, если не используете VS-диагностику (или оставить с комментарием).

6. **`optimize: true` захардкожен, а у AST-оптимизатора нет правил, поэтому вклад оптимизации не измерить.**  
   Файлы: `NantucBenchmarks.cs`, `GlobalSetup` + `BenchCase.cs` + `src/Nantuc.VmApplication/Project/VmCompilerOptimizator.cs`.  
   `BenchCase` позволяет выбрать язык, но не режим оптимизации; `Compile` всегда вызывается с `optimize: true`. В стандартном хосте список правил `AstOptimizer` пуст, поэтому флаг сейчас ни на что не влияет, а свойства `OptimizeAst` для сравнения режимов нет.  
   Фикс: зарегистрировать AST-правила (если они задуманы) и добавить в `BenchCase` свойство `OptimizeAst` (по умолчанию `true`), передаваемое в `Compile`; иначе задокументировать, что флаг зарезервирован.

7. **C- и Asm-кейсы меряют разную ширину целых.**  
   Файлы: `benchmarks/Nantuc.Benchmarks.Core/SourceCasesNantucC.cs` (аккумуляторы - `int`) + `SourceCasesNanasm.cs`.  
   `int` в C - 32-битный, программы на Asm держат значения в 64-битных регистрах, поэтому три пары дают разные результаты (`Math`, `Mul`, `DivMod`). Пара сравнивает не одинаковые вычисления.  
   Фикс: либо усекать Asm-значения до 32 бит (`CASTS`/`CASTZ` к `int`), либо использовать `long` в C-версиях - тогда пара сравнивает кодогенерацию, а не ширину.

8. **У `BenchCase` нет короткого `ToString()`, а `Cases` при каждом обращении выделяет новый список.**  
   Файлы: `benchmarks/Nantuc.Benchmarks.Core/BenchCase.cs`, `NantucBenchmarks.cs`.  
   Сгенерированный record-`ToString()` включает весь `ProgramText`, поэтому колонка параметра BenchmarkDotNet получается очень длинной; `Cases` использует collection expression и создаёт список при каждом чтении.  
   Фикс: переопределить `ToString()` короткой строкой вида `$"{Name}, Lang: {Language}"` и кэшировать объединённый список `Cases` в статическом свойстве.
