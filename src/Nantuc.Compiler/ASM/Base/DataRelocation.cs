namespace Nantuc.Compiler.Asm.Base;

/// <summary>
/// Релокация внутри блока данных: по смещению <see cref="Offset"/>
/// должен быть записан абсолютный адрес метки <see cref="Label"/> (8 байт).
/// </summary>
public readonly record struct DataRelocation(int Offset, string Label);