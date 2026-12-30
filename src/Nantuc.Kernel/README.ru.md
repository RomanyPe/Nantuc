# Nantuc.Kernel - README

> Ядро виртуальной машины Nantuc: процессор, ОЗУ, шина портов, реестр устройств и эмулятор.
> Единственный слой платформы, который использует `unsafe`, `NativeMemory`, фиксированный буфер регистров и `ConcurrentQueue`.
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

`Nantuc.Kernel` - слой исполнения. Здесь живут: процессор (`Processor` + `ProcessorSnapshot`), управляемая обёртка над нативной ОЗУ (`MemoryBus` + `NativeMemoryBuffer` + `NativeReadOnlyView`), шина портов (`PortBus`), реестр устройств (`ManagerDevices`), общее ядро устройства (`DeviceCore`, владеющее `MemoryBus`, `Processor` и массивом байтов ввода-вывода), а также блокирующее "вычислительное устройство" (`Device`), построенное на `DeviceCore` и реализующее `IPortController` из `Contracts`. `AsyncDevice` из `Nantuc.VmApplication.Extension` использует то же самое `DeviceCore`.

Модуль - единственный в платформе, где разрешён `unsafe` (`<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` в `Nantuc.Kernel.csproj`). Нативная память - в `NativeMemoryBuffer`: `NativeMemory.AllocZeroed`, `NativeMemory.Free`, `byte*`, `Unsafe.ReadUnaligned` / `Unsafe.WriteUnaligned`. Файл регистров процессора - `fixed ulong[32]` внутри `unsafe struct ArrayRegisters` (`Processor.cs`). Остальной код работает с управляемыми обёртками.

Ключевые роли модуля:
- ОЗУ: `MemoryBus` (проверяемые `TryRead*`/`TryWrite*` и непроверяемые типизированные операции, `TryPeek*` для диагностики без побочных эффектов), `NativeMemoryBuffer` (сам нативный буфер, финализатор), `NativeReadOnlyView` (read-only представление с проверками и перегрузками `CopyTo`).
- Процессор: `Processor` - `Step()`, `CommandFetch()`, декодирование через `InstructionDecoder` из `Common`, фиксированный буфер 32 × `ulong`, флаги `rFL` (Z/N/C/OF), очереди внешних команд/статусов, `Abort()`/`IsAborted`. `ProcessorSnapshot` - снимок для внешних наблюдателей (`FetchStatus`, `DataFault`).
- Шина и устройства: `PortBus`, `ManagerDevices`, `DeviceCore`, `Device` (partial-класс: `Device.Execution`, `Device.Step`, `Device.Program`, `Device.Ports`).
- Интеграция: реализует `IPortBus`, `IPortController`, `IReadOnlyNativeBuffer` из `Contracts`. Перегрузки `IReadOnlyNativeBuffer.CopyTo` реализованы в `NativeReadOnlyView`; вспомогательные методы (`ToArray`, `CopyTo` для массивов/потоков, типизированные `Read<T>`, `TryCopyTo`) - это `ReadOnlyNativeBufferExtensions` из `Nantuc.VmApplication.Extension`.

Модуль зависит от `Common` (типы ISA) и `Contracts` (интерфейсы). Не зависит от `VmApplication`/`Extension` - стрелка зависимостей всегда внутрь.

> **Состояние после 0.44.0.** `Device.Run`/`DebugRun` возвращают `ProcessorResult(Fault, Elapsed, Steps)`; `TimeSimulationResult` и колбэки `onLaunch`/`onEnd` удалены (0.36.0). `Device` и `AsyncDevice` используют общее `DeviceCore` (ОЗУ + процессор + байты ввода-вывода); `Device` оставляет себе сигнал пробуждения и циклы исполнения (0.38.0). `Processor.Abort()`/`IsAborted` делают отмену необратимой (0.42.0). Нативный буфер и кэшированная длина в `MemoryBus` стали `readonly`; проверяемый доступ `MemoryBus` снова использует bool-паттерн `TryRead*`/`TryWrite*`, а в 0.44.0 возвращены проверки выравнивания. У `IReadOnlyNativeBuffer` появились перегрузки `CopyTo` (0.40.0). `DeviceCore` бросает `ObjectDisposedException` для защищённых членов. `Run`/`DebugRun` кэшируют `StepCount` локально и сбрасывают его каждые 4096 не-спящих шагов, при сне и в конце цикла (0.42.2). `ManagerDevices` больше не освобождает отклонённое устройство (0.42.0). Прежние breaking changes 0.32.0 (переименование namespace-ов, конкретный `PortBus` в `Processor`) по-прежнему действуют. Полный список - в корневом `CHANGELOG.md`.

## Дерево локального проекта

Namespace-ы по слоям, файлы плоские внутри них:

```
Nantuc.Kernel/
├── Nantuc.Kernel.csproj               # net10.0, AllowUnsafeBlocks=true, refs Common+Contracts
├── DeviceSystem/
│   ├── Device.cs                      # IPortController: DeviceCore + сигнал пробуждения + кэш Processor, Dispose/finalizer
│   ├── DeviceCore.cs                  # общее ядро: MemoryBus + Processor + массив байтов I/O; Abort/Dispose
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
│   ├── Processor.cs                       - поля, ctor, публичный API, Reset/Launch/InitHeap/Abort
│   ├── Processor.Faults.cs                - RecordFaultContext/IsTerminal
│   ├── Processor.Flags.cs                 - CMP/TEST/SetFlags (Z/N/C/OF)
│   ├── Processor.Interrupts.cs            - CommandFetch/ProcessExternalCommandsSlow/ProcessSimulationStatusSlow
│   ├── Processor.Memory.cs                - LOAD/STORE (+unsafe) + Get64IntData(out)
│   ├── Processor.MpscRingBuffer.cs        - MpscRingBuffer
│   ├── Processor.Ports.cs                 - IN/OUT/WAKE_INT
│   ├── Processor.Snapshot.cs              - CurrentProcessorSnapshot (TryPeek*)
│   ├── Processor.Stack.cs                 - PUSH/POP
│   └── Processor.Step.cs                  - главный switch
└── RamSystem/
    ├── MemoryBus.cs                   # TryRead*/TryWrite*, *UnSafe, TryPeek*, кэшированная Length
    ├── NativeMemoryBuffer.cs          # unsafe, NativeMemory, byte*, ReadUnaligned, CopyTo, финализатор
    └── NativeReadOnlyView.cs          # IReadOnlyNativeBuffer, проверки границ/Dispose, CopyTo
```

