using Nantuc.Common;
using Nantuc.Compiler.Asm.Base;
using Nantuc.Diagnostics;
using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace Nantuc.Compiler.Asm.Parser;

/// <remarks>
/// Экземпляры класса не являются потокобезопасными (not thread-safe) и хранят состояние текущего разбора.
/// Создавайте отдельный экземпляр <see cref="AssemblerParser"/> на каждый блок или поток.
/// </remarks>
public partial class AssemblerParser
{
    private sealed record PendingData(
        string? Label,
        byte[] Data,
        IReadOnlyList<DataRelocation> Relocations,
        SourceSpan Span,
        SourceSpan LabelSpan);

    private readonly List<PendingData> _pendingData = [];
    private bool _inDataSection = false;
    private string? _pendingLabel = null;
    private SourceSpan _pendingLabelSpan = default;
    private bool _allowDataSection = false;
    private string _currentLine = string.Empty;
    private string? _fileName;
    private int _baseLine = 1;
    private int _baseColumn = 1;
    private int _baseOffset;
    private SourceSpan _currentSpan = default;
    private AssemblerBase _asm = null!;

    public byte[] Assemble(
        string code,
        ulong baseAddress,
        ErrorReporter errorReporter,
        string? fileName = null,
        int startLine = 1,
        int startColumn = 1,
        int startOffset = 0)
    {
        var asm = new DirectAssembler(baseAddress, errorReporter);
        Assemble(code, asm, allowDataSection: true, fileName, startLine, startColumn, startOffset);
        return asm.Build();
    }

    public byte[] Build(string code, AssemblerBase asm)
    {
        Assemble(code, asm, allowDataSection: true);
        return asm.Build();
    }

    public void Assemble(
        string code,
        AssemblerBase asm,
        bool allowDataSection = false,
        string? fileName = null,
        int startLine = 1,
        int startColumn = 1,
        int startOffset = 0)
    {
        _asm = asm;
        _allowDataSection = allowDataSection;
        _fileName = fileName;
        _baseLine = startLine;
        _baseColumn = startColumn;
        _baseOffset = startOffset;
        _currentSpan = default;
        _pendingLabelSpan = default;
        _pendingData.Clear();
        _inDataSection = false;
        _pendingLabel = null;

        ProcessLines(code);
        FlushPendingData();
    }

    // GeneratedRegex требует partial на методе и на классе - класс уже partial.
    [GeneratedRegex(@"(\w)\s*\.\s*(\w)")]
    private static partial Regex GetRexExtensionAsm();
}
