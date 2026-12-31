using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>"Loot all" on the graphics card. With the variable NEXTPICS the pictures are written into that folder.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed unsafe class NextClassicLootDriverTests(EnbRealDriver driver)
{
    [InstalledRealDriverFact]
    public void ItIsInThePicture() => driver.Run(s =>
    {
        EnbInstalledInterfaceRig.OnDriver = s.Gl;
        using var around = new EnbSClientSequenceTests();
        try
        {
            NextClassicAutopilotTests.InSpace((rig, client, cockpit, pilot) =>
            {
                var wreck = EnbClientGameObject.Create(client, 0x19, 50);
                client.AddGameObject(wreck);
                for (int i = 0; i < 4; i++) EnbItemsTestWorld.Set(&((EnbItemAuxData*)((EnbHulkAuxData*)wreck.AuxDataTree)->Cargo.Begin[i])->ItemTemplateID, i < 2 ? 570 + i : -1);
                uint[] Picture(string name, bool offers)
                {
                    cockpit.OfferLootAll(offers);
                    cockpit.ScannerD4!.SetTarget(wreck);
                    cockpit.LootTarget();
                    cockpit.AllowLoot(wreck);
                    EnbSClientSequenceTests.Run(client, rig, 60);
                    // Nobody clears the picture here, and what shines would be added to that of before.
                    s.Gl.BindFramebuffer(0x8D40, 0);
                    s.Gl.ClearColor(0, 0, 0, 0);
                    s.Gl.Clear(0x4000);
                    EnbSClientSequenceTests.Run(client, rig, 1);
                    var all = new uint[s.Width * s.Height];
                    s.Gl.BindFramebuffer(0x8D40, 0);
                    fixed (uint* p = all) s.Gl.ReadPixels(0, 0, s.Width, s.Height, 0x1908, 0x1401, p);
                    if (Environment.GetEnvironmentVariable("NEXTPICS") is { Length: > 0 } folder)
                        File.WriteAllBytes(Path.Combine(folder, $"loot-{name}-{s.Width}x{s.Height}.rgba"), System.Runtime.InteropServices.MemoryMarshal.AsBytes<uint>(all).ToArray());
                    return all;
                }

                uint[] without = Picture("without", false);
                Assert.Null(cockpit.HulkC8!.LootAll);
                cockpit.LootTarget();
                uint[] with = Picture("with", true);
                var box = cockpit.HulkC8.LootAll!.Object30!.GetBoundingBox();
                var place = new EnbUiRect(320 + box.Center.X - box.Extent.X, 240 - box.Center.Y - box.Extent.Y, 2 * box.Extent.X, 2 * box.Extent.Y);
                double area = place.Width * place.Height * s.Width / 640 * s.Height / 480;
                int others = 0;
                for (int y = (int)(place.Y * s.Height / 480); y < place.Bottom * s.Height / 480; y++)
                    for (int x = (int)(place.X * s.Width / 640); x < place.Right * s.Width / 640; x++)
                        if (((without[(s.Height - 1 - y) * s.Width + x] ^ with[(s.Height - 1 - y) * s.Width + x]) & 0xFFFFFF) != 0) others++;
                Assert.True(others > area / 4, $"{others} of {area}");
                cockpit.LootTarget();
            }, s.Width, s.Height);
        }
        finally
        {
            EnbInstalledInterfaceRig.OnDriver = null;
            while (s.Gl.GetError() != 0) { }
        }
    });
}
