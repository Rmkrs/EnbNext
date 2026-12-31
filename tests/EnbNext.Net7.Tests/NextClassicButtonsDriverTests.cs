using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The button of multibox and "Edit mode" on the graphics card. With the variable NEXTPICS the pictures are written into that folder.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed unsafe class NextClassicButtonsDriverTests(EnbRealDriver driver)
{
    private sealed class Menu : IEnbOwnMultibox
    {
        public bool HasButton { get; set; }
        public bool IsShown { get; set; }
        public void Toggle(Func<EnbUiRect> button) { }
    }

    [InstalledRealDriverFact]
    public void BothAreInThePicture() => driver.Run(s =>
    {
        EnbInstalledInterfaceRig.OnDriver = s.Gl;
        using var around = new EnbSClientSequenceTests();
        try
        {
            NextClassicAutopilotTests.InSpace((rig, client, cockpit, pilot) =>
            {
                uint[] Picture(string name)
                {
                    // Nobody clears the picture here, and what shines would be added to that of before.
                    s.Gl.BindFramebuffer(0x8D40, 0);
                    s.Gl.ClearColor(0, 0, 0, 0);
                    s.Gl.Clear(0x4000);
                    EnbSClientSequenceTests.Run(client, rig, 40);
                    var all = new uint[s.Width * s.Height];
                    s.Gl.BindFramebuffer(0x8D40, 0);
                    fixed (uint* p = all) s.Gl.ReadPixels(0, 0, s.Width, s.Height, 0x1908, 0x1401, p);
                    if (Environment.GetEnvironmentVariable("NEXTPICS") is { Length: > 0 } folder)
                        File.WriteAllBytes(Path.Combine(folder, $"buttons-{name}-{s.Width}x{s.Height}.rgba"), System.Runtime.InteropServices.MemoryMarshal.AsBytes<uint>(all).ToArray());
                    return all;
                }

                int Others(uint[] a, uint[] b, EnbUiRect r)
                {
                    int n = 0;
                    for (int y = (int)(r.Y * s.Height / 480); y < r.Bottom * s.Height / 480; y++)
                        for (int x = (int)(r.X * s.Width / 640); x < r.Right * s.Width / 640; x++)
                            if (((a[(s.Height - 1 - y) * s.Width + x] ^ b[(s.Height - 1 - y) * s.Width + x]) & 0xFFFFFF) != 0) n++;
                    return n;
                }

                var windows = (EnbPlayerWindows)client.Player1284!;
                uint[] none = Picture("none");
                windows.OwnMultibox = new Menu { HasButton = true };
                uint[] five = Picture("multibox");
                var box = windows.Multibox!.Object30!.GetBoundingBox();
                var place = new EnbUiRect(320 + box.Center.X - box.Extent.X, 240 - box.Center.Y - box.Extent.Y, 2 * box.Extent.X, 2 * box.Extent.Y);
                double area = place.Width * place.Height * s.Width / 640 * s.Height / 480;
                Assert.True(Others(none, five, place) > area / 2, $"{Others(none, five, place)} of {area}");

                var chat = (EnbChatPanel)client.ChatPanel!;
                client.EditLayout = static () => { };
                chat.SetNextOptionsPage(2);
                uint[] quit = Picture("quit");
                var button = ((EnbQuitWindow)chat.Page104!).OwnEdit!.Object30!.GetBoundingBox();
                place = new(320 + button.Center.X - button.Extent.X, 240 - button.Center.Y - button.Extent.Y, 2 * button.Extent.X, 2 * button.Extent.Y);
                area = place.Width * place.Height * s.Width / 640 * s.Height / 480;
                Assert.True(Others(five, quit, place) > area / 2, $"{Others(five, quit, place)} of {area}");
                chat.CloseOptionsPage();
                (client.EditLayout, windows.OwnMultibox) = (null, null);
            }, s.Width, s.Height);
        }
        finally
        {
            EnbInstalledInterfaceRig.OnDriver = null;
            while (s.Gl.GetError() != 0) { }
        }
    });
}
