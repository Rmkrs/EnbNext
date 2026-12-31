using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What is written into the debug text of the client is in the picture of space too (0050D520). The text was made and let go; the main view asked a stand-in for it, so "/fps" showed nothing in space.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbDebugTextWiringTests
{
    [InstalledRetailFact(windowsOnly: true)]
    public void TheNumberOfThePicturesIsInThePictureOfSpace() => EnbSClientSequenceTests.With(rig =>
    {
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        try
        {
            client.IsLoading = false;
            client.SetMode(0);
            var texts = client.DebugText!.Text13C4!;
            Assert.IsType<EnbMainViewDebugOverlay>(client.DebugOverlay);
            for (int i = 0; i < 5; i++) client.UpdatePicture();
            int Drawn()
            {
                client.UpdatePicture();
                Assert.Equal(0, texts.Vertices.Count);      // empty again behind each picture (vt+4)
                return EnbW3DAssetManager.Instance!.Dx8!.DrawnPolygons;
            }

            void Ask()
            {
                fixed (byte* line = "/fps\0"u8) Assert.True(client.RunCommand34(line));
            }

            int none = Drawn();
            Ask();
            int line = Drawn() - none;
            Assert.True(line > 20, line + " triangles");    // "PB=.. SB=.. LB=.. LOD=..", two for a letter
            // What a window has written before the picture is in it, once.
            client.DebugText.AddText("abcdefghij"u8, 0xFFFFFFFF);
            // (The numbers of that line change with the budgets, so a letter more or less.)
            int with = Drawn();
            Assert.InRange(with - Drawn(), 14, 26);
            Ask();
            Assert.InRange(Drawn() - none, 0, 10);         // the chat has a few letters more
        }
        finally { EnbSClientSequenceTests.End(client); }
        Assert.Same(EnbMainViewDebugOverlayUnwired.Instance, client.DebugOverlay);
        Assert.Null(client.DebugText);
    });
}
