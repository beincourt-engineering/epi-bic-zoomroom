using System.Text.RegularExpressions;
using FluentAssertions;

namespace PepperDash.Essentials.Plugins.Zoom.Room.Tests;

/// <summary>
/// The reconnect loop is one self-perpetuating timer: ScheduleReconnect does nothing while the timer
/// is set. So every way the loop can stop must clear the timer, or the next real drop starts no
/// reconnect at all and the room stays offline until the program restarts. The case that used to
/// miss it: the health probe finds the link alive and marks the room connected, the loop's pending
/// attempt then sees it connected and returns, and the timer was left set. ZrcSdkController needs
/// Crestron and the native SDK, so these read the source.
/// </summary>
public class ReconnectLoopSourceTests
{
    private static readonly string Source =
        File.ReadAllText(Path.Combine(AssemblyFixture.SourceDirectory, "Controller", "ZrcSdkController.cs"));

    private static string Method(string signature)
    {
        var start = Source.IndexOf(signature, StringComparison.Ordinal);
        start.Should().BeGreaterThan(-1, $"{signature} exists");
        // The method body runs to the next member at the class's indentation.
        var end = Regex.Match(Source.Substring(start + signature.Length), @"\r?\n        (private|public|internal|protected) ").Index;
        return Source.Substring(start, signature.Length + end);
    }

    [Fact]
    public void An_Attempt_That_Finds_The_Room_Connected_Ends_The_Loop()
    {
        var body = Method("private void RunReconnectAttempt()");

        body.Should().NotContain("_isConnected || _reconnectTimer == null) return;",
            "returning there left the timer set, so later reconnects were no-ops");
        Regex.IsMatch(body, @"if \(_isConnected\)\s*\{[^}]*EndLoopLocked\(\);\s*return;", RegexOptions.Singleline)
            .Should().BeTrue("a room already back online ends the loop and clears its timer");
    }

    [Fact]
    public void Ending_The_Loop_Clears_Its_Timer_And_Starts_The_Count_Over()
    {
        var body = Method("private void EndLoopLocked()");

        body.Should().Contain("_reconnectTimer?.Dispose();");
        body.Should().Contain("_reconnectTimer = null;");
        body.Should().Contain("_reconnectAttempt = 0;");
    }

    [Fact]
    public void Cancelling_The_Loop_Uses_The_Same_Ending()
    {
        Method("private void CancelReconnect()").Should().Contain("EndLoopLocked();");
    }

    [Fact]
    public void A_Probe_That_Finds_The_Link_Alive_Stops_The_Loop_Like_A_Connected_Event()
    {
        var body = Method("public void RunHealthCheck(string reason)");
        var recovered = Regex.Match(body, @"if \(!_isConnected\)\s*\{(?<block>.*?)SafeRaise\(\(\) => HealthStateChanged\?\.Invoke\(this, true\)\);",
            RegexOptions.Singleline);

        recovered.Success.Should().BeTrue("the probe's recovery path marks the room online");
        recovered.Groups["block"].Value.Should().Contain("CancelReconnect();");
        recovered.Groups["block"].Value.Should().Contain("_policy.Connected();");
    }

    [Fact]
    public void Repeated_Failures_Of_The_Stored_Pairing_Fall_Back_To_The_Configured_Code()
    {
        // "Failed to connect to room" (100) is not a refusal, so it used to retry the stored pairing
        // forever and never try a new configured code.
        Source.Should().Contain("private const int StoredPairingConnectFailedCode = 100;");
        Regex.IsMatch(Source,
                @"_lastPairUsedStoredCredentials && e\.ErrorCode == StoredPairingConnectFailedCode\s*&& _policy\.RecordStoredPairingFailure\(\)\s*&& ScheduleConfiguredCodeFallback\(",
                RegexOptions.Singleline)
            .Should().BeTrue("only answers to the stored pairing count, and only the third in a row tries the code");
    }

    [Fact]
    public void The_Code_Fallback_Is_Tried_Once_And_Never_With_A_Code_That_Already_Paired()
    {
        var body = Method("private bool ScheduleConfiguredCodeFallback(");

        body.Should().Contain("string.IsNullOrEmpty(_activationCode) || ConfiguredCodeAlreadyPaired() || _storedPairingFallbackUsed");
        body.Should().Contain("_storedPairingFallbackUsed = true;");
        body.Should().Contain("RepairWithConfiguredCode()", "re-pairing keeps the stored pairing if the code is turned down");
        body.Should().NotContain("UnpairRoom", "the stored pairing must survive a failed code");
    }

    [Fact]
    public void A_Refusal_Still_Uses_The_Same_Code_Fallback()
    {
        Method("private void OnStoredPairingRefused(int errorCode)")
            .Should().Contain("ScheduleConfiguredCodeFallback(errorCode,");
    }
}
