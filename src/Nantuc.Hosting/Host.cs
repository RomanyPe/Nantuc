using Nantuc.Hosting.Emulation;
using Nantuc.Hosting.Project;

namespace Nantuc.Hosting;
/// <summary>
/// Хост системы, пока что является удобным фасадом над <see cref="HostProject"/> и <see cref="Emulator"/>
/// </summary>
/// <param name="Project">Менеджер проекта</param>
/// <param name="Emulator">Менеджер эмуляции</param>
public sealed record Host(HostProject Project, Emulator Emulator) : IDisposable
{
    /// <summary>
    /// Очистка ресурсов
    /// </summary>
    public void Dispose() => Emulator.Dispose();
}