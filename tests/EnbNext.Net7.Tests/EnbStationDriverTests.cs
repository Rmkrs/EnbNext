using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The windows in a station on the graphics card. Parts of many windows ask the depth (LESSEQUAL in their files), and the room must not lie before them.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed unsafe class EnbStationDriverTests(EnbRealDriver driver)
{
    /// <summary>A station whose room lies in a white fog, so that white is behind the windows, with the depth of the room.</summary>
    private void InAStation(Action<EnbRealScene, Rig, Guest> body) => driver.Run(s =>
    {
        Rig.OnDriver = s.Gl;
        using var around = new EnbSClientSequenceTests();
        try
        {
            EnbSClientSequenceTests.With(rig =>
            {
                var client = Arrive(rig);
                EnbSClientSequenceTests.Run(client, rig, 60);
                client.Station!.SetFog(Vector3.One, 0.1f, 0.2f);
                body(s, rig, client);
                EnbSClientSequenceTests.End(client);
            }, s.Width, s.Height);
        }
        finally
        {
            Rig.OnDriver = null;
            while (s.Gl.GetError() != 0) { }
        }
    });

    private static uint[] Picture(EnbRealScene s, EnbStationView view)
    {
        view.Render(true);
        var all = new uint[s.Width * s.Height];
        s.Gl.BindFramebuffer(0x8D40, 0);
        fixed (uint* p = all) s.Gl.ReadPixels(0, 0, s.Width, s.Height, 0x1908, 0x1401, p);
        return all;
    }

    private static int Light(uint p) => (int)((p & 0xFF) + (p >> 8 & 0xFF) + (p >> 16 & 0xFF)) / 3;

    [InstalledRealDriverFact]
    public void TheSheetOfTheChatLiesBeforeTheRoom() => InAStation((s, rig, client) =>
    {
        var view = client.Station!;
        var sheet = ((EnbChatPanel)client.ChatPanel!).Window138!.Model84!.GetSubObjectByName("NEW_FRAME01")!;
        uint[] With(bool it)
        {
            sheet.SetHidden(!it);
            return Picture(s, view);
        }

        uint[] without = With(false), with = With(true), again = With(false);
        List<int> onWhite = [];
        for (int i = 0; i < with.Length; i++)
            if (without[i] == again[i] && without[i] != with[i] && Light(without[i]) == 255) onWhite.Add(Light(with[i]));
        // Its opacity is a third, so white behind it is 171, as in the original.
        onWhite.Sort();
        Assert.True(onWhite.Count > 2000, $"white behind the sheet: {onWhite.Count}");
        Assert.Equal(171, onWhite[onWhite.Count / 2]);
        sheet.ReleaseRef();
    });

    /// <summary>The same for the frames of other windows, each alone in the scene of the interface: how much of the picture it changes, and that with the camera the view had before (the planes 1 and 800) it is nothing.</summary>
    [InstalledRealDriverFact]
    public void SoDoThePartsOfOtherWindows() => InAStation((s, rig, client) =>
    {
        var view = client.Station!;
        var camera = view.GetUiCamera()!;
        List<string> seen = [];
        foreach (var (name, part) in new[] { ("TSI30A", "NEW_FRAME"), ("TSI10A", "NEW_FRAME"), ("TSI08A", "NEW_FRAME"), ("TSI22A", "NEW_FRAME"), ("TSI12B", "NEW_FRAME"), ("TSI23A", "NEW_FRAME01") })
        {
            var model = rig.Assets.CreateRenderObj(name)!;
            var sort = new EnbLocalInterfaceSort(view, true);
            model.AddToScene(view.GetScene()!);
            sort.Close();
            var asks = model.GetSubObjectByName(part)!;
            int Changes(float near, float far)
            {
                camera.SetClipPlanes(near, far);
                asks.SetHidden(true);
                uint[] without = Picture(s, view);
                asks.SetHidden(false);
                uint[] with = Picture(s, view);
                int count = 0;
                for (int i = 0; i < with.Length; i++) if (with[i] != without[i]) count++;
                return count;
            }

            int before = Changes(1f, 800f), now = Changes(300f, 1000f);
            seen.Add($"{name}.{part} {before} {now}");
            asks.ReleaseRef();
            model.RemoveFromScene();
            model.ReleaseRef();
        }

        Assert.True(seen.TrueForAll(l => l.Split(' ') is var w && w[^2] == "0" && int.Parse(w[^1]) > 5000), string.Join(" | ", seen));
    });
}