Замечания по организации:
- `Processor` - `sealed partial`, использует `unsafe struct ArrayRegisters` с `fixed ulong _data[RegTypeExtension.CountInt]` (32 × `ulong` = 256 байт) вместо управляемого массива. `ProcessorSnapshot` в `Common` по-прежнему использует `[InlineArray(RegisterCount)]`.
- `Device` - `sealed partial`: логика разделена по файлам; `DeviceCore` владеет `Processor` + `MemoryBus` + `byte[] IoMemory` и освобождает их (`Abort` + `Dispose`). Сам `Device` владеет `ManualResetEventSlim _wakeSignal`, кэширует ссылку на `Processor` для горячих циклов и хранит `_stepCounter`.
- `NativeMemoryBuffer` - `unsafe sealed class`; всё нативное - только здесь. `MemoryBus` и `NativeReadOnlyView` работают через него.
- `MemoryBus.TryPeekInt32LE`/`TryPeekInt64LE` - чтения для снимков/диагностики: не меняют `_lastStatus`/`_faultData` и возвращают статус.
- `Processor.CurrentProcessorSnapshot` - **свойство** (не метод), создаёт **новый** `ProcessorSnapshot` при каждом обращении; ошибка чтения попадает в `FetchStatus`/`DataFault`, а не в исключение.

## API

### Общая картина

Публичная поверхность по namespace:

| Тип | Namespace | Вид | Назначение |
|---|---|---|---|
| `MemoryBus` | `RamSystem` | `class : IDisposable` | Проверяемые `TryReadInt*LE`/`TryWriteInt*LE` (bool + out), `*UnSafe`-варианты, `TryPeekInt32LE`/`TryPeekInt64LE`, `UpdateAndReadStatus`, `FaultData`, `LastStatus`, `IsDisposed`, `NativeReadOnlyBuffer` |
| `NativeMemoryBuffer` | `RamSystem` | `unsafe sealed class : IDisposable` | `NativeMemory.AllocZeroed`, `ReadUInt*`/`WriteUInt*`, индексатор, `Clear`, `LoadProgram`, `CopyTo`, `IsDisposed`, финализатор |
| `NativeReadOnlyView` | `RamSystem` | `class : IReadOnlyNativeBuffer` | `ObjectDisposedException` на `Length` и защищённых операциях, `ArgumentOutOfRangeException` при индексации/границах, перегрузки `CopyTo` |
| `Processor` | `ProcessorSystem` | `sealed partial class` | `Processor(MemoryBus, PortBus, IProcessorPolicy)`, `Step()`, `LaunchProgramm`, `Reset`, `InitHeap`, `Abort()`, `IsAborted`, очереди `EnqueueBiosStatus`/`EnqueueExternalCommand`, `GetDiagnosticData`, `CopyRegisters`, `CurrentProcessorSnapshot` (property) |
| `ProcessorSnapshot` | `Common` | `readonly struct` | Снимок: `IsRunning`, `IsSleeping`, копия 32 регистров, `GetRegister(RegType)`, `RawInstruction`, `DataByInstruction`, `FetchStatus`, `DataFault` |
| `ProcessorResult` | `Common` | `readonly record struct` | `Fault`, `Elapsed`, `Steps` - возвращается из `Device.Run`/`DebugRun` |
| `PortBus` | `PortBusSystem` | `sealed class : IPortBus` | Секторная шина: `SectorCount`, `PortsOnDevice`, `TotalPorts`, `IsFreeSector`, `RegisterDevice`, `UnregisterDevice`, `ReadPort`, `WritePort`, `WakeProcessor` |
| `DeviceCore` | `DeviceSystem` | `sealed class : IDisposable` | Общее ядро: `Processor`, `Ram`, `IoMemory`, `ProcessorPolicy`, `NativeReadOnlyBuffer`, `ReadPort`/`WritePort`, `LoadProgram`/`TryLoadProgram`, `CopyRegisters`, `GetLastFault`, `Stop`, `Dispose`; ODE для защищённых членов |
| `Device` | `DeviceSystem` | `sealed partial class : IPortController` | `Run`, `DebugRun`, `RunStep`, `Step`, `BatchStep`, `StepDebug`, `BatchStepDebug`, `LoadProgram`, `TryLoadProgram`, `Stop`, `WakeProcessor`, `EnqueueExternalCommand`, `ReadPort`/`WritePort`, `CopyRegisters`, `GetLastFault`, `ClearRegisters`, `ResetMemoryRam`, `IsRunning`, `StepCount`, `MaxRamSize`, `NativeReadOnlyBuffer` |
| `ManagerDevices` | `Managers` | `class : IDisposable` | `TryAddDevice`, `RemoveDevice`, `ChangeSector`, `GetDevice`, `TryGetDevice`, `GetAllDevices`, `Count`, `IsDisposed`, `CreateDevice`, `PortBus` |

### `MemoryBus` - ОЗУ

Проверяемые методы используют `Try`-паттерн: возвращают `bool` (`true` при успехе), а значение - через `out`. При неверном адресе они **не бросают**: возвращают `false`, кладут в `out` значение `0` и сохраняют ошибку в `_lastStatus`/`_faultData` (читается через `UpdateAndReadStatus()` / `FaultData`). Успешный доступ поля статуса **не трогает**. `*UnSafe`-варианты - без проверок границ и выравнивания.

| Метод | Что делает | Проверки |
|---|---|---|
| `TryReadInt8LE(ulong, out byte)` | читает байт | только верхняя граница |
| `TryReadInt16LE`/`TryReadInt32LE`/`TryReadInt64LE` | читает LE-значение | граница + выравнивание по 2/4/8 |
| `TryWriteInt8LE`/`TryWriteInt16LE`/`TryWriteInt32LE`/`TryWriteInt64LE` | пишет LE-значение | те же (для 8 бит - только граница) |
| `ReadInt8LEUnSafe`/`WriteInt8LEUnSafe`... | без проверок | нет |
| `TryPeekInt32LE`/`TryPeekInt64LE` | чтение для диагностики | выравнивание + граница, **без** изменения `_lastStatus`/`_faultData` |
| `UpdateAndReadStatus()` | возвращает и сбрасывает `_lastStatus` в `Success` | - |
| `LoadProgram(ReadOnlySpan<byte>, ulong)` | копирует программу в ОЗУ | `ArgumentOutOfRangeException` при выходе за границы; `ObjectDisposedException` после `Dispose` |
| `ClearMemory()` | зануляет буфер | no-op после `Dispose` |
| `IsDisposed` | состояние нативного буфера | - |

Для выровненных размеров ошибка `AlignmentFault` возвращается только когда диапазон помещается (`address <= _length - size`); адрес вне диапазона даёт `SegmentationFault`, даже если он ещё и невыровнен.

**Гонка статуса:** `_lastStatus` и `_faultData` - не `volatile`, не защищены блокировкой. `UpdateAndReadStatus` сбрасывает статус - потребитель обязан вызывать его после неудачной проверяемой операции, иначе ошибка "залипнет"; успешный `Try*` старую ошибку не очищает. `TryPeek*` статус не трогает. Нативный буфер и кэшированная `_length` - `readonly`: `Length` и `IsDisposed` работают и после `Dispose`, а `TryRead*`/`TryWrite*`/`TryPeek*`/`*UnSafe` разыменовывают освобождённый нативный указатель, то есть UB.

### `NativeMemoryBuffer` - нативный буфер

