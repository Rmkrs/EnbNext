using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A layer of the screen (0x24 bytes, vtable 00B12190): a scene, the camera it is drawn with and how the screen is cleared before it. +4 and
/// +8 link it in a list of layers, which no gadget's is in. Never copied with =; the two counted parts go with <see cref="Assign"/> and <see
/// cref="Release"/>. Type: +0x24.</summary>
public struct EnbRenderLayer
{
    /// <summary>+0xC / +0xD: the colour and the depth are cleared.</summary>
    public bool Clear0C, ClearDepth0D;
    /// <summary>+0x10..+0x18: the colour.</summary>
    public Vector3 Colour10;
    /// <summary>+0x1C, counted.</summary>
    public IEnbSceneClass? Scene1C;
    /// <summary>+0x20, counted.</summary>
    public EnbCameraClass? Camera20;

    /// <summary>00967880: no scene, no camera, the depth cleared.</summary>
    public EnbRenderLayer() => ClearDepth0D = true;

    /// <summary>00967B60(layer) (RET 4; and 00967930, the copy constructor): the camera, the scene, then the rest.</summary>
    public void Assign(in EnbRenderLayer from)
    {
        var camera = from.Camera20;
        Camera20?.ReleaseRef();
        Camera20 = camera;
        camera?.AddRef();
        var scene = from.Scene1C;
        Scene1C?.ReleaseRef();
        Scene1C = scene;
        scene?.AddRef();
        (Clear0C, ClearDepth0D, Colour10) = (from.Clear0C, from.ClearDepth0D, from.Colour10);
    }

    /// <summary>00967AC0(scene) (RET 4): the old one released, then the new one counted.</summary>
    public void SetScene(IEnbSceneClass? scene)
    {
        Scene1C?.ReleaseRef();
        Scene1C = scene;
        scene?.AddRef();
    }

    /// <summary>00967B10(camera) (RET 4): the same.</summary>
    public void SetCamera(EnbCameraClass? camera)
    {
        Camera20?.ReleaseRef();
        Camera20 = camera;
        camera?.AddRef();
    }

    /// <summary>00967A50, the destructor: the scene, then the camera.</summary>
    public void Release()
    {
        Scene1C?.ReleaseRef();
        Scene1C = null;
        Camera20?.ReleaseRef();
        Camera20 = null;
    }
}

/// <summary>A gadget that is a render object (0x60 bytes, vtable 00AFAAA0, 41 slots; gd_robj.cpp): the base of the sliders, the buttons, the text
/// editor and most others. While it is in a list its object is in the layer's scene. It can be dimmed (the emissive colour of its materials 0.35
/// and the text in its active colour) and hidden. Managed: the object and the text are counted render objects. Type: +0x60.</summary>
public class EnbRenderObjectGadget : EnbGadget
{
    /// <summary>00B8D374: gd_robj.cpp.</summary>
    private const uint File = 0x00B8D374;
    private const byte Dimmed = 1, Shown = 2, Hidden = 4, Flashes = 8;

    /// <summary>+0x30: the object.</summary>
    public EnbRenderObjClass? Object30;
    /// <summary>+0x34: its text, or none.</summary>
    public EnbInterfaceTextElementRenderObj? Text34;
    /// <summary>+0x38: the layer the object goes into.</summary>
    public EnbRenderLayer Layer38 = new();
    /// <summary>+0x5C: 1 dimmed, 2 in the layer's scene, 4 hidden, 8 it can flash.</summary>
    public byte Flags5C = Flashes;

    /// <summary>0066BEC0(object, events) (thunk 00403BF7, RET 8): no layer yet.</summary>
    public EnbRenderObjectGadget(EnbRenderObjClass? robj, uint eventMask) : base(eventMask) => SetObjectHere(robj, false);

    /// <summary>0066BDF0(object, layer, events) (thunk 00404584, RET 0xC).</summary>
    public EnbRenderObjectGadget(EnbRenderObjClass? robj, in EnbRenderLayer layer, uint eventMask) : base(eventMask)
    {
        Layer38.Assign(in layer);
        SetObjectHere(robj, false);
    }

    /// <summary>vt+0 0066BE90 -&gt; 0066BF60: no object (the slots are this class's own again by then), the text, the layer, the base's.</summary>
    protected override void Destruct()
    {
        SetObjectHere(null, true);
        Text34?.ReleaseRef();
        Text34 = null;
        Layer38.Release();
        base.Destruct();
    }

