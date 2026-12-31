using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The land of a planet on the graphics card. With the variable NEXTPICS the pictures are written into that folder.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed unsafe class EnbLandDriverTests(EnbRealDriver driver)
{
    private static uint[] Picture(EnbRealScene s, EnbSClient client)
    {
        client.UpdatePicture();
        var all = new uint[s.Width * s.Height];
        s.Gl.BindFramebuffer(0x8D40, 0);
        fixed (uint* p = all) s.Gl.ReadPixels(0, 0, s.Width, s.Height, 0x1908, 0x1401, p);
        return all;
    }

    [InstalledRealDriverTheory]
    [InlineData(1309)]
    [InlineData(1493)]
    [InlineData(1930)]
    [InlineData(2290)]
    [InlineData(2409)]
    [InlineData(4195)]
    public void TheGroundIsInThePicture(int sector) => driver.Run(s =>
    {
        Rig.OnDriver = s.Gl;
        using var around = new EnbSClientSequenceTests();
        try
        {
            EnbSClientSequenceTests.With(rig => EnbLandInTheClientTests.OnAPlanet(rig, sector, (client, land) =>
            {
                uint[] with = Picture(s, client);
                land.SetHidden(true);
                uint[] without = Picture(s, client);
                land.SetHidden(false);
                int other = 0;
                HashSet<uint> colours = [];
                for (int i = 0; i < with.Length; i++)
                {
                    if (((with[i] ^ without[i]) & 0xFFFFFF) == 0) continue;     // the colour, not the alpha that nobody sees
                    other++;
                    colours.Add(with[i] & 0xFFFFFF);
                }

                if (Environment.GetEnvironmentVariable("NEXTPICS") is { Length: > 0 } folder)
                    foreach (var (name, picture) in new[] { ("with", with), ("without", without) })
                        File.WriteAllBytes(Path.Combine(folder, $"land{sector}-{name}-{s.Width}x{s.Height}.rgba"), System.Runtime.InteropServices.MemoryMarshal.AsBytes<uint>(picture).ToArray());
                Assert.True(other > with.Length / 5 && colours.Count > 200, $"{other} of {with.Length} are the land's, in {colours.Count} colours");
            }), s.Width, s.Height);
        }
        finally
        {
            Rig.OnDriver = null;
            while (s.Gl.GetError() != 0) { }
        }
    });
}
