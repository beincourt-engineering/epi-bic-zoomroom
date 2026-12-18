using FluentAssertions;
using Newtonsoft.Json.Linq;

namespace PepperDash.Essentials.Plugins.Zoom.Room.Tests;

/// <summary>
/// The touch panel's Zoom Room connection card (docs/panel-activation-and-resync.md): activation codes
/// are checked before they are sent and never logged in full, the card names the state the room is
/// really in, and the JSON keys stay the contract the React app reads.
/// </summary>
public class PanelPairingTests
{
    // ── Activation codes ─────────────────────────────────────────────────────

    [Theory]
    [InlineData("2135-0491-8147-3996", "2135-0491-8147-3996")]
    [InlineData("2135049181473996", "2135-0491-8147-3996")]
    [InlineData(" 2135 0491 8147 3996 ", "2135-0491-8147-3996")]
    [InlineData("21-35-04-91-81-47-39-96", "2135-0491-8147-3996")]
    public void A_16_Digit_Code_Is_Accepted_In_Any_Grouping(string typed, string sent)
    {
        PanelPairing.NormalizeActivationCode(typed).Should().Be(sent);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("2135-0491-8147-399")]      // 15 digits
    [InlineData("2135-0491-8147-39961")]    // 17 digits
    [InlineData("2135-0491-8147-399A")]     // a letter
    [InlineData("2135_0491_8147_3996")]     // other separators
    public void Anything_Else_Is_Refused(string? typed)
    {
        PanelPairing.NormalizeActivationCode(typed!).Should().BeNull();
    }

    [Fact]
    public void Logs_Show_Only_The_Last_Four_Digits()
    {
        var masked = PanelPairing.MaskActivationCode("2135-0491-8147-3996");
        masked.Should().Be("****-3996");
        masked.Should().NotContain("2135").And.NotContain("0491").And.NotContain("8147");
    }

    // ── State ────────────────────────────────────────────────────────────────

    [Fact]
    public void A_Room_With_No_Pairing_And_No_Code_Is_Not_Activated()
    {
        var f = new PairingFacts();
        PanelPairing.Pairing(f).Should().Be(PanelPairing.PairingNotActivated);
        PanelPairing.Connection(f).Should().Be(PanelPairing.ConnectionDisconnected);
        PanelPairing.Message(f).Should().Contain("not activated");
    }

    [Fact]
    public void A_Used_Configured_Code_Asks_For_A_New_One()
    {
        var f = new PairingFacts { CodeConfigured = true, CodeUsed = true };
        PanelPairing.Pairing(f).Should().Be(PanelPairing.PairingNotActivated);
        PanelPairing.Message(f).Should().Contain("already been used");
    }

    [Fact]
    public void A_Request_Out_Reads_As_Pairing()
    {
        var f = new PairingFacts { AwaitingAnswer = true, LastRequestUsedCode = true };
        PanelPairing.Pairing(f).Should().Be(PanelPairing.PairingInProgress);
        PanelPairing.Connection(f).Should().Be(PanelPairing.ConnectionConnecting);
        PanelPairing.Message(f).Should().Contain("Activating");
    }

    [Fact]
    public void A_Refused_Activation_Code_Reads_As_Refused_With_Zoom_Code()
    {
        var f = new PairingFacts { LastRequestUsedCode = true, LastResultCode = 100000401 };
        PanelPairing.Pairing(f).Should().Be(PanelPairing.PairingRefused);
        PanelPairing.Message(f).Should().Contain("100000401").And.Contain("new code");
    }

    [Fact]
    public void A_Refused_Stored_Pairing_Shows_The_Monitor_Reason()
    {
        var f = new PairingFacts { HasStoredPairing = true, ConsecutiveRefusals = 2, PairingProblem = "Zoom refused the pairing" };
        PanelPairing.Pairing(f).Should().Be(PanelPairing.PairingRefused);
        PanelPairing.Message(f).Should().Be("Zoom refused the pairing");
    }

    [Fact]
    public void No_Internet_Is_Not_A_Refusal()
    {
        var f = new PairingFacts { HasStoredPairing = true, LastResultCode = PanelPairing.NoInternetCode, ReconnectScheduled = true };
        PanelPairing.Pairing(f).Should().Be(PanelPairing.PairingNoInternet);
        PanelPairing.Connection(f).Should().Be(PanelPairing.ConnectionConnecting);
        PanelPairing.Message(f).Should().Contain("internet");
    }

