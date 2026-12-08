# Nantuc.Kernel - README

> Ядро виртуальной машины Nantuc: процессор, ОЗУ, шина портов, реестр устройств и эмулятор.
> Единственный слой платформы, который использует `unsafe`, `NativeMemory`, `[InlineArray]` и `ConcurrentQueue`.
> [← Корень](../../README.ru.md), [Common](../Nantuc.Common/README.ru.md), [Contracts](../Nantuc.Contracts/README.ru.md)

## Содержание
- [Об этом модуле](#об-этом-модуле)
- [Дерево локального проекта](#дерево-локального-проекта)
- [API](#api)
- [Примеры для API](#примеры-для-api)
- [Приближенность модуля к пользователю](#приближенность-модуля-к-пользователю)
- [Особенная информация](#особенная-информация)
- [Что исправить](#что-исправить)

## Об этом модуле

`Nantuc.Kernel` - слой исполнения. Здесь живут: процессор (`Processor` + `ProcessorSnapshot`), управляемая обёртка над нативной ОЗУ (`MemoryBus` + `NativeMemoryBuffer` + `NativeReadOnlyView`), шина портов (`PortBus`), реестр устройств (`ManagerDevices`), а также "вычислительное устройство" (`Device`), владеющее ОЗУ и процессором и реализующее `IPortController` из `Contracts`.

Модуль - единственный в платформе, где разрешён `unsafe` (`<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` в `Nantuc.Kernel.csproj`). Всё нативное - в `NativeMemoryBuffer`: `NativeMemory.AllocZeroed`, `NativeMemory.Free`, `byte*`, `Unsafe.ReadUnaligned` / `Unsafe.WriteUnaligned`. Остальной код работает с управляемыми обёртками.

Ключевые роли модуля:
- ОЗУ: `MemoryBus` (проверяемые/непроверяемые типизированные операции, `TryPeek*` для диагностики без побочных эффектов), `NativeMemoryBuffer` (сам нативный буфер, финализатор), `NativeReadOnlyView` (read-only представление с проверками).
- Процессор: `Processor` - `Step()`, `CommandFetch()`, декодирование через `InstructionDecoder` из `Common`, регистры `[InlineArray(32)]`, флаги `rFL` (Z/N/C/OF), очереди внешних команд/статусов. `ProcessorSnapshot` - снимок для внешних наблюдателей (`FetchStatus`, `DataFault`).
- Шина и устройства: `PortBus`, `ManagerDevices`, `Device` (partial-класс: `Device.Execution`, `Device.Step`, `Device.Program`, `Device.Ports`).
- Интеграция: реализует `IPortBus`, `IPortController`, `IReadOnlyNativeBuffer`, `ProcessorSnapshot` из `Contracts`.

Модуль зависит от `Common` (типы ISA) и `Contracts` (интерфейсы). Не зависит от `VmApplication`/`Extension` - стрелка зависимостей всегда внутрь.

> **Состояние версии 0.32.0.** Namespace-ы ядра переименованы: `BiosSystem` -> `DeviceSystem`, `ControllersData` -> `PortBusSystem`, `Utilities` -> `Managers`. `Processor` теперь принимает конкретный `PortBus` вместо `IPortBus` (breaking change). `NativeReadOnlyView.Length` после `Dispose` бросает `ObjectDisposedException`, как и индексатор; `ManagerDevices.Count` - живой счётчик; `Device.TryLoadProgram` после `Dispose` бросает `ObjectDisposedException`; `Device.Run`/`DebugRun` проверяют аргументы до инициализации; `Device.Step` увеличивает `StepCount` через `Volatile.Write`, а не `Interlocked.Increment`. Полный список - в корневом `CHANGELOG.md`.

## Дерево локального проекта

Namespace-ы по слоям, файлы плоские внутри них:

```
Nantuc.Kernel/
├── Nantuc.Kernel.csproj               # net10.0, AllowUnsafeBlocks=true, refs Common+Contracts
├── DeviceSystem/
│   ├── Device.cs                      # IPortController: scope (Processor + MemoryBus + ManualResetEventSlim), Dispose/finalizer
│   ├── Device.Execution.cs            # Run/DebugRun/Stop/ClearRegisters/GetLastFault + циклы
│   ├── Device.Ports.cs                # ReadPort/WritePort/WakeProcessor/EnqueueExternalCommand
│   ├── Device.Program.cs              # LoadProgram/TryLoadProgram/ResetMemoryRam
│   └── Device.Step.cs                 # RunStep/Step/BatchStep/StepDebug/BatchStepDebug
├── Managers/
│   └── ManagerDevices.cs              # реестр устройств (Dictionary, ODE, переиспользование слотов)
├── PortBusSystem/
│   └── PortBus.cs                     # секторная шина портов
├── ProcessorSystem/
│   ├── InstructionHelpers.cs              - MaskOf/SignExtend
│   ├── Processor.Arithmetic.cs            - ADD/SUB/INC/DEC/MULT/SHR/SHL/DIV/MOD/AND/OR/XOR/NOT/CASTZ/CASTS
│   ├── Processor.ControlFlow.cs           - JMP/JZ/JNZ/JG/JL/JA/JB/CALL/RET/JMP_IND/CALL_IND/END/HALT
│   ├── Processor.cs                       - поля, ctor, публичный API, Reset/Launch/InitHeap
│   ├── Processor.Faults.cs                - RecordFaultContext/IsTerminal
│   ├── Processor.Flags.cs                 - CMP/TEST/SetFlags (Z/N/C/OF)
│   ├── Processor.Interrupts.cs            - CommandFetch/ProcessExternalCommandsSlow/ProcessSimulationStatusSlow
│   ├── Processor.Memory.cs                - LOAD/STORE (+unsafe) + Get64IntData(out)
│   ├── Processor.Ports.cs                 - IN/OUT/WAKE_INT
│   ├── Processor.Snapshot.cs              - CurrentProcessorSnapshot (TryPeek*)
│   ├── Processor.Stack.cs                 - PUSH/POP
│   └── Processor.Step.cs                  - главный switch
└── RamSystem/
    ├── MemoryBus.cs                   # проверяемая/непроверяемая шина ОЗУ + TryPeek*
    ├── NativeMemoryBuffer.cs          # unsafe, NativeMemory, byte*, ReadUnaligned, финализатор
    └── NativeReadOnlyView.cs          # IReadOnlyNativeBuffer, проверки границ/Dispose
```

Замечания по организации:
- `Processor` - `sealed partial`, использует `[InlineArray(CountReg)]` (32 × `ulong`) вместо массива: компактнее по GC, AOT-friendly.
- `Device` - `sealed partial`: логика разделена по файлам, `DeviceScope` владеет `Processor`+`MemoryBus`+`ManualResetEventSlim` и освобождает их.
- `NativeMemoryBuffer` - `unsafe sealed class`; всё нативное - только здесь. `MemoryBus` и `NativeReadOnlyView` работают через него.
- `MemoryBus.TryPeekInt32LE`/`TryPeekInt64LE` - чтения для снимков/диагностики: не меняют `_lastStatus`/`_faultData` и возвращают статус.
- `Processor.CurrentProcessorSnapshot` - **свойство** (не метод), создаёт **новый** `ProcessorSnapshot` при каждом обращении; ошибка чтения попадает в `FetchStatus`/`DataFault`, а не в исключение.

## API

### Общая картина

Публичная поверхность по namespace:

| Тип | Namespace | Вид | Назначение |
|---|---|---|---|
| `MemoryBus` | `RamSystem` | `class : IDisposable` | Проверяемые `ReadInt*LE`/`WriteInt*LE`, `*UnSafe`-варианты, `TryPeekInt32LE`/`TryPeekInt64LE`, `UpdateAndReadStatus`, `FaultData`, `LastStatus`, `NativeReadOnlyBuffer` |
| `NativeMemoryBuffer` | `RamSystem` | `unsafe sealed class : IDisposable` | `NativeMemory.AllocZeroed`, `ReadUInt*`/`WriteUInt*`, индексатор, `Clear`, `LoadProgram`, `IsDisposed`, финализатор |
| `NativeReadOnlyView` | `RamSystem` | `class : IReadOnlyNativeBuffer` | `ObjectDisposedException` на `Length` и индексации, `ArgumentOutOfRangeException` при индексации |
| `Processor` | `ProcessorSystem` | `sealed partial class` | `Processor(MemoryBus, PortBus, IProcessorPolicy)`, `Step()`, `LaunchProgramm`, `Reset`, `InitHeap`, очереди `EnqueueBiosStatus`/`EnqueueExternalCommand`, `GetDiagnosticData`, `CopyRegisters`, `CurrentProcessorSnapshot` (property) |
| `ProcessorSnapshot` | `Common` | `readonly struct` | Снимок: `IsRunning`, `IsSleeping`, копия 32 регистров, `GetRegister(RegType)`, `RawInstruction`, `DataByInstruction`, `FetchStatus`, `DataFault` |
| `PortBus` | `PortBusSystem` | `sealed class : IPortBus` | Секторная шина: `SectorCount`, `PortsOnDevice`, `TotalPorts`, `IsFreeSector`, `RegisterDevice`, `UnregisterDevice`, `ReadPort`, `WritePort`, `WakeProcessor` |
| `Device` | `DeviceSystem` | `sealed partial class : IPortController` | `Run`, `DebugRun`, `RunStep`, `Step`, `BatchStep`, `StepDebug`, `BatchStepDebug`, `LoadProgram`, `TryLoadProgram`, `Stop`, `WakeProcessor`, `EnqueueExternalCommand`, `ReadPort`/`WritePort`, `CopyRegisters`, `GetLastFault`, `ClearRegisters`, `ResetMemoryRam`, `IsRunning`, `StepCount`, `MaxRamSize`, `NativeReadOnlyBuffer` |
| `ManagerDevices` | `Managers` | `class : IDisposable` | `TryAddDevice`, `RemoveDevice`, `ChangeSector`, `GetDevice`, `TryGetDevice`, `GetAllDevices`, `Count`, `CreateDevice`, `PortBus` |

### `MemoryBus` - ОЗУ

Проверяемые методы **не бросают**: при ошибке возвращают `0` и сохраняют статус, который читается через `UpdateAndReadStatus()` (и сбрасывает в `Success`). `*UnSafe`-варианты - без проверок границ и выравнивания.

| Метод | Что делает | Проверки |
|---|---|---|
| `TryReadInt8LE(ulong)` | читает байт | только верхняя граница |
| `TryReadInt16LE`/`TryReadInt32LE`/`TryReadInt64LE` | читает LE-значение | выравнивание по 2/4/8 + граница |
| `TryWriteInt8LE`/`TryWriteInt16LE`/`TryWriteInt32LE`/`TryWriteInt64LE` | пишет LE-значение | те же |
| `ReadInt8LEUnSafe`/`WriteInt8LEUnSafe`... | без проверок | нет |
| `TryPeekInt32LE`/`TryPeekInt64LE` | чтение для диагностики | выравнивание + граница, **без** изменения `_lastStatus`/`_faultData` |
| `UpdateAndReadStatus()` | возвращает и сбрасывает `_lastStatus` | - |
| `LoadProgram(ReadOnlySpan<byte>, ulong)` | копирует программу в ОЗУ | `ArgumentOutOfRangeException` при выходе за границы |
| `ClearMemory()` | зануляет буфер | - |

**Гонка статуса:** `_lastStatus` и `_faultData` - не `volatile`, не защищены блокировкой. `UpdateAndReadStatus` сбрасывает статус - потребитель обязан вызывать его после каждой проверяемой операции, иначе ошибка "залипнет". `TryPeek*` статус не трогает.

### `NativeMemoryBuffer` - нативный буфер

Единственный `unsafe`-класс. После `Dispose` все `Read*`/`Write*`/индексатор - **UB**: `_ptrRam` станет `null`. `LoadProgram` бросает `ObjectDisposedException`, `Clear` после `Dispose` молча ничего не делает, `IsDisposed` возвращает `true` после освобождения. Финализатор освобождает память, если `Dispose` не был вызван.

- `NativeMemory.AllocZeroed(nuint)` - выделяет занулённую память; при неудаче - `OutOfMemoryException`.
- `ReadUInt16/32/64` - `Unsafe.ReadUnaligned<T>` + `BitConverter.IsLittleEndian` (на WAsm `IsLittleEndian == true`).
- `this[ulong index]` - `*(_ptrRam + index)`, без проверок.
- `LoadProgram(ReadOnlySpan<byte>, ulong)` - `NativeMemory.Copy`; проверяет `prog.Length > 0` и границы.
- `Dispose`/`~NativeMemoryBuffer` - `Interlocked.Exchange` на `int`; повторный вызов безопасен.

### `NativeReadOnlyView` - read-only представление

`IReadOnlyNativeBuffer` из `Contracts`. И `Length`, и индексатор проверяют `IsDisposed` и бросают `ObjectDisposedException`; индексатор дополнительно бросает `ArgumentOutOfRangeException` при `index >= Length`. Вместе с `NativeMemoryBuffer.LoadProgram` это единственные защищённые точки после `Dispose` - прямые `Read*`/`Write*`/индексация `NativeMemoryBuffer` остаются UB.

### `Processor` - процессор

| Метод / свойство | Назначение |
|---|---|
| `Step()` | обрабатывает очереди (`CommandFetch`), читает 32-битное слово по `rIP`, увеличивает `rIP` на 4, вызывает обработчик опкода |
| `LaunchProgramm(ulong)` | сбрасывает `_faultData`/`_isSleeping`/`rFL`/`_stackBase`, выставляет `rIP`, `rSP` (вершина ОЗУ, выровненная по 8), `IsRunning = true` |
| `Reset()` | обнуляет регистры, `_stackBase`, `_faultData`, очищает очереди, сбрасывает флаги |
| `InitHeap(ulong loadAddress, ulong length)` | `rHP = (loadAddress + length).AlignUp(8)` |
| `InitRegHP(ulong)` | устанавливает `rHP` напрямую |
| `EnqueueBiosStatus(BiosStatus)` | ставит статус в `_statusFromSimulation`; сначала `_hasSimulationStatus`, потом `_hasCommand` |
| `EnqueueExternalCommand(uint)` | ставит сырое слово в `_externalCommands`; сначала `_hasExternalCommand`, потом `_hasCommand` |
| `GetDiagnosticData()` | снимок `ProcessorFault` |
| `CopyRegisters(Span<ulong>)` | копирует 32 регистра; бросает `ArgumentException`, если буфер < 32 |
| `CurrentProcessorSnapshot` (property) | **новый** `ProcessorSnapshot` при каждом обращении: копия регистров, `IsRunning`, `IsSleeping`, `RawInstruction`, `DataByInstruction`/`FetchStatus` |
| `IsRunning`/`IsSleeping` | флаги (обычные чтения полей) |

Конструктор: `Processor(MemoryBus ram, PortBus portBus, IProcessorPolicy processorPolicy)`. С 0.32.0 процессор привязан к конкретному `PortBus` (а не к `IPortBus`), поэтому пользовательскую реализацию `IPortBus` в `Processor` подставить нельзя; поддерживается только `PortBus`.

Регистры - `[InlineArray(CountReg)]` из `ulong` (32 × 8 байт = 256 байт на экземпляр). `rFL` - битовое поле: бит 0 = Zero, бит 1 = Negative, бит 2 = Carry, бит 3 = Overflow; устанавливается **только** `CMP`/`TEST`.

`Step()` - `switch`-выражение по всем ~47 опкодам, с `[MethodImpl(AggressiveOptimization)]`. Обработчик `Instruction*` возвращает `BiosStatus`; при `!= Success` - заполняет `_faultData` (с `ipBefore` - адресом сбойной инструкции), обнуляет `_lastFaultData`, вызывает `_processorPolicy.ShouldContinue` и `Volatile.Write(_isRunning, ...)`.

**Выборка инструкции:** `Step` читает слово через проверяемый `_ram.TryReadInt32LE(ip)`, поэтому `rIP` должен быть выровнен по 4 и `ip + 4 <= Length`; иначе - `AlignmentFault`/`SegmentationFault` (с `FaultData` = адрес) и политика решает, продолжать ли. Цели `JMP`/`JZ`/`JNZ`/`JG`/`JL`/`JA`/`JB`/`CALL` проверяются только на `target < Length`; выравнивание цели - ответственность программы.

**Непосредственный 64-битный операнд:** `Get64IntData(out ulong data)` читает `rIP`, выравнивает вверх по 8, читает `ulong` через проверяемый `_ram.TryReadInt64LE`, затем **присваивает `rIP = aligned_ip + 8`** (только при успехе). При ошибке `rIP` остаётся после 4-байтного слова, а `FaultData` = адрес immediate.

### `ProcessorSnapshot` - снимок состояния

Создаётся **свойством** `Processor.CurrentProcessorSnapshot`. Содержит `IsRunning`, `IsSleeping` и копию 32 регистров, `GetRegister(RegType)`. `RawInstruction`/`DataByInstruction` - слово по `rIP` и immediate (если опкод его требует), `FetchStatus` - статус чтения, `DataFault` - адрес сбоя чтения (0 при успехе). Снимок не бросает: неизвестный опкод и выход за границы отражаются в `FetchStatus`/`DataFault`.

### `PortBus` - секторная шина портов

- Адрес раскладывается на "сектор" (`address >> DeviceShift`) и "смещение" (`address & OffsetMask`).
- `RegisterDevice(IPortUse, uint)` - `IPortUse`, не `IPortController`; `ArgumentNullException` на `null`, `false` - сектор занят/вне диапазона.
- `ReadPort` возвращает `ReadPortResult(Data, Status)`; `Status = NullDeviceInput`, если по адресу нет устройства.
- `WritePort` возвращает `BiosStatus`: `Success` или `NullDeviceOutput`.
- `WakeProcessor` - `bool`; будит устройство по **любому** адресу в его секторе (offset не используется).
- `RegisterDevice`/`UnregisterDevice` - прямое управление массивом `_devices`; **потокобезопасности нет** (см. `<remarks>` типа).

### `Device` - вычислительное устройство

Собственные `MemoryBus` + `Processor` + `byte[] _ioMemory` + `ManualResetEventSlim _wakeSignal`, упакованные в `DeviceScope`. Реализует `IPortController` - может быть зарегистрировано на `PortBus` через `ManagerDevices.TryAddDevice`.

| Метод | Назначение |
|---|---|
| `Run(ulong startIndex, long? stepLimit, bool showTimer, Action?, Action<TimeSimulationResult>?)` | блокирующий запуск до завершения/сбоя; `stepLimit` - лимит шагов -> `InfinityLoop`; отрицательный лимит - `ArgumentOutOfRangeException` **до** `GlobalInit` |
| `DebugRun(ulong start, long stepLimit, int delay, Action?, Action<ProcessorSnapshot>?, Action?)` | запуск с задержкой (мс) и колбэком на шаг; отрицательные `stepLimit`/`delay` - исключение до `GlobalInit` |
| `RunStep(ulong? start, Action?)` | инициализация без запуска цикла; `start ?? 0` - если `null`, `rIP` выставляется в `0` (конец ОЗУ идёт только в `rSP` в `LaunchProgramm`) |
| `StepDebug(Action<ProcessorSnapshot>?)` / `BatchStepDebug(int, Action<ProcessorSnapshot>?)` | ручные шаги; колбэк получает `Processor.CurrentProcessorSnapshot` **до** шага |
| `Step()` / `BatchStep(int)` | ручные шаги; `BatchStep` с отрицательным `count` - исключение; `StepCount` растёт только пока процессор работает и не спит |
| `LoadProgram(ReadOnlySpan<byte>, ulong)` / `TryLoadProgram` | загрузка + `Processor.InitHeap` (`rHP = (loadAddress + programLength).AlignUp(8)`); `LoadProgram` бросает `InvalidOperationException` при выходе за границы, `TryLoadProgram` возвращает `false`; оба бросают `ObjectDisposedException` после `Dispose` |
| `Stop()` / `WakeProcessor()` / `EnqueueExternalCommand(uint)` | с другого потока: `Enqueue*` + `_wakeSignal.Set()` |
| `CopyRegisters` / `GetLastFault` / `ResetMemoryRam` / `ClearRegisters` | снимки/сброс |
| `ReadPort` / `WritePort` | проверяют границы без исключений - возвращают `0`/игнорируют при выходе за `_ioMemory.Length` |
| `IsRunning` / `StepCount` / `MaxRamSize` / `NativeReadOnlyBuffer` | состояние и прямой доступ к ОЗУ |
| `Dispose()` / `~Device()` | освобождает `DeviceScope` (ОЗУ + событие); повторный/конкурентный `Dispose` безопасен за счёт `Interlocked` |

`Stop`/`WakeProcessor`/`EnqueueExternalCommand` - единственные методы, безопасные из другого потока (используют `Enqueue*` + `_wakeSignal.Set()`). `Run`/`DebugRun`/`Step`/`BatchStep`/`Dispose` - нет: освобождение ОЗУ при работающем цикле даёт use-after-free.

### `ManagerDevices` - реестр

- `CreateDevice(RamSize, IProcessorPolicy)` - новый `Device` (не регистрирует).
- `TryAddDevice` - `IdState.Valid` при успехе; иначе `NotAssigned` (реестр заполнен), `SectorBusy` (сектор занят), `NoFreeSlot` (нет слота и ID), `Rejected` (`PortBus.RegisterDevice` вернул `false`). **При любом отказе с `IdState` `device` освобождается**; `out int id` получает `-1`/`-2`/`-3`/`-4`. Если освобождён сам реестр, переданный `device` освобождается и бросается `ObjectDisposedException`. `null` - `ArgumentNullException`.
- Слоты (`DeviceEntry`) переиспользуются: `IsFreed = true` сохраняет `Id`, чтобы при повторной регистрации `Id` оставался прежним.
- `Count` - живой счётчик (`_liveCount`), увеличивается в `TryAddDevice` и уменьшается в `RemoveDevice`; пересчёта O(n) нет.
- `GetAllDevices` - новый список `DeviceInfo`, отсортированный по `Id` (аллокация и сортировка на каждый вызов).
- `GetDevice(int)` / `TryGetDevice<T>(int, out T?)` - по `Id`; `TryGetDevice` требует `where T : class, IPortController`.
- `RemoveDevice`/`ChangeSector` - снятие/перерегистрация на `PortBus`; `ChangeSector` отклоняет занятый или вышедший за диапазон сектор и не меняет устройство.
- `Dispose` снимает все устройства с `PortBus`, освобождает контроллеры, очищает словарь; повторный/конкурентный вызов безопасен (`Lock` + флаг).
- Все публичные члены после `Dispose` (кроме `Dispose`) бросают `ObjectDisposedException`.

## Примеры для API

**Минимальный запуск:**

```csharp
using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.DeviceSystem;
using Nantuc.Kernel.Managers;

using var manager = new ManagerDevices(PortSize.KB64, DevicePortSize.B64);

using Device device = manager.CreateDevice(RamSize.MB16, IProcessorPolicy.Default);

byte[] program = [/* байты: 32-битные слова инструкций */];
device.LoadProgram(program, loadAddress: 0x0);

ProcessorFault fault = device.Run(
    startIndex: 0,
    stepLimit: 10_000,
    showTimer: true,
    onLaunch: () => Console.WriteLine("start"),
    onEnd: r => Console.WriteLine($"steps={r.Steps}, elapsed={r.Elapsed}"));

Console.WriteLine($"{fault.Status} @ 0x{fault.InstructionPointer:X}");
```

**Пошаговое выполнение в режиме отладки:**

```csharp
device.RunStep(start: 0, onLaunch: null);

device.StepDebug(step => Console.WriteLine($"IP=0x{step.GetRegister(RegType.rIP):X}"));
device.BatchStepDebug(3, onStep: null);
```

**Быстрое пошаговое выполнение:**

```csharp
device.RunStep(start: 0, onLaunch: null);

device.Step();
device.BatchStep(3);
```

**Регистрация внешнего устройства:**

```csharp
public sealed class MyDevice : IPortController
{
    public byte ReadPort(ulong offset) => 0;
    public void WritePort(ulong offset, byte value) { /* ... */ }
    public void WakeProcessor() { /* ... */ }
    public void Dispose() { /* ... */ }
}

IdState state = manager.TryAddDevice(new MyDevice(), "my-dev", sector: 0, out int id);
if (state != IdState.Valid)
    Console.Error.WriteLine($"register failed: {state} (id={id})");
```

**Прямое чтение ОЗУ:**

```csharp
IReadOnlyNativeBuffer ram = device.NativeReadOnlyBuffer;
nuint n = (nuint)Math.Min((ulong)ram.Length, 64UL);
for (nuint i = 0; i < n; i++)
    Console.Write($"{ram[i]:X2} ");

// !! после device.Dispose() и Length, и индексация бросят ObjectDisposedException
```

**Проверяемое чтение через MemoryBus (внутри своего обработчика):**

```csharp
ulong addr = 0x10;
uint value = memoryBus.TryReadInt32LE(addr);
BiosStatus st = memoryBus.UpdateAndReadStatus();
if (st != BiosStatus.Success)
    Console.Error.WriteLine($"{st} @ 0x{memoryBus.FaultData:X}");
```

**Диагностическое чтение без изменения статуса:**

```csharp
if (memoryBus.TryPeekInt32LE(ip, out uint inst) == BiosStatus.Success)
    Console.WriteLine($"0x{inst:X8}");
```

## Приближенность модуля к пользователю

Средняя (выше, чем `Common`/`Contracts`, ниже, чем `VmApplication`).

- Автор расширений устройств работает с `ManagerDevices`/`Device`/`PortBus` - это его основной API.
- Пользователь `VmApplication` этот слой напрямую не импортирует, но именно `Device.Run`/`DebugRun` вызываются из `VmApplication`.
- Автор компилятора не работает с этим слоем - только с `Common`/`Contracts`.

**Что стоит делать:**
- Использовать `ManagerDevices.CreateDevice` + `Device.Run`, а не создавать `Device`/`Processor`/`MemoryBus` вручную.
- После каждой проверяемой операции `MemoryBus` - вызывать `UpdateAndReadStatus()`; статус сбрасывается.
- Для диагностики использовать `TryPeek*` - он не сбрасывает статус и не портит `FaultData`.
- Помнить, что `ReadPort`/`WritePort` в `Device` **не бросают** - выход за границы даёт `0`/игнор, а не исключение.
- Вызывать `Stop`/`WakeProcessor`/`EnqueueExternalCommand` из другого потока, а `Run`/`Step`/`BatchStep`/`Dispose` - только из одного потока-координатора.
- После `device.Dispose()` читать ОЗУ только через ранее сохранённый `IReadOnlyNativeBuffer` - его `Length` и индексатор бросают `ObjectDisposedException`, а не UB. Обращение к `device.NativeReadOnlyBuffer` после dispose уже невалидно (NRE).
- `Processor.CurrentProcessorSnapshot` (свойство) возвращает новый `ProcessorSnapshot`; его можно сохранять и использовать после следующего шага.

**Что не стоит делать:**
- Полагаться на `_lastStatus` между операциями без `UpdateAndReadStatus` - статус "залипнет".
- Читать/писать в `_ioMemory`/`NativeMemoryBuffer` напрямую из другого потока во время `Run`.
- Регистрировать/снимать устройства (`RegisterDevice`/`UnregisterDevice`/`ChangeSector`) во время работы `Device.Run` - синхронизации нет.
- Использовать `NativeMemoryBuffer` напрямую после `Dispose` - UB, не исключение (защищены только `LoadProgram` и `NativeReadOnlyView`).
- Сохранять `IReadOnlyNativeBuffer`, полученный из `Device.NativeReadOnlyBuffer`, после `Dispose()` устройства - `ObjectDisposedException` при следующей индексации.
- Рассчитывать, что `GetDiagnosticData()` сбросится `Processor.Reset()`: `Reset()` **сбрасывает** `_faultData`, но `GetLastFault()` после `Stop()` может вернуть `HostStopped`.

## Особенная информация

### WAsm / кроссплатформенность

| Аспект | Статус | Комментарий |
|---|---|---|
| Сборка в WAsm | !!️ | Собирается под `browser-wasm` без правок csproj, но `Device.Run`/`DebugRun` - синхронные блокирующие методы. На single-threaded WAsm они блокируют UI-поток. Требуется вынос в Web Worker или замена на async-цикл. |
| `NativeMemory` | !!️ | `NativeMemory.AllocZeroed`/`Free`/`Clear` работают на WAsm (линейная память emscripten). Но аллокация 2 GiB (`RamSize.GB2`) в браузере почти наверняка бросит `OutOfMemoryException` - лимит линейной памяти WAsm ~4 GiB на весь процесс, с фрагментацией. `MemoryBus`/`Device` не проверяют этот лимит. |
| `unsafe` / `byte*` | - | `NativeMemoryBuffer` - `unsafe`; WAsm поддерживает указатели. `Unsafe.ReadUnaligned`/`WriteUnaligned` работают. |
| `stackalloc` / `InlineArray` | - | `stackalloc` не используется в горячих путях, кроме `Processor.CurrentProcessorSnapshot` (32 × 8 байт на каждое обращение). `[InlineArray(32)]` в `Processor` - compile-time, AOT-friendly. |
| `Interlocked` / `Volatile` | !!️ | `Interlocked.Exchange` в `MemoryBus.Dispose`/`Device.Dispose`/`NativeMemoryBuffer.Dispose`, `Volatile.Read/Write` в `Processor`/`NativeMemoryBuffer` - на single-threaded WAsm это no-op, но код работает. С threaded WAsm - атомарно. |
| `ConcurrentQueue<T>` | - | Две очереди в `Processor` (`_externalCommands`, `_statusFromSimulation`). На single-threaded WAsm - просто очередь; на threaded - lock-free. |
| `ManualResetEventSlim.Wait(...)` | !!️!!️ | В `Device.ProcessorSleepWait` - `_wakeSignal.Wait(_processorPolicy.SleepWaitTimeout)` (15 мс) блокирует текущий поток при `IsSleeping`, затем `Reset()`. В браузере - блокировка UI; на многопоточном WAsm/ARM - окно потери сигнала. |
| `Thread.Sleep(delay)` | !!️!!️ | `RunSimulationLoopDebug` - `Thread.Sleep(delay)`. В браузере - блокировка UI. |
| `Stopwatch` | - | `Run` при `showTimer: true` - `Stopwatch.GetTimestamp()`/`GetElapsedTime`; на WAsm работает. |
| `IFileService` | n/a | В этой партии файлов интерфейса нет. |
| `Regex` / trimming | - | Regex не используется; нет рефлексии, `Type.GetType`, `Activator.CreateInstance`, `dynamic`. Trimming-совместимо. |
| AOT | - | Нет `Expression.Compile`, `MakeGenericMethod`/`MakeGenericType`. `switch` по опкодам в `Step` - AOT-friendly. Generic-код - только `TryGetDevice<T>`. |

**Итог:** код собирается под WAsm и AOT, но **синхронная блокирующая модель исполнения** (`Run`, `Thread.Sleep`, `ManualResetEventSlim.Wait`) не подходит для browser-WAsm в single-threaded режиме. `NativeMemory.AllocZeroed` работает, но большие `RamSize` (≥ `MB512`–`GB1`) рискуют `OutOfMemoryException`. Для production в браузере - Web Worker + async-цикл + RAM ≤ ~256 MiB.

### `Processor.Step` - порядок обработки

1. `CommandFetch()`: `Volatile.Read(ref _hasCommand)` - если `true`, **сначала** `Volatile.Write(ref _hasCommand, false)`, затем `ProcessExternalCommandsSlow`/`ProcessSimulationStatusSlow`.
2. Если `!Volatile.Read(ref _isRunning) | Volatile.Read(ref _isSleeping)` - выход (`|`, а не `||`).
3. `ip = rIP`; `ipBefore = ip`; `rawInst = _ram.TryReadInt32LE(ip)`; `dat = _ram.UpdateAndReadStatus()`.
4. Если `dat != Success` - `RecordFaultContext(dat, _ram.FaultData)`; иначе `opCode = GetOpCode(rawInst)`, `rIP += 4`, `switch` по опкоду -> `BiosStatus`.
5. Если `dat != Success` - `_faultData = new(dat, _lastFaultData, ipBefore, opCode)`, `_lastFaultData = 0`, `Volatile.Write(ref _isRunning, !IsTerminal(dat) && _processorPolicy.ShouldContinue(_faultData))`.

`ProcessExternalCommandsSlow` очищает `_hasExternalCommand` **до** опустошения очереди и возвращает флаг, если очередь осталась непустой; `ProcessSimulationStatusSlow` делает то же для `_hasSimulationStatus`. `ExecuteExternalCommand` понимает только `END`/`HALT`/`WAKE`, остальные команды молча игнорирует.

### Флаги `rFL` и переходы

`ZeroFlagSet` - `(rFL & 1) != 0`; `NegativeFlagSet` - `(rFL & 2) != 0`; `CarryFlagSet` - `(rFL & 4) != 0`; `OverflowFlagSet` - `(rFL & 8) != 0`. `CMP` устанавливает Z/N/C (заём `v1 < v2`)/OF (`((v1 ^ v2) & (v1 ^ res)) >> 63`), `TEST` - только Z/N, C и OF сбрасываются. `JG` - `!Z & (N == OF)`, `JL` - `N != OF`; `JZ`/`JNZ` - `Z`/`!Z`; `JA` - `!C & !Z`, `JB` - `C`. `rFL` сбрасывается в `0` на `LaunchProgramm`.

### Стек и куча

`rSP` инициализируется в `LaunchProgramm` как `_ram.Length & ~0x7UL`; `rHP` - в `Processor.InitHeap` как `(loadAddress + programLength).AlignUp(8)` (вызывается из `Device.LoadProgram`). `PUSH`/`CALL` проверяют `rSP < 8`, уменьшают на 8 и проверяют коллизию `rHP >= sp` **до** записи; `POP`/`RET` увеличивают на 8. `RET` проверяет `sp >= _stackBase` (пустой стек -> `StackUnderflow`) и `returnAddress < Length`. `_stackBase` сбрасывается в `Processor.Reset`.

### Потокобезопасность

- `Processor.Step`/`LaunchProgramm`/`Reset`/`InitHeap` - не потокобезопасны.
- `EnqueueBiosStatus`/`EnqueueExternalCommand` - безопасны из другого потока (очередь + `Volatile.Write`); порядок записи флагов исправлен, но `Reset` может потерять команду, пришедшую во время очистки.
- `Device.Stop`/`WakeProcessor`/`EnqueueExternalCommand` - безопасны (делегируют в `Processor` + `_wakeSignal.Set()`); после `Dispose` бросают NRE, а не ODE.
- `PortBus.RegisterDevice`/`UnregisterDevice` - не потокобезопасны.
- `ManagerDevices` - не потокобезопасен, кроме идемпотентного `Dispose` (см. `<remarks>`).
- `MemoryBus` - не потокобезопасен (`_lastStatus`/`_faultData` без синхронизации); `TryPeek*` тоже.
- `NativeMemoryBuffer.Dispose` - `Interlocked.Exchange`, повторный вызов безопасен; `Read*`/`Write*`/индексатор после `Dispose` - UB.
- `Processor.CurrentProcessorSnapshot` - не потокобезопасен (читает регистры без синхронизации с `Step`); сам `_faultData` тоже читается без `Volatile`.

### Ограничения платформ

- Целевой framework: `net10.0`; `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`.
- `unsafe` - только в `NativeMemoryBuffer`; `MemoryBus`/`PortBus`/`Processor`/`Device` - managed.
- `[MethodImpl(AggressiveInlining)]`/`[AggressiveOptimization]` - оптимизация под JIT; в AOT/WAsm инлайнер ведёт себя иначе.
- `Nullable=enable`, `ImplicitUsings=enable`.

### Что этот модуль не делает

- Не содержит реализации `IFileService` - только работает с ОЗУ и портами.
- Не предоставляет async API - всё синхронное (`Run`, `Step`, `BatchStep`).
- Не управляет жизненным циклом процесса - это `VmApplication`.
- Не парсит байткод `.bin`/`.nanas` - только исполняет 32-битные слова через `Processor.Step`.

## Что исправить

### Корректность и опасные места

1. **`Device.Dispose` не дожидается остановки цикла.** `DeviceScope.Dispose` ставит `HostStopped` в очередь и сразу освобождает `_wakeSignal` и ОЗУ; если `Run`/`DebugRun` исполняется в другом потоке, получаем use-after-free, а `Stop()` может вызвать `Set()` на уже освобождённом событии (`ObjectDisposedException`). Нужен явный контракт "Dispose только после остановки" либо ожидание `IsRunning == false` с таймаутом.

2. **`Processor.Step`: политика может зациклить выборку.** Если `IProcessorPolicy.ShouldContinue` вернёт `true` для `SegmentationFault`/`AlignmentFault` на выборке, `rIP` не сдвигается - `Run` без `stepLimit` крутится на одном адресе. Стоит сделать ошибки выборки терминальными или считать их в лимите.

3. **`Device` после `Dispose` ведёт себя по-разному.** `LoadProgram`/`Run`/`DebugRun`/`TryLoadProgram` бросают `ObjectDisposedException`, а `Step`, `Stop`, `WakeProcessor`, `CopyRegisters`, `GetLastFault`, `IsRunning`, `MaxRamSize`, `NativeReadOnlyBuffer` - `NullReferenceException`; `ReadPort`/`WritePort`/`StepCount` продолжают работать. Нужен единый `ThrowIfDisposed()` во всех публичных точках.

4. **`MemoryBus` после `Dispose` - NRE.** `Length`, `NativeReadOnlyBuffer`, `Read*`, `Write*`, `LoadProgram`, `ClearMemory`, `TryPeek*` разыменовывают `_memory` (он становится `null` в `Dispose`). Нужен `ObjectDisposedException` (или явная документация UB).

5. **`NativeMemoryBuffer`: контракт `Dispose` неоднороден.** `LoadProgram` бросает ODE, `Clear` молча пропускает, индексатор/`Read*`/`Write*` - UB. `IsDisposed` и финализатор корректны. Нужен единый контракт.

6. **`Processor.Reset` теряет команды при гонке.** Очереди очищаются `TryDequeue`-циклом, затем флаги сбрасываются без `Volatile`: `Enqueue*` между опустошением и сбросом теряет команду. Нужен lock или документированный запрет.

7. **Смешанная модель памяти в `Processor`.** `IsRunning`/`IsSleeping` читаются как обычные поля, хотя пишутся `Volatile.Write`; `_faultData`/`_hasCommand` пишутся без барьеров; `LaunchProgramm`/`Reset` - тоже. На x86 работает, на ARM/WAsm-threaded гарантий нет.

8. **`LaunchProgramm` не очищает очереди** (в отличие от `Device.GlobalInit`, который вызывает `Reset`); публичный вызов `Processor.LaunchProgramm` после `HALT`/`Stop` оставляет старые команды/статусы.

9. **`Device.ProcessorSleepWait`: окно потери сигнала.** `Wait(timeout)` + `Reset()`: `Set()` из `Stop`/`WakeProcessor` между возвратом `Wait` и `Reset` теряется (до 15 мс). Нужен `Wait` в цикле по `IsSleeping` или auto-reset событие.

10. **`Device` не проверяет `Dispose`** в `Stop`/`WakeProcessor`/`EnqueueExternalCommand`/`Step*`/`BatchStep*`/`CopyRegisters`/`GetLastFault`/`ResetMemoryRam`/`ClearRegisters`; они падают с NRE вместо ODE.

11. **`RunStep` выставляет `IsRunning = true`**, поэтому последующий `Run` бросает `ThrowIfRun`. Это стоит явно описать (или не считать `RunStep` запуском).

12. **`onStep` вызывается до шага.** `StepDebug`/`BatchStepDebug`/`RunSimulationLoopDebug` снимают состояние до `Step()`, а имена/XML говорят "после"; в `RunSimulationLoopDebug` снимок ещё и до проверки лимита (после последнего шага колбэка нет, зато есть лишний перед первым). Нужно зафиксировать контракт.

13. **`onLaunch` вызывается до `Reset()`** - колбэк видит состояние предыдущего запуска.

14. **`Device.GetLastFault` после `Stop`** может вернуть `HostStopped`: `Stop` ставит статус в очередь, и он обработается следующим `Step`, даже если программа уже завершилась.

15. **`ExecuteExternalCommand` молча игнорирует неизвестные опкоды** - нет ни сбоя, ни диагностики.

16. **`ProcessSimulationStatusSlow` записывает `OpCode = 0`** (`NOP`) в `ProcessorFault`, теряя реальный опкод; `FaultData` для таких статусов - `_lastFaultData` (обычно 0).

### API и контракты

17. **`ManagerDevices.TryAddDevice`: XML неполный** - у `<param name="device">` нет нормального описания, отсутствуют `<param>` для `name`/`sector`/`id` и `<returns>`; стоит явно написать, что при **любом** отказе устройство освобождается, а освобождённый реестр бросает исключение после освобождения аргумента.

18. **`ManagerDevices.Dispose` заявлен конкурентно-идемпотентным**, но `TryAddDevice` проверяет `_disposed` вне `_disposeLock`: устройство может попасть в уже очищенный словарь и не быть освобождено. Проверку/добавление нужно делать под тем же lock.

19. **`ManagerDevices.FindFreeSlot` - линейный поиск** по словарю; при большом числе устройств лучше очередь свободных слотов.

20. **`PortBus` разрешает один и тот же `IPortUse` в нескольких секторах**; `UnregisterDevice` не проверяет владельца. Для `ChangeSector` это удобно, но контракт не описан.

21. **`Processor` теперь требует конкретный `PortBus`** вместо `IPortBus` (breaking change в 0.32.0). Это убирает возможность подставить свою реализацию `IPortBus` в `Processor` и усложняет изолированное тестирование; держите конструктор на интерфейсе, пока не понадобятся члены, специфичные для `PortBus`.

22. **`Device.LoadProgram` бросает `InvalidOperationException` при выходе адреса за границы**, а `MemoryBus.LoadProgram` в той же ситуации - `ArgumentOutOfRangeException`. Нужно унифицировать тип исключения (или описать оба контракта).

23. **`Processor.InitHeap` не проверяет `loadAddress + length <= Length`** - публичный вызов может выставить `rHP` за пределами ОЗУ.

### Документация

24. **XML-документация неполная:** `Processor.Step`, `LaunchProgramm`, `Reset`, `InitHeap`, `Enqueue*`, `CopyRegisters`, `GetDiagnosticData`, `InitRegHP`, `IsRunning`, `IsSleeping`, `CurrentProcessorSnapshot`; `Device` (`IsRunning`, `StepCount`, `MaxRamSize`, `NativeReadOnlyBuffer`, `Step`, `BatchStep`, `RunStep`, `StepDebug`, `BatchStepDebug`); `ManagerDevices` (`ctor`, `TryAddDevice`); `MemoryBus.TryPeekInt64LE`, `LastStatus`. Включить `GenerateDocumentationFile` + `CS1591`.

25. **`Nantuc.Kernel.csproj`:** `<TargetFrameworks>` при одном TFM; нет `GenerateDocumentationFile`/`WarningsAsErrors` для CS1570/CS1572/CS1573/CS1574 - дрейф XML не ловится сборкой.

### Тесты и производительность

26. **Тесты Kernel теперь лежат в `tests/Nantuc.VmApplication.Tests/Kernel`** (`ProcessorTests`, `MemoryBusTests`, `PortBusTests`, `ManagerDevicesTests`, `DeviceTests`), плюс `NanasmEncoderCompatibilityTests` - побайтовая сверка `ProgramBuilder` с текстовым nanasm. Покрыты исполнение инструкций, флаги/переходы, стек/`CALL`/`RET`, сбои, снимки, проверяемый доступ к ОЗУ, sector math, id/переиспользование слотов и контракты `Dispose`. Не покрыты: финализатор `NativeMemoryBuffer`, гонки `Processor.Reset`/`Dispose`, поведение WAsm/AOT.

27. **`Processor.Step` - самый рискованный член** (cyclomatic 55, MI 27.4 по `docs/Metrics/METRICS-Nantuc.Kernel.md`): `CommandFetch` вынесен, но dispatch остаётся большим; следить метрикой и покрытием.

28. **`ManagerDevices.GetAllDevices`** сортирует и аллоцирует список на каждый вызов - при частых опросах нужен кэш/`IReadOnlyList`.

29. **`Device.StepCount` - обычный `long`, читается через `Volatile.Read`**, а инкремент - `Volatile.Write(_stepCounter + 1)` (не атомарный). Это монотонный счётчик для одного потока-координатора, а не потокобезопасная метрика; не используйте его для межпоточной синхронизации.
