using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The globals a text element made by its real constructor 006D47C0 needs: an 800 x 600 display whose device
/// takes 256 x 256 textures; the minimal style manager; the asset manager on a file set holding "strip.tga" (a 64 x 4
/// strip with opaque columns 1, 2, 5, 8, 9, 10); the two-space font on it as the manager's font entry 0 ("space6",
/// scale 1.0f); g_mouseHandler at the display's top left corner and g_keyboardHandler with no key down and an empty
/// text sound list (retail always has all three; the glyph update reads them). <see cref="Element"/> builds the
/// element through 006D47C0 with a style name the manager does not hold, so it keeps the default style; the reset
/// 006D5170, the text build 006D6390, the glyph build 006D64C0 and the placement 006D5D40 all run. The test classes
/// that use it sit in <see cref="EnbSharedGlobalsCollection"/> (and so does this one, for the collection check);
/// Dispose puts the globals back.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
internal sealed class EnbInterfaceTextTestSetup : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbTextStyleManager? _savedStyles = EnbTextStyleManager.Instance;
    private readonly int _savedHolders = EnbFontTextTexture.HoldersMade;
    private readonly EnbMouseHandler? _savedMouse = EnbInputHandlers.Mouse;
    private readonly EnbKeyboardHandler? _savedKeyboard = EnbInputHandlers.Keyboard;
    private readonly EnbTextSoundList? _savedSounds = EnbTextSoundList.Instance;
    private readonly EnbTextSoundList _ownSounds = new();

    public readonly EnbTextStyleLoadFiles Files = new();
    public readonly EnbDX8Wrapper Dx8;
    public readonly EnbTextStyleManager Manager;
    public readonly EnbInterfaceFont Font;

    /// <param name="dx8">The wrapper to use in place of one over a recording device.</param>
    public EnbInterfaceTextTestSetup(EnbDX8Wrapper? dx8 = null)
    {
        Dx8 = dx8 ?? EnbTextStyleLoadFiles.Display(800, 600);
        if (Dx8.Device is EnbNext.RetailRender.Tests.RecordingDX8Device device) device.DeviceCaps = device.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
        Dx8.Caps!.DeviceCaps = Dx8.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
        Manager = EnbTextStyleLoadFiles.Manager(EnbTextStyleLoadFiles.Minimal(), 800, 600);
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = Dx8, FileFactory = Files };
        EnbTextStyleManager.Instance = Manager;
        EnbSharedTextSurface.Drop();
        Files.AddBytes("strip.tga", Tga(64, 4, (x, y) => x is 1 or 2 or 5 or 8 or 9 or 10));
        Font = new EnbInterfaceFont("strip.tga", 2, 1f);
        Manager.Fonts[0].Name.AssignCString(Z("space6"));
        Manager.Fonts[0].Scale = 1f;
        Manager.Fonts[0].Font = Font;
        EnbInputHandlers.Mouse = new Pointer(0f, 0f);
        EnbInputHandlers.Keyboard = new Keys();
        EnbTextSoundList.Instance = _ownSounds;
    }

    /// <summary>g_keyboardHandler (00BDAA70) with no key down: every vt+0xC query answers 0.</summary>
    public sealed class Keys : EnbKeyboardHandler
    {
        public override bool Query(int a, int b) => false;
    }

    /// <summary>g_mouseHandler (00BDAA74) at a fixed position (0..1 of the display).</summary>
    public sealed class Pointer(float x, float y) : EnbMouseHandler
    {
        public override void GetPosition(out float px, out float py)
        {
            px = x;
            py = y;
        }
    }

    public void Dispose()
    {
        _ownSounds.Destroy();
        EnbTextSoundList.Instance = _savedSounds;
        EnbInputHandlers.Keyboard = _savedKeyboard;
        EnbInputHandlers.Mouse = _savedMouse;
        EnbSharedTextSurface.Drop();
        EnbFontTextTexture.HoldersMade = _savedHolders;
        EnbTextStyleManager.Instance = _savedStyles;
        EnbW3DAssetManager.Instance = _savedAssets;
    }

    /// <summary>006D47C0("Nope", null, text): the default style, no owner; a null text keeps the style's (" ").</summary>
    public EnbInterfaceTextElementRenderObj Element(string? text = null)
        => new(Z("Nope"), null, text == null ? null : Z(text));

    public static byte[] Z(string s) => Encoding.ASCII.GetBytes(s + "\0");

    public static byte[] Tga(int width, int height, Func<int, int, bool> opaque)
    {
        var bytes = new byte[18 + width * height * 4];
        bytes[2] = 2;
        bytes[12] = (byte)width;
        bytes[14] = (byte)height;
        bytes[16] = 32;
        bytes[17] = 0x28;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            if (opaque(x, y))
                new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }.CopyTo(bytes, 18 + (y * width + x) * 4);
        return bytes;
    }
}
