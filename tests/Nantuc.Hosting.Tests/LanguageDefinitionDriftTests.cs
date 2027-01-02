using Nantuc.Compiler.Asm;
using Nantuc.Compiler.C;
using Nantuc.Common;

namespace Nantuc.Tests;

// ============================================================
// Гарантирует, что Regex и FrozenSet не разъезжаются.
// Именно отсутствие такого теста позволило drift'у с "new"
// прожить незамеченным.
// ============================================================
public class LanguageDefinitionDriftTests
{
    [Fact]
    public void NantucC_KeywordRegex_matches_every_keyword()
    {
        foreach (var kw in NantucCLanguageDefinition.Keywords)
            Assert.Matches(NantucCLanguageDefinition.KeywordRegex, kw);
    }

    [Fact]
    public void NantucC_KeywordRegex_does_not_match_non_keywords()
    {
        // Исторический drift-кейс: "new" был в паттерне, но не в Keywords
        Assert.DoesNotMatch(NantucCLanguageDefinition.KeywordRegex, "new");
        Assert.DoesNotMatch(NantucCLanguageDefinition.KeywordRegex, "foo");
        Assert.DoesNotMatch(NantucCLanguageDefinition.KeywordRegex, "int32");
    }

    [Fact]
    public void NantucC_DirectiveRegex_matches_every_directive()
    {
        foreach (var directive in NantucCLanguageDefinition.Directives)
            Assert.Matches(NantucCLanguageDefinition.DirectiveRegex, "#" + directive);
    }

    [Fact]
    public void NantucC_DirectiveRegex_does_not_match_unknown_or_prefix()
    {
        Assert.DoesNotMatch(NantucCLanguageDefinition.DirectiveRegex, "#included");
        Assert.DoesNotMatch(NantucCLanguageDefinition.DirectiveRegex, "#ifdefx");
        Assert.DoesNotMatch(NantucCLanguageDefinition.DirectiveRegex, "#unknown");
    }

    [Fact]
    public void Asm_MnemonicRegex_matches_every_mnemonic()
    {
        foreach (var m in NanasmLanguageDefinition.Mnemonics)
            Assert.Matches(NanasmLanguageDefinition.MnemonicRegex, m);
    }

    [Fact]
    public void Asm_RegisterRegex_matches_every_register()
    {
        foreach (var r in NanasmLanguageDefinition.Registers)
            Assert.Matches(NanasmLanguageDefinition.RegisterRegex, r);
    }

    [Fact]
    public void Asm_RegisterRegex_does_not_match_prefix()
    {
        // \b(r1|r10)\b не должен матчить "r10" как "r1"
        var match = NanasmLanguageDefinition.RegisterRegex.Match("r10");
        Assert.Equal("r10", match.Value);
    }

    [Fact]
    public void Asm_BiosStatusMap_matches_every_status()
    {
        var values = Enum.GetValues<BiosStatus>();

        Assert.Equal(values.Length, NanasmLanguageDefinition.BiosStatusMap.Count);
        foreach (var status in values)
        {
            Assert.True(NanasmLanguageDefinition.BiosStatusMap.TryGetValue(status.AsText, out var mapped));
            Assert.Equal(status, mapped);
        }

        Assert.True(NanasmLanguageDefinition.BiosStatusMap.TryGetValue("segmentationfault", out var caseInsensitive));
        Assert.Equal(BiosStatus.SegmentationFault, caseInsensitive);
    }

    [Fact]
    public void Asm_BiosStatusConstRegex_matches_every_status()
    {
        foreach (var status in NanasmLanguageDefinition.BiosStatusConstValues)
            Assert.Matches(NanasmLanguageDefinition.BiosStatusConstRegex, status);
    }

    [Fact]
    public void Asm_BiosStatusConstRegex_does_not_match_prefix()
    {
        Assert.DoesNotMatch(NanasmLanguageDefinition.BiosStatusConstRegex, "SegmentationFaultExtra");
    }
}