Единственный класс с нативной памятью. После `Dispose` все `Read*`/`Write*`/индексатор - **UB**: `_ptrRam` станет `null`. `LoadProgram` и `CopyTo` бросают `ObjectDisposedException`, `Clear` после `Dispose` молча ничего не делает, `IsDisposed` возвращает `true` после освобождения. Финализатор освобождает память, если `Dispose` не был вызван.

- `NativeMemory.AllocZeroed(nuint)` - выделяет занулённую память; при неудаче - `OutOfMemoryException`.
- `ReadUInt16/32/64` / `WriteUInt16/32/64` - `Unsafe.ReadUnaligned<T>`/`WriteUnaligned`, с `BinaryPrimitives.ReverseEndianness` на платформах не-little-endian.
- `this[ulong index]` - `*(_ptrRam + index)`, без проверок.
- `LoadProgram(ReadOnlySpan<byte>, ulong)` - проверяет `IsDisposed` (ODE), выходит на пустом span, проверяет границы (ArgumentException), затем `NativeMemory.Copy`.
- `CopyTo(Span<byte> destination, nuint start, nuint length)` - проверяет `IsDisposed` (ODE), длину назначения и диапазон источника (ArgumentOutOfRangeException), выходит при нулевой длине, затем `NativeMemory.Copy`.
- `Clear()` - `NativeMemory.Clear` только если буфер не освобождён.
- `Dispose`/`~NativeMemoryBuffer` - `Interlocked.Exchange` на `int`; повторный вызов безопасен.

### `NativeReadOnlyView` - read-only представление

`IReadOnlyNativeBuffer` из `Contracts`. `Length` проверяет `IsDisposed` и бросает `ObjectDisposedException`; индексатор сначала проверяет `index >= Length` (`ArgumentOutOfRangeException`), а затем `IsDisposed` (`ObjectDisposedException`), поэтому выход за диапазон после `Dispose` сообщает именно ошибку диапазона. `CopyTo` делегируется в `NativeMemoryBuffer.CopyTo` (ODE после Dispose, проверки диапазонов). Вместе с `NativeMemoryBuffer.LoadProgram`/`CopyTo` это защищённые точки после `Dispose` - прямые `Read*`/`Write*`/индексация `NativeMemoryBuffer` остаются UB.

`ReadOnlyNativeBufferExtensions` живёт вне `Kernel`, в `Nantuc.VmApplication.Extension` (namespace `Nantuc.VmApplication.Extensions.DeviceCtx`). Он расширяет `IReadOnlyNativeBuffer` методами `ToArray`, `CopyTo` в `byte[]`/`Memory<byte>`/`Stream`, `TryCopyTo`, типизированными `Read<T>` и `CopyTo<T>`; его проверки и копирование идут через `Length`/`CopyTo`, поэтому освобождённый буфер даёт `ObjectDisposedException`.

### `Processor` - процессор

| Метод / свойство | Назначение |
|---|---|
| `Step()` | обрабатывает очереди (`CommandFetch`), при `IsAborted` останавливается без исполнения инструкции, читает 32-битное слово по `rIP`, увеличивает `rIP` на 4, вызывает обработчик опкода |
| `LaunchProgramm(ulong)` | no-op при `IsAborted`; сбрасывает `_faultData`/`_isSleeping`/`rFL`/`_stackBase`, выставляет `rIP`, `rSP` (вершина ОЗУ, выровненная вниз по 8), `IsRunning = true` |
| `Reset()` | no-op при `IsAborted`; обнуляет регистры, `_stackBase`, `_faultData`, очищает очереди, сбрасывает флаги (сам `_aborted` не очищается) |
| `InitHeap(ulong loadAddress, ulong length)` | `rHP = (loadAddress + length).AlignUp(8)` |
| `InitRegHP(ulong)` | устанавливает `rHP` напрямую |
| `EnqueueBiosStatus(BiosStatus)` | ставит статус в `_statusFromSimulation`; сначала `_hasSimulationStatus`, потом `_hasCommand` |
| `EnqueueExternalCommand(uint)` | ставит сырое слово в `_externalCommands`; сначала `_hasExternalCommand`, потом `_hasCommand` |
| `GetDiagnosticData()` | снимок `ProcessorFault` |
| `CopyRegisters(Span<ulong>)` | копирует 32 регистра; бросает `ArgumentException`, если буфер < 32 |
| `CurrentProcessorSnapshot` (property) | **новый** `ProcessorSnapshot` при каждом обращении: копия регистров, `IsRunning`, `IsSleeping`, `RawInstruction`, `DataByInstruction`/`FetchStatus` |
| `Abort()` | выставляет `_aborted` (`Volatile.Write`); необратимо: `Step` останавливается и ставит `IsRunning = false`, `LaunchProgramm`/`Reset` становятся no-op |
| `IsRunning`/`IsSleeping`/`IsAborted` | флаги, читаемые через `Volatile.Read` |

Конструктор: `Processor(MemoryBus ram, PortBus portBus, IProcessorPolicy processorPolicy)`. С 0.32.0 процессор привязан к конкретному `PortBus` (а не к `IPortBus`), поэтому пользовательскую реализацию `IPortBus` в `Processor` подставить нельзя; поддерживается только `PortBus`.

Регистры - `unsafe struct ArrayRegisters` с `fixed ulong _data[RegTypeExtension.CountInt]` (32 × 8 байт = 256 байт на экземпляр), индексируется по `RegType`. `rFL` - битовое поле: бит 0 = Zero, бит 1 = Negative, бит 2 = Carry, бит 3 = Overflow; устанавливается **только** `CMP`/`TEST`.

`Step()` - `switch`-выражение по всем 47 опкодам, с `[MethodImpl(AggressiveOptimization)]`. Обработчик `Instruction*` возвращает `BiosStatus`; при `!= Success` - заполняет `_faultData` (с `ipBefore` - адресом сбойной инструкции), обнуляет `_lastFaultData`, вызывает `_processorPolicy.ShouldContinue` и `Volatile.Write(_isRunning, ...)`.

**Выборка инструкции:** `Step` читает слово через проверяемый `_ram.TryReadInt32LE(ip, out rawInst)`, поэтому `rIP` должен быть выровнен по 4 и `ip + 4 <= Length`; иначе - `AlignmentFault`/`SegmentationFault` (с `FaultData` = адрес) и политика решает, продолжать ли. Цели `JMP`/`JZ`/`JNZ`/`JG`/`JL`/`JA`/`JB`/`CALL` проверяются только на `target < Length`; выравнивание цели - ответственность программы.

**Непосредственный 64-битный операнд:** `Get64IntData(out ulong data)` читает `rIP`, выравнивает вверх по 8, читает `ulong` через проверяемый `_ram.TryReadInt64LE`, затем **присваивает `rIP = aligned_ip + 8`** (только при успехе). При ошибке `rIP` остаётся после 4-байтного слова, а `FaultData` = адрес immediate.

### `ProcessorSnapshot` - снимок состояния

