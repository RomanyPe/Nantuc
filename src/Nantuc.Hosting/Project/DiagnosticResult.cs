using Nantuc.Diagnostics;

namespace Nantuc.Hosting.Project;

public readonly record struct DiagnosticResult(string Message, ErrorCode ErrorCode, SourceSpan SourceSpan = default)
{
    public override string ToString()
        => SourceSpan.HasValue
            && !Message.Contains(SourceSpan.ToString(), StringComparison.Ordinal)
            ? $"[{(int)ErrorCode}] {Message} ({SourceSpan})"
            : $"[{(int)ErrorCode}] {Message}";
}
