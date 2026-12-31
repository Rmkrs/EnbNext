using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A field in which the player drags a puller (0x10 bytes, 00585920..005859A0): the gadget that is dragged and the picture that goes with it. Two stand in the window that makes a character.
/// A field of its owner. Type: +0x10.</summary>
public struct EnbLooksField
{
    /// <summary>+0: the gadget, not counted; it is destroyed with the field.</summary>
    public EnbGadget? Gadget00;
    /// <summary>+4: the puller, counted.</summary>
    public EnbRenderObjClass? Puller04;
    /// <summary>+8.</summary>
    public bool Drags08;
    /// <summary>+0xC.</summary>
    public float Value0C;

    /// <summary>00585920: nothing in it, +0xC 0.5.</summary>
    public static EnbLooksField Empty => new() { Value0C = 0.5f };

    /// <summary>00585950: the gadget destroyed, the puller out of its scene and let go.</summary>
    public void Release()
    {
        if (Gadget00 is not null)
        {
            EnbGadget.Destroy(Gadget00);
            Gadget00 = null;
        }
        if (Puller04 is null) return;
        Puller04.RemoveFromScene();
        Puller04.ReleaseRef();
        Puller04 = null;
    }

    /// <summary>005859A0: the puller to the middle of the gadget; its depth stays.</summary>
    public readonly void MoveToGadget()
    {
        if (Gadget00 is null || Puller04 is null) return;
        Gadget00.GetBox(out var box);
        Puller04.ValidateTransform();
        var at = Puller04.Transform;
        at.M14 = box.Center.X;
        at.M24 = box.Center.Y;
        Puller04.SetTransform(in at);
    }

    // The bone of the puller in the window's model, moved so that it stands at a place of the screen; its depth stays.
    private readonly void Put(EnbRenderObjClass? model, in EnbAABoxClass box, float x, float y)
    {
        if (model is null || Puller04 is not { } puller) return; // retail does not ask
        int bone = model.GetSubObjectBoneIndex(puller);
        model.CaptureBone(bone);
        puller.ValidateTransform();
        var at = puller.Transform;
        at.M14 = x - box.Center.X;
        at.M24 = y - box.Center.Y;
        model.ControlBone(bone, in at, false);
    }

    /// <summary>00625260, 0061B580 (raw), the same in both windows of a ship: the puller to a part of the field, from the left and from below.</summary>
    public readonly void PutAt(EnbRenderObjClass? model, Vector2 part)
    {
        if (Gadget00 is not { } gadget) return; // retail does not ask
        gadget.GetBox(out var box);
        float left = box.Center.X - box.Extent.X, below = box.Center.Y - box.Extent.Y;
        Put(model, in box, (float)((float)(box.Extent.X + box.Extent.X) * part.X) + left, (float)((float)(box.Extent.Y + box.Extent.Y) * part.Y) + below);
    }

    /// <summary>The first half of 00624E50 and 0061B170 (raw), the same in both windows of a ship: where the player drags the puller to, as a part of the field, from the left and from below; it goes
    /// there. False: it is not dragged.</summary>
    public bool Drag(EnbRenderObjClass? model, out Vector2 to)
    {
        to = default;
        if (Gadget00 is not EnbMovingButtonGadget gadget) return false; // retail does not ask
        if (gadget.Pressed64) Drags08 = true;
        if (!gadget.Pressed64 && !gadget.Held65 || !Drags08)
        {
            Drags08 = false;
            return false;
        }
        gadget.GetBox(out var box);
        EnbInputHandlers.GetMousePosition(out float x, out float y);
        x = (float)(x * 640f) - 320f;
        y = 240f - (float)(y * 480f);
        float left = box.Center.X - box.Extent.X, right = box.Extent.X + box.Center.X, below = box.Center.Y - box.Extent.Y, above = box.Extent.Y + box.Center.Y;
        if (x >= right) x = right;
        if (!(x > left)) x = left;
        if (y >= above) y = above;
        if (!(y > below)) y = below;
        Put(model, in box, x, y);
        to = new Vector2((x - left) / (box.Extent.X + box.Extent.X), (y - below) / (box.Extent.Y + box.Extent.Y));
        return true;
    }
}

/// <summary>The choices a part of a person has, with the two arrows beside it (0x24 bytes, 00585B50..00585D10): 0 is none, then as many as there are files with a number. Its texts are on the retail
/// heap. A field of its owner; <see cref="Release"/> gives everything back. Type: +0x24.</summary>
public unsafe struct EnbLooksChoices
{
    /// <summary>+0 / +4: the arrows.</summary>
    public EnbGadget? Arrow00, Arrow04;
    /// <summary>+8: the picture of the chosen one, counted.</summary>
    public EnbRenderObjClass? Picture08;
    /// <summary>+0xC: the models are called so, with a number behind.</summary>
    public byte* Model0C;
    /// <summary>+0x10: the textures, or none: then the models are counted.</summary>
    public byte* Texture10;
    /// <summary>+0x14.</summary>
    public byte* Text14;
    /// <summary>+0x18: the chosen one.</summary>
    public int Chosen18;
    /// <summary>+0x1C: two more digits, "00", stand behind the number of a model.</summary>
    public bool Hundreds1C;
    /// <summary>+0x20: how many there are.</summary>
    public int Count20;

    /// <summary>00585B50(picture, model, texture, text, hundreds) (RET 0x14): the picture counted, the texts copied; an empty one is none.</summary>
    public EnbLooksChoices(EnbRenderObjClass picture, ReadOnlySpan<byte> model, ReadOnlySpan<byte> texture, ReadOnlySpan<byte> text, bool hundreds)
    {
        Hundreds1C = hundreds;
        Picture08 = picture;
        picture.AddRef();
        Model0C = Copy(model);
        Texture10 = Copy(texture);
        Text14 = Copy(text);
    }

