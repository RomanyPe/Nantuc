using Nantuc.Diagnostics;
using System.Collections.Frozen;

namespace Nantuc.Tests.Diagnostics;

public class DefaultErrorMessageProviderTests
{
    public static TheoryData<ErrorCode> AllDefinedCodes()
    {
        var data = new TheoryData<ErrorCode>();
        foreach (var code in Enum.GetValues<ErrorCode>())
            data.Add(code);
        return data;
    }

    // ── полный обход Enum.GetValues<ErrorCode>() ─────────────────────
    [Theory]
    [MemberData(nameof(AllDefinedCodes))]
    public void GetMessage_EveryDefinedCode_DoesNotThrow(ErrorCode code)
    {
        var provider = new DefaultErrorMessageProvider();
        var message = provider.GetMessage(code);
        Assert.False(string.IsNullOrEmpty(message), $"No message for {code}");
    }

    [Fact]
    public void DefaultTemplates_HasEntryForEveryDefinedCode()
    {
        foreach (var code in Enum.GetValues<ErrorCode>())
            Assert.True(DefaultErrorMessageProvider.DefaultTemplates.ContainsKey(code),
                $"Missing default template for {code}");
    }

    // ── форматирование ───────────────────────────────────────────────
    [Fact]
    public void GetMessage_NoArgs_ReturnsTemplateVerbatim()
    {
        var provider = new DefaultErrorMessageProvider();
        // No args → raw template; плейсхолдер {0} остаётся литералом.
        Assert.Equal("{0}: invalid assignment target",
            provider.GetMessage(ErrorCode.Parser_InvalidAssignment));
    }

    [Fact]
    public void GetMessage_OneArg_FormatsTemplate()
    {
        var provider = new DefaultErrorMessageProvider();
        // Один плейсхолдер {0} = имя файла.
        Assert.Equal("main.nc: invalid assignment target",
            provider.GetMessage(ErrorCode.Parser_InvalidAssignment,
                DiagnosticData.Of("main.nc")));
    }

    [Fact]
    public void GetMessage_TwoArgs_FormatsTemplate()
    {
        var provider = new DefaultErrorMessageProvider();
        // {0} = file, {1} = type name.
        Assert.Equal("main.nc: unknown type 'Foo'",
            provider.GetMessage(ErrorCode.Parser_UnknownType,
                DiagnosticData.Of("main.nc"),
                DiagnosticData.Of("Foo")));
    }

    [Fact]
    public void GetMessage_MultipleMixedArgs_FormatsInOrder()
    {
        var provider = new DefaultErrorMessageProvider();
        // {0}=file, {1}=expected, {2}=got, {3}=line, {4}=column.
        var message = provider.GetMessage(
            ErrorCode.Parser_ExpectedToken,
            DiagnosticData.Of("main.nc"),
            DiagnosticData.Of(";"),
            DiagnosticData.Of("}"),
            DiagnosticData.Of(10),
            DiagnosticData.Of(5));
        Assert.Equal("main.nc: expected ';', got '}' at 10:5", message);
    }

    [Fact]
    public void GetMessage_WithSourceSpan_PrependsLocation()
    {
        var provider = new DefaultErrorMessageProvider();
        var span = new SourceSpan("main.nc", 10, 5, 10, 11);

        Assert.Equal(
            "main.nc:10:5-11: Operator \"break\" outside loop",
            provider.GetMessage(ErrorCode.CodeGen_BreakOutsideLoop, span));
    }

    [Fact]
    public void GetMessage_WithSourceSpan_DoesNotDuplicateExistingFileLocation()
    {
        var provider = new DefaultErrorMessageProvider();
        var span = new SourceSpan("main.nc", 10, 5, 10, 6);

        var message = provider.GetMessage(
            ErrorCode.Parser_ExpectedToken,
            span,
            DiagnosticData.Of("main.nc"),
            DiagnosticData.Of(";"),
            DiagnosticData.Of("}"),
            DiagnosticData.Of(10),
            DiagnosticData.Of(5));

        Assert.Equal("main.nc: expected ';', got '}' at 10:5", message);
    }

    [Fact]
    public void GetMessage_WithEmptySourceSpan_UsesLegacyFormatting()
    {
        var provider = new DefaultErrorMessageProvider();

        Assert.Equal(
            "Not supported: x",
            provider.GetMessage(ErrorCode.NotSupported, SourceSpan.Empty, DiagnosticData.Of("x")));
    }

    // ── overrides: регресс на "замена vs мерж" ───────────────────────
    [Fact]
    public void Overrides_MergeWithDefaults_Regression()
    {
        // Раньше overrides полностью заменяли словарь, и GetMessage
        // для любого кода не из overrides падал с InvalidOperationException.
        var overrides = new Dictionary<ErrorCode, string>
        {
            [ErrorCode.Parser_UnknownType] = "custom: {0}"
        }.ToFrozenDictionary();

        var provider = new DefaultErrorMessageProvider(overrides);

        // Override с одним плейсхолдером — {0} подставляется первым аргументом.
        Assert.Equal("custom: Foo",
            provider.GetMessage(ErrorCode.Parser_UnknownType,
                DiagnosticData.Of("Foo")));

        // Код, которого нет в overrides — работает из дефолтов,
        // включая новый file-префикс.
        Assert.Equal("main.nc: invalid assignment target",
            provider.GetMessage(ErrorCode.Parser_InvalidAssignment,
                DiagnosticData.Of("main.nc")));
    }

    [Fact]
    public void Overrides_Empty_FallsBackToDefaults()
    {
        var provider = new DefaultErrorMessageProvider(FrozenDictionary<ErrorCode, string>.Empty);
        // No args → verbatim template (с литеральным {0}).
        Assert.Equal("{0}: invalid assignment target",
            provider.GetMessage(ErrorCode.Parser_InvalidAssignment));
    }

    [Fact]
    public void Overrides_Null_FallsBackToDefaults()
    {
        var provider = new DefaultErrorMessageProvider(overrides: null);
        // No args → verbatim template (с литеральным {0}).
        Assert.Equal("{0}: invalid assignment target",
            provider.GetMessage(ErrorCode.Parser_InvalidAssignment));
    }

    [Fact]
    public void Templates_ExposesMergedView()
    {
        var overrides = new Dictionary<ErrorCode, string>
        {
            [ErrorCode.Parser_UnknownType] = "custom: {0}"
        }.ToFrozenDictionary();
        var provider = new DefaultErrorMessageProvider(overrides);

        Assert.Equal("custom: {0}", provider.Templates[ErrorCode.Parser_UnknownType]);
        // В дефолтном шаблоне теперь есть file-префикс {0}.
        Assert.Equal("{0}: invalid assignment target",
            provider.Templates[ErrorCode.Parser_InvalidAssignment]);
    }

    // ── TryGetTemplate как точка расширения ──────────────────────────
    [Fact]
    public void TryGetTemplate_Override_Works()
    {
        var provider = new MarkerProvider();
        Assert.Equal("marker",
            provider.GetMessage(ErrorCode.Parser_InvalidAssignment));
        // Все прочие коды — из базового словаря.
        Assert.Equal("Not supported: x",
            provider.GetMessage(ErrorCode.NotSupported, DiagnosticData.Of("x")));
    }

    private sealed class MarkerProvider : DefaultErrorMessageProvider
    {
        protected override string? TryGetTemplate(ErrorCode code)
            => code == ErrorCode.Parser_InvalidAssignment
                ? "marker"
                : base.TryGetTemplate(code);
    }
}
