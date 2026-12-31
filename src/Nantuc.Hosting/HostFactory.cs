using Nantuc.Common;
using Nantuc.Diagnostics;
using Nantuc.Hosting.Default;
using Nantuc.Hosting.Emulation;
using Nantuc.Hosting.Project;

namespace Nantuc.Hosting;

public static class HostFactory
{
    /// <summary>
    /// Создает хоста с дефолтными объектами
    /// </summary>
    /// <param name="projectConfig"> Своя файловая конфигурация </param>
    /// <param name="fileService"> Свой файловый сервис </param>
    /// <param name="portBusSize"> Размер шины портов </param>
    /// <param name="optimizator">Готовые правила оптимизаций компиляции</param>
    /// <param name="portsPerDevice">Размер сектора на устройство</param>
    /// <param name="provider">Политика исключений компилятора</param>
    /// <returns>Объект <see cref="Host"/></returns>
    public static Host CreateDefault(
        IProjectFilesConfig? projectConfig = null,
        IFileService? fileService = null,
        CompilerOptimizer? optimizator = null,
        IErrorMessageProvider? provider = null,
        PortSize? portBusSize = null,
        DevicePortSize? portsPerDevice = null)
    {
        var projectBuilder = new HostProjectBuilder()
            .WithPaths(projectConfig ?? IProjectFilesConfig.Default)
            .WithFileService(fileService ?? new RamFileService())
            .WithOptimizator(optimizator)
            .WithThrowProvider(provider);
        var project = projectBuilder.Build();

        var emulatorBuilder = new EmulatorBuilder()
            .WithPortBusSize(portBusSize ?? PortSize.KB64)
            .WithPortsPerDevice(portsPerDevice ?? DevicePortSize.B16);
        var emulator = emulatorBuilder.Build();

        return new Host(project, emulator);
    }
}
