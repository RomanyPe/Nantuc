# Nantuc.Samples.InWeb - README

[English version](README.md)

> Демонстрационный модуль платформы Nantuc, собранный как **Blazor WebAssembly**-приложение и работающий **в браузере**. Содержит две страницы: `/` - мультифайловый редактор и универсальный запуск Nantuc C/Nanasm-программ (компиляция, дизассемблирование и исполнение в WAsm, раздельные выводы компилятора и ВМ, живой вывод UART, регистры) и `/snake` - интерактивная "Змейка" с монохромным монитором 32×16, управляемая стрелками клавиатуры или экранной крестовиной.
> Зависит от `[Nantuc.VmApplication.Extensions](../../src/Nantuc.VmApplication.Extension/README.ru.md)` (транзитивно - `VmApplication`, `Compiler`, `Kernel`).
> Связан с консольным сэмплом: [`Nantuc.Samples.Scratch`](../Nantuc.Samples.Scratch/README.ru.md) - тот же "движок" змейки, но без браузера.
> [← Корень](../../README.ru.md), [VmApplication](../../src/Nantuc.VmApplication/README.ru.md), [Extensions](../../src/Nantuc.VmApplication.Extension/README.ru.md), [Compiler](../../src/Nantuc.Compiler/README.ru.md), [Kernel](../../src/Nantuc.Kernel/README.ru.md)

> [!IMPORTANT]
> Проект собирается с `<WasmEnableThreads>false</WasmEnableThreads>` и работает без отдельного многопоточного WAsm-рантайма. Обе страницы используют асинхронный контекст CPU `AsyncDeviceContext`: `Home.razor` вызывает `TryRegisterAsyncDevice` / `TryGetAsyncDeviceContext`, а затем `await vm.Run(launchOptions)`; `Snake.razor` вызывает `RegisterAsyncDevice` / `GetAsyncDeviceContext` и управляет CPU через `RunStepMode` / `await BatchStep(...)`. Портовые устройства остаются синхронными: `SynchronousIOStream` в `Home.razor`, `MonochromeMonitor` и `SnakeCommander` в `Snake.razor`.
> ```xml
> <PropertyGroup>
>   <WasmEnableThreads>false</WasmEnableThreads>
> </PropertyGroup>
> ```

