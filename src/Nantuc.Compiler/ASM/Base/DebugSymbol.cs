using Nantuc.Diagnostics;

namespace Nantuc.Compiler.Asm.Base;

/// <summary>
/// Отладочный символ собранного кода: диапазон байт в образе и участок
/// исходного кода, из которого этот диапазон был сгенерирован.
/// </summary>
/// <param name="Offset">Смещение от начала образа (в байтах).</param>
/// <param name="Length">Длина диапазона в байтах.</param>
/// <param name="SourceSpan">Участок исходного кода.</param>
public readonly record struct DebugSymbol(int Offset, int Length, SourceSpan SourceSpan)
{
    /// <summary>Конечное смещение (исключительное).</summary>
    public int EndOffset => Offset + Length;
}