    [Fact]
    public void An_Unanswered_Activation_Says_So()
    {
        var f = new PairingFacts { LastRequestUsedCode = true, LastRequestUnanswered = true };
        PanelPairing.Pairing(f).Should().Be(PanelPairing.PairingNotActivated);
        PanelPairing.Message(f).Should().Contain("did not answer");
    }

    [Fact]
    public void A_Stored_Pairing_While_Offline_Is_Still_Paired_And_Reconnecting()
    {
        var f = new PairingFacts { HasStoredPairing = true, ReconnectScheduled = true, LastResultCode = 0 };
        PanelPairing.Pairing(f).Should().Be(PanelPairing.PairingPaired);
        PanelPairing.Connection(f).Should().Be(PanelPairing.ConnectionConnecting);
        PanelPairing.Message(f).Should().Be(ConnectionMessage.Reconnecting);
    }

    [Fact]
    public void Connected_Wins_Over_Everything()
    {
        var f = new PairingFacts { IsConnected = true, ConsecutiveRefusals = 3, LastResultCode = 5002, AwaitingAnswer = true };
        PanelPairing.Pairing(f).Should().Be(PanelPairing.PairingPaired);
        PanelPairing.Connection(f).Should().Be(PanelPairing.ConnectionConnected);
        PanelPairing.Message(f).Should().Be(ConnectionMessage.Connected);
    }

    // ── JSON contract with the React app ─────────────────────────────────────

    [Fact]
    public void State_Serializes_With_The_Agreed_Keys_And_Utc_Times()
    {
        var f = new PairingFacts
        {
            HasStoredPairing = true,
            ReconnectScheduled = true,
            LastAttemptUtc = new DateTime(2026, 12, 4, 18, 30, 5, DateTimeKind.Utc),
            NextRetryUtc = new DateTime(2026, 12, 4, 18, 31, 5, DateTimeKind.Utc),
            CodeConfigured = true,
        };
        var json = JObject.FromObject(PanelPairing.ToState(f, "reconnectNow", PanelActionResult.Sent, new DateTime(2026, 12, 4, 18, 30, 4, DateTimeKind.Utc)));

        json.Properties().Select(p => p.Name).Should().BeEquivalentTo(new[]
        {
            "connection", "pairing", "message", "lastResultCode", "lastAttemptAt", "nextRetryAt",
            "codeConfigured", "codeUsed", "activationCode", "lastCodeSent",
            "lastAction", "lastActionResult", "lastActionAt",
        });
        json["connection"]!.Value<string>().Should().Be("connecting");
        json["pairing"]!.Value<string>().Should().Be("paired");
        json["lastAttemptAt"]!.Value<string>().Should().Be("2026-12-04T18:30:05Z");
        json["nextRetryAt"]!.Value<string>().Should().Be("2026-12-04T18:31:05Z");
        json["lastAction"]!.Value<string>().Should().Be("reconnectNow");
        json["lastActionResult"]!.Value<string>().Should().Be("sent");
    }

    [Fact]
    public void A_Connected_Room_Has_No_Next_Retry()
    {
        var f = new PairingFacts { IsConnected = true, NextRetryUtc = DateTime.UtcNow };
        PanelPairing.ToState(f, null!, null!, null).NextRetryAt.Should().BeNull();
    }

    [Fact]
    public void State_Carries_The_Configured_And_Last_Sent_Codes()
    {
        var f = new PairingFacts { ConfiguredCode = "1111-2222-3333-4444", LastCodeSent = "5555-6666-7777-8888" };
        var state = PanelPairing.ToState(f, null!, null!, null);
        state.ActivationCode.Should().Be("1111-2222-3333-4444");
        state.LastCodeSent.Should().Be("5555-6666-7777-8888");
    }

    [Fact]
    public void Missing_Codes_Are_Null()
    {
        var state = PanelPairing.ToState(new PairingFacts { ConfiguredCode = "" }, null!, null!, null);
        state.ActivationCode.Should().BeNull();
        state.LastCodeSent.Should().BeNull();
    }
}
