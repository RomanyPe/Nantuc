namespace Nantuc.VmApplication.Emulator;

public enum DeviceExecutionMode
{
	/// <summary>
	/// Пошаговый режим выполнения.
	/// </summary>
	Step,

	/// <summary>
	/// Непрерывный режим выполнения.
	/// </summary>
	Continuous,

	/// <summary>
	/// Непрерывный режим выполнения (Debug).
	/// </summary>
	ContinuousDebug,

	/// <summary>
	/// Режим не установлен (устройство свободно).
	/// </summary>
	None
}
