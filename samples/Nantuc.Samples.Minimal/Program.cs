using Nantuc.Common;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Emulator;
using Nantuc.VmApplication.Extensions.Emulator.IO;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Extensions.StdLibraries;

const string source =
	"""
	#include "print.nc"

	void main() 
	{ 
		print("Hello world. Привет мир"); 
	}
	""";

using var host = VmHostFactory.CreateDefault();

host.Project.SaveFileProject("main.nc", source);
host.Project.SaveFileInclude("io.nanasm", Libraries.io_nanasm);
host.Project.SaveFileInclude("print.nc", Libraries.print_nc);

// 1) Регистрация VM - через TryRegisterDevice, IdState вместо int < 0
var vmState = host.Emulator.TryRegisterDevice(
	DeviceSpec.Create(RamSize.MB16, name: "ConsoleVM"),
	sector: 0,
	out int vmId);
if (vmState != IdState.Valid) { Console.Error.WriteLine($"register vm: {vmState}"); return; }

// 2) Регистрация UART - тоже через TryRegisterDevice
var uartState = host.Emulator.TryRegisterDevice(
	new QueuedIOStream(Console.Out, PortCharEncoding.Utf16),
	name: "console",
	sector: 1,
	out _);
if (uartState != IdState.Valid) { Console.Error.WriteLine($"register uart: {uartState}"); return; }

// 3) DeviceContext - через TryGetDeviceContext (без !)
if (!host.Emulator.TryGetDeviceContext(vmId, out var vm)) { Console.Error.WriteLine("no ctx"); return; }

// 4) Компиляция
var compilation = host.Project.CompileToIR(baseAddress: 0, optimize: true).Build();
if (!compilation.Success)
{
	foreach (var e in compilation.Errors!) Console.Error.WriteLine(e.Message);
	return;
}

// 5) Загрузка - через TryFastLoadProgram
if (!vm.TryLoadProgram(compilation.Program!, loadAddress: 0, out var error))
{
	Console.Error.WriteLine(error);
	return;
}

// 6) Запуск - Run возвращает ProcessorResult, статус можно проверить
ProcessorResult fault = vm.Run();
if (fault.Fault.Status != BiosStatus.EndProgram)
	Console.Error.WriteLine($"VM fault: {fault.Fault.Status} at IP=0x{fault.Fault.InstructionPointer:X}");