using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.VmApplication.Emulator;
using Nantuc.VmApplication.Project;
using System.Diagnostics.CodeAnalysis;

namespace Nantuc.VmApplication.Extensions.AsyncDeviceExtensions;

public class AsyncDeviceContext
{

    /// <summary>
    /// Ссылка на устройство эмулятора.
    /// </summary>
    private readonly AsyncDevice _device;

    /// <summary>
    /// Текущий режим работы контекста.
    /// </summary>
    private volatile DeviceExecutionMode _mode = DeviceExecutionMode.None;

    /// <summary>
    /// Небезопасный доступ к внутреннему устройству.
    /// </summary>
    /// <remarks>Использовать только внутри сборки и только при полной уверенности в отсутствии гонок.</remarks>
    internal AsyncDevice UnsafeGetDevice => _device;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="DeviceContext"/> для указанного устройства.
    /// </summary>
    /// <param name="device">Устройство эмулятора.</param>
    internal AsyncDeviceContext(AsyncDevice device) => _device = device;

    /// <summary>
    /// Запущено ли устройство.
    /// </summary>
    public bool IsRunning => _device.IsRunning;

    /// <summary>
    /// Количество выполненных шагов устройства.
    /// </summary>
    public long StepCount => _device.StepCount;

    /// <summary>
    /// Размер ОЗУ устройства.
    /// </summary>
    public ulong RamSize => _device.MaxRamSize;

    /// <summary>
    /// Текущий режим выполнения устройства (актуально для UI и диагностики).
    /// </summary>
    public DeviceExecutionMode CurrentMode => _mode;

    /// <summary>
    /// Безопасная обёртка над нативным буфером, позволяет читать ОЗУ устройства.
    /// </summary>
    /// <returns>Объект <see cref="IReadOnlyNativeBuffer"/>, предоставляющий доступ только для чтения.</returns>
    public IReadOnlyNativeBuffer NativeReadOnlyBuffer => _device.NativeReadOnlyBuffer;

    /// <summary>
    /// Останавливает устройство и сбрасывает режим контекста.
    /// </summary>
    public async ValueTask Stop()
    {
        _device.Stop();
        if (_mode == DeviceExecutionMode.Step)
            await _device.StepDebug(null); // дать процессору увидеть StopBySystem
        SetNoneDeviceExecutionMode();
    }

    /// <summary>
    /// Загружает программу в ОЗУ устройства.
    /// </summary>
    /// <param name="program">Программа для загрузки.</param>
    /// <param name="loadAddress">Адрес, начиная с которого загружается программа.</param>
    /// <exception cref="InvalidOperationException">Устройство запущено; перед загрузкой необходимо вызвать <see cref="Stop"/>.</exception>
    public void LoadProgram(ReadOnlySpan<byte> program, ulong loadAddress = ProjectBuilder.BaseAddressProgram)
    {
        ThrowIfRunning("Cannot load program while device is running. Call Stop() first.");
        _device.LoadProgram(program, loadAddress);
    }

    /// <summary>
    /// Пытается загрузить программу в ОЗУ устройства (безопасная форма загрузки).
    /// </summary>
    /// <param name="program">Программа для загрузки.</param>
    /// <param name="loadAddress">Адрес, начиная с которого загружается программа.</param>
    /// <param name="error">Строка с описанием ошибки, если загрузка не удалась; иначе <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если программа успешно загружена; иначе <see langword="false"/>.</returns>
    public bool TryLoadProgram(ReadOnlySpan<byte> program, ulong loadAddress, [NotNullWhen(false)] out string? error)
    {
        if (IsRunning)
        {
            error = "Cannot overwrite the program while the device is running.";
            return false;
        }

        if (_device.TryLoadProgram(program, loadAddress))
        {
            error = null;
            return true;
        }
        error = $"Failed to load the program: memory out of bounds ({loadAddress} + {program.Length} > RAM) or other unexpected error.";
        return false;
    }

