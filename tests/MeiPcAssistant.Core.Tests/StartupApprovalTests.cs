using MeiPcAssistant.Core.Autostart;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class StartupApprovalTests
{
    [Fact]
    public void Missing_or_empty_approval_record_means_enabled()
    {
        Assert.True(StartupApproval.IsEnabled(null));
        Assert.True(StartupApproval.IsEnabled(Array.Empty<byte>()));
    }

    [Theory]
    [InlineData(0x02, true)]
    [InlineData(0x03, false)]
    [InlineData(0x06, true)]
    [InlineData(0x07, false)]
    public void First_byte_state_is_interpreted_as_even_enabled_odd_disabled(byte state, bool expected)
    {
        var record = new byte[StartupApproval.RecordLength];
        record[0] = state;

        Assert.Equal(expected, StartupApproval.IsEnabled(record));
    }

    [Fact]
    public void Disabling_creates_disabled_record_and_enabling_is_reversible()
    {
        var disabled = StartupApproval.CreateRecord(null, enabled: false);
        Assert.Equal(StartupApproval.RecordLength, disabled.Length);
        Assert.Equal(StartupApproval.DisabledState, disabled[0]);
        Assert.False(StartupApproval.IsEnabled(disabled));

        var enabled = StartupApproval.CreateRecord(disabled, enabled: true);
        Assert.Equal(StartupApproval.EnabledState, enabled[0]);
        Assert.True(StartupApproval.IsEnabled(enabled));
    }

    [Fact]
    public void Existing_timestamp_bytes_are_preserved_when_state_changes()
    {
        var existing = new byte[] { 0x03, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };

        var enabled = StartupApproval.CreateRecord(existing, enabled: true);

        Assert.Equal(0x02, enabled[0]);
        Assert.Equal(existing[1..], enabled[1..]);
    }

    [Fact]
    public void Wrong_length_record_is_replaced_with_safe_twelve_byte_record()
    {
        var record = StartupApproval.CreateRecord(new byte[] { 0x03, 0x01 }, enabled: false);

        Assert.Equal(StartupApproval.RecordLength, record.Length);
        Assert.Equal(StartupApproval.DisabledState, record[0]);
        Assert.All(record[1..], b => Assert.Equal(0, b));
    }
}