    /// <summary>vt+8 0051AD20.</summary>
    public override EnbRenderObjectGadget AsRenderObjectGadget() => this;

    /// <summary>vt+0x24 0066C530(position, frame, with arrows) (RET 0xC): the object and its place (0 without one); none when it does not flash. The
    /// frame stays as it is.</summary>
    public override EnbRenderObjClass? GetFlashObject(ref Vector3 position, ref float frame, bool arrows)
    {
        if ((Flags5C & Flashes) == 0) return null;
        position = default;
        if (Object30 is null) return null;
        Object30.ValidateTransform();
        position = new Vector3(Object30.Transform.M14, Object30.Transform.M24, Object30.Transform.M34);
        return Object30;
    }

    /// <summary>vt+0x28 0066C5B0(layer) (RET 4): this layer; an object that is shown changes over.</summary>
    public override void SetView(ref readonly EnbRenderLayer layer)
    {
        bool shown = (Flags5C & Shown) != 0;
        if (shown) RemoveFromLayer();
        Layer38.Assign(in layer);
        if (shown) AddToLayer();
    }

    /// <summary>vt+0x30 0066C4C0(x, y) (RET 8): the ray through the point hits the object (00496960), one that is not hidden and is in a
    /// scene.</summary>
    public override bool HitTest(float x, float y)
        => Object30 is { } robj && !robj.IsHidden() && robj.PeekScene() is not null
            && EnbRenderObjFunctions.IsUnderScreenPoint(robj, x, y, Layer38.Scene1C, Layer38.Camera20);

    /// <summary>vt+0x54 0066C660(manager, group) (RET 8): shown, then the base's.</summary>
    public override void AddToList(EnbGadgetListManager? manager, nuint group)
    {
        AddToLayer();
        base.AddToList(manager, group);
    }

    /// <summary>vt+0x58 0066C690(manager) (RET 4): taken out of the scene, then the base's.</summary>
    public override void RemoveFromList(EnbGadgetListManager? manager)
    {
        RemoveFromLayer();
        base.RemoveFromList(manager);
    }

