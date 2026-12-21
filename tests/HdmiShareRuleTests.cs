using FluentAssertions;

namespace PepperDash.Essentials.Plugins.Zoom.Room.Tests;

/// <summary>
/// Sharing the Zoom Room's HDMI content input (src/Controller/HdmiShareRule.cs). JSC 2026-12-21: starting
/// annotation from View All re-routed the content input twice, each re-route asked for the share again
/// while it was on, the Zoom Room refused both, and the two refusals set off a health check.
/// </summary>
public class HdmiShareRuleTests
{
    [Fact]
    public void A_Share_The_Plugin_Started_And_Is_Still_On_Is_Not_Started_Again()
    {
        HdmiShareRule.SkipStart(isSharingHdmi: true, weRequestedHdmiSharing: true).Should().BeTrue();
    }

    [Fact]
    public void A_Share_That_Is_Off_Is_Started()
    {
        HdmiShareRule.SkipStart(isSharingHdmi: false, weRequestedHdmiSharing: true).Should().BeFalse();
        HdmiShareRule.SkipStart(isSharingHdmi: false, weRequestedHdmiSharing: false).Should().BeFalse();
    }

    [Fact]
    public void A_Share_The_Zoom_Room_Started_On_Its_Own_Is_Started_Through_The_Plugin()
    {
        // The Zoom Room can auto-share the input when it senses a signal; the plugin stops that share, so a
        // real start request must still go through.
        HdmiShareRule.SkipStart(isSharingHdmi: true, weRequestedHdmiSharing: false).Should().BeFalse();
    }

    [Fact]
    public void A_Refused_Share_Never_Counts_Toward_The_Health_Check()
    {
        HdmiShareRule.RefusalCountsAsConnectionFailure.Should().BeFalse();
    }
}
