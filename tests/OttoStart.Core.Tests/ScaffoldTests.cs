using System.Reflection;

namespace OttoStart.Core.Tests;

public class ScaffoldTests
{
    [Fact]
    public void CoreAssemblyIsReferenced()
    {
        var core = Assembly.Load("OttoStart.Core");

        Assert.Equal("OttoStart.Core", core.GetName().Name);
    }
}
