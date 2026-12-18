# Nantuc.Samples.Scratch - README

> Песочница для экспериментов на платформе Nantuc: тест аллокатора (`Program.cs`), игра "Змейка" с монохромным монитором и клавиатурой (`SnakeGame/`), встроенные исходники Nantuc `monitor.nanasm` / `input.nanasm` / `halt.nanasm` / `snake.nc` (`SnakeGame/LibCode.cs`).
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

`Nantuc.Samples.Scratch` - это **набор экспериментов** (scratchpad), а не один пример. В проекте живут два независимых сценария, переключаемых аргументом командной строки:

1. **Игра "Змейка"** - запускается флагом `-snake <period>` (например, `dotnet run -- -snake 150`). Класс `SnakeGameOnNantuc` создаёт `VmHost`, регистрирует `MonochromeMonitor` (32×16) на `sector 1`, VM на `sector 0`, компилирует `LibCode.snake_nc` (включает `monitor.nanasm`, `input.nanasm`, `halt.nanasm`), запускает VM. Игра крутится в бесконечном цикле `while (1) { Halt(); tick(); render(); }`; `Timer` каждые `period` мс будит процессор (`portBus.WakeProcessor(0)`), клавиатура читается в фоновом потоке и пишется в `portBus.WritePort(0, code)`.
2. **Тест аллокатора** - запускается по умолчанию (без аргументов или если аргументы не `-snake <положительный period>`). Он вызывает `host.RunAndKeep(...)` с `source1`: компилирует Nantuc C-программу (`alloc`/`free` через `Libraries.alloc_nc`), регистрирует VM через `DeviceSpec.Create`, запускает её с UTF-8-выводом в `Console.Out`, печатает диагностику при неудаче, снимает регистры и дизассемблирует RAM через `StringDisassembler`. Программа возвращает `1..7` для разных провалов и `10` для успеха в `r0`; `Program.cs` печатает `r0`, но не проверяет, что он равен 10.

**Как запустить:**

```bash
# Игра (150 мс на тик)
dotnet run -- -snake 150

# Тест аллокатора
dotnet run
```

Также есть профиль `Game` в `Properties/launchSettings.json` (`-snake 150`), так что из IDE достаточно выбрать его - `dotnet run --launch-profile Game`.

Проект показывает, как из `VmApplication` + `Extensions` собирается **настоящая игра**: несколько устройств на port-шине, фоновый ввод, таймер-тикер, ANSI-рендер в консоль, HALT/WAKE для энергоэффективного game loop.

## Дерево локального проекта

Namespace `Nantuc.Samples.Scratch` (корень) + `Nantuc.Samples.Scratch.SnakeGame` (вложенная папка):

```
Nantuc.Samples.Scratch/
├── Nantuc.Samples.Scratch.csproj   # net10.0, Exe, ref -> VmApplication.Extensions
├── Program.cs                       # top-level: диспатч -snake + тест аллокатора
├── Properties/
│   └── launchSettings.json          # профили Default / Game (-snake 150) / WSL
└── SnakeGame/
    ├── KeyboardDevice.cs            # IPortController: 2 порта (REG_KEY, REG_HAS_NEW)
    ├── LibCode.cs                   # const string: monitor_nanasm, input_nanasm, halt_nanasm, snake_nc
    ├── MonochromeMonitor.cs         # IPortController: 32×16 framebuffer, 7 портов
    └── SnakeGameOnNantuc.cs         # SnakeGameOnNantuc(period).Run() - запуск змейки
```

