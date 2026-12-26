# Nantuc.Cli - README

> Консольный интерфейс платформы Nantuc: компиляция проекта в байткод, запуск программ в виртуальной машине, дизассемблирование и управление библиотеками инклюдов.
> [← Корень](../../README.ru.md), [Common](../Nantuc.Common/README.ru.md), [Contracts](../Nantuc.Contracts/README.ru.md), [Diagnostics](../Nantuc.Diagnostics/README.ru.md), [Kernel](../Nantuc.Kernel/README.ru.md), [Compiler](../Nantuc.Compiler/README.ru.md), [VmApplication](../Nantuc.VmApplication/README.ru.md)

---

## Содержание

- [Об этом модуле](#об-этом-модуле)
- [Установка](#установка)
- [Ключевые компоненты](#ключевые-компоненты)
- [Команды и параметры](#команды-и-параметры)
  - [compile](#compile)
  - [run](#run)
  - [disasm](#disasm)
  - [lib](#lib)
  - [help](#help)
  - [version](#version)
- [Примеры использования](#примеры-использования)
- [Зависимости](#зависимости)
- [Особенности реализации](#особенности-реализации)

---

## Об этом модуле

`Nantuc.Cli` - это точка входа для работы с платформой Nantuc из командной строки. Модуль является тонкой обёрткой над публичным API `Nantuc.VmApplication` и предоставляет следующие команды:

- **compile** (`compile`, `nancl`, `build`) - компиляция исходных файлов проекта (Nantuc C / Nanasm) в бинарный образ `program.bin`;
- **run** - загрузка и исполнение скомпилированной программы в эмуляторе виртуальной машины;
- **disasm** - дизассемблирование бинарного образа в текстовый листинг или декомпиляция обратно в компилируемый исходник Nanasm с флагом `-tn`;
- **lib** (`lib`, `include`) - управление библиотеками инклюдов (добавление, удаление, проверка существования, список);
- **help** (`help`, `h`) - вывод справки;
- **version** (`--version`, `version`) - вывод версии пакета.

CLI не содержит собственной логики компиляции или исполнения - все операции делегируются соответствующим сервисам из `Nantuc.VmApplication` и `Nantuc.Compiler`. Задача модуля - разобрать аргументы командной строки, настроить файловый сервис и пути проекта, вызвать нужный сценарий и вывести результат (или ошибку) в консоль.

Модуль таргетит `net10.0` и использует `Testably.Abstractions` для абстракции над файловой системой, что позволяет тестировать команды с `MockFileSystem`.

---

## Установка

Модуль поставляется как **NuGet-пакет** и предназначен для установки в качестве глобального инструмента `.NET` (`.NET tool`). В проекте включён `<PackAsTool>true</PackAsTool>`, поэтому после публикации пакет можно установить командой:

```bash
dotnet tool install --global Nantuc.Cli
```

После установки в системе появится команда `nantuc`:

```bash
nantuc help
```

Обновление до последней версии:

```bash
dotnet tool update --global Nantuc.Cli
```

Удаление:

```bash
dotnet tool uninstall --global Nantuc.Cli
```

> **Примечание:** для установки требуется .NET SDK (или runtime) версии 10.0 или новее, поскольку проект таргетит `net10.0`.

---

## Ключевые компоненты

- **`CliApplication`** - центральный диспетчер команд. `Create(fileService, projectConfig, output, error)` создаёт экземпляр из `ILibraryFileService`, `IProjectFilesConfig` и двух `TextWriter` (output и error). `Run(ReadOnlySpan<string>)` разбирает первый аргумент как имя команды, разрешает алиасы (`compile`/`nancl`/`build`, `lib`/`include`, `help`/`h`, `--version`/`version`) и передаёт остальные аргументы соответствующему обработчику.
- **`ProjectsPathsConfig`** - реализация `IProjectFilesConfig`; конструктор принимает `includePath`. Определяет `BaseDirectory` (текущая рабочая директория), `ProjectPath` (совпадает с `BaseDirectory`), `IncludePath` (аргумент конструктора; `Program` передаёт `AppContext.BaseDirectory/include`), `ExtensionsNanasm` (`".asm"`, `".nanasm"`) и `ExtensionsNantucC` (`".c"`, `".nc"`).
- **`FileSystemLibraryFileService`** - реализация `ILibraryFileService` поверх `IFileSystem`. Обеспечивает чтение/запись файлов проекта и инклюдов, управление библиотеками (добавление, удаление, проверка существования, список), `TryGetFullPath` и свойство `FileSystem`. Конструктор создаёт директорию инклюдов, если её нет.
- **`CLIHelper`** - набор статических утилит для разбора аргументов: поиск флага (`HaveFlag`), извлечение значения по флагу (`TryGetArgByFlag`), преобразование строки в байты (`GetBytesFromText`).
- **Команды** (`CompileCommand`, `RunCommand`, `DisassembleCommand`, `LibCommand`, `ErrorCommand`) - инкапсулируют логику конкретного сценария. У `CompileCommand`, `RunCommand` и `DisassembleCommand` есть статический метод `TryCreate`, который проверяет обязательные аргументы и создаёт экземпляр, либо возвращает `false` и пишет сообщение об ошибке. `DisassembleCommand` в зависимости от флага `-tn`/`-toasm`/`-tonanasm` выдаёт либо текстовый листинг (`StringDisassembler`), либо компилируемый Nanasm (`Disassembler` + `NanasmDecompiler`). `LibCommand` создаётся в `CliApplication` напрямую; `ErrorCommand` в `CliApplication` не используется.
- **`Program.cs`** - собирает приложение: создаёт `RealFileSystem`, `ProjectsPathsConfig` с путём к `include` рядом с исполняемым файлом, `FileSystemLibraryFileService` и вызывает `CliApplication.Create(...).Run(args)`.

---

## Команды и параметры

### compile

Компилирует проект в бинарный файл `program.bin` и сохраняет его в указанную директорию.

**Обязательные параметры:**
- `-s`, `-sv`, `-save <dir>` - директория, в которую будет записан `program.bin`.

**Опциональные параметры:**
- `-o`, `-opt` - включить оптимизации (AST + IR).

**Поведение:**
- Без флага оптимизации вызывается `Compile(BaseAddressProgram, false)` и результат сохраняется как есть.
- С флагом оптимизации вызывается `CompileToIR(BaseAddressProgram, true)`, затем `OptimizationIR(res, 5)` и `Build()`. `VmHostProjectBuilder` собирается с `WithOptimizator(null)`, поэтому `Build()` создаёт `VmCompilerOptimizator` по умолчанию (стандартные наборы правил AST и IR).
- При ошибках компиляции выводит `code.Errors` в writer команды `wr` (`CliApplication` передаёт туда stdout) и возвращает код `-1`.
- При успехе сохраняет `<dir>/program.bin` через `IFileService.SaveFile`; недостающие родительские директории создаёт `FileSystemLibraryFileService.SaveFile`.

**Пример:**
```bash
nantuc compile -s bin -o
```

---

### run

Загружает бинарный файл в эмулятор виртуальной машины и исполняет его.

**Обязательные параметры:**
- `-p`, `-prog <file>` - путь к файлу `program.bin` (или другому образу).

**Опциональные параметры:**
- `-ram`, `-ram-size`, `-r <size>` - размер RAM (по умолчанию `1MB`). Допустимые значения: `64B` ... `2GB`.
- `-ps`, `-port-size`, `-port <size>` - размер порта (по умолчанию `1KB`). Допустимые значения: `64B` ... `512KB` (степени двойки).
- `-dps`, `-device-per-port`, `-device-on-port <size>` - количество портов на устройство (по умолчанию `16B`). Парсер принимает `8B`, `16B`, `32B`, `64B`, `128B`, `256B`, `512B`, `1KB`; справка перечисляет только `8B` ... `256B`.
- `-l`, `-limit <N>` - максимальное количество шагов выполнения (по умолчанию без ограничения). Неположительное или непарсящееся значение игнорируется, лимит остаётся без ограничения.
- `-t`, `-timer`, `-lt` - включить таймер (`LaunchOptions.ShowTimer`). CLI всегда печатает `Total steps: <N>, Elapsed: <mm:ss.fff>` после запуска; без `-t` затраченное время равно нулю.
- `-dm`, `-dumpm`, `-dump-memory <file>` - по окончании выполнения записать полный дамп RAM (`ctx.GetAllRamAsNewArray()`) как сырые байты ровно в `<file>`. Родительские директории создаются при необходимости. Значение должно быть путём к файлу: пустой путь, путь с разделителем директории на конце или существующая директория отклоняются с кодом `-2`.
- `-dr`, `-dumpr`, `-dump-registers <file>` - по окончании выполнения записать дамп регистров ровно в `<file>`: 32 строки вида `r0: <value>` (по одной на регистр). Родительские директории создаются при необходимости. К `-dm` применяется та же проверка пути к файлу.

**Поведение:**
- Читает образ через `IFileService.ReadFile`, преобразует его в байты через Latin1, создаёт `VmEmulatorBuilder` и настраивает размер порта и количество портов на устройство.
- Регистрирует устройство VM (`DeviceSpec.Create(ram)`) в секторе `0` и устройство ввода-вывода `SynchronousIOStream(Console.Out, PortCharEncoding.Utf16)` под именем `"iostream"` в секторе `1`.
- Загружает программу по адресу `0` с `TryLoadProgram`. При ошибке загрузки выводит сообщение об ошибке и возвращает `-1`.
- Запускает программу через `ctx.Run(new LaunchOptions(0, limit, showTimer))`, который возвращает `ProcessorResult(Fault, Elapsed, Steps)`. Всегда печатает `Total steps` и `Elapsed`; если `res.Fault.Status != BiosStatus.EndProgram`, выводит статус сбоя, fault data, instruction pointer и opcode.
- Записывает запрошенные дампы памяти/регистров, затем возвращает `(int)regs[RegType.r0]` как код возврата процесса.

**Пример:**
```bash
nantuc run -p bin/program.bin -ram 4MB -l 100000 -t
```

---

### disasm

Дизассемблирует бинарный образ. По умолчанию выводится текстовый листинг; с флагом `-tn`/`-toasm`/`-tonanasm` команда работает как декомпилятор и выдаёт компилируемый исходник Nanasm.

**Обязательные параметры:**
- `-f`, `-file <file>` - путь к бинарному файлу.

**Опциональные параметры:**
- `-cs`, `-codes <N>` - размер секции кода в байтах (по умолчанию размер файла). Оставшиеся после `-cs` байты считаются секцией `.data`.
- `-tn`, `-toasm`, `-tonanasm` (алиасы `-to-asm`, `-to-nanasm`) - выдать компилируемый Nanasm вместо текстового листинга.
- `-s`, `-save <dir>` - сохранить результат в `<dir>/result-decompile.txt` (листинг) или `<dir>/result-decompile.nanasm` (`-tn`) вместо вывода в консоль.

**Поведение:**
- Читает файл и преобразует текст в байты (Latin1).
- В режиме листинга вызывает `StringDisassembler.Disassemble(bytes, codeSize)`.
- В режиме декомпилятора вызывает `Disassembler.Disassemble(bytes, codeSize)`, получая `DisassemblyResult`, а затем `result.ToNanasm()` (`NanasmDecompiler.Decompile`). Цели переходов/вызовов и абсолютные адреса памяти/данных заменяются сгенерированными метками `label_1`, `label_2`, ... в порядке возрастания адреса; секция `.data` выводится директивами `.byte` по 8 байт (последняя может быть короче) без разделения данных по типам.
- Для побайтового совпадения при пересборке образа с `.data` передайте через `-cs` размер секции кода вместе с выравнивающим паддингом до 8 байт (для `CompilationResult` это `CodeSize`). Декомпилятор отклоняет секцию данных, начинающуюся не по 8-байтовой границе, неполные инструкции и неразобранные хвостовые байты: пишет причину в stderr и возвращает `-1`.
- Декомпилированный исходник можно скомпилировать, положив его как `.nanasm`-файл в проект и выполнив `nantuc compile`; собирайте его без других исходников, чтобы абсолютные адреса и раскладка не изменились.
- `-cs` должен быть неотрицательным целым; при неверном значении выводит ошибку и возвращает `-2`.
- Если `savePath` не задан, выводит текст в консоль; иначе сохраняет файл результата и сообщает `result saved in: <target>`.

**Пример:**
```bash
nantuc disasm -f bin/program.bin -cs 64 -s out
nantuc disasm -f bin/program.bin -cs 64 -tn -s out
```

---

### lib

Управление библиотеками инклюдов.

**Действия:**

| Действие | Аргументы | Описание |
|----------|-----------|----------|
| `add`    | `<name> <content>` или `-p <file>` / `-path <file>` | Добавить инклюд из строки или из файла. При `-p`/`-path` именем инклюда становится имя файла указанного пути. |
| `remove` | `<name>` | Удалить инклюд по имени. |
| `exist`  | `<name>` | Проверить существование инклюда. Возвращает код `0` (да) или `1` (нет); печатает `Да`/`Нет`. |
| `list`   | - | Вывести список всех инклюдов. |

**Примеры:**
```bash
nantuc lib add -p ./extra.inc
nantuc lib add mylib "int foo() { return 42; }"
nantuc lib list
nantuc lib exist mylib
nantuc lib remove mylib
```

---

### help

Выводит `CliMessages.UsageText` в stdout и возвращает `0`. Доступна как `help` или `h`.

```bash
nantuc help
```

---

### version

Выводит версию пакета в виде `nantuc <PackageVersion>` и возвращает `0`. Доступна как `--version` или `version`.

```bash
nantuc --version
```

---

## Примеры использования

1. **Скомпилировать проект с оптимизацией:**
   ```bash
   nantuc compile -s ./bin -o
   ```

2. **Запустить программу с ограничением шагов и таймером:**
   ```bash
   nantuc run -p ./bin/program.bin -ram 8MB -ps 4KB -l 500000 -t
   ```

3. **Дизассемблировать первые 128 байт и сохранить результат:**
   ```bash
   nantuc disasm -f ./bin/program.bin -cs 128 -s ./out
   ```

4. **Декомпилировать секцию кода и секцию `.data` в компилируемый Nanasm:**
   ```bash
   nantuc disasm -f ./bin/program.bin -cs 128 -tn -s ./out
   ```

5. **Добавить инклюд из файла и проверить его наличие:**
   ```bash
   nantuc lib add -p ./print.nc
   nantuc lib exist print.nc
   ```

---

## Зависимости

`Nantuc.Cli` ссылается на:

- **`Nantuc.VmApplication.Extensions`** - предоставляет `VmHostProjectBuilder`, `VmEmulatorBuilder`, `CompilationResult`, `DeviceSpec`, `SynchronousIOStream`, `Disassembler`, `DisassemblyResult`, `NanasmDecompiler`, `StringDisassembler` и другие типы, необходимые для компиляции, исполнения, дизассемблирования и декомпиляции.
- **`Nantuc.Compiler`** (транзитивно через `VmApplication.Extensions`) - компилятор Nantuc C и ассемблер.
- **`Nantuc.Kernel`** (транзитивно) - ядро виртуальной машины.
- **`Nantuc.Common`** - общие типы (`RamSize`, `PortSize`, `DevicePortSize`, `BiosStatus`, `RegType` и т.д.).
- **`Testably.Abstractions`** `11.1.0` - абстракция файловой системы для тестируемости.

---

## Особенности реализации

- **Путь к инклюдам по умолчанию** - `Program` передаёт `Path.Combine(AppContext.BaseDirectory, "include")` в `ProjectsPathsConfig`. `Program` и конструктор `FileSystemLibraryFileService` создают директорию, если её нет.
- **Проект и инклюды** - `FileSystemLibraryFileService` при чтении файла сначала ищет его в `IncludePath`, затем в `ProjectPath` (текущая рабочая директория). `SaveFile` перезаписывает файл, уже существующий в `IncludePath`; иначе пишет в `ProjectPath`.
- **Кодировка** - файлы проекта и инклюдов читаются и пишутся в UTF-8. Бинарные образы преобразуются в/из строки с кодировкой Latin1 (побайтовое соответствие).
- **Коды возврата** - команды возвращают `0` при успехе, отрицательные значения при ошибках: `-1` при ошибке компиляции/исполнения, ошибке декомпилятора, ошибках `lib` или отсутствии команды; `-2` при неверных аргументах; `-3` при неизвестной команде; `-4` если `compile`, `run` или `disasm` вызваны вообще без аргументов. `lib exist` возвращает `1`, если инклюд не найден (это результат проверки, а не ошибка). `run` возвращает `(int)regs[RegType.r0]`, поэтому успешная программа может вернуть любое целое значение.
- **Оптимизация** - при `compile -o` в `VmHostProjectBuilder` передаётся null-оптимизатор, поэтому `Build()` создаёт `VmCompilerOptimizator` по умолчанию со стандартными наборами правил AST и IR; после `CompileToIR(..., true)` выполняются 5 проходов `OptimizationIR(res, 5)` и `Build()`.

---
