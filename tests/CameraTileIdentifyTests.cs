using FluentAssertions;
using PepperDash.Essentials.Plugins;

namespace PepperDash.Essentials.Plugins.Zoom.Room.Tests;

public class CameraTileIdentifyTests
{
    private static KeyValuePair<string, bool>[] Inputs(bool two, bool three, bool four) => new[]
    {
        new KeyValuePair<string, bool>("usbIn2", two),
        new KeyValuePair<string, bool>("usbIn3", three),
        new KeyValuePair<string, bool>("usbIn4", four)
    };

    private static (CameraTileIdentify.Step, string?) Next(KeyValuePair<string, bool>[] inputs, int unknownTiles, params string[] known)
    {
        var step = CameraTileIdentify.Next(inputs, known, unknownTiles, out var input);
        return (step, input);
    }

    [Fact]
    public void Two_Unknown_Cameras_Are_Told_Apart_By_Cycling_One()
    {
        // Nesbett 204: Witness (usbIn2) starts off, both counsel cameras are on.
        Next(Inputs(false, true, true), 2).Should().Be((CameraTileIdentify.Step.Cycle, "usbIn4"));
        Next(Inputs(false, true, true), 1, "usbIn4").Should().Be((CameraTileIdentify.Step.Assign, "usbIn3"));
        Next(Inputs(false, true, true), 0, "usbIn3", "usbIn4").Should().Be((CameraTileIdentify.Step.None, (string?)null));
    }

    [Fact]
    public void Every_Camera_On_Keeps_Zooms_Order() =>
        Next(Inputs(true, true, true), 3).Item1.Should().Be(CameraTileIdentify.Step.None);

    [Fact]
    public void Waits_Until_Every_Camera_That_Is_On_Has_Its_Tile()
    {
        Next(Inputs(false, true, true), 1).Item1.Should().Be(CameraTileIdentify.Step.None);
        Next(Inputs(false, true, true), 0).Item1.Should().Be(CameraTileIdentify.Step.None);
    }

    [Fact]
    public void Nothing_Configured_Does_Nothing() =>
        Next(Array.Empty<KeyValuePair<string, bool>>(), 2).Item1.Should().Be(CameraTileIdentify.Step.None);
}
