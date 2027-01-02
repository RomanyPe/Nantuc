using Nantuc.Common;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.AST;

/// <summary>
/// Операнд inline asm:
/// <list type="bullet">
/// <item><description><c>reg = value</c> - входной bridge (<see cref="Value"/> != null);</description></item>
/// <item><description><c>variable = reg</c> - выходной bridge (<see cref="OutputVariable"/> != null);</description></item>
/// <item><description><c>reg</c> - bare-lock (оба поля null).</description></item>
/// </list>
/// </summary>
public sealed class InlineAsmOperand(RegType register, ASTNode? value = null)
{
    public RegType Register { get; set; } = register;
    /// <summary>Входное выражение для <c>reg = value</c>.</summary>
    public ASTNode? Value { get; set; } = value;
    /// <summary>Имя C-переменной для выходного bridge <c>variable = reg</c>.</summary>
    public string? OutputVariable { get; set; }

    public bool IsInput => Value is not null;
    public bool IsOutput => OutputVariable is not null;
    public bool IsLock => Value is null && OutputVariable is null;

    /// <summary>Участок исходного кода операнда inline asm.</summary>
    public SourceSpan SourceSpan { get; set; }

    public static InlineAsmOperand Output(string variableName, RegType register)
        => new(register) { OutputVariable = variableName };
}
