using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

public unsafe partial interface IEnbStationView
{
}

/// <summary>Whose name it is that stands over a person of a station (006A1880); the layout of each is in fa_sbase.ini.</summary>
public enum EnbStationText
{
    Player,
    Person,
    PersonToo,
    Guild,
}

// The picture of a station: the text beside the mouse, those over the people, the fog, and the text for those who made the game.
public unsafe partial class EnbStationView
{
    /// <summary>+0x1C8: the pictures in a second, smoothed over ten.</summary>
    internal float Rate1C8 { get; private set; }

    /// <inheritdoc/>
    public void ShowMouseText(ReadOnlySpan<byte> text)
    {
        if (MouseText1B8 is not { } element) return;
        element.SetTextWidgetText(text, 0);
        element.SetHidden(false);
    }

    /// <inheritdoc/>
    public void HideMouseText() => MouseText1B8?.SetHidden(true);

    /// <inheritdoc/>
    public EnbInterfaceTextElementRenderObj? MakePersonText(EnbStationText kind)
    {
        ReadOnlySpan<byte> style = kind switch
        {
            EnbStationText.Player => "NameText_SBASE\0"u8,                                  // 00B910D8
            EnbStationText.Person or EnbStationText.PersonToo => "NPCText_SBASE\0"u8,        // 00B910C8
            EnbStationText.Guild => "GuildText_SBASE\0"u8,                                  // 00B910B4
            _ => default,
        };
        if (style.IsEmpty) return null;
        var text = new EnbInterfaceTextElementRenderObj(style, null, "\0"u8);
        text.AddToScene(GetScene()!);
        return text;
    }

    /// <inheritdoc/>
    public void SetFog(Vector3 colour, float start, float end)
    {
        Scene70!.SetFogEnable(true);
        Scene70.SetFogColor(colour);
        Scene70.SetFogRange(start, end);
    }

    /// <inheritdoc/>
    public void ClearFog() => Scene70!.SetFogEnable(false);

    /// <summary>0069C609..0069C6D2 (raw), a part of <see cref="Render"/>: the text beside the mouse goes with it, a little lower where the mouse shows that somebody can be talked to, else a little higher, and never off the screen.</summary>
    private void PlaceMouseText()
    {
        if (MouseText1B8 is not { } element) return;
        EnbInputHandlers.GetMousePosition(out float x, out float y);
        if (_sclient.Mouse is EnbInterfaceMouse { Picture0C: EnbMousePictures.Talk })
        {
            y += 0.02f;                 // 00AFD374
            if (y > 1f) y = 1f;
        }
        else
        {
            y -= 0.01f;                 // 00AE74FC
            if (y < 0f) y = 0f;
        }

        // 00AEF780, 00AEF77C, 00AEF774, 00AEF778.
        float left = x * 640f, down = y * 480f;
        element.SetPosition(new Vector3(left - 320f, 240f - down, 0f));
    }

    /// <summary>006A1180 (raw), at the end of <see cref="Render"/>: the pictures in a second (page 1 of the text for those who made the game), what is heard (page 2), then the text drawn and empty again. Left out: page 4, the memory, for nothing in
    /// client.exe can bring it up. Not as in retail: page 1 has the three lines of space, where retail has "Frame Rate = %4.0f" (00B9109C), which stays at 1; and a picture that took no whole millisecond does not count; there the number would be
    /// without end from then on.</summary>
    private void ShowDebugText()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        uint time = dx8.TextureClock - dx8.PreviousTextureClock;        // 00BFAE3C, 00BFAE40
        if (time != 0)
        {
            float now = 1f / EnbX87.MulU32(time, 0.001f), kept = Rate1C8 * 0.9f;       // 00AE7E14, 00AEEDD4
            Rate1C8 = now * 0.1f + kept;                                               // 00AE74F8
        }

        IEnbMainViewSClient sclient = _sclient;
        if (sclient.Text13C4 is not { } texts) return;
        if (sclient.DebugPage14EC == 1)
        {
            EnbFrameRateWindow.Write(texts, Rate1C8);
            if (_sclient.MainView1354 is { } main)
            {
                Span<byte> line = stackalloc byte[0x80];
                line.Clear();
                var text = new EnbCrtSnprintf(line, "PB=%d SB=%d LB=%d LOD=%d\n"u8);        // 00B76340
                text.Int(main.AppliedSpacePoly);
                text.Int(((IEnbMainViewFrameClient)_sclient).Value115C);
                text.Int(main.AppliedLandPoly);
                text.Int(main.AppliedLandDetail);
                text.End();
                texts.AddText(line, EnbMainView.PbTextColour);
            }
        }

        EnbMainViewDebugOverlay.RenderSampleOverlay(sclient, false);
        texts.RenderText();
        texts.Vt4();
    }
}
