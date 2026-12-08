# Nantuc.Benchmarks.BenchmarkDotNet - README

> Бенчмарк виртуальной машины Nantuc на базе **BenchmarkDotNet**: измеряет время, стабильность и аллокации на 28 кейсах - 14 программах на **Nantuc C** и 14 вручную написанных программах на **Nanasm** для тех же алгоритмов (вызовы, ALU, память, битовые операции, умножение, ветвления, деление, рекурсия, указатели, структуры, сортировка).  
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

`Nantuc.Benchmarks.BenchmarkDotNet` - это не библиотека, а **консольное приложение** (`<OutputType>Exe</OutputType>`), которое использует **BenchmarkDotNet** для измерения производительности виртуальной машины Nantuc. Это альтернатива ручному бенчмарку `[Nantuc.Benchmarks](../Nantuc.Benchmarks/README.ru.md)`: вся статистика, warmup, обработка выбросов и генерация отчётов делегированы BenchmarkDotNet.

Модуль:

1. Создаёт `VmHost` через `VmHostFactory.CreateDefault` и регистрирует одну `Device` (RAM 64 MiB) на `sector 0`.
2. Компилирует и загружает программу в `GlobalSetup` - **вне замера** - с учётом `Language` кейса (`NantucC` или `Nanasm`).
3. Для каждого кейса из `Cases` (14 C + 14 Asm = 28) выполняет `[Benchmark]`-метод `RunVm`, который запускает ВМ один раз (`ctx.Run`) и возвращает число выполненных шагов.
4. Выводит стандартный отчёт BenchmarkDotNet (время, аллокации, статистика) и сохраняет артефакты в `BenchmarkDotNet.Artifacts/`.

Ключевые роли:
- **`NantucBenchmarks.cs`** - класс бенчмарка с `[MediumRunJob]`, `[MemoryDiagnoser]`, `[ParamsSource]`, `GlobalSetup`/`GlobalCleanup` и `[Benchmark] RunVm`.
- **`BenchCase.cs`** - `record BenchCase(string Name, string ProgramText, SourceLanguage Language = SourceLanguage.NantucC)`; `ToString()` формирует подпись параметра в отчёте (`"Call, Lang: NantucC"`).
- **`SourceCasesNantucC.cs`** - тексты 14 Nantuc C-программ и статическое свойство `AllCases`.
- **`SourceCasesNanasm.cs`** - те же 14 алгоритмов на Nanasm и собственное `AllCases`; `NantucBenchmarks.Cases` объединяет оба списка.
- **`Program.cs`** - точка входа: `BenchmarkRunner.Run<NantucBenchmarks>()`.

Модуль - образец того, **как использовать `VmApplication` совместно с BenchmarkDotNet**: он не трогает `Kernel` напрямую, только через `VmHost`/`DeviceContext`, и показывает, что публичного API хватает для бенчмарка без хаков.

## Дерево локального проекта

Namespace - `Nantuc.Benchmarks.BenchmarkDotNet`:

```
Nantuc.Benchmarks.BenchmarkDotNet/
├── Nantuc.Benchmarks.BenchmarkDotNet.csproj  # net10.0, Exe, BenchmarkDotNet 0.15.2, VSDiagnostics
├── Program.cs                                # BenchmarkRunner.Run<NantucBenchmarks>()
├── NantucBenchmarks.cs                       # класс бенчмарка ([MediumRunJob], [MemoryDiagnoser], [ParamsSource])
├── BenchCase.cs                              # record BenchCase(Name, ProgramText, Language)
├── SourceCasesNantucC.cs                     # 14 Nantuc C-программ + AllCases
└── SourceCasesNanasm.cs                      # те же 14 алгоритмов на Nanasm + AllCases
```