Замечания по организации:
- `Program.cs` - top-level statements с CLI-диспатчем: `-snake <period>` -> `SnakeGameOnNantuc`, иначе - тест аллокатора. Для проекта-песочницы это ок, но при росте экспериментов стоит вынести каждый в отдельный `Sample*.cs` с явным `public static void Run()`.
- `KeyboardDevice.cs` в текущей версии **не используется** `SnakeGameOnNantuc` - ввод идёт через `portBus.WritePort(0, code)` (loopback в собственное IO-окно `Device`). См. [Что исправить, п.6](#что-исправить).

## API

Публичного API нет - это `Exe`. Ниже - состав экспериментов.

### `Program.cs` - CLI-диспатч и тест аллокатора

Top-level statements. Первый блок - диспатч:

```csharp
if (args.Length >= 2 && args[0] == "-snake")
{
    int period = int.TryParse(args[1], out int res) && res > 0 ? res : 200;
    var game = new SnakeGameOnNantuc(period);
    game.Run();
    return;
}
```

Если `-snake` не передан (или аргумент один), выполняется тест аллокатора:

| Шаг | Что делает |
|---|---|
| `source1` | Nantuc C: `#include "alloc.nc"`, `int main()` со сценариями alloc/free, `return s` (10 при успехе) |
| `using var host = VmHostFactory.CreateDefault();` | `RamFileService` + дефолтная port-шина (`PortSize.KB64`, `DevicePortSize.B16`) |
| `host.Project.SaveFileInclude("heap.nanasm", Libraries.heap_nanasm)` | asm-lib (хелперы bump + free-list) в `IncludePath` |
| `host.Project.SaveFileInclude("alloc.nc", Libraries.alloc_nc)` | C-lib (first-fit аллокатор) в `IncludePath` |
| `host.RunAndKeep(source: source1, lang: SourceLanguage.NantucC, ram: RamSize.KB128, optimize: true, deviceName: "ConsoleVM", sector: 0, output: Console.Out, encoding: PortCharEncoding.Utf8)` | Компилирует `source1` через `CompileToIR(source, 0, optimize, lang).Build()`, регистрирует VM (`DeviceSpec.Create(ram, name: deviceName)`, 128 KiB RAM, дефолтная политика fault'ов) на `sector 0`, регистрирует `QueuedIOStream(output, encoding)` с именем `"ConsoleVM-console"` на `sector 1`, загружает по адресу 0 и запускает с `new LaunchOptions(StartAddress: 0)` |
| `if (outcome.Device is null)` | провал компиляции/регистрации/получения контекста/загрузки: печатает `outcome.Diagnostics` и выходит |
| `if (!outcome.Success)` | `RunOutcome.Success` - это `FaultInfo.Status == BiosStatus.EndProgram`; печатает `outcome.Diagnostics` и продолжает к дампу регистров/RAM |
| `outcome.Device.GetRegistersSnapshot()` | Дамп `r0..r5`, `rSP`, `rHP` |
| `GetRamAsNewArray(0, (nuint)hpPrt)` + `StringDisassembler.Disassemble(ramSnap, outcome.Compilation.CodeSize)` | Дизасм RAM от 0 до текущего `rHP`; `outcome.Compilation` - это `CompilationResult` |

`RunAndKeep` - extension из `Nantuc.VmApplication.Extensions.Host`, возвращающий `RunOutcome(Device, DeviceId, Compilation, StepCount, Success, Diagnostics, FaultInfo)`. Он компилирует `source1` напрямую (вызова `SaveFileProject` нет), внутри использует `TryRegisterDevice`/`TryGetDeviceContext` и снимает UART с регистрации до возврата; VM остаётся зарегистрированной (`DeviceId`), поэтому `outcome.Device` можно исследовать дальше.

`source1` возвращает `int` (`return s;` - 10 при успехе), но `Run()` возвращает `ProcessorResult`, а код возврата лежит в `r0`. `RunAndKeep` выставляет `Success` только по `result.Fault.Status == BiosStatus.EndProgram`, а не по `r0`. `Program.cs` печатает `r0` в дампе регистров, но **не проверяет**, что он равен 10. См. [Что исправить, п.3](#что-исправить).

### `SnakeGame/SnakeGameOnNantuc` - запуск змейки

```csharp
public class SnakeGameOnNantuc(int period = 200)
{
    private readonly StringBuilder sb = new();
    private readonly int _period = period;

    public void Run();
    private void RenderToConsole(byte[] fb, int w, int h);
}
```

Последовательность в `Run()`:

1. `VmHostFactory.CreateDefault()`.
2. `SaveFileProject("snake.nc", ...)` / `SaveFileInclude` для `monitor.nanasm`, `halt.nanasm`, `input.nanasm`.
3. `MonochromeMonitor(32, 16, RenderToConsole)`.
4. `DeviceSpec.Create(ramSize: RamSize.MB16, name: "SnakeVM")` -> `RegisterDevice(handle, sector: 0)`.
5. `RegisterDevice(monitor, name: "monitor", sector: 1)`.
6. `GetDeviceContext(deviceId)!`.
7. `CompileToIR(0, optimize: false).Build()`, `TryLoadProgram`.
8. `inputThread` (background): опрашивает `Console.KeyAvailable`, затем `Console.ReadKey(intercept: true)` -> стрелки в `1..4`, `Q`/`Escape` -> `running = false; ctx.Stop()`. Пишет `portBus.WritePort(0, code)`.
9. `Timer(..., null, 200, _period)` - `portBus.WakeProcessor(0)` каждые `_period` мс (первый тик через 200 мс), только пока `running`.
10. `ctx.Run()` (блокируется до `Stop` и возвращает `ProcessorResult`, который игнорируется).
11. `finally` - `running = false`, курсор видим, ANSI-reset, курсор на строку 18.

**По сравнению с аллокатор-тестом:** оба сценария полагаются на дефолтную `IProcessorPolicy.Default` из `DeviceSpec.Create` (явная политика не передаётся): она продолжает работу только при `fault.Status == BiosStatus.Success`, поэтому любой другой статус, включая `EndProgram`, останавливает VM. Аллокаторный путь (`RunAndKeep`) смотрит на `FaultInfo.Status`, заполняет `Success`/`Diagnostics` и получает `ProcessorResult`; змейка отбрасывает `ProcessorResult`, возвращённый `ctx.Run()`, поэтому fault VM просто останавливает цикл без логирования.

### `SnakeGame/MonochromeMonitor` - монохромный дисплей 32×16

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

    public int Width { get; }
    public int Height { get; }

    public override byte ReadPort(ulong offset);
    public override void WritePort(ulong offset, byte value);
    public override void WakeProcessor();
}
```

- `width`/`height` - 1..255, иначе `ArgumentOutOfRangeException`.
- Внутри - `byte[] _fb` (`width * height`), курсор `_cx`/`_cy`, `_pixel`, `_frame`.
- `ReadPort`/`WritePort` маскируют offset через `0x0F` (7 регистров, 0..6, в 16-байтном секторе); `ReadPort(REG_CURSOR_X/Y)` возвращает курсор, `ReadPort(REG_WIDTH/HEIGHT)` - `Width`/`Height`.
- `WritePort(REG_PIXEL, value)` пишет `value` в `_fb[_cy * Width + _cx]` и запоминает `_pixel`.
- `CMD_CLEAR` очищает `_fb` и сбрасывает курсор; `CMD_FIRL` заполняет `_fb` значением `_pixel`; `CMD_HOME` сбрасывает курсор.
- `WritePort(REG_COMMAND, CMD_FLUSH)` вызывает `_renderer(_fb, Width, Height)` - колбэк получает **ссылку на живой буфер** (не копию). Если рендерер долго работает, а VM пишет - data race.
- `ReadPort(REG_FRAME)` - для синхронизации рендера с VM (номер кадра).

`SnakeGameOnNantuc.RenderToConsole` - рендерер, рисующий `fb` через ANSI (`\x1b[H` + `██`/`  `), плюс подсказку `Arrows=move Q=quit`.

### `SnakeGame/KeyboardDevice` - клавиатура (не используется)

```csharp
public sealed class KeyboardDevice : PortControlBase
{
    public const byte REG_KEY      = 0x00;
    public const byte REG_HAS_NEW  = 0x01;

    public const byte KEY_NONE  = 0;
    public const byte KEY_UP    = 1;
    public const byte KEY_DOWN  = 2;
    public const byte KEY_LEFT  = 3;
    public const byte KEY_RIGHT = 4;

    public void Press(byte key);
    public override byte ReadPort(ulong offset);
    public override void WritePort(ulong offset, byte value);
    public override void WakeProcessor();
}
```

- `Press(key)` - записывает `_key = key; _hasNew = true`.
- `ReadPort(REG_KEY)` -> `_key`. `ReadPort(REG_HAS_NEW)` -> `1` если новое нажатие, `0` иначе (consume-on-read).
- `WritePort(REG_KEY, 0)` - сброс `_key = 0` (только когда offset равен `REG_KEY`, а значение `0`).
- В текущем `SnakeGameOnNantuc` **не регистрируется**: ввод идёт напрямую через `portBus.WritePort(0, code)` в loopback-окно `Device`. См. [Особенная информация](#особенная-информация).

### `SnakeGame/LibCode` - исходники

```csharp
public static class LibCode
{
    public const string monitor_nanasm;   // func_MonClear, func_MonFlush, func_MonPlot
    public const string input_nanasm;     // func_ReadKey (читает порт 0, сбрасывает в 0)
    public const string halt_nanasm;      // func_Halt (HALT; RET)
    public const string snake_nc;      // #include monitor/input/halt + сама игра
}
```

`monitor_nanasm` (порты монитора через `0x10..0x13`):
- `MonClear` - `OUT 1` в порт `0x13` (`CMD_CLEAR`), затем `OUT 4` (`CMD_HOME`).
- `MonFlush` - `OUT 3` в `0x13` (`CMD_FLUSH`).
- `MonPlot(r0=x, r1=y, r2=v)` - `OUT r0, 0x10` (`REG_CURSOR_X`), `OUT r1, 0x11` (`REG_CURSOR_Y`), `OUT r2, 0x12` (`REG_PIXEL`).

`input_nanasm` (`func_ReadKey`):
```
LDI r1, 0x00;
IN  r0, r1;          // читаем порт 0x00
LDI r3, 0x00;
CMP r0, r3;
JZ  no_key;
MOV r3, r0;          // сохранили код
LDI r0, 0x00;
LDI r1, 0x00;
OUT r0, r1;          // записали 0 в порт 0 (сброс)
MOV r0, r3;          // вернули код
no_key:
RET;
```

`snake_nc` - игра:
- Состояние (`sx[256]`, `sy[256]`, `slen`, `dir`, `foodX`, `foodY`, `rngState`) - в **глобалах**, не в локалах. Это легаси от бага кодогенератора (см. [Особенная информация](#особенная-информация)); баг исправлен, миграция в локалы - задача следующей итерации.
- `rng()` - LCG `rngState * 1103515245 + 12345`, возвращает `(rngState >> 16) & 0x7FFF`.
- `spawnFood` - пытается `rng() % 32`, `rng() % 16`, пока не попадёт в свободную клетку.
- `resetGame` - `slen = 3`, `dir = 4` (вправо), `sx[0..2] = 16,15,14`, `sy = 8`, `rngState = 12345`.
- `render` - `MonClear`, рисует еду, рисует змейку, `MonFlush`.
- `tick` - `ReadKey`, меняет `dir` (с защитой от разворота на 180°), сдвигает голову, wrap по краям (32×16 тороид), проверяет столкновение с собой -> `resetGame`, иначе сдвиг хвоста, `slen++` если съел еду.
- `main` - `resetGame(); render(); while (1) { Halt(); tick(); render(); }`.

`Halt()` - `HALT; RET`. Процессор уходит в сон, тикер будит его через `portBus.WakeProcessor(0)`.

## Примеры для API

**Запустить змейку через CLI:**

```bash
dotnet run -- -snake 150       # 150 мс на тик
dotnet run -- -snake 100       # 100 мс на тик (10 FPS, сложнее)
dotnet run -- -snake 50        # 50 мс на тик (20 FPS, ещё сложнее)
```

**Запустить змейку из кода:**

```csharp
using Nantuc.Samples.Scratch.SnakeGame;

new SnakeGameOnNantuc(period: 200).Run();
```

**Добавить монитор в свой пример:**

```csharp
using Nantuc.Common;
using Nantuc.Samples.Scratch.SnakeGame;
using Nantuc.VmApplication;

var monitor = new MonochromeMonitor(64, 32, (fb, w, h) =>
{
    for (int y = 0; y < h; y++)
    {
        for (int x = 0; x < w; x++)
            Console.Write(fb[y * w + x] != 0 ? '#' : '.');
        Console.WriteLine();
    }
});

using var host = VmHostFactory.CreateDefault();
var vmState = host.Emulator.TryRegisterDevice(DeviceSpec.Create(RamSize.MB16, name: "VM"), sector: 0, out _);
var monitorState = host.Emulator.TryRegisterDevice(monitor, name: "monitor", sector: 1, out _);
if (vmState != IdState.Valid || monitorState != IdState.Valid) return;
// ... компиляция и загрузка программы, которая пишет в порты 0x10..0x16
```

**Тест аллокатора с проверкой кода возврата:**

```csharp
// в Program.cs после host.RunAndKeep(...):
if (outcome.Device is null)
{
    foreach (var diag in outcome.Diagnostics) Console.Error.WriteLine(diag);
    return;
}

var deviceCtx = outcome.Device;
var regs = deviceCtx.GetRegistersSnapshot();
ulong ret = regs[RegType.r0];
if (ret != 10)
{
    Console.Error.WriteLine($"Allocator test FAILED: r0={ret} (expected 10)");
    return;
}
Console.WriteLine("Allocator test PASSED");
```

## Приближенность модуля к пользователю

**Средняя.** Это песочница, но она ближе к "конечному продукту", чем `Nantuc.Samples.Minimal`: здесь есть играбельная змейка, устройства (монитор, клавиатура), фоновый ввод, таймер. Автору собственных игр/демо - прямой пример; автору ядра - тест-полигон для новых фич.

**Что стоит делать:**
- Перед запуском змейки - убедиться, что терминал поддерживает ANSI (`\x1b[H`). Windows Terminal - да, старый `cmd.exe` - нет.
- Запускать `dotnet run -- -snake <period>` (или профиль `Game` из `launchSettings.json`).
- Для отладки змейки - увеличить `period` (медленнее, проще ловить баги). Аллокатор-тест не использует свой UART: передача `output: Console.Out` в `RunAndKeep` лишь создаёт лишний `QueuedIOStream`.

**Что не стоит делать:**
- Регистрировать `KeyboardDevice` и одновременно писать в `portBus.WritePort(0, ...)` - двойной ввод.
- Менять адреса портов монитора (`0x10..0x13`) в `LibCode.monitor_nanasm` без пересчёта `DevicePortSize` (см. [Особенная информация](#особенная-информация)).
- Ожидать, что `ctx.Run()` вернётся сам - змейка работает в `while (1)`, выход только через `Q`/`Escape` (которые вызывают `ctx.Stop()`).
- Запускать змейку в CI/headless - `Console.KeyAvailable`/`Console.ReadKey` бросят `InvalidOperationException` при перенаправленном вводе.

## Особенная информация

### Змейка и баг кодогенератора

`LibCode.snake_nc` держит **всё состояние в глобалах** (`sx`, `sy`, `slen`, `dir`, `foodX`, `foodY`, `rngState`). Это легаси от бага `FunctionGenerator.GenerateFunction` (`[Nantuc.Compiler](../../src/Nantuc.Compiler/README.ru.md)`): несимметричный push/pop регистров калечил callee-saved регистры при 3–4 локальных переменных.

**Баг исправлен.** Поэтому `rng()`, `occupied()`, `spawnFood()`, `tick()`, `render()` **могли бы** использовать локалы. Текущий код ещё не мигрирован - это задача следующей итерации. При написании новых сэмплов с 3+ локалами в функции можно не бояться. С тех пор ABI/аллокация регистров изменились: домашние регистры - `r0..r21`, scratch-роли - `r22..r27`, а с 0.44 leaf-функции больше не сохраняют/восстанавливают регистры в прологе/эпилоге (см. [CHANGELOG](../../CHANGELOG.ru.md), 0.44.0 и `[Unreleased]`).

### Ввод: loopback в собственное IO-окно `Device`

`SnakeGameOnNantuc` **не** регистрирует `KeyboardDevice` на отдельном sector. Вместо этого:

- `portBus.WritePort(0, code)` - пишет в `DeviceCore.IoMemory[0]` (VM сама зарегистрирована на `sector 0`, `Device` реализует `IPortController`, `ResolveAddress(0)` -> `_devices[0]` = `Device`, `Device.WritePort(0, code)` -> `DeviceCore.WritePort`).
- `input_nanasm` делает `IN r0, r1` с `r1 = 0x00` -> `portBus.ReadPort(0)` -> `Device.ReadPort(0)` -> возвращает `IoMemory[0]`.

То есть **VM - сама себе клавиатура через собственное IO-окно**. Это работает, потому что `Device` зарегистрирован и в `ManagerDevices` (как VM), и в `PortBus._devices` (как `IPortController`). Но:

- `KeyboardDevice` остаётся мёртвым кодом.
- `portBus.WritePort(0, code)` возвращает `BiosStatus` (`NullDeviceOutput` если сектор 0 не зарегистрирован) - `SnakeGameOnNantuc` игнорирует результат. Если VM не зарегистрирована на sector 0, ввод молча теряется.
- `IN` в `input_nanasm` читает и сразу сбрасывает (`OUT r0, r1` с `r0=0`). Если два нажатия придут между чтениями VM - второе затрёт первое.

### Тороид 32×16 и порты монитора

`snake_nc` использует wrap по краям (`nx < 0 -> 31`, `nx > 31 -> 0`, `ny < 0 -> 15`, `ny > 15 -> 0`) - змейка телепортируется на противоположный край. Классический Snake, не баг.

Порты монитора в `monitor_nanasm`: `0x10` (CURSOR_X), `0x11` (CURSOR_Y), `0x12` (PIXEL), `0x13` (COMMAND). При дефолтном `DevicePortSize.B16` (`PortsOnDevice = 16 = 0x10`) `sector 1` начинается с `1 * 16 = 0x10`. Если поменять `portsPerDevice` в `CreateDefault` (например, на `B32`), база `sector 1` станет `0x20`, и все `OUT r0, 0x10` попадут в **sector 0** (VM саму себя), а не в монитор. Это хрупкое место, привязанное к дефолтному `DevicePortSize`. См. [Что исправить, п.8](#что-исправить).

### `QueuedIOStream` в аллокатор-тесте - создаётся, но не используется

`Program.cs` сам не конструирует `QueuedIOStream`: он передаёт `output: Console.Out, encoding: PortCharEncoding.Utf8` в `RunAndKeep`, который создаёт `new QueuedIOStream(output, encoding)` и регистрирует его на `sector + 1` (= `1`) под именем `"ConsoleVM-console"`. `source1` (allocator test) **не пишет** в порты - только `alloc`/`free`/`Store64`/`Load64` - поэтому вывода нет. `RunAndKeep` снимает поток с регистрации до возврата, так что утечки нет; для теста аллокатора он просто лишний.

### `hpPrt` - опечатка в `Program.cs`

В `Program.cs` переменная называется `hpPrt` (лишняя `r`):
```csharp
var hpPrt = regs[RegType.rHP];
var ramSnap = deviceCtx.GetRamAsNewArray(0, (nuint)hpPrt);
```
Функционально не влияет, но стоит переименовать в `hpPtr`.

### ANSI и `Console`

`SnakeGameOnNantuc.RenderToConsole` использует `\x1b[H` (home) и `\x1b[0m` (reset). `Console.CursorVisible = false` - работает не во всех терминалах (в некоторых бросает `IOException`, но код не ловит). `Console.KeyAvailable`/`Console.ReadKey` - в headless/redirected могут бросить. `SnakeGameOnNantuc` не проверяет `Console.IsInputRedirected`/`Console.IsOutputRedirected`.

### `KeyboardDevice` - мёртвый код

`KeyboardDevice.Press(byte key)` публичный, но нигде не вызывается. `SnakeGameOnNantuc` пишет напрямую в `portBus.WritePort(0, code)`. Класс оставлен как задел на будущее (или как альтернатива loopback-подходу). Если будете регистрировать его - не забудьте, что `ReadPort(REG_KEY)` возвращает `_key` без сброса, а `ReadPort(REG_HAS_NEW)` - consume-on-read. В `input_nanasm` сброс делается вручную (`OUT r0, r1` с `r0 = 0`), что с `KeyboardDevice` было бы избыточно.

### Ограничения платформ

- **`net10.0`**, без `AllowUnsafeBlocks` - модуль не трогает нативную память.
- **`Console.KeyAvailable`/`Console.ReadKey`** - только в интерактивном терминале. В WAsm/CI/headless - `InvalidOperationException`.
- **`Console.CursorVisible`/`Console.SetCursorPosition`** - могут бросить в перенаправленном выводе.
- **ANSI (`\x1b[...`)** - Windows Terminal, Linux, macOS - работают. Старый `cmd.exe` (без VT processing) - не отобразит.
- **`Timer` + фоновый поток** - в WAsm `Timer` работает, но `Thread` с `Console.ReadKey` не имеет смысла. Для WAsm-порта змейки нужен другой ввод (например, `KeyboardDevice` поверх `input`-событий браузера).

## Что исправить

По убыванию серьёзности. Ссылки на файлы и строки.

1. **`SnakeGameOnNantuc.Run` - `int deviceId = host.Emulator.RegisterDevice(...)` без проверки на отрицательный ID.**
   Файл: `SnakeGame/SnakeGameOnNantuc.cs`, строка `int deviceId = host.Emulator.RegisterDevice(handle, sector: 0);`.
   Если сектор 0 занят (повторный запуск), `RegisterDevice` вернёт `-2`, `GetDeviceContext(-2)` вернёт `null`; `!` лишь подавляет предупреждение nullable, а первое разыменование `ctx` (`ctx.TryLoadProgram(...)`) бросит `NullReferenceException`.
   Фикс: `if (deviceId < 0) { Console.Error.WriteLine($"RegisterDevice failed: {deviceId}"); return; }` до `GetDeviceContext`. Или - перейти на `TryRegisterDevice` + `IdState.Valid` и `TryGetDeviceContext` + `bool` (как в `RunAndKeep` и `Nantuc.Samples.Minimal`).

2. **`SnakeGameOnNantuc.Run` - результат регистрации монитора тоже не проверяется.**
   Файл: `SnakeGame/SnakeGameOnNantuc.cs`, строка `host.Emulator.RegisterDevice(monitor, name: "monitor", sector: 1);`.
   `RegisterDevice` возвращает `int` (`-2`, если сектор 1 занят); результат игнорируется, поэтому монитор молча не подключится, и все `OUT` по адресам `0x10..0x13` пропадут. В `Program.cs` этой проблемы больше нет: путь аллокатора идёт через `RunAndKeep`, который использует `TryRegisterDevice` для обоих устройств.
   Фикс: использовать `TryRegisterDevice(monitor, "monitor", sector: 1, out _)` и проверять `IdState.Valid` (или хотя бы проверять возвращённый id).

3. **`Program.cs` - код возврата `r0` не проверяется.**
   Файл: `Program.cs`, строки после `host.RunAndKeep(...)`:
   ```csharp
   var regs = deviceCtx.GetRegistersSnapshot();
   Console.WriteLine($"{RegType.r0.AsText}: {regs[RegType.r0]}");
   ```
   `source1` возвращает `int` (`return s; // 10`), но `Run()` возвращает `ProcessorResult`, а не код возврата; `RunAndKeep.Success` - это только `FaultInfo.Status == BiosStatus.EndProgram`. Фактический результат - в `r0`, но `Program.cs` его только печатает, не сверяет. Тест "проходит" даже при `r0 != 10`.
   Фикс: `if (regs[RegType.r0] != 10) { Console.Error.WriteLine($"FAILED: r0={regs[RegType.r0]} (expected 10)"); return; }` - например, после проверок `outcome.Device`/`outcome.Success` и до дампа.

4. **`SnakeGameOnNantuc` - `portBus.WritePort(0, code)` без проверки результата.**
   Файл: `SnakeGame/SnakeGameOnNantuc.cs`, строка `portBus.WritePort(0, code);` в `inputThread`.
   `IPortBus.WritePort` возвращает `BiosStatus`. Если `sector 0` не зарегистрирован (см. п.1), вернётся `NullDeviceOutput`, ввод молча потеряется.
   Фикс: `var st = portBus.WritePort(0, code); if (st != BiosStatus.Success) { /* лог или running = false */ }`.

5. **`SnakeGameOnNantuc` - класс не валидирует `period`.**
   Файл: `SnakeGame/SnakeGameOnNantuc.cs`, конструктор `SnakeGameOnNantuc(int period = 200)` и поле `_period`.
   `Timer(..., null, 200, _period)` бросит `ArgumentOutOfRangeException`, если `_period <= 0`. `Program.cs` валидирует `period > 0` при диспатче из CLI, но **прямой вызов** `new SnakeGameOnNantuc(0).Run()` бросит.
   Фикс: `if (period <= 0) throw new ArgumentOutOfRangeException(nameof(period), "period must be > 0");` в конструкторе - тогда контракт класса самодостаточен, и `Program.cs` может не валидировать.

6. **`SnakeGameOnNantuc` - `KeyboardDevice` не регистрируется, ввод идёт через loopback.**
   Файл: `SnakeGame/SnakeGameOnNantuc.cs` + `SnakeGame/KeyboardDevice.cs`.
   `KeyboardDevice` реализован, но в `Run()` регистрируется только `monitor`. Ввод - через `portBus.WritePort(0, code)` (loopback в `DeviceCore.IoMemory[0]`). Работает, но `KeyboardDevice` - мёртвый код, а loopback неочевиден для читателя.
   Фикс: либо зарегистрировать `KeyboardDevice` на `sector 2` и поменять `input_nanasm` на чтение из `0x20` (база `sector 2` при `B16`), либо задокументировать в комментарии, что `sector 0` - это loopback, `KeyboardDevice` - альтернатива для будущего.

7. **`SnakeGameOnNantuc` - `catch (Exception ex) when (running)` не ловит исключения после `running = false`.**
   Файл: `SnakeGame/SnakeGameOnNantuc.cs`, строка `catch (Exception ex) when (running) { Console.WriteLine($"\nVM error: {ex.Message}"); }`.
   Если `ctx.Run()` бросит после того, как `inputThread` установил `running = false` (гонка), исключение не будет поймано -> процесс упадёт.
   Фикс: убрать `when (running)` или сделать `catch (Exception ex) { if (running) Console.WriteLine(...); }`.

8. **`SnakeGameOnNantuc` - порты монитора (`0x10..0x13`) жёстко зашиты под `DevicePortSize.B16`.**
   Файл: `SnakeGame/LibCode.cs`, `monitor_nanasm` + `SnakeGame/SnakeGameOnNantuc.cs` (`VmHostFactory.CreateDefault()` без параметров).
   База `sector 1` = `1 * PortsOnDevice`. При дефолтном `B16` = `0x10` - совпадает. При смене `portsPerDevice` - сломается.
   Фикс: либо задокументировать в комментарии `SnakeGameOnNantuc` ("требует DevicePortSize.B16, sector 1 -> base 0x10"), либо передавать `portsPerDevice: DevicePortSize.B16` явно в `CreateDefault`, либо вычислять базу в C# и передавать в `snake_nc` через глобал.

9. **`MonochromeMonitor` - `_renderer(_fb, Width, Height)` передаёт живой буфер.**
   Файл: `SnakeGame/MonochromeMonitor.cs`, строка `_renderer(_fb, Width, Height);` в `WritePort(REG_COMMAND, CMD_FLUSH)`.
   Если рендерер асинхронный или долгий, а VM продолжает писать в `_fb` (через `REG_PIXEL`), будет data race. В `SnakeGameOnNantuc` рендерер синхронный (`Console.Write`), но контракт не защищает.
   Фикс: либо задокументировать `/// <summary>Renderer must not store the buffer reference; copy if needed</summary>`, либо передавать копию (`(byte[])_fb.Clone()`), либо ввести двойную буферизацию (фронт/бэк).

10. **`MonochromeMonitor` - у `ReadPort(REG_PIXEL)` нет явной проверки границ.**
    Файл: `SnakeGame/MonochromeMonitor.cs`, `REG_PIXEL => _fb[_cy * Width + _cx]`.
    Сейчас безопасно: `Width`/`Height` валидируются в конструкторе и только для чтения, `_fb` выделен как `width * height`, а `_cx`/`_cy` клампятся в `WritePort` (начальный курсор - 0). Но инвариант неявный - если поля когда-нибудь разойдутся, чтение выйдет за границы.
    Фикс (опционально): добавить `if ((uint)_cx >= (uint)Width || (uint)_cy >= (uint)Height) return 0;` перед доступом.

11. **`MonochromeMonitor` - `_frame` не сбрасывается в `CMD_CLEAR`.**
    Файл: `SnakeGame/MonochromeMonitor.cs`, `CMD_CLEAR` вызывает `Array.Clear(_fb); _cx = _cy = 0;`, но не `_frame = 0`.
    Это ок (frame - глобальный счётчик), но читатель может подумать, что clear сбрасывает всё.
    Фикс: либо задокументировать `_frame` как "lifetime counter, not reset by CMD_CLEAR", либо сбрасывать.

12. **`LibCode.input_nanasm` - гонка при двух нажатиях между чтениями VM.**
    Файл: `SnakeGame/LibCode.cs`, `input_nanasm`: `IN r0, r1; ... OUT r0, r1;` (чтение + сброс в одном вызове).
    Если пользователь нажмёт две стрелки быстрее, чем VM прочитает (200 мс при `period: 200`), второе нажатие затрёт первое в `IoMemory[0]`.
    Фикс: буферизировать в `KeyboardDevice` (очередь), а `input_nanasm` читать из `REG_HAS_NEW`/`REG_KEY` (два порта). Или уменьшить `period` (быстрее тик - меньше окно гонки).

13. **`Program.cs` (allocator path) - `QueuedIOStream` создаётся (через `RunAndKeep`), но не используется.**
    Файл: `Program.cs`, вызов `host.RunAndKeep(... output: Console.Out, encoding: PortCharEncoding.Utf8)`.
    `RunAndKeep` создаёт `new QueuedIOStream(output, encoding)` и регистрирует его на `sector 1`; `source1` не пишет в порты, поэтому поток не используется. `RunAndKeep` снимает его с регистрации до возврата, так что утечки нет, но он лишний.
    Фикс: убрать `output:` (и `encoding:`) из вызова `RunAndKeep` - при `output == null` `RunAndKeep` пропускает регистрацию UART. Или заставить `source1` реально выводить что-нибудь (например, через `print.nc`/`Out`).

14. **`SnakeGameOnNantuc` - `Console.CursorVisible`/`SetCursorPosition` без try/catch.**
    Файл: `SnakeGame/SnakeGameOnNantuc.cs`, строки `Console.CursorVisible = false;`, `Console.CursorVisible = true;`, `Console.SetCursorPosition(0, 18);`.
    В перенаправленном выводе/headless могут бросить `IOException`. `finally` тогда не завершится.
    Фикс: `try { Console.CursorVisible = false; } catch (IOException) { }` (и аналогично для остальных).

15. **`SnakeGameOnNantuc` - `RenderToConsole` использует instance `StringBuilder`.**
    Файл: `SnakeGame/SnakeGameOnNantuc.cs`, `private readonly StringBuilder sb = new();`.
    Было `static` (гонка между инстансами), стало instance - это **шаг вперёд**. Остался теоретический риск: если два потока вызовут `Run()` на **одном** инстансе, будет гонка. Сейчас `Run()` вызывается один раз, но контракт класса не запрещает.
    Фикс (low priority): либо сделать `sb` локальным в `RenderToConsole` (`var sb = new StringBuilder(...)` - одна аллокация на кадр), либо задокументировать, что `Run()` не thread-safe.

16. **`Program.cs` - опечатка `hpPrt` (лишняя `r`).**
    Файл: `Program.cs`, `var hpPrt = regs[RegType.rHP];`.
    Фикс: переименовать в `hpPtr`.
