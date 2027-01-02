using Nantuc.Common;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.Asm.Base;

public abstract class AssemblerBase(ulong baseAddress, ErrorReporter ErrorReporter)
{
    private SourceSpan _currentSourceSpan;

    public ErrorReporter ErrorReporter { get; } = ErrorReporter;
    public ulong BaseAddress { get; } = baseAddress;
    public int CodeSectionSize { get; protected set; } = -1;
    public int DataSectionStart { get; protected set; } = -1;
    public int DataSectionSize { get; protected set; } = -1;
    /// <summary>
    /// В код уже была добавлена инструкция <see cref="OpCode.END"/>.
    /// Используется, чтобы не дописывать завершающий END повторно.
    /// </summary>
    public bool HasEndInstruction { get; protected set; }

    /// <summary>
    /// Участок исходного кода, к которому относится текущая эмиссия.
    /// Устанавливается генератором кода/парсером ассемблера; все инструкции и
    /// данные, выпущенные до смены значения, получают этот span.
    /// </summary>
    public SourceSpan CurrentSourceSpan
    {
        get => _currentSourceSpan;
        set
        {
            _currentSourceSpan = value;
            ErrorReporter.CurrentSourceSpan = value;
        }
    }

    /// <summary>
    /// Отладочные символы собранного образа. Для DirectAssembler они
    /// накапливаются по мере эмиссии, для IRAssembler вычисляются из
    /// <c>AsmItem.SourceSpan</c> при раскладке.
    /// </summary>
    public abstract IReadOnlyList<DebugSymbol> DebugSymbols { get; }

    /// <summary>
    /// Временно устанавливает <see cref="CurrentSourceSpan"/>. Возвращённый
    /// объект восстанавливает предыдущее значение при освобождении.
    /// </summary>
    public IDisposable PushSourceSpan(SourceSpan span)
    {
        SourceSpan previous = CurrentSourceSpan;
        CurrentSourceSpan = span;
        return new SourceSpanScope(this, previous);
    }

    private sealed class SourceSpanScope(AssemblerBase assembler, SourceSpan previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            assembler.CurrentSourceSpan = previous;
        }
    }

    public abstract byte[] Build();
    public abstract void EmitInstruction(uint instruction);
    public abstract void EmitInstruction64(uint instruction, ulong data);
    public abstract void EmitInstruction64WithLabel(uint instruction, string label);
    public abstract void EmitJump(uint jmpOpcode, string label);
    public abstract void EmitJumpToAbsolute(uint jmpOpcode, ulong absoluteTarget);
    public abstract void MarkLabel(string name);
    public abstract void EmitData(string nameData, byte[] data, IReadOnlyList<DataRelocation> relocations);
    public void EmitData(string nameData, byte[] data) => EmitData(nameData, data, []);
}