Замечания по организации:
- `BenchCase` теперь вынесен в отдельный файл (раньше он был в `NantucBenchmarks.cs`), поэтому структура совпадает с ручным бенчмарком.
- Полей `Runs`/`WarmupRuns` в `BenchCase` больше нет - итерациями управляет сам BenchmarkDotNet.
- `SourceCasesNantucC.AllCases` и `SourceCasesNanasm.AllCases` - кэшированные статические свойства (`{ get; }`), поэтому `Cases` не создаёт новый список при каждом обращении.
- C- и Asm-половины **арифметически не идентичны**: `int` в Nantuc C - 32-битный, а программы на Nanasm используют 64-битные регистры и обращения к памяти через `.64`. Единственный кейс, где это меняет результат, - `Mul` (`Mul` = 32-битное переполнение, `Mul_Asm` = 64-битное; см. [Особенная информация](#особенная-информация)).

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
[MemoryDiagnoser]
public class NantucBenchmarks
{
    [ParamsSource(nameof(Cases))]
    public BenchCase Case { get; set; } = null!;

    public static IEnumerable<BenchCase> Cases =>
        [.. SourceCasesNantucC.AllCases, .. SourceCasesNanasm.AllCases];

    [GlobalSetup]    public void GlobalSetup();
    [GlobalCleanup]  public void GlobalCleanup();

    [Benchmark]
    public long RunVm();
}
```

- `[MediumRunJob]` - джоб по умолчанию: быстрее `LongRunJob`, стабильнее `ShortRunJob`. Для финальных цифр используйте `[LongRunJob]`; для дымового прогона достаточно `[ShortRunJob]`.
- `[MemoryDiagnoser]` - показывает аллокации managed-памяти.
- `[ParamsSource]` - BenchmarkDotNet переберёт все 28 кейсов (14 C + 14 Asm). Колонка параметра использует `BenchCase.ToString()`, поэтому строки выглядят как `Call, Lang: NantucC` и `Call_Asm, Lang: Nanasm`.
- `GlobalSetup`:
  - создаёт `VmHost` и регистрирует устройство;
  - компилирует `Case.ProgramText` через `Compile(..., optimize: true, Case.Language)`;
  - при ошибке компиляции бросает `InvalidOperationException` с перечнем ошибок;
  - загружает программу через `ctx.TryLoadProgram(res.Program, 0, out error)`.
- `GlobalCleanup` - освобождает `VmHost`.
- `RunVm`:
  - получает `DeviceContext`;
  - создаёт `LaunchOptions(ShowTimer: true, OnEnd: res => steps = res.Steps)`;
  - вызывает `ctx.Run(opt)`;
  - возвращает `steps` (чтобы JIT не выбросил вызов).

### `BenchCase`

```csharp
public record BenchCase(
    string Name,
    string ProgramText,
    SourceLanguage Language = SourceLanguage.NantucC)
{
    public override string ToString() => $"{Name}, Lang: {Language}";
}
```

`Language` передаётся в `Project.Compile` и выбирает фронтенд (`NantucC` / `Nanasm`). `ToString()` возвращает `Name` **и** язык, потому что одно и то же имя кейса существует дважды; именно это BenchmarkDotNet показывает в отчёте как имя параметра. Старые поля `Runs`/`WarmupRuns` удалены - итерациями управляет сам BenchmarkDotNet.

### `SourceCasesNantucC` / `SourceCasesNanasm`

```csharp
internal static class SourceCasesNantucC
{
    public const string callMc = """...""";
    // ... mathMc, aluTput1Mc, aluTput4Mc, aluTputMixedMc,
    //     memoryMc, bitOpsMc, mulMc, branchMc, divModMc,
    //     recursionMc, pointerMc, structMc, sortMc

    public static IEnumerable<BenchCase> AllCases { get; } =
    [
        new BenchCase("Call",         callMc),
        new BenchCase("Math",         mathMc),
        // ...
    ];
}

internal static class SourceCasesNanasm
{
    // те же 14 алгоритмов на Nanasm
    public static IEnumerable<BenchCase> AllCases { get; } =
    [
        new BenchCase("Call_Asm",         callMc,  SourceLanguage.Nanasm),
        new BenchCase("Math_Asm",         mathMc,  SourceLanguage.Nanasm),
        // ...
    ];
}
```

`NantucBenchmarks.Cases` объединяет два списка, поэтому в отчёте 28 строк.

| Кейс | Что меряет |
|---|---|
| `Call` / `Call_Asm` | Вызов функции `sum(r0, r1)` в цикле (3M итераций) |
| `Math` / `Math_Asm` | `ADD` + `DEC` + `TEST` + `JNZ` (3M итераций) |
| `AluTput1` / `AluTput1_Asm` | 4× `ADD` в один регистр + цикл (800K итераций) |
| `AluTput4` / `AluTput4_Asm` | 4× `ADD` в разные регистры (IRP) + цикл (800K итераций) |
| `AluTputMixed` / `AluTputMixed_Asm` | `ADD`/`SUB`/`AND`/`OR` в разные регистры (800K итераций) |
| `Memory` / `Memory_Asm` | Заполнение массива `int[25000]` и суммирование, 20 повторов |
| `BitOps` / `BitOps_Asm` | `SHR`/`AND`/`OR`/`XOR` (3M итераций) |
| `Mul` / `Mul_Asm` | `MULT_INT` (3M итераций); 32-битный `int` в C vs 64-битный регистр в Asm |
| `Branch` / `Branch_Asm` | `if ((r6 & 1) != 0)` - чёт/нечёт (500K итераций) |
| `DivMod` / `DivMod_Asm` | `DIV` + `MOD` (500K итераций) |
| `Recursion` / `Recursion_Asm` | Рекурсивный `down(500)` × 500 вызовов |
| `Pointer` / `Pointer_Asm` | Арифметика указателей `*(p + i)` (2000 повторов) |
| `Struct` / `Struct_Asm` | Доступ к полям `struct Point` в массиве (200 повторов) |
| `Sort` / `Sort_Asm` | Пузырьковая сортировка `int[200]` (50 повторов) |

## Примеры для API

**Добавить свой C-кейс:**

```csharp
// в SourceCasesNantucC.cs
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

// в AllCases:
new BenchCase("XorSelf", myCaseMc),
```

**Добавить тот же алгоритм на Nanasm:**

```csharp
// в SourceCasesNanasm.cs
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

// в AllCases:
new BenchCase("XorSelf_Asm", myCaseMc, SourceLanguage.Nanasm),
```

**Запустить только выбранные кейсы (через аргументы командной строки):**

```bash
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

`RunVm` возвращает `long steps`. BenchmarkDotNet покажет это как `Result` (не как основную метрику, но это предотвращает dead-code elimination). Основная метрика - время выполнения.

## Приближенность модуля к пользователю

**Средняя.** Это инструмент для авторов ядра/компилятора VM, а не для конечных пользователей Nantuc C. BenchmarkDotNet даёт готовую статистику и отчёты, но требует понимания его модели (Job, Warmup, Iteration, Params).

**Что стоит делать:**
- Запускать в **Release**-конфигурации: `dotnet run -c Release`.
- Осознанно выбирать режим замера: [свежая среда vs реальная работа](#условия-для-просмотра-бенчмарков).
- Для точных цифр использовать `[LongRunJob]`; `[MediumRunJob]` (по умолчанию) - разумный компромисс, `[ShortRunJob]` даёт шумные результаты.
- Использовать `--filter` для выбора конкретных кейсов: полный прогон 28 кейсов с `MediumRunJob` занимает десятки минут.
- Смотреть артефакты в `BenchmarkDotNet.Artifacts/` (HTML-отчёт, CSV, лог).
- Помнить, что `GlobalSetup` выполняется **один раз** на кейс, а `RunVm` - много раз; состояние устройства сохраняется между итерациями (см. [Особенная информация](#особенная-информация)).

**Что не стоит делать:**
- Сравнивать MIPS между машинами - BenchmarkDotNet предупреждает о нестабильности, но привязка к ядру, частота, JIT, GC и thermal throttling всё равно влияют.
- Ожидать, что колонка параметра покажет только имя кейса - она показывает `Name, Lang: <Language>`.
- Гонять все 28 кейсов с `LongRunJob` "на всякий случай" - это часы и никаких дополнительных выводов, если машина нестабильна.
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

`GlobalSetup` компилирует и загружает программу **один раз** на кейс. Затем `RunVm` вызывает `ctx.Run(opt)` многократно на одном и том же `DeviceContext`. Это значит, что память устройства **не сбрасывается** между итерациями. Для кейсов, которые модифицируют память (`Memory`, `Pointer`, `Struct`, `Sort`), результаты могут зависеть от предыдущих прогонов (например, массив уже заполнен). Это соответствует поведению ручного бенчмарка `Nantuc.Benchmarks` (там тоже `RunOnce` вызывался многократно на одном контексте). Если нужна изоляция - добавляйте сброс состояния в начало программы или используйте отдельный `DeviceContext` на итерацию (но это уже за пределами `[Benchmark]`).

### `optimize: true` для Nantuc C и Nanasm

`GlobalSetup` вызывает `Compile(..., optimize: true, Case.Language)`. `Compile` применяет **AST-оптимизации** (`ProjectBuilder.Build` -> `AstOptimizer`), которые реальны для Nantuc C и являются no-op для чистого Nanasm (C-AST нет, только текст ассемблера). **IR-оптимизатор не применяется**: бенчмарк использует `Compile` (прямой ассемблер), а не `CompileToIR` + `OptimizationIR`. То есть цифры - это кодогенерация после AST-оптимизаций, а не полностью оптимизированный конвейер.

### C vs Asm: ширина целых и `Mul`

`int` в Nantuc C - 32-битный; программы на Nanasm используют 64-битные регистры и обращения к памяти через `.64`. Это видно только в случае переполнения: `Mul` переполняется на 32 битах (`-1395659007` для `3^3000000`), `Mul_Asm` - на 64 битах (`-3831642937220927743`). Все остальные пары дают совпадающие результаты. Не читайте `Mul` vs `Mul_Asm` как чистое различие кодогенерации.

### `GC.Collect` в `GlobalSetup`

Его нет: `GlobalSetup` компилирует, загружает программу и возвращается. BenchmarkDotNet сам выполняет сборку мусора между итерациями, поэтому явный `GC.Collect` здесь не нужен. (Ручной бенчмарк вызывает `GC.Collect` в `TryPrepare` для той же цели.)

### `LaunchOptions(ShowTimer: true)`

`ShowTimer: true` включает внутренний таймер VM и заполняет `res.Elapsed`/`res.Steps` в `OnEnd`. BenchmarkDotNet измеряет время `RunVm` снаружи; внутренний таймер VM нужен только для получения `Steps`. Если убрать `ShowTimer`, `OnEnd` может не получить корректные данные.

### Артефакты

BenchmarkDotNet сохраняет результаты в `BenchmarkDotNet.Artifacts/`:
- `results/*.md` - Markdown-отчёт;
- `results/*.csv` - CSV с метриками;
- `log/*.log` - лог выполнения;
- `*.html` - HTML-отчёт (если включён экспортёр).

### Пакет `Microsoft.VisualStudio.DiagnosticsHub.BenchmarkDotNetDiagnosers`

Добавляет диагностику для Visual Studio. Для CI и обычного запуска не требуется; можно удалить, если не используете VS-диагностику.

### Что этот модуль не делает

- Не является библиотекой - это `Exe`.
- Не публикует baseline-результаты во внешнее хранилище.
- Не сравнивает версии Nantuc между собой - только измеряет текущую.
- Не тестирует многопоточность - все кейсы однопоточные, один `Device` на всё.

## Что исправить

По убыванию серьёзности.

1. **Устаревший комментарий у атрибута класса: `[MediumRunJob]` гласит "быстрый прогон; для точных цифр замените на [MediumRunJob]".**  
   Файл: `NantucBenchmarks.cs`, атрибуты класса.  
   Джоб уже `MediumRunJob`, поэтому комментарий советует заменить его на самого себя и упоминает «быстрый прогон», которого больше нет.  
   Фикс: `// MediumRunJob: средний профиль между ShortRunJob и LongRunJob. Для финальных цифр - [LongRunJob], для дымовых прогонов - [ShortRunJob].`

2. **`_case = Case;` - избыточное присваивание.**  
   Файл: `NantucBenchmarks.cs`, `GlobalSetup`: поле `_case` инициализируется значением свойства `Case`, которое и так доступно.  
   Фикс: использовать `Case` напрямую в `GlobalSetup` и `RunVm` (или оставить поле, но убрать присваивание - оно ничего не даёт).

3. **`using Microsoft.VSDiagnostics;` не используется.**  
   Файл: `NantucBenchmarks.cs`.  
   Фикс: удалить `using`, если не используются атрибуты/классы из этого namespace (или удалить пакет, см. п.6).

4. **`<Nullable>` и `<ImplicitUsings>` не включены в csproj.**  
   Файл: `Nantuc.Benchmarks.BenchmarkDotNet.csproj`.  
   В коде есть `null!` и nullable-аннотации, но без `<Nullable>enable</Nullable>` они не проверяются. `Program.cs` работает только потому, что в нём есть явные директивы `using`. Кроме того, единственный target framework объявлен во множественном `<TargetFrameworks>`.  
   Фикс: добавить `<Nullable>enable</Nullable>` и `<ImplicitUsings>enable</ImplicitUsings>`; заменить `<TargetFrameworks>` на `<TargetFramework>`.

5. **`RunVm` возвращает `long steps`, но BenchmarkDotNet не использует это как метрику.**  
   Файл: `NantucBenchmarks.cs`, `[Benchmark] RunVm`.  
   Возврат предотвращает dead-code elimination, но `steps` не попадает в отчёт как отдельная метрика (только `Result`). Если нужны шаги в отчёте - можно добавить `[Benchmark]`-метод, возвращающий `steps`, и настроить `[BenchmarkCategory]`, либо использовать `Consumer`.  
   Фикс: задокументировать, что `steps` - только защита от оптимизатора; для анализа шагов используйте ручной бенчмарк или `[Benchmark]` с возвратом `steps` и отдельной категорией.

6. **`Microsoft.VisualStudio.DiagnosticsHub.BenchmarkDotNetDiagnosers` - лишняя зависимость для CI.**  
   Файл: `Nantuc.Benchmarks.BenchmarkDotNet.csproj`.  
   Пакет нужен только для диагностики в Visual Studio.  
   Фикс: удалить `PackageReference`, если не используете VS-диагностику (или оставить с комментарием).

7. **`optimize: true` захардкожен, поэтому `optimize: false` не измерить.**  
   Файл: `NantucBenchmarks.cs`, `GlobalSetup` + `BenchCase.cs`.  
   `BenchCase` позволяет выбрать язык, но не режим оптимизации; AST-оптимизатор всегда включён. Нет способа увидеть, какой вклад даёт AST-оптимизация.  
   Фикс: добавить в `BenchCase` свойство `OptimizeAst` (по умолчанию `true`) и передавать его в `Compile`; при желании добавить отдельный джоб для сравнения.

8. **C- и Asm-кейсы меряют разную ширину целых.**  
   Файл: `SourceCasesNantucC.cs` (`mulMc` и другие кейсы, чувствительные к переполнению) + `SourceCasesNanasm.cs`.  
   `int` в C - 32-битный, программы на Asm держат значения в 64-битных регистрах, поэтому `Mul` и `Mul_Asm` дают разные результаты. Пара сравнивает не одинаковые вычисления.  
   Фикс: либо усекать Asm-значения до 32 бит (`CASTS`/`CASTZ` к `int`), либо использовать `long` в C-версиях - тогда пара сравнивает кодогенерацию, а не ширину.