## Содержание
- [Об этом модуле](#об-этом-модуле)
- [Дерево локального проекта](#дерево-локального-проекта)
- [API](#api)
- [Примеры для API](#примеры-для-api)
- [Приближенность модуля к пользователю](#приближенность-модуля-к-пользователю)
- [Особенная информация](#особенная-информация)
- [Что исправить](#что-исправить)

## Об этом модуле

`Nantuc.Samples.InWeb` - это **два независимых сценария на одной WAsm-сборке**, каждый на своей странице Blazor:

1. **`/` (`Pages/Home.razor`) - "Nantuc VM в браузере".** Мультифайловый редактор и универсальный раннер Nantuc C и Nanasm:
   - левая панель "Файлы" перечисляет пользовательские файлы и их роль `main`; поддерживаются создание/удаление файлов и "Сделать main" (main-файл сохраняется через `SaveFileProject`, остальные - через `SaveFileInclude`); встроенные библиотеки записываются в проект, но в списке не показываются;
   - редактор накладывает прозрачную `<textarea>` на подсвеченный `<pre>`, по `Tab` вставляет четыре пробела и выбирает профиль подсветки по расширению (`.nanasm` или Nantuc C);
   - правая панель задаёт `Start Address (hex)`, `Step Limit` и `Show Timer`; кнопки - "Скомпилировать и запустить", "Дизассемблировать" и отключённая заглушка "Debug (в разработке)";
   - внизу два раздельных вывода - "Вывод компилятора" и "Вывод ВМ (UART/console)"; после запуска также появляются таблица регистров и строка `exit-info`.

   При нажатии "Скомпилировать и запустить":
   - `VmHostFactory.CreateDefault()`;
   - сначала как include сохраняются встроенные библиотеки: `io.nanasm`, `print.nc`, `alloc.nc`, `bitops.nc`, `heap.nanasm`, `imath.nc`, `ovf.nc`;
   - затем сохраняются пользовательские файлы (поэтому файл пользователя может переопределить встроенный): первый файл с `main` - или первый в списке, если `main` не отмечен, - становится `SaveFileProject`, остальные - `SaveFileInclude`;
   - `host.Project.Compile(baseAddress: startAddress, optimize: false)` сразу возвращает `CompilationResult`;
   - на `sector 0` через `TryRegisterAsyncDevice` регистрируется CPU (`DeviceSpec.Create(RamSize.MB16, name: "ConsoleVM")`); на `sector 1` через `TryRegisterDevice` - `SynchronousIOStream` поверх `LiveTextWriter` с `PortCharEncoding.Utf16`, UART/console;
   - `TryGetAsyncDeviceContext` получает контекст, `TryLoadProgram(..., loadAddress: startAddress, ...)` загружает программу, а `await vm.Run(launchOptions)` выполняет её с `StartAddress`, необязательными `StepLimit` и `ShowTimer`;
   - пока ВМ работает, `PumpUiAsync` примерно раз в 80 мс копирует потокобезопасный `LiveTextWriter.Snapshot()` в вывод ВМ; после завершения показываются финальный снимок UART, необязательная строка `VM fault: ...`, снимок регистров и `exit-info`;
   - возвращённый `Run` объект `ProcessorResult` содержит `Fault`, `Elapsed` и `Steps`; `steps` и `elapsed` добавляются в `exit-info` при включённом `ShowTimer`.

   "Дизассемблировать" компилирует те же файлы с `optimize: false` и печатает `compilation.DisassembleToString()` в вывод компилятора; ВМ при этом не создаётся. Таким образом, раннер показывает **асинхронное непрерывное исполнение** (`await vm.Run`) с живым выводом и диагностикой в UI - в противоположность ручному step-режиму змейки.

2. **`/snake` (`Pages/Snake.razor`) - "Змейка" в браузере.** Полноценная игра:
   - CPU/VM на `sector 0` регистрируется через `RegisterAsyncDevice` и работает через `AsyncDeviceContext`;
   - `MonochromeMonitor` 32×16 на `sector 1`, `SnakeCommander` на `sector 2`;
   - `CompileToIR(0, optimize: false)` компилирует `LibCode.snake_nc` (с `monitor.nanasm` и `commander.nanasm`);
   - `_ctx.RunStepMode(startAddress: 0)` - VM переводится в **step-режим** (не `Run()`), потому что игра работает кооперативно;
   - игровой цикл `GameLoopAsync` - `async`-цикл с `Task.Delay`, `FixedDtMs = 150`, `FrameBudgetMs = 8`, `StepChunk = 1000`, `MaxStepsPerTick = 200_000`;
   - каждые 150 мс: `_commander.SignalTick()` -> `await _ctx.BatchStep(StepChunk)` в цикле -> `_commander.ConsumeYielded()` -> `break`;
   - кадр (`CMD_FLUSH` в мониторе) копируется в `_frameBuffer` (`OnFrameProduced`), затем передаётся в `snake.js` через `IJSRuntime`, рисуется на `<canvas>`;
   - ввод: `@onkeydown` на `div[tabindex=0]` или экранная крестовина -> `EnqueueInput` -> `ConcurrentQueue<byte>` -> `_commander.SetInput(code)`;
   - Game Over: оверлей 900 мс, затем `_showGameOver = false` (но см. [Что исправить, п.4](#что-исправить)).

   `snake_nc` в этой версии **не использует `Halt()`** - ожидание тика реализовано busy-poll'ом `CmdWaitTick()` через `SnakeCommander.ReadPort(R_TICK_READY)`. Это принципиальное отличие от `Nantuc.Samples.Scratch`: там `Halt()` + `WakeProcessor`, здесь - кооперативная пауза через порт.

**Как запустить (WAsm):**

```bash
# из каталога проекта
dotnet run
# откройте http://localhost:5227/        - Home
# откройте http://localhost:5227/snake   - Snake
```

`dotnet publish` собирает Release (с `RunAOTCompilation=true`) и даёт статический сайт - `publish/wwwroot` можно раздавать статическим сервером. В `index.html` используется `<base href="/" />`; при размещении в подкаталоге base нужно изменить.

**Как запустить (dev-loop):** `dotnet watch run` - пересборка при изменении `.razor`/`.cs` (включая `LibCode.cs`) и статических файлов.

**Что показывает модуль:**
- как интегрировать `VmApplication` в браузер с асинхронным контекстом CPU, без `Console` и `Thread.Sleep`;
- непрерывный паттерн `TryRegisterAsyncDevice` / `TryGetAsyncDeviceContext` + `await vm.Run(launchOptions)` с живым выводом UART, диагностикой `ProcessorResult`, регистрами и дизассемблированием (`Home.razor`);
- паттерн **RunStepMode + `await BatchStep` + кооперативный yield через порт** - VM сама говорит "я отрисовала кадр, разбуди меня на следующем тике" (`Snake.razor`);
- мультифайловый редактор Nantuc C/Nanasm с подсветкой по расширению через фасад регулярных выражений `VmHostProject`;
- интеграцию с **JS Interop** (`snake.js` + `<canvas>`) - VM не знает про `CanvasRenderingContext2D`, монитор отдаёт `byte[]`, а JS рисует;
- два подхода к вводу: **события клавиатуры/указателя Blazor** (Snake) vs **текстовый редактор** (Home);
- безопасный API `TryRegisterAsyncDevice` / `TryGetAsyncDeviceContext` / `TryRegisterDevice` в `Home.razor`; в `Snake.razor` для CPU используется `RegisterAsyncDevice` + `GetAsyncDeviceContext`, для monitor/commander - `RegisterDevice` (см. [Что исправить](#что-исправить)).

## Дерево локального проекта

Namespace `Nantuc.Samples.InWeb` (все классы страниц - в `Nantuc.Samples.InWeb.Pages`, файлы физически лежат в `Pages/`).

```
Nantuc.Samples.InWeb/
├── Nantuc.Samples.InWeb.csproj       # net11.0, Blazor WebAssembly 11.0.1, ref -> VmApplication.Extensions; AOT только в Release
├── Program.cs                        # WAsm entry point: CreateDefault + RootComponents
├── App.razor                         # Router: Found / NotFound
├── _Imports.razor                    # @using Microsoft.AspNetCore.Components.Web
├── Pages/
│   ├── Home.razor                    # мультифайловый редактор: compile/run/disassemble, параметры запуска, выводы, регистры
│   ├── Home.razor.css                # scoped-тёмная тема, разделители, выводы, таблица регистров
│   ├── Snake.razor                   # игра: AsyncDeviceContext, step-режим, JS-канвас, ввод, game over
│   ├── LibCode.cs                    # const string: monitor_nanasm, commander_nanasm, snake_nc
│   ├── SnakeCommander.cs             # PortControlBase: тик/ввод/yield/gameover/score
│   └── MonochromeMonitor.cs          # PortControlBase: 32×16 framebuffer, 7 портов
├── Properties/
│   └── launchSettings.json            # профиль http: http://localhost:5227; https также содержит 7259
└── wwwroot/
    ├── index.html                    # шаблон Blazor WAsm, loading-progress, JS initNantucSplitters
    ├── css/app.css                   # глобальная база, loading-progress/error UI и адаптивные правила
    └── js/snake.js                   # draw(canvas, b64, w, h) -> Canvas 2D (проверка canvas/b64 на null)
```

Замечания по организации:
- `MonochromeMonitor` и `SnakeCommander` - почти копии `Nantuc.Samples.Scratch`, но с уточнённым контрактом (см. ниже). Логика почти та же - это осознанная дубликация, чтобы сэмплы были независимы.
- `LibCode.snake_nc` в InWeb **сильно отличается** от Scratch: `Halt()` заменён на `CmdWaitTick()`, добавлен `commander_nanasm`, добавлены `CmdSetScore`/`CmdGameOver`/`CmdYield`, убрана смерть "прямо в `tick()`" (вместо `resetGame` из `tick` возвращается `1`, `main` сам решает, что делать).
- `wwwroot/index.html` - шаблон Blazor-WAsm с loading-progress (переменные `--blazor-load-percentage` и `--blazor-load-percentage-text` устанавливает boot-скрипт `_framework/blazor.webassembly.js`), scoped-бандлом `Nantuc.Samples.InWeb.styles.css`, `css/app.css` и встроенным скриптом `initNantucSplitters`, который перетаскивает `[data-resize]`-маркеры, меняя CSS-переменные `--left-w`, `--right-w`, `--main-h`, `--reg-h`.
- `Pages/LibCode.cs` содержит **три** исходника: `monitor_nanasm`, `commander_nanasm`, `snake_nc` - как и в Scratch, но `input_nanasm`/`halt_nanasm` отсутствуют (их роль выполняет `commander_nanasm`).
- `wwwroot/css/app.css` и `Pages/Home.razor.css` частично дублируют стили редактора Home; scoped `Home.razor.css` содержит тёмные переменные/раскладку, разделители, выводы и таблицу регистров, а `app.css` - глобальную базу, loading/error UI и адаптивные правила.

## API

Публичного API нет - это WAsm-приложение (`OutputType=Exe`, `Microsoft.NET.Sdk.BlazorWebAssembly`).

### `Program.cs` - WAsm-точка входа

```csharp
var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
await builder.Build().RunAsync();
```

Стандарт. Никакой кастомной логики - вся она на страницах.

### `Pages/Home.razor` - мультифайловый редактор и универсальный VM-раннер

Страница `@page "/"`, внедряет `IJSRuntime JS`. Состояние и UI:

| Область | Поля | Назначение |
|---|---|---|
| Файлы | `Files`, `SelectedFile`, `ShowNewFileInput`, `NewFileName` | список пользовательских файлов, выбор и форма нового файла; вложенный `EditorFile` хранит `Name`, `Content`, `IsMain` |
| Редактор | `CurrentContent`, `HighlightedCode` | двусторонняя привязка `oninput` к выбранному файлу; вычисляемый HTML подсветки вставляется как `MarkupString` |
| Выводы | `CompilerOutput`, `VmOutput`, `HasCompilerError`, `HasVmError`, `IsBusy` | два независимых `<pre>`, их цвет ошибки и блокировка запуска/дизассемблирования |
| Диагностика | `Registers` (`SnapshotRegisters?`), `ExitInfo` | таблица регистров после запуска и строка `exit-info` |
| Параметры запуска | `StartAddressText = "0x0"`, `StepLimitText = ""`, `ShowTimer = false` | значения, передаваемые в `LaunchOptions` |

`OnInitialized` создаёт только `main.nc` (помечен `main`) с `#include "print.nc"` и `print("Hello world from WAsm!")`; встроенные библиотеки в списке не показаны. Боковая панель добавляет не-main файл через форму (`Enter` = создать, `Escape` = отменить); пустые и совпадающие без учёта регистра имена игнорируются. Новый файл пуст и не становится `main`, пока не нажата "Сделать main", которая сбрасывает `IsMain` у остальных. Удалить можно только не-main файл; если удалён выбранный, выбирается первый в списке. Файлы живут только в памяти компонента. Редактор имеет событийный оверлей: прозрачная `<textarea id="codeEditor">` поверх `<pre id="codeHighlight">`, синхронизация прокрутки встроенным JS, `Tab` вставляет четыре пробела. Суффикс `.nanasm` (без учёта регистра) выбирает профиль Nanasm, любой другой суффикс - Nantuc C. `OnAfterRenderAsync(firstRender)` вызывает `initNantucSplitters("editorPage")`, включая перетаскивание разделителей файлов/параметров/вывода/регистров.

`TryParseStartAddress` отбрасывает необязательный `0x`, пустую строку считает адресом `0`, иначе разбирает hex (`ulong`). `TryParseStepLimit` пустую строку считает отсутствием лимита (`null`) и принимает только положительный десятичный `long`. Один и тот же `startAddress` передаётся в `Compile(baseAddress: ...)`, `TryLoadProgram(..., loadAddress: ...)` и `new LaunchOptions(startAddress, stepLimit, ShowTimer)`.

Основной конвейер (`ExecutePipelineAsync`, сокращённо до главных вызовов):

```csharp
using var host = VmHostFactory.CreateDefault();
host.Project.SaveFileInclude("io.nanasm", Libraries.io_nanasm);
host.Project.SaveFileInclude("print.nc", Libraries.print_nc);
host.Project.SaveFileInclude("alloc.nc", Libraries.alloc_nc);
host.Project.SaveFileInclude("bitops.nc", Libraries.bitops_nc);
host.Project.SaveFileInclude("heap.nanasm", Libraries.heap_nanasm);
host.Project.SaveFileInclude("imath.nc", Libraries.imath_nc);
host.Project.SaveFileInclude("ovf.nc", Libraries.ovf_nc);

var projectFile = Files.FirstOrDefault(f => f.IsMain) ?? Files.FirstOrDefault();
foreach (var file in Files)
{
    if (ReferenceEquals(file, projectFile))
        host.Project.SaveFileProject(file.Name, file.Content);
    else
        host.Project.SaveFileInclude(file.Name, file.Content);
}

var compilation = host.Project.Compile(baseAddress: startAddress, optimize: false);
if (!compilation.Success)
{
    var errors = compilation.Errors is { Count: > 0 }
        ? string.Join(Environment.NewLine, compilation.Errors)
        : "(ошибки не указаны)";
    return new PipelineResult(
        $"[ERROR] Компиляция не удалась:{Environment.NewLine}{errors}", "", true, false, null, null);
}
if (disassemble)
{
    return new PipelineResult(compilation.DisassembleToString(), "", false, false, null, null);
}

var vmState = host.Emulator.TryRegisterAsyncDevice(
    DeviceSpec.Create(RamSize.MB16, name: "ConsoleVM"), sector: 0, out int vmId);
if (vmState != IdState.Valid)
    return new PipelineResult($"[ERROR] register vm: {vmState.AsText}", "", true, false, null, null);

using var live = new LiveTextWriter();
var uartState = host.Emulator.TryRegisterDevice(
    new SynchronousIOStream(live, PortCharEncoding.Utf16), name: "console", sector: 1, out _);
if (uartState != IdState.Valid)
    return new PipelineResult($"[ERROR] register uart: {uartState.AsText}", "", true, false, null, null);

if (!host.Emulator.TryGetAsyncDeviceContext(vmId, out var vm))
    return new PipelineResult("[ERROR] Не удалось получить контекст ВМ.", "", true, false, null, null);
if (!vm.TryLoadProgram(compilation.Program!, loadAddress: startAddress, out var error))
    return new PipelineResult($"[ERROR] {error}", "", true, false, null, null);

using var pumpCts = new CancellationTokenSource();
var pumpTask = PumpUiAsync(live, pumpCts.Token);
ProcessorResult result;
try { result = await vm.Run(launchOptions); }
finally
{
    pumpCts.Cancel();
    try { await pumpTask; } catch (OperationCanceledException) { }
    VmOutput = live.Snapshot();
}
// далее: GetRegistersSnapshot(), BuildExitInfo(), сборка VmOutput с fault/UART
```

Особенности:
- **API компиляции:** `host.Project.Compile(baseAddress, optimize)` (расширение из `Nantuc.VmApplication.Extensions.Host`) сразу возвращает `CompilationResult`, без прежнего `CompileToIR(...).Build()`. Образец передаёт `optimize: false` и для запуска, и для дизассемблирования: готовых оптимизаторов пока нет, флаг оставлен на будущее.
- **Текущий API запуска/результата:** `LaunchOptions(StartAddress, StepLimit, ShowTimer)` - readonly record struct. `Run` (и `DebugRun`) теперь возвращают `ProcessorResult` = `(ProcessorFault Fault, TimeSpan Elapsed, long Steps)`. `Elapsed` измеряется только при включённом `ShowTimer`, а `Steps` возвращается из счётчика. Старые `TimeSimulationResult` и колбэки `OnLaunch`/`OnEnd` удалены из `LaunchOptions`/`DebugRun`/методов контекста; `Home.razor` определяет fault через `result.Fault.Status != BiosStatus.EndProgram`, а IP - через `result.Fault.InstructionPointer`.
- **Асинхронный CPU, синхронный UART:** `TryRegisterAsyncDevice` / `TryGetAsyncDeviceContext` дают `AsyncDeviceContext`; `await vm.Run(launchOptions)` использует непрерывный асинхронный раннер. `SynchronousIOStream(live, PortCharEncoding.Utf16)` пишет 16-битные символы `print` в `LiveTextWriter` (вложенный потокобезопасный `TextWriter` на `StringBuilder` + `lock`). `PumpUiAsync` ждёт 80 мс, берёт `Snapshot()` и через `InvokeAsync` записывает его в `VmOutput` до отмены; финальный снимок берётся в `finally`. Это кооперативная работа в UI-потоке Blazor, а не фоновый поток ВМ.
- **Раздельные выводы:** при успешной компиляции `CompilerOutput = "Компиляция успешна."`. VM fault (`result.Fault.Status != BiosStatus.EndProgram`) добавляет `VM fault: ... at IP=0x...` к выводу ВМ и включает `HasVmError`; текст UART дописывается после него. Исключение из `Run` превращается в `VM error: ...` с `HasVmError`; если текста UART и fault нет, вывод ВМ - `(пустой вывод)`. `HasCompilerError`/`HasVmError` выставляются явно, а не по префиксу текста; `IsBusy` сбрасывается в `finally`.
- **Регистры и `exit-info`:** после `Run` `GetRegistersSnapshot()` вызывается в `try/catch`; таблица в боковой панели перечисляет `SnapshotRegisters.Enumerate()` и рисует `regType.AsText` и `0x@(regValue.ToString("X16"))`. `BuildExitInfo` выводит `r0 = 0x... (...)` при наличии регистров, затем `status: <BiosStatus.AsText>`, добавляет `IP: 0x...` только для статуса, отличного от `EndProgram`, и дописывает `steps: <long>` и `elapsed: <F2> ms` только при `ShowTimer`. `Registers` и `ExitInfo` сбрасываются в начале каждого запуска/дизассемблирования.
- **Дизассемблирование:** `DisassembleAsync` использует тот же конвейер файлов/компиляции с `optimize: false`, `launchOptions: null`, `runVm: false`, `disassemble: true`; печатает `compilation.DisassembleToString()` в вывод компилятора и не регистрирует ВМ. Проверяются файлы и `StartAddress` (но не `StepLimit`). В панели ВМ остаётся текст о том, что ВМ не запускалась.
- **Заглушка Debug:** кнопка "Debug (в разработке)" всегда `disabled`; `DebugRun`/`RunStepMode`/`StepDebug` в Home не подключены.
- `IdState.Valid`/`IdState.AsText` и другие `AsText`-методы формируют диагностику; ошибки `GetRegistersSnapshot`, `TryLoadProgram` и `Run` обрабатываются так, что `IsBusy` не остаётся включённым.

**Подсветка синтаксиса.** Выбирается один из двух скомпилированных regex по суффиксу файла:

- `NantucCRegex`, группы: `comment` (`//...` и `/*...*/`), `string`, `directive` (`#include`), `control` (`VmHostProject.NantucCControlFlow`), `keyword` (`VmHostProject.NantucCKeyword`), `type` (`VmHostProject.NantucCTypeAndStorage`), `method` (идентификатор перед `(`), `number` (hex, binary, decimal). Цвета: comment `#6a9955`, string `#ce9178`, directive/control `#c586c0`, keyword `#569cd6`, type `#4ec9b0`, method `#dcdcaa`, number `#b5cea8`.
- `NanasmRegex`, группы: `comment` (`//...`), `string`, `directive` (`VmHostProject.NanasmDirectives`), `mnemonic` (`VmHostProject.NanasmMnemonics`), `opcodesize` (`VmHostProject.NanasmOpCodeSizes`), `register` (`VmHostProject.AsmRegisters`), `number`. Мнемоники - `#569cd6` bold, opcode sizes - `#4ec9b0`, регистры - `#9cdcfe`; отдельной группы вызовов/методов в этом профиле нет. Группа названа `opcodesize` (без дефиса), потому что `(?<opcode-size>...)` в .NET - выражение сбалансированной группы.

`HighlightedCode` прогоняет выбранный regex по `SelectedFile.Content`, экранирует `WebUtility.HtmlEncode` и промежутки, и совпадения, оборачивает цветные совпадения в `<span style="color:...">` и добавляет пробел для завершающего перевода строки. Значение пересчитывается на каждом рендере. Используемый фасад библиотеки: `VmHostProject.NantucCKeyword`, `NantucCControlFlow`, `NantucCTypeAndStorage`, `NanasmMnemonics`, `NanasmOpCodeSizes`, `NanasmDirectives` и `AsmRegisters`; `NanasmDirectives` содержит неэкранированные точки и может иногда давать ложные срабатывания.

### `Pages/Snake.razor` - игра

Страница `@page "/snake"`, `@implements IAsyncDisposable`, `@inject IJSRuntime JS`. Дополнительно подключается `@using Nantuc.VmApplication.Extensions.AsyncDeviceExtensions`.

Разметка выводит ссылку "Перейти назад" на `./`, `<canvas>` 32×16 (буфер 640×320) с оверлеем `GAME OVER`, кнопки **Start**/**Stop** (отключаются по `_running`), статус и счёт, а также экранную крестовину из четырёх кнопок. Кнопки крестовины отключены при `!_running` и вызывают `EnqueueInput` с теми же кодами, что и клавиатура; обёртка `div[tabindex="0"]` обрабатывает keydown и получает фокус.

Константы:

| Имя | Значение | Смысл |
|---|---|---|
| `W`, `H`, `Cell` | `32`, `16`, `20` | размер поля и клетки (canvas 640×320) |
| `FixedDtMs` | `150` | период тика змейки (6–7 FPS) |
| `FrameBudgetMs` | `8` | бюджет времени на итерацию игрового цикла |
| `StepChunk` | `1000` | инструкций за один `BatchStep` |
| `MaxStepsPerTick` | `200_000` | предохранитель от зависания VM |

Поля состояния:
- `_canvas`, `_focusHost` - `ElementReference` для JS и фокуса;
- `_js` - `IJSObjectReference` на `./js/snake.js`;
- `_host`, `_ctx` (`AsyncDeviceContext?`), `_monitor`, `_commander` - хост и устройства;
- `_cts`, `_loopTask` - жизненный цикл игрового цикла;
- `_input` - `ConcurrentQueue<byte>` для нажатий;
- `_frameBuffer`, `_hasNewFrame` - двойная буферизация кадра;
- `_score`, `_status`, `_running`, `_showGameOver`, `_disposed`.

`StartAsync`:
1. `_host = VmHostFactory.CreateDefault()`.
2. `SaveFileProject("snake.nc", LibCode.snake_nc)` и `SaveFileInclude` для `monitor.nanasm` и `commander.nanasm`.
3. `_frameBuffer = new byte[W*H]`, `_monitor = new MonochromeMonitor(W, H, OnFrameProduced)`, `_commander = new SnakeCommander()`.
4. `RegisterAsyncDevice(DeviceSpec.Create(ramSize: RamSize.MB16, name: "SnakeVM"), sector: 0)` - CPU/VM; `RegisterDevice(_monitor, name: "monitor", sector: 1)`, `RegisterDevice(_commander, name: "commander", sector: 2)`; `_ctx = GetAsyncDeviceContext(cpuId)` с проверкой на `null`.
   Используется **не `Try*` API** для регистрации CPU и старый `RegisterDevice` для monitor/commander, см. [Что исправить, п.2](#что-исправить).
5. `CompileToIR(baseAddress: 0, optimize: false).Build()`; при ошибке - `_status = "Compile: ..."`, сообщения `e.Message` соединяются через ` | `.
6. `TryLoadProgram`; при ошибке - `_status = "Load: ..."`.
7. **`_ctx.RunStepMode(startAddress: 0)`** - переводит CPU в step-режим, инструкции выполняются только через `BatchStep`.
8. `_running = true; _score = 0; _showGameOver = false;`, очистка устаревшего ввода, затем `_cts = new CancellationTokenSource(); _loopTask = GameLoopAsync(_cts.Token);`.
9. Статус `"Running - стрелки/кнопки, Q - стоп"`, запрос рендера и `await _focusHost.FocusAsync()` для клавиатуры.

`OnAfterRenderAsync(first)` импортирует `./js/snake.js` через `JS.InvokeAsync<IJSObjectReference>("import", ...)` в `_js`; пойманный `JSException` пишется в `Console.Error` (`Failed to load snake.js: ...`), а `_js` остаётся `null`.

`GameLoopAsync` - `Input -> Update -> FixedUpdate -> Render -> Sleep`:

```csharp
while (!ct.IsCancellationRequested && _running)
{
    long now = Environment.TickCount64;

    // 1. INPUT
    while (_input.TryDequeue(out byte key)) _commander!.SetInput(key);

    // 3. FIXED UPDATE
    if (now - lastTick >= (long)FixedDtMs)
    {
        lastTick = now;
        _commander!.SignalTick();

        int total = 0;
        while (total < MaxStepsPerTick && _running)
        {
            await _ctx!.BatchStep(StepChunk);
            total += StepChunk;
            if (_commander.ConsumeYielded()) break;   // VM сказала "кадр готов"
        }

        _score = _commander.Score;
        if (_commander.ConsumeGameOver())
        {
            _showGameOver = true;
            try { await Task.Delay(900, ct); } catch { break; }
            _showGameOver = false;
        }
    }

    // 4. RENDER
    if (_hasNewFrame && _js is not null && _frameBuffer is not null)
    {
        _hasNewFrame = false;
        string b64 = Convert.ToBase64String(_frameBuffer);
        await InvokeAsync(async () =>
        {
            try { await _js.InvokeVoidAsync("draw", _canvas, b64, W, H); }
            catch { /* component disposed */ }
            StateHasChanged();
        });
        lastFrame = now;
    }

    int sleep = Math.Max(1, FrameBudgetMs - (int)(Environment.TickCount64 - now));
    try { await Task.Delay(sleep, ct); }
    catch (OperationCanceledException) { break; }
}
```

`HandleKeyDown` - маппинг `e.Key` в код змейки (`ArrowUp=1`, `ArrowDown=2`, `ArrowLeft=3`, `ArrowRight=4`) с вызовом `EnqueueInput`; `q/Q/Escape` вызывают `StopAsync`. Крестовина вызывает тот же `EnqueueInput(1..4)`; `EnqueueInput` игнорирует ввод при `!_running`. `@onkeydown:preventDefault="true"` глушит дефолт для **всех** клавиш (см. [Что исправить, п.7](#что-исправить)).

`OnFrameProduced(byte[] fb, int w, int h)` - **синхронный** колбэк из `MonochromeMonitor.WritePort(REG_COMMAND, CMD_FLUSH)` (тот же поток). Копирует `fb` в `_frameBuffer` и ставит `_hasNewFrame = true`. Это и есть двойная буферизация: монитор передаёт свой живой `_fb` в колбэк, `Snake.razor` сразу копирует его, а JS-вызов читает `_frameBuffer` уже после копирования.

`StopAsync`:
- `_running = false`, отмена `_cts`, `await _loopTask`, `await _ctx.EndStepMode()`, `_host?.Dispose()`;
- обнуление полей и очереди ввода;
- `_status = "Stopped. Press Start."`.

`DisposeAsync` выставляет `_disposed = true`, вызывает `StopAsync()`, затем освобождает `_js`, если он был загружен.

### `Pages/SnakeCommander.cs` - порт управления

```csharp
public sealed class SnakeCommander : PortControlBase
{
    // Read (VM читает)
    public const byte R_INPUT      = 0x00; // 0..4, auto-consume
    public const byte R_TICK_READY = 0x01; // 0|1, auto-consume

    // Write (VM пишет)
    public const byte W_YIELD     = 0x00; // 1 = "кадр готов, управление вернулось"
    public const byte W_GAME_OVER = 0x02;
    public const byte W_SCORE     = 0x03;

    public void SignalTick();
    public void SetInput(byte key);       // игнорирует key == 0
    public bool ConsumeYielded();         // true -> сбрасывает флаг
    public bool ConsumeGameOver();
    public int  Score { get; }

    public override byte ReadPort(ulong offset)  => ...;
    public override void WritePort(ulong offset, byte value) => ...;
    public override void WakeProcessor() { }
}
```

- Регистрируется на `sector 2`. При дефолтном `DevicePortSize.B16` (`PortsOnDevice = 16 = 0x10`) база = `2 * 16 = 0x20`. Смещения `0x00..0x03` -> адреса `0x20..0x23` - совпадает с `commander_nanasm`.
- `R_INPUT` и `W_YIELD` - один и тот же offset `0x00`, но **разные направления** (чтение vs запись). В `SnakeCommander` это разведено через `ReadPort`/`WritePort`.
- `SetInput` намеренно не пишет `0` - "нет нажатия" и "нет нового нажатия" - разные состояния. Сброс `_pendingInput` происходит **на чтении** `R_INPUT` (`ConsumeInput`).
- `Score` - `int`, но `W_SCORE` - `byte`, поэтому счёт фактически ограничен `0..255` (см. [Что исправить, п.3](#что-исправить)).

### `Pages/MonochromeMonitor.cs` - монохромный монитор

```csharp
public sealed class MonochromeMonitor : PortControlBase
{
    public const int REG_CURSOR_X = 0;
    public const int REG_CURSOR_Y = 1;
    public const int REG_PIXEL    = 2;
    public const int REG_COMMAND  = 3;
    public const int REG_WIDTH    = 4;
    public const int REG_HEIGHT   = 5;
    public const int REG_FRAME    = 6;

    public const byte CMD_CLEAR = 1;
    public const byte CMD_FIRL  = 2;
    public const byte CMD_FLUSH = 3;
    public const byte CMD_HOME  = 4;

    public MonochromeMonitor(int width, int height, Action<byte[], int, int>? renderer = null);
    public int Width  { get; }
    public int Height { get; }

    public override byte ReadPort(ulong offset)  => ...;
    public override void WritePort(ulong offset, byte value) => ...;
    public override void WakeProcessor() { }
}
```

- `width`/`height` - 1..255, иначе `ArgumentOutOfRangeException`.
- Записи в `REG_CURSOR_X`/`REG_CURSOR_Y` ограничивают курсор диапазонами `0..Width-1`/`0..Height-1`; `CMD_CLEAR` очищает `_fb` и курсор, `CMD_FIRL` заполняет `_fb` последним `_pixel`, а `CMD_HOME` сбрасывает только курсор.
- `WritePort(REG_PIXEL, value)` пишет `value` в `_fb[_cy * Width + _cx]` и запоминает `_pixel`.
- `WritePort(REG_COMMAND, CMD_FLUSH)` вызывает `_renderer(_fb, Width, Height)` - колбэк получает **живой** `_fb`. В `Snake.razor` `OnFrameProduced` **сразу копирует** его в `_frameBuffer` (`Buffer.BlockCopy`), поэтому `snake.js` уже не видит гонку.
- `ReadPort(REG_FRAME)` - счётчик кадров (инкрементируется на `CMD_FLUSH`). `CMD_CLEAR` его **не** сбрасывает.
- Порты жёстко привязаны к `sector 1` + `B16` (база `0x10`).

### `Pages/LibCode.cs` - исходники для змейки

```csharp
public static class LibCode
{
    public const string monitor_nanasm;   // func_MonClear, func_MonFlush, func_MonPlot
    public const string commander_nanasm; // func_CmdWaitTick, CmdReadInput, CmdYield, CmdGameOver, CmdSetScore
    public const string snake_nc;      // #include monitor/commander + игра
}
```

`monitor_nanasm` (порты через `0x10..0x13`):
- `MonClear` - `OUT 1` в `0x13` (`CMD_CLEAR`), `OUT 4` (`CMD_HOME`).
- `MonFlush` - `OUT 3` в `0x13` (`CMD_FLUSH`).
- `MonPlot(r0=x, r1=y, r2=v)` - `OUT r0, 0x10` (`REG_CURSOR_X`), `OUT r1, 0x11` (`REG_CURSOR_Y`), `OUT r2, 0x12` (`REG_PIXEL`).

`commander_nanasm` (порты через `0x20..0x23`):
- `CmdWaitTick` - busy-poll `IN 0x21` (`R_TICK_READY`) пока не `1`.
- `CmdReadInput` - `IN 0x20` (`R_INPUT`) - consume-on-read.
- `CmdYield` - `OUT 1 -> 0x20` (`W_YIELD`).
- `CmdGameOver` - `OUT 1 -> 0x22` (`W_GAME_OVER`).
- `CmdSetScore(r0)` - `OUT r0 -> 0x23` (`W_SCORE`).

`snake_nc` - игра:
- состояние (`sx[256]`, `sy[256]`, `slen`, `dir`, `foodX`, `foodY`, `rngState`) - в **глобалах** (легаси от старого бага `FunctionGenerator.GenerateFunction`, см. `Nantuc.Samples.Scratch` [Особенная информация](../Nantuc.Samples.Scratch/README.ru.md#особенная-информация));
- `rng()` - LCG `state * 1103515245 + 12345`;
- `spawnFood`, `resetGame`, `render` - почти как в Scratch;
- `tick()` - `CmdReadInput`, поворот (с защитой от разворота), шаг, **wrap по краям 32×16**, проверка столкновения; при смерти **не** вызывает `resetGame`, возвращает `1` (чтобы Blazor успел показать кадр);
- `main()` - `resetGame(); render(); CmdYield(); while(1) { CmdWaitTick(); if (tick()) { render(); CmdGameOver(); CmdYield(); resetGame(); } else { render(); CmdYield(); } }`.

Обратите внимание: **нет `Halt()`**, ожидание тика - `CmdWaitTick()` через `R_TICK_READY`. Это позволяет `BatchStep` не "съедать" цикл вхолостую, а останавливаться по `ConsumeYielded`. См. [Особенная информация](#особенная-информация).

### `wwwroot/js/snake.js` - рендер кадра

```js
export function draw(canvas, b64, w, h) {
    if (!canvas || !b64) return;

    const bin = atob(b64);
    const ctx = canvas.getContext("2d");
    const cw = canvas.width / w;
    const ch = canvas.height / h;

    ctx.fillStyle = "#0a0a0a";
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    ctx.fillStyle = "#22ff44";
    for (let y = 0; y < h; y++) {
        const row = y * w;
        for (let x = 0; x < w; x++) {
            if (bin.charCodeAt(row + x) !== 0) {
                ctx.fillRect(x * cw + 1, y * ch + 1, cw - 2, ch - 2);
            }
        }
    }
}
```

- Сразу возвращается, если `canvas` или `b64` ложно. Иначе принимает base64-кодированный `_frameBuffer` (512 байт для 32×16), декодирует в строку `bin`, рисует прямоугольники 18×18 с отступом 1px.
- Не хранит ссылку на canvas между вызовами - canvas пересоздаётся Blazor'ом только при `@ref`-пересборке, что здесь не делается.
- `atob` - стандартный Web API, `charCodeAt` даёт `byte` (для 32×16 всегда `< 256`).

### `wwwroot/index.html` / `wwwroot/css/app.css` / `Pages/Home.razor.css`

- `index.html` - шаблон WAsm (`<html lang="ru">`, `<base href="/" />`) с loading-progress (`<svg class="loading-progress">` с двумя `<circle>`, `stroke-dasharray: calc(3.141 * var(--blazor-load-percentage) * 0.8)`) и `<div class="loading-progress-text">`; текст берётся из `var(--blazor-load-percentage-text)`.
- Он подключает scoped-стили `Nantuc.Samples.InWeb.styles.css` и глобальный `css/app.css`, содержит обычный плейсхолдер `<link rel="preload" id="webassembly" />` и `<script src="_framework/blazor.webassembly#[.{fingerprint}].js"></script>`, а также `#blazor-error-ui` для необработанных исключений Blazor.
- Встроенный скрипт определяет `window.initNantucSplitters(containerId)`: один делегированный `pointerdown`-обработчик на `#editorPage`, pointer capture на `[data-resize]` и обновление `--left-w` (140..480), `--right-w` (200..520), `--main-h` (260..900), `--reg-h` (90..600). `Home.razor` вызывает его при первом рендере.
- `css/app.css` содержит глобальную тёмную базу, loading/error UI Blazor и общие/резервные правила редактора и адаптивность. `Pages/Home.razor.css` - scoped-стили с CSS-переменными и тёмной раскладкой/редактором/разделителями/выводами/таблицей регистров Home; ниже 1000px разделители скрываются, а сетка становится одной колонкой.

## Примеры для API

**Запустить WAsm-демо:**

```bash
dotnet run
# затем откройте http://localhost:5227/         - Home
# и http://localhost:5227/snake                 - Snake
```

**Проверить Hello world на странице `/`:**

Код по умолчанию:

```c
#include "print.nc"

void main() {
    print("Hello world from WAsm!");
}
```

Нажмите "Скомпилировать и запустить" - `CompilerOutput` покажет `Компиляция успешна.`, а в панели "Вывод ВМ (UART/console)" появится `Hello world from WAsm!`. UTF-16-строка прошла через `print` -> `SynchronousIOStream` -> `LiveTextWriter` -> Blazor; таблица регистров и `exit-info` появляются после запуска.

**Изменить программу на `/`:**

Замените на:

```c
#include "print.nc"

void main() {
    print("Nantuc in WAsm");
}
```

и нажмите кнопку - получите `Nantuc in WAsm`.

**Сыграть в змейку:**

1. Откройте `/snake`, нажмите **Start** - начнётся компиляция `snake_nc`, затем `RunStepMode` и игровой цикл.
2. Управление: **стрелки** (Up/Down/Left/Right) или экранная крестовина, выход - **Q** / **Escape** или **Stop**.
3. **Stop** - остановит VM (`await EndStepMode()`) и освободит `_host`.
4. **Start** после Stop - новый `VmHost`, новая VM, счёт с 0.

**Добавить свой пример использования VM в браузере:**

Создайте `Pages/MyDemo.razor`:

```razor
@page "/my-demo"
@using Nantuc.Common
@using Nantuc.VmApplication
@using Nantuc.VmApplication.Emulator
@using Nantuc.VmApplication.Extensions.AsyncDeviceExtensions
@using Nantuc.VmApplication.Extensions.Emulator.IO
@using Nantuc.VmApplication.Extensions.Host
@using Nantuc.VmApplication.Extensions.StdLibraries

<button @onclick="RunAsync">Run</button>
<pre>@_out</pre>

@code {
    string _out = "";

    async Task RunAsync()
    {
        using var host = VmHostFactory.CreateDefault();
        host.Project.SaveFileProject("main.nc", "#include \"print.nc\"\nvoid main(){ print(\"hi\"); }");
        host.Project.SaveFileInclude("io.nanasm", Libraries.io_nanasm);
        host.Project.SaveFileInclude("print.nc", Libraries.print_nc);

        var vmState = host.Emulator.TryRegisterAsyncDevice(
            DeviceSpec.Create(RamSize.MB16, name: "VM"), sector: 0, out int vmId);
        if (vmState != IdState.Valid) { _out = $"register vm: {vmState.AsText}"; return; }

        using var wr = new StringWriter();
        var uartState = host.Emulator.TryRegisterDevice(
            new SynchronousIOStream(wr, PortCharEncoding.Utf16), "console", 1, out _);
        if (uartState != IdState.Valid) { _out = $"register uart: {uartState.AsText}"; return; }

        if (!host.Emulator.TryGetAsyncDeviceContext(vmId, out var vm)) { _out = "no async context"; return; }

        var res = host.Project.Compile(baseAddress: 0, optimize: false);
        if (!res.Success) { _out = string.Join("\n", res.Errors!); return; }
        if (!vm.TryLoadProgram(res.Program!, 0, out var error)) { _out = error; return; }

        ProcessorResult result = await vm.Run(new LaunchOptions(StartAddress: 0));
        _out = wr.ToString();
        if (result.Fault.Status != BiosStatus.EndProgram)
            _out += $"\nVM fault: {result.Fault.Status.AsText} at IP=0x{result.Fault.InstructionPointer:X}";
    }
}
```

Добавьте ссылку на страницу в `Pages/Home.razor` (`<a href="/my-demo">My demo</a>`).

Для непрерывного асинхронного запуска смотрите `Home.razor`: `TryRegisterAsyncDevice` + `TryGetAsyncDeviceContext` + `await vm.Run(launchOptions)` + насос `LiveTextWriter`/`PumpUiAsync`. Для ручного step-режима смотрите `Snake.razor`: `RegisterAsyncDevice` + `GetAsyncDeviceContext` + `RunStepMode` + `await _ctx.BatchStep(...)`.

**Добавить свой порт в монитор:**

1. В `Pages/MonochromeMonitor.cs` - новый `REG_*` и ветка в `ReadPort`/`WritePort`.
2. В `Pages/LibCode.cs` - обёртка в `monitor_nanasm` (учесть `sector 1 -> base 0x10`).
3. В `Pages/Snake.razor` - ничего, если порт читается/пишется только из VM.

## Приближенность модуля к пользователю

**Высокая** для "хочу показать Nantuc в браузере": две готовые страницы, мультифайловый редактор C/Nanasm с подсветкой синтаксиса, параметры запуска, дизассемблирование, раздельные выводы компилятора/ВМ, живой UART и регистры, живая игра с клавиатурой/крестовиной и JS-канвасом, безопасный `Try*` API в `Home.razor`.

**Средняя** для "хочу писать свои игры на Nantuc": `Snake.razor` - плотный пример, но с заметной спецификой - step-режим, кооперативный yield, `AsyncDeviceContext`, двойная буферизация кадра. Автору своей игры придётся разобраться, зачем `RunStepMode`/`await BatchStep`, а не `Run()`.

**Низкая** для "хочу изучить внутренности VM": этот сэмпл - про интеграцию, а не про архитектуру (для этого - `Nantuc.VmApplication`, `Nantuc.Compiler`, `Nantuc.Kernel`).

**Что стоит делать:**
- Запускать `dotnet run` и открывать обе страницы - они показывают два разных сценария.
- Для замедления змейки при отладке - увеличить `FixedDtMs` (например, с 150 до 300 мс). `FrameBudgetMs` задаёт паузу между итерациями игрового цикла, а не период тика змейки.
- Использовать `TryRegisterAsyncDevice`/`TryGetAsyncDeviceContext` для async CPU и `TryRegisterDevice` для портовых устройств в новом коде - как в `Home.razor`. Для старых вызовов `RegisterAsyncDevice`/`GetAsyncDeviceContext`, как в `Snake.razor`, хотя бы проверять id/результат получения контекста.
- Для непрерывного асинхронного исполнения использовать `await vm.Run(launchOptions)` и читать `result.Fault`, `result.Steps`, `result.Elapsed`; для `BatchStep` - `RunStepMode`.
- Передавать в `MonochromeMonitor` колбэк, **копирующий** `fb`, а не сохраняющий ссылку.

**Что не стоит делать:**
- Ждать, что `BatchStep` сам вернёт управление "когда надо" - надо проверять `ConsumeYielded()`.
- Менять `StepChunk`/`MaxStepsPerTick` без понимания, что `BatchStep` хотя и async, но выполняет чанк инструкций пачкой: слишком большой `StepChunk` заморозит UI, слишком маленький - увеличит накладные расходы.
- Полагаться на то, что `_commander.SetInput` доставит все нажатия между тиками - см. [Что исправить, п.6](#что-исправить).
- Использовать `RegisterDevice` без проверки результата - как в `Snake.razor.StartAsync` для monitor/commander; лучше `Try*` (см. [Что исправить, п.2](#что-исправить)).
- Ждать, что отключённая кнопка Debug вызовет `DebugRun` или пошаговую отладку, - это только заглушка.

## Особенная информация

### `RunStepMode` + `await BatchStep` + кооперативный yield

В браузере нет `Thread.Sleep`, `Console.ReadKey` и нет "фонового потока VM". Поэтому игра построена иначе, чем в `Nantuc.Samples.Scratch`:

- `_ctx.RunStepMode(0)` - VM **не выполняется**, пока не позовут `BatchStep`.
- `await _ctx.BatchStep(StepChunk)` - выполнить до `StepChunk` инструкций.
- `_commander.SignalTick()` - VM "разбужена": `CmdWaitTick()` увидит `R_TICK_READY = 1`.
- `_commander.ConsumeYielded()` - VM закончила тик: `CmdYield()` записала `W_YIELD = 1`.

Порядок в `GameLoopAsync`:
1. `SignalTick()` -> `R_TICK_READY = 1`.
2. Цикл `await BatchStep(1000)`, пока VM не сделает `CmdYield` или не наберётся `MaxStepsPerTick`.
3. `_score = _commander.Score` - после `ConsumeYielded`.
4. Если VM умерла и вызвала `CmdGameOver` - оверлей 900 мс.
5. Кадр (`_hasNewFrame`) отдаётся в JS.

**Важно:** между тиками VM **не выполняется**. Это и есть экономия CPU в браузере. `MaxStepsPerTick = 200_000` - предохранитель: если VM застряла в `while(1)` без `CmdYield`, цикл выйдет по лимиту и UI не зависнет.

### `AsyncDeviceContext` для CPU на обеих страницах

`Home.razor` использует безопасный непрерывный вариант:

- `TryRegisterAsyncDevice(DeviceSpec.Create(RamSize.MB16, name: "ConsoleVM"), sector: 0, out int vmId)`;
- `TryGetAsyncDeviceContext(vmId, out var vm)`;
- `vm.TryLoadProgram(..., loadAddress: startAddress, out var error)`;
- `ProcessorResult result = await vm.Run(launchOptions)`.

`Snake.razor` использует ручной step-вариант:

- `RegisterAsyncDevice(DeviceSpec.Create(RamSize.MB16, ...), sector: 0)`;
- `GetAsyncDeviceContext(cpuId)`;
- `_ctx.RunStepMode(startAddress: 0)`;
- `await _ctx.BatchStep(StepChunk)`;
- `await _ctx.EndStepMode()`.

При этом портовые устройства синхронные: `Home.razor` регистрирует `SynchronousIOStream` через `TryRegisterDevice`; `MonochromeMonitor` и `SnakeCommander` наследуются от `PortControlBase` и регистрируются через `RegisterDevice`. Обе страницы - смешанный сценарий: async CPU + sync портовые устройства.

### Двойная буферизация кадра

`MonochromeMonitor.WritePort(REG_COMMAND, CMD_FLUSH)` синхронно вызывает `_renderer(_fb, Width, Height)`. Если бы `Snake.razor` передавал `_fb` напрямую в `snake.js`, JS успел бы прочитать буфер, пока VM пишет следующий кадр. Поэтому:

- `OnFrameProduced` делает `Buffer.BlockCopy(fb, 0, _frameBuffer, 0, fb.Length)` и ставит `_hasNewFrame = true`;
- `GameLoopAsync` копирует `_frameBuffer` в base64 и передаёт в JS;
- JS работает уже с **копией**.

Это делает `MonochromeMonitor` безопасным при **синхронном** рендерере. Если завтра `renderer` станет асинхронным - контракт придётся менять (см. [Что исправить, п.10](#что-исправить)).

### Порты жёстко привязаны к `B16`

`monitor_nanasm` использует `0x10..0x13`, `commander_nanasm` - `0x20..0x23`. Это работает, пока `DevicePortSize.B16` (`PortsOnDevice = 0x10`):

- `sector 1` (monitor) -> база `0x10`;
- `sector 2` (commander) -> база `0x20`.

При смене `portsPerDevice` в `VmHostFactory.CreateDefault(...)` (например, на `B32`) база `sector 1` станет `0x20`, и `monitor_nanasm` начнёт писать в **sector 2** (commander) вместо монитора. Это хрупкое место, унаследованное от Scratch.

### `commander_nanasm`: `R_INPUT` и `W_YIELD` - один offset

В `SnakeCommander`:

- `ReadPort(0x00)` -> `ConsumeInput()` (читает `_pendingInput`, сбрасывает в 0);
- `WritePort(0x00, v)` -> если `v != 0`, `_yielded = true`.

Это позволяет `input_nanasm`/`commander_nanasm` использовать **один** адрес `0x20` и для чтения, и для записи. `OUT r0, r1` с `r1 = 0x20` никогда не путается с `IN r0, r1` с тем же `r1` - на шине разные операции.

### `SetInput` и "последнее нажатие выигрывает"

`_input` - `ConcurrentQueue<byte>`, но `SnakeCommander.SetInput` перезаписывает `_pendingInput`. `GameLoopAsync` перекладывает очередь в `SetInput` на каждой итерации, тогда как `CmdReadInput` забирает значение только на тике игры (`FixedDtMs`, 150 мс). Если до этого чтения из очереди извлечены два нажатия, второе затрёт первое. Для змейки это нормально (хотим "последнее направление"), но для более сложных игр - потеря ввода. См. [Что исправить, п.6](#что-исправить).

### Game Over: сброс **до** показа оверлея

В `snake_nc`:

```
if (tick()) {
    render();          // кадр аварии (голова уже на месте столкновения)
    CmdGameOver();     // _gameOver = true
    CmdYield();        // _yielded = true - Blazor увидит
    resetGame();       // _score = 0, змейка снова в (16,8)
}
```

`resetGame` вызывается **после** `CmdYield`. Это значит, что к моменту `ConsumeYielded` и `_score = _commander.Score` (в `GameLoopAsync`) VM **уже** сброшена: счёт уже 0. А `_showGameOver = true` покажет оверлей на 900 мс. За это время `GameLoopAsync` успеет сделать ещё ~6 тиков (900/150) - и новая игра уже будет идти. Игрок увидит: "GAME OVER" 900 мс, счёт 0, затем оверлей исчезает - а змейка уже сдвинулась на 6 клеток. Не баг, но UX-особенность. См. [Что исправить, п.4](#что-исправить).

### `Home.razor`: `RegexOptions.Compiled` в WAsm - no-op

Оба `NantucCRegex` и `NanasmRegex` объявлены с `RegexOptions.Compiled`. В WAsm (AOT) `Reflection.Emit` недоступен, поэтому `Compiled` игнорируется (используется интерпретатор). Для этого редактора приемлемо, но оптимизации скомпилированным regex нет. При желании - `RegexOptions.NonBacktracking` или source-generated `[GeneratedRegex]`.

### `Home.razor`: `async` Run и живой UART-насос

`RunAsync` теперь ожидает `vm.Run(launchOptions)` на `AsyncDeviceContext`, поэтому это уже не синхронный вызов `vm.Run()`, возвращающий `ProcessorFault`. Работа кооперативная, а не многопоточная: `AsyncDeviceContext.Step` периодически уступает через `Task.Yield()` (счётчик `AsyncDevice` использует маску `0xFFFF`), давая Blazor шанс обработать насос с шагом 80 мс и перерисовать UI. `PumpUiAsync` ждёт `Task.Delay(80, ct)` и через `InvokeAsync` копирует `LiveTextWriter.Snapshot()` в `VmOutput`; компиляция и подготовка по-прежнему выполняются в UI-потоке. Если программа завершилась раньше первого тика насоса, финальный `live.Snapshot()` в `finally` всё равно отдаёт полный текст UART. Это аналог змейки: непрерывный асинхронный `Run` вместо ручного `BatchStep`.

### `@onkeydown:preventDefault="true"` на `<div tabindex="0">`

Глушит **все** дефолтные действия клавиатуры, включая `Tab` (навигация), `F5` (обновление), `Ctrl+R` и т.п. См. [Что исправить, п.7](#что-исправить).

### `_focusHost.FocusAsync()` и потеря фокуса

`StartAsync` вызывает `FocusAsync()` на обёртке. Если пользователь кликнет вне игры, стрелки перестанут работать. Обработчика `@onfocusin`/`@onclick` для возврата фокуса нет. См. [Что исправить, п.8](#что-исправить).

## Что исправить

По убыванию серьёзности.

1. **`Snake.razor.StartAsync` / `DisposeAsync` теряют `_host` при ранних ошибках или исключениях.**
   Файл: `Pages/Snake.razor`. После `_host = VmHostFactory.CreateDefault()` ранние выходы при отсутствии контекста, ошибке компиляции или загрузки оставляют `_host` живым; `catch (Exception ex)` только выставляет `_running = false` и `_status`. Повторный Start перезаписывает `_host`, не освободив предыдущий. `DisposeAsync` ставит `_disposed = true`, затем вызывает `StopAsync()`, чья проверка `if (!_running) return;` в этом состоянии пропускает освобождение хоста.
   Фикс: централизованная очистка в `catch`/`finally` (освободить хост и обнулить поля), а освобождение при dispose не должно зависеть от `_running`.

2. **`Snake.razor` - CPU и портовые устройства регистрируются без проверки результата.**
   Файл: `Pages/Snake.razor`:
   ```csharp
   int cpuId = _host.Emulator.RegisterAsyncDevice(handle, sector: 0);
   _host.Emulator.RegisterDevice(_monitor, name: "monitor", sector: 1);
   _host.Emulator.RegisterDevice(_commander, name: "commander", sector: 2);
   _ctx = _host.Emulator.GetAsyncDeviceContext(cpuId);
   if (_ctx is null) { ... return; }
   ```
   `GetAsyncDeviceContext` проверяется на `null`, но результат `RegisterAsyncDevice` (`cpuId`) и оба результата `RegisterDevice` не проверяются. Если сектор занят, ошибка теряется или проявится позже как неочевидный сбой. Это отличается от `Home.razor`, где используются `TryRegisterAsyncDevice` / `TryGetAsyncDeviceContext` / `TryRegisterDevice` и `IdState.Valid`.
   Фикс: использовать `TryRegisterAsyncDevice`, `TryGetAsyncDeviceContext` и `TryRegisterDevice`, проверять их `IdState`/логический результат и показывать ошибку.

3. **`SnakeCommander.Score` - `int`, а `W_SCORE` - `byte`.**
   Файл: `Pages/SnakeCommander.cs`, `public int Score => _score;` и `case W_SCORE: _score = value; break;`. `value` - `byte`, поэтому отображаемый счёт ограничен `0..255`. Поле 32×16 = 512 клеток, змейка теоретически может набрать 509.
   Фикс: использовать два порта (`W_SCORE_LO`/`W_SCORE_HI`) с `lo | (hi << 8)` либо клампить/документировать однобайтовый диапазон.

4. **`Snake.razor.GameLoopAsync` - Game Over: новая игра уже идёт под оверлеем.**
   Файл: `Pages/Snake.razor`, блок `if (_commander.ConsumeGameOver()) { _showGameOver = true; try { await Task.Delay(900, ct); } catch { break; } _showGameOver = false; }`.
   `resetGame()` в `snake_nc` выполняется сразу после `CmdYield()`, и VM продолжает тикать в следующих итерациях `GameLoopAsync`. За 900 мс оверлея VM успевает сделать ~6 тиков.
   Фикс: на время `_showGameOver` **не** вызывать `_commander.SignalTick()` - тогда VM останется в `CmdWaitTick` до конца оверлея. Либо перенести `resetGame()` в `main` после следующего `CmdWaitTick`.

5. **`Snake.razor.GameLoopAsync` - при отмене во время Game Over `_showGameOver` не сбрасывается.**
   Файл: `Pages/Snake.razor`, `try { await Task.Delay(900, ct); } catch { break; }`. Если `ct` отменён во время Game Over, цикл выходит по `break` до `_showGameOver = false`. `StopAsync` оверлей не сбрасывает, поэтому он может остаться висеть до следующего `StartAsync`/перерендера.
   Фикс: `try { await Task.Delay(900, ct); } finally { _showGameOver = false; }` или сбрасывать `_showGameOver` в `StopAsync`.

6. **`SnakeCommander.SetInput` теряет промежуточные нажатия между тиками.**
   Файл: `Pages/SnakeCommander.cs`, `public void SetInput(byte key) { if (key != 0) _pendingInput = key; }`.
   За 150 мс пользователь может нажать 2–3 стрелки; `_input` (`ConcurrentQueue`) их сохранит, но `GameLoopAsync` дренирует очередь на каждой итерации цикла, вызывая `SetInput` на каждую; `SetInput` перезаписывает `_pendingInput`. В итоге `CmdReadInput` увидит только **последнее**.
   Фикс: либо `_pendingInputs` - очередь в `SnakeCommander` (с лимитом, чтобы не росла), либо в `GameLoopAsync` передавать только последнее нажатие (как сейчас, но **осознанно**), задокументировав "last wins". Для змейки это ОК, для RTS/файтинга - нет.

7. **`Snake.razor` - `@onkeydown:preventDefault="true"` глушит `Tab`/`F5`/`Ctrl+R`.**
   Файл: `Pages/Snake.razor`, `<div class="snake-wrap" tabindex="0" @onkeydown:preventDefault="true">`.
   Ломает доступность и дефолтные браузерные горячие клавиши.
   Фикс: убрать `preventDefault` с div и вызывать `e.preventDefault()` только для обработанных клавиш - но Blazor-событие не даёт `preventDefault` из C#; нужен JS-обработчик `keydown` с `preventDefault` только для `Arrow*`/обработанных клавиш, либо оставить как есть и задокументировать.

8. **`Snake.razor` - нет возврата фокуса после клика вне игры.**
   Файл: `Pages/Snake.razor`. `_focusHost.FocusAsync()` вызывается только в `StartAsync`; у обёртки есть `tabindex="0"`, но нет `@onclick`/`@onfocusin`. Кнопки крестовины находятся внутри той же обёртки, поэтому их события клавиатуры всплывают к ней, но клик по странице вне обёртки всё равно теряет фокус.
   Фикс: добавить `@onclick="_ => _focusHost.FocusAsync()"` на `.snake-wrap` (или `@onfocusin`) и/или `tabindex="-1"` на `<canvas>`.

9. **`Snake.razor` - ошибка загрузки `snake.js` только пишется в консоль.**
   Файл: `Pages/Snake.razor`, `OnAfterRenderAsync(first)` ловит `JSException` и вызывает `Console.Error.WriteLine("Failed to load snake.js: ...")`; `_js` остаётся `null`, повтора и видимого статуса нет. Игровой цикл ВМ всё равно стартует, но канвас остаётся пустым (`_hasNewFrame` сбрасывается только в ветке рендера, которая проверяет `_js is not null`).
   Фикс: показать ошибку в `_status`, повторять импорт и/или дождаться `_js` в `StartAsync`.

10. **`MonochromeMonitor` - `_renderer(_fb, Width, Height)` отдаёт живой буфер.**
    Файл: `Pages/MonochromeMonitor.cs`, `CMD_FLUSH`. В `Snake.razor` `OnFrameProduced` копирует - поэтому сейчас безопасно. Но контракт `Action<byte[], int, int>` этого не гарантирует.
    Фикс: XML-doc `/// <summary>Renderer must copy the buffer; it is reused on next flush.</summary>` или передавать копию (лишние 512 байт на кадр - незначительно).

11. **`Snake.razor.GameLoopAsync` - при остановленной VM крутятся пустые итерации `BatchStep`.**
    Файл: `Pages/Snake.razor`, `while (total < MaxStepsPerTick && _running) { await _ctx!.BatchStep(StepChunk); ... }`.
    Внутренний цикл `AsyncDevice.BatchStep` прекращается, как только `Processor.IsRunning` стал `false`, но `GameLoopAsync` всё равно прибавляет `StepChunk` к `total` и повторяет до `MaxStepsPerTick` - 200 пустых вызовов на тик после `HALT`.
    Фикс: проверять `_ctx.IsRunning` и выходить при `false` либо возвращать из `BatchStep` число реально выполненных шагов.

12. **`Snake.razor` - `OnFrameProduced` использует `_frameBuffer!` без проверки.**
    Файл: `Pages/Snake.razor`, `Buffer.BlockCopy(fb, 0, _frameBuffer!, 0, fb.Length)`. Сейчас безопасно (буфер инициализируется до `RunStepMode`), но `!` - потенциальный NRE при рефакторинге.
    Фикс: `if (_frameBuffer is null || _frameBuffer.Length < fb.Length) return;` - и при необходимости выделить подходящий буфер.

13. **`Snake.razor` - `_score`/`_showGameOver`/`_status` не `volatile`.**
    Файл: `Pages/Snake.razor`. В WAsm single-threaded - безопасно. При переносе на Server/Blazor Hybrid с фоновым потоком - гонка.
    Фикс (профилактически): либо задокументировать "single-threaded assumption", либо `volatile` / `lock`.

14. **`Snake.razor` - нет паузы.**
    Файл: `Pages/Snake.razor`. Только Start/Stop. "Пауза" реализуется как Stop+Start (пересоздание `VmHost` и VM, счёт теряется). Для отладки - неудобно.
    Фикс: остановить подачу сигналов циклу без освобождения хоста/контекста или добавить отдельную кнопку Pause/Resume.

15. **`Snake.razor` - `lastFrame` объявлен, но не используется.**
    Файл: `Pages/Snake.razor`, `long lastFrame = lastTick;` и `lastFrame = now;` в render-блоке. Мёртвый код.
    Фикс: удалить (или использовать для FPS-счётчика).

16. **`Home.razor` - один `StartAddress` используется для компиляции, загрузки и старта ВМ.**
    Файл: `Pages/Home.razor`. `TryParseStartAddress` передаёт `startAddress` в `Compile(baseAddress: startAddress, ...)`, `TryLoadProgram(..., loadAddress: startAddress, ...)` и `new LaunchOptions(startAddress, ...)`. Для стандартного сценария с нулевым адресом это удобно, но нельзя независимо задать адрес загрузки и старта (например, загрузить по `compilation.StartAdress` и запустить с другой точки входа).
    Фикс: разделить поля/параметры запуска либо выводить загрузку/старт из метаданных `CompilationResult`, задокументировав выбранную политику.

17. **`Home.razor` - кнопка Debug является только заглушкой.**
    Файл: `Pages/Home.razor`. `<button ... disabled title="В разработке">Debug (в разработке)</button>` никогда не вызывает `DebugRun` / `RunStepMode` / `StepDebug`. Текущий `DebugRun` есть в API и возвращает `ProcessorResult`, но в страницу не подключён.
    Фикс: реализовать UI отладки или убрать кнопку до реализации.

18. **`Home.razor` - нет семантической/файловой валидации сверх этапа компиляции.**
    Файл: `Pages/Home.razor`. `CreateFile` только обрезает пробелы в имени и проверяет совпадения без учёта регистра; placeholder предлагает `.nc|.nanasm`, но принимается любой непустой суффикс, а неизвестные суффиксы считаются Nantuc C. Флаг `main` - только выбор роли project-файла, а не доказательство, что в программе ровно одна `main()`; отсутствующая/дублирующаяся `main()` обнаруживается диагностикой компилятора. Профиль Nanasm получает только суффикс `.nanasm`.
    Фикс: валидировать расширение/имя, предупреждать о неподдерживаемых суффиксах и показывать диагностику компилятора для отсутствующей/дублирующейся `main` (семантическая проверка выходит за рамки этого regex-редактора).

19. **`Home.razor` - подсветка основана на regex и даёт ложные срабатывания.**
    Файл: `Pages/Home.razor`. В библиотечном regex `NanasmDirectives` неэкранированные точки в `.section`, `.byte` и т.п., поэтому токены вроде `Xsection` могут подсвечиваться. В профиле Nanasm нет группы вызовов/методов (она есть только в `NantucCRegex`), а строки/комментарии сопоставляются без полного контекста парсера.
    Фикс: исправить библиотечные regex или использовать токенизатор/парсер; для образца - задокументировать ограничение.

---

**Сравнение с `Nantuc.Samples.Scratch`:**

| Аспект | Scratch (консоль) | InWeb (браузер) |
|---|---|---|
| Исполнение VM | `ctx.Run()` (блокирующее) | Home: `await vm.Run(launchOptions)` (непрерывное асинхронное); Snake: `RunStepMode` + `await BatchStep` (кооперативное) |
| Контекст VM | `DeviceContext` | `AsyncDeviceContext` |
| Ожидание тика | `Halt()` + `WakeProcessor` | `CmdWaitTick()` (busy-poll через порт) |
| Ввод | `portBus.WritePort(0, code)` (loopback) | `SnakeCommander` на `sector 2` |
| Рендер | ANSI в `Console` | `snake.js` + `<canvas>` (JS Interop) |
| Буферизация кадра | нет (ANSI сразу) | Snake: двойная (`_fb` -> `_frameBuffer` -> JS); Home: снимки `LiveTextWriter` в панель ВМ |
| Регистрация CPU | `RegisterDevice` + `!` (легаси) | Home: `TryRegisterAsyncDevice` + `TryGetAsyncDeviceContext`; Snake: `RegisterAsyncDevice` + `GetAsyncDeviceContext` |
| Регистрация портов | `RegisterDevice` + `!` | Home - `Try*`; Snake - `RegisterDevice` без `Try*` |
| Таймер | `System.Threading.Timer` | Snake: `Task.Delay` в игровом цикле; Home: `Task.Delay` с шагом 80 мс в UART-насосе |
| `Halt` | есть (`halt_nanasm`) | нет (`commander_nanasm`) |
| `keyboard.nanasm` | есть (не используется) | нет (ввод через `SnakeCommander`) |

Оба сэмпла - про одну и ту же игру, но с **разными транспортными слоями**. Scratch полезен как "как быстро запустить VM в консоли", InWeb - как "как встроить VM в браузерный UI".
