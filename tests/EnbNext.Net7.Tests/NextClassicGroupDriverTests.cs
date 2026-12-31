using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The circles beside the rows of the original window of the group, on the graphics card. With the variable NEXTPICS the pictures are written into that folder.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed unsafe class NextClassicGroupDriverTests(EnbRealDriver driver)
{
    private sealed class Rings : IEnbNextCircles
    {
        public int Count { get; set; }
        public EnbRemoteShortcutMember[] Members { get; } =
        [
            new(21, "a/1", "Ann", true, [new(4, "Thing", "About it", null, 1, 1, 1, true, false, false), new(5, "Another", "About it", null, 1, 1, 1, false, false, false)], [4, 5, -1, 4, -1, -1, 4, -1, -1, -1, -1, 5]),
            new(22, "b/2", "Bob", false, [], [-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1]),
        ];
        public void Bind(string key, int circle, int place) { }
        public void Ask(uint avatar, int place) { }
    }

    [InstalledRealDriverFact]
    public void TheyAreInThePicture() => driver.Run(s =>
    {
        EnbInstalledInterfaceRig.OnDriver = s.Gl;
        using var around = new EnbSClientSequenceTests();
        try
        {
            NextClassicAutopilotTests.InSpace((rig, client, cockpit, pilot) =>
            {
                using var desk = new EnbOwnDesk(rig.Assets.Dx8!) { Scale = 1 };
                var rings = new Rings();
                var circles = new EnbOwnClassicCircles(desk, client) { Circles = () => rings };
                circles.Open();
                EnbGroupWindowTests.SetGroup(client, true, -1, "", ("Dax", 20, -1), ("Ann", 21, -1), ("Bob", 22, -1));
                EnbSClientSequenceTests.Run(client, rig, 3);
                EnbGroupWindowTests.EndPacket(client);
                uint[] Picture(int count)
                {
                    rings.Count = count;
                    for (int i = 0; i < 40; i++)
                    {
                        desk.Step();
                        if (i == 39)
                        {
                            // Nobody clears the picture here, and what shines would be added to that of before.
                            s.Gl.BindFramebuffer(0x8D40, 0);
                            s.Gl.ClearColor(0, 0, 0, 0);
                            s.Gl.Clear(0x4000);
                        }

                        EnbSClientSequenceTests.Run(client, rig, 1);
                    }

                    var all = new uint[s.Width * s.Height];
                    s.Gl.BindFramebuffer(0x8D40, 0);
                    fixed (uint* p = all) s.Gl.ReadPixels(0, 0, s.Width, s.Height, 0x1908, 0x1401, p);
                    if (Environment.GetEnvironmentVariable("NEXTPICS") is { Length: > 0 } folder)
                        File.WriteAllBytes(Path.Combine(folder, $"circles-{count}-{s.Width}x{s.Height}.rgba"), System.Runtime.InteropServices.MemoryMarshal.AsBytes<uint>(all).ToArray());
                    return all;
                }

                uint[] none = Picture(0);
                foreach (int count in new[] { 3, 12 })
                {
                    uint[] with = Picture(count);
                    Assert.Equal(2 * count, circles.Hits.Count);
                    foreach (var hit in circles.Hits)
                    {
                        var r = hit.Bounds;
                        int others = 0;
                        for (int y = (int)r.Y; y < (int)r.Bottom; y++)
                            for (int x = (int)r.X; x < (int)r.Right; x++)
                                if (((none[(s.Height - 1 - y) * s.Width + x] ^ with[(s.Height - 1 - y) * s.Width + x]) & 0xFFFFFF) != 0) others++;
                        Assert.True(others > r.Width * r.Height / 4, $"{count}, {hit.Index}: {others} of {r}");
                    }
                }

                circles.Close();
            }, s.Width, s.Height);
        }
        finally
        {
            EnbInstalledInterfaceRig.OnDriver = null;
            while (s.Gl.GetError() != 0) { }
        }
    });
}