Создаётся **свойством** `Processor.CurrentProcessorSnapshot`. Содержит `IsRunning`, `IsSleeping` и копию 32 регистров, `GetRegister(RegType)` (для значения вне диапазона возвращает `0`). `RawInstruction`/`DataByInstruction` - слово по `rIP` и immediate (если опкод его требует), `FetchStatus` - статус чтения, `DataFault` - адрес сбоя чтения (0 при успехе). Снимок не бросает: неизвестный опкод и выход за границы отражаются в `FetchStatus`/`DataFault`.

### `PortBus` - секторная шина портов

- Адрес раскладывается на "сектор" (`address >> DeviceShift`) и "смещение" (`address & OffsetMask`).
- `RegisterDevice(IPortUse, uint)` - `IPortUse`, не `IPortController`; `ArgumentNullException` на `null`, `false` - сектор занят/вне диапазона.
- `ReadPort` возвращает `ReadPortResult(Data, Status)`; `Status = NullDeviceInput`, если по адресу нет устройства.
- `WritePort` возвращает `BiosStatus`: `Success` или `NullDeviceOutput`.
- `WakeProcessor` - `bool`; будит устройство по **любому** адресу в его секторе (offset не используется).
- `RegisterDevice`/`UnregisterDevice` - прямое управление массивом `_devices`; **потокобезопасности нет** (см. `<remarks>` типа).

### `DeviceCore` - общее ядро устройства

`public sealed class DeviceCore : IDisposable` (namespace `DeviceSystem`) владеет `MemoryBus`, `Processor` и массивом `byte[] IoMemory` (длина `portBus.PortsOnDevice`). Конструктор: `DeviceCore(PortBus portBus, RamSize size, IProcessorPolicy processorFaultPolicy)`. Предоставляет `Processor`, `Ram`, `IoMemory`, `ProcessorPolicy`, `NativeReadOnlyBuffer`, `IsRunning`, `MaxRamSize`, `IsDisposed`, `ReadPort`, `WritePort`, `WakeProcessor`, `EnqueueExternalCommand`, `Stop`, `GetLastFault`, `CopyRegisters`, `ClearRegisters`, `LoadProgram`, `TryLoadProgram`, `ResetMemoryRam`, `ThrowIfDisposed`, `Dispose`. Он не реализует `IPortController` и не содержит циклов `Run`/`Step`; `Device` (блокирующий) и `AsyncDevice` (в `Nantuc.VmApplication.Extension`) построены на нём.

`DeviceCore.Dispose()` идемпотентен через `Interlocked.Exchange`: вызывает `Processor.Abort()`, затем `Ram.Dispose()`. Защищённые члены (`Stop`, `EnqueueExternalCommand`, `GetLastFault`, `CopyRegisters`, `ClearRegisters`, `LoadProgram`, `TryLoadProgram`, `ResetMemoryRam`) вызывают `ThrowIfDisposed()` и после освобождения бросают `ObjectDisposedException`. `ReadPort`/`WritePort` остаются проверяемыми без исключений (вне диапазона - `0`/игнор); `WakeProcessor`, `IsRunning`, `MaxRamSize`, `NativeReadOnlyBuffer` и `IsDisposed` не вызывают `ThrowIfDisposed()`.

### `Device` - вычислительное устройство

`Device` - `sealed partial class : IPortController`, оборачивающий `DeviceCore` (ОЗУ + процессор + байты ввода-вывода), владеющий `ManualResetEventSlim _wakeSignal`, кэширующий `_processor` для горячих циклов и хранящий `_stepCounter`. Реализует `IPortController`, поэтому может быть зарегистрирован на `PortBus` через `ManagerDevices.TryAddDevice`.

| Метод | Назначение |
|---|---|
| `Run(ulong startIndex, long? stepLimit, bool showTimer)` | возвращает `ProcessorResult`; блокирующий запуск до завершения/сбоя; `stepLimit` - лимит шагов -> `InfinityLoop`; отрицательный лимит - `ArgumentOutOfRangeException` **до** `GlobalInit`; `Elapsed` измеряется только при `showTimer == true` (иначе `TimeSpan.Zero`); `Steps` - итоговый `StepCount` |
| `DebugRun(ulong start, long stepLimit, int delay, Action<ProcessorSnapshot>? onStep)` | возвращает `ProcessorResult`; запуск с задержкой (мс; `0` - без сна) и колбэком на шаг (до шага); отрицательные `stepLimit`/`delay` - исключение до `GlobalInit`; `Elapsed` всегда `TimeSpan.Zero` |
| `RunStep(ulong? start)` | инициализация без запуска цикла; `start ?? 0` - если `null`, `rIP` выставляется в `0` (конец ОЗУ идёт только в `rSP` в `LaunchProgramm`); выставляет `IsRunning = true` |
| `StepDebug(Action<ProcessorSnapshot>? OnStep)` / `BatchStepDebug(int count, Action<ProcessorSnapshot>? OnStep)` | ручные шаги; колбэк получает `Processor.CurrentProcessorSnapshot` **до** шага; no-op, если процессор не запущен |
| `Step()` / `BatchStep(int)` | ручные шаги; `BatchStep` с отрицательным `count` - исключение; `StepCount` растёт только пока процессор работает и не спит |
| `LoadProgram(ReadOnlySpan<byte>, ulong)` / `TryLoadProgram` | загрузка + `Processor.InitHeap` (`rHP = (loadAddress + programLength).AlignUp(8)`); `LoadProgram` бросает `InvalidOperationException` при выходе за границы, `TryLoadProgram` возвращает `false`; оба бросают `ObjectDisposedException` после `Dispose` |
| `Stop()` / `WakeProcessor()` / `EnqueueExternalCommand(uint)` | с другого потока: `Enqueue*` + `_wakeSignal.Set()` |
| `CopyRegisters` / `GetLastFault` / `ResetMemoryRam` / `ClearRegisters` | снимки/сброс (защищены `DeviceCore`: после `Dispose` - `ObjectDisposedException`) |
| `ReadPort` / `WritePort` | проверяют границы без исключений - возвращают `0`/игнорируют при выходе за `DeviceCore.IoMemory.Length` |
| `IsRunning` / `StepCount` / `MaxRamSize` / `NativeReadOnlyBuffer` | состояние и прямой доступ к ОЗУ |
| `Dispose()` / `~Device()` | вызывает `DeviceCore.Dispose()` (`Abort` + освобождение ОЗУ), затем `Set()` и `Dispose()` для `_wakeSignal`; последовательный повторный `Dispose` безопасен за счёт проверки `DeviceCore.IsDisposed`, но сама проверка не атомарна (см. "Что исправить") |

`Stop`/`WakeProcessor`/`EnqueueExternalCommand` - единственные методы, безопасные из другого потока (используют `Enqueue*` + `_wakeSignal.Set()`). `Run`/`DebugRun`/`Step`/`BatchStep`/`Dispose` - нет: освобождение ОЗУ при работающем цикле даёт use-after-free.

