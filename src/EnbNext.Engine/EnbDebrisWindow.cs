using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The debris that passes the ship (debrsint.cpp; 0xA4 bytes, constructor 0053D250, vtable 00AEEB6C): the last window of the main view, without a look of its own. It has one <see cref="EnbDebrisField"/> for each section "Debris00",
/// "Debris01" and so on of settings.ini, of which one stands in the scene while it is open: the one the sector names, or the influence the ship is in. <para>Left out, for nothing reaches it: what its keys do (vt+0x68 0053D9F0, for those who
/// made the game: it takes no key and has no gadget) and the way back into a file (vt+0x6C 0053DDE0, which only 006B4900 calls, that nobody calls).</para> Managed with the other windows.</summary>
public sealed class EnbDebrisWindow : EnbInterfaceWindow, IEnbMainViewInterface
{
    private const float LeastFade = 0.01f, MostFade = 0.99f; // 00AE74FC (3C23D70A), 00AEEB4C (3F7D70A4)

    /// <summary>+0x84: the fields, each counted here (a DynamicVectorClass, vtable 00AEEC10, growth 10); +0x9C: the one that is shown.</summary>
    private readonly EnbDynamicVectorClass<EnbDebrisField?> _fields84 = new();
    private int _shown9C;

    internal int FieldCount => _fields84.Count;
    internal EnbDebrisField Field(int index) => _fields84[index]!;
    internal int Shown9C => _shown9C;

    /// <summary>0053D250(view, scene, settings.ini) (RET 0xC): <paramref name="scene"/> is the scene of the game.</summary>
    public EnbDebrisWindow(EnbUiView? view, IEnbSceneClass? scene, EnbIniClass settings) : base(view, scene, 0xA4)
    {
        Span<byte> section = stackalloc byte[0x100];
        Span<byte> name = stackalloc byte[0x100];
        Span<char> file = stackalloc char[0x100];
        for (int number = 0; ; number++)
        {
            "Debris"u8.CopyTo(section); // 00B79058 "Debris%02d"
            number.TryFormat(section[6..], out int digits, "00", CultureInfo.InvariantCulture);
            section[6 + digits] = 0;
            if (settings.FindSection(section) is null) return;

            float spacing = settings.GetFloat(section, "Spacing\0"u8, 200f);
            float size = settings.GetFloat(section, "Size\0"u8, 0.0001f);
            float nearest = settings.GetFloat(section, "MinDist\0"u8, 0f);
            if (!(nearest >= 0f)) nearest = 0f;
            float farthest = settings.GetFloat(section, "MaxDist\0"u8, 900f);
            if (!(farthest >= 1f)) farthest = 1f;
            if (!(farthest > nearest)) farthest = nearest * 1.1f; // 00AEEB50
            float red = settings.GetFloat(section, "R\0"u8, 1f), green = settings.GetFloat(section, "G\0"u8, 1f), blue = settings.GetFloat(section, "B\0"u8, 1f), alpha = settings.GetFloat(section, "A\0"u8, 1f);
            bool additive = settings.GetBool(section, "Additive\0"u8, true);
            float fadeIn = Fade(settings.GetFloat(section, "FadeIn\0"u8, LeastFade));
            float fadeOut = Fade(settings.GetFloat(section, "FadeOut\0"u8, LeastFade));
            if (!(fadeIn > fadeOut)) fadeIn = (fadeOut + 1f) * 0.5f;
            int primitive = settings.GetInt(section, "Primitive\0"u8, 0);
            uint rowsLog2 = Math.Min((uint)settings.GetInt(section, "RowsColumnsLog2\0"u8, 0), 4);
            settings.GetString(section, "Texture\0"u8, "\0"u8, name[..0xFF]);
            EnbTextureClass? texture = null;
            int length = EnbIniClass.StrLen(name);
            if (length != 0) texture = EnbW3DAssetManager.Instance!.GetTexture(file[..Encoding.Latin1.GetChars(name[..length], file)], 0, 0, true);
            float blurTime = settings.GetFloat(section, "BlurTime\0"u8, 0f);
            var field = new EnbDebrisField(spacing, size, nearest, farthest, new Vector4(red, green, blue, alpha), additive, texture, fadeIn, fadeOut, primitive, (byte)rowsLog2, blurTime);
            texture?.ReleaseRef();
            _fields84.Add(field);
        }
    }

    private static float Fade(float value) => !(value >= LeastFade) ? LeastFade : value > MostFade ? MostFade : value;

    /// <summary>vt+0 0053D7D0, the destructor 0053D840.</summary>
    protected override void Destruct()
    {
        for (int i = 0; i < _fields84.Count; i++)
        {
            _fields84[i]?.ReleaseRef();
            _fields84[i] = null;
        }
        _fields84.Clear();
        base.Destruct();
    }

    /// <summary>vt+0x58 0053D960: the field that is shown comes into the scene.</summary>
    public override void Open()
    {
        Field(_shown9C).AddToScene(Scene44!);
        OpenBase();
    }

    /// <summary>vt+0x5C 0053D9A0: and leaves it.</summary>
    public override void Close()
    {
        CloseBase();
        Field(_shown9C).RemoveFromScene();
    }

    /// <summary>0053DFB0(number) (RET 4): another field, the last one for a number that is too high.</summary>
    public void SelectView(uint number)
    {
        number = Math.Min(number, (uint)(_fields84.Count - 1));
        if (number == (uint)_shown9C) return;
        if (Open7C)
        {
            Field(_shown9C).RemoveFromScene();
            Field((int)number).AddToScene(Scene44!);
        }
        _shown9C = (int)number;
    }

    /// <summary>0053E030(brightness) (RET 4): of the field that is shown, between 0 and 1.</summary>
    public void SetBrightness(float brightness) => Field(_shown9C).BrightnessC8 = !(brightness >= 0f) ? 0f : brightness > 1f ? 1f : brightness;

    /// <summary>0053E470(wind) (RET 4): how far the wind has blown the field that is shown.</summary>
    public void Move(Vector3 wind) => Field(_shown9C).Move(wind);

    void IEnbMainViewInterface.SelectView(uint index) => SelectView(index);
    void IEnbMainViewInterface.Apply0053E030(float value) => SetBrightness(value);
    void IEnbMainViewInterface.Move0053E470(Vector3 wind) => Move(wind);
}
