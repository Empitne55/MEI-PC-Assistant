using MeiGamingOptimizer.Core.Diagnostics;
using Xunit;

namespace MeiGamingOptimizer.Core.Tests;

public class ValueSerializerCorruptionTests
{
    [Fact]
    public void Deserialize_corrupt_string_throws()
    {
        Assert.Throws<FormatException>(() => ValueSerializer.Deserialize("hello"));
    }

    [Fact]
    public void Deserialize_unknown_prefix_throws()
    {
        Assert.Throws<FormatException>(() => ValueSerializer.Deserialize("x:1"));
    }

    [Fact]
    public void Deserialize_bad_int_throws()
    {
        Assert.Throws<FormatException>(() => ValueSerializer.Deserialize("i:notanumber"));
    }

    [Fact]
    public void Deserialize_bad_ulong_throws()
    {
        Assert.Throws<FormatException>(() => ValueSerializer.Deserialize("ul:abc"));
    }

    [Fact]
    public void Serialize_unsupported_type_throws()
    {
        Assert.Throws<ArgumentException>(() => ValueSerializer.Serialize(3.14d));
    }
}