    /// <summary>
    /// Запускает цикл устройства в непрерывном режиме; метод оптимизирован для скорости выполнения (Release).
    /// </summary>
    /// <param name="opt">Настройки запуска; при <see langword="null"/> используются <see cref="LaunchOptions.Default"/>.</param>
    /// <returns>Результат работы устройства - причина остановки <see cref="ProcessorResult"/>.</returns>
    /// <exception cref="InvalidOperationException">Устройство уже запущено или установлен другой режим работы.</exception>
    public async ValueTask<ProcessorResult> Run(LaunchOptions? opt = null, CancellationToken ctx = default)
    {
        ThrowIfRunning();
        ThrowByDeviceExecutionMode(DeviceExecutionMode.Continuous);

        try
        {
            opt ??= LaunchOptions.Default;
            return await _device.Run(
                opt.Value.StartAddress,
                opt.Value.StepLimit,
                opt.Value.ShowTimer,
                ctx);
        }
        finally
        {
            SetNoneDeviceExecutionMode();
        }
    }

    /// <summary>
    /// Запускает цикл устройства в отладочном режиме; метод рассчитан на отладку (Debug).
    /// </summary>
    /// <param name="opt">Настройки отладочного запуска; при <see langword="null"/> используются <see cref="LaunchOptionsDebug.Default"/>.</param>
    /// <returns>Результат работы устройства - причина остановки <see cref="ProcessorResult"/>.</returns>
    /// <exception cref="InvalidOperationException">Устройство уже запущено или установлен другой режим работы.</exception>
    public async ValueTask<ProcessorResult> DebugRun(LaunchOptionsDebug? opt = null, CancellationToken ctx = default)
    {
        ThrowIfRunning();
        ThrowByDeviceExecutionMode(DeviceExecutionMode.ContinuousDebug);
        try
        {
            opt ??= LaunchOptionsDebug.Default;
            return await _device.DebugRun(opt.Value.StartAddress,
                             opt.Value.StepLimit,
                             opt.Value.DelayMs,
                             opt.Value.OnStep,
                             ctx);
        }
        finally
        {
            SetNoneDeviceExecutionMode();
        }
    }

    /// <summary>
    /// Запускает устройство в пошаговом режиме.
    /// </summary>
    /// <param name="startAddress">Адрес, с которого запускается устройство.</param>
    /// <param name="onLaunch">Колбэк-функция, вызываемая при запуске.</param>
    /// <exception cref="InvalidOperationException">Устройство уже запущено или установлен другой режим работы.</exception>
    public void RunStepMode(ulong startAddress = ProjectBuilder.BaseAddressProgram)
    {
        ThrowIfRunning();
        ThrowByDeviceExecutionMode(DeviceExecutionMode.Step);
        _device.RunStep(startAddress);
    }

    /// <summary>
    /// Выполняет один шаг устройства в режиме отладки.
    /// </summary>
    /// <param name="onStep">Колбэк для анализа состояния процесса.</param>
    /// <exception cref="InvalidOperationException">Контекст не находится в пошаговом режиме.</exception>
    public async ValueTask StepDebug(Action<ProcessorSnapshot>? onStep = null)
    {
        ThrowIfNotStepMode();
        await _device.StepDebug(onStep);
    }

    /// <summary>
    /// Выполняет несколько шагов устройства подряд в режиме отладки.
    /// </summary>
    /// <param name="count">Количество шагов; по умолчанию 5.</param>
    /// <param name="onStep">Колбэк для анализа состояния процесса после каждого шага.</param>
    /// <exception cref="InvalidOperationException">Контекст не находится в пошаговом режиме.</exception>
    public async ValueTask BatchStepDebug(int count = 5, Action<ProcessorSnapshot>? onStep = null)
    {
        ThrowIfNotStepMode();
        await _device.BatchStepDebug(count, onStep);
    }

    /// <summary>
    /// Выполняет один шаг устройства.
    /// </summary>
    public async ValueTask Step()
    {
        ThrowIfNotStepMode();
        await _device.Step();
    }

    /// <summary>
    /// Выполняет несколько шагов устройства подряд.
    /// </summary>
    /// <param name="count">Количество шагов.</param>
    public async ValueTask BatchStep(int count)
    {
        ThrowIfNotStepMode();
        await _device.BatchStep(count);
    }

    /// <summary>
    /// Завершает работу устройства из пошагового режима и сбрасывает режим контекста.
    /// </summary>
    /// <exception cref="InvalidOperationException">Контекст не находится в пошаговом режиме.</exception>
    public async ValueTask EndStepMode()
    {
        ThrowIfNotStepMode();
        _device.Stop();
        await _device.StepDebug(null);
        SetNoneDeviceExecutionMode();
    }

