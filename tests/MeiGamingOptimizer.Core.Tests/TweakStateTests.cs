using MeiGamingOptimizer.Core.Models;
using Xunit;

namespace MeiGamingOptimizer.Core.Tests;

public class TweakStateTests
{
    [Fact]
    public void New_state_is_not_applied_by_default()
    {
        var s = new TweakState();
        Assert.False(s.AppliedByMe);
        Assert.False(s.IsRecommended);
        Assert.False(s.RequiresElevationUnmet);
    }

    [Fact]
    public void Definition_defaults_are_safe()
    {
        var d = new TweakDefinition();
        Assert.Equal("HKCU", d.RegistryRoot);
        Assert.Equal("DWord", d.ValueKind);
        Assert.False(d.RequiresElevation);
    }
}
