using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What draws the contents of one slot (slot_data_render.cpp; 0x2C bytes, vtable 00AFD810, constructor 006A7B60): the picture of a slot is a mesh in a container; its texture becomes the
/// icon of what is in the slot. Beside it lie a ring over the icon (+0x10) and a mask under it (+0x14), both INV_BLANK01. The items (inv_render.cpp) and the skills (skill_render.cpp) are made from
/// it. Managed: all it holds are counted render objects. Type: +0x2C.</summary>
public unsafe class EnbSlotRenderBase : EnbRefCountClass, IEnbSlotRender
{
    /// <summary>00B91684: slot_data_render.cpp.</summary>
    private protected const uint File = 0x00B91684;
    private const uint NoRobj = 0x00B7200C;

    /// <summary>+8: the list the slot is one of, counted.</summary>
    public IEnbSlotData? Data08 { get; private set; }
    /// <summary>+0xC: the mesh that shows the icon, counted; +0x10 the ring over it; +0x14 the mask under it; +0x18 the container the mesh is in, counted.</summary>
    public EnbRenderObjClass? Mesh0C, Ring10, Mask14, Container18;
    /// <summary>+0x1C: the bone of the container the mesh is on.</summary>
    public int Bone1C;
    /// <summary>+0x20: which slot of the list; -1 none.</summary>
    public int Slot20 { get; private protected set; } = -1;
    /// <summary>+0x24: the texture the mesh came with, counted.</summary>
    public EnbTextureClass? Blank24;
    /// <summary>+0x28 bit 0: in a scene.</summary>
    public bool IsInScene28;

    /// <summary>The gadget of the slot lies on its mesh.</summary>
    public EnbRenderObjClass? Object0C => Mesh0C;

    private static EnbW3DAssetManager Assets => EnbW3DAssetManager.Instance!;