    /// <summary>vt+0x64 0066C7D0(box) (RET 4): the object's (vt+0xF4). None: asserted ("RObj" 00B821B8, line 0xFA) and the base's.</summary>
    public override void GetBox(out EnbAABoxClass box)
    {
        if (Object30 is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B821B8, File, 0xFA);
            base.GetBox(out box);
        }
        else box = Object30.GetBoundingBox();
    }

    // ---- the slots this class adds ----

    /// <summary>vt+0x74 0066C5F0: the object into the layer's scene.</summary>
    public virtual void AddToLayer()
    {
        if (Object30 is null) return;
        Flags5C |= Shown;
        Object30.AddToScene(Layer38.Scene1C!);
    }

    /// <summary>vt+0x78 0066C630: the flash ends, the object out of its scene.</summary>
    public virtual void RemoveFromLayer() => RemoveFromLayerHere();

    private void RemoveFromLayerHere()
    {
        StopFlash();
        if (Object30 is null) return;
        Flags5C &= unchecked((byte)~Shown);
        Object30.RemoveFromScene();
    }

    /// <summary>vt+0x7C 0051AD40(bar) (RET 4): it lies in the shortcut bar from now on.</summary>
    public virtual void SetShortcutOwner(IEnbShortcutOwner? owner) { }
    /// <summary>vt+0x80 0051AD60(bar) (RET 4): it does no more.</summary>
    public virtual void ClearShortcutOwner(IEnbShortcutOwner? owner) { }
    /// <summary>vt+0x84 0051AD80(shortcut) (RET 4): once a frame for a gadget that a place of the shortcut bar stands for (0066CB50).</summary>
    public virtual void StepShortcut(EnbShortcutGadget? shortcut) { }
    /// <summary>vt+0x88 0051ADA0.</summary>
    public virtual bool Slot88() => false;

    /// <summary>vt+0x8C 0066C3F0(on) (RET 4): the object and the text hidden or not (vt+0x184); nothing when it is so already.</summary>
    public virtual void SetHidden(bool on) => SetHiddenHere(on);

    private void SetHiddenHere(bool on)
    {
        if ((Flags5C & Hidden) != 0 == on) return;
        Object30?.SetHidden(on);
        Text34?.SetHidden(on);
        Flags5C = (byte)(on ? Flags5C | Hidden : Flags5C & ~Hidden);
    }

    /// <summary>vt+0x90 0066C470(texture) (RET 4): the object's first texture (00495FD0).</summary>
    public virtual void SetTexture(EnbTextureClass? texture) => EnbClientAvatarObject.ReplaceMaterialTexture(Object30, texture, 0);

    /// <summary>vt+0x94 0066C000(object) (RET 4): the old object is made plain, taken out of the scene and shown again before it is released; the new
    /// one gets what the old one had. The same object: nothing.</summary>
    public virtual void SetObject(EnbRenderObjClass? robj) => SetObjectHere(robj, false);

    /// <summary>0066C000 itself. At the end of an object the slots are this class's (<paramref name="own"/>).</summary>
    private void SetObjectHere(EnbRenderObjClass? robj, bool own)
    {
        if (robj == Object30) return;
        byte flags = Flags5C;
        if (Object30 is not null)
        {
            if ((flags & Dimmed) != 0 && (Flags2C & 0x400) == 0)
            {
                Paint(own ? Vector3.One : GetPlainColour(), false);
                Flags5C &= unchecked((byte)~Dimmed);
            }
            if ((flags & Shown) != 0)
            {
                if (own) RemoveFromLayerHere();
                else RemoveFromLayer();
            }
            if ((flags & Hidden) != 0)
            {
                if (own) SetHiddenHere(false);
                else SetHidden(false);
            }
            Object30?.ReleaseRef();
            Object30 = null;
        }
        if (robj is null) return;
        Object30 = robj;
        robj.AddRef();
        if ((flags & Dimmed) != 0 && (Flags2C & 0x400) == 0 && (Flags5C & Dimmed) == 0)
        {
            Paint(GetDimColour(), true);
            Flags5C |= Dimmed;
        }
        if ((flags & Shown) != 0) AddToLayer();
        if ((flags & Hidden) != 0) SetHidden(true);
    }

    // The colour is asked for first; the flag 0x400 is looked at again before it is used.
    private void Paint(Vector3 colour, bool active)
    {
        SetEmissive(colour);
        Text34?.SetActiveColour(active);
    }

    /// <summary>vt+0x98 0066C1E0(text) (RET 4).</summary>
    public virtual void SetTextElement(EnbInterfaceTextElementRenderObj? text)
    {
        text?.AddRef();
        Text34?.ReleaseRef();
        Text34 = text;
    }

    /// <summary>vt+0x9C 0066C860(colour) (RET 4): 0.35 each.</summary>
    public virtual Vector3 GetDimColour() => new(0.35f);
    /// <summary>vt+0xA0 0066C890(colour) (RET 4): 1 each.</summary>
    public virtual Vector3 GetPlainColour() => Vector3.One;

    // ---- the functions ----

    /// <summary>0066C2D0 (thunk 00401708): dimmed; nothing with the flag 0x400 or when it is already.</summary>
    public void Dim()
    {
        if ((Flags2C & 0x400) != 0 || (Flags5C & Dimmed) != 0) return;
        Paint(GetDimColour(), true);
        Flags5C |= Dimmed;
    }

    /// <summary>0066C360 (thunk 0040B7A3): plain again.</summary>
    public void Undim()
    {
        if ((Flags2C & 0x400) != 0 || (Flags5C & Dimmed) == 0) return;
        Paint(GetPlainColour(), false);
        Flags5C &= unchecked((byte)~Dimmed);
    }

    /// <summary>0066C260(colour) (RET 4) and 0066C220(r, g, b) (RET 0xC): the emissive colour of the object's materials (00496110), not with
    /// the flag 0x400.</summary>
    public void SetEmissive(Vector3 colour)
    {
        if ((Flags2C & 0x400) == 0) EnbEffectMaterials.SetEmissiveRecursive(Object30, colour.X, colour.Y, colour.Z);
    }

    /// <summary>0066C2A0(opacity) (RET 4): of the object's materials (00496240).</summary>
    public void SetOpacity(float opacity) => EnbEffectMaterials.SetOpacityRecursive(Object30, opacity);

    /// <summary>0066C4A0: the object's first texture, not counted.</summary>
    public EnbTextureClass? GetTexture() => EnbRenderObjFunctions.GetTexture(Object30, 0);

    /// <summary>0066C6C0: the object's transform (vt+0x4C first), without one the identity 00BE5FC0.</summary>
    public EnbMatrix3D GetTransform()
    {
        if (Object30 is null) return EnbMatrix3D.Identity;
        Object30.ValidateTransform();
        return Object30.Transform;
    }
}