    /// <summary>
    /// Полностью очищает ОЗУ устройства.
    /// </summary>
    /// <exception cref="InvalidOperationException">Устройство запущено; перед очисткой необходимо вызвать <see cref="Stop"/>.</exception>
    public void ResetMemoryRam()
    {
        ThrowIfRunning("Cannot clear RAM while device is running. Call Stop() first.");
        _device.ResetMemoryRam();
    }

    /// <summary>
    /// Читает значение из порта ввода-вывода этого устройства (читается только его IO-буфер).
    /// </summary>
    /// <param name="offset">Смещение порта.</param>
    /// <returns>Байт данных, прочитанный из порта.</returns>
    public byte ReadPort(ulong offset) => _device.ReadPort(offset);

    /// <summary>
    /// Копирует значения регистров в предоставленный буфер.
    /// </summary>
    /// <param name="destination">Буфер <see cref="Span{T}"/>, в который будут скопированы регистры.</param>
    public void CopyRegisters(Span<ulong> destination) => _device.CopyRegisters(destination);

    /// <summary>
    /// Возвращает снимок значений регистров устройства.
    /// </summary>
    /// <returns>Структура <see cref="SnapshotRegisters"/> для удобного получения регистров.</returns>
    public SnapshotRegisters GetRegistersSnapshot()
    {
        Span<ulong> destination = stackalloc ulong[32];
        _device.CopyRegisters(destination);
        return new(destination);
    }

    /// <summary>
    /// Возвращает информацию о последней причине падения устройства.
    /// </summary>
    /// <remarks>
    /// Если устройство работает и не останавливалось, возвращаются значения:
    /// <c>BiosStatus.Success</c>, 0, 0, <c>OpCode.NOP</c>.
    /// Значение не обновляется на каждой итерации ради оптимизации.
    /// </remarks>
    /// <returns>Структура <see cref="ProcessorFault"/> с информацией о последней ошибке.</returns>
    public ProcessorFault GetLastFault() => _device.GetLastFault();

    /// <summary>
    /// Приостанавливает выполнение устройства (ставит в очередь команду <c>HALT</c>).
    /// </summary>
    public void Pause() => _device.EnqueueExternalCommand(OpCode.HALT.ToUint());

    /// <summary>
    /// Возобновляет выполнение устройства после паузы (ставит в очередь команду <c>WAKE</c>).
    /// </summary>
    public void Resume() => _device.EnqueueExternalCommand(OpCode.WAKE.ToUint());

    /// <summary>
    /// Выбрасывает исключение, если устройство в данный момент запущено.
    /// </summary>
    /// <param name="msg">Сообщение исключения.</param>
    /// <exception cref="InvalidOperationException">Устройство запущено.</exception>
    private void ThrowIfRunning(
        string msg = "Cannot launch program while device is running. Call Stop() first.")
    {
        if (IsRunning)
            throw new InvalidOperationException(msg);
    }

    /// <summary>
    /// Устанавливает указанный режим работы, если контекст свободен.
    /// </summary>
    /// <param name="DeviceExecutionMode">Устанавливаемый режим.</param>
    /// <param name="msg">Сообщение исключения.</param>
    /// <exception cref="InvalidOperationException">Контекст уже находится в каком-либо режиме.</exception>
    private void ThrowByDeviceExecutionMode(DeviceExecutionMode DeviceExecutionMode,
        string msg = "The device operating DeviceExecutionMode is already set. Stop the device or wait for the current operation to complete.")
    {
        if (_mode != DeviceExecutionMode.None)
            throw new InvalidOperationException(msg);
        _mode = DeviceExecutionMode;
    }

    /// <summary>
    /// Выбрасывает исключение, если контекст не находится в пошаговом режиме.
    /// </summary>
    /// <param name="msg">Сообщение исключения.</param>
    /// <exception cref="InvalidOperationException">Контекст не в пошаговом режиме.</exception>
    private void ThrowIfNotStepMode(
        string msg = "The device operating DeviceExecutionMode is not set to 'Step'.")
    {
        if (_mode != DeviceExecutionMode.Step)
            throw new InvalidOperationException(msg);
    }

    /// <summary>
    /// Сбрасывает режим контекста в <see cref="DeviceExecutionMode.None"/>.
    /// </summary>
    private void SetNoneDeviceExecutionMode() => _mode = DeviceExecutionMode.None;
}