    private static byte* Copy(ReadOnlySpan<byte> text)
    {
        if (text.IsEmpty) return null;
        var copy = (byte*)EnbRetailHeap.AllocateMemory((uint)text.Length + 1);
        text.CopyTo(new Span<byte>(copy, text.Length));
        copy[text.Length] = 0;
        return copy;
    }

    /// <summary>00585BF0.</summary>
    public void Release()
    {
        if (Arrow00 is not null) EnbGadget.Destroy(Arrow00);
        Arrow00 = null;
        if (Arrow04 is not null) EnbGadget.Destroy(Arrow04);
        Arrow04 = null;
        Picture08?.ReleaseRef();
        Picture08 = null;
        EnbRetailHeap.FreeMemory(Model0C);
        EnbRetailHeap.FreeMemory(Texture10);
        EnbRetailHeap.FreeMemory(Text14);
        Model0C = Texture10 = Text14 = null;
    }

    /// <summary>00585C90: the next one; after the last comes none.</summary>
    public void Next() => Chosen18 = Count20 <= Chosen18 ? 0 : Chosen18 + 1;

    /// <summary>00585CC0: the one before; before none comes the last.</summary>
    public void Previous() => Chosen18 = Chosen18 < 1 ? Count20 : Chosen18 - 1;

    /// <summary>00585D10: how many there are: 01, 02 and on, until a texture ("%s%02d.tga" 00B7EB88) is the missing one or a model ("%s%02d" 00B7EB74, "%s%02d00" 00B7EB7C) is not there. Every texture asked
    /// for is loaded, as in retail. (A name of more than 63 letters is cut; without end only when every number is there.)</summary>
    public void Count()
    {
        Span<char> name = stackalloc char[0x40];
        int number = 1;
        if (Texture10 is not null)
        {
            for (; ; number++)
            {
                var texture = EnbW3DAssetManager.Instance!.GetTexture(Name(name, Texture10, number, ".tga"), 0, 0, true);
                if (texture is null) break;
                if (!texture.Loaded) texture.LoadForeground();
                bool missing = ReferenceEquals(texture.Surface, texture.Dx8.MissingTexture);                // 0094BAD0
                texture.ReleaseRef();
                if (missing) break;
            }
        }
        else
        {
            for (; ; number++)
            {
                var text = Name(name, Model0C, number, Hundreds1C ? "00" : "");
                bool saved = EnbMeshModelClass.PriGradientFix;
                EnbMeshModelClass.PriGradientFix = true;
                var model = EnbW3DAssetManager.Instance!.CreateRenderObj(text);
                EnbMeshModelClass.PriGradientFix = saved;
                if (model is null) break;
                model.ReleaseRef();
            }
        }
        Count20 = number - 1;
    }

    private static ReadOnlySpan<char> Name(Span<char> to, byte* first, int number, string last)
    {
        int n = 0;
        for (; *first != 0 && n < 0x3F; first++) to[n++] = (char)*first;
        if (number < 10 && n < 0x3F) to[n++] = '0';
        Span<char> digits = stackalloc char[11];
        number.TryFormat(digits, out int length);
        foreach (char c in digits[..length]) if (n < 0x3F) to[n++] = c;
        foreach (char c in last) if (n < 0x3F) to[n++] = c;
        return to[..n];
    }
}

/// <summary>What the windows of a character read off a picture and put on one (00585FD0, 00496C00, 0094E490).</summary>
public static class EnbLooksPicture
{
    /// <summary>00585FD0(camera, point, out) (cdecl): a point of the world on the camera's picture: 1 is its whole width and height, and how deep it lies; nothing nearer than 0.0001
    /// (00AE7840).</summary>
    public static Vector3 Project(EnbCameraClass camera, Vector3 point)
    {
        camera.GetProjectionBounds(out var least, out var most);
        float acrossX = 1f / (most.X - least.X), acrossY = 1f / (most.Y - least.Y);
        var seen = camera.TransformToViewSpace(point);
        float depth = MathF.Abs(seen.Z) > 1e-4f ? seen.Z : 1e-4f;
        float part = 1f / depth;
        return new Vector3(-(float)(seen.X * part) * acrossX, (float)(part * seen.Y) * acrossY, depth);
    }

    /// <summary>00496C00(object, x, y, out) (cdecl): the colour of the object's first texture at this part of its width and height. No materials ("!material" 00B72570, line 0x16D), no texture (00B72568,
    /// 0x16F) or no surface ("!surf" 00B72560, 0x176) are reported (file 00B724F0): black.</summary>
    public static Vector3 GetColour(EnbRenderObjClass palette, float x, float y)
    {
        const uint file = 0x00B724F0;
        var materials = palette.GetMaterialInfo();
        if (materials.IsNull)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B72570, file, 0x16D);
            return default;
        }
        var colour = default(Vector3);
        if ((materials.Textures.Count > 0 ? materials.Textures[0] : null) is not { } texture) EnbRetailReport.ReportFailIfTriggered(0x00B72568, file, 0x16F);
        else
        {
            if (!texture.Loaded) texture.LoadForeground();
            var surface = texture.GetSurfaceLevel(0);
            if (surface == default) EnbRetailReport.ReportFailIfTriggered(0x00B72560, file, 0x176);
            else
            {
                var (_, width, height) = surface.GetDescription();
                colour = surface.GetPixel(unchecked((int)EnbX87.Ftol(width * x)), unchecked((int)EnbX87.Ftol(height * y)));
                surface.ReleaseRef();
            }
        }
        materials.ReleaseRef();
        return colour;
    }
}
