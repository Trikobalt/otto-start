using OttoStart.Interop;

namespace OttoStart.Tests.Interop;

/// <summary>
/// The tag on Otto Start's injected input. Nothing here sends input: the real Windows Start menu button is never
/// invoked by a test (the panel takes an <c>IWindowsStartMenu</c>).
/// </summary>
public class InjectedInputTests
{
    [Fact]
    public void OurTag_IsRecognised_AndOnlyOurTag()
    {
        Assert.True(InjectedInput.IsOurs(InjectedInput.Tag));
        Assert.False(InjectedInput.IsOurs(0));
        Assert.False(InjectedInput.IsOurs(InjectedInput.Tag + 1));
        Assert.NotEqual((nuint)0, InjectedInput.Tag);
    }
}
