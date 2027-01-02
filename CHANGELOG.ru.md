# Changelog

Все заметные изменения в этом проекте документируются в этом файле.

Формат основан на [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

Порядок разделов внутри версии:
**Добавлено -> Изменено -> Устарело -> Удалено -> Исправлено -> Известные ограничения**.

Краткие метки:
- **BREAKING** - обратно несовместимое изменение; может сломать пользовательский код при обновлении.

## [0.57.0] - 2027-01-02

### Добавлено
- **Блочная запись `BulkMemoryDevice`:** устройство теперь само копирует выбранный массив памяти в ОЗУ целевого устройства. Порты описаны в `BulkMemoryPortLayout`: `TargetAddress` (0), `Length` (1), `Trigger` (2) и доступный только для чтения `Status` (3). Адрес назначения и длина - 64-битные значения, собираемые побайтово в 8-байтовом кольцевом буфере little-endian: первый записанный байт - младший, каждый девятый и последующий байт перезаписывает самый старый, поэтому для каждого нового значения нужно записать все восемь байт. Запись любого значения в `Trigger` запускает копирование с начала выбранного массива; `ReadPort(Status)` возвращает `BulkMemoryTransferStatus`. Отчёты для хоста доступны через `LastTransferStatus`, `LastError`, `BytesTransferred` и `TransferCount`.
- **Подменяемый выбор массива:** добавлены `IMemoryArraySelector` (источник выбранного массива) и `IBulkMemoryTarget` (абстракция ОЗУ-приёмника). `BulkMemoryDevice` принимает либо `DeviceContext` (оборачивается в `DeviceContextMemoryTarget`), либо пользовательский `IBulkMemoryTarget`; свойство `Selector` можно заменить во время работы. `DeviceContextMemoryTarget` использует `DeviceContext.TryLoadData`, поэтому запись не меняет указатель кучи и может выполняться из обработчика порта во время исполнения целевой программы.
- **`MemoryArraySelectorDevice`:** отдельное портовое устройство, реализующее `IMemoryArraySelector`. Хранит реестр массивов по ID и имени (`RegisterArray`, `TryRegisterArray`, `UnregisterArray`, `TrySelect(uint)`, `TrySelect(string)`, `ClearSelection`). Протокол портов в `ArraySelectorPortLayout`: `Data` (0) принимает либо 4-байтовый кольцевой ID little-endian, либо байты имени в UTF-8; `Commit` (1) применяет выбор; `Mode` (2) переключает ввод между ID и именем; `Reset` (3) сбрасывает ввод и выбор; `Status` (4, только чтение) сообщает «не выбран / выбран / ошибка». Автоматические ID начинаются с 0.
- **Тесты:** добавлены `BulkMemoryDeviceTests`, покрывающие побайтовый приём и закольцовывание значений, успешные и неуспешные передачи, границы источника и приёмника, передачу нулевой длины, замену селектора, регистрацию и выбор массива по ID и имени (включая UTF-8), сброс, а также сквозные программы ВМ, запускающие блочную запись в собственную ОЗУ.

### Известные ограничения
- ID массива в `MemoryArraySelectorDevice` по-прежнему 32-битный (4 байта); полные 64-битные значения принимают только адрес назначения и длина.
- Передача всегда копирует с начала выбранного массива; порта для смещения источника нет.
- Устройство рассчитано на синхронный вызов из обработчика порта в потоке исполнения целевой программы и не потокобезопасно при конкурентном доступе с хоста.
- Имена, вводимые через порты селектора, ограничены 256 байтами UTF-8.

## [0.56.0] - 2026-01-02

### Добавлено
- **Опкод `ABORT`:** добавлен `OpCode.ABORT` (47) с 64-битным immediate-статусом `BiosStatus`. Новая инструкция `ABORT status` возвращает указанный статус (например, `ABORT SegmentationFault`), что позволяет пользовательскому коду, такому как собственный аллокатор, явно возбудить ошибку. `NanasmLanguageDefinition.BiosStatusMap` сопоставляет имена `BiosStatus` со значениями перечисления без рефлексии, а `AssemblerParser` теперь принимает эти имена везде, где ожидается числовой операнд.
- **Опкод `PROBE`:** добавлен `OpCode.PROBE` (48). `PROBE Reg1, Reg2` проверяет, зарегистрировано ли устройство по адресу порта в `Reg1`, и записывает `1` в `Reg2`, если устройство есть, иначе `0`; инструкция не читает, не записывает и не пробуждает устройство и всегда возвращает `Success`. Добавлен `PortBus.HasDevice(ulong)` для проверки наличия устройства без побочных эффектов.
- **Документация байт-кода:** инструкции `ABORT` и `PROBE`, их кодирование, синтаксис и поведение описаны в `docs/bytecode.md` и `docs/bytecode.ru.md`.
- **Подсветка синтаксиса NaNasm:** `scripts/generate-syntax.csx` теперь читает `NanasmLanguageDefinition.BiosStatusConstValues` и создаёт отдельный паттерн `constant.language.bios-status.nanasm`; перегенерированный `syntaxes/nanasm.tmLanguage.json` подсвечивает все имена `BiosStatus`.

### Изменено
- **`Processor.IsTerminal`:** теперь также проверяет, что статус не превышает `BiosStatusExtension.LastValue`; терминальными остаются `EndProgram`, `NotImplementedOpCode`, `NotSupportedOpCode`, `UnsafeOpCodeForbidden`, `HostStopped` и `InfinityLoop`, а остальные статусы, кроме `Success`, по-прежнему определяются через `IProcessorPolicy.ShouldContinue`.

## [0.55.0] - 2026-01-02

### Добавлено
- **Диапазоны исходного кода (Source Spans) / отладочная информация:** добавлен класс `SourceSpan` (`Nantuc.Diagnostics`), содержащий имя файла, начальные и конечные номера строк и столбцов, начальное смещение и длину. Свойство `ASTNode.SourceSpan` заполняется парсером языка C, а `AsmItem.SourceSpan` — парсером ассемблера и генератором кода. Класс `AssemblerBase` теперь отслеживает текущий диапазон (`CurrentSourceSpan`, `PushSourceSpan`), а оба ассемблера предоставляют доступ к `DebugSymbols` (смещение в байтах, длина, диапазон): `DirectAssembler` записывает их в процессе генерации кода, тогда как `IRAssembler` извлекает их из `AsmItem.SourceSpan`, что позволяет сохранять информацию при преобразованиях промежуточного представления (IR). Свойство `CodeException.SourceSpan` позволяет пользователям библиотеки определить место возникновения ошибки; `ErrorReporter.CurrentSourceSpan` и перегрузки метода `Throw(..., SourceSpan, ...)` предоставляют сведения о текущем или конкретном участке кода, а `DiagnosticResult.SourceSpan` передает эти данные через интерфейс хостинга. Парсеры языков C и Nanasm, встроенный ассемблер (inline asm) и генератор инструкций теперь заполняют информацию о диапазонах; при возникновении ошибок в интерфейсе командной строки (CLI) выводится указание на соответствующее место в исходном коде (если оно доступно). Добавлены тесты `SourceSpanTests`.
- **Механизмы формирования сообщений об ошибках:** добавлен интерфейс `IErrorMessageProvider` с методом `GetMessage(ErrorCode, SourceSpan, args)`, имеющим реализацию по умолчанию для обеспечения обратной совместимости. Теперь `DefaultErrorMessageProvider` добавляет информацию о местоположении (`SourceSpan`) в начало сообщений, если в них еще не указаны имя файла или координаты; `ErrorReporter` передает текущий или явно заданный диапазон в провайдер сообщений. Существующая логика метода `GetMessage(code, args)` и пользовательские реализации провайдеров остаются полностью совместимыми.

## [0.54.0] - 2026-01-01

### Изменено
- **BREAKING `Nantuc.Kernel`: `NativeMemoryBuffer`:** метод `LoadProgram(ReadOnlySpan<byte>, ulong)` переименован в `WriteBytes(ReadOnlySpan<byte>, ulong)` — фактически он записывает произвольные байты по смещению и не связан с семантикой загрузки программы; параметр `startProg` переименован в `offset` для единообразия с `CopyTo`
- **`NativeMemoryBuffer`:** доступ к памяти в `CopyTo`, `WriteBytes` и `Clear` переведён на подсчёт ссылок (`TryAcquire`/`Release` через `Interlocked.CompareExchange`/`Interlocked.Decrement`), а не на пару `ObjectDisposedException.ThrowIf(IsDisposed)` + последующее обращение к `_ptrRam`; освобождение памяти откладывается до завершения всех активных операций чтения/записи
- **`NativeMemoryBuffer.Dispose`:** идемпотентность обеспечена через `Interlocked.Exchange(ref _disposed, 1)` — владельческая ссылка отпускается ровно один раз; фактическое `NativeMemory.Free` выполняется либо в `Dispose`, если активных пользователей нет, либо в `Release` последнего активного пользователя
- **`NativeMemoryBuffer.TryAcquire`:** порядок «сначала CAS-инкремент `_refCount`, потом `Volatile.Read(_disposed)`» с откатом через `Release` при обнаружении освобождённого буфера — это гарантирует, что `_refCount` не «воскреснет» после `NativeMemory.Free` (в отличие от наивной схемы `Interlocked.Increment` + проверка `_disposed`)

### Исправлено
- **use-after-free в `NativeMemoryBuffer.CopyTo` (ранее `LoadProgram`):** гонка между проверкой `IsDisposed` и обращением к `_ptrRam` могла привести к чтению/записи освобождённой нативной памяти при конкурентном `Dispose`; теперь память гарантированно жива на протяжении всей операции
- **гонка в `NativeMemoryBuffer.Clear`:** пара `Interlocked.CompareExchange(ref _disposed, 0, 0)` + `NativeMemory.Clear` могла проскочить между проверкой и обращением к уже освобождённой памяти; теперь операция выполняется под защитой счётчика ссылок и бросает `ObjectDisposedException` при освобождённом буфере

### Известные ограничения
- **`NativeMemoryBuffer.Read*`/`Write*` и индексатор** остались без проверки `IsDisposed` и без подсчёта ссылок (горячий путь, проверки вынесены на уровень `MemoryBus`) — при прямом обращении к буферу в обход шины use-after-free всё ещё возможен
- **`NativeReadOnlyView`** проверяет `buffer.IsDisposed` отдельно от `buffer.CopyTo`, который теперь использует счётчик ссылок; для `CopyTo`-пути гонка закрыта, но `this[index]` по-прежнему полагается на неатомарную проверку `IsDisposed` перед обращением к буферу

## [0.53.0] - 2026-12-31

### Изменено
- **BREAKING `namespaces`:** `Hosting` -> `Hosting`, `Nantuc.Hosting.Extensions.Execuiton` -> `Nantuc.Hosting.Extensions.Execution`, `Nantuc.Hosting.Emulator` -> `Nantuc.Hosting.Emulation`,  `Nantuc.Hosting.Extensions.Emulator` -> `Nantuc.Hosting.Extensions.Emulation`
- **BREAKING `name classes`:** приписки `Vm*` убраны у всех классов, у частей оптимизаторов и частей компилятора заменена на `Compiler`: `VmAstOptimizer` -> `CompilerAstOptimizer`, `VmIROptimizer` -> `CompilerIROptimizer`, `CompilerOptimizator` -> `CompilerOptimizer`. (PS некоторые изменения затрагивают переименования но сюда не записаны)
- **`Processor`:** проверяет флаг `_allowUnsafeOpCodes` для `*_UNSAFE` опкодов вместо `IProcessorPolicy.AllowUnsafeOpCodes`; флаг обновляется только при `Processor.LaunchProgram`

### Удалено
- **BREAKING:** флаг `ENABLE_UNSAFE_OPCODES` и `#if ENABLE_UNSAFE_OPCODES`

## [0.52.0] - 2026-12-31

### Добавлено
- **Предпроцессор `Nantuc.Compiler`:** парсер теперь преобразует поток токенов перед парсером грамматики. Добавлены условные инструкции препроцессора `#if`, `#elif`, `#else`, `#endif`, `#ifdef`, `#ifndef`, оператор `defined`, и директива null `#`. Незакрытые ветки пропускаются без парсинга; условные конструкции могут быть вложены.
- **Макросы `Nantuc.Compiler`:** добавлены `#define` (объектные и функциональные, без параметров переменного числа, `#` для конкатенации строк и `##` для вставки токенов) и `#undef` (отмена определения макроса — это нейтральный оператор). Выражения `#if`/`#elif` поддерживают целые и символьные литералы, арифметические операции, сдвиги, сравнения, побитовые/logические операторы, тернарный оператор `?:`, и подстановку макросов; оставшиеся идентификаторы вычисляются как `0`.
- **Основы pragma `Nantuc.Compiler`:** `#pragma` распознается; его имя и аргументы записываются в `ProgramNode.Pragmas` как `PragmaDirective`-entries, и премаргины в данный момент не имеют эффекта на компиляцию. Премаргины в неактивных ветках не записываются.
- **Тернарный оператор C `Nantuc.Compiler`:** добавлен `condition ? whenTrue : whenFalse` как полное выражение оператора (`TernaryNode`). Поддерживает вложение, правую ассоциативную ветку ложь, полное выражение истинной ветки, соответствие синтаксиса C относительно `||`, присваивания и запятых, короткое остановка вычисления только выбранной ветки, результаты указателей/указателей структур, `sizeof`, и константное вычисление инициализаторов. Компилятор генерирует метки ветки и записывает выбранную ветку непосредственно в целевой регистр; разрешение типа/знаковойности, оценка глубины сохранения, CFG/линеализ, идиоматическое значение рассматривают новый узел. Добавлены `TernaryTests` с положительными, преобразовательными, эффектными и ошибками синтаксиса тестами.
- **Язык определения и синтаксис `Nantuc.C`:** добавлены `NantucCLanguageDefinition.Directives` и `DirectiveRegex`, охватывающие все поддерживаемые директивы препроцессора (`include`, `define`, `undef`, `if`, `ifdef`, `ifndef`, `elif`, `else`, `endif`, `pragma`). `scripts/generate-syntax.csx` теперь считывает директивы из языкового определения вместо тяжелого копирования `include`, и перегенерированный файл `syntaxes/nantuc-c.tmLanguage.json` подсвечивает каждую директиву и оператор `?`. Добавлены тесты на drift директив.
- **Диагностика:** новые `ErrorCode` значения `Parser_UnclosedDirective` (1211), `Parser_UnexpectedDirective` (1212), `Parser_DuplicateElse` (1213), `Parser_InvalidDirectiveSyntax` (1214), `Parser_InvalidDirectiveExpression` (1215), `Parser_MacroArgumentCountMismatch` (1216), и `Parser_MacroExpansionTooDeep` (1217), с шаблонами сообщений по умолчанию и документацией по кодам ошибок.
- **Тесты:** добавлены `PreprocessorTests`, охватывающие условные директивы, вложенные и неактивные ветки, объектные и функциональные макросы, `#undef`, `defined`, константные выражения, макрос-расширенные пути включения, запись премаргин в файл, код ошибок, и диагностические сообщения.

### Изменено
- **`Nantuc.Compiler`:** `#include` теперь обрабатывается препроцессором; он всё равно заполняет `ProgramNode.IncludesList`, поддерживает расширенный путь включения макроса, и игнорируется в неактивных ветках.
- **`Nantuc.Compiler`:** `?` добавлен в набор операторов Nantuc C, так что тернарные выражения могут быть токенизированы в обеих частях препроцессора и стандартного Nantuc C.

## [0.51.0] - 2026-12-30

### Добавлено
- **`Device`:** `public void Step(ref long localSteps)` метод для пакетного обновления счетчика шагов и снижения накладных расходов на синхронизацию памяти в основном цикле выполнения
- **`DeviceExecutionMode.cs`:** `public enum DeviceExecutionMode { Step, Continuous, ContinuousDebug, None }`, enum для режимов выполнения 
- **`DeviceContext & AsyncDeviceContext`:** свойство `DeviceContext.CurrentMode` и `AsyncDeviceContext.CurrentMode` версий для получения текущего режима выполнения устройства.

### Изменено
- добавлена проверка в `DeviceContex.Step` и `DeviceContext.BatchStep` на соответствие режиму выполнения устройства
- добавлена проверка в `AsyncDeviceContex.Step` и `AsyncDeviceContext.BatchStep` на соответствие режиму выполнения устройства
- тип выполенения заменен на `ContinuousDebug` для `DeviceContex.DebugRun` и `AsyncDeviceContext.DebugRun`
- замена свойств `get => Volitale.Read(ref ...)`, `set => Volitale.Write(ref ..., value)` на `volatile bool`

## [0.50.1] - 2026-12-30

### Добавлено
- **`Processor.MpscRingBuffer.cs`:** `private sealed class MpscRingBuffer<T> where T : struct`, кольцевой буффер для ограничения количества сообщений процессору, использует алгоритм MPSC ring buffer (Vyukov)

### Изменено
- замена `ConcurrentQueue` на `MpscRingBuffer` для обоих очередей
- использование свойств вместо `Volitale.Read` / `Volitale.Write` для вида `IsRunning = false` вместо `Volitale.Write(ref _isRunning, false)`, для лучшей читаемости

## [0.50.0] - 2026-12-30

### Добавлено
- **`Nantuc.Compiler`: массивы в полях структур** - поля можно объявлять как `T field[N]` (включая массивы указателей и структур). Поддерживаются расчёт layout и `sizeof`, индексация `s.arr[i]`, `p->arr[i]` и вложенные цепочки, распад в указатель, присваивания (включая compound и `++/--`), `&s.arr[i]` и проверка `const`. Добавлены тесты в `StructTests`.

### Изменено
- **`create-code-metrics.csx`**: рефакторинг без изменения логики — основной сценарий разделён на именованные шаги, генерация отчёта вынесена в `GenerateReport`, нормализация путей — в `RepositoryPathNormalizer`, пути и формат отчёта вынесены в константы
- **рефакторинг проблемных мест из `docs/METRICS.md`** - самые сложные методы разобраны на небольшие именованные шаги без изменения поведения и генерируемого кода: `Parser.ParseInlineAsm`, `FunctionAbiTable.Build`/`Visit`, `InterferenceGraph.Build`, `InlineAsmAnalysis.Visit`, `RegisterAllocator.AllocateRegisters`, `CfgBuilder.Stmt`/`Expr`, `Liveness.Run`, `NanasmDecompiler.Decompile`, `Disassembler.Disassemble`, `CoalescingColorer.AssignColors`, `FunctionLabelCollector.Collect`, `VariableAccessAnalyzer.CollectAddressTakenVars`, `ExpressionGenerator.GenerateBinaryOp`/`GenerateFunctionCall`/`GenerateComparisonJump`/`TryResolveExprType`, `AssemblerParser.SplitStatements`, `StringDisassembler.WriteSectionData`, `IRLog.FormatAsmItem`, `Lexer.Tokenize` и `IROptimizer.Optimize`. Обходы AST переведены на общее свойство `ASTNode.Children`. Метрики перегенерированы: cognitive max снижен с 64 до 21, число members в severe-диапазоне - с 27 до 5, минимальный MI вырос с 21.4 до 28.4

## [0.49.0] - 2026-12-28

### Добавлено
- **`ErrorCodeExtension.cs`** - расширения на подобие `*Extension.cs` из Common

### Изменено
- **BREAKING:** свойство `DiagnosticsCompilerExtension.ErrorCodesValidateTable` перемещено в `ErrorCodeExtension`
- **`create-code-metrics.csx`**: обновлено получение списка проектов

## [0.48.0] - 2026-12-26

### Добавлено
- **`Nantuc.Hosting.Extensions`**: новый `NanasmDecompiler`, преобразующий `DisassemblyResult` обратно в компилируемый исходник Nanasm — `DisassemblyResult.ToNanasm()`, `CompilationResult.DecompileToNanasm(int? codeSize = null)` и `NanasmDecompiler.Decompile(...)`. Восстанавливает все формы инструкций, заменяет цели переходов/вызовов и абсолютные адреса памяти/данных сгенерированными метками (`label_1`, `label_2`, ...), а секцию `.data` выводит сырыми директивами `.byte` без разделения по типам. Добавлена перегрузка `Disassembler.Disassemble(ReadOnlySpan<byte>, int?, ulong)` для построения `DisassemblyResult` из сырых байтов образа (используется CLI).
- **Режим декомпилятора в CLI `disasm`**: флаги `-tn`, `-toasm`, `-tonanasm` (алиасы `-to-asm`, `-to-nanasm`) выводят компилируемый Nanasm вместо текстового листинга; с `-s <dir>` результат сохраняется в `<dir>/result-decompile.nanasm`. Команда `help` и README CLI документируют новый режим. Для побайтового совпадения при наличии `.data` нужно передать через `-cs` размер секции кода вместе с выравнивающим паддингом.
- **`.data` в проектных `.nanasm`**: `ProjectBuilder` теперь разрешает секцию `.data` в проектных `.nanasm`-файлах и asm-инклюдах (раньше это позволял только автономный парсер), поэтому декомпилированные исходники с данными собираются через `nantuc compile`.
- **Тесты**: добавлены `NanasmDecompilerTests` (круговой обход форм инструкций, `.data`, C-программы с данными, ошибки выравнивания/неразобранных байтов) и CLI-тесты новых флагов, сохранения `.nanasm`, справки и цикла compile-decompile-compile-run.

### Изменено
- **Компилятор**: завершающий `END` больше не дописывается автоматически, если в коде уже есть явная инструкция `END` (`AssemblerBase.HasEndInstruction`). Пустые проекты и чистый Nanasm без `END` по-прежнему получают завершающий `END`; изменение сохраняет побайтовую идентичность пересобранного вывода декомпилятора.
- **`DefaultFileService.GetNameFiles`**: использует `EnumerationOptions` вместо старой реализации, убраны лишниие аллокации - используется `HashSet<string>.AlternateLookup<ReadOnlySpan<char>>` 
- **BREAKING:** переименование `IProjectFilesConfig.ExtensionsAsm` -> `IProjectFilesConfig.ExtensionsNanasm`

## [0.47.0] - 2026-12-25

### Добавлено
- **Диагностика**: новые значения `ErrorCode` — `CodeGen_NotEnoughRegisters` (1320) и `CodeGen_ArgumentIndexOutOfRange` (1321) с шаблонами сообщений по умолчанию; задокументированы в `docs/error-codes.md` и `docs/error-codes.ru.md`.
- **Метки и computed goto в `Nantuc C`**: добавлены метки с областью видимости функции (`name:`), прямой переход `goto name;`, вычисляемый переход в стиле GNU C (`goto *expr;`) и адреса меток (`&&name`, тип `void*`). Метки разрешаются в пределах одной функции и находятся в отдельном пространстве имён от переменных и функций; дубликаты и неизвестные ссылки диагностируются как `CodeGen_DuplicateLabel` (1318) и `CodeGen_UndefinedLabel` (1319). Кодогенератор использует `JMP` для прямых переходов и `LDI` + `JMP_IND` для вычисляемых; CFG/liveness, аллокация регистров и ABI-анализ учитывают новые рёбра потока управления.

### Изменено
- **кодогенератор `Nantuc C`**: `RegisterMap` теперь сообщает об ошибках маппинга регистров через `ErrorReporter.Throw` вместо сырых исключений: `CodeGen_NotEnoughRegisters`, когда блокировки inline asm не оставляют свободного регистра для переназначенной scratch-роли, и `CodeGen_ArgumentIndexOutOfRange` при выходе индекса ABI-аргумента за пределы `0..3`. `RegisterMap.Arg(int index, ErrorReporter errorReporter)` и `RegisterMap.Create(IReadOnlySet<RegType>? lockedRegisters, out IReadOnlySet<RegType> extraReservedForAllocator, ErrorReporter reporter)` теперь требуют репортёр обязательным параметром (перегрузки без него удалены), и кодогенератор передаёт свой репортёр.
- **Тесты**: добавлен регрессионный тест на исчерпание пула заменяющих регистров блокировками inline asm (`CodeGen_NotEnoughRegisters`); числовые значения новых кодов закреплены в `CodeExceptionTests`.
- **Документация компилятора**: в оба README компилятора добавлен раздел «Метки, goto и computed goto» с синтаксисом, семантикой, реализацией, сравнением function-scope/глобальных меток и альтернативных дизайнов; обновлены документация диагностик/кодов ошибок, таблица валидации кодов и подсветка синтаксиса `Nantuc C` для `goto`.
- **Тесты**: добавлены `GotoTests`, покрывающие прямые и обратные переходы, вход во вложенные блоки, диагностики дубликатов/неизвестных меток, таблицы computed goto, тип адреса метки и ABI/liveness-случаи с вызовом функции в цели перехода.

## [0.46.1] - 2026-12-19

### Добавлено
- `generate-syntax.csx`: файл генерации `nanasm.tmLanguage.json` и `nantuc-c.tmLanguage.json`

### Изменено
- скрипты автоматизации перемещены в папку `scripts`
- расширения скриптов автоматизации переименованы `*.cs` -> `*.csx`

## [0.46.0] - 2026-12-19

### Добавлено
- **DefineConstants**: `ENABLE_UNSAFE_OPCODES` — для компиляции и выполнения небезопасных опкодов.

### Изменено
- Всё, связанное с `*_UNSAFE`-опкодами, и сами опкоды теперь находятся в блоках `#if ENABLE_UNSAFE_OPCODES`.

## [0.45.0] - 2026-12-18

### Добавлено
- **операнды inline asm в `Nantuc C`**: добавлена конструкция `asm (r1 = i, out = r1, r0 = 100, r9) { ... }`. `reg = переменная` — входной bridge (загрузка до asm; `const`-переменные только читаются), `reg = целая константа` — `LDI`, `переменная = reg` — явный выходной bridge (запись после asm), а `reg` без значения залочивает регистр для аллокатора. Регистр можно указать один раз как вход и один раз как выход (пара inout); все упомянутые регистры резервируются для функции, а залоченные scratch-регистры переназначают роли `RegisterMap` на свободные регистры. Справа от `=` во входном bridge пока допустимы только скалярная C-переменная или целая константа; старый синтаксис `asm { ... }` сохранён.
- **Тесты**: добавлены `InlineAsmTests` — bridge-переменные (регистр/глобал/стек/`const`/узкие типы), bare-locks, переназначение scratch-ролей, старый синтаксис и некорректные операнды.

### Изменено
- **кодогенератор `Nantuc C`**: `ExpressionGenerator.GenerateExpression(expr)` теперь совместимая обёртка над `GenerateExpression(expr, targetReg)`; дублирующий `switch` диспетчеризации удалён, а все внутренние вызовы явно передают регистр-приёмник (`RegType.r0` там, где раньше полагались на значение по умолчанию). Генерируемый байткод не изменился.
- **кодогенератор `Nantuc C`**: введены символические роли регистров (`RegisterMap`: `Scratch0..Scratch4`, `AddrScratch`, `ReturnReg`, `Arg`) и per-function резервирование регистров в `RegisterAllocator`/`FunctionContext`. Маппинг по умолчанию по-прежнему соответствует `r0..r4`/`r27`, поэтому байткод не изменился; залоченные регистры могут переназначать scratch-роли на свободные регистры и резервировать замены в RA.
- **ABI / аллокация регистров `Nantuc C` (Stage 2)**: scratch-роли перенесены на `r22..r27`, поэтому домашними стали регистры `r0..r21` (22 доступных регистра — столько же, сколько было). Leaf-функции могут размещать параметры и локальные переменные в `r0..r3`; параметры предпочитают свои входящие ABI-регистры, поэтому `int sum(int a, int b) { return a + b; }` теперь компилируется в 3 инструкции (`ADD r0, r1; CASTS.S32 r0; RET`) вместо 6. Не-leaf функции резервируют `r0..r3` под ABI-вызовы, callee-saved домашние регистры — `r4..r21`, а маршалинг параметров поддерживает параллельные перестановки/циклы. Asm-locks по-прежнему переназначают scratch-роли и резервируют замены.
- **ABI / аллокация регистров `Nantuc C` (Stage 3)**: не-leaf функции теперь тоже могут размещать переменные в `r0..r3`, если их live range не пересекает инструкцию с вызовом. `RegisterAllocator` вычисляет call-clobbered переменные (используемые в вызове или живые через вызов) и запрещает для них `r0..r3`; функции с inline asm по-прежнему резервируют `r0..r3`. Caller-save вокруг вызовов больше не сохраняет/восстанавливает `r0..r3` (восстановление `r0` затёрло бы результат вызова) — call-aware раскраска гарантирует, что живых переменных там на вызове нет.

## [0.44.0] - 2026-12-18

### Изменено
- **Nantuc.Kernel**: возвращены проверки выравнивания методов чтения памяти.
- **ABI `Nantuc C`**: leaf-функции (без вызовов, косвенных вызовов и inline asm) больше не сохраняют/восстанавливают регистры в прологе/эпилоге; вызывающий сохраняет только пересечение своих используемых регистров с clobber-множеством callee. Не-leaf функции сохраняют транзитивное clobber-множество вызываемых leaf-функций (включая косвенные вызовы). `int sum(int a, int b) { return a + b; }` сократилась с 10 до 6 инструкций.
- **Тесты**: добавлены `AbiTests` (длина дизассемблера и отсутствие `PUSH`/`POP` у leaf-функций + регрессии сохранности регистров вызывающего) и CLI-тест на укороченный leaf-ABI.

## [0.43.0] - 2026-12-15

### Изменено
- **BREAKING:** в `ErrorCode.Parser_*` и `ErrorCode.Lexer_*` изменена конвенция, требуется 1 аргументов название файла; теперь выводится файл в котором была ошибка

## [0.42.2] - 2026-12-14

### Добавлено
- `Nantuc.Benchmarks`: в вывод добавлена общее количество шагов на кейс

### Изменено
- `Nantuc.Benchmarks.Core`: уменьшина время работы кейсов
- `Nantuc.Kernel.Device`: метод `Step` заинлайнен в `RunSimulation*`, `StepCounter` обновляется раз в 4095 шагов и каждый раз когда процессор спит

## [0.42.1] - 2026-12-13

### Добавлено
- несколько тестов компилятора на регрессию изменений

### Изменено
- метод `ExpressionGenerator.GenerateFunctionCall` принимает вторым параметром `RegType targetReg`, полная симетрия с другими методами генераций

### Исправлено
- `x = value` путь генерирует сразу в home-регистр `x`

## [0.42.0] - 2026-12-12

### Добавлено
- `live-objects.md`: файл для документирования жизненного цикла для неуправляемых объектов

### Изменено
- `ManagerDevices`: `lock` заменен на `Interlocked` для `Dispose`; 
- `ManagerDevices`: если менеджер не регистрирует устройство, то оно теперь не вызывает `Dispose` автоматически
- `Emulator`: добавлены проверки что `Device` зарегистрировано, при отказе он вызывает `Dispose` для `Device`
- `Processor.Abort()`: блокирует возможность менять флаг `IsRunning`; при `_aborted = true` в `Step` жестко останавливает процессор

### Исправлено
- после вызова `Processor.Abort()` методы `LaunchProgram` и `Reset` не позволяют процессору менять свои данные (поменять флаг IsRunning на true)

## [0.41.1] - 2026-12-11

## Исправлено
- отображение заднего фона, теперь задний фон заданного цвета

## [0.41.0] - 2026-12-11

### Добавлено
- `HostProject` — расширенная фасадом для подсветки синтаксиса. К уже существующим
  `NanasmMnemonics` (`NanasmLanguageDefinition.MnemonicRegex`), `AsmRegisters`
  (`NanasmLanguageDefinition.RegisterRegex`) и `NantucCKeyword`
  (`NantucCLanguageDefinition.KeywordRegex`) добавлены четыре новых статических
  свойства:
  - `NanasmOpCodeSizes` -> `NanasmLanguageDefinition.OpCodeSizeRegex` (модификаторы
	размера операндов: `S8`/`S16`/`S32`/`S64`);
  - `NanasmDirectives` -> `NanasmLanguageDefinition.DirectiveRegex` (директивы
	ассемблера: `.section .text|.data|.bss`, `.byte`, `.word`, `.dword`,
	`.quad`, `.ascii[z]`, `.string`, `.space`, `.zero`, `.code`, ...);
  - `NantucCControlFlow` -> `NantucCLanguageDefinition.ControlFlowRegex`
	(ветвления/циклы/переходы: `if`, `else`, `while`, `for`, `do`, `break`, `continue`, `return`);
  - `NantucCTypeAndStorage` -> `NantucCLanguageDefinition.TypeAndStorageRegex`
	(встроенные типы, спецификаторы хранения, `const`/`int`/`ulong`/`void`/...).
- **Nantuc.Samples.InWeb** (демо‑страница `Home.razor`): мультифайловый
  редактор — список файлов в левой панели с бейджем `main`/`include`,
  создание/удаление файлов, `Make main` (переключение `SaveFileProject` vs
  `SaveFileInclude`); если ни один файл не помечен как `main`, первым
  project‑файлом уходит первый в списке (компилятор всё равно ищет функцию
  `main()`, а не файл, поэтому жёсткая проверка не нужна).
- **Nantuc.Samples.InWeb**: автоматический выбор профиля подсветки по
  расширению файла — `.nanasm` использует `NanasmMnemonics` /
  `NanasmOpCodeSizes` / `NanasmDirectives` / `AsmRegisters`; всё остальное —
  `NantucCKeyword` / `NantucCControlFlow` / `NantucCTypeAndStorage`.
  Оба профиля дополнительно распознают комментарии (`//...` для Nanasm,
  `//...` и `/*...*/` для Nantuc C), строковые литералы, числа (`0x...`, `0b...`,
  десятичные) и идентификаторы перед `(` (подсветка вызовов, как в VS Code).
- **Nantuc.Samples.InWeb**: единое окно вывода разделено на панели
  **Вывод компилятора** и **Вывод ВМ (UART/console)**.
- **Nantuc.Samples.InWeb**: боковая панель параметров запуска
  (`StartAddress` в hex, `StepLimit`, `ShowTimer`) с прокидыванием значений
  в `LaunchOptions`.
- **Nantuc.Samples.InWeb**: кнопка **Дизассемблировать**, использующая
  `CompilationResult.DisassembleToString()` (компиляция с `optimize: false`
  для читаемости, ВМ не создаётся).
- **Nantuc.Samples.InWeb**: живое обновление UART‑вывода. VM пишет в
  потокобезопасный `TextWriter`, а фоновый pump раз в ~80 мс копирует
  снимок в UI — вывод появляется инкрементально, не дожидаясь
  завершения `Run`.
- **Nantuc.Samples.InWeb**: строка `exit-info` после запуска — `r0`
  (через `GetRegistersSnapshot()[RegType.r0]`), `BiosStatus.AsText`,
  `IP` при fault, `steps` и `elapsed` (последние два — только при
  включённом `ShowTimer`); панель **Регистры** дампит
  `SnapshotRegisters.Enumerate()` в виде `regName: 0x...`.
- **Nantuc.Samples.InWeb**: кнопка **Debug** зарезервирована (`disabled`,
  tooltip «в разработке») — под будущие `DebugRun` / `RunStepMode` /
  `StepDebug`.

### Изменено
- **Nantuc.Samples.InWeb**: переход с `CompileToIR(baseAddress, optimize)` на
  `Compile(baseAddress, optimize)` — готовых оптимизаторов нет, флаг
  `optimize` сейчас «на будущее»; для дизассемблирования он передаётся как
  `false` (читаемость), для запуска — тоже `false` (паритет с CLI).
- **Nantuc.Samples.InWeb**: при выводе статусов/опкодов/регистров
  используются `AsText`‑методы (`BiosStatus.AsText`, `IdState.AsText`,
  `RegType.AsText` и т.д.) вместо `ToString()`.
- **Nantuc.Samples.InWeb**: тёмная тема перенесена из scoped‑CSS компонента
  в глобальный `app.css`; в scoped‑файле остались только правила для
  `runtime-section` / `registers-panel`.
- **Nantuc.Samples.InWeb**: хост `HostFactory.CreateDefault()`,
  `SynchronousIOStream` и live‑писатель создаются на каждый запуск внутри
  `using` — нативные дескрипторы не переживают метод, ручная очистка ресурсов
  при смене страницы не требуется.

### Исправлено
- **Nantuc.Samples.InWeb**: именованная группа regex'а с дефисом
  (`(?<opcode-size>...)`) роняла компонент на инициализации типа — .NET
  интерпретирует `(?<a-b>...)` как **balanced group** и бросает
  `RegexParseException` (`UndefinedNamedReference, b`). Группа переименована
  в `opcodesize`. Общее правило: при оборачивании библиотечного regex'а
  имена групп должны соответствовать `^\w+$`, дефисы недопустимы.
- **Nantuc.Samples.InWeb**: неявные Razor‑выражения с вызовом метода и
  строковым аргументом (`@regValue.ToString("X16")`) рендерили буквальный
  текст `@...` — обёрнуты в явные `@( ... )`.
- **Nantuc.Samples.InWeb**: флаг занятости (`IsBusy`) сбрасывается в
  `finally`, поэтому провал компиляции или fault ВМ больше не оставляет
  кнопку **Запустить** навсегда выключенной.

### Известные ограничения
- `NanasmDirectives` (`DirectiveRegex`) использует неэкранированные точки в
  альтернациях (`.section`, `.byte`, ...), поэтому в редких случаях возможна
  ложная подсветка вроде `Xsection`. Это поведение библиотечного regex'а,
  sample использует его как есть.
- `Nantuc.Samples.InWeb` использует один и тот же `StartAddress` для
  `baseAddress` компиляции, `loadAddress` и адреса старта ВМ — разводить
  эти три значения в UI можно, но в sample это не сделано (в библиотеке
  `LaunchOptions.StartAddress` независим от адреса загрузки).
- **Debug‑режим** (`DebugRun` / `RunStepMode` / `StepDebug`) в sample
  пока не реализован — кнопка является заглушкой.
- В редакторе нет семантической проверки кода: отсутствие `main()` или
  его дубликат обнаруживаются только на этапе компиляции штатными
  диагностиками компилятора.

## [0.40.0] - 2026-12-11

### Добавлено
- `IReadOnlyNativeBuffer` методы:
	- `void CopyTo(Span<byte> destination, nuint start, nuint length);`
	- `void CopyTo(Span<byte> destination, int start, int length);`
	- `void CopyTo(Span<byte> destination, nuint length);`
	- `void CopyTo(Span<byte> destination, int length);`
	- `void CopyTo(Span<byte> destination);`
- `ReadOnlyNativeBufferExtensions` - статичный класс расширения для `IReadOnlyNativeBuffer`
- `Processor`: метод `Abort` и флаг `IsAborted`, проверяется в `Processor.Step` не дает выполнить какие либо инструкции процессора; вызывается при `DeviceCore.Dispose`
- `Nantuc.Benchmarks`: добавлена информация об `elapsed`; соотношение C и Asm в длительности выполнения, не только MIPS; таблица времени выполнения 

### Изменено
- переписана логика для копирования ОЗУ в `Span`/`Array` на использование `ReadOnlyNativeBufferExtensions` вместо ручного цикла
- `DeviceCore`: поля `Processor` и `MemoryBus` теперь `readonly`
- `MempryBus`: поле `NativeMemoryBufer` теперь `readonly`, `Lenght` не пересчитывается из метода `NativeMemoryBufer`, а кешируется в `readonly` поле
- `DeviceCore`: бросает `ObjectDisposedException` вместо `NRE`
- обновлены пакеты для `Nantuc.Benchmarks.BenchmarkDotNet` и `Nantuc.CLI`

### Известные ограничения
- считать показатель MIPS в `Nantuc.Benchmarks` истинной не очень желательно (как просто показатель хоть какойто скорости можно), причина: `Nantuc C` код выдает больше MIPS часто из за большего количество простых инструкций (`CASTZ`, `CASTS`), а `Nanasm` работает по факту быстрее из за меньшего количество операций;

## [0.39.0] - 2026-12-11

### Добавлено
- **Nantuc.Benchmarks**: флаги `-q` / `-v` для выбора режима вывода — `Quiet` (одна строка на тест + сводка), `Normal` (компактная статистика, по умолчанию), `Verbose` (лог каждой итерации и полная таблица перцентилей, прежнее поведение);
- **Nantuc.Benchmarks**: флаг `--csv` — экспортирует `test,iter,elapsed_s,mips,steps` в файл `.csv` рядом с текстовым логом;
- **Nantuc.Benchmarks**: флаг `--isolate` — запускает каждый бенчмарк в дочернем процессе **того же бинарного файла**, устраняя взаимное влияние JIT/GC между тестами (соответствует стратегии запуска BenchmarkDotNet по умолчанию);
- **Nantuc.Benchmarks**: флаг `--parallel N` (используется вместе с `--isolate`) — ограничивает число одновременно запущенных дочерних процессов через `SemaphoreSlim`, по умолчанию `1`;
- **Nantuc.Benchmarks**: `--child <Name>` / `--json <path>` — внутренняя точка входа для дочернего процесса. В качестве исполняемого файла используется `Environment.ProcessPath` с откатом (fallback) на `dotnet exec <entry.dll>` через `Assembly.GetEntryAssembly().Location` для `dotnet run` / `dotnet <dll>`;
- `ChildResult` (`Name`, `IsAsm`, `Runs`, `Warmup`, `StepsOnce`, `ElapsedSeconds`, `Mips`, `Disassembly`) — JSON DTO, передаваемый между родительским и дочерним процессами;
- `BenchSummary` (`GroupName`, `IsAsm`, `TrimmedMips`, `PeakMips`, `CvPercent`, `NsPerInstr`) — запись сводки (summary record), передаваемая в `PrintSummary`;
- `PrintSummary` — сравнительная таблица, сопоставляющая кейсы `X` / `X_Asm`: соотношение `Asm/C`, `trim10` / `peak` MIPS, `CV%`, `ns/instr` для каждой стороны. Выводится всегда независимо от режима вывода;
- `FromRunner` / `FromDto` — унифицированное создание `BenchSummary` из внутрипроцессного `BenchRunner` и изолированного `ChildResult`;
- `AppendStatsCompact` — однострочная сводка статистики, используемая в режиме `Normal`;
- `SaveAndPrint` — единый вспомогательный метод сохранения и вывода, общий для обоих родительских режимов (`txt` + опциональный `csv`).

### Изменено
- **Nantuc.Benchmarks**: `Program.Main` теперь выступает диспетчером для трёх путей выполнения — `RunChildMode` (`--child`), `RunParentIsolated` (`--isolate`), `RunParentInProcess` (прежнее поведение);
- **Nantuc.Benchmarks**: метод `AllCases(int runs, int warmup)` вынесен из `Main`; теперь один и тот же набор кейсов используется во всех трёх путях;
- **Nantuc.Benchmarks**: `Program.Main` больше не вызывает безусловно `Console.Clear()` и `Console.ReadLine()` — вызов `ReadLine` ограничен условием `!Console.IsInputRedirected`, а `Clear` удалён (он стирал сообщения об ошибках при раннем сбое);
- **Nantuc.Benchmarks**: при `Console.IsOutputRedirected` метод `PrintProgress` теперь выводит строки `[i/N] name phase done/total` каждые 10 итераций вместо того, чтобы оставаться безмолвным — прогресс теперь виден в логах CI;
- **Nantuc.Benchmarks**: в `ParseArgs` добавлены `-q`, `-v`, `--csv`, `--isolate`, `--parallel`, `--child`, `--json`; о неизвестных флагах теперь сообщается вместо их молчаливого игнорирования;
- `BenchRunner.TryPrepare` теперь записывает ошибки компиляции/загрузки в `Console.Error` вместо `Console.Out`, благодаря чему они отображаются родительским процессом в режиме `--child`;
- `BenchRunner.TryPrepare` больше не блокирует выполнение вызовом `Console.ReadLine()` после неудачного `TryLoadProgram`.

### Исправлено
- **Nantuc.Benchmarks**: режим `--child` больше не зависает при неудачном `TryLoadProgram` — причиной был оставшийся вызов `Console.ReadLine()`;
- **Nantuc.Benchmarks**: добавлена валидация для `-r` / `-w` (`runs > 0`, `warmup >= 0`); некорректные значения завершают работу с кодом выхода `2` вместо запуска с некорректной конфигурацией;
- **Nantuc.Benchmarks**: при включённом флаге `-q` спам по каждой итерации больше не засоряет отчёт — `AppendIterations` вызывается только в режиме `Verbose`.

### Известные ограничения
- `--isolate --parallel N` снижает абсолютные показатели MIPS примерно в `1/N` раз (все дочерние процессы делят физические ядра). Соотношение `Asm/C` остаётся показательным, так как оба варианта испытывают одинаковую нагрузку, но абсолютные значения несопоставимы с `--parallel 1`;
- `--isolate` не устраняет многоуровневую JIT-компиляцию (JIT tiering) внутри одного теста (`warmup` по-прежнему необходим). Изоляция процессов для каждого бенчмарка убирает только взаимное влияние тестов;
- `--isolate` не поддерживается при сборке с `PublishSingleFile` — в этом режиме `Assembly.GetEntryAssembly().Location` возвращает пустую строку; используйте apphost или откажитесь от `--isolate` и запускайте тесты внутри одного процесса;
- флаг `-d` в режиме `--isolate` передаёт дизассемблированный код через `ChildResult.Disassembly` (строка, а не `CompilationResult`); внутрипроцессный путь по-прежнему вызывает `Program!.Value.DisassembleToString()` напрямую;
- `PrintSummary` выводит `-` в столбце `Asm/C`, если одна из сторон не выполнила ни одного шага (ошибка на этапе подготовки или завершение дочернего процесса с ненулевым кодом);
- `Nantuc.Benchmarks.Core` остался без изменений — одни и те же `BenchCase`, `BenchRunner`, `Stats` и `StatsResult` используются как в `Nantuc.Benchmarks`, так и в `Nantuc.Benchmarks.BenchmarkDotNet`.

## [0.38.0] - 2026-12-10

### Добавлено
- `DeviceCore` является ядром `Device` и `AsyncDevice`, централизует общий API не `Run`/`Step` методов

### Изменено
- переписан `Device` и `AsyncDevice` на централизованный `DeviceCore`; расхождений в логике стало меньше; `Run`/`Step` не изменены

### Известные ограничения
- ради повышенния производительности `Processor` кешируется в классе `Device` и не расчитывает на `DeviceCore` для горячей логики; `AsyncDevice` не кеширует ссылку изза чего может быть медленне, сделано как показ как использовать `DeviceCore`;

## [0.37.1] - 2026-12-10

### Изменено
- использование `fixed ulong[32]` в внутрнней структуре `unsafe struct ArrayRegisters`-`Processor`; убраны проверки границы массива;

## [0.37.0] - 2026-12-10

### Добавлено
- `create-code-metrics.cs` скрипт для генерации метрик
- поддержка полей-указателей в структурах `Nantuc C` (`struct node *next`, `struct node **ppnext`, `int * const p`): объявление поля принимает полную спецификацию через `ParseDeclSpec` (уровень `*` и `const` на каждом уровне);
- `StructField` (`C/AST/StructField.cs`) - позиционный record с `Type` (базовое имя: `"node"`, `"int"`), `Name`, `PointerLevel`, `IsConst`, `IsPointedConst`, `PointedType` и вычисляемыми `IsPointer` / `ValueType` (`"node"` / `"node*"` / `"int"`); `Type` - ключ навигации по `_structTable`, `ValueType` - тип значения для `GetSizeForType` / `IsSignedType` / LOAD / STORE;
- `FieldInfo.PointerLevel` / `PointedType` / `IsPointer` / `ValueType` - pointer-метаданные поля для кодогенерации;
- `StructLayout.Resolve` разрешает self-reference (`struct node { struct node *next; }`) и взаимные указатели (`struct A { struct B *b; }; struct B { struct A *a; };`) в один проход: поле-указатель не создаёт зависимость от pointed-типа;
- `ExpressionGenerator.PeelForArrow` - снятие `*` при навигации через `->`, чтобы `p->next->data` искал `data` в pointed-типе поля;
- `StructTests` - 16 кейсов: `sizeof` поля-указателя (8) и структуры с ним (8/16/24 в зависимости от выравнивания), NULL, `&n.next`, self-ref `n.next == &n`, цепочки `p->next->val` / `p->next->next->val` / `n.next->val`, store и reassign через цепочку, `(*n.next).val`, разнотипные структуры (`b.f->x`), массив с полями-указателями, `(*pp)->val`.

### Изменено
- `git-commit-changelog.cs` вызывает `create-code-metrics` вместо собственной генерации метрик
- **BREAKING:** `StructDeclNode.Fields`: `List<(string type, string fieldName, bool isConst)>` -> `List<StructField>` (AST не публичен, влияет только на код парсера и `StructLayout`)
- `StructLayout`: принимает `List<StructField>`; size/alignment полей-указателей фиксированы (`8/8`), независимо от pointed-типа и от того, определён ли он уже;
- `Parser.ParseStructDeclaration`: использует `ParseDeclSpec()` / `DeclaratorShape()` вместо «плоского» разбора; семантика `const` совпадает с `ParseScalarVariableTail`;
- `ExpressionGenerator.ResolveMemberAccessType`: третье поле кортежа - `field.ValueType` вместо `field.Type`; `StatementTypeResolver.ResolveFieldInfo` возвращает `ValueType` (для навигации по цепочке внутри функции остаётся `field.Type`);
- `ExpressionGenerator.MemberAccess`: все вызовы `CodeGenUtils.GetSizeForType` / `IsSignedType` / `EmitLoadInd` / `EmitCastToType` переведены с `field.Type` на `field.ValueType`;
- `StatementTypeResolver.GetField` / `ExpressionGenerator.GetMemberTypeSize`: размер/знаковость поля по `field.ValueType`.

### Исправлено
- `Unknown type 'foo' for memory size` при чтении/записи поля-указателя на структуру (`b.f`, `n.next`): в `GetSizeForType` уходило базовое имя структуры вместо каноничного `"foo*"`;
- `b.f->x` / `p->next->val` / `n.next->val` читали младшие 4 байта указателя как адрес поля: `GenerateMemberAddress` для `node.IsArrow` вызывал `GenerateMemberAddress(inner)`, а нужен `GenerateMemberAccess(inner)` (сам указатель, а не его адрес);
- `sizeof(struct node)` для `struct node { int val; struct node *next; }` падал с `StructNotDefined` - self-reference не резолвился, потому что поле-указатель попадало в проверку «все вложенные типы разрешены».

### Известные ограничения
- forward-declaration `struct A;` без тела не поддерживается: взаимные указатели работают, только если обе структуры определены в одном файле (в любом порядке);
- `typedef` для структур/указателей (`typedef struct node *NodePtr;`) не поддерживается; базовый `typedef` для скалярных и указательных типов ложится на существующий `ParseDeclSpec`, но требует отдельной фичи;
- function-pointer typedef и поля-функции (`int (*fp)(int)`) не поддерживаются - в парсере нет типа «указатель на функцию»;
- инициализатор-агрегат с полями-указателями (`struct node n = { 1, &x };`) парсится, но тип поля не валидируется - в компиляторе нет семантического анализа;
- `const`-уровни по-прежнему моделируются парой `(prefixConst, ptrConst)`: `int const **` и `int * const *` не различаются (унаследовано от 0.31.0).

## [0.36.0] - 2026-12-09

### Добавлено
- `benchmarks/Nantuc.Benchmarks.Core` - проект для переиспользования кода бенчмарков
- `ProcessorResult` - структура `public readonly record struct ProcessorResult(ProcessorFault Fault, TimeSpan Elapsed, long Steps)` 

### Изменено
- `Nantuc.Benchmarks.BenchamarkDotNet` и `Nantuc.Benchmarks` используют общую библиотеку для форматирования данных
- **BREAKING:** методы `Run` и `DebugRun` у `Device`, `DeviceContext` и `Async*` аналогов возвращают `ProcessorResult`

### Удалено
- **BREAKING:** `TimeSimulationResult`
- **BREAKING:** `Device`, `DeviceContext`, `AsyncDeviceContext` и `AsyncDevice` : параметры `Action? onLaunch`, `Action<TimeSimulationResult>? onEnd` у `Run`, `DebugRun`, `RunStep`
- **BREAKING:** `LaunchOptionsDebug` и `LaunchOptions`: свойства `Action? OnLaunch`, `Action<TimeSimulationResult>? OnEnd`

## [0.35.0] - 2026-12-09

### Изменено 
- `Nantuc.Benchmarks.BenchamarkDotNet` добавлен вывод результатов замеров для ВМ как у `Nantuc.Benchmarks`
- `Nantuc.Benchmarks` постепенный переход в CLI утилиту

## [0.34.1] - 2026-12-08

### Изменено
- **кодогенератор `Nantuc C`**: сравнения, бинарные операции и регистровые аргументы больше не сохраняют простые операнды (`NumberNode`, `IdentifierNode`, `sizeof`, `&x`, cast от них) в save-area; сравнение использует home-регистр левого операнда напрямую;
- **`RegisterAllocator`, `CfgBuilder`**: простое присваивание (`x = ...`) больше не моделируется как неявное чтение `x`; заработали coalescing копий и `ElideCopies`, а объявления/присваивания в регистровые переменные идут по fast-path;
- **`SaveDepthEstimator`**: оценка повторяет решения кодогенератора о спиллах (включая косвенные вызовы); кадр больше не резервирует неиспользуемый слот, если save-area не нужна;
- **`FunctionGenerator`**: хвостовой `return` падает в эпилог без `JMP`; `main` эмитит один `END`; стартовый `JMP __global_init` эмитится только если перед инициализацией есть код из Nanasm include'ов;
- **`DeadAfterUse`**: теперь заполняется для всех инструкций (а не только копий) и используется реальным fast-path'ом присваивания (`x = a op b` считает в регистре мёртвой `a`, если правый операнд сложный).

### Исправлено
- **`Nantuc C`**: избыточные `CASTS` после константы, копии того же типа, вызова, возвращающего `int`, и `return` уже канонического значения больше не эмитятся;
- **`Nantuc C`**: условия с `==`, `!=`, `<=`, `>=` эмитят один инверсный0 переход вместо `Jcc + JMP`;
- **`FunctionGenerator`**: дубли `PUSH`/`POP` для разных переменных, разделяющих один регистр, больше не эмитятся;
- **тесты**: `testhost` больше не падает в sandbox-окружениях с `Win32Exception 5`; тестовые проекты отключают parent-process watch (`MSTest.EnableParentProcessQuery=false`).

### Известные ограничения
- Прологи функций по-прежнему маршалят параметры из ABI-регистров `r0..r3` в callee-saved регистры, потому что `r0..r3` зарезервированы под вызовы/возврат: `int sum(int a, int b) { return a + b; }` компилируется в 10 инструкций вместо 3. Для устранения нужно аллоцировать ABI-регистры - это отдельное крупное изменение.

## [0.34.0] - 2026-12-07

### Добавлено
- бенчмарки: флаг `-d` который изначально `false`; флаг показа дизассемблера в отчете
- бенчмарки: добавлены `Nanasm`, логика не должна была поменяться

### Изменено
- бенчмарки: mul бенчмарки для `Python` и `Ruby` из за их особенности умножения; битовая маска для округления чисел вместо ожидания переполнения
- бенчмарки: замена `sum(arr)` в `Python` на явный цикл
- `Processor`, `MemoryBus` - переход на `TryRead*` и `TryWrite*` вместо `Read*`/`Write*` + `_ram.UpdateAndReadStatus` методы; увеличина производительность
- `AligmentFault` - ошибка теперь проверяется только в `Debug` сборке

### Удалено
- `MemoryBus`: методы `Read*` и `Write*`, кроме `*UnSafe` реализации

### Известные ограничения
- кодогенератор создает много лишних инструкций для безопасности данных - ограничение в том что производительность изза него страдает очень сильно, но безопасность данных не страдает

## [0.33.0] - 2026-12-06

### Добавлено
- поддержка строковых литералов `"..."` в позиции выражения: литерал - адрес статического NUL-терминированного `char[]` в секции данных. Работают `print("hi")`, `char *p = "hi";`, глобальный `char *msg = "hi";`, `return "hi";` из функции;
- `StringLiteralNode` (`C/AST/StringLiteralNode.cs`) - новый узел AST, значение = адрес статического `char[]` (а не «список инициализаторов», как было); `Text` (escape раскрыты) + `Length`;
- `StringLiteralPool` (`C/CodeGenerator/StringLiteralPool.cs`) - таблица литералов: метка `__str_N` в `.data`, интернирование одинаковых литералов (один адрес на все вхождения, как в C), ленивая эмиссия (в `.data` попадают только реально сгенерированные строки);
- `Parser.Literals.cs` -> `ParseStringText` - единая точка раскрытия escape (`\n \t \r \0 \\ \' \" \xNN`), используется и для `char[]`-инициализатора, и для выражения; `ParseStringAtom` вызывается из `ParsePrimaryAtom`;
- `sizeof("abc")` - `(длина + 1) * sizeof(char) == 8`;
- тесты `StringLiteralTests` (16 кейсов): передача в функцию, локальный/глобальный указатель, NUL-терминатор, escape `\t`/`\x41`, кириллица как 16-битный код-юнит, интернирование, `sizeof`, мутабельность, `char[]`-инициализатор (локальный и глобальный), end-to-end `print("hi")`/`print("Привет")` через `print.nc` и консольный порт;

### Изменено
- строки в `.data` пишутся как UTF-16LE + 16-битный NUL с выравниванием до 8 байт (`"hi"` -> `68 00 69 00 00 00 00 00`), потому что `char` в Nantuc C - 2 байта (`S16`); это совпадает с `PortCharEncoding.Utf16`, который использует `print`;
- `char s[] = "..."` (локальный и глобальный) декодируется через `ParseStringText`; для ASCII поведение не изменилось;
- `ExpressionGenerator` получает `StringLiteralPool` в конструкторе; `StringLiteralNode` добавлен в диспетчеризацию выражений, в `InferExprTypeSize` (`sizeof`), в `IsExpressionSigned` (указатель -> unsigned) и в `TryResolveExprType` (`"char*"`);
- `FunctionGenerator.DataSection` эмитит литералы после глобалов: глобалы -> строки -> pseudo-params для параметров 4+.

### Исправлено
- `print("hi")` (и любой литерал в позиции выражения) падал с `Parser_UnexpectedToken`: `ParsePrimaryAtom` не обрабатывал `TokenType.String`, а строки существовали только как инициализатор `char s[] = "..."` в `Parser.Declarations.cs`.

### Известные ограничения
- литералы мутабельны: в ВМ нет read-only сегмента, `.data` - обычная RAM, поэтому `char *p = "hi"; p[0] = 'H';` собирается и выполняется; `const` - compile-time гарантия, а не защита памяти;
- нет постфиксной индексации произвольных выражений - `"hi"[0]` не парсится (индексируется только `<identifier>[i]`), используйте `char *p = "hi"; p[0]`;
- нет склейки соседних литералов (`"a" "b"`) и интерполяции;
- нет проверки типов на call-site: `f("hi")` для `int`-параметра тоже соберётся (адрес усечётся) - в компиляторе нет семантического анализа.

## [0.32.0] - 2026-12-06

### Добавлено
- тесты Kernel в `tests/Nantuc.Hosting.Tests/Kernel`: исполнение инструкций, флаги/переходы, стек/`CALL`/`RET`, сбои, снимки, проверяемый доступ к ОЗУ, sector math шины портов, id/переиспользование слотов реестра устройств и контракты `Dispose`;
- `NanasmEncoderCompatibilityTests` - побайтовая сверка `ProgramBuilder` с текстовым nanasm.

### Изменено
- **BREAKING:** переименование: `namespace`: `*.Kernel.BiosSystem` -> `*.Kernel.DeviceSystem`
- **BREAKING:** переименование: `namespace`: `*.Kernel.ControllersData` -> `*.Kernel.PortBusSystem`
- **BREAKING:** переименование: `namespace`: `*.Kernel.Utilities` -> `*.Kernel.Managers`
- **BREAKING:** `Processor(MemoryBus, IPortBus, IProcessorPolicy)` -> `Processor(MemoryBus, PortBus, IProcessorPolicy)`; процессор теперь зависит от конкретного `PortBus`.
- `Device` - `Device.Run`/`DebugRun` валидируют аргументы перед `GlobalInit`.
- `Device.Step` увеличивает `StepCount` через `Volatile.Write(_stepCounter + 1)` вместо `Interlocked.Increment`, повышение производительности.
- `ManagerDevices.Count` поддерживается живым счётчиком; кэшированный пересчёт через `_isDirty` удалён.
- `NativeReadOnlyView.Length` после `Dispose` теперь бросает `ObjectDisposedException`, как и индексатор.
- `Device.TryLoadProgram` после `Dispose` теперь бросает `ObjectDisposedException` вместо возврата `false`.
- README `Nantuc.Kernel` (`README.md`/`README.ru.md`) обновлён под API и namespace-изменения 0.32.0.

### Исправлено
- `Processor.CurrentProcessorSnapshot` теперь читает 64-битный immediate по адресу `(rIP + 4).AlignUp(8)`, как и `Get64IntData`; раньше снимок при `rIP`, выровненном по 8, возвращал слово инструкции вместо immediate.

## [0.31.0] - 2026-12-04

### Добавлено
- тесты на "Запись через разыменование приведённого указателя"
- `ErrorCode.Parser_NestingTooDeep` ошибка переполнения разрешенного стека, вызывается если глубина выражения слишком большая
- `Parser` теперь проверяет глубину вложенности вызовов, если лимит достигнут вызывает ошибку `Parser_NestingTooDeep`; текущая глубина константа: 256
- поддержка указателя на указатель: `int **pp`, `int ***ppp` и глубже - в объявлениях (локальные, параметры, глобальные, `extern`), в приведениях `(int**)`, в `sizeof(int**)`, в чтении/записи `**pp`/`***ppp`; `&p` для `int *p` даёт `int**`
- `sizeof` для многоуровневых указателей: `sizeof(*pp) == 8`, `sizeof(**pp) == 4` для `int **pp`, `sizeof(*sp) == sizeof(struct S)` для `struct S *sp`; `sizeof` теперь понимает `&expr`, касты и вызовы функций
- member access через разыменование: `(*p).x`, `(*pp)->x`, `(**ppp)->x`
- `&` для не-идентификаторов: `&*e` (тождественно `e`), `&arr[i]`, `&obj.f`, `&p->f`
- `CodeGenUtils.IsPointerTypeName` / `PeelPointer` / `PointerLevel` / `MakePointer` - работа с именами типов вида `"int*"`/`"int**"`; `GetSizeForType("int**") == S64`
- `ExpressionGenerator.GetLValueStepBytes` / `GetIndexedElemStepBytes` - шаг `++`/`--`/`+=`/`-=` для lvalue, значение которого само указатель (`(*pp)++`, `pp[i]++`)
- `CastNode.PointerLevel` и `SizeofTypeNode.PointerLevel` вместо `bool IsPointer`; `VarLocation.Type` - базовое имя типа без звёзд
- `PointerTests.Pointer_To_Pointer` - 21 позитивный кейс и `PointerTests.Pointer_To_Pointer_Requires_Pointer` - 2 негативных (`**` от не-указателя): чтение/запись `**pp`, `***ppp`, `*pp = q`, шаг арифметики 8, `sizeof(*pp)`/`sizeof(**pp)`, каст `(int**)`, глобальный `int**`, `int**` в параметре и `swap`, `(*pp)->x`, `(*p).x`, `(*pp)++`, `*pp += 1`, `pp[0]++`

### Изменено
- **BREAKING:** переименование: `namespace`: `Nantuc.Compiler.ASM` -> `Nantuc.Compiler.Asm`
- **BREAKING:** переименование: `class`: `Assembler` -> `DirectAssembler`
- **BREAKING:** переименование: понятие `MiniC` -> `Nantuc C`, для избежания путаницы диалекта, все классы `MiniC*` -> `NantucC*`
- **BREAKING:** `CastNode(string typeName, bool isPointer, ASTNode operand)` -> `CastNode(string typeName, int pointerLevel, ASTNode operand)`, `SizeofTypeNode(string typeName, bool isPointer)` -> `SizeofTypeNode(string typeName, int pointerLevel)`; `IsPointer` теперь вычисляемое свойство (`PointerLevel > 0`)
- `ExpressionGenerator.PointerOps.cs` - резолвер pointed-типа переведён с пары `(size, signed)` на имя типа в C-нотации:
	- `TryResolveExprType(expr)` -> `"int"`, `"int*"`, `"int**"`, `"S"` (идентификатор, `*`, `&`, каст, `p + i`, `arr[i]`, поле, вызов функции)
	- `TryResolvePointedType(expr)` = тот же тип минус один `*`, поэтому `**p` разворачивается в `*(*p)` без потери типа: для `int **p` `PointedType == "int*"`, `*p` грузит 8 байт, `**p` - 4
	- `void*` разыменовывается как байт только у выражений с приведением (`*(void*)e`), `void *v; *v` - по-прежнему ошибка
- `Parser.Declarations.cs` - `ParseDeclSpec` возвращает `(type, pointerLevel, prefixConst, ptrConst)` и принимает любое число `*` (с `const` на каждом уровне); `DeclaratorShape(type, level)` собирает `IsPointer`/`PointedType`; `ParsePointerStars` переиспользуется в `ParseCast`/`ParseSizeofTypeInParens`; обновлены все call-site'ы (`Parser.TopLevel.cs`, `Parser.Statements.cs`)
- `StatementTypeResolver.cs` - делегирование резолверу
- `VariableAccessor.cs` - защита от `null` (defense in depth)
- `ExpressionGenerator.Assignment.cs` - `CheckConstTarget` - больше не вызывает: `_varAccessor.*(null)`, для `DereferenceNode` исчет "корневой указатель" внутри сложного операнда; поддержаны цепочки `**pp = ...` и `*arr[i] = ...`
- `Lexer.Operators.cs` - `**` и `!!` больше не единые токены: в C это две подряд идущие операции (без этого не парсились ни `int **p`, ни `**p`, ни `!!x`)
- `ExpressionGenerator.Increment.cs` / `StatementGenerator.CompoundAssignments.cs` - `++`/`--`/`+=`/`-=` для lvalue-указателя шагают на `sizeof` элемента: `(*pp)++` для `int **pp` двигает `int*` на 4 байта, а не на 1
- `ExpressionGenerator.Sizeof.cs` - `InferExprTypeSize` добирает тип через резолвер (`&`, касты, `sizeof`, `p + i`)
- `ExpressionGenerator.Signedness.cs` - приведение к указателю больше не считается signed (`(int*)a < (int*)b` - беззнаковое сравнение)
- `ExpressionGenerator.MemberAccess.cs` / `StatementTypeResolver.cs` - `TryInferStructTypeFromPointerExpr` снимает все уровни указателя, `DereferenceNode` в member access больше не "not implemented"
- README компилятора (`README.md`/`README.ru.md`) - раздел "Указатели любой глубины", обновлены таблица AST и пайплайн
- поддержка выражений вида: 
	```c
	int x = 0;
	byte *bp = (byte*)&x;
	*bp = 0xFF;
	return x;   // 255
	```
	
	```c
	int x = 0x11223344;
	byte *bp = (byte*)&x;
	*(bp + 1) = 0xAA;
	return x;   // 0x1122AA44
	```

	```c
	int x = 0x12345678;
	return *(byte*)&x; // 120
	```

### Исправлено
- `**p`/`***p` не компилировались: `int **p` падал на разборе объявления, `**p` - на резолве pointed-типа
- `(*pp)++`, `pp[i]++`, `*pp += 1` прибавляли 1 байт вместо `sizeof(**pp)` - указатель съезжал на 1 байт вместо 4 (8 для `int***`)
- `sizeof(*p)` для `int **p` и `sizeof` от не-идентификаторов (`&x`, каст, вызов) не разрешались
- сравнение указателей после приведения (`(int*)p`) шло как signed
- разыменование указателя на структуру давало `CodeGen_UnknownTypeSize`, теперь - `CodeGen_DirectStructLoadStore` с именем типа
- `Lexer`: исторический баг "`**`/`!!` как один оператор" закрыт (см. "Известные ограничения" версии 0.15.0)

### Известные ограничения
- Поля-указатели в структурах (`struct node *next`) не поддерживаются: объявление поля принимает только простой тип, `FieldInfo` не хранит уровень указателя, `StructLayout.Resolve` не разрешает self-reference. Нужен отдельный шаг (поле-указатель = 8 байт, разыменование цепочек `p->next->x`)
- const-уровни не моделируются: `IsPointedConst` - `bool`, поэтому `int const **` и `int * const *` не различаются, а для `**pp` проверяется только корневой указатель
- `(*f)()` для указателя на функцию, лежащего в `void*`, остался ошибкой компиляции (как и было) - в языке нет типа "указатель на функцию", поэтому отличить его от `void*` нельзя.
- Многомерные массивы и индексация не-идентификатора `((p+1)[0])` - вне области
- `*(func())` - `FunctionCallNode`-операнд не разворачивается
- Compound-присваивания (`*ptr op= rv`, `arr[i] op= rv`, `obj.f op= rv`) в statement-позиции не проходят `CheckConstTarget` - `StatementGenerator.CompoundAssignments.GenerateCompoundAssignment` его не вызывает.

## [0.30.0] - 2026-12-03

### Добавлено
- приватный метод `BiosStatus Processor.Get64IntData(out ulong data)`
- финализатор для `NativeMemoryBuffer`
- аттрибут `[MethodImpl(MethodImplOptions.AggressiveInlining)]` для методов чтения памяти в `MemoryBus` и `NativeMemoryBuffer`

### Изменено
- `Processor` больше не использует `ReadIntXXLEUnSafe` в `Step`, замена на безопасный метод `ReadIntXXLE`
- `BiosStatus Processor.CanRead64IntDataInst()` и `ulong Processor.Get64IntData()` заменены на метод `BiosStatus Processor.Get64IntData(out ulong data)`
- `Device` разделен на 5 `partial` файлов
- полностью выполнено:
	-  снимок больше не бросает: `TryPeek*` + guard по `OpCodeExtension.LastValue`
	- `LaunchProgram` сбрасывает `_faultData`
	- `HasNeed64IntData` включает `JA`/`JB`, 13 опкодов
	- `FaultData` больше не протухает: `ipBefore`, `_lastFaultData = 0` после фиксации
	-  `InstructionPointer` = адрес сбойной инструкции (`ipBefore`)
	- гонка флагов очередей закрыта: флаг сбрасывается до опустошения и возвращается, если очередь непуста
	- добавлен `OF`, `JG`/`JL` учитывают переполнение, `JA`/`JB` - именованные предикаты
	- `ManagerDevices` переведён на словарь, ODE после `Dispose`, идемпотентный `Dispose` под `Lock`
	- `TryAddDevice(null)` -> `ArgumentNullException`
	- при любом отказе `device` освобождается (контракт стал симметричным)
	- `_stepCounter` через `Interlocked.Increment`/`Read`
	- `FindEntry` O(1) через словарь
- частично выполнено:
	- `CurrentBiosStatus` переименован в `FetchStatus`, побочные эффекты убраны; семантика "статус выборки, а не последнего сбоя" осталась (задокументирована)
	- `NativeMemoryBuffer.LoadProgram` теперь ODE, `IsDisposed` корректен; `Read*`/`Write*`/индексатор после `Dispose` по-прежнему UB, `Clear` молча пропускает
	- финализатор и идемпотентность есть, но `Device.Dispose` не ждёт завершения Run в другом потоке (use-after-free) - оставлено в списке п.1 нового README
	- `Device.Dispose` проверка _scope добавлена; остальные методы после `Dispose` дают NRE (см. новый п.3)
	- `Run`/`DebugRun`/`BatchStep` валидируют отрицательные аргументы, но после `GlobalInit` (процессор остаётся запущенным); новый п.30
	- контракт `onStep` задокументирован как "до шага", код не менял.
	- XML `Device.Run`/`BreakPointerLaunchDevice`/`Dispose` вычищен; `ManagerDevices.TryAddDevice` всё ещё неполный (нет param для `name`/`sector`/`id`, `returns`)
	- `WakeProcessor` описан как "любой адрес в секторе";
	- (`Reset`) - `_stackBase` сбрасывается; гонка `Reset` с `Enqueue*` осталась
	- `Step` разгружен (`CommandFetch`), но dispatch всё ещё большой
	- лишние `using` убраны; опечатки (adress) и разные статусы `default` в `LOAD`/`STORE` остались
- в планах:
	- единый `Volatile`/`Interlocked` для `_isRunning`/`_isSleeping`/`_faultData` (только документировано).

### Удалено
- приватные методы `BiosStatus Processor.CanRead64IntDataInst()` и `ulong Processor.Get64IntData()`
- публичный метод `Processor.GetRegValue`

## [0.29.0] - 2026-12-01

### Добавлено
- `AssemblerParser.TryAddStringData`: поддержка `\xNN` escape-последовательностей.
- `AssemblerParser.TryAddIntegerData`: поддержка директивы `.quad <label>`.
- `CheckConstTarget`: поддержка проверки для `MemberAccessNode`.
- структура: `public readonly record struct DataRelocation(int Offset, string Label);` в `Nantuc.Compiler.Asm.Base`

### Изменено
- замена `Stopwatch.StartNew` на `Stopwatch.GetTimestamp` в `Device.Run` и `AsyncDevice.Run`, убрана аллокация объекта `Stopwatch`
- закрытие задач TODO для `Compiler`:
	- сравнения `&&` и `||` не генерируют лишний `MOV`
	- структуры `Nantuc C` обзавелись `bool IsConst` и `bool IsPointedConst`
	- добавлена маршрутная карта для `Ast` узлов в файл `ASTNode.cs` (описывает только что есть и за что отвечают - не показывают как устроены внутри)
	- удален dead-code
	- `AssemblerParser` распознает метки для `Load`/`Store` 
- **BREAKING:**     
	- изменен контракт: 
	```csharp
		public abstract void EmitData(string nameData, byte[] data, IReadOnlyList<DataRelocation> relocations);
		public void EmitData(string nameData, byte[] data) => EmitData(nameData, data, []);
	```
	- метод `public void EmitData(string nameData, byte[] data)` теперь не абстрактный
- `IRAssembler` - padding-буфер заменен на динамический с максимальным размером `64`
- `DiagnosticData Of(string? value)` при `value = null` возвращает строку `"null"`
- `public static DiagnosticData Of<T>(T? value) where T : struct, IBinaryNumber<T>` при `value = null` возвращает строку `"null"`
- `CompileTestBase` теперь на каждый тест проверяет что IR и Direct выдает одинаковый байт кода

### Исправлено
- `const`-квалификатор: корректный парсинг в `extern`-объявлениях.
- `AssemblerParser`: символ `;` внутри строковых литералов больше не обрезается как комментарий.
- `AssemblerParser`: устранена рассинхронизация контракта при разборе числовых операндов и меток (переход на единый `TryParseNumber` / `TryParseNumberOperand` в `FormatLDI`, `FormatJumpType` и `FormatLOAD_STORE` вместо связки `IsNumber`/`ParseNumber`, ошибки парсинга теперь корректно приводят к `Asm_InvalidInstruction` без выброса `FormatException`/`OverflowException`).
- `IRAssembler.EmitInstruction64WithLabel`: добавлена пропущенная проверка `HasNeed64IntData`.

## [0.28.0] - 2026-11-30

### Добавлено
- `OptimizationIdExtension` предоставляется методы расширения для `OptimizationId`: `WithIRPrefix()`, `WithRule()`, `WithASTNodePrefix()`

### Удалено
- **BREAKING:** Все готовые реализации правил оптимизации AST и IR (контракты и алгоритмы самого оптимизатора остались без изменений).
- **BREAKING:** классы ASTOptimizerExtension и IROptimizerExtension

## [0.27.2] - 2026-11-29

### Добавлено
- `git-commit-changelog.cs`: `dotnet script` для релизов и метрик
- `git-commit-changelog.sh`: вызывает `git-commit-changelog.cs`

## [0.27.1] - 2026-11-28

### Добавлено
- **Github Action:** файл `deploy-gh-pages.yml` для автоматизации публикации `Nantuc.Samples.InWeb` в статичную страницу для показа полной **Wasm AoT** совместимости

### Изменено
- `Snake.razor` переведен на `AsyncDeviceContext` и поставлен флаг `<WasmEnableThreads>false</WasmEnableThreads>`

## [0.27.0] - 2026-11-28

### Добавлено
- новые `OpCode`: `JA`, `JB` для беззнакового сравнения и последующего перехода (добавлены в конец `enum` ничего не должно ломаться)
- `Processor`: новые инструкции `InstructionJA` и `InstructionJB`
- Файл `ExpressionGenerator.Signedness.cs`: метод `IsExpressionSigned` - определение знаковости значения выражения для литералов, идентификаторов, индексации массива, разыменования, доступа к полю, `sizeof`, `&`, вызовов функций, унарных/бинарных операторов, `++/--`, присваиваний и приведений типов (с учётом usual arithmetic conversions: результат бинарной арифметики беззнаковый, если хотя бы один операнд беззнаковый)
- В генератор C добавлена обработка беззнаковых сравнений: `<`, `>`, `<=`, `>=` теперь эмитят `JB`/`JA` вместо `JL`/`JG`, когда операнды беззнаковые (или указатели)

### Изменено
- соответсвующее изменения `OpCodeExtension` 
- `ExpressionGenerator.Conditions.cs`: `GenerateComparisonJump` получил параметр `isUnsigned`; ветки `<`, `>`, `<=`, `>=` переключаются между `JB`/`JA` и `JL`/`JG`
- `ExpressionGenerator.Binary.cs`: `GenerateComparisonAsValue` определяет знаковость операндов и передаёт флаг в `GenerateComparisonJump`
- Сравнения `>`, `<=`, `>=` теперь эмитят **одну** условную ветку + `JMP` (`JA`/`JG` вместо пары `JL`+`JZ`): компактнее на 4–8 байт и лучше для предсказателя переходов (соответствует комментариям в `Processor.ControlFlow.cs` про битовые `&`)
- `==`/`!=` без изменений - работают через `JZ`/`JNZ`, знаковость не влияет

### Исправлено
- C-код с беззнаковыми типами (`uint`, `ulong`, `ushort`, `byte`) и указателями теперь корректно сравнивается во всех контекстах (`if`, `while`, `for`, значение-выражение)

## [0.26.0] - 2026-11-27

### Изменено
- `Device` появился приватный контейнер для `Processor`, `MemoryBus`, `ManualResetEventSlim`: `DeviceScope` с более безопасным `Dispose`; после `Dispose`: `Processor`, `MemoryBus`, `ManualResetEventSlim` становтся `null`
- `AsyncDevice` использует `AsyncDeviceScope`; полную копию `DeviceScope`

## [0.25.1] - 2026-11-26 [HOT FIX]

### Изменено
- возвращена работа `JL` и `JG` к предыдущему состоянию

## [0.25.0] - 2026-11-26

### Добавлено
- Приватный метод в `Device` и его асинхронная версия; `GlobalInit` необходим для синхронизации методов инициализации в `Debug`, `Step` и `Run`
- Добавлен файл `AsyncDevice.cs`; `AsyncDevice`: полнофункциональная копия `Device` из `Kernel`, полностью асинхронная
- Добавлен файл `AsyncDeviceContext.cs`; `AsyncDeviceContext`: полнофункциональная копия `DeviceContext`, включая большинство методов расширения
- Добавлен файл `AsyncDeviceExtension.cs`; полностью воспроизводит API-методы `GetRamAsNewArray`, `CopyRamTo`, `TryCopyRamTo` и `ReadRam<T>`; добавляет расширение API:
	- `ManagerDevices`:
		- `AsyncDevice CreateAsyncDevice(RamSize, IProcessorPolicy)` - аналогично нативному `ManagerDevices.CreateDevice`
	- `Emulator`:
		- `AsyncDeviceContext? GetAsyncDeviceContext(int)` - аналогично нативному `Emulator.GetDeviceContext`
		- `bool TryGetAsyncDeviceContext(int, out AsyncDeviceContext?)` - аналогично нативному `Emulator.TryGetDeviceContext`
		- `int RegisterAsyncDevice(DeviceSpec, uint)` - аналогично нативному `Emulator.RegisterDevice`
		- `IdState TryRegisterAsyncDevice(DeviceSpec, uint, out int)` - аналогично нативному `Emulator.TryRegisterDevice`
- Добавлен файл `ReusableWakeSignal.cs`; компонент `ReusableWakeSignal` для работы `AsyncDevice` в асинхронной среде, использует только `AsyncDevice`
- Асинхронные варианты `*` для `RunAndKeep`, `RunOnce`, `RunAndCleanup`, а также новый класс `AsyncRunOutcome`
- Тесты для стандартных библиотек
- Тесты на детерминированность асинхронных и синхронных ВМ
- Тесты функциональности сна асинхронной ВМ
- Тесты перезапуска ВМ после остановки (проверка того, что каждый запуск сбрасывает все состояния)
- Добавлен `CarryFlagSet`: Занимает 3-й бит (`4UL`) в регистре флагов `rFL`.

### Изменено
- `DiagnosticResult.ToString()` явно переопределён с форматом `"[{(int)ErrorCode}] {Message}"` для устранения отражения
- `ProcessorSnapshot.ToString()` явно переопределён, больше не использует `enum.ToString()`
- `DecodeInstructionResult.ToString()` явно переопределён, больше не использует `enum.ToString()`
- Переписана `InstructionCMP`: Теперь она явно вычисляет беззнаковое условие `v1 < v2` и передаёт его в `SetFlags` как `carryFlag`. Это гарантирует, что при `0 - 0xFFFFFFFFFFFFFFFF` флаг переноса будет установлен в 1.
- Обновлена `InstructionTEST`: Явно передаёт 0UL для флага переноса, поскольку логические операции (`AND`) не генерируют перенос (согласно стандартам `x86`/`ARM`).

### Исправлено
- Исправлена `InstructionJL`: Теперь проверяет `CarryFlagSet` вместо `NegativeFlagSet`, делая её корректной инструкцией "Jump if Below" для беззнаковых чисел.
- Исправлена `InstructionJG`: Теперь проверяет `!CarryFlagSet & !ZeroFlagSet` (классическое условие "Jump if Above" для беззнаковых чисел)

## [0.24.0] - 2026-11-26

### Добавлено
- `ThrowIfDisposed` в `Device`
- Проверки освобождения (disposal) в методах выполнения и загрузки программ (!без проверок для `Step` или уже запущенного устройства!)
- Фабричный метод `Device CreateDevice(RamSize, IProcessorPolicy)` в `ManagerDevices`
- Потокобезопасная реализация `Dispose` в `ManagerDevices` с использованием класса `Volatile`

### Изменено
- Переработан класс `PortBus`: его 6 полей заменены свойствами, возвращающими результаты битового сдвига
- Немного переписано условие в `Device.LoadProgram` и `Device.TryLoadProgram` для более безопасного и предсказуемого поведения
- **BREAKING:** Переименовано пространство имён `Nantuc.Kernel.Utilies` (`Utilies` -> `Managers`)
- **BREAKING:** Переименован метод `EmulatorUnsafeExtension.GetRawEmulator` (`GetRawEmulator` -> `GetRawManagerDevices`)
- **BREAKING:** Первичный конструктор `ManagerDevices(PortBus)` заменён на `ManagerDevices(PortSize, DevicePortSize)` в `ManagerDevices`
- **BREAKING:** Исправлена опечатка в имени класса `VmPojectUnsafeExtension` -> `VmProjectUnsafeExtension`

### Удалено
- Приватное поле `PortBus` в `Device`
- **BREAKING:** Файл `Emulator.cs` и класс `Emulator`

### Исправлено
- `ManagerDevices.Count`: флаг `_isDirty` не сбрасывался обратно в `false` после пересчёта

## [0.23.0] - 2026-11-25

### Добавлено
- статичное свойство `FrozenSet<ErrorCode> ErrorCodesValidateTable { get; }` в `DiagnosticsCompilerExtension`

### Изменено
- **BREAKING:** добавлены некоторые параметры для синхронности `RunAndCleanup` и `RunOnce` с `RunAndKeep`
- переписан Nantuc.Samples.Scratch на использование более безопасного и коротного кода
- заменен `Enum.GetValues()` в `DiagnosticsCompilerExtension` на явную коллекцию `FrozenSet<ErrorCode> = [...]`

### Удалено
- **BREAKING:** удален класс `LoggingFaultPolicyMinimal`, причина: dead и legacy code

## [0.22.0] - 2026-11-24

### Добавлено
- модуль `Nantuc.Samples.InWeb` в примеры

## [0.21.0] - 2026-11-24

### Изменено
- заменена генерация `AsmLanguageDefinition.MnemonicMap` с ручного `["OpCode"] = OpCode` на статичные генераторы (убрана аллокация `Dictionary`)

### Удалено
- **BREAKING:** метод `CodeGenUtils.GetAlignment`
- **BREAKING:** метод `GlobalMemoryManager.AllocatePseudoGlobals`
- **BREAKING:** метод `GlobalMemoryManager.TryGetAddress`
- **BREAKING:** метод `VariableAccessor.GetVariableSize`

## [0.20.0] - 2026-11-23

### Добавлено
- `IdStateExtension` свойство расширение `string AsText` для `IdState` по аналогии с другими `enum`

### Изменено
- **BREAKING:** `OpCodeExtension.cs`: заменено на свойство `OpName()` -> `AsText`
- **BREAKING:** `OpCodeSizeExtension.cs`: заменено на свойство `SizeName()` -> `AsText`
- **BREAKING:** `RegTypeExtension.cs`: заменено на свойство `RegName()` -> `AsText`
- **BREAKING:** `BiosStatusExtension.cs`: заменено на свойство `StatusName()` -> `AsText`
- **BREAKING:** `ProcessorSnapshot` перемещен в `Nantuc.Common`
- мелкие правки кода которые не меняют логику

### Удалено
- **BREAKING:** удален метод `AlignUpArithmetic` из `AlignmentExtensions`, dead-code

## [0.19.0] - 2026-11-23

### Добавлено
- статичные классы `*Extension` для `OpCode`, `OpCodeSize`, `RegType` и `BiosStatus`

### Удалено
- **BREAKING:** `extension` методы из `Compiler` для `OpCode`, `OpCodeSize`, `RegType` и `BiosStatus`

## [0.18.0] - 2026-11-23

### Добавлено
- `Device.cs` метод `Step` - пошаговое выполнение в режиме без отладки
- `Device.cs` метод `BatchStep(int)` - пошаговое выполнение в режиме без отладки
- `DeviceContext.cs` метод `Step` - пошаговое выполнение в режиме без отладки
- `DeviceContext.cs` метод `BatchStep(int)` - пошаговое выполнение в режиме без отладки

### Изменено
- **BREAKING:** `Device.cs` переименовано `NextStepProcessorCount` -> `BatchStepDebug`
- **BREAKING:** `Device.cs` переименовано `NextStepProcessor` -> `StepDebug`
- **BREAKING:** `DeviceContext.cs` переименовано `SingleStep` -> `StepDebug`
- **BREAKING:** `DeviceContext.cs` переименовано `MultiStep` -> `BatchStepDebug`
- логика шага стандартизирована до 1 метода `Device.Step()`

## [0.17.0] - 2026-11-19

### Добавлено
- в раздел метрики добавлена краткая сводка об тестах 

### Изменено
- алгоритм аллокации регистров переработан
- убраны лишние эмиты `mov` в кодогенераторе

## [0.16.3] - 2026-11-18

### Добавлено
- наработки для улучшенного регистрового аллокатора

### Изменено
- все вызовы фабрики `DiagnosticData` заменены на явный `DiagnosticData.Of`, удалены все неявные конструкторы для структуры

### Исправлено
- вывода ошибки `ErrorCode.Parser_ExpectedToken` - `"Expected '{0}', got '{1}' at {2}:{3}"` испралвен, теперь информация правильно форматируется

## [0.16.2] - 2026-11-18

### Добавлено
- привидения типов вида `(byte)300` в компилятор

## [0.16.1] - 2026-11-16

### Добавлено
- в змейке добавлены бортики, а также уменьшена задержка ввода

### Исправлено
- `Nantuc.CLI` теперь вызывается через `nantuc` а не `nantuc.cli`

## [0.16.0] - 2026-11-15

### Изменено
- `Processor` разбит на 12 partial-файлов по подсистемам (флаги, память, арифметика, control flow, стек, порты, прерывания, snapshot, faults). Тела методов не изменены - рефакторинг чисто структурный. `MaskOf`/`SignExtend` вынесены в `InstructionHelpers`. Удалён dead code `SetStatusNotSupportedOpCode`.
- **BREAKING:** перемещен в `IR/Emitter`. `IRAssembler` разбит на 3 partial-файла: `.cs` (public API + `MarkLabel` / `Emit*` / `GetItems`), `.Layout.cs` (первый проход - вычисление адресов меток и размеров секций), `.Emit.cs` (второй проход - эмиссия байтов).
  - `Build()` (~90 строк, два вложенных `switch` с ручным offset/alignment) разложен на `ComputeLabelAddresses()` (проход 1) + `EmitItem(...)` (проход 2). Сам `Build()` - 15 строк с ясной структурой "layout -> emit".
  - Дублированная логика выравнивания вынесена в общие хелперы `Align(offset, alignment)` и `AdvanceInstructionOffset(instr, offset)` - единая точка для обоих проходов. Изменение выравнивания (например, 16-байтовая граница для SSE-подобных инструкций в будущем) - одна правка вместо двух.
  - `EmitItem` разложен по типу item'а: `EmitInstructionItem` (плоский, с ранним `return` при `!HasImmediate && !IsJump` вместо двух вложенных `if`), `EmitDataItem`, `PadTo`. Разрешение метки перехода - `ResolveJumpTarget`.
  - Padding-буфер `new byte[7]` (heap-аллокация на каждый `Build()`) -> `stackalloc byte[7]` (zero-alloc). Размер 7 рассчитан на alignment ≤ 8 - все текущие вызовы `EmitData` используют 1 или 8. Латентное ограничение сохранено (см. "Известные ограничения").
- **BREAKING:** перемещен в `Asm/Parser`.**`AssemblerParser`** разбит на 5 partial-файлов: `.cs` (API + поля), `.Lexing.cs` (строки, комментарии, секции), `.Instructions.cs` (`ParseInstruction` + `Format*`), `.DataSection.cs` (директивы данных), `.Numbers.cs` (числовые и регистровые хелперы). `_regMap` / `_opMap` (85 строк ручных словарей) перенесены в `AsmLanguageDefinition.MnemonicMap` / `RegisterMap` - единый source of truth с `FrozenSet` для регексов. `ProcessLines` (70 строк) разложен на `ProcessSectionDirective` / `ProcessDataLine` / `ProcessCodeLine`. `Format*`-методы используют общий `RequireOperands` вместо 3×повтора `if (tokens.Length < N) Throw`. Удалена мёртвая строка `line.IndexOf(';')` (разделитель `;` уже съеден `Split`). Исправлена опечатка `FormateLOAD_IND__STORE_IND` -> `FormatLOAD_IND_STORE_IND`.

## [0.15.0] - 2026-11-15

### Добавлено
- `SaveDepthEstimator` - оценка максимальной глубины `ExpressionSaveDepth` вынесена из `FunctionContext` в отдельный static-класс (`Estimate(ASTNode?)`).
- `VariableLayoutBuilder` - раскладка переменной (размер, регистр/стек, signedness) вынесена из `FunctionContext`.
- `LocalVarCollector` - сбор локальных переменных по телу функции вынесен из `FunctionGenerator` (`Collect(BlockNode)`).
- `ConstantEvaluator` - свёртка констант в инициализаторах вынесена из `FunctionGenerator`.
- `VariableAccessAnalyzer` - оба AST-walker'а из `RegisterAllocator` (`CollectAddressTakenVars`, `CollectVarEvents`).
- `GreedyGraphColorer` - жадная раскраска графа интерференции вынесена из `RegisterAllocator` (`Color(graph, availableRegs)`).
- `WordRegexBuilder` - общий builder `\b(...)\b`-паттерна из `FrozenSet<string>`; используется `NantucCLanguageDefinition` и `AsmLanguageDefinition`.
- `LanguageDefinitionDriftTests` - regression-тесты на согласованность `Regex` и `FrozenSet` в языковых определениях, в т.ч. на исторический баг с `"new"`.
- автоматизировано снятие метрик кода для всех модулей

### Изменено
- **BREAKING:** типы `Lexer`, `Token`, `TokenType`, `TokenTypeExtension` перемещены в `Nantuc.Compiler.C.Lexer`.
- **BREAKING:** `FunctionContext`, `SaveDepthEstimator`, `VariableLayoutBuilder` перемещены в `Nantuc.Compiler.C.CodeGenerator.FunctionCtx`.
- **BREAKING:** `FunctionGenerator`, `LocalVarCollector`, `ConstantEvaluator` перемещены в `Nantuc.Compiler.C.CodeGenerator.FunctionGen`.
- **BREAKING:** `RegisterAllocator`, `VariableAccessAnalyzer`, `GreedyGraphColorer`, `RegisterAllocationResult` перемещены в `Nantuc.Compiler.C.CodeGenerator.RegistersAlloc`.
- **BREAKING:** `NantucCLanguageDefinition.GetKeywordRegex()` заменён свойством `KeywordRegex`.
- **BREAKING:** в `AsmLanguageDefinition` `GetMnemonicRegex()` / `GetRegisterRegex()` заменены свойствами `MnemonicRegex` / `RegisterRegex`; `Mnemonics` / `Registers` теперь `FrozenSet<string>` properties вместо `public static readonly` полей.
- `Lexer` разбит на 4 partial-файла: `.cs`, `.Trivia.cs`, `.Literals.cs`, `.Operators.cs`; `ReadOperator` переведён на табличный разбор (`Operators` - массив, порядок = приоритет); устранены 13 повторов `_position++; _column++;` через `Advance()` / `AdvanceTrackingLine()`.
- `FunctionContext.ComputeMaxBinaryDepth` - магические `+1` заменены именованной константой `SaveSlot`; вложенные `Math.Max(a, Math.Max(b, c))` заменены на `Max(a, b, c)`; сложные кейсы (`Assignment`, `FunctionCall`, `IndirectCall`) вынесены в именованные методы с комментариями.
- `FunctionContext.Create` разбит на 5 фаз: `CollectVariables` -> `BuildVarNodeMap` -> `AllocateRegisters` -> `BuildVarMap` -> `ConfigureReturnInfo`; дубли `IsSigned` и `ContainsKey(type)` вынесены в `ComputeIsSigned` / `CanUseRegister`.
- `FunctionGenerator` разбит на 4 partial-файла: `.cs`, `.DataSection.cs`, `.Prologue.cs`, `.Epilogue.cs`; `GenerateFunction` разложен на `EmitPrologue` -> `GenerateBlock` -> `EmitEpilogue`; маршалинг параметров - `EmitRegisterParam` / `EmitStackParam`; `ErrorReporter` приведён к полю `_erRep`.
- `RegisterAllocator` разбит на 2 partial-файла: `.cs`, `.Interference.cs`; `BuildInterferenceGraph` разложен на `ComputeLiveRanges` + `Overlaps`; `AddDef` + `AddUse` объединены в `AddEvent`.
- `NantucCLanguageDefinition` - `KeywordRegex` строится из `Keywords` через `WordRegexBuilder`; удалён `[GeneratedRegex]` и хардкоженный `KeywordPattern`.
- `AsmLanguageDefinition` - приведён к форме `NantucCLanguageDefinition`: property getters, `XxxRegex`-нейминг, `WordRegexBuilder`; удалён статический конструктор.

### Удалено
- `FunctionGenerator.EvaluateConstant(ASTNode)` - перегрузка без `structTable`, ни одного вызова (dead-code).
- `NantucCLanguageDefinition.[GeneratedRegex]` + `KeywordPattern` - источник drift-бага.
- Дублирование `allVars` ↔ `allVarNodes` в `FunctionContext.Create`.

### Исправлено
- `NantucCLanguageDefinition`: `"new"` присутствовал в `KeywordPattern`, но отсутствовал в `Keywords`; вызывало расхождение между `Lexer` (использует `Keywords`) и внешним tooling'ом (использовал `GetKeywordRegex()`). Теперь `KeywordRegex` строится из `Keywords` - drift невозможен как класс ошибки.
- `FunctionGenerator.GenerateGlobalInit`: `dummyCtx.VarMap` был `null!`; глобальный инициализатор вида `int x = y;` привёл бы к `NullReferenceException` в `VariableAccessor.LoadToRegister`. Теперь `VarMap = []`.

### Известные ограничения
- `VariableAccessAnalyzer.CollectVarEvents` не обходит `LValue` и `IndexExpr` в `AssignmentNode`: `i` в `arr[i] = v`, `p` в `*p = v`, `obj` в `obj.f = v` не помечаются как `use`. Может приводить к неоптимальной, но не некорректной на практике раскраске. Отдельный PR с regression-тестами.
- `Lexer`: непарные `**` и `!!` токенизируются как один оператор (нестандартно для C); `SkipBlockComment` / `ReadString` / `ReadChar` не сообщают об ошибке при незакрытом комментарии/литерале.

## [0.14.1] - 2026-11-15

### Изменено
- **BREAKING:** `ExpressionGenerator`, `StatementGenerator` и `Parser` разделены на `partial` файлы поменьше, созданы их собственные `namespace`, улучшена читаемость, удален dead-code

## [0.14.0] - 2026-11-14 

### Добавлено
- добавлены новые опкоды в конец `enum` - `CASTS` и `CASTZ`
- добавлены новые опкоды в парсер ассмеблера
- компилятор теперь использует касты для симуляции переполнения `Int8`, `Int16`, `Int32` и их `UInt*` версии
- новые тесты на компилятор

### Изменено
- `Lisr<FieldInfo>` заменен на `Dictionary<string, FieldInfo>` в классе `StructLayout`
- **BREAKING:** переименование `ThrowCompiler` -> `ErrorReporter`
- **BREAKING:** переименование `Optimizators` -> `Optimizations`

## [0.13.2] - 2026-11-13

### Добавлено
- новое свойство `TimeSpan SleepWaitTimeout { get; }` со стандартный значением `TimeSpan.FromMilliseconds(15);` у интерфейса `IProcessorPolicy`

### Исправлено
- исправлена DoS и OOB уязвимости у ВМ, но она стала медленнее

## [0.13.1] - 2026-11-12

### Исправлено
- баг изза которого `a < b << c;` не распарсивался (оставался `<< c;`)

## [0.13.0] - 2026-11-12

### Добавлено 
- новый метод в интерфейс `IProcessorPolicy` - `bool AllowUnsafeOpCodes { get; }` - разрешение использовать процессором небезопасные опкоды изза проблем с безопасностью
- сами блоки с условиями для *_UNSAFE инструкций
- новая структура `readonly record struct DiagnosticResult(string Message, ErrorCode ErrorCode)` для диагностики ошибок

### Изменено
- **BREAKING:** имя `IProcessorFaultPolicy` => `IProcessorPolicy`
- **BREAKING:** изменены свойства `Errors` для результатов компиляции, они теперь возвращают не только готовую строку но и по возможности `ErrorCode` - если не могут вернуть конкретный то возвращают `ErrorCode.NotImplemented`
- исправлен баг из за которого инструкции `LOAD_UNSAFE` и `STORE_UNSAFE` заменялись на свои безопасные варианты

### Документация
- синхронизирована документация с кодом

## [0.12.0] - 2026-11-10

### Изменено
- **BREAKING:** переименование класса `ILAssembler` -> `IRAssembler`
- **BREAKING:** переименование типов `Peephole*` -> `IR*`
- рефакторинг класса `RamFileService`, теперь он лучше эмулирует реальную фс, но все еще считается Mock классом

### Добавлено
- класс `CompilerOptimizerExtension` - позволяет вытащить из `CompilerOptimizer` IR и AST оптимизаторы из слоя `Nantuc.Compiler`
- добавлены флаги дамба ОЗУ и регистров для CLI команды `run`
- `try - finally` блок для `DeviceContext.Run` и `DeviceContext.DebugRun` чтобы корректно возвращаться из запущенного состояния в незапущенное

## [0.11.0] - 2026-11-09 

### Добавлено
- `ROADMAP.md`
- бенчмарки сравнения `Nantuc Nantuc C` и `Nantuc VM` с другими языками и их скоростью вычислений

## [0.10.0] - 2026-11-08

### Добавлено
- новые методы для копирования ОЗУ `Nantuc VM`
- новый класс для статичного анализа байт кода - `Bytecode/BytecodeExtension.cs`
- у всех `NuGet` пакетов теперь есть свои `README.md` файлы

### Изменено
- **BREAKING:** смена имени класса `CompilerExtension` -> `DiagnosticsCompilerExtension`
- **BREAKING:** смена имени `namespace` `Compiler` -> `Diagnostics`

### Документация
- добавлены пункты о `Bytecode/BytecodeExtension.cs`
- синхронизированы пункты о `Diagnostics/DiagnosticsCompilerExtension.cs`
- синхронизированы пункты о `DeviceCtx/DeviceContextExtensions.cs`

## [0.9.0] - 2026-11-08

### Добавлено
- добавлен новый модуль `Nantu.CLI`
- добавлен новые тесты `Nantuc.CLI.Tests`

### Документация
- Обновлен корневой `README.md` и его локализация
- Добавлен новый `README.md` для `Nantuc.CLI`

## [0.8.3] - 2026-11-05

### Добавлено
- новые std библиотеки в `Nantuc.Hosting.Extensions.StdLibraries.Libraries`: `imath`, `bitops`, `ovf`
- добавлен тест на аллокатор из `std`
 
### Изменено
- **BREAKING:** интерфейс `ITimerSimulationResult` заменен на `readonly record struct TimeSimulationResult(TimeSpan Elapsed, long Steps)` все места с старой сематикой заменены на новую

### Документация
- Обновлен корневой `README.md` и его локализация, он стал меньше

## [0.8.2] - 2026-11-04

### Изменено
- Репозиторий разделён на `src/`, `tests/`, `samples/`, `benchmarks/`.
- Solution-файл пересобран под новую раскладку.
- Обновлены относительные пути в `ProjectReference` после переезда проектов.
  
## [0.8.1] - 2026-11-04

### Изменено
- Настроена упаковка и публикация NuGet-пакетов через GitHub Actions.
- Изменений в коде нет.

## [0.8.0] - 2026-11-04

### Добавлено
- новый `ErrorCode` - `Parser_IncludeNotFound = 1209`,
- добавлены соотсветсвующие записи в `error-codes.md`
- добавлен соотсветсвующий элемент в `DefaultErrorMessageProvider`
- добавлены новые кейсы в [`Nantuc.Benchmarks/SourceCasesNantucC.cs`](Nantuc.Benchmarks/SourceCasesNantucC.cs)
- исходные файлы для бенчмарков находятся в отдельном файле [`Nantuc.Benchmarks/SourceCasesNantucC.cs`](Nantuc.Benchmarks/SourceCasesNantucC.cs)
- добавлен новый проект [`Nantuc.Benchmarks.BenchmarkDotNet`](Nantuc.Benchmarks.BenchmarkDotNet) - проект использующий фреймворк `BenchmarkDotNet` 

### Изменено
- **BREAKING:** все `namespace` вида `Nantuc.Kernel.*` и соотсветсвующие проекты изменены, убраны `*.Kernel.*` вставки. Для всех кроме `Nantuc.Kernel`

## [0.7.4] - 2026-11-01

### Добавлено
- **Отладчик** в `Nantuc.Hosting.Extensions.Debugging`:
	- `Debugger` - пошаговое исполнение поверх `DeviceContext`: `Step`/`StepOver`/`StepOut`/`Continue`/`ContinueTo`/`RunToEnd`, точки останова (`AddBreakpoint`/`RemoveBreakpoint`/`ClearBreakpoints`/`HasBreakpoint`), `RequestStop()` (единственный потокобезопасный метод - `volatile bool`), `Wake()` из `HALT` (через `ctx.Resume()`), чтение RAM (`ReadRam`/`CopyRamTo`/`ReadByte`/`ReadUInt16`/`ReadUInt32`/`ReadUInt64`/`ReadChar`/`ReadCString`), дизассемблирование (`CurrentInstruction`/`DisassembleAt`/`DisassembleProgram` через `StringDisassembler`), best-effort стек вызовов (`GetCallStack`), событие `Stopped`. Не использует `AsRawDevice`/`unsafe` - только публичный API `DeviceContext` (`RunStepMode`/`StepDebug`/`GetRegistersSnapshot`/`NativeReadOnlyBuffer`).
	- `DebugStop` (`readonly record struct`) - `Reason` + `InstructionPointer` + `StepCount` + `ProcessorSnapshot` + `ProcessorFault`; свойство `IsTerminal` (`Completed || Faulted || Error`).
	- `DebugStopReason` (`enum`) - `None`/`StepComplete`/`Breakpoint`/`Completed`/`Faulted`/`Sleeping`/`StepLimit`/`UserStop`/`Error`.
	- `CallStackFrame` (`readonly record struct`) - `Index` + `ReturnAddress` + `StackAddress` (best-effort: сканирование `[rSP, RamSize)` на 8-байтные значения в диапазоне кода; VM не хранит frame pointer).
- Новые свойства у `ProcessorSnapshot` (нужны отладчику для `DebugStop.Snapshot` и `CurrentInstruction`):
	- `uint RawInstruction { get; }` - сырое слово инструкции по текущему `rIP`
	- `ulong DataByInstruction { get; }` - 64-битный immediate, пришедший с инструкцией
	- `BiosStatus FetchStatus { get; }` - статус на момент снимка
	- `ulong DataFault { get; }` - `DataByInstruction`, если `FetchStatus != Success`, иначе `0`
	- `OpCode OpCode { get; }` - декодированный опкод из `RawInstruction`
	- `RegType FirstRegister { get; }` - декодированный `Reg1`
	- `RegType SecondRegister { get; }` - декодированный `Reg2`
	- `OpCodeSize DataSizeCode { get; }` - декодированный `OpCodeSize` (имеет смысл для `LOAD`/`STORE`/`*_IND`)
- добавлен файл [`docs/error-code.md`](docs/error-code.md) с таблицей "код -> аргументы -> шаблон"
- добавлен не точный перевод для документации, русская документация остается просто добавляется `*.ru.*` перед `*.md`


### Изменено
- **BREAKING:** `ProcessorReader` изменено название класса на `ProcessorSnapshot`
- **BREAKING:** `INativeReadOnlyBuffer` изменено название интерфейса на `IReadOnlyNativeBuffer`
- Получение `ProcessorSnapshot` из `Processor`, изменено внутреннее получение в соответствии с новыми свойствами (`RawInstruction` читается из `rIP`, `OpCode`/`FirstRegister`/`SecondRegister`/`DataSizeCode` - через `InstructionDecoder.DecodeRawInstToEnums`, `DataByInstruction` - из `_lastFaultData`/immediate, `DataFault` - только при `FetchStatus != Success`)
- Кеширование и пометка `IsDirty` для `ManagerDevices`, значение `Count` кешируется, если произошли изменения то система пересчитывает все снова


### Исправлено
- закрыты все TODO в README модулей:
	- `Kernel.Common` - сломанные `</summary` в `DevicePortSize.B64/B128/B256`, устаревший `<remarks>` на `InstructionDecoder.HasNeed64IntData`
	- `Kernel.Contracts` - `ProcessorSnapshot.GetArr` бросает `ArgumentException` при `span.Length != 32` (было - `IndexOutOfRangeException`/молчаливые нули), XML на `IReadOnlyLogOptimization.GetLogs`
	- `Kernel.Diagnostics` - XML на `IErrorMessageProvider.GetMessage`/`TryGetTemplate`
	- `Kernel` - `Device.Dispose` освобождает `_wakeSignal` (было - утечка)
- `Device.Dispose` теперь освобождает `_wakeSignal`
- рассинхронизация в README файлах

### Удалено
- класс `BenchmarkOptimizer` из модуля `Nantuc.Benchmarks`


## [0.7.3] - 2026-10-31

### Добавлено
- Методы `Pause()` и `Resume()` для `DeviceContext` - просто заставляют процессор уснуть.
- Файл [`docs/bytecode.md`](docs/bytecode.md) - спецификация байткода.
- Файл [`docs/METRICS.md`](docs/METRICS.md) - метрики кода.
- Компилятор различает получение указателя на функцию и её вызов; поправлены массивы указателей.

### Изменено
- **BREAKING:** `ProcessorSnapshot` теперь `readonly struct` (было: `IProcessorSnapshot` - `interface`).
- `onStep` из `DebugRun` вызывается до `_processor.Step()` - благодаря этому мы получаем текущий `ProcessorSnapshot`, а не состояние следующей инструкции.
- Мелкие правки по коду.
- Тесты на работу компилятора разделены на более мелкие файлы.

### Документация
- **Hosting README:** исправлены разделы "API и конструкторы", "Callback’и и результаты", "Типы и возвращаемые значения", "Файлы, загрузка и документация".
- **Корневой README:** метрики кода перенесены в `docs/METRICS.md`.
- Мелкие правки документации.

## [0.7.2] - 2026-10-30

### Добавлено
- Компилятор распознаёт `const` (см. раздел "Константность" в README компилятора).
- Новые `ErrorCode`: `CodeGen_AssignmentToConst = 1316`, `CodeGen_IncrementOfConst = 1317`.
- `TokenTypeExtension.AsText` - без рефлексии (AOT-safe).
- `DiagnosticData` (`Nantuc.Kernel.Diagnostics`) - типизированный аргумент диагностики.
- Новые поля в `VariableNode`, `ParameterNode`, `GlobalInfo`, `VarLocation` (`IsConst`/`IsPointedConst`).
- Тесты на `const` (позитив + негатив - `RunCompile_ConstViolation`).

### Изменено
- **BREAKING:** `ThrowCompiler` - instance-класс (было: `static`).
- **BREAKING:** `IErrorMessageProvider.GetMessage` и `ThrowCompiler.Throw` принимают `ReadOnlySpan<DiagnosticData>` (было: `object`).
- `DefaultErrorMessageProvider` мержит `overrides` поверх стандартных шаблонов (было: замена).
- AST-узлы разнесены по отдельным файлам в `C/AST/`.
- `RegisterAllocationResult` вынесен в отдельный файл.
- Более AOT-friendly: `Enum.ToString()` убран из диагностики, `DiagnosticData` без боксинга.

### Удалено
- **BREAKING:** `ValidateAllCodesCovered` / `TryValidateAllCodesCovered`

### Документация
- **Compiler README:** новые разделы "Константность (`const`)" и "Диагностика: `DiagnosticData`"; обновлены дерево, API-таблица, пайплайн, "Что исправить", "Что сделано".
- **Kernel.Diagnostics README:** новый раздел про `DiagnosticData` и AOT; `ThrowCompiler` описан как instance; обновлены `ErrorCode`, `DefaultErrorMessageProvider`, примеры.

## [0.7.1] - 2026-10-30

### Добавлено
- `IdStateExtension` - класс расширения для конвертации `int` в `IdState`.
- Новый элемент `HostStopped` в `BiosStatus` - отправляется процессору при вызове `Stop()` у `Device` или `DeviceContext`.

### Изменено
- **Песочница:** частично реализована политика песочницы на хосте; Nantuc VM из коробки работает только в полностью изолированной песочнице - может только отправлять данные и получать их по запросу `IN`/`OUT`. Определение "песочница" в корневом README скорректировано.
- `ResetMemoryRam` теперь передаёт в `ThrowIfRunning()` сообщение `"Cannot clear RAM while device is running. Call Stop() first."` вместо дефолтного "Cannot launch program while device is running...".

### Исправлено
- `InstructionDecode.HasNeed64IntData(Opcode opcode)` ранее игнорировал `LOAD_UNSAFE` и `STORE_UNSAFE` - теперь они занесены в таблицу.
- Исправлена и дополнена XML-документация для класса `HostProject`.

### Документация
- Добавлена более подробная XML-документация к `AlignmentExtensions`.
- **Корневой README:** метрики кода изменены на актуальные.

## [0.7.0] - 2026-10-29

### Добавлено
- Компилятор Nanasm различает сегменты `.data` и `.code`.
- `Nantuc.Hosting.Unsafe` - новые классы для получения объектов `Kernel`.
- Полная поддержка WAsm и AOT Native.
- Новые тесты:
  - проверка, что ID, приходящий при неверных данных, невалиден;
  - проверка, что `PortControllerBase` безопасен при двойном `Dispose`;
  - проверка, что при удалении устройства из системы вызывается его `Dispose` и устройство удаляется из системы.

### Изменено
- Начат Changelog; версия проекта зафиксирована как 0.7.0.

### Исправлено
- `HaltWakeTests` (`DebugRun_ShouldStopAfterStepLimit`, `ReleaseRun_ShouldStopAfterStepLimit`): исправлена ошибка, при которой свойство возвращало `StepCount` на 1 больше ожидаемого.

### Документация
- Соответствующие изменения в README затронутых разделов.

> Changelog ведётся с 2026-10-29; до этой даты история доступна только в коммитах.
