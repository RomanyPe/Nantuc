using Nantuc.Diagnostics;
using System.Collections.Frozen;

namespace Nantuc.Tests.Diagnostics;

public class ThrowCompilerTests
{
    // ── Throw ────────────────────────────────────────────────────────
    [Fact]
    public void Throw_RaisesCodeExceptionWithCodeAndMessage()
    {
        var thrower = new ErrorReporter(null);
        var ex = Assert.Throws<CodeException>(
            () => thrower.Throw(ErrorCode.Parser_UnknownType, DiagnosticData.Of("main.nc"), DiagnosticData.Of("Foo")));

        Assert.Equal(ErrorCode.Parser_UnknownType, ex.ErrorCode);
        Assert.Equal("main.nc: unknown type 'Foo'", ex.Message);
    }

    [Fact]
    public void Throw_NoArgs_UsesTemplateVerbatim()
    {
        var thrower = new ErrorReporter(null);
        var ex = Assert.Throws<CodeException>(
            () => thrower.Throw(ErrorCode.Parser_InvalidAssignment, DiagnosticData.Of("main.nc")));
        Assert.Equal("main.nc: invalid assignment target", ex.Message);
    }

    [Fact]
    public void Throw_UsesCurrentSourceSpanInMessageAndException()
    {
        var span = new SourceSpan("main.nc", 3, 5, 3, 11);
        var thrower = new ErrorReporter(null) { CurrentSourceSpan = span };

        var ex = Assert.Throws<CodeException>(
            () => thrower.Throw(ErrorCode.CodeGen_BreakOutsideLoop));

        Assert.Equal(span, ex.SourceSpan);
        Assert.Equal("main.nc:3:5-11: Operator \"break\" outside loop", ex.Message);
    }

    [Fact]
    public void Throw_ExplicitSourceSpan_IsPassedToProvider()
    {
        var span = new SourceSpan("main.nc", 2, 1, 2, 4);
        var thrower = new ErrorReporter(null);

        var ex = Assert.Throws<CodeException>(
            () => thrower.Throw(ErrorCode.NotSupported, span, DiagnosticData.Of("x")));

        Assert.Equal(span, ex.SourceSpan);
        Assert.Equal("main.nc:2:1-4: Not supported: x", ex.Message);
    }

    // ── Throw<T> ─────────────────────────────────────────────────────
    [Fact]
    public void ThrowGeneric_UsableInExpression()
    {
        var thrower = new ErrorReporter(null);
        string? value = null;

        var ex = Assert.Throws<CodeException>(() => PassThrough(thrower, value));

        Assert.Equal(ErrorCode.NotSupported, ex.ErrorCode);
        Assert.StartsWith("Not supported:", ex.Message);
    }

    private static string PassThrough(ErrorReporter thrower, string? value)
        => value ?? thrower.Throw<string>(ErrorCode.NotSupported, DiagnosticData.Of("missing"));

    [Fact]
    public void ThrowGeneric_NonNull_ReturnsValue()
    {
        var thrower = new ErrorReporter(null);
        Assert.Equal("ok", PassThrough(thrower, "ok"));
    }

    // ── конструктор ──────────────────────────────────────────────────
    [Fact]
    public void Constructor_Null_UsesDefaultProvider()
    {
        var thrower = new ErrorReporter(provider: null);
        Assert.Same(IErrorMessageProvider.Default, thrower.ErrorMessageProvider);
    }

    [Fact]
    public void Constructor_Custom_StoresProvider()
    {
        var custom = new DefaultErrorMessageProvider();
        var thrower = new ErrorReporter(custom);
        Assert.Same(custom, thrower.ErrorMessageProvider);
    }

    // ── изоляция провайдеров ────────────────────────────────────────
    [Fact]
    public void TwoThrowCompilers_DifferentProviders_DoNotInterfere()
    {
        var custom = new DefaultErrorMessageProvider(new Dictionary<ErrorCode, string>
        {
            [ErrorCode.NotSupported] = "custom: {0}"
        }.ToFrozenDictionary());

        var a = new ErrorReporter(provider: null);
        var b = new ErrorReporter(custom);

        var exA = Assert.Throws<CodeException>(
            () => a.Throw(ErrorCode.NotSupported, DiagnosticData.Of("X")));
        var exB = Assert.Throws<CodeException>(
            () => b.Throw(ErrorCode.NotSupported, DiagnosticData.Of("X")));

        Assert.StartsWith("Not supported", exA.Message);
        Assert.StartsWith("custom:", exB.Message);
    }
}

