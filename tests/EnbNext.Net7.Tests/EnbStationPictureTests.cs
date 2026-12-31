using System.Numerics;
using System.Text;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The text beside the mouse in a station, those over its people, its fog, and the text for those who made the game.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationPictureTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose() => _around.Dispose();

    private static void With(Action<Rig, Guest, View> body) => EnbSClientSequenceTests.With(rig =>
    {
        var client = Arrive(rig);
        EnbSClientSequenceTests.Run(client, rig, 4);
        rig.Said.Clear();
        body(rig, client, client.Station!);
        Assert.Empty(rig.Said);
        EnbSClientSequenceTests.End(client);
    });

    private sealed class Texts : IEnbDebugTextObject
    {
        public readonly List<string> Log = [];
        public void AddText(ReadOnlySpan<byte> text, uint colour) => Log.Add($"{Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)])}|{colour:X8}");
        public void RenderText() => Log.Add("drawn");
        public void Vt4() => Log.Add("empty");
    }

    /// <summary>0069C5E0, 006A0E80 and 006A0E50: the text goes with the mouse, lower beside the picture of a talk, higher beside any other, and stays on the screen.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheTextBesideTheMouse() => With((rig, client, view) =>
    {
        var text = view.MouseText1B8!;
        view.ShowMouseText("A terminal\0"u8);
        Assert.Equal(("A terminal", true), (Rig.TextOf(text), text.IsNotHiddenAtAll()));
        view.HideMouseText();
        Assert.Equal(("A terminal", false), (Rig.TextOf(text), text.IsNotHiddenAtAll()));
        view.ShowMouseText("Somebody\0"u8);
        Assert.Equal(("Somebody", true), (Rig.TextOf(text), text.IsNotHiddenAtAll()));

        void At(int picture, float x, float y, float left, float up)
        {
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);
            client.Mouse!.SetPicture00515120(picture);
            view.Render(true);
            text.ValidateTransform();
            var m = text.Transform;
            Assert.Equal((left, up, 0f), (m.M14, MathF.Round(m.M24, 3), m.M34));
        }

        At(EnbMousePictures.Arrow, 0.5f, 0.5f, 0f, 4.8f);
        At(EnbMousePictures.Terminal, 0.25f, 0.51f, -160f, 0f);
        At(EnbMousePictures.Talk, 0.25f, 0.5f, -160f, -9.6f);
        At(EnbMousePictures.Talk, 1f, 0.99f, 320f, -240f);
        At(EnbMousePictures.Arrow, 0f, 0.005f, -320f, 240f);
        At(EnbMousePictures.Talk, 0f, 0f, -320f, 230.4f);
        At(EnbMousePictures.Arrow, 1f, 1f, 320f, -235.2f);
    });

    /// <summary>006A1880: each kind in its own style, in the scene of the interface.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheTextsOverThePeople() => With((rig, client, view) =>
    {
        // A room makes them, in its own place among the windows.
        var sort = new EnbLocalInterfaceSort(view.Shown60!.Window);
        foreach (var (kind, style) in new[] { (EnbStationText.Player, "NameText_SBASE"), (EnbStationText.Person, "NPCText_SBASE"), (EnbStationText.PersonToo, "NPCText_SBASE"), (EnbStationText.Guild, "GuildText_SBASE") })
        {
            var text = view.MakePersonText(kind)!;
            var like = new EnbInterfaceTextElementRenderObj(Encoding.Latin1.GetBytes(style + "\0"), null, "\0"u8);
            Assert.Equal((Rig.TextOf(like), true), (Rig.TextOf(text), text.IsInScene()));
            Assert.Same(view.GetScene(), text.Scene);
            Assert.Equal(StyleOf(like), StyleOf(text));
            like.ReleaseRef();
            text.RemoveFromScene();
            Assert.Equal(1, text.RefCount);
            text.ReleaseRef();
        }

        Assert.Equal(3, new[] { EnbStationText.Player, EnbStationText.Person, EnbStationText.Guild }.Select(kind =>
        {
            var text = view.MakePersonText(kind)!;
            string style = StyleOf(text);
            text.RemoveFromScene();
            text.ReleaseRef();
            return style;
        }).Distinct().Count());
        Assert.Null(view.MakePersonText((EnbStationText)4));
        Assert.Null(view.MakePersonText((EnbStationText)(-1)));
        sort.Close();
    });

    private static string StyleOf(EnbInterfaceTextElementRenderObj text) => FormattableString.Invariant($"{Encoding.Latin1.GetString(text.Style.Name.Text)} {text.Style.F34} {text.Style.F38} {text.Style.F3C} {text.Style.F40} {Encoding.Latin1.GetString(text.Style.FontNames[0].Text)} {Encoding.Latin1.GetString(text.Style.ColourNames[0].Text)}");

    /// <summary>006A20C0 and 006A2100.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFog() => With((rig, client, view) =>
    {
        var scene = view.Scene70!;
        Assert.False(scene.FogEnabled);
        view.SetFog(new Vector3(0.1f, 0.2f, 0.3f), 40f, 900f);
        Assert.Equal((true, new Vector3(0.1f, 0.2f, 0.3f), 40f, 900f), (scene.FogEnabled, scene.FogColor, scene.FogStart, scene.FogEnd));
        view.ClearFog();
        Assert.Equal((false, 40f), (scene.FogEnabled, scene.FogStart));
    });

    /// <summary>006A1180: the pictures in a second, smoothed, on page 1, in the three lines of space (Next's own); what is there is drawn in each picture and is gone then.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheDebugText() => With((rig, client, view) =>
    {
        var texts = new Texts();
        client.Texts = texts;
        view.Render(true);
        Assert.Equal(["drawn", "empty"], texts.Log);
        texts.Log.Clear();

        client.DebugPage14EC = 1;
        var main = client.MainView1354!;
        (main.AppliedSpacePoly, main.AppliedLandPoly, main.AppliedLandDetail) = (39679, 39678, 7);
        float rate = view.Rate1C8;
        Assert.True(rate > 0f);
        foreach (uint time in new uint[] { 20, 16, 0, 33, 250 })
        {
            rig.Pass(time);
            view.Render(true);
            if (time != 0) rate = (float)(1f / (float)(time * 0.001f)) * 0.1f + (float)(rate * 0.9f);
            Assert.Equal(rate, view.Rate1C8);
            Assert.Equal([$"FPS = {Math.Round(rate, MidpointRounding.ToEven),4}\n-26214400 bytes free (AGP + Video)\n|FFFFFFFF", $"PB=39679 SB={client.Graphics.StarBudget} LB=39678 LOD=7\n|FFFF0000", "drawn", "empty"], texts.Log);
            texts.Log.Clear();
        }

        // The memory is on no page.
        client.DebugPage14EC = 4;
        view.Render(true);
        Assert.Equal(["drawn", "empty"], texts.Log);
        client.DebugPage14EC = 0;
        client.Texts = null;
    });

    /// <summary>A picture that shows nothing new makes nothing: neither the text beside the mouse nor the one for those who made the game.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietPictureMakesNothing() => With((rig, client, view) =>
    {
        view.ShowMouseText("Somebody\0"u8);
        client.DebugPage14EC = 1;
        void Pictures(int count)
        {
            for (int i = 0; i < count; i++)
            {
                rig.Pass(16);
                view.Render(true);
            }
        }

        Pictures(60);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Pictures(200);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        client.DebugPage14EC = 0;
    });
}
