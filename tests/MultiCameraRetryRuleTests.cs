using System;
using System.IO;
using FluentAssertions;

namespace PepperDash.Essentials.Plugins.Zoom.Room.Tests;

/// <summary>
/// Swapping one multi-camera camera for another (src/Controller/MultiCameraRetryRule.cs). Alaska Nesbett 204,
/// 2026-12-23: Counsel 2 was deselected, Witness was selected 2 ms later while Zoom still counted Counsel 2,
/// Zoom refused it (137) and nothing tried again, leaving two cameras in the meeting.
/// </summary>
public class MultiCameraRetryRuleTests
{
    [Fact]
    public void A_Camera_Refused_At_The_Limit_Is_Tried_Again_Long_Enough_For_Zoom_To_Free_The_Place()
    {
        MultiCameraRetryRule.ShouldRetry(137, retriesDone: 0).Should().BeTrue();
        (MultiCameraRetryRule.MaxRetries * MultiCameraRetryRule.RetryDelayMs).Should().BeGreaterThanOrEqualTo(5000);
    }

    [Fact]
    public void A_Room_That_Really_Has_Too_Many_Cameras_On_Stops_Trying()
    {
        MultiCameraRetryRule.ShouldRetry(137, MultiCameraRetryRule.MaxRetries).Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(136)]
    [InlineData(138)]
    public void Any_Other_Answer_Is_Not_Retried(int code)
    {
        MultiCameraRetryRule.ShouldRetry(code, 0).Should().BeFalse();
    }

    [Fact]
    public void A_Refusal_At_The_Limit_Never_Counts_Toward_The_Health_Check()
    {
        MultiCameraRetryRule.CountsAsConnectionFailure(137).Should().BeFalse();
        MultiCameraRetryRule.CountsAsConnectionFailure(1).Should().BeTrue();
        Source("Controller", "ZrcSdkController.cs").Should().Contain("RcMultiCamera(_sdk.SelectMultipleCamera(deviceId, selected))");
    }

    [Fact]
    public void The_Plugin_Retries_And_Starts_Counting_Again_When_A_Camera_Is_Switched()
    {
        var source = Source("ZoomRoom.MultiCamera.cs");
        source.Should().Contain("MultiCameraRetryRule.ShouldRetry(code, _multiCameraRetries)");
        source.Should().Contain("ScheduleMultiCameraApply(MultiCameraRetryRule.RetryDelayMs);");

        var set = source.Substring(source.IndexOf("public bool SetCameraInputInMultiCamera", StringComparison.Ordinal));
        set.Substring(0, set.IndexOf("private void ScheduleMultiCameraApply", StringComparison.Ordinal)).Should().Contain("_multiCameraRetries = 0;");
    }

    private static string Source(params string[] parts) =>
        File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "src", Path.Combine(parts))));
}