    /// <summary>vt+8 006A7C00(list, mesh) (RET 8; raw): takes the list and the mesh; without a mesh the first part of the container <see cref="GetContainerName"/>, made here. False: no list (reported,
    /// line 0x59), no mesh (0x6E), or a mesh that is in nothing (asserted, 0x83).</summary>
    public virtual bool Init(IEnbSlotData? data, EnbRenderObjClass? mesh)
    {
        data?.AddRef();
        Data08?.ReleaseRef();
        Data08 = data;
        if (data is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A4E8, File, 0x59);
            return false;
        }
        EnbRenderObjClass? made = null;
        if (mesh is null)
        {
            made = Assets.CreateRenderObj(GetContainerName());
            mesh = made?.GetSubObject(0);
            if (mesh is not null) EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(mesh, false);
        }
        else mesh.AddRef();
        mesh?.AddRef();
        Mesh0C?.ReleaseRef();
        Mesh0C = mesh;
        if (mesh is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9167C, File, 0x6E);
            made?.ReleaseRef();
            return false;
        }
        Blank24 = EnbRenderObjFunctions.GetTexture(mesh, 0);
        if (Blank24 is not null) Blank24.AddRef();
        else Blank24 = Assets.GetTexture("BLANK4.TGA", 1, 0, true);
        Container18 = mesh.GetContainer();
        if (Container18 is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x83);
            Bone1C = 0;
        }
        else
        {
            if (made is not null && Container18 != made) EnbRetailReport.ReportAssertionFailure(0x00B91644, File, 0x7D);
            Container18.AddRef();
            Bone1C = Container18.GetSubObjectBoneIndex(mesh);
        }
        Ring10?.ReleaseRef();
        Ring10 = null;
        Ring10 = Assets.CreateRenderObj("inv_blank01");
        if (Ring10 is not null) EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(Ring10, false);
        Mask14?.ReleaseRef();
        Mask14 = null;
        Mask14 = Assets.CreateRenderObj("inv_blank01");
        if (Mask14 is not null)
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(Mask14, false);
            var texture = Assets.GetTexture("icon_mask.tga", 1, 0, true);
            if (texture is not null) EnbClientAvatarObject.ReplaceMaterialTexture(Mask14, texture, 0);
            texture?.ReleaseRef();
        }
        mesh.SetStaticSortLevel(mesh.GetStaticSortLevel() - 1);
        Ring10?.SetStaticSortLevel(mesh.GetStaticSortLevel() + 1);
        Mask14?.SetStaticSortLevel(mesh.GetStaticSortLevel() - 2);
        made?.ReleaseRef();
        mesh.ReleaseRef();
        return Container18 is not null;
    }

    /// <summary>006A80D0 (raw up to the release of the ring): out of the scene if it still is in one (reported, line 0xA4), the mesh with the texture it came with, the ring off, all released.
    /// Not as in retail: without a container the ring is in none; retail reads through the null.</summary>
    protected override void Destruct()
    {
        if (IsInScene28)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B916D8, File, 0xA4);
            RemoveFromScene();
        }
        EnbClientAvatarObject.ReplaceMaterialTexture(Mesh0C, Blank24, 0);
        SetRing(null);
        if (Ring10 is not null) Container18?.RemoveSubObject(Ring10);
        Ring10?.ReleaseRef();
        Ring10 = null;
        Mask14?.ReleaseRef();
        Mask14 = null;
        Blank24?.ReleaseRef();
        Blank24 = null;
        Mesh0C?.ReleaseRef();
        Mesh0C = null;
        Container18?.ReleaseRef();
        Container18 = null;
        Data08?.ReleaseRef();
        Data08 = null;
        Bone1C = 0;
        base.Destruct();
    }

    /// <summary>vt+0xC 006A82F0(text) (RET 4; raw at the end): the slot as the options keep it, "&lt;4/&gt;".</summary>
    public virtual void Save(ref EnbHeapString text)
    {
        text.Erase(0, EnbHeapString.Npos);
        byte* number = stackalloc byte[12];
        Slot20.TryFormat(new Span<byte>(number, 11), out int length, default, System.Globalization.CultureInfo.InvariantCulture);
        number[length] = 0;
        AppendElement(number, ref text);
    }

    /// <summary>006A93E0(value, text) (cdecl): "&lt;value/&gt;" to the end of the text, "&lt;/&gt;" without a value.</summary>
    public static void AppendElement(byte* value, ref EnbHeapString text)
    {
        fixed (byte* open = "<\0"u8, close = "/>\0"u8)
        {
            text.Append(open);
            if (value != null && *value != 0) text.Append(value);
            text.Append(close);
        }
    }

    /// <summary>006A9660(from, value) (cdecl): the value of the element there, and where the text goes on behind it; null: no text (reported, line 0x212), none that begins with "&lt;" (0x213), or
    /// one without its end, which gives all that follows as the value.</summary>
    public static byte* ReadElement(byte* from, ref EnbHeapString value)
    {
        value.Erase(0, EnbHeapString.Npos);
        if (from == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B917E4, File, 0x212);
            return null;
        }
        if (*from != '<')
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B916EC, File, 0x213);
            return null;
        }
        byte* start = from + 1, end = start;
        while (*end != 0 && !(*end == '/' && end[1] == '>')) end++;
        value.Assign(start, (uint)(end - start));
        return *end == 0 ? null : end + 2;
    }

    /// <summary>vt+0x10 006A8430(text) (RET 4): the slot of <see cref="Save"/> again (vt+0x40); where the text goes on. No text: reported (line 0xC4). A text that is no element gives slot 0.</summary>
    public virtual byte* Load(byte* text)
    {
        if (text == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B915A0, File, 0xC4);
            return null;
        }
        EnbHeapString value = default;
        value.Construct();
        byte* rest = ReadElement(text, ref value);
        int slot = EnbCrtCType.Installed.Atoi(new ReadOnlySpan<byte>(value.CStr(), (int)value.Length), 0);
        SetSlot(slot);
        value.Destruct();
        return rest;
    }

    /// <summary>vt+0x28 006A8610(text) (RET 4; raw at the end): no text, no tooltip of its own.</summary>
    public virtual byte* GetTooltip(ref EnbHeapString text)
    {
        text.Erase(0, EnbHeapString.Npos);
        return null;
    }

    /// <summary>vt+0x2C 006A87A0(anew) (RET 4; raw): anew, the icon of the slot (vt+0x34) on the mesh, in its colour (vt+0x38); in an empty one (-1) the picture for that (vt+0x4C). Without either the
    /// texture the mesh came with, and the ring off.</summary>
    public virtual void Step(bool anew)
    {
        if (!anew) return;
        EnbTextureClass? texture = null;
        if (Slot20 == -1)
        {
            string? name = GetEmptyTextureName();
            if (!string.IsNullOrEmpty(name)) texture = Assets.GetTexture(name, 1, 0, true);
        }
        else
        {
            texture = GetIcon();
            Vector3 colour = default;
            if (GetColour(ref colour)) EnbEffectMaterials.SetEmissiveRecursive(Mesh0C, colour.X, colour.Y, colour.Z);
        }
        if (texture is not null) EnbClientAvatarObject.ReplaceMaterialTexture(Mesh0C, texture, 0);
        else
        {
            EnbClientAvatarObject.ReplaceMaterialTexture(Mesh0C, Blank24, 0);
            if (Ring10 is not null) Container18?.RemoveSubObject(Ring10);
        }
        texture?.ReleaseRef();
    }

    /// <summary>vt+0x30 006A89A0(level) (RET 4; raw; it answers the level): the mesh one below that in the order of drawing, its parts the same (00496730).</summary>
    public virtual void Slot30(uint value) => EnbRenderObjFunctions.SetSortLevel(Mesh0C, (int)value - 1, false);

    /// <summary>vt+0x34 006A7BB0: the icon of the slot, counted for the caller; none here.</summary>
    protected virtual EnbTextureClass? GetIcon() => null;

    /// <summary>vt+0x38 0068B490 (RET 4).</summary>
    public virtual bool GetColour(ref Vector3 colour) => false;

    /// <summary>vt+0x3C 0068B4B0.</summary>
    public virtual void OnPress() { }

    /// <summary>vt+0x40 006A8730(slot) (RET 4; raw).</summary>
    public virtual void SetSlot(int slot)
    {
        Slot20 = slot;
        Step(true);
    }

    /// <summary>vt+0x44 006A8760(other) (RET 4; raw): the slot of another one; none is reported (line 0xDB).</summary>
    public virtual void SetSlotOf(IEnbSlotRender? other)
    {
        if (other is null) EnbRetailReport.ReportFailIfTriggered(0x00B8A41C, File, 0xDB);
        else SetSlot(other.Slot20);
    }

    /// <summary>vt+0x48 0068B4D0: "InvItem" (00B900B8), what <see cref="Init"/> makes when it gets no mesh.</summary>
    protected virtual string GetContainerName() => "InvItem";

    /// <summary>vt+0x4C 006A8980: "item_dark.TGA" (00B91708).</summary>
    protected virtual string? GetEmptyTextureName() => "item_dark.TGA";

    /// <summary>006A8A40(texture) (thunk 00409E3A, RET 4; raw): the ring with that texture over the icon; null: no ring.</summary>
    public void SetRing(EnbTextureClass? texture)
    {
        if (Ring10 is null || Container18 is null) return;
        Container18.RemoveSubObject(Ring10);
        if (texture is null || Mesh0C is null) return;
        EnbClientAvatarObject.ReplaceMaterialTexture(Ring10, texture, 0);
        Container18.AddSubObjectToBone(Ring10, Bone1C);
    }

    /// <summary>006A8AB0(on) (RET 4; raw): the mask under the icon. One that is there already is reported (line 0x123).</summary>
    public void SetMask(bool on)
    {
        if (Mask14 is null || Container18 is null) return;
        if (!on) Container18.RemoveSubObject(Mask14);
        else if (Mask14.GetContainer() is not null) EnbRetailReport.ReportFailIfTriggered(0x00B91718, File, 0x123);
        else Container18.AddSubObjectToBone(Mask14, Bone1C);
    }

    /// <summary>006A8B60(scene) (thunk 00412189, RET 4; raw): the container into the scene, then vt+0x2C(1). Reported: no scene (line 0x134), no container (0x137); asserted, and done all the same: it is in one
    /// already (0x139, 0x13A).</summary>
    public void AddToScene(IEnbSceneClass scene)
    {
        if (scene is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7960C, File, 0x134);
            return;
        }
        if (Container18 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRobj, File, 0x137);
            return;
        }
        if (IsInScene28) EnbRetailReport.ReportAssertionFailure(0x00B91750, File, 0x139);
        if (Container18.PeekScene() is not null) EnbRetailReport.ReportAssertionFailure(0x00B91738, File, 0x13A);
        Container18.AddToScene(scene);
        IsInScene28 = true;
        Step(true);
    }

    /// <summary>006A8C40 (thunk 0040B839; raw): out of it again.</summary>
    public void RemoveFromScene()
    {
        if (!IsInScene28) return;
        if (Container18 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRobj, File, 0x145);
            return;
        }
        if (Container18.PeekScene() is null) EnbRetailReport.ReportAssertionFailure(0x00B916C0, File, 0x147);
        Container18.RemoveFromScene();
        IsInScene28 = false;
    }

    /// <summary>006A8CC0(place) (thunk 004140AB, RET 4; raw).</summary>
    public void SetPosition(Vector3 place)
    {
        if (Container18 is null) EnbRetailReport.ReportFailIfTriggered(NoRobj, File, 0x151);
        else Container18.SetPosition(place);
    }

    /// <summary>006A8EC0 (thunk 0040381E; raw): the ring out of its scene and let go.</summary>
    public void DropObject10()
    {
        if (Ring10 is null) return;
        Ring10.RemoveFromScene();
        Ring10.ReleaseRef();
        Ring10 = null;
    }

    /// <summary>006A8F00(object) (RET 4; raw): another picture on the mesh's bone, one below the mesh in the order of drawing. Reported: none (line 0x192), no container (0x195); asserted: it is in another
    /// container (0x19B).</summary>
    public void Attach(EnbRenderObjClass? robj)
    {
        if (robj is null) EnbRetailReport.ReportFailIfTriggered(NoRobj, File, 0x192);
        else if (Container18 is null) EnbRetailReport.ReportFailIfTriggered(0x00B917B8, File, 0x195);
        else if (robj.GetContainer() is null)
        {
            Container18.AddSubObjectToBone(robj, Bone1C);
            robj.SetStaticSortLevel(Mesh0C!.GetStaticSortLevel() - 1);
        }
        else if (robj.GetContainer() != Container18) EnbRetailReport.ReportAssertionFailure(0x00B9178C, File, 0x19B);
    }

    /// <summary>006A8FE0(object) (RET 4; raw): off again; one that is in nothing already: nothing. Reported: none (line 0x1AD), no container (0x1B4), in another one (0x1B6).</summary>
    public void Detach(EnbRenderObjClass? robj)
    {
        if (robj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRobj, File, 0x1AD);
            return;
        }
        var container = robj.GetContainer();
        if (container is null) return;
        if (Container18 is null) EnbRetailReport.ReportFailIfTriggered(0x00B91768, File, 0x1B4);
        else if (container != Container18) EnbRetailReport.ReportFailIfTriggered(0x00B917C8, File, 0x1B6);
        else Container18.RemoveSubObject(robj);
    }
}
