# Nantuc.Contracts - README

> Контракты платформы Nantuc: интерфейсы шины портов, процессора, политик падения и оптимизаций.  
> Единственный слой, от которого зависят и `Kernel`, и `VmApplication`, и `Extensions`.  
> [← Корень](../README.ru.md), [Common](../../src/Nantuc.Common/README.ru.md), [Kernel](../../src/Nantuc.Kernel/README.ru.md)

## Содержание
- [Об этом модуле](#об-этом-модуле)
- [Дерево локального проекта](#дерево-локального-проекта)
- [API](#api)
- [Примеры для API](#примеры-для-api)
- [Приближенность модуля к пользователю](#приближенность-модуля-к-пользователю)
- [Особенная информация](#особенная-информация)

## Об этом модуле

`Nantuc.Contracts` - это слой абстракций платформы. Здесь нет ни логики процессора, ни шин, ни устройств, ни состояния: только `interface`-ы, `readonly record struct`-ы для результатов и один `readonly struct` с валидацией (`OptimizationId`). Всё, что должен уметь вызывать пользователь ядра, объявлено здесь; реализация живёт в `Kernel`/`VmApplication`/`Extensions`.

Модуль зависит только от `Nantuc.Common` (для `BiosStatus` и `ProcessorFault`). `Kernel` зависит от `Contracts`, `VmApplication` - от `Kernel`, `Extensions` - от `Contracts`/`Common`. `Contracts` - единственная точка, где эти три слоя сходятся без циклических ссылок.

Ключевые роли модуля:
- Шина портов: `IPortBus`, `IPortUse`, `IPortController`, `ReadPortResult`.
- Процессор: `IProcessorPolicy` (с кэшированным `Default`).
- Оптимизации: `OptimizationId`, `OptimizationLogEntry`, `IReadOnlyLogOptimization`.
- Устройства: `DeviceInfo`, `IReadOnlyNativeBuffer`.
- Результаты замеров: в `Contracts` их нет - с 0.36 запуск возвращает `Nantuc.Common.ProcessorResult(ProcessorFault Fault, TimeSpan Elapsed, long Steps)`; `TimeSimulationResult` удалён.

Проект - листовой по зависимостям (только `Common`), не содержит `unsafe`, `NativeMemory`, `Regex` и рефлексии.

## Дерево локального проекта

Все типы живут в namespace `Nantuc.Contracts`, структура плоская:

```
Nantuc.Contracts/
├── Nantuc.Contracts.csproj    # net10.0, ProjectReference: Common
├── DeviceInfo.cs                     # readonly record struct DeviceInfo
├── IReadOnlyNativeBuffer.cs          # interface IReadOnlyNativeBuffer (Length, indexer, CopyTo overloads)
├── IPortBus.cs                       # interface IPortBus
├── IPortController.cs                # interface IPortController : IPortUse, IDisposable
├── IPortUse.cs                       # interface IPortUse
├── IProcessorPolicy.cs          # interface IProcessorPolicy + nested DefaultProcessorPolicy
├── IReadOnlyLogOptimization.cs       # interface IReadOnlyLogOptimization
├── OptimizationId.cs                 # readonly struct OptimizationId
├── OptimizationLogEntry.cs           # readonly record struct OptimizationLogEntry
└── ReadPortResult.cs                 # readonly record struct ReadPortResult
```

Замечания по организации:
- Файлы `OptimizationId.cs` и `OptimizationLogEntry.cs` - имя файла соответствует имени типа (ранее было `TypeOptimization.cs` с типом `OptimizationId` - теперь переименовано).
- `IPortController.cs` - однострочный, но с `///`, `<see>`-ссылками на `IPortUse`/`IDisposable` и `<remarks>` о том, что dispose вызывает владелец шины, а устройство нельзя использовать после dispose.
- `IProcessorPolicy` содержит вложенный `private class DefaultProcessorPolicy : IProcessorPolicy`. Он реализует только `ShouldContinue` и наследует члены интерфейса по умолчанию (`SleepWaitTimeout`, `AllowUnsafeOpCodes`). Это нестандартно для контрактов, но осознанно: "политика по умолчанию" - часть контракта.
## API

### Общая картина

В модуле - 7 `interface` и 4 `struct`/`record struct`. Публичная поверхность:

| Тип | Вид | Назначение |
|---|---|---|
| `IPortBus` | `interface` | `ReadPort(ulong)`, `WritePort(ulong, byte)`, `WakeProcessor(ulong)` |
| `IPortUse` | `interface` | `ReadPort(ulong)`, `WritePort(ulong, byte)`, `WakeProcessor()` |
| `IPortController` | `interface : IPortUse, IDisposable` | Композиция "устройство на шине + освобождение" |
| `ReadPortResult` | `readonly record struct` | `(byte Data, BiosStatus Status)` |
| `IProcessorPolicy` | `interface` + `Default` | `ShouldContinue(in ProcessorFault)`; `Default` - кэшированный singleton |
| `IReadOnlyLogOptimization` | `interface` | `Id`, `GetLogs()` |
| `OptimizationId` | `readonly struct` | Валидированный идентификатор `[a-z0-9.-]{1,128}` |
| `OptimizationLogEntry` | `readonly record struct` | `(int Pass, string Message)` |
| `DeviceInfo` | `readonly record struct` | `(int Id, uint Sector, string? Name)` |
| `IReadOnlyNativeBuffer` | `interface` | `Length: nuint`, `this[nuint]: byte`, пять перегрузок `CopyTo` |

### Шина портов

**`IPortBus`** - шина портов "только для I/O": без регистраций, без валидаторов. Адреса - `ulong`. `ReadPort` возвращает `ReadPortResult` (данные + статус), `WritePort` возвращает `BiosStatus`, `WakeProcessor` - `bool`. XML прямо инструктирует: "сначала проверяйте `Status`, потом `Data`".

**`IPortUse`** - контракт устройства на шине. Отличие от `IPortBus`: `ReadPort` возвращает просто `byte` без статуса, `WakeProcessor()` - без адреса (пробуждает сам себя). Смещения - относительно начала сектора устройства.

**`IPortController`** - композиция `IPortUse + IDisposable`, маркер "устройство с ресурсами". В XML `<remarks>` указано: dispose вызывает владелец шины; устройство нельзя использовать после dispose.

**`ReadPortResult`** - `readonly record struct (byte Data, BiosStatus Status)`. Конструктор требует оба значения; значения `Status` по умолчанию нет. XML на `<param>` есть, а XML `IPortBus.ReadPort` предписывает сначала проверить `Status` и только потом читать `Data`.

### Процессор

**`IProcessorPolicy`** - политика остановки процессора при `ProcessorFault`:

```csharp
public interface IProcessorPolicy
{
    public static IProcessorPolicy Default { get; } = new DefaultProcessorPolicy();
    private class DefaultProcessorPolicy : IProcessorPolicy
    {
        public bool ShouldContinue(in ProcessorFault fault) => fault.Status == BiosStatus.Success;
    }

    TimeSpan SleepWaitTimeout => TimeSpan.FromMilliseconds(15);

    bool AllowUnsafeOpCodes => false;

    bool ShouldContinue(in ProcessorFault fault);
}
```

### Оптимизации

**`OptimizationId`** - `readonly struct` с валидацией. Принимает только `[a-z0-9.-]`, длина 1..128. Конструктор бросает на невалидном входе, `TryParse` - не бросает (для парсинга пользовательского ввода). `default(OptimizationId)` - единственное невалидное значение (`IsValid == false`, `Value == null`). Сравнение - `StringComparison.Ordinal` (`Equals`, `CompareTo` через `String.CompareOrdinal`), определены операторы `==`, `!=`, `<`, `>`, `<=`, `>=`. Культура не влияет - WAsm-safe.

**`OptimizationLogEntry`** - `readonly record struct (int Pass, string Message)`. XML summary описывает неизменяемую запись журнала оптимизатора (номер прохода и сообщение); `<param>` на `Pass`/`Message` есть.

**`IReadOnlyLogOptimization`** - `Id: OptimizationId`, `GetLogs(): IReadOnlyList<OptimizationLogEntry>`. XML `<remarks>` у `GetLogs` утверждает, что возвращается снимок: новый список на каждый вызов, который не обновляется при добавлении новых записей. Inline-комментарий `// снимок` рядом с методом остался.

### Устройства и результаты

**`DeviceInfo`** - `readonly record struct (int Id, uint Sector, string? Name)`. XML на структуре и `<param>` есть. `Name` - nullable `string?`.

**`IReadOnlyNativeBuffer`** - read-only буфер: `Length: nuint`, `this[nuint index]: byte` и пять перегрузок `CopyTo`: `(Span<byte> destination, nuint start, nuint length)`, `(Span<byte> destination, int start, int length)`, `(Span<byte> destination, nuint length)`, `(Span<byte> destination, int length)` и `(Span<byte> destination)`. XML-комментарии есть только у `Length` и индексатора. Несмотря на "Native" в имени, сам интерфейс - managed. Реализация может быть над `NativeMemory`, но это забота реализующего слоя (см. [WAsm](#wasm--кроссплатформенность)). Дополнительные помощники (`ToArray`, `CopyTo` с `Span`/`Memory`/`Stream`/типизированными элементами, `TryCopyTo`, `Read<T>`) предоставляет отдельный статический класс `ReadOnlyNativeBufferExtensions` в `Nantuc.VmApplication.Extensions.DeviceCtx` (`Nantuc.VmApplication.Extension/DeviceCtx/ReadOnlyNativeBufferExtensions.cs`); к `Contracts` они не относятся.

**Результаты замеров** - `TimeSimulationResult` удалён из `Contracts` в 0.36. Теперь запуск возвращает `ProcessorResult(ProcessorFault Fault, TimeSpan Elapsed, long Steps)`, объявленный в `Nantuc.Common` (`ProcessorFault.cs`). `Elapsed` измеряется только при включённом таймере (`LaunchOptions.ShowTimer`).

## Примеры для API

**Чтение/запись через шину портов:**

```csharp
using Nantuc.Common;
using Nantuc.Contracts;

void WriteByte(IPortBus bus, ulong address, byte value)
{
    BiosStatus status = bus.WritePort(address, value);
    if (status != BiosStatus.Success)
        Console.Error.WriteLine($"write failed: {status}");
}

byte ReadByteChecked(IPortBus bus, ulong address)
{
    ReadPortResult r = bus.ReadPort(address);
    if (r.Status != BiosStatus.Success)
        throw new InvalidOperationException($"read failed: {r.Status}");
    return r.Data;
}
```

**Реализация устройства на шине:**

```csharp
public sealed class UartDevice : IPortController
{
    public byte ReadPort(ulong offset) => offset switch
    {
        0 => 0x00, // RX (нет данных)
        _ => 0x00,
    };

    public void WritePort(ulong offset, byte value)
    {
        if (offset == 1) Console.Write((char)value); // TX
    }

    public void WakeProcessor() { /* ничего */ }

    public void Dispose() { /* освободить ресурсы */ }
}
```

**Проверка политики после падения:**

```csharp
IProcessorPolicy policy = IProcessorPolicy.Default;

ProcessorFault fault = new(
    Status: BiosStatus.DivOnZero,
    FaultData: 0,
    InstructionPointer: 0x40,
    OpCode: OpCode.DIV);

if (!policy.ShouldContinue(in fault))
    Console.Error.WriteLine($"stop: {fault.Status}");
```

**Работа с идентификатором оптимизации:**

```csharp
// Валидный id: только нижний регистр ASCII
var id = new OptimizationId("ir");
Console.WriteLine(id.Value);      // "ir"
Console.WriteLine(id.IsValid);    // true

// Парсинг пользовательского ввода
if (OptimizationId.TryParse("inline.func", out var parsed))
    Console.WriteLine(parsed);
else
    Console.Error.WriteLine("invalid id");

// default - единственное невалидное значение
OptimizationId invalid = default;
Console.WriteLine(invalid.IsValid);          // false
Console.WriteLine(invalid);                   // "OptimizationId(invalid)"
```

**Снимок логов оптимизации:**

```csharp
IReadOnlyLogOptimization log = /* ... */;
OptimizationId id = log.Id;
IReadOnlyList<OptimizationLogEntry> entries = log.GetLogs();

foreach (OptimizationLogEntry e in entries)
    Console.WriteLine($"[pass {e.Pass}] {e.Message}");
```

## Приближенность модуля к пользователю

Средняя. Контракты - это то, что видит автор расширений и пользователь `VmApplication`, но не то, что пишет автор программы на Nantuc C.

- Автор расширений (кастомное устройство, дизассемблер, отладчик) реализует `IPortUse`/`IPortController`/`IReadOnlyNativeBuffer` - и это его основной вход в платформу.
- Автор компилятора оптимизаций работает с `OptimizationId`/`OptimizationLogEntry`/`IReadOnlyLogOptimization`.
- Автор программы на Nantuc C/nanasm этот модуль не импортирует - он работает через `VmApplication`.

**Что стоит делать:**
- Реализовывать `IPortUse` (а не `IPortBus`) для собственных устройств; `IPortBus` - это шина, не устройство.
- Читать `ReadPortResult.Status` первым делом, `Data` - только если `Success`.
- Использовать `OptimizationId.TryParse` для пользовательского ввода и конструктор - для заведомо валидных констант.
- Возвращать `in ProcessorFault` из ядра и принимать его `in` в `ShouldContinue` - без копирования.
- `IProcessorPolicy.Default` - кэшированный singleton (static initializer); для production с особыми требованиями к политике - своя реализация.

**Что не стоит делать:**
- Читать `Data`, не проверив `Status` - у `ReadPortResult` нет "успешного" значения по умолчанию; нужно передать оба значения, а `Status` - индикатор ошибки.
- Реализовывать `IPortBus` в своём коде без реальной регистрации устройств - это не "устройство", а "шина".
- Полагаться на `Default`-политику в production без понимания, что она продолжает только для `BiosStatus.Success` (для `NullDeviceOutput`, `NullDeviceInput` и любого другого статуса, отличного от `Success`, возвращает `false`).
- Кэшировать `IReadOnlyLogOptimization.GetLogs()` - это снимок по контракту (см. `<remarks>` у метода интерфейса); каждый вызов возвращает новый список, а добавленные позже записи в нём не отражаются.
- Считать `Default` "новым экземпляром на каждый вызов" - это кэшированный singleton.
- Использовать `IPortController` после `Dispose` - dispose вызывает владелец шины, а устройство после этого использовать нельзя.

## Особенная информация

### WAsm / кроссплатформенность

| Аспект | Статус | Комментарий |
|---|---|---|
| Сборка в WAsm | - | Нет `unsafe`, `DllImport`, `LibraryImport`. Все типы - `interface`/`readonly struct`. Собирается под `browser-wasm` без правок csproj. |
| `Interlocked` / `Volatile` | - | Не используются. `IProcessorPolicy.Default` - `static`-свойство с кэшированным экземпляром (static initializer). |
| `Regex` / trimming | - | Regex не используется; нет рефлексии, `Type.GetType`, `Activator.CreateInstance`, `dynamic`. `OptimizationId` валидирует строку посимвольно (`foreach (char c in value)`), без `Regex`. Trimming-совместимо. |
| AOT | - | Нет `Expression.Compile`, `MakeGenericMethod`/`MakeGenericType`. `in ProcessorFault` - AOT-friendly. |

**Итог:** контракты полностью совместимы с WAsm (interpreter и AOT) и trimming.

### Формат `OptimizationId`

- Допустимые символы: `[a-z0-9.-]`. Только нижний регистр ASCII; `_`, `:`, `/`, пробелы - запрещены.
- Длина: 1..`MaxLength = 128`.
- `default(OptimizationId)` - единственное невалидное значение; конструктор `new OptimizationId(...)` всегда даёт валидный экземпляр (или бросает).
- Сравнение - `StringComparison.Ordinal` / `String.CompareOrdinal`; culture-independent.
- Персистентность / well-known id: XML summary называет идентификатор стабильным и говорит, что well-known идентификаторы предоставляются статическими полями, но `<remarks>` и код говорят обратное - well-known идентификаторы **не предоставляются полями**; создавайте id через конструктор или `TryParse`. Статических полей с well-known id в коде нет.

### `IProcessorPolicy` как контракт

- `Default` - статическое свойство с **кэшированным экземпляром** `DefaultProcessorPolicy` (static initializer). Создаётся один раз при первом обращении к типу `IProcessorPolicy`; повторные чтения `Default` возвращают тот же экземпляр.
- `DefaultProcessorPolicy.ShouldContinue` возвращает `true` только для `BiosStatus.Success`; для `NullDeviceOutput`, `NullDeviceInput` и любого другого статуса, отличного от `Success`, возвращает `false`. Члены интерфейса по умолчанию задают `SleepWaitTimeout` = 15 мс и `AllowUnsafeOpCodes` = `false`.
- Приватный вложенный класс - нестандартное для контрактов решение, но допустимое: "политика по умолчанию" - часть контракта, а не отдельная реализация в `Kernel`.

### `IPortBus` vs `IPortUse`

- `IPortBus.ReadPort(ulong address)` -> `ReadPortResult (Data, Status)` - адрес на шине, статус возвращается.
- `IPortUse.ReadPort(ulong offset)` -> `byte` - смещение внутри сектора устройства, статуса нет. Ошибки - либо исключение, либо `0` (не задокументировано).
- `IPortBus.WritePort(ulong, byte)` -> `BiosStatus` - ошибка возвращается.
- `IPortUse.WritePort(ulong, byte)` -> `void` - ошибки не возвращаются; реализация либо бросает, либо глотает.
- Асимметрия по дизайну: шина знает об ошибках, устройство - нет. Потребитель должен понимать, на каком уровне работает.

### Endianness

В `Nantuc.Contracts` не определён. `OptimizationId` - символьный, к endianness не относится. `ReadPortResult`/`DeviceInfo` - уже распакованные значения. Порядок байт на проводе - забота `Kernel`.

### Ограничения платформ

- Целевой framework: `net10.0`. В самом `Contracts` нет `extension`-блоков (extension-члены для `IReadOnlyNativeBuffer` живут в `Nantuc.VmApplication.Extensions`).
- `unsafe` в этом модуле нет.
- `Nullable=enable`, `ImplicitUsings=enable`.
- `[DebuggerDisplay]` есть только на `OptimizationId`. На `ReadPortResult`/`OptimizationLogEntry`/`DeviceInfo` - нет; `record struct` генерирует нормальный `ToString()` из коробки.

### Что этот модуль не делает

- Не содержит реализаций - только интерфейсы и DTO. Единственное исключение - `private class DefaultProcessorPolicy` внутри `IProcessorPolicy` (это "политика по умолчанию", часть контракта).
- Не содержит изменяемого состояния, кэшей и счётчиков; единственный кэшированный объект - статический экземпляр `IProcessorPolicy.Default`.
- Не знает про `ManagerDevices`, `MemoryBus`, `Processor` - только про `BiosStatus` и `ProcessorFault` из `Common`.
- Не объявляет `ProcessorResult`: эта record struct живёт в `Nantuc.Common`.
- Не реализует `IReadOnlyNativeBuffer` над `NativeMemory` - только объявляет интерфейс; реализация - в слое, который знает про `NativeMemory`.

Правило "куда положить тип": примитив без поведения -> `Common`; интерфейс/контракт -> `Contracts`; всё, что исполняет или хранит состояние -> `Kernel`.