`StepCount` читается через `Volatile.Read`. `Step()` на каждом работающем не-спящем шаге пишет `_stepCounter + 1` через `Volatile.Write`. `Run` и `RunSimulationLoopWithLimit` не вызывают публичный `Step()`: они хранят `localSteps`, сбрасывают `_stepCounter` при `(localSteps & 0xFFF) == 0` (каждые 4096 не-спящих шагов), перед ожиданием сна и в конце цикла. `DebugRun` вызывает `Step()` на каждой итерации, поэтому обновляет счётчик каждый шаг. Возвращённый `Steps` и итоговый `StepCount` точны после запуска, но опрос `StepCount` из другого потока во время `Run` может видеть устаревшее значение до 4096 шагов.

### `ManagerDevices` - реестр

- `CreateDevice(RamSize, IProcessorPolicy)` - новый `Device` (не регистрирует).
- `TryAddDevice` - `IdState.Valid` при успехе; иначе `NotAssigned` (реестр заполнен), `SectorBusy` (сектор занят), `NoFreeSlot` (нет слота и ID), `Rejected` (`PortBus.RegisterDevice` вернул `false`). `out int id` получает `-1`/`-2`/`-3`/`-4`. **При отказе реестр не освобождает `device`** (с 0.42.0): владелец - вызывающий код, он обязан освободить устройство. `null` - `ArgumentNullException`; уже освобождённый реестр бросает `ObjectDisposedException` (и тоже не освобождает `device`). При `Valid` реестр забирает владение: `RemoveDevice` и `Dispose` освобождают контроллер.
- Слоты (`DeviceEntry`) переиспользуются: `IsFreed = true` сохраняет `Id`, чтобы при повторной регистрации `Id` оставался прежним.
- `Count` - живой счётчик (`_liveCount`), увеличивается в `TryAddDevice` и уменьшается в `RemoveDevice`; пересчёта O(n) нет.
- `GetAllDevices` - новый список `DeviceInfo`, отсортированный по `Id` (аллокация и сортировка на каждый вызов).
- `GetDevice(int)` / `TryGetDevice<T>(int, out T?)` - по `Id`; `TryGetDevice` требует `where T : class, IPortController`.
- `RemoveDevice`/`ChangeSector` - снятие/перерегистрация на `PortBus`; `ChangeSector` отклоняет занятый или вышедший за диапазон сектор и не меняет устройство.
- `Dispose` снимает все устройства с `PortBus`, освобождает контроллеры, очищает словарь и сбрасывает `_nextId`; идемпотентен через `Interlocked.Exchange(ref _disposed, 1)`. С `TryAddDevice` не синхронизируется (см. "Что исправить").
- `IsDisposed` (`Volatile.Read` по `_disposed`) сообщает состояние без исключения; остальные публичные члены после `Dispose` бросают `ObjectDisposedException`.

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

ProcessorResult result = device.Run(
    startIndex: 0,
    stepLimit: 10_000,
    showTimer: true);

ProcessorFault fault = result.Fault;
Console.WriteLine($"{fault.Status} @ 0x{fault.InstructionPointer:X}; steps={result.Steps}, elapsed={result.Elapsed}");
```

**Пошаговое выполнение в режиме отладки:**

```csharp
device.RunStep(start: 0);

device.StepDebug(step => Console.WriteLine($"IP=0x{step.GetRegister(RegType.rIP):X}"));
device.BatchStepDebug(3, OnStep: null);
```

**Быстрое пошаговое выполнение:**

```csharp
device.RunStep(start: 0);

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

var myDevice = new MyDevice();
IdState state = manager.TryAddDevice(myDevice, "my-dev", sector: 0, out int id);
if (state != IdState.Valid)
{
    Console.Error.WriteLine($"register failed: {state} (id={id})");
    myDevice.Dispose(); // отклонённое устройство остаётся во владении вызывающего
}
```

**Прямое чтение ОЗУ:**

```csharp
IReadOnlyNativeBuffer ram = device.NativeReadOnlyBuffer;
nuint n = (nuint)Math.Min((ulong)ram.Length, 64UL);
for (nuint i = 0; i < n; i++)
    Console.Write($"{ram[i]:X2} ");

byte[] dump64 = new byte[64];
ram.CopyTo(dump64); // IReadOnlyNativeBuffer.CopyTo(Span<byte>)

// !! после device.Dispose() и Length, и индексация бросят ObjectDisposedException
```

**Проверяемое чтение через MemoryBus (внутри своего обработчика):**

```csharp
ulong addr = 0x10;
if (!memoryBus.TryReadInt32LE(addr, out uint value))
{
    BiosStatus st = memoryBus.UpdateAndReadStatus();
    Console.Error.WriteLine($"{st} @ 0x{memoryBus.FaultData:X}");
}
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
- После неудачной проверяемой операции `MemoryBus` (`TryRead*`/`TryWrite*` вернул `false`) вызывать `UpdateAndReadStatus()`; он возвращает и сбрасывает статус. Успешный `Try*` его не трогает.
- Для диагностики использовать `TryPeek*` - он не сбрасывает статус и не портит `FaultData`.
- Помнить, что `ReadPort`/`WritePort` в `Device` **не бросают** - выход за границы даёт `0`/игнор, а не исключение.
- Вызывать `Stop`/`WakeProcessor`/`EnqueueExternalCommand` из другого потока, а `Run`/`Step`/`BatchStep`/`Dispose` - только из одного потока-координатора.
- Ранее сохранённый `IReadOnlyNativeBuffer` (как и `device.NativeReadOnlyBuffer`) остаётся валидной ссылкой после `device.Dispose()`, но его защищённые операции (`Length`, индексатор, `CopyTo`) бросают `ObjectDisposedException`, а не UB. Само свойство больше не падает с NRE.
- Освободить устройство самостоятельно, если `ManagerDevices.TryAddDevice` его отклонил - реестр забирает владение только при `IdState.Valid`.
- После `Processor.Abort()` считать процессор окончательно остановленным: `Step` не исполняет инструкции, а `LaunchProgramm`/`Reset` - no-op.
- `Processor.CurrentProcessorSnapshot` (свойство) возвращает новый `ProcessorSnapshot`; его можно сохранять и использовать после следующего шага.

**Что не стоит делать:**
- Полагаться на `_lastStatus` между операциями без `UpdateAndReadStatus` - статус "залипнет".
- Читать/писать в `_ioMemory`/`NativeMemoryBuffer` напрямую из другого потока во время `Run`.
- Регистрировать/снимать устройства (`RegisterDevice`/`UnregisterDevice`/`ChangeSector`) во время работы `Device.Run` - синхронизации нет.
- Использовать `NativeMemoryBuffer` напрямую после `Dispose` - UB, не исключение (защищены только `LoadProgram` и `NativeReadOnlyView`).
- Сохранять `IReadOnlyNativeBuffer`, полученный из `Device.NativeReadOnlyBuffer`, после `Dispose()` устройства - `ObjectDisposedException` при следующей индексации.
- Опрашивать `Device.StepCount` из другого потока во время `Run` в ожидании точного значения - он сбрасывается только каждые 4096 не-спящих шагов (используйте `ProcessorResult.Steps` после запуска).
- Рассчитывать, что `GetDiagnosticData()` сбросится `Processor.Reset()`: `Reset()` **сбрасывает** `_faultData`, но `GetLastFault()` после `Stop()` может вернуть `HostStopped`.

