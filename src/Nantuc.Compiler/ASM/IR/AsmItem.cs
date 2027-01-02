using Nantuc.Diagnostics;

namespace Nantuc.Compiler.Asm.IR;

/// <summary>
/// Элемент промежуточного представления ассемблера. Хранит участок исходного
/// кода, чтобы после IR-оптимизаций сохранить отладочную информацию.
/// </summary>
public abstract class AsmItem
{
    /// <summary>Участок исходного кода, из которого получен элемент.</summary>
    public SourceSpan SourceSpan { get; set; }
}
