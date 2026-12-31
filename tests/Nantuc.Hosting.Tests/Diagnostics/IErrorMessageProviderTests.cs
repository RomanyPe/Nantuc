using Nantuc.Diagnostics;

namespace Nantuc.Tests.Diagnostics;

public class IErrorMessageProviderTests
{
    [Fact]
    public void Default_IsSingleton()
    {
        Assert.Same(IErrorMessageProvider.Default, IErrorMessageProvider.Default);
    }

    [Fact]
    public void Default_IsDefaultErrorMessageProvider()
    {
        Assert.IsType<DefaultErrorMessageProvider>(IErrorMessageProvider.Default);
    }

    [Fact]
    public void Default_ProducesMessageForKnownCode()
    {
        Assert.Equal("main.nc: invalid assignment target",
            IErrorMessageProvider.Default.GetMessage(ErrorCode.Parser_InvalidAssignment, DiagnosticData.Of("main.nc")));
    }
}


