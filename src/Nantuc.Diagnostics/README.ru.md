# Nantuc.Diagnostics - README

> Общий модуль диагностики: коды ошибок, шаблоны сообщений, `ErrorReporter`, `CodeException` и типизированные аргументы диагностики `DiagnosticData`.
> Выделен из ядра, чтобы авторы компиляторов и расширений могли использовать единый механизм ошибок и подменять провайдер сообщений, не трогая `Nantuc.Kernel`.
> [← Корень](../README.ru.md), [Common](../../src/Nantuc.Common/README.ru.md), [Contracts](../../src/Nantuc.Contracts/README.ru.md), [Kernel](../../src/Nantuc.Kernel/README.ru.md), [Compiler](../../src/Nantuc.Compiler/README.ru.md)

## Содержание
- [Об этом модуле](#об-этом-модуле)
- [Дерево локального проекта](#дерево-локального-проекта)
- [API](#api)
- [Примеры для API](#примеры-для-api)
- [Приближенность модуля к пользователю](#приближенность-модуля-к-пользователю)
- [Что исправлено в этой версии](#что-исправлено-в-этой-версии)
- [Особенная информация](#особенная-информация)
  - [`DiagnosticData` и AOT](#diagnosticdata-и-aot) **[NEW]**

## Об этом модуле

`Nantuc.Diagnostics` - автономный модуль диагностики, который обслуживает компилятор Nantuc C, ассемблер Nanasm и потенциально любые другие backend'ы/расширения. Namespace - `Nantuc.Diagnostics`, и этот проект не зависит ни от одного другого проекта Nantuc - в `.csproj` нет ни одного `ProjectReference`. Это сделано намеренно: автору компилятора не нужно тянуть ядро (`Processor`, `MemoryBus`, нативные буферы, unsafe), чтобы просто бросать осмысленные ошибки с кодами.

Ключевые роли:
- `ErrorCode` - единый enum кодов ошибок, сгруппированных по подсистемам (General, Lexer, Parser, CodeGen, Asm).
- `IErrorMessageProvider` - точка расширения для локализации и кастомизации сообщений; содержит `static Default`.
- `DefaultErrorMessageProvider` - встроенный провайдер с английскими шаблонами; `overrides` **мержатся** поверх стандартных шаблонов.
- `DiagnosticData` - **типизированный аргумент диагностики** (заменяет `object`); создаётся явно через `DiagnosticData.Of(...)` или конструктор (неявных конверсий нет). **[NEW]**
- `ErrorReporter` - **instance-класс** (не статический) для бросания ошибок; предоставляет `ErrorMessageProvider` как get-only свойство экземпляра, без глобального mutable state. **[BREAKING]**
- `CodeException` - `Exception` с `ErrorCode` и `NumericCode`.

Философия модуля: код ошибки - это стабильный контракт (число, не строка), сообщение - это сменный ресурс (шаблон, не хардкод), аргументы - типизированные `DiagnosticData` (не `object`). Это позволяет:
- Тестировать компилятор по `ErrorCode`, не парся строки.
- Локализовать сообщения без пересборки ядра.
- Давать конечному пользователю русский/английский/любой язык через свой `IErrorMessageProvider`.
- Гарантировать AOT-совместимость на уровне аргументов диагностики (без рефлексии, без боксинга enum'ов).

> **XML-документация:** документированы `ErrorCode` (каждый член), `ErrorReporter` (класс и методы), `IErrorMessageProvider` (интерфейс, `Default`, `GetMessage`), `DefaultErrorMessageProvider` (класс и публичные члены), `CodeException` (класс и члены). `DiagnosticData` документирован частично: XML есть у `Text`, а у конструктора и фабрик `Of` его нет.

## Дерево локального проекта

Все типы - в namespace `Nantuc.Diagnostics`, структура плоская:

```
Nantuc.Diagnostics/
├── Nantuc.Diagnostics.csproj   # net10.0, без ProjectReference
├── CodeException.cs                   # class : Exception, c ErrorCode/NumericCode
├── DefaultErrorMessageProvider.cs     # FrozenDictionary шаблонов + overrides (мерж) + TryGetTemplate
├── DiagnosticData.cs                  # readonly record struct - типизированный аргумент диагностики [NEW]
├── ErrorCode.cs                       # enum ErrorCode (диапазоны 1000/1100/1200/1300/1400)
├── IErrorMessageProvider.cs           # interface + static Default
└── ErrorReporter.cs                   # class (instance): Throw/Throw<T> + ErrorMessageProvider
```

## API

### Общая картина

| Тип | Вид | Default-реализация | Назначение |
|---|---|---|---|
| `ErrorCode` | `enum` | - | Стабильные числовые коды ошибок |
| `IErrorMessageProvider` | `interface` | **да, через `static Default`** | Форматирование сообщения по коду и типизированным аргументам |
| `DefaultErrorMessageProvider` | `class` | - | Встроенные английские шаблоны + `overrides` (мерж) + `TryGetTemplate` |
| **`DiagnosticData`** | `readonly record struct` | - | **Типизированный аргумент диагностики (замена `object`); явные фабрики, неявных конверсий нет** **[NEW]** |
| **`ErrorReporter`** | **`sealed class`** (не `static`) **[BREAKING]** | - | Instance-фасад для бросания `CodeException` |
| `CodeException` | `class : Exception` | - | Исключение с `ErrorCode` и `NumericCode` |

**Default-реализация интерфейса есть только у `IErrorMessageProvider`** - через `static IErrorMessageProvider Default { get; } = new DefaultErrorMessageProvider();`. Это согласуется с `IProcessorPolicy.Default` в `Contracts` и даёт единый паттерн "где живёт default" - на самом интерфейсе, а не на `ErrorReporter`.

### `ErrorCode` - единый enum

Сгруппирован по подсистемам, числовые диапазоны:

| Диапазон | Подсистема | Коды |
|---|---|---|
| 1000–1001 | Общие | `NotSupported`, `NotImplemented` |
| 1100–1102 | Лексер | `Lexer_UnexpectedCharacter`, `Lexer_InvalidNumber`, `Lexer_UnterminatedString` |
| 1200–1210 | Парсер | `Parser_UnknownType` (1200), `Parser_ExpectedToken` (1201), `Parser_UnexpectedToken` (1202), `Parser_InvalidAssignment` (1203), `Parser_ArraySizeNotConstant` (1204), `Parser_UnknownDirective` (1205), `Parser_StructNotDefined` (1206), `Parser_InvalidCharLiteral` (1207), `Parser_IncludeAmbiguous` (1208), `Parser_IncludeNotFound` (1209), `Parser_NestingTooDeep` (1210) |
| 1300–1321 | CodeGen | `CodeGen_UnknownTypeSize` (1300) ... `CodeGen_DirectStructLoadStore` (1313), `CodeGen_BreakOutsideLoop` (1314), `CodeGen_ContinueOutsideLoop` (1315), **`CodeGen_AssignmentToConst` (1316)**, **`CodeGen_IncrementOfConst` (1317)**, `CodeGen_DuplicateLabel` (1318), `CodeGen_UndefinedLabel` (1319), `CodeGen_NotEnoughRegisters` (1320), `CodeGen_ArgumentIndexOutOfRange` (1321) |
| 1400–1404 | Asm | `Asm_UndefinedLabel`, `Asm_DuplicateLabel`, `Asm_InvalidInstruction`, `Asm_UnknownRegister`, `Asm_UnknownMnemonic` |

**Конвенция префикса имени файла (0.43, breaking):** шаблоны `Lexer_*` (1100–1102) и `Parser_*` (1200–1207, 1210) начинаются с `{0}` = имя исходного файла, поэтому вызывающий код обязан передать `DiagnosticData.Of(fileName)` первым аргументом. `Parser_IncludeAmbiguous` (1208) и `Parser_IncludeNotFound` (1209) сохраняют собственные трёхаргументные шаблоны и не требуют отдельного префикса с именем файла.

Правило "код ошибки - это контракт": **не меняйте числа существующих кодов** после релиза. Тесты компилятора и внешние тулы будут опираться на них. Новые коды - только с новым номером.

### `IErrorMessageProvider` - точка расширения

```csharp
public interface IErrorMessageProvider
{
    static IErrorMessageProvider Default { get; } = new DefaultErrorMessageProvider();
    string GetMessage(ErrorCode code, params ReadOnlySpan<DiagnosticData> args);  // [BREAKING]
}
```

- `static Default` - единая точка "что такое default-провайдер". `ErrorReporter` инициализируется через него, а не создаёт `new DefaultErrorMessageProvider()` у себя.
- `params ReadOnlySpan<DiagnosticData>` - C# 13+ (`params` для `ReadOnlySpan`). Для `DiagnosticData` (value type) нулевой набор -> `ReadOnlySpan<DiagnosticData>.Empty`; аргументы остаются значениями `DiagnosticData` и не боксятся в `object[]`. **[NEW]**
- Контракт не требует бросать из `GetMessage` для неизвестного кода - это решает реализация. `DefaultErrorMessageProvider` возвращает fallback-строку `$"No message template for error code {(int)code}"`; кастомный провайдер вправе вернуть `$"Error {(int)code}"`.

### `DiagnosticData` - типизированный аргумент диагностики **[NEW]**

```csharp
public readonly record struct DiagnosticData
{
    public string Text { get; }
    public DiagnosticData(string? text) => Text = text ?? string.Empty;
    public override string ToString() => Text;

    public static DiagnosticData Of(bool value) => new(value ? "true" : "false");
    public static DiagnosticData Of(string? value) => new(value ?? "null");
    public static DiagnosticData Of<T>(T value) where T : IBinaryNumber<T>
        => new(value.ToString(null, CultureInfo.InvariantCulture));
    public static DiagnosticData Of<T>(T? value) where T : struct, IBinaryNumber<T>
        => new(value?.ToString(null, CultureInfo.InvariantCulture) ?? "null");
}
```

- Хранит **готовую строку** (`Text`), построенную в момент создания. `Text` никогда не `null`: `new DiagnosticData(null)` даёт `""`, а `Of((string?)null)` - строку `"null"`. Никакого `string.Format(object[])`, никакого виртуального `ToString()` на формат-времени, никакого боксинга int/char/enum.
- **Неявных конверсий нет** (удалены в 0.16.3): каждый аргумент создаётся явно через `DiagnosticData.Of(...)` или `new DiagnosticData(text)`. Пример: `thrower.Throw(code, DiagnosticData.Of("x"), DiagnosticData.Of(42))`.
- **Явные фабрики** - `Of(bool)` даёт `"true"`/`"false"` в нижнем регистре; `Of(string?)` возвращает строку или `"null"` для `null`; `Of<T>(T)` ограничен `IBinaryNumber<T>` и форматирует с `InvariantCulture`; `Of<T>(T?)` (тоже `T : struct, IBinaryNumber<T>`) для `null` возвращает `"null"`.
- **Неявного оператора для enum нет** - он привёл бы к `Enum.ToString()` (reflection-adjacent, AOT-риск). Для enum'ов используйте явные switch-хелперы (например, `TokenTypeExtension.AsText` в компиляторе) и оборачивайте полученную строку в `DiagnosticData.Of(...)`. **[AOT]**

**Соглашение:** аргумент `DiagnosticData` для enum'а должен приходить уже как `string` или как `DiagnosticData`, построенный без `Enum.ToString()`. Для числовых аргументов `DiagnosticData.Of(...)` форматирует с `InvariantCulture`.

### `DefaultErrorMessageProvider` - встроенные шаблоны

```csharp
public class DefaultErrorMessageProvider(
    FrozenDictionary<ErrorCode, string>? overrides = null)  // [BREAKING] FrozenDictionary, не Dictionary
    : IErrorMessageProvider
{
    public static FrozenDictionary<ErrorCode, string> DefaultTemplates { get; }
    public IReadOnlyDictionary<ErrorCode, string> Templates { get; }

    protected virtual string? TryGetTemplate(ErrorCode code);
    public string GetMessage(ErrorCode code, params ReadOnlySpan<DiagnosticData> args);
}
```

- Шаблоны по умолчанию - `FrozenDictionary<ErrorCode, string>`, read-only после инициализации. `DefaultTemplates` отдаёт именно `FrozenDictionary`, так что привести обратно к мутабельному `Dictionary` нельзя.
- `Templates` - `IReadOnlyDictionary` (внутри `ReadOnlyDictionary<,>`), актуальные шаблоны **этого экземпляра** (стандартные + `overrides`).
- `TryGetTemplate` - `protected virtual` точка расширения. `GetMessage` действительно вызывает `TryGetTemplate`, поэтому override работает.
- **`overrides` теперь мержится поверх стандартных** (раньше - заменял). Совпадающие ключи перезаписываются, остальные наследуются из дефолтного набора. `MergeTemplates` копирует `templates` в новый `Dictionary`, потом накрывает `overrides`. **[FIX]**
- `string.Format(template, parts)` - где `parts` - `string[]`, построенный из `args[i].Text`. `string[]` ковариантен `object[]`, поэтому `string.Format` получает тот же массив без копии. Боксинг отсутствует: элементы уже строки.
- Если аргументы не переданы (`args.IsEmpty`), `GetMessage` возвращает шаблон дословно, поэтому плейсхолдеры вроде `{0}` остаются в строке.
- Для кода без шаблона `GetMessage` возвращает fallback `$"No message template for error code {(int)code}"` - не бросает исключение и не вызывает `ErrorCode.ToString()`.
- Сообщения - на английском. Локализация - через замену `IErrorMessageProvider`, не через редактирование этого класса.

Примеры шаблонов:

| Код | Шаблон | Аргументы (`DiagnosticData`) |
|---|---|---|
| `Lexer_UnexpectedCharacter` | `"{0}: unexpected character '{1}' at {2}:{3}"` | `string file`, `char`, `int line`, `int col` |
| `Parser_ExpectedToken` | `"{0}: expected '{1}', got '{2}' at {3}:{4}"` | `string file`, `string expected`, `string got`, `int line`, `int col` |
| `CodeGen_UnknownField` | `"Field '{0}' not found in struct '{1}'"` | `string field`, `string struct` |
| `Asm_DuplicateLabel` | `"Label '{0}' already defined at position {1}"` | `string label`, `int pos` |
| `CodeGen_BreakOutsideLoop` | `"Operator \"break\" outside loop"` | - |
| **`CodeGen_AssignmentToConst`** | **`"Cannot assign to const '{0}'"`** | **`string varName`** **[NEW]** |
| **`CodeGen_IncrementOfConst`** | **`"Cannot increment/decrement const '{0}'"`** | **`string varName`** **[NEW]** |
| `CodeGen_DuplicateLabel` | `"Label '{0}' is already defined in function '{1}'"` | `string label`, `string function` |
| `CodeGen_UndefinedLabel` | `"Undefined label '{0}' in function '{1}'"` | `string label`, `string function` |
| `CodeGen_NotEnoughRegisters` | `"Not enough registers to map scratch roles around locked registers"` | - |
| `CodeGen_ArgumentIndexOutOfRange` | `"ABI argument index {0} is out of range (supported: 0..3)"` | `int index` |

Полный порядок аргументов задаётся словарём шаблонов в `DefaultErrorMessageProvider`; таблица выше перечисляет основные случаи.

### `ErrorReporter` - instance-фасад **[BREAKING]**

```csharp
public sealed class ErrorReporter(IErrorMessageProvider? provider)
{
    public IErrorMessageProvider ErrorMessageProvider { get; } = provider ?? IErrorMessageProvider.Default;

    [DoesNotReturn] [MethodImpl(MethodImplOptions.NoInlining)]
    public void Throw(ErrorCode code, params ReadOnlySpan<DiagnosticData> args);

    [DoesNotReturn] [MethodImpl(MethodImplOptions.NoInlining)]
    public T Throw<T>(ErrorCode code, params ReadOnlySpan<DiagnosticData> args);
}
```

- **Не `static class`.** `ErrorReporter` теперь instance-класс. Каждый компилятор/ассемблер создаёт свой экземпляр: `new ErrorReporter(provider)` и передаёт его как зависимость.
- `ErrorMessageProvider` - **get-only свойство экземпляра**, инициализируется один раз в конструкторе (в remarks экземпляр описан как неизменяемый после конструирования). Глобального mutable state нет; чтобы сменить политику, создайте новый `ErrorReporter`.
- **`provider == null`** -> используется `IErrorMessageProvider.Default`.
- `Throw(code, args)` - бросает `CodeException(code, ErrorMessageProvider.GetMessage(code, args))`. `[DoesNotReturn]` + `[MethodImpl(NoInlining)]` - JIT не инлайнит бросающий путь.
- `Throw<T>(code, args)` - то же, но возвращает `T`, чтобы использовать в выражениях: `return x ?? thrower.Throw<Foo>(code)`. `[DoesNotReturn]` гарантирует, что компилятор не будет ругаться на "возврат без значения".
- **Extension-методы `ValidateAllCodesCovered`/`TryValidateAllCodesCovered` удалены.** Валидация покрытия теперь - задача тестов. **[BREAKING]**

### `CodeException` - исключение

```csharp
public class CodeException(ErrorCode errorCode, string message) : Exception(message)
{
    public ErrorCode ErrorCode { get; }
    public int       NumericCode => (int)ErrorCode;
}
```

- Наследует `Exception`, `Message` - отформатированное сообщение.
- `ErrorCode` - типизированный код для `catch`/логики. `NumericCode` - для логов и внешних систем.
- Primary constructor (C# 12+) - лаконично, но нет конструктора с `innerException`.
- Нет `[Serializable]`/`ISerializable` - в современном .NET это уже не требуется.

## Примеры для API

**Создание экземпляра и базовое бросание:**

```csharp
using Nantuc.Diagnostics;

// Один экземпляр на компилятор/парсер/ассемблер
var thrower = new ErrorReporter(provider: null);   // -> IErrorMessageProvider.Default

if (current is null)
    thrower.Throw(ErrorCode.Lexer_UnexpectedCharacter,
        DiagnosticData.Of("main.nc"), DiagnosticData.Of(c), DiagnosticData.Of(line), DiagnosticData.Of(col));
// компилятор знает, что дальше код недостижим (DoesNotReturn)
```

**Использование в выражении (`Throw<T>`):**

```csharp
Foo foo = MaybeGet() ?? thrower.Throw<Foo>(
    ErrorCode.CodeGen_UndefinedVariable, DiagnosticData.Of(variableName));
```

**Ловля по коду:**

```csharp
try
{
    Parse(source, thrower);
}
catch (CodeException ex) when (ex.ErrorCode == ErrorCode.Parser_ExpectedToken)
{
    Console.WriteLine($"syntax: {ex.Message}");
}
catch (CodeException ex)
{
    Console.WriteLine($"error {ex.NumericCode}: {ex.Message}");
}
```

**Свой провайдер (русские сообщения):**

```csharp
public sealed class RussianMessageProvider : IErrorMessageProvider
{
    private static readonly FrozenDictionary<ErrorCode, string> _t =
        new Dictionary<ErrorCode, string>
        {
            [ErrorCode.Lexer_UnexpectedCharacter] = "{0}: неожиданный символ '{1}' в {2}:{3}",
            [ErrorCode.Parser_ExpectedToken]      = "{0}: ожидался '{1}', получен '{2}' в {3}:{4}",
            [ErrorCode.CodeGen_AssignmentToConst] = "Нельзя присвоить значение const-переменной '{0}'",
            // ...
        }.ToFrozenDictionary();

    public string GetMessage(ErrorCode code, params ReadOnlySpan<DiagnosticData> args)
        => _t.TryGetValue(code, out var t)
            ? (args.IsEmpty ? t : string.Format(t, args.ToArray().Select(a => a.Text).ToArray()))
            : $"Ошибка {(int)code}";
}

var thrower = new ErrorReporter(new RussianMessageProvider());
```

**Наследование от `DefaultErrorMessageProvider` (переопределение пары шаблонов):**

```csharp
public sealed class MyProvider : DefaultErrorMessageProvider
{
    // TryGetTemplate действительно вызывается из GetMessage - override работает
    protected override string? TryGetTemplate(ErrorCode code) => code switch
    {
        ErrorCode.Parser_ExpectedToken => "{0}: ожидался '{1}', получен '{2}' ({3}:{4})",
        _ => base.TryGetTemplate(code),   // fallback на встроенные английские
    };
}

var thrower = new ErrorReporter(new MyProvider());
```

**`overrides` - теперь мерж, не замена:** **[FIX]**

```csharp
// Только точечные переопределения - все остальные коды берутся из дефолтного набора
var p = new DefaultErrorMessageProvider(new Dictionary<ErrorCode, string>
{
    [ErrorCode.Lexer_UnexpectedCharacter] = "Custom 1",
    [ErrorCode.Parser_ExpectedToken]      = "Custom 2",
}.ToFrozenDictionary());

// Работает и для кодов, которых нет в overrides:
p.GetMessage(ErrorCode.CodeGen_UndefinedVariable, DiagnosticData.Of("x"));
// -> "Undefined variable 'x'" (из стандартных шаблонов)
```

**Изоляция провайдеров между инстансами:** **[BREAKING]**

```csharp
var throwerA = new ErrorReporter(new RussianMessageProvider());
var throwerB = new ErrorReporter(provider: null);   // -> Default (английский)

// Нет глобального состояния: A и B не влияют друг на друга.
```

## Приближенность модуля к пользователю

Средняя. Для конечного пользователя (того, кто пишет на Nantuc C/nanasm) модуль не виден - ошибки приходят как `CodeException` с готовым сообщением. Для автора компилятора/ассемблера/расширения - это основной инструмент диагностики.

- Пользователь языка: видит `ex.Message` в консоли. Если язык локализован через `thrower.ErrorMessageProvider` - видит на своём языке. Импортировать этот модуль ему не нужно.
- Автор компилятора (Nantuc C, Nanasm, сторонние): создаёт `ErrorReporter` с нужным провайдером и использует `thrower.Throw` + `ErrorCode`. Может подменить провайдер через конструктор.
- Автор хост-приложения (IDE, REPL, CI): ловит `CodeException`, разбирает `ErrorCode`/`NumericCode`. Может создать `ErrorReporter` со своим провайдером для каждого запроса/сессии.
- Автор ядра - не должен использовать этот модуль для внутренних ошибок. Ядро работает с `BiosStatus`/`ProcessorFault` (`Common`), а не с `CodeException`.

**Что стоит делать:**
- Бросать `thrower.Throw` из frontend'а (Lexer/Parser/CodeGen) и assembler'а, а не `throw new Exception(...)`: это даёт стабильный `ErrorCode` для тестов.
- **Создавать `ErrorReporter` один раз на компилятор/сессию и передавать как зависимость** (constructor injection). Компилятор уже это делает: `FunctionGenerator(asm, structTable, ErrorReporter)`.
- В тестах ловить `CodeException` и проверять `ex.ErrorCode`, а не `ex.Message` - сообщения могут локализоваться.
- Использовать `thrower.Throw<T>` в выражениях (`??`, тернарниках) - это его основное назначение.
- Оборачивать аргументы явно через `DiagnosticData.Of(...)` (или `new DiagnosticData(text)`) - неявных конверсий нет.

**Что не стоит делать:**
- Использовать `ErrorReporter` в `Kernel`/`Contracts`/`Common` - там своя модель ошибок (`BiosStatus`).
- Полагаться на глобальный mutable state для провайдера - его больше нет; создавайте новый `ErrorReporter` при необходимости.
- Кидать `CodeException` вручную (`new CodeException(...)`) - используйте `thrower.Throw`, чтобы сообщение шло через провайдер.
- Передавать в аргументы сырые строки/числа напрямую - неявных конверсий нет; оборачивайте их в `DiagnosticData.Of(...)`, и не передавайте `object` (бокс enum'ов/структур).
- Полагаться на `Enum.ToString()` для аргументов - используйте явные switch-хелперы (например, `TokenTypeExtension.AsText` в компиляторе).

## Что исправлено в этой версии

По сравнению с прошлой фиксацией `Nantuc.Diagnostics`:

- **Шаблоны Lexer/Parser начинаются с имени исходного файла (0.43, breaking).** Шаблоны `Lexer_*` (1100–1102) и `Parser_*` (1200–1207, 1210) начинаются с `{0}` = имя исходного файла; `Parser_IncludeAmbiguous` (1208) и `Parser_IncludeNotFound` (1209) сохраняют прежний порядок аргументов. Вызывающий код передаёт `DiagnosticData.Of(fileName)` первым аргументом. **[BREAKING]**
- **`Parser_IncludeNotFound = 1209` и `Parser_NestingTooDeep = 1210`** перечислены в таблице `ErrorCode` и имеют шаблоны в `DefaultErrorMessageProvider`.
- **У `DiagnosticData` нет неявных конверсий.** Все аргументы создаются через `DiagnosticData.Of(...)` или `new DiagnosticData(text)`; `new DiagnosticData(null)` -> `""`, `Of((string?)null)` -> `"null"`, `Of<T>(T?)` с `null` -> `"null"`.
- **`DefaultErrorMessageProvider.GetMessage` возвращает fallback-строку для отсутствующего шаблона** (`"No message template for error code {number}"`) вместо исключения; fallback использует `(int)code` и больше не вызывает `ErrorCode.ToString()`. **[FIX]**
- **`ErrorReporter` - `sealed`, а `ErrorMessageProvider` - get-only свойство экземпляра** (в remarks экземпляр описан как неизменяемый после конструирования), а не мутабельное поле. Для смены политики создайте новый `ErrorReporter`.
- **`ErrorReporter` - instance, не `static`.** **[BREAKING]** Убран глобальный mutable `ErrorMessageProvider` static-поле. Теперь у каждого компилятора свой провайдер; thread-safety - по построению. `Throw`/`Throw<T>` - instance-методы.
- **`DiagnosticData` - типизированные аргументы вместо `object`.** **[BREAKING]** `GetMessage(ErrorCode, params ReadOnlySpan<DiagnosticData>)`. Убран boxing `int`/`char`/enum, убрана рефлексия на формат-времени. Аргумент `DiagnosticData(string? text)` строит строку при создании.
- **Неявной конверсии из enum нет** - она привела бы к `Enum.ToString()` (AOT-риск). Enum'ы передаются как `string`, подготовленная явным switch-хелпером, и оборачиваются в `DiagnosticData.Of(...)`.
- **`overrides` в `DefaultErrorMessageProvider` теперь мержится, а не заменяет.** **[FIX]** `MergeTemplates(templates, overrides)` копирует стандартные шаблоны и накрывает их `overrides`. Раньше передача одного кастомного сообщения отрезала все встроенные - исправлено.
- **`overrides` принимает `FrozenDictionary<ErrorCode, string>`, а не `Dictionary`.** **[BREAKING]** Гарантия, что переданный словарь не мутируют после конструирования.
- **`ErrorCode` получил XML-документацию на каждый член.** Полностью, включая `<remarks>` для `CodeGen_AssignmentToConst`/`CodeGen_IncrementOfConst` с перечислением триггеров. **[FIX]**
- **Новые `ErrorCode.CodeGen_AssignmentToConst = 1316` и `CodeGen_IncrementOfConst = 1317`** - для `const`-нарушений. С шаблонами в `DefaultErrorMessageProvider`. **[NEW]**
- **`ValidateAllCodesCovered`/`TryValidateAllCodesCovered` удалены.** **[BREAKING]** Валидация покрытия - задача тестов, а не runtime-API.
- **`ErrorReporter` XML-документация добавлена.** `<summary>`, `<param>`, `<remarks>`, `<exception>` на классе и обоих `Throw`/`Throw<T>`. **[FIX]**
- **`DefaultErrorMessageProvider` XML-документация добавлена.** `<summary>` с явным упоминанием мержа, `<param>` на `overrides`. **[FIX]**
- **`CodeException` XML-документация добавлена** (с опечатками `ошиибки`/`ввиде`).
- **`params ReadOnlySpan<DiagnosticData>`** - для `DiagnosticData` (value type) нулевой набор -> `ReadOnlySpan.Empty`, без аллокаций. `string[]` для `string.Format` ковариантен `object[]`, без копии.

## Особенная информация

### Модель ошибок: `ErrorCode` vs `BiosStatus`

| Механизм | Модуль | Когда | Что значит |
|---|---|---|---|
| `ErrorCode` + `CodeException` | `Diagnostics` | компиляция/ассемблирование | "ваш исходник не компилируется" |
| `BiosStatus` + `ProcessorFault` | `Common` | исполнение байткода | "ваша программа упала в рантайме" |

`Diagnostics` не используется ядром (`Kernel`/`Contracts`/`Common`). Если вы пишете runtime-код и хотите сообщить об ошибке - используйте `BiosStatus`/`ProcessorFault`, а не `CodeException`.

### Стабильность кодов

- Числа `ErrorCode` - wire-format. Не меняйте их после релиза.
- `NumericCode` - для логов, CI-парсинга, внешних тулов.
- Удаление `ErrorCode`-значения - breaking change. Помечайте `[Obsolete]`, но не удаляйте, пока не выйдет major.
- Шаблоны в `DefaultErrorMessageProvider.templates` - тоже контракт (порядок аргументов). Если меняете шаблон - либо сохраняйте порядок аргументов, либо документируйте как breaking.
- Диапазоны по подсистемам - соглашение: `1000` - общие, `1100` - Lexer, `1200` - Parser, `1300` - CodeGen, `1400` - Asm. Свободные номера внутри диапазона можно занимать; переходить на чужой диапазон - нет.

### `IErrorMessageProvider.Default` - почему `static` на интерфейсе

```csharp
static IErrorMessageProvider Default { get; } = new DefaultErrorMessageProvider();
```

Это C# 11+ static-член интерфейса с реализацией по умолчанию. Он не виртуален для реализаций (`Default` - это `static`, а не `static abstract`), поэтому `MyProvider.Default` вернёт тот же `DefaultErrorMessageProvider`, а не `MyProvider`. Это ожидаемо: `Default` - "что считается дефолтом в платформе", а не "дефолт для этого типа".

### `DiagnosticData` и AOT **[NEW]**

`DiagnosticData` спроектирован так, чтобы весь путь аргументов диагностики был AOT-safe:

| Механизм | AOT-риск | Что делать |
|---|---|---|
| `new DiagnosticData(string?)` | нет | `null` становится `""` |
| `DiagnosticData.Of(string?)` | нет | `null` становится `"null"` |
| `DiagnosticData.Of(bool)` | нет | `"true"` / `"false"` |
| `DiagnosticData.Of<T>(T)` / `Of<T>(T?)`, `T : IBinaryNumber<T>` | без рефлексии; constrained `ToString(null, CultureInfo.InvariantCulture)` | Числовые типы (`int`, `uint`, `long`, `ulong`, `char`, ...); `null` становится `"null"` |
| аргументы-enum'ы | неявной конверсии из enum нет | Преобразуйте явным switch-хелпером (например, `TokenTypeExtension.AsText`) и оберните строку в `DiagnosticData.Of(...)` |
| `string.Format(template, string[])` | нет (элементы уже строки, нет `IFormattable`-пути) | - |
| fallback в `GetMessage` | нет: используется `(int)code` | - |

**Итог:** `DiagnosticData` AOT-safe для всех типовых вызовов (`string`, `bool`, числовые типы). Неявных конверсий нет: создавайте аргументы явно через `DiagnosticData.Of(...)` или `new DiagnosticData(...)`. Для enum'ов передавайте готовую строку из явного switch-хелпера.

### `params ReadOnlySpan<DiagnosticData>` - особенности

- Требует C# 13+ (для `params` на `ReadOnlySpan<T>`); проект таргетит `net10.0`, где это работает.
- `DiagnosticData` - `readonly record struct`, value type: нулевой набор аргументов -> `ReadOnlySpan<DiagnosticData>.Empty`. Аргументы остаются значениями `DiagnosticData` - боксинга в `object[]` нет.
- `DiagnosticData` уже содержит готовую строку `Text`; строка создаётся при построении аргумента (`DiagnosticData.Of(...)` или конструктор), а не на формат-времени.
- Если у вызывающего уже есть `ReadOnlySpan<DiagnosticData>` - он может передать его напрямую, без обёртки.

### Ограничения платформ

- `net10.0`. `params ReadOnlySpan<DiagnosticData>`, `FrozenDictionary`, `ReadOnlyDictionary`, `[DoesNotReturn]`, primary constructors, `readonly record struct` - всё есть. На `net8.0`/`net9.0` часть не соберётся.
- `unsafe` отсутствует - модуль безопасен для WAsm/AOT и окружений с запретом `unsafe`.
- `FrozenDictionary` - в AOT работает, но инициализация чуть дороже, чем у обычного `Dictionary`. Один раз на процесс - норм.
- Локализация - `DefaultErrorMessageProvider` не использует `CultureInfo.CurrentUICulture`; сообщения всегда на английском. Если нужна локализация через `ResourceManager` - реализуйте свой `IErrorMessageProvider`.
- **`ErrorReporter` - instance:** для WAsm/AOT это даже лучше, чем static mutable state: нет глобального поля, которое нужно синхронизировать между запросами.

### Что этот модуль не делает

- Не форматирует ошибки в JSON/структурированный вид - только строка (`GetMessage`).
- Не содержит severity-уровней (Error/Warning/Info) - только ошибки.
- Не содержит source-позиций (файл, строка, столбец) как полей - они передаются аргументами в шаблон.
- Не знает про `IProcessorPolicy`/`BiosStatus` - это runtime-модель, отдельно.
- Не зависит от других проектов Nantuc - можно подключать в любой .NET-проект как "Nantuc-style diagnostics".

Правило "куда положить тип": код ошибки/исключение/провайдер сообщений/аргумент диагностики -> `Diagnostics`; runtime-статус -> `Common`; контракт -> `Contracts`; реализация исполнения -> `Kernel`.
