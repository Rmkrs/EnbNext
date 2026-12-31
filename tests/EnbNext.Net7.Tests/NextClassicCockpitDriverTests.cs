using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Next's buttons in the original cockpit on the graphics card. With the variable NEXTPICS the pictures are written into that folder.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed unsafe class NextClassicCockpitDriverTests(EnbRealDriver driver)
{
    [InstalledRealDriverFact]
    public void TheButtonAndItsLetterAreInThePicture() => driver.Run(s =>
    {
        EnbInstalledInterfaceRig.OnDriver = s.Gl;
        using var around = new EnbSClientSequenceTests();
        try
        {
            NextClassicAutopilotTests.InSpace((rig, client, cockpit, pilot) =>
            {
                uint[] Picture(string name)
                {
                    EnbSClientSequenceTests.Run(client, rig, 2);
                    var all = new uint[s.Width * s.Height];
                    s.Gl.BindFramebuffer(0x8D40, 0);
                    fixed (uint* p = all) s.Gl.ReadPixels(0, 0, s.Width, s.Height, 0x1908, 0x1401, p);
                    if (Environment.GetEnvironmentVariable("NEXTPICS") is { Length: > 0 } folder)
                        File.WriteAllBytes(Path.Combine(folder, $"cockpit-{name}-{s.Width}x{s.Height}.rgba"), System.Runtime.InteropServices.MemoryMarshal.AsBytes<uint>(all).ToArray());
                    return all;
                }

                uint[] none = Picture("none");
                pilot.IsAllowed = true;
                EnbSClientSequenceTests.Run(client, rig, 40);           // a part that comes gets light by and by
                uint[] dim = Picture("dim");
                pilot.CanStart = true;
                uint[] ready = Picture("ready");
                pilot.IsOn = true;
                uint[] on = Picture("on");
                var (middle, half) = cockpit.NextAutopilot!.Place;
                int Others(uint[] a, uint[] b)
                {
                    int n = 0;
                    for (int i = 0; i < a.Length; i++)
                    {
                        if (((a[i] ^ b[i]) & 0xFFFFFF) == 0) continue;
                        float x = (i % s.Width + 0.5f) * 640f / s.Width - 320f - middle.X, y = (i / s.Width + 0.5f) * 480f / s.Height - 240f - middle.Y;
                        if (MathF.Abs(x) <= half.X + 1f && MathF.Abs(y) <= half.Y + 1f) n++;
                    }

                    return n;
                }

                float area = 4f * half.X * half.Y * s.Width / 640f * s.Height / 480f;
                // On the black of space the black edge of the letter is not seen.
                Assert.True(Others(none, dim) > area / 3, $"{Others(none, dim)} of {area}");
                Assert.InRange(Others(dim, ready), 3, (int)(area / 3));        // the letter alone
                Assert.True(Others(ready, on) > area / 3, $"{Others(ready, on)} of {area}");
                client.OwnMeter = new NextClassicAutopilotTests.Meter { HasButton = true };
                EnbSClientSequenceTests.Run(client, rig, 40);
                uint[] both = Picture("both");
                (middle, half) = cockpit.NextMeter!.Place;
                Assert.True(Others(on, both) > area / 3, $"{Others(on, both)} of {area}");
            }, s.Width, s.Height);
        }
        finally
        {
            EnbInstalledInterfaceRig.OnDriver = null;
            while (s.Gl.GetError() != 0) { }
        }
    });
}
