using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The button of the autopilot in the original cockpit, from the client's own start.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextClassicAutopilotTests
{
    internal sealed class Pilot : IEnbAutopilot
    {
        public readonly List<string> Did = [];
        public bool IsAllowed { get; set; }
        public bool IsOn { get; set; }
        public bool CanStart { get; set; }
        public bool Start() { Did.Add("start"); return IsOn = CanStart; }
        public void Stop() { Did.Add("stop"); IsOn = false; }
        public bool WarpPressed() { Did.Add("warp"); return false; }
        public bool StopPressed() => false;
        public void ServerSaid(int kind, ReadOnlySpan<byte> text) { }
    }

    internal sealed class Meter : IEnbOwnMeter
    {
        public int Toggled;
        public bool HasButton { get; set; }
        public bool IsShown { get; set; }
        public void Toggle() => (Toggled, IsShown) = (Toggled + 1, !IsShown);
    }

    internal static void InSpace(Action<EnbInstalledInterfaceRig, EnbSClient, EnbCockpitWindow, Pilot> body, int width = 1024, int height = 768) => EnbSClientSequenceTests.With(rig =>
    {
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        try
        {
            client.IsLoading = false;
            client.SetMode(0);
            var pilot = new Pilot();
            client.OwnPilot = pilot;
            EnbSClientSequenceTests.Run(client, rig, 5);
            body(rig, client, (EnbCockpitWindow)client.MainView1354!.Interface1D0!, pilot);
        }
        finally
        {
            (client.OwnPilot, client.OwnMeter) = (null, null);
            EnbSClientSequenceTests.End(client);
        }
    }, width, height);

    private static bool Under(EnbSClient client, EnbGadget button, Vector2 at)
    {
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer((at.X + 320f) / 640f, (240f - at.Y) / 480f);
        var gadgets = ((IEnbInterfaceClient)client).Gadgets1278!;
        EnbGadget.RunInput(gadgets);
        return gadgets.UnderMouse3C.Count > 0 && gadgets.UnderMouse3C[0] == button;     // before all others
    }

    // The press (1) or the release (4) as an event of the input, with nothing left of the one before.
    private static void Do(EnbSClient client, Vector2 at, uint events)
    {
        var e = new EnbInputEvent { Key = 1, Flags = (ushort)(events == 4 ? 0x1000 : 0), X = (at.X + 320f) / 640f, Y = (240f - at.Y) / 480f };
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(e.X, e.Y);
        EnbInputHandlers.PutEvent(ref e);
        EnbGadget.EventFlags = 0;
        EnbGadget.RunInput(((IEnbInterfaceClient)client).Gadgets1278!);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItIsThereWhileTheOptionAllowsItAndDoesWhatTodaysDoes() => InSpace((rig, client, cockpit, pilot) =>
    {
        var button = cockpit.NextAutopilot!;
        var (middle, half) = button.Place;
        string Tip() => Encoding.Latin1.GetString(EnbGadget.TextOf(button.GetTooltip()));
        Assert.True(button.Object30!.IsHidden());
        Assert.False(Under(client, button, middle));
        pilot.IsAllowed = true;
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.False(button.Object30.IsHidden());
        Assert.True(Under(client, button, middle));
        Assert.False(Under(client, button, middle + new Vector2(half.X * 0.9f, half.Y * 0.9f)));    // it is round

        // Where the earlier client's is (EnbCockpitUi.UpdateAutopilot): on the circle through the button of the banks, left of the dial.
        cockpit.ShortcutsDC!.BarsAC[0].Toggle40.GetBox(out var bank);
        var dial = cockpit.WarpB4!.Object30!.GetBoundingBox().Center;
        float radius = Vector2.Distance(new(bank.Center.X, bank.Center.Y), new(dial.X, dial.Y));
        Assert.Equal(radius, Vector2.Distance(middle, new(dial.X, dial.Y)), 0.01f);
        Assert.Equal((bank.Center.Y - dial.Y) * 0.4f, middle.Y - dial.Y, 0.01f);
        Assert.True(middle.X < dial.X);
        Assert.Equal(bank.Extent.X * 0.45f, half.X, 0.01f);
        button.GetBox(out var box);
        Assert.Equal(middle.X, box.Center.X, 0.01f);
        Assert.Equal(middle.Y, box.Center.Y, 0.01f);

        // Nothing to fly: a press does nothing.
        Assert.Equal("Turn on autopilot.", Tip());
        Do(client, middle, 1);
        Do(client, middle, 4);
        Assert.Empty(pilot.Did);
        // On when it is let go on the button, not beside it.
        pilot.CanStart = true;
        EnbSClientSequenceTests.Run(client, rig, 1);
        Do(client, middle, 1);
        Assert.Empty(pilot.Did);
        Do(client, middle + new Vector2(100f, 0f), 4);
        Assert.Empty(pilot.Did);
        Do(client, middle, 1);
        Do(client, middle, 4);
        Assert.Equal(["start"], pilot.Did);
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.Equal("Turn off autopilot.", Tip());
        // Off at once.
        Do(client, middle, 1);
        Assert.Equal(["start", "stop"], pilot.Did);
        Do(client, middle, 4);
        Assert.Equal(2, pilot.Did.Count);

        // The option goes while it is held.
        EnbSClientSequenceTests.Run(client, rig, 1);
        Do(client, middle, 1);
        Assert.Same(button, EnbGadget.StickyLeft);
        pilot.IsAllowed = false;
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.Null(EnbGadget.StickyLeft);
        Assert.True(button.Object30.IsHidden());
        Do(client, middle, 4);
        Assert.Equal(2, pilot.Did.Count);
        // Behind the Modern UI, which has a button of its own.
        pilot.IsAllowed = true;
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.False(button.Object30.IsHidden());
        cockpit.SetUnseen(true);
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.True(button.Object30.IsHidden());
        cockpit.SetUnseen(false);
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.False(button.Object30.IsHidden());
        client.OwnPilot = null;
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.True(button.Object30.IsHidden());
    });

    /// <summary>The button of the damage meter, the mirror of it on the other side of the dial.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMeterHasItsButtonRightOfTheDial() => InSpace((rig, client, cockpit, pilot) =>
    {
        var button = cockpit.NextMeter!;
        var (middle, half) = button.Place;
        var meter = new Meter();
        string Tip() => Encoding.Latin1.GetString(EnbGadget.TextOf(button.GetTooltip()));
        Assert.True(button.Object30!.IsHidden());
        client.OwnMeter = meter;
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.True(button.Object30.IsHidden());
        Do(client, middle, 1);
        Do(client, middle, 4);
        Assert.Equal(0, meter.Toggled);
        meter.HasButton = true;
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.False(button.Object30.IsHidden());
        Assert.True(cockpit.NextAutopilot!.Object30!.IsHidden());          // each by its own option
        Assert.True(Under(client, button, middle));
        var dial = cockpit.WarpB4!.Object30!.GetBoundingBox().Center;
        var (left, same) = cockpit.NextAutopilot.Place;
        Assert.Equal(dial.X - left.X, middle.X - dial.X, 0.01f);
        Assert.Equal((left.Y, same.X), (middle.Y, half.X));
        Assert.Equal("Show damage meter.", Tip());
        // On and off when it is let go on the button.
        Do(client, middle, 1);
        Assert.Equal(0, meter.Toggled);
        Do(client, middle + new Vector2(100f, 0f), 4);
        Assert.Equal(0, meter.Toggled);
        Do(client, middle, 1);
        Do(client, middle, 4);
        Assert.Equal((1, true), (meter.Toggled, meter.IsShown));
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.Equal("Hide damage meter.", Tip());
        Assert.NotEqual(0, button.Flags5C & 1);
        Do(client, middle, 1);
        Assert.Equal(1, meter.Toggled);
        Do(client, middle, 4);
        Assert.Equal((2, false), (meter.Toggled, meter.IsShown));
        cockpit.SetUnseen(true);
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.True(button.Object30.IsHidden());
        cockpit.SetUnseen(false);
        EnbSClientSequenceTests.Run(client, rig, 1);
        EnbAllocations.None(100, () => button.Step(meter));

        // Next's own things give themselves to the client.
        var play = new EnbNextPlay(client);
        Assert.Same(play.Damage, client.OwnMeter);
        Assert.Same(play.Autopilot, client.OwnPilot);
        play.Damage.Options = play.Damage.Options with { EnableDamageMeter = true, ShowDamageMeter = false };
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.False(button.Object30.IsHidden());
        Do(client, middle, 1);
        Do(client, middle, 4);
        Assert.True(play.Damage.Options.ShowDamageMeter && play.Damage.IsShown);
        play.Leave();
        Assert.Null(client.OwnMeter);
    });

    /// <summary>The button of the shortcuts it is made from stays as it is, whatever this one looks like.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItHasAPictureOfItsOwnAndQuietFramesMakeNothing() => InSpace((rig, client, cockpit, pilot) =>
    {
        (pilot.IsAllowed, pilot.CanStart) = (true, true);
        EnbSClientSequenceTests.Run(client, rig, 1);
        var like = (EnbMeshClass)cockpit.ShortcutsDC!.BarsAC[0].Toggle40.Object30!;
        var own = (EnbMeshClass)cockpit.NextAutopilot!.Object30!;
        Assert.NotSame(like.Model, own.Model);
        EnbVertexMaterialClass[] Materials(EnbMeshClass mesh)
        {
            var info = mesh.GetMaterialInfo();
            var all = Enumerable.Range(0, info.VertexMaterials.Count).Select(i => info.VertexMaterials[i]!).ToArray();
            info.ReleaseRef();
            return all;
        }
        Assert.NotEmpty(Materials(own));
        Assert.Empty(Materials(own).Intersect(Materials(like)));            // it is coloured by its own
        float before = like.GetBoundingBox().Extent.X;
        pilot.IsOn = true;
        EnbSClientSequenceTests.Run(client, rig, 1);
        Assert.Equal(before, like.GetBoundingBox().Extent.X);
        Assert.NotEqual(0, cockpit.NextAutopilot.Flags5C & 1);                          // dimmed: it is pressed in
        Assert.Equal(0, cockpit.ShortcutsDC.BarsAC[0].Toggle40.Flags5C & 1);
        for (int i = 0; i < 20; i++) cockpit.NextAutopilot.Step(pilot);
        EnbAllocations.None(100, () => cockpit.NextAutopilot.Step(pilot));
    });
}
