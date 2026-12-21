using MeiGamingOptimizer.Core.Diagnostics;
using Xunit;

namespace MeiGamingOptimizer.Core.Tests;

public class ValueSerializerTests
{
    [Fact]
    public void Int_round_trips()
    {
        var original = 42;
        Assert.Equal(original, ValueSerializer.Deserialize(ValueSerializer.Serialize(original)));
    }

    [Fact]
    public void Zero_int_round_trips_to_zero_not_null()
    {
        // Критично для отката: 0 — валидное значение, его нельзя путать с «не задано».
        Assert.Equal(0, ValueSerializer.Deserialize(ValueSerializer.Serialize(0)));
    }

    [Fact]
    public void Long_round_trips()
    {
        var original = 1234567890123L;
        Assert.Equal(original, ValueSerializer.Deserialize(ValueSerializer.Serialize(original)));
    }

    [Fact]
    public void ULong_round_trips()
    {
        ulong original = 18446744073709551615UL;
        Assert.Equal(original, ValueSerializer.Deserialize(ValueSerializer.Serialize(original)));
    }

    [Fact]
    public void String_round_trips()
    {
        Assert.Equal("abc", ValueSerializer.Deserialize(ValueSerializer.Serialize("abc")));
    }

    [Fact]
    public void Null_round_trips()
    {
        Assert.Null(ValueSerializer.Deserialize(ValueSerializer.Serialize(null)));
    }

    [Fact]
    public void Serialize_distinguishes_types()
    {
        Assert.Equal("i:7", ValueSerializer.Serialize(7));
        Assert.Equal("l:7", ValueSerializer.Serialize(7L));
        Assert.Equal("s:7", ValueSerializer.Serialize("7"));
    }
}
