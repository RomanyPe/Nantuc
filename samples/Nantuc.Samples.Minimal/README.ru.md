# Nantuc.Samples.Minimal - README

> Минимальный рабочий пример платформы Nantuc: компилирует Nantuc C-программу "Hello world. Привет мир", запускает её на виртуальной машине и выводит UTF-16 строку в `Console.Out` через порт-устройство.
> Показывает полный путь "исходник -> байткод -> VM -> I/O" на одном экране.
> Зависит от `[Nantuc.VmApplication.Extensions](../../src/Nantuc.VmApplication.Extension/README.ru.md)` (транзитивно - `VmApplication`, `Compiler`, `Kernel`).
> [← Корень](../../README.ru.md), [VmApplication](../../src/Nantuc.VmApplication/README.ru.md), [Extensions](../../src/Nantuc.VmApplication.Extension/README.ru.md), [Compiler](../../src/Nantuc.Compiler/README.ru.md), [Kernel](../../src/Nantuc.Kernel/README.ru.md)

## Содержание
- [Об этом модуле](#об-этом-модуле)
- [Дерево локального проекта](#дерево-локального-проекта)
- [API](#api)
- [Примеры для API](#примеры-для-api)
- [Приближенность модуля к пользователю](#приближенность-модуля-к-пользователю)
- [Особенная информация](#особенная-информация)
- [Что исправить](#что-исправить)

## Об этом модуле

`Nantuc.Samples.Minimal` - это **один файл `Program.cs` с top-level statements** (без `class Program`, без namespace). Проект - `Exe`, `net10.0`, зависит только от `VmApplication.Extensions`. Это "hello world" для платформы: если вы никогда не видели Nantuc, начните отсюда.

Что демонстрирует пример:

1. **`VmHostFactory.CreateDefault()`** - создание `VmHost` (проект + эмулятор) одной строкой.
2. **`SaveFileProject` / `SaveFileInclude`** - запись исходника и include-файлов в `RamFileService` (in-memory, без реальной ФС). Используются `Libraries.print_nc` и `Libraries.io_nanasm` из `VmApplication.Extensions`.
3. **`DeviceSpec.Create(RamSize.MB16, name: "ConsoleVM")`** - VM с 16 MiB RAM и именем `"ConsoleVM"`.
4. **`QueuedIOStream(Console.Out, PortCharEncoding.Utf16)`** - асинхронное устройство вывода, UTF-16LE, регистрируется на `sector 1`.
5. **`TryRegisterDevice`** - регистрация VM на `sector 0` и I/O на `sector 1`. Возвращает `IdState` вместо `int < 0`.
6. **`TryGetDeviceContext`** - получение `DeviceContext` без `!`.
7. **`CompileToIR(baseAddress: 0, optimize: true).Build()`** - компиляция всех файлов из `IFileService` в байткод.
8. **`TryLoadProgram`** - загрузка байткода в RAM VM.
9. **`Run()`** - блокирующий запуск до `END`/fault'а. Возвращает `ProcessorResult` (`Fault`, `Elapsed`, `Steps`) - статус проверяется через `fault.Fault.Status`.

Исходник `main.nc` (Nantuc C):

```c
#include "print.nc"

void main() 
{ 
    print("Hello world. Привет мир"); 
}
```

Строка содержит и ASCII, и кириллицу - это проверяет, что `print` и UTF-16LE-путь в `QueuedIOStream` корректно работают с не-ASCII символами. `print.nc` (из `Libraries.print_nc`) подключает `io.nanasm` и определяет `print`/`write8`/`write16`/`flush`, которые пишут в порты `0x10` (Data) и `0x12` (Flush). `QueuedIOStream` с `Utf16` собирает пары байт в `char` и пишет в `TextWriter`.

## Дерево локального проекта

Один файл:

```
Nantuc.Samples.Minimal/
├── Nantuc.Samples.Minimal.csproj   # net10.0, Exe, ref -> VmApplication.Extensions
└── Program.cs                       # top-level statements, 60 строк
```

Никаких классов, namespace'ов, helper-методов - весь пример в `Program.cs`.

## API

Публичного API нет - это `Exe`. Ниже - поток выполнения, чтобы можно было читать код.

### Поток выполнения `Program.cs`

| Шаг | Код | Что делает |
|---|---|---|
| 1 | `using var host = VmHostFactory.CreateDefault();` | `VmHost` с `RamFileService` + дефолтный `PortBus` (`PortSize.KB64`, `DevicePortSize.B16`) |
| 2 | `host.Project.SaveFileProject("main.nc", source);` | Кладёт исходник в `RamFileService` под `ProjectPath/main.nc` |
| 3 | `host.Project.SaveFileInclude("io.nanasm", Libraries.io_nanasm);` | Кладёт asm-lib в `IncludePath/io.nanasm` |
| 4 | `host.Project.SaveFileInclude("print.nc", Libraries.print_nc);` | Кладёт C-lib в `IncludePath/print.nc` |
| 5 | `host.Emulator.TryRegisterDevice(DeviceSpec.Create(RamSize.MB16, name: "ConsoleVM"), sector: 0, out int vmId)` | Регистрирует VM на `sector 0`; `IdState.Valid` - успех, `vmId` - id |
| 6 | `host.Emulator.TryRegisterDevice(new QueuedIOStream(Console.Out, PortCharEncoding.Utf16), name: "console", sector: 1, out _)` | Регистрирует I/O на `sector 1`; у порт-устройства имя передаётся параметром, у VM - внутри `DeviceSpec` |
| 7 | `host.Emulator.TryGetDeviceContext(vmId, out var vm)` | `DeviceContext` для VM без `!` и без риска NRE |
| 8 | `host.Project.CompileToIR(baseAddress: 0, optimize: true).Build()` | Компилирует всё из `IFileService` в `CompilationResult` |
| 9 | `vm.TryLoadProgram(compilation.Program!, loadAddress: 0, out var error)` | Загружает байткод в RAM VM; `false` + `out error` - неудача |
| 10 | `ProcessorResult fault = vm.Run();` | Запускает до `END`/fault'а, возвращает `ProcessorResult` (`Fault`, `Elapsed`, `Steps`) |
| 11 | `if (fault.Fault.Status != BiosStatus.EndProgram) ...` | Проверяет `fault.Fault.Status` и выводит `fault.Fault.InstructionPointer` |

`CompileToIR(ulong, bool)` - extension из `[Nantuc.VmApplication.Extensions](../../src/Nantuc.VmApplication.Extension/README.ru.md)` (`ProjectExtension`). Внутри вызывает `ProjectBuilder.GetSourceFiles(proj.FileService, proj.Paths)` и передаёт файлы в `VmHostProject.CompileToIR(files, baseAddress, optimize)` (который использует `ProjectBuilder.Build`).

`TryRegisterDevice`/`TryGetDeviceContext` - новый API эмулятора, возвращает `IdState`/`bool` вместо "магических" отрицательных id и `null`. См. раздел "`IdState` vs `int` / `null`" ниже.

## Примеры для API

Этот проект **и есть** пример. Варианты использования:

**Заменить `QueuedIOStream` на синхронный (проще отлаживать):**

```csharp
var iostream = new SynchronousIOStream(Console.Out, PortCharEncoding.Utf16);
```

**Сменить кодировку вывода:**

```csharp
var iostream = new QueuedIOStream(Console.Out, PortCharEncoding.Utf8);
```

`print.nc` всегда пишет `char` двумя байтами, сначала младший (`write8(c); write8(c >> 8);`), а `QueuedIOStream`/`SynchronousIOStream` с `Utf8` декодируют поток байт как UTF-8 (1..4 байта на символ). Поэтому `Utf8` подходит только программе, которая сама пишет UTF-8 байты, - это не замена `print`/`write16` один-в-один. Для однобайтового вывода (`write8` из `print.nc`) используйте `PortCharEncoding.BytePerChar`, который отображает один байт в один Latin-1 `char`; для кириллической строки в этом примере оставляйте `Utf16`.

**Добавить диагностику завершения:**

```csharp
ProcessorResult result = vm.Run(new LaunchOptions(
    StartAddress: 0,
    ShowTimer: true));
Console.WriteLine($"status={result.Fault.Status} steps={result.Steps} elapsed={result.Elapsed}");
```

`Run` и `DebugRun` возвращают `ProcessorResult` (`Fault`, `Elapsed`, `Steps`); прежних колбэков `OnLaunch`/`OnEnd` и типа `TimeSimulationResult` больше нет. `Elapsed` измеряется только при `ShowTimer: true`; иначе это `TimeSpan.Zero`. `DebugRun` принимает `LaunchOptionsDebug` (`StartAddress`, `DelayMs`, `StepLimit`, `OnStep`) и всегда возвращает `Elapsed = TimeSpan.Zero`.

**Заменить `RamFileService` на реальную ФС:**

```csharp
var fs = new DefaultFileService();
fs.SaveFile(Path.Combine(AppContext.BaseDirectory, "project", "main.nc"), source);
fs.SaveFile(Path.Combine(AppContext.BaseDirectory, "include", "io.nanasm"), Libraries.io_nanasm);
fs.SaveFile(Path.Combine(AppContext.BaseDirectory, "include", "print.nc"), Libraries.print_nc);

using var host = VmHostFactory.CreateDefault(fileService: fs);
```

`DefaultFileService.SaveFile` вызывает `File.WriteAllText`, поэтому каталоги `project` и `include` должны уже существовать.

## Приближенность модуля к пользователю

**Максимальная.** Это учебный пример - "скопируй, запусти, получи Hello world + Привет мир". Предназначен для:

- Нового пользователя платформы, который хочет увидеть Nantuc в действии.
- Автора расширений, которому нужен минимальный каркас для собственного устройства или оптимизации.
- CI-сборки, которая проверяет, что публичный API не сломан (если добавите тест, который запускает `dotnet run` и сверяет stdout с `"Hello world. Привет мир"`).

**Что стоит делать:**
- Запустить `dotnet run` в `Nantuc.Samples.Minimal` - на экран выведется `Hello world. Привет мир` (UTF-16).
- Использовать как шаблон для своих примеров: копировать структуру `SaveFileProject` -> `TryRegisterDevice` -> `TryGetDeviceContext` -> `CompileToIR` -> `TryLoadProgram` -> `Run`.
- Проверять `IdState` от `TryRegisterDevice` - это заменяет старую проверку `deviceId < 0`.
- Для отладки заменить `Run()` на `RunStepMode` + `StepDebug`, как в `[VmApplication README](../../src/Nantuc.VmApplication/README.ru.md)`.

**Что не стоит делать:**
- Менять `portsPerDevice` в `VmHostFactory.CreateDefault(...)` без пересчёта `portWrite`/`portFlush` в `print.nc` (см. [Особенная информация](#особенная-информация)).
- Рассчитывать, что `optimize: true` изменит сгенерированный код, пока не зарегистрировано ни одного AST-правила (см. [Что исправить, п.2](#что-исправить)).
- Полагаться на `Console.Out` для кириллицы на Windows без явной настройки `Console.OutputEncoding` (см. [Что исправить, п.3](#что-исправить)).

## Особенная информация

### `IdState` vs `int` / `null`

Раньше регистрация устройства возвращала `int`: `>= 0` - id, `-2` - ошибка; а `GetDeviceContext(id)!` падал с NRE, если id невалиден. Сейчас:

- `TryRegisterDevice(...)` возвращает `IdState` (`Valid` / `Invalid` / ...); `out int id` заполняется всегда.
- `TryGetDeviceContext(id, out vm)` возвращает `bool`.
- `TryLoadProgram(...)` возвращает `bool` с `out string error`.

Это позволяет не полагаться на "магические" отрицательные id и не писать `!` для `GetDeviceContext`.

### Порты: откуда `0x10` и `0x12`

`print.nc` (из `Libraries.print_nc`) содержит:

```c
int portWrite = 0x10;
int portFlush = 0x12;
```

Это **абсолютные адреса** в порт-пространстве VM, а не смещения. `PortBus` (`[Nantuc.Kernel](../../src/Nantuc.Kernel/README.ru.md)`) маршрутизирует `address >> deviceShift` в сектор, `address & offsetMask` в смещение внутри устройства. При дефолтных `PortSize.KB64` и `DevicePortSize.B16`:

- `PortsOnDevice = 1 << 4 = 16` (байт).
- `SectorCount = 1 << (16 - 4) = 4096`.
- Сектор 1 -> база `1 * 16 = 16 = 0x10`.
- `Data` (offset 0) -> `0x10`, `Flush` (offset 2) -> `0x12`.

Если поменять `portsPerDevice` в `VmHostFactory.CreateDefault` (например, на `DevicePortSize.B32` = 32), база сектора 1 станет `0x20`, а `portWrite = 0x10` попадёт в **сектор 0** (VM самого себя), и вывод пропадёт или сломается. Это ограничение примера, не платформы.

Адреса вынесены в глобальные переменные `portWrite`/`portFlush`, чтобы их можно было менять под свою топологию секторов.

### UTF-16 и `QueuedIOStream`

`QueuedIOStream` с `PortCharEncoding.Utf16` собирает пары байт в `char`:

```csharp
if (pendingLowByte is null) { pendingLowByte = b; /* buffered */ continue; }
char c = (char)(pendingLowByte.Value | (b << 8));
```

`print` (в `print.nc`) пишет low byte первым (`write8(c)`), high - вторым (`write8(c >> 8)`). Порядок совпадает с UTF-16LE. `flush()` в конце пишет `1` в `Flush`-порт -> `QueuedIOStream.Flush()` ждёт до 2 сек, пока `_pendingCount` не станет 0, и делает `_writer.Flush()`.

Строка `"Hello world. Привет мир"` проверяет, что:
- ASCII (`Hello world.`) идёт как есть (U+0048...U+0077, 2 байта в UTF-16).
- Кириллица (`Привет мир`, U+041F...U+0440) тоже 2 байта в UTF-16, но вне ASCII-диапазона - `QueuedIOStream` пишет `char` напрямую в `TextWriter`, декодирование зависит от кодировки `Console.Out`.

### `void main()` vs `int main()`

`main.nc` объявляет `void main()`. Компилятор Nantuc C не проверяет тип возврата `main` (`FunctionGenerator.GenerateFunction` смотрит только `func.Name == "main"`), а в эпилоге `main` всегда `EmitEnd()`. Так что `void main` и `int main` дают одинаковый байткод. Для стиля C лучше `int main()`, но для примера `void main()` короче.

### `optimize: true` - no-op

`CompileToIR(0, optimize: true)` включает только AST-оптимизации. Но дефолтный `VmHostProject.Optimizator.VmAstOptimizer` создаётся без правил (`Count == 0`), поэтому вызов ничего не делает. В этом примере `optimize: true` - "флаг на будущее". См. [Что исправить, п.2](#что-исправить).

### `Run()` / `DebugRun()` и `ProcessorResult`

`DeviceContext.Run(LaunchOptions? opt = null)` возвращает `ProcessorResult(ProcessorFault Fault, TimeSpan Elapsed, long Steps)`. У `LaunchOptions` остались только `StartAddress`, `StepLimit` и `ShowTimer` (прежних колбэков `OnLaunch`/`OnEnd` и типа `TimeSimulationResult` нет). `Elapsed` измеряется только при `ShowTimer: true`, иначе это `TimeSpan.Zero`. `StepLimit` (по умолчанию `null` - без лимита) завершает запуск со статусом `BiosStatus.InfinityLoop` при достижении лимита.

`DebugRun(LaunchOptionsDebug? opt = null)` тоже возвращает `ProcessorResult`, но его `Elapsed` всегда `TimeSpan.Zero`. `LaunchOptionsDebug` предоставляет `StartAddress`, `DelayMs`, `StepLimit` и `OnStep` (`Action<ProcessorSnapshot>?`); `Run` и `DebugRun` больше не принимают колбэки.

### `Run()` и `QueuedIOStream`

`vm.Run()` блокирует поток до `END`/fault'а и возвращает `ProcessorResult`; `Program.cs` проверяет `fault.Fault.Status`. `print` в конце вызывает `flush()` -> `QueuedIOStream.Flush()` синхронно ждёт пустой очереди. Так что к моменту возврата из `Run()` всё выведено в `Console.Out`. `host.Dispose()` (через `using`) затем вызывает `ManagerDevices.Dispose` -> `iostream.Dispose` -> `_drainTask.Wait(5s)` (на случай, если что-то осталось). Порядок безопасен.

### Ограничения платформ

- **`net10.0`**, без `AllowUnsafeBlocks` - пример не трогает нативную память напрямую.
- **`QueuedIOStream`** использует `Task.Run` + `Channel<byte>` - в WAsm работает, но фоновый drain может не завершиться до конца синхронного `Main`. Для WAsm-примера используйте `SynchronousIOStream`.
- **Кириллица в `Console.Out`** - на Windows без `Console.OutputEncoding = Encoding.UTF8` строка `"Привет мир"` может отображаться как `????`. См. [Что исправить, п.3](#что-исправить).
- **`RamFileService`** не зависит от ОС (in-memory); он канонизирует оба разделителя и раскрывает `.`/`..`, а `Combine` делегирует `Path.Combine` с последующей нормализацией (разделитель по умолчанию `/`). Для реальной ФС - `DefaultFileService` + `Path.Combine`.

## Что исправить

1. **`QueuedIOStream` в WAsm - фоновый drain.**  
   Файл: `Nantuc.VmApplication.Extension/Emulator/IO/QueuedIOStream.cs`. В WAsm `Task.Run` может не выполниться до конца синхронного `Main`, потому что нет event loop для фоновой задачи.  
   Фикс: для WAsm-примеров использовать `SynchronousIOStream`, либо задокументировать в `README`/`STDLIBRARIES`, что `QueuedIOStream` требует явного `await`/`Dispose`.

2. **`optimize: true` сейчас - no-op.**  
   Файл: `Program.cs` + `Nantuc.VmApplication/Project/VmCompilerOptimizator.cs`. Дефолтный `AstOptimizer` создаётся без правил (`VmHostProject.Optimizator.VmAstOptimizer.Count == 0`), поэтому `optimize: true` лишь вызывает пустой конвейер `Optimize`.  
   Фикс: либо зарегистрировать реальные AST-правила, либо задокументировать `optimize` как зарезервированный флаг и передавать `false` в примере.

3. **Кириллица в `Console.Out`.**  
   Файл: `Program.cs`. На Windows без явной настройки `Console.OutputEncoding` строка `"Привет мир"` может отобразиться как `????`.  
   Фикс: в начале `Program.cs` добавить `Console.OutputEncoding = System.Text.Encoding.UTF8;` (до первого вывода), либо задокументировать в README/platform-notes.

4. **`void main()` в примере.**  
   Файл: `Program.cs`. Работает, но для стиля C лучше `int main()`.  
   Фикс: заменить на `int main() { print("Hello world. Привет мир"); return 0; }` - читателю привычнее.
