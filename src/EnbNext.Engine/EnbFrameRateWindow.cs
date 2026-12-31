using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The rate of the frames (0x90 bytes, constructor 0053E970, vtable 00AEED2C; frameint.cpp 0053E970..0053F340): the first window of the main view, without a look of its own. It counts all the time; with "/fps" it writes the rate among the
/// texts for those who made the game. <para>Left out: the memory (page 4 of the sclient's +0x14EC), which nothing in client.exe can bring up (only the constructor and "/fps" write that number, 0 and 1); the line of the log for each frame (0053F003,
/// which only the log of a debug build takes). The bytes that are free (00926E60, GetAvailableTextureMem) are a fixed number here, <see cref="BytesFree"/>.</para> Managed with the other windows. Type: base +0x84, +0x90.</summary>
public sealed class EnbFrameRateWindow : EnbInterfaceWindow
{
    /// <summary>00B790A4: frameint.cpp.</summary>
    private const uint File = 0x00B790A4;
    private const float NoLeast = 99.4f; // 42C6CCCD

    /// <summary>Not measured, for OpenGL has no number for it: what retail shows with a card of much memory, 0xFE700000 in a signed number.</summary>
    internal const int BytesFree = -26214400;

    /// <summary>+0x84: frames in a second, smoothed; +0x88 and +0x8C: the least and the most of it.</summary>
    internal float Rate84 { get; private set; }
    internal float Least88 { get; private set; } = NoLeast;
    internal float Most8C { get; private set; }

    /// <summary>0053E970(view, scene) (RET 8).</summary>
    public EnbFrameRateWindow(EnbUiView? view, IEnbSceneClass? scene) : base(view, scene, 0x90)
    {
        var key = new EnbInputEvent { Key = 0x54, Flags = 0x400 }; // Alt+T
        Keys4C.Add(in key, 0);
    }

    /// <summary>vt+0x60 0053EB00 (raw).</summary>
    public override void Step()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        uint time = dx8.TextureClock - dx8.PreviousTextureClock; // 00BFAE3C, 00BFAE40
        if (time <= 1) time = 1;
        Rate84 = Rate84 * 0.9f + (float)(1f / (float)(time * 0.001f)) * 0.1f; // 00AEEDD4, 00AE7E14, 00AE74F8
        if (Client40?.GetSClient() is IEnbMainViewSClient { DebugPage14EC: 1, Text13C4: { } texts })
            Write(texts, Rate84);
        if (Rate84 < Least88) Least88 = Rate84;
        if (Rate84 > Most8C) Most8C = Rate84;
    }

    /// <summary>0053EEC0..0053EFB8 (raw): the two white lines, as one text. A station of Next's shows them too (<see cref="EnbStationView"/>).</summary>
    internal static void Write(IEnbDebugTextObject texts, float rate)
    {
        Span<byte> line = stackalloc byte[0x80];
        line.Clear();
        var text = new EnbCrtSnprintf(line, "FPS = %4.0f\n%d bytes free (AGP + Video)\n"u8); // 00B79110, 00B790EC
        text.Float(rate);
        text.Int(BytesFree);
        text.End();
        texts.AddText(line, 0xFFFFFFFF);
    }

    /// <summary>vt+0x68 0053F2A0(id) (RET 4): the least and the most begin anew. Another id is reported ("" 00B6E944, line 0x12B).</summary>
    public override bool OnAction(int id)
    {
        if (id != 0)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0x12B);
            return false;
        }
        Least88 = NoLeast;
        Most8C = 0f;
        return true;
    }
}
