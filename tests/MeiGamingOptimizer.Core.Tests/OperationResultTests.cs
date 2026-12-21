using MeiGamingOptimizer.Core.Diagnostics;
using Xunit;

namespace MeiGamingOptimizer.Core.Tests;

public class OperationResultTests
{
    [Fact]
    public void Ok_sets_success_and_message()
    {
        var r = OperationResult.Ok("готово", verified: true);
        Assert.True(r.Success);
        Assert.True(r.Verified);
        Assert.Equal("готово", r.Message);
    }

    [Fact]
    public void Ok_defaults_to_not_verified()
    {
        // Нельзя показывать «успешно» без фактической проверки.
        var r = OperationResult.Ok();
        Assert.True(r.Success);
        Assert.False(r.Verified);
    }

    [Fact]
    public void Fail_is_not_success()
    {
        var r = OperationResult.Fail("ошибка");
        Assert.False(r.Success);
        Assert.False(r.Verified);
        Assert.Equal("ошибка", r.Message);
    }
}
