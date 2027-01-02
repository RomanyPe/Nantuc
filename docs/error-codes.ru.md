# Коды ошибок компилятора

> Справочник по `ErrorCode` (`Nantuc.Kernel.Diagnostics`).
> Числовые значения — **стабильный контракт**: они встречаются в логах, телеметрии,
> JSON и тестах. Существующие значения нельзя изменять; новые можно добавлять
> только в конец соответствующей сотни.
>
> `[← Корень](../README.md), [Kernel.Diagnostics](../../src/Nantuc.Kernel.Diagnostics/README.md)`

## Содержание

- [Соглашения](#соглашения)
- [Диапазоны](#диапазоны)
- [Общие коды (1000–1099)](#общие-коды-10001099)
- [Лексер (1100–1199)](#лексер-11001199)
- [Парсер (1200–1299)](#парсер-12001299)
- [Генератор кода (1300–1399)](#генератор-кода-13001399)
- [DirectAssembler (1400–1499)](#directassembler-14001499)
- [Как добавить новый код](#как-добавить-новый-код)
- [Как переопределить текст](#как-переопределить-текст)
- [Примеры](#примеры)

## Соглашения

1. **Номера стабильны.** `NumericCode` из `CodeException` является частью контракта.
   После того как код был выпущен в релизе, его номер нельзя менять.
2. **Один код — один шаблон.** Каждый `ErrorCode` должен иметь запись
   в `DefaultErrorMessageProvider.templates`. Этот инвариант проверяется тестом
   `DefaultTemplates_HasEntryForEveryDefinedCode`.
3. **Плейсхолдеры — `string.Format`.** Шаблон получает `{0}`, `{1}`, ... из
   `DiagnosticData`. Количество плейсхолдеров должно совпадать с количеством аргументов
   в месте вызова; компилятор это не проверяет.
3. **Плейсхолдеры — `string.Format`.** Шаблон получает `{0}`, `{1}`, ... из
   `DiagnosticData`. Количество плейсхолдеров должно совпадать с количеством аргументов
   в месте вызова; компилятор это не проверяет.
4. **Префикс файла для кодов лексера/парсера.** Шаблоны в диапазонах `Lexer_*` (1100–1102)
   и `Parser_*` (1200–1217, кроме кодов include 1208/1209) начинаются с
   `{0}` = имя исходного файла. Это позволяет инструментарию показывать
   `main.nc: expected ';', got '}' at 10:5` без разбора текста сообщения.
   `Lexer` получает имя файла через `Lexer._fileName`, `Parser` — через
   `Parser._fileName`; оба передаются из `ProjectBuilder.ParseCFile`.
5. **Локализация** — через `IErrorMessageProvider` (см.
   [Как переопределить текст](#как-переопределить-текст)). Встроенный набор —
   только английский.
6. **Расположение в исходном коде.** `CodeException.SourceSpan` содержит сведения об участке исходного кода (имя файла `FileName`, начальные и конечные номер строки и столбец, смещение и длину), если они известны. Парсер языка C заполняет поле `ASTNode.SourceSpan`, ассемблер — `AsmItem.SourceSpan`, а при возникновении ошибок на этапах генерации кода или ассемблирования соответствующий диапазон передается через `ErrorReporter.CurrentSourceSpan` (или посредством явной перегрузки метода `Throw(..., SourceSpan, ...)`). Механизм хостинга сохраняет эти данные в `DiagnosticResult.SourceSpan`, а интерфейс командной строки (CLI) добавляет информацию о местоположении к тексту диагностического сообщения. Кроме того, `ErrorReporter` передает этот диапазон в метод `IErrorMessageProvider.GetMessage(code, sourceSpan, args)`. Стандартный провайдер сообщений добавляет префикс `файл:строка:столбец`, если в отформатированном сообщении еще нет указания на файл; при этом устаревшие перегрузки методов и шаблоны остаются без изменений.

## Диапазоны

| Диапазон | Подсистема | Количество | Статус |
|---|---|---|---|
| 1000–1099 | Общие | 2 | стабильно |
| 1100–1199 | Лексер | 3 | стабильно |
| 1200–1299 | Парсер | 18 | стабильно |
| 1300–1399 | Генератор кода (CodeGen) | 20 | стабильно |
| 1400–1499 | DirectAssembler | 5 | стабильно |
| 1500+ | - | 0 | свободно |

**Всего определено 48 кодов.**

---

## Общие коды (1000–1099)

| Код | Значение | Шаблон | Когда возникает |
|---|---:|---|---|
| `NotSupported` | 1000 | `Not supported: {0}` | Операция/функция недоступна в текущей конфигурации. Используется редко — в основном для возможностей, отключённых флагом сборки. |
| `NotImplemented` | 1001 | `Feature not implemented: {0}` | Функциональность ещё не реализована. Обычно — заглушки в незавершённых ветках. |

---

## Лексер (1100–1199)

| Код | Значение | Шаблон | Когда возникает |
|---|---:|---|---|
| `Lexer_UnexpectedCharacter` | 1100 | `Unexpected character '{0}' at line {1}, column {2}` | Символ не может начинать ни один токен. Плейсхолдеры: символ, строка, столбец. |
| `Lexer_InvalidNumber` | 1101 | `Invalid number literal '{0}' at {1}:{2}` | Недопустимый формат или переполнение числового литерала. |
| `Lexer_UnterminatedString` | 1102 | `Unterminated string starting at {0}:{1}` | Строковый литерал не закрыт до конца строки/файла. |

---

## Парсер (1200–1299)

> **Соглашение о префиксе файла.** Все коды ошибок в диапазоне 1200–1217, кроме
> `Parser_IncludeAmbiguous` и `Parser_IncludeNotFound`, начинают свой шаблон
> с `{0}` = имя исходного файла (предоставляется `Parser._fileName`).
> Два кода, связанных с include, выбрасываются из `ProjectBuilder.ReadInclude`, где
> имя файла уже включено в текст сообщения, поэтому префикс им не нужен.

| Код | Значение | Шаблон | Когда возникает |
|---|---:|---|---|
| `Parser_UnknownType` | 1200 | `{0}: unknown type '{1}'` | Неизвестный тип в объявлении или выражении. Плейсхолдеры: файл, имя типа. |
| `Parser_ExpectedToken` | 1201 | `{0}: expected '{1}', got '{2}' at {3}:{4}` | Ожидался определённый токен, но получен другой. Плейсхолдеры: файл, ожидаемый, полученный, строка, столбец. |
| `Parser_UnexpectedToken` | 1202 | `{0}: unexpected token {1} ('{2}') at {3}:{4}` | Токен неожиданен в данной грамматической позиции. Плейсхолдеры: файл, тип токена, значение токена, строка, столбец. |
| `Parser_InvalidAssignment` | 1203 | `{0}: invalid assignment target` | Левая часть присваивания не является lvalue или типы несовместимы. Плейсхолдер: файл. |
| `Parser_ArraySizeNotConstant` | 1204 | `{0}: array size must be constant` | Размер массива не сводится к константному выражению. Плейсхолдер: файл. |
| `Parser_UnknownDirective` | 1205 | `{0}: unknown preprocessor directive: #{1}` | Директива препроцессора/ассемблера не распознана. Плейсхолдеры: файл, директива. |
| `Parser_StructNotDefined` | 1206 | `{0}: struct '{1}' is not defined` | Используется необъявленная структура. Плейсхолдеры: файл, имя структуры. |
| `Parser_InvalidCharLiteral` | 1207 | `{0}: char literal '{1}' is invalid` | Символьный литерал пуст или слишком длинный. Плейсхолдеры: файл, литерал. |
| `Parser_IncludeAmbiguous` | 1208 | `The file {0} exists in both {1} and {2}; please select a specific file.` | `include` нашёл несколько кандидатов с одинаковым именем. Плейсхолдеры: файл, путь 1, путь 2. Выбрасывается из `ProjectBuilder.ReadInclude` — префикс файла не используется. |
| `Parser_IncludeNotFound` | 1209 | `The file {0} not found in "{1}" and "{2}"` | `include` не найден в файлах проекта или в папке `include`. Плейсхолдеры: файл, путь 1, путь 2. Выбрасывается из `ProjectBuilder.ReadInclude` — префикс файла не используется. |
| `Parser_NestingTooDeep` | 1210 | `{0}: nesting level exceeds the limit of {1}` | Рекурсивный спуск превысил допустимую глубину вложенности. Плейсхолдеры: файл, максимально допустимая глубина. Защищает от переполнения стека при вложенных скобках, унарных операторах и цепочках присваивания. |
| `Parser_UnclosedDirective` | 1211 | `{0}: unterminated #{1} directive at {2}:{3}` | Блок `#if`/`#ifdef`/`#ifndef` не закрыт `#endif` до EOF. Плейсхолдеры: файл, имя директивы, строка, столбец открывающего `#`. |
| `Parser_UnexpectedDirective` | 1212 | `{0}: unexpected #{1} directive without matching #if at {2}:{3}` | `#else`, `#elif` или `#endif` не имеют открывающей условной директивы. Плейсхолдеры: файл, имя директивы, строка, столбец. |
| `Parser_DuplicateElse` | 1213 | `{0}: #{1} after #else in conditional block at {2}:{3}` | `#else` встречается дважды в одном условном блоке, или `#elif` появляется после `#else`. Плейсхолдеры: файл, имя директивы, строка, столбец. |
| `Parser_InvalidDirectiveSyntax` | 1214 | `{0}: invalid syntax of #{1} directive at {2}:{3}: {4}` | Некорректная директива: отсутствует имя макроса, лишние токены, незавершённый список параметров, дублирующийся параметр, вариадический макрос (не поддерживается). Плейсхолдеры: файл, имя директивы, строка, столбец, подробности. |
| `Parser_InvalidDirectiveExpression` | 1215 | `{0}: invalid expression in #{1} directive at {2}:{3}: {4}` | Отсутствует или недопустимо целочисленное константное выражение в `#if`/`#elif`, включая деление на ноль и некорректный `defined`. Плейсхолдеры: файл, имя директивы, строка, столбец, подробности. |
| `Parser_MacroArgumentCountMismatch` | 1216 | `{0}: macro '{1}' expects {2} argument(s), got {3} at {4}:{5}` | Функционально-подобный макрос вызван с неверным количеством аргументов. Плейсхолдеры: файл, имя макроса, ожидаемое количество, фактическое количество, строка, столбец. |
| `Parser_MacroExpansionTooDeep` | 1217 | `{0}: macro expansion limit of {1} exceeded at {2}:{3}` | Раскрытие макроса породило больше токенов, чем предохранительный лимит (защита от бесконечной рекурсии). Плейсхолдеры: файл, лимит токенов, строка, столбец. |

## Генератор кода (1300–1399)

| Код | Значение | Шаблон | Когда возникает |
|---|---:|---|---|
| `CodeGen_UnknownTypeSize` | 1300 | `Unknown type '{0}' for memory size` | Не удалось определить размер типа при генерации. |
| `CodeGen_UnknownOpCodeSize` | 1301 | `Unknown opcode size: {0}` | Неизвестный код размера операнда. |
| `CodeGen_UnknownStructType` | 1302 | `Unknown struct type '{0}'` | Неизвестный тип структуры. |
| `CodeGen_UnknownField` | 1303 | `Field '{0}' not found in struct '{1}'` | Обращение к несуществующему полю. |
| `CodeGen_NonStructAccess` | 1304 | `'{0}' is not a struct or pointer to struct` | Доступ к полю у не-структуры. |
| `CodeGen_InvalidDotAccess` | 1305 | `Dot access only for simple variables` | Точечный доступ к недопустимому члену. |
| `CodeGen_UndefinedVariable` | 1306 | `Undefined variable '{0}'` | Использование необъявленной переменной. |
| `CodeGen_CannotGetRegisterAddress` | 1307 | `Cannot take address of register variable '{0}'` | Попытка взять адрес регистровой переменной. |
| `CodeGen_NonIndexableType` | 1308 | `'{0}' is not an array or pointer` | Индексация не массива и не указателя. |
| `CodeGen_UnknownFunction` | 1309 | `Function '{0}' not found` | Вызов неизвестной функции. |
| `CodeGen_ArgumentCountMismatch` | 1310 | `Argument count mismatch for function '{0}'` | Количество аргументов не соответствует сигнатуре. |
| `CodeGen_ParameterNotInRegister` | 1311 | `Parameter '{0}' not allocated to a register` | Параметр должен находиться в регистре, но не размещён. |
| `CodeGen_UnknownPointedType` | 1312 | `Cannot determine pointed type for dereference` | Тип, на который указывает указатель, не определён. |
| `CodeGen_DirectStructLoadStore` | 1313 | `Direct load/store of struct variable '{0}' is not supported` | Прямая загрузка/сохранение структуры без обращения к полям. |
| `CodeGen_BreakOutsideLoop` | 1314 | `Operator "break" outside loop` | `break` вне цикла. |
| `CodeGen_ContinueOutsideLoop` | 1315 | `Operator "continue" outside loop` | `continue` вне цикла. |
| `CodeGen_AssignmentToConst` | 1316 | `Cannot assign to const '{0}'` | Присваивание `const`-сущности (`=`, `+=`, `*p =`, `arr[i] =`). См. раздел «Constness» в README компилятора. |
| `CodeGen_IncrementOfConst` | 1317 | `Cannot increment/decrement const '{0}'` | `++`/`--` для `const` (префиксные и постфиксные, `*p`, `arr[i]`). |
| `CodeGen_DuplicateLabel` | 1318 | `Label '{0}' is already defined in function '{1}'` | Два определения `name:` с одинаковым именем в одной функции. |
| `CodeGen_UndefinedLabel` | 1319 | `Undefined label '{0}' in function '{1}'` | `goto name`, `goto *expr` или `&&name` ссылается на метку, не определённую в текущей функции. |
| `CodeGen_NotEnoughRegisters` | 1320 | `Not enough registers to map scratch roles around locked registers` | Блокировки inline asm не оставляют свободного регистра для переназначенной scratch-роли (например, `r22` и все `r4..r21` заблокированы). |
| `CodeGen_ArgumentIndexOutOfRange` | 1321 | `ABI argument index {0} is out of range (supported: 0..3)` | Внутренняя проверка ABI: `RegisterMap.Arg` вызван с индексом вне `0..3`; недостижимо из C-исходника. |

> Группа **`const`-корректности** (1316–1317) была добавлена в 0.7.2.
> **Диагностика меток** 1318–1319 добавлена вместе с метками, ограниченными функцией,
> `goto` и вычисляемым goto. **Диагностика отображения регистров** 1320–1321
> добавлена вместе с переключением `RegisterMap` с сырых исключений на
> `ErrorReporter.Throw`. Не используйте повторно существующие значения.

---

## DirectAssembler (1400–1499)

| Код | Значение | Шаблон | Когда возникает |
|---|---:|---|---|
| `Asm_UndefinedLabel` | 1400 | `Undefined label '{0}' at position '{1}'` | Ссылка на неопределённую метку. |
| `Asm_DuplicateLabel` | 1401 | `Label '{0}' already defined at position {1}` | Метка объявлена более одного раза. |
| `Asm_InvalidInstruction` | 1402 | `Invalid instruction syntax: {0}` | Недопустимые операнды или формат инструкции. |
| `Asm_UnknownRegister` | 1403 | `Unknown register '{0}'` | Регистр не распознан. |
| `Asm_UnknownMnemonic` | 1404 | `Unknown mnemonic '{0}'` | Мнемоника не распознана. |

> **Примечание о `Asm_UndefinedLabel`:** шаблон заключает `{1}` в кавычки
> (`at position '{1}'`), в отличие от `Asm_DuplicateLabel` (`at position {1}`).
> Скорее всего, это опечатка. Она пока не исправлена — тест
> `NumericContract_IsStable` фиксирует номер, но **не** текст; если вы
> измените шаблон, добавьте регрессионный тест на точную строку.

---

## Как добавить новый код

1. **Выберите номер** в конце соответствующей сотни. Никогда не используйте повторно
   удалённые номера — они могли попасть в чьи-то логи.
2. **Добавьте его в `ErrorCode.cs`** в конец своей группы, с `///`-описанием
   и `<remarks>`, если семантика неочевидна.
3. **Добавьте запись в `DefaultErrorMessageProvider.templates`**:
   `{ ErrorCode.YourCode, "Your template with {0}" }`.
4. **Добавьте `[InlineData]` в `NumericContract_IsStable`** — это фиксирует номер.
5. **Добавьте `[InlineData]` в тест `GetMessage_*`** — это фиксирует текст
   (иначе случайное изменение шаблона пройдёт незамеченным).
6. **Обновите эту таблицу** и `docs/METRICS.md`, если там считается количество кодов.

Инварианты, проверяемые автоматически тестами:

- `DefaultTemplates_HasEntryForEveryDefinedCode` — каждый `ErrorCode` есть в словаре.
- `GetMessage_EveryDefinedCode_DoesNotThrow` — ни один код не выбрасывает исключение без аргументов.
- `NumericContract_IsStable` — захардкоженные номера не изменились.

## Как переопределить текст

```csharp
using System.Collections.Frozen;
using Nantuc.Kernel.Diagnostics;

var overrides = new Dictionary<ErrorCode, string>
{
    [ErrorCode.Parser_UnknownType] = "Unknown type "{0}"",
    [ErrorCode.CodeGen_AssignmentToConst] = "Cannot assign to const variable "{0}"",
}.ToFrozenDictionary();

var provider = new DefaultErrorMessageProvider(overrides);
var thrower = new ErrorReporter(provider);

// Затем — как обычно:
thrower.Throw(ErrorCode.Parser_UnknownType, (DiagnosticData)"Foo");
// -> CodeException: "Unknown type "Foo""
```

Семантика — это **слияние с настройками по умолчанию**, а не замена: коды, которых нет в
`overrides`, продолжают работать из стандартного набора. Это регрессионный тест
`Overrides_MergeWithDefaults_Regression`.

`IErrorMessageProvider.Default` — синглтон со стандартным набором. Для
глобальной локализации замените провайдер на уровне `ErrorReporter`
(создайте новый экземпляр) — `Default` не мутируется.

## Примеры

**Базовое использование:**

```csharp
var thrower = new ErrorReporter(provider: null); // -> Default

// Один аргумент
thrower.Throw(ErrorCode.Parser_UnknownType, (DiagnosticData)"Foo");
// CodeException: "Unknown type 'Foo'"

// Несколько аргументов, смешанные типы
thrower.Throw(
    ErrorCode.Parser_ExpectedToken,
    (DiagnosticData)"main.nc",     // файл
    (DiagnosticData)"';'",         // ожидалось
    (DiagnosticData)"'}'",         // получено
    (DiagnosticData)10,            // строка
    (DiagnosticData)5);            // столбец
// CodeException: "main.nc: expected ';', got '}' at 10:5"
```

**В выражении (обобщённая форма):**

```csharp
// Отдельная ветка с throw не нужна
string? value = null;
return value ?? thrower.Throw<string>(ErrorCode.NotSupported, (DiagnosticData)"missing");
```

**Перехват и разбор:**

```csharp
try
{
    compiler.Compile(source);
}
catch (CodeException ex)
{
    Console.Error.WriteLine($"[{ex.NumericCode}] {ex.ErrorCode}: {ex.Message}");
    // [1200] Parser_UnknownType: main.nc: unknown type 'Foo'
}
```

**Культуронезависимость:** числа в `DiagnosticData` форматируются через
`CultureInfo.InvariantCulture`. Это проверяется тестом
`ImplicitConversions_AreCultureIndependent` — сообщения в логах/JSON не
зависят от текущей культуры потока.

## Ссылки

- [`ErrorCode.cs`](../src/Nantuc.Diagnostics/ErrorCode.cs) — определения.
- [`DefaultErrorMessageProvider.cs`](../src/Nantuc.Diagnostics/DefaultErrorMessageProvider.cs) — шаблоны.
- [`DiagnosticData.cs`](../src/Nantuc.Diagnostics/DiagnosticData.cs) — аргументы.
- [`ErrorReporter.cs`](../src/Nantuc.Diagnostics/ErrorReporter.cs) — фасад.
- [`CodeException.cs`](../src/Nantuc.Diagnostics/CodeException.cs) — исключение.
- [`Nantuc.Diagnostics/README.md`](../src/Nantuc.Diagnostics/README.md) — обзор модуля.