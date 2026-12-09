using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.VmApplication.Project;

namespace Nantuc.VmApplication.Emulator;

/// <summary>
/// Правила запуска устройства, Release
/// </summary>
/// <param name="StartAddress">Стартовый адрес запуска</param>
/// <param name="StepLimit">Лимит шагов</param>
/// <param name="ShowTimer">Запустить таймер</param>
/// <param name="OnLaunch">Колбэк вызывающийся при запуске устройства</param>
/// <param name="OnEnd">Колбэк вызывающийся при остановке устройства</param>
public readonly record struct LaunchOptions(ulong StartAddress = ProjectBuilder.BaseAddressProgram,
                             long? StepLimit = null,
                             bool ShowTimer = false)
{ 
    /// <summary>
    /// Дефолтные настройки
    /// </summary>
    public static LaunchOptions Default { get; } = new(ProjectBuilder.BaseAddressProgram, null, false);
}

/// <summary>
/// Правила запуска устройства, Debug
/// </summary>
/// <param name="StartAddress">Стартовый адрес</param>
/// <param name="DelayMs">Задержка между итерациями, измеряется в миллисекундах</param>
/// <param name="StepLimit">Лимит шагов</param>
/// <param name="OnLaunch">Колбэк вызывающийся при запуске устройства</param>
/// <param name="OnStep">Колбэк вызывающйся на каждой итерации устройства</param>
/// <param name="OnEnd">Колбэк вызывающийся при остановке устройства</param>
public readonly record struct LaunchOptionsDebug(ulong StartAddress = ProjectBuilder.BaseAddressProgram,
                             int DelayMs = 0,
                             long StepLimit = long.MaxValue,
                             Action<ProcessorSnapshot>? OnStep = null)
{ 
    /// <summary>
    /// Дефолтные настройки
    /// </summary>
    public static LaunchOptionsDebug Default { get; } = new(ProjectBuilder.BaseAddressProgram, 0, long.MaxValue, null);
}