## Особенная информация

### WAsm / кроссплатформенность

| Аспект | Статус | Комментарий |
|---|---|---|
| Сборка в WAsm | !!️ | Собирается под `browser-wasm` без правок csproj, но `Device.Run`/`DebugRun` - синхронные блокирующие методы. На single-threaded WAsm они блокируют UI-поток. Требуется вынос в Web Worker или замена на async-цикл. |
| `NativeMemory` | !!️ | `NativeMemory.AllocZeroed`/`Free`/`Clear` работают на WAsm (линейная память emscripten). Но аллокация 2 GiB (`RamSize.GB2`) в браузере почти наверняка бросит `OutOfMemoryException` - лимит линейной памяти WAsm ~4 GiB на весь процесс, с фрагментацией. `MemoryBus`/`Device` не проверяют этот лимит. |
| `unsafe` / `byte*` | - | `NativeMemoryBuffer` - `unsafe`; WAsm поддерживает указатели. `Unsafe.ReadUnaligned`/`WriteUnaligned` работают. |
| `stackalloc` / `InlineArray` | - | `stackalloc` используется в `Processor.CurrentProcessorSnapshot` (32 × 8 байт на обращение). Регистры процессора - `fixed ulong[32]` в `unsafe struct ArrayRegisters`; `[InlineArray(32)]` используется в `ProcessorSnapshot` из `Common`. Оба варианта compile-time, AOT-friendly. |
| `Interlocked` / `Volatile` | !!️ | `Interlocked.Exchange` в `NativeMemoryBuffer.Dispose`, `DeviceCore.Dispose`, `ManagerDevices.Dispose`; `Volatile.Read/Write` в `Processor`, `Device`, `DeviceCore`, `ManagerDevices`, `NativeMemoryBuffer` - на single-threaded WAsm это no-op, но код работает. С threaded WAsm - атомарно. |
| `ConcurrentQueue<T>` | - | Две очереди в `Processor` (`_externalCommands`, `_statusFromSimulation`). На single-threaded WAsm - просто очередь; на threaded - lock-free. |
| `ManualResetEventSlim.Wait(...)` | !!️!!️ | В `Device.ProcessorSleepWait` - `_wakeSignal.Wait(_processorPolicy.SleepWaitTimeout)` (15 мс) блокирует текущий поток при `IsSleeping`, затем `Reset()`. В браузере - блокировка UI; на многопоточном WAsm/ARM - окно потери сигнала. |
| `Thread.Sleep(delay)` | !!️!!️ | `RunSimulationLoopDebug` - `Thread.Sleep(delay)`. В браузере - блокировка UI. |
| `Stopwatch` | - | `Run` при `showTimer: true` - `Stopwatch.GetTimestamp()`/`GetElapsedTime`; `DebugRun` всегда возвращает `TimeSpan.Zero`; на WAsm работает. |
| `IFileService` | n/a | В этой партии файлов интерфейса нет. |
| `Regex` / trimming | - | Regex не используется; нет рефлексии, `Type.GetType`, `Activator.CreateInstance`, `dynamic`. Trimming-совместимо. |
| AOT | - | Нет `Expression.Compile`, `MakeGenericMethod`/`MakeGenericType`. `switch` по опкодам в `Step` - AOT-friendly. Generic-код - только `TryGetDevice<T>`. |

**Итог:** код собирается под WAsm и AOT, но **синхронная блокирующая модель исполнения** (`Run`, `Thread.Sleep`, `ManualResetEventSlim.Wait`) не подходит для browser-WAsm в single-threaded режиме. `NativeMemory.AllocZeroed` работает, но большие `RamSize` (≥ `MB512`–`GB1`) рискуют `OutOfMemoryException`. Для production в браузере - Web Worker + async-цикл + RAM ≤ ~256 MiB.

### `Processor.Step` - порядок обработки

1. `CommandFetch()`: `Volatile.Read(ref _hasCommand)` - если `true`, **сначала** `Volatile.Write(ref _hasCommand, false)`, затем `ProcessExternalCommandsSlow`/`ProcessSimulationStatusSlow`.
2. Если `!Volatile.Read(ref _isRunning) | Volatile.Read(ref _isSleeping)` - выход (`|`, а не `||`).
3. Если `Volatile.Read(ref _aborted)` - `IsRunning = false` и выход (инструкция не выбирается и не исполняется).
4. `ip = rIP`; `ipBefore = ip`; если `!_ram.TryReadInt32LE(ip, out rawInst)` - `dat = RecordFaultContext(_ram.UpdateAndReadStatus(), _ram.FaultData)`; иначе `opCode = GetOpCode(rawInst)`, `rIP += 4`, `switch` по опкоду -> `BiosStatus`.
5. Если `dat != Success` - `_faultData = new(dat, _lastFaultData, ipBefore, opCode)`, `_lastFaultData = 0`, `Volatile.Write(ref _isRunning, !IsTerminal(dat) && _processorPolicy.ShouldContinue(_faultData))`.

`ProcessExternalCommandsSlow` очищает `_hasExternalCommand` **до** опустошения очереди и возвращает флаг, если очередь осталась непустой; `ProcessSimulationStatusSlow` делает то же для `_hasSimulationStatus`. `ExecuteExternalCommand` понимает только `END`/`HALT`/`WAKE`, остальные команды молча игнорирует.

### Флаги `rFL` и переходы

`ZeroFlagSet` - `(rFL & 1) != 0`; `NegativeFlagSet` - `(rFL & 2) != 0`; `CarryFlagSet` - `(rFL & 4) != 0`; `OverflowFlagSet` - `(rFL & 8) != 0`. `CMP` устанавливает Z/N/C (заём `v1 < v2`)/OF (`((v1 ^ v2) & (v1 ^ res)) >> 63`), `TEST` - только Z/N, C и OF сбрасываются. `JG` - `!Z & (N == OF)`, `JL` - `N != OF`; `JZ`/`JNZ` - `Z`/`!Z`; `JA` - `!C & !Z`, `JB` - `C`. `rFL` сбрасывается в `0` на `LaunchProgramm`.

### Стек и куча

`rSP` инициализируется в `LaunchProgramm` как `_ram.Length.AlignDown(8UL)`; `rHP` - в `Processor.InitHeap` как `(loadAddress + programLength).AlignUp(8)` (вызывается из `Device.LoadProgram`/`DeviceCore.LoadProgram`). `PUSH`/`CALL` проверяют `rSP < 8`, уменьшают на 8 и проверяют коллизию `rHP >= sp` **до** записи; `POP`/`RET` увеличивают на 8. `RET` проверяет `sp >= _stackBase` (пустой стек -> `StackUnderflow`) и `returnAddress < Length`. `_stackBase` сбрасывается в `Processor.Reset` (который после `Abort` - no-op).

### Потокобезопасность

- `Processor.Step`/`LaunchProgramm`/`Reset`/`InitHeap` - не потокобезопасны. `Abort()` пишет `_aborted` через `Volatile.Write`; `IsAborted`/`IsRunning`/`IsSleeping` читаются через `Volatile.Read`. Отмена необратима, после неё `LaunchProgramm`/`Reset` - no-op.
- `EnqueueBiosStatus`/`EnqueueExternalCommand` - безопасны из другого потока (очередь + `Volatile.Write`); порядок записи флагов исправлен, но `Reset` может потерять команду, пришедшую во время очистки.
- `Device.Stop`/`WakeProcessor`/`EnqueueExternalCommand` - безопасны (делегируют в `Processor` + `_wakeSignal.Set()`). После `Dispose` `Stop` и `EnqueueExternalCommand` бросают `ObjectDisposedException` через `DeviceCore`; у `WakeProcessor` явной проверки `Dispose` нет.
- `PortBus.RegisterDevice`/`UnregisterDevice` - не потокобезопасны.
- `ManagerDevices` - не потокобезопасен, кроме идемпотентного `Dispose` (`Interlocked.Exchange`) и `IsDisposed` (`Volatile.Read`); `TryAddDevice` всё ещё может гоняться с `Dispose` (см. "Что исправить").
- `MemoryBus` - не потокобезопасен (`_lastStatus`/`_faultData` без синхронизации); `TryPeek*` тоже.
- `NativeMemoryBuffer.Dispose` - `Interlocked.Exchange`, повторный вызов безопасен; `Read*`/`Write*`/индексатор после `Dispose` - UB.
- `Processor.CurrentProcessorSnapshot` - не потокобезопасен (читает регистры без синхронизации с `Step`); сам `_faultData` тоже читается без `Volatile`.
- `DeviceCore.Dispose` идемпотентен через `Interlocked.Exchange`; `Device.Dispose` дополнительно делает `Set()`/`Dispose()` для `_wakeSignal` после неатомарной проверки `_core.IsDisposed`, поэтому конкурентные вызовы `Device.Dispose` не синхронизированы.

### Ограничения платформ

- Целевой framework: `net10.0`; `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`.
- `unsafe` - в `NativeMemoryBuffer` и в `Processor.ArrayRegisters` (`fixed ulong[32]`); `MemoryBus`/`PortBus`/`Device`/`DeviceCore` - managed.
- `[MethodImpl(AggressiveInlining)]`/`[AggressiveOptimization]` - оптимизация под JIT; в AOT/WAsm инлайнер ведёт себя иначе.
- `Nullable=enable`, `ImplicitUsings=enable`.

### Что этот модуль не делает

- Не содержит реализации `IFileService` - только работает с ОЗУ и портами.
- Не предоставляет async API в `Kernel` - `Run`, `Step`, `BatchStep` синхронные; `AsyncDevice` живёт в `Nantuc.VmApplication.Extension`.
- Не управляет жизненным циклом процесса - это `VmApplication`.
- Не парсит байткод `.bin`/`.nanas` - только исполняет 32-битные слова через `Processor.Step`.

## Что исправить

### Корректность и опасные места

1. **`Device.Dispose` не дожидается остановки цикла.** `DeviceCore.Dispose()` вызывает `Processor.Abort()` и сразу `Ram.Dispose()`; `Device.Dispose()` затем делает `Set()`/`Dispose()` для `_wakeSignal`. Если `Run`/`DebugRun` исполняется в другом потоке, `Abort` замечается только в начале следующего `Step`, а текущий шаг/цикл ещё может трогать ОЗУ (use-after-free), и цикл может ждать на уже освобождённом `_wakeSignal` (`ProcessorSleepWait`). `Device.Dispose` также проверяет `_core.IsDisposed` без синхронизации, поэтому конкурентные вызовы `Dispose` могут оба трогать `_wakeSignal`. Нужен явный контракт "Dispose только после остановки" либо ожидание `IsRunning == false` с таймаутом.

2. **`Processor.Step`: политика может зациклить выборку.** Если `IProcessorPolicy.ShouldContinue` вернёт `true` для `SegmentationFault`/`AlignmentFault` на выборке, `rIP` не сдвигается - `Run` без `stepLimit` крутится на одном адресе. Стоит сделать ошибки выборки терминальными или считать их в лимите.

3. **`Device`/`DeviceCore` после `Dispose`.** Защищённые члены `DeviceCore` (`LoadProgram`, `TryLoadProgram`, `ResetMemoryRam`, `Stop`, `EnqueueExternalCommand`, `GetLastFault`, `CopyRegisters`, `ClearRegisters`) бросают `ObjectDisposedException`; `Device.Run`/`DebugRun`/`RunStep` попадают в `ThrowIfDisposed` через `GlobalInit`. Остальные члены `Device` (`Step`, `BatchStep`, `StepDebug`, `BatchStepDebug`, `ReadPort`, `WritePort`, свойства, `WakeProcessor`) освобождение не проверяют. После `Abort` процессор сообщает `IsRunning == false` только после следующего `Step`, поэтому `StepDebug` ещё может снять снимок освобождённой ОЗУ. Нужен единый контракт для всех точек входа.

4. **`MemoryBus` после `Dispose` защищён лишь частично.** `_memory` и `_length` - `readonly`, поэтому `Length`/`IsDisposed`/`NativeReadOnlyBuffer` больше не дают NRE. Но `TryRead*`/`TryWrite*`/`TryPeek*`/`*UnSafe` не вызывают `ThrowIfDisposed` и разыменовывают освобождённый нативный указатель (UB/AccessViolation); `LoadProgram` бросает ODE, а `ClearMemory` молча ничего не делает. Нужен `ObjectDisposedException` во всех публичных точках входа или явная документация UB.

5. **`NativeMemoryBuffer`: контракт `Dispose` неоднороден.** `LoadProgram`/`CopyTo` бросают ODE, `Clear` молча пропускает, индексатор/`Read*`/`Write*` - UB. `IsDisposed` и финализатор корректны. Нужен единый контракт.

6. **`Processor.Reset` теряет команды при гонке.** Очереди очищаются `TryDequeue`-циклом, затем флаги сбрасываются без `Volatile`: `Enqueue*` между опустошением и сбросом теряет команду. Нужен lock или документированный запрет.

7. **Смешанная модель памяти в `Processor`.** `IsRunning`/`IsSleeping`/`IsAborted` теперь читаются через `Volatile.Read`, но записи в `LaunchProgramm`/`Reset`/`ExecuteExternalCommand` остаются обычными; `_faultData`/`_hasCommand` тоже пишутся без барьеров. На x86 работает, на ARM/WAsm-threaded гарантий нет.

8. **`LaunchProgramm` не очищает очереди** (в отличие от `Device.GlobalInit`, который вызывает `Reset`); публичный вызов `Processor.LaunchProgramm` после `HALT`/`Stop` оставляет старые команды/статусы.

9. **`Device.ProcessorSleepWait`: окно потери сигнала.** `Wait(timeout)` + `Reset()`: `Set()` из `Stop`/`WakeProcessor` между возвратом `Wait` и `Reset` теряется (до 15 мс). Нужен `Wait` в цикле по `IsSleeping` или auto-reset событие.

10. **`Device` не проверяет `Dispose`** в `Step`/`BatchStep`/`StepDebug`/`BatchStepDebug`/`ReadPort`/`WritePort`/`WakeProcessor` и в свойствах состояния; у `DeviceCore` также нет проверок в `ReadPort`/`WritePort`/`WakeProcessor` и его свойствах. После `Dispose` `StepDebug`/`BatchStepDebug` могут ещё снять снимок освобождённой ОЗУ, пока `IsRunning` всё ещё `true`.

11. **`RunStep` выставляет `IsRunning = true`**, поэтому последующий `Run` бросает `ThrowIfRun`. Это стоит явно описать (или не считать `RunStep` запуском).

12. **`onStep` вызывается до шага.** `StepDebug`/`BatchStepDebug`/`RunSimulationLoopDebug` снимают состояние до `Step()`, хотя имя намекает на колбэк после шага (текущей XML у `Device.StepDebug`/`BatchStepDebug` нет); в `RunSimulationLoopDebug` снимок ещё и до проверки лимита (после последнего шага колбэка нет, зато есть лишний перед первым). Нужно зафиксировать контракт.

13. **`Device.GetLastFault` после `Stop`** может вернуть `HostStopped`: `Stop` ставит статус в очередь, и он обработается следующим `Step`, даже если программа уже завершилась.

14. **`ExecuteExternalCommand` молча игнорирует неизвестные опкоды** - нет ни сбоя, ни диагностики.

15. **`ProcessSimulationStatusSlow` записывает `OpCode = 0`** (`NOP`) в `ProcessorFault`, теряя реальный опкод; `FaultData` для таких статусов - `_lastFaultData` (обычно 0).

### API и контракты

16. **`ManagerDevices.TryAddDevice`: устаревший/неполный XML** - `<param name="device">` до сих пор утверждает, что при любом отказе с `IdState` устройство всегда очищает ресурсы, а текст `<exception>` - что освобождённый реестр освобождает переданный `device`. С 0.42.0 код не делает ни того, ни другого: отклонённое устройство остаётся у вызывающего, а освобождённый реестр только бросает `ObjectDisposedException`. Нет `<param>` для `name`/`sector`/`id` и `<returns>`. Нужно исправить XML или вернуть поведение.

17. **`ManagerDevices.Dispose` заявлен конкурентно-идемпотентным**, но `Interlocked.Exchange` использует только сам `Dispose`; `TryAddDevice` проверяет `_disposed` и добавляет устройство без блокировки: устройство может попасть в уже очищенный словарь и не быть освобождено. Проверку и добавление нужно синхронизировать.

18. **`ManagerDevices.FindFreeSlot` - линейный поиск** по словарю; при большом числе устройств лучше очередь свободных слотов.

19. **`PortBus` разрешает один и тот же `IPortUse` в нескольких секторах**; `UnregisterDevice` не проверяет владельца. Для `ChangeSector` это удобно, но контракт не описан.

20. **`Processor` требует конкретный `PortBus`** вместо `IPortBus` (breaking change в 0.32.0). Это убирает возможность подставить свою реализацию `IPortBus` в `Processor` и усложняет изолированное тестирование; держите конструктор на интерфейсе, пока не понадобятся члены, специфичные для `PortBus`.

21. **`Device.LoadProgram` бросает `InvalidOperationException` при выходе адреса за границы**, а `MemoryBus.LoadProgram` в той же ситуации - `ArgumentOutOfRangeException`. Нужно унифицировать тип исключения (или описать оба контракта).

22. **`Processor.InitHeap` не проверяет `loadAddress + length <= Length`** - публичный вызов может выставить `rHP` за пределами ОЗУ.

### Документация

23. **XML-документация неполная:** `Processor.Step`, `LaunchProgramm`, `Reset`, `InitHeap`, `Enqueue*`, `CopyRegisters`, `GetDiagnosticData`, `InitRegHP`, `Abort`, `IsAborted`, `IsRunning`, `IsSleeping`, `CurrentProcessorSnapshot`; `Device` (`IsRunning`, `StepCount`, `MaxRamSize`, `NativeReadOnlyBuffer`, `Step`, `BatchStep`, `RunStep`, `StepDebug`, `BatchStepDebug`, `Dispose`); большая часть `DeviceCore`; `ManagerDevices` (`ctor`, `TryAddDevice`); `MemoryBus.TryPeekInt64LE`, `LastStatus`, `IsDisposed`; `NativeMemoryBuffer.CopyTo`. Включить `GenerateDocumentationFile` + `CS1591`.

24. **`Nantuc.Kernel.csproj`:** `<TargetFrameworks>` при одном TFM; нет `GenerateDocumentationFile`/`WarningsAsErrors` для CS1570/CS1572/CS1573/CS1574 - дрейф XML не ловится сборкой.

### Тесты и производительность

25. **Тесты Kernel теперь лежат в `tests/Nantuc.VmApplication.Tests/Kernel`** (`ProcessorTests`, `MemoryBusTests`, `PortBusTests`, `ManagerDevicesTests`, `DeviceTests`), плюс `NanasmEncoderCompatibilityTests` - побайтовая сверка `ProgramBuilder` с текстовым nanasm. Покрыты исполнение инструкций, флаги/переходы, стек/`CALL`/`RET`, сбои, снимки, проверяемый доступ к ОЗУ, sector math, id/переиспользование слотов и контракты `Dispose`. Не покрыты: финализатор `NativeMemoryBuffer`, гонки `Processor.Reset`/`Abort`/`Dispose`, `DeviceCore`, пакетный `ProcessorResult`/`StepCount` и поведение WAsm/AOT.

26. **`Processor.Step` остаётся самым большим dispatch** (cyclomatic 53, MI 27.8 по `docs/Metrics/METRICS-Nantuc.Kernel.md`); следующие горячие точки - `InstructionBodyLOAD`/`InstructionBodySTORE` (cognitive 9 каждая). `CommandFetch` вынесен, но dispatch остаётся большим; следить метрикой и покрытием.

27. **`ManagerDevices.GetAllDevices`** сортирует и аллоцирует список на каждый вызов - при частых опросах нужен кэш/`IReadOnlyList`.

28. **`Device.StepCount` - обычный `long`, читается через `Volatile.Read`**, а `Step()` пишет `Volatile.Write(_stepCounter + 1)` (не атомарно). `Run`/`RunSimulationLoop*` кэшируют `localSteps` и сбрасывают счётчик каждые 4096 не-спящих шагов, при сне и в конце цикла, поэтому опрос во время `Run` может быть устаревшим. Это монотонный счётчик для одного потока-координатора, а не потокобезопасная метрика; не используйте его для межпоточной синхронизации.
