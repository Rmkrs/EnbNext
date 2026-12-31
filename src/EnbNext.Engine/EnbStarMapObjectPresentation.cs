using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The star map's object presentation (starmap*.cpp): its graphics set-up StarMapObjectPresentationInitializeGraphics 007BEF50 draws the object's model into a texture through the icon scene (EnbRObj2Texture) and puts it on a UI
/// element; StarMapObjectPresentationUpdateMapTransform 007BEAD0 places it on the map. Over <see cref="EnbObjectIconData"/> (0x3C bytes, vtable 00B06980): +0x28 the UI element, +0x2C the texture, +0x30 the scale, +0x34 a float, +0x38 a
/// byte; +0x1C, +0x20 and +0x24 are the place 007BE970 was last asked for. It is bound to its object (<see cref="EnbObjectDataMap{T}"/>).</summary>
public class EnbStarMapObjectPresentation : EnbObjectIconData, IEnbHoverMarker
{
    private const uint MapFile = 0x00B9F3A4;

    /// <summary>The star map data of the client's objects: the type's own map of the registry 00BE86E0 (name 00B9E7C8).</summary>
    private static readonly EnbObjectDataMap<EnbStarMapObjectPresentation> s_bound = new();

    /// <summary>How many objects have star map data.</summary>
    internal static int BoundCount => s_bound.Count;

    /// <summary>Without an object and an icon.</summary>
    protected EnbStarMapObjectPresentation() { }

    /// <summary>007BE640(object) (RET 4; raw): the icon of the object's type, and the client is told that the objects have changed (+0x1140).</summary>
    public EnbStarMapObjectPresentation(EnbClientGameObject? obj) : base(obj)
    {
        Field34 = -1f;
        ChangeIcon(IconName(obj));
        obj?.Client?.MarkObjectsChanged(); // 0079D1A0
    }

    /// <summary>GetOrCreateStarMapObjectPresentation 0079D9B0 over 0079EC90 (object, create): the star map data of the object; without any, null, or with <paramref name="create"/> new data bound to it.</summary>
    public static EnbStarMapObjectPresentation? FindOrCreate(EnbClientGameObject obj, bool create)
    {
        if (s_bound.Find(obj.Address) is { } found) return found;
        if (!create) return null;
        var data = new EnbStarMapObjectPresentation(obj);
        s_bound.Bind(obj.Address, data);
        return data;
    }

    /// <summary>0079FF00, the third part of 0079D390: the object's star map data taken out and deleted. Whether there was any.</summary>
    public static bool Delete(uint obj)
    {
        if (s_bound.Take(obj) is not { } data) return false;
        data.Destroy();
        return true;
    }

    /// <summary>ClientObjectTypeToRadarIconAssetName 007BF4C0 (thunk 0041312E; raw): the name of the icon for the type (+0x94) of the object. No object: reported (00B7EAFC, line 0x13D); a type
    /// without an icon: an assertion (00B6F5E0, line 0x156); both have that of a wreck.</summary>
    public static string IconName(EnbClientGameObject? obj)
    {
        if (obj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, MapFile, 0x13D);
            return "m_dead";
        }
        switch (obj.ObjectType)
        {
            case 0: return "m_npc";
            case 1: return "m_pc";
            case 2: return "m_cap";
            case 3: return "m_planet";
            case 4: return "m_item";
            case 9: return "m_misile";
            case 0xA: return "m_nebula";
            case 0xB: return "m_gate";
            case 0xC: return "m_sbase";
            case 0x18: return "m_build";
            case 0x19: return "m_dead";
            case 0x1B: return "m_mine";
            case 0x22 or 0x26: return "m_resrce";
            case 0x23: return "m_drone";
            case 0x25: return "m_deco";
        }
        EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, MapFile, 0x156);
        return "m_dead";
    }

    /// <summary>vt+8, 007BE860(name) (RET 4; raw): the icon, and the picture of the object on level 3.</summary>
    public override void SetIcon(string? name)
    {
        ChangeIcon(name);
        Element?.SetStaticSortLevel(3);
    }

    /// <summary>vt+0x10, 007BE900: the picture and the icon out of their scene; the answer is the icon's.</summary>
    public override bool RemoveFromScene()
    {
        HideElement();
        return RemoveIcon();
    }

    /// <summary>vt+0x14, 007BE940: the picture of the object, counted for the caller, once it is made.</summary>
    public override EnbInterfaceElementRenderObj? GetElement()
    {
        Element?.AddRef();
        return Element;
    }

    /// <summary>StarMapObjectPresentationCalculateMapPlacement 007BE970(asked, place, scene) (RET 0xC; raw), for each object the star map shows: the icon comes into the scene, with the radius of the
    /// object as its scale (+0x30), and has the radar's colour. One the player knows only from afar (navigation data whose +0xC is 0) has the icon "m_unknown" and no picture (+0x38) until it
    /// is known. True when it has to be placed anew: it is new in the scene or its place is another; a place that is no number is not another. No object: asserted (00B9E6AC, line 0x93), and
    /// the scale is 0.</summary>
    public bool Show(in EnbRadarSystemDataCache asked, Vector3 place, IEnbSceneClass scene)
    {
        bool anew = false;
        if (Differs(_place1C.X, place.X) || Differs(_place1C.Y, place.Y) || Differs(_place1C.Z, place.Z))
        {
            anew = true;
            _place1C = place;
        }
        var obj = GetGameObject();
        if (obj is null) EnbRetailReport.ReportAssertionFailure(0x00B9E6AC, MapFile, 0x93);
        if (AddToScene(scene))
        {
            anew = true;
            Scale30 = obj?.GetDistanceRadius() ?? 0f;
        }
        bool isKnown = Field38 == 0, isTold = false;
        unsafe
        {
            var navigation = asked.FindNavigationData();
            if (navigation != null) (isKnown, isTold) = (navigation->ByteC != 0, (navigation->ByteC != 0) != isKnown);
        }
        if (isTold)
        {
            SetIcon(isKnown ? IconName(obj) : "m_unknown");
            obj?.Client?.MarkObjectsChanged();
            Field38 = isKnown ? (byte)0 : (byte)1;
        }
        ShowColour();
        return anew;
    }

    // FCOMP, TEST AH,0x40
    private static bool Differs(float a, float b) => a < b || a > b;

    EnbClientGameObject? IEnbHoverMarker.GetObject() => GetGameObject();
    float IEnbHoverMarker.ScreenX => MapPositionX;
    float IEnbHoverMarker.ScreenY => MapPositionY;
    EnbRenderObjClass? IEnbHoverMarker.GetRenderObject() => GetElement();

    /// <summary>RadarObjectPresentationGetRenderedPosition 007BEF20: where the icon is on the map (00941E60). Without an icon 0, 0, 0, where retail reads through a null pointer.</summary>
    public Vector3 GetIconPlace()
    {
        if (IconRenderObject is not { } icon) return default;
        icon.ValidateTransform();
        return new Vector3(icon.Transform.M14, icon.Transform.M24, icon.Transform.M34);
    }

    /// <summary>vt+4 (1), 007BE750 over 007BE780: the picture and the icon out of their scene, the texture and the picture let go, then what is below.</summary>
    public override void Destroy()
    {
        HideElement();
        RemoveIcon();
        Texture?.ReleaseRef();
        Texture = null;
        Element?.ReleaseRef();
        Element = null;
        base.Destroy();
    }

    /// <summary>+0x28: the UI element (a new 00B069B8 element from 007BEF50), owned by reference.</summary>
    public EnbInterfaceElementRenderObj? Element;
    /// <summary>+0x2C: the model texture 00497700 made, owned by reference.</summary>
    public EnbTextureClass? Texture;
    /// <summary>+0x34: -1.0f after 007BEF50 (StarMapObjectPresentationUpdateMapTransform 007BEAD0 compares its scale
    /// argument with it).</summary>
    public float Field34;
    /// <summary>+0x1C..+0x24: the place in space it was last asked for.</summary>
    private Vector3 _place1C;
    /// <summary>+0x30: the scale 007BEAD0 multiplies its scale argument by.</summary>
    public float Scale30;
    /// <summary>+0x38: set, 007BEAD0 never shows the element (it only takes it out of its scene).</summary>
    public byte Field38;

    /// <summary>00BE8788 (bss, 0 at start): the cached diameter of the "m_pc" glyph 007BF630 computes once.</summary>
    public static float PcGlyphDiameterCache;

    /// <summary>00BE8780 / 00BE8784: the large icon size, 0x100 x 0x100 (written by the static initializer 007BE620).</summary>
    public static int LargeIconWidth = 0x100, LargeIconHeight = 0x100;
    /// <summary>00BE8778 / 00BE877C: the small icon size, 0x80 x 0x80 (written by the static initializer 007BE600).</summary>
    public static int SmallIconWidth = 0x80, SmallIconHeight = 0x80;
    /// <summary>00B9F38C / 00B9F390: the element's polygon and vertex counts, 2 and 4 in client.exe's data (007BEAD0 reads
    /// them too).</summary>
    public static int ElementMaxPolygons = 2, ElementMaxVertices = 4;

    /// <summary>0079B6B0 (thunk 00411432): the float 00B053D0, 75.0f, loaded onto the x87 stack.</summary>
    public static float PreviewScale() => 75.0f;

    /// <summary>FCOS of the double 00AEEA60 (1.5707963705062866, a constant argument): the x87 result as the asm uses
    /// it.</summary>
    private const float RotationCos = -4.371138828673793e-8f;
    /// <summary>FSIN of the double 00AEEA60, stored as a float (007BF0AD): 1.0f.</summary>
    private const float RotationSin = 1.0f;

    /// <summary>StarMapObjectPresentationInitializeGraphics 007BEF50 (fastcall), in the asm order. +0x28 set: nothing. The
    /// object (vt+0) null: ReportAssertionFailure(00B9E6AC, 00B9F3A4, 0x100); its render object (+0xAC) null:
    /// ReportAssertionFailure(00B78C78, 00B9F3A4, 0x102); both return. Else the flag byte = 0, and with
    /// ObjectIsActivePlayerType 0041203F the flag = 007008B0 (HideEngineGlowUnlessOrganic). Validate_Transform (vt+0x4C);
    /// the render object's +0x1C..+0x48 saved; Set_Transform (vt+0x50) of the Z rotation by the x87 FCOS / FSIN of the
    /// double 00AEEA60 (007BEFEB..007BF0ED): rows (c + 0, 0 - s, 0, 0), (s + 0, c - 0, 0, 0), (0 + 0, 0 - 0, 1, 0). The
    /// sphere: flag set: centre 0 and r = (0079B6B0 * 0.70710677f (00AE7968)) * the double 1.5 (00AEEC60), each FMUL
    /// rounded to 24 bits; else the bounding sphere's (vt+0xF0) centre and r = radius * 0.70710677f. The size: the
    /// navigation data of vt+0 (FindOrCreateNavigationTargetMetadata(object, 0)) with its byte +0x14 set: 00BE8780, else
    /// 00BE8778. RObj2Texture 004973E0(size, (0, 0), (0, 0)); +4 = 1, +8 = 4; 00497700(render object, the sphere) through
    /// 0051A6F0 into a temporary: retained, the old +0x2C released (vt+0 at zero), +0x2C = it, the temporary released. A
    /// new 0xF4 element 00976320(00B9F38C, 00B9F390) with the vtables 00B069B8 / 00B069A0 / 00B0699C, through 007BF770
    /// into a temporary: retained, the old +0x28 released, +0x28 = it, the temporary released and cleared. The element's
    /// model (+0x8C) +0x18 &amp;= ~0x10; the element's vt+0x16C(4); +0x34 = -1.0f; the render object's Set_Transform
    /// (vt+0x50) of the saved transform; the RObj2Texture destructor 004976B0.</summary>
    public void InitializeGraphics()
    {
        if (Element is not null) return;
        var obj = GetGameObject();
        if (obj is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B9E6AC, 0x00B9F3A4, 0x100);
            return;
        }
        var robj = obj.RenderObject;
        if (robj is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B78C78, 0x00B9F3A4, 0x102);
            return;
        }
        bool flag = false;
        if (obj.IsActivePlayerType()) flag = obj.HideEngineGlowUnlessOrganic();
        robj.ValidateTransform();
        EnbMatrix3D saved = robj.Transform;
        float zero = 0f;
        float c = RotationCos, s = RotationSin;
        var rotation = new EnbMatrix3D
        {
            M11 = c + zero, M12 = zero - s, M13 = 0f, M14 = 0f,
            M21 = s + zero, M22 = c - zero, M23 = 0f, M24 = 0f,
            M31 = zero + zero, M32 = zero - zero, M33 = 1f, M34 = 0f,
        };
        robj.SetTransform(in rotation);
        var sphere = new EnbSphereClass();
        if (flag)
        {
            float scaled = PreviewScale() * 0.70710677f;
            sphere.Center = System.Numerics.Vector3.Zero;
            sphere.Radius = scaled * 1.5f;
        }
        else
        {
            ref readonly var bounds = ref robj.GetBoundingSphere();
            sphere.Center = bounds.Center;
            sphere.Radius = bounds.Radius * 0.70710677f;
        }
        // FindOrCreateNavigationTargetMetadata (00407482 -> 0079DB20 -> 0079F070)(object, 0).
        bool large;
        unsafe
        {
            var navigation = EnbNavigationData.FindOrCreate(GetGameObject()!.Address, false);
            large = navigation != null && navigation->Byte14 != 0;
        }
        var icon = new EnbRObj2Texture();
        icon.Construct(large ? LargeIconWidth : SmallIconWidth, large ? LargeIconHeight : SmallIconHeight, 0, 0, 0, 0);
        icon.Orthographic = true;
        icon.Format = 4;
        var texture = icon.RenderTextureMap(robj, sphere);
        texture?.AddRef();
        Texture?.ReleaseRef();
        Texture = texture;
        texture?.ReleaseRef();
        EnbInterfaceElementRenderObj? element = new EnbStarMapIconElementRenderObj(ElementMaxPolygons, ElementMaxVertices);
        element.AddRef();
        Element?.ReleaseRef();
        Element = element;
        element.ReleaseRef();
        element = null;
        Element.Model!.Bits &= ~(EnbMeshModelBits)0x10;
        Element.SetStaticSortLevel(4);
        Field34 = -1.0f;
        robj.SetTransform(in saved);
        icon.Destruct();
    }

    /// <summary>007BF630 (thunk 004150F0): with the cache 00BE8788 equal to 0.0 (FCOMP 00AE7244, TEST AH,0x40: equal or
    /// unordered) the asset manager's (DAT_00BFAEE0) Create_Render_Obj vt+0x14("m_pc" 00B9F454, the creator's reference
    /// kept by StorePointerResult 00412797); none: ReportFailIfTriggered("robj" 00B7200C, 00B9F3A4, 0x162) and 0.0
    /// (00AE7244) without caching; else the cache = radius + radius (FADD ST0,ST0) of its bounding sphere (vt+0xF0), the
    /// object released. Returns the cache.</summary>
    public static float PcGlyphDiameter()
    {
        if (PcGlyphDiameterCache == 0f || float.IsNaN(PcGlyphDiameterCache))
        {
            var robj = EnbW3DAssetManager.Instance!.CreateRenderObj("m_pc");
            if (robj is null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B7200C, 0x00B9F3A4, 0x162);
                return 0f;
            }
            float r = robj.GetBoundingSphere().Radius;
            PcGlyphDiameterCache = r + r;
            robj.ReleaseRef();
        }
        return PcGlyphDiameterCache;
    }

    /// <summary>StarMapObjectPresentationUpdateMapTransform 007BEAD0(position, mapPosition, angle, scale, rotateIcon)
    /// (thiscall, RET 0x14; followed instead of the decompile, which misplaces the arguments after the stdcall
    /// ConstructArrayElements 0042F250 (thunk 00410528) of the 3x4 local), in the asm order. The local: rows (1, 0, 0,
    /// position.x), (0, 1, 0, position.y), (0, 0, 1, position.z); rotateIcon set: c = FCOS(angle), s = FSIN(angle) stored as
    /// a float, M11 = 0 + c, M12 = 0 - s, M21 = s + 0, M22 = c - 0, M31 = 0 + 0, M32 = 0 - 0. The icon render object (+0x10,
    /// read without a test) Set_Transform (vt+0x50) of it; +8 / +0xC = mapPosition. +0x38 set, or the "m_pc" diameter
    /// (007BF630) not below 2 * (scale * +0x30) (FCOMP, TEST AH,1: C0 clear): the element (+0x28) in a scene (vt+0x40) is
    /// removed (vt+0x38); return. Else no element: InitializeGraphics 007BEF50 (thunk 00406799); still none: return. Not in
    /// a scene: the element's Add (vt+0x34) of 007BC2E0's scene. scale differing from +0x34 (FCOMP, TEST AH,0x40: equal and
    /// unordered skip): v = scale * +0x30; the rebuild 00976760(00B9F38C, 00B9F390); the texture slot 00976D40(+0x2C, 0, 0);
    /// the model's (+0x8C) pass 0 shader a copy (00497330 through 00402E05) of 00C01180 (0051A650 through 00410AA0); +0xE4 =
    /// +0xEC = 0; vt+0x1D4 / 006B71E0 (thunk 00406ACD) / 00976010: (-v, -v) uv (0, 1), (v, -v) uv (1, 1), (-v, v) uv (0, 0),
    /// (v, v) uv (1, 0); +0xE4 = 0; +0x34 = scale. rotateIcon clear: the local's first two columns rotated by FCOS /
    /// FSIN(angle), per row r0' = r1 * s + c * r0, r1' = r1 * c - s * r0 (each FMUL rounded to 24 bits with the unrounded c
    /// / s, here Math.Cos / Math.Sin). Last the element's Set_Transform (vt+0x50) of the local.</summary>
    public void UpdateMapTransform(in Vector3 position, in Vector2 mapPosition, float angle, float scale, bool rotateIcon)
    {
        float zero = 0f;
        var m = new EnbMatrix3D
        {
            M11 = 1f, M12 = 0f, M13 = 0f, M14 = position.X,
            M21 = 0f, M22 = 1f, M23 = 0f, M24 = position.Y,
            M31 = 0f, M32 = 0f, M33 = 1f, M34 = position.Z,
        };
        if (rotateIcon)
        {
            double c = Math.Cos(angle);
            float s = (float)Math.Sin(angle);
            m.M11 = (float)(zero + c);
            m.M12 = zero - s;
            m.M21 = s + zero;
            m.M22 = (float)(c - zero);
            m.M31 = zero + zero;
            m.M32 = zero - zero;
        }
        IconRenderObject!.SetTransform(in m);
        MapPositionX = mapPosition.X;
        MapPositionY = mapPosition.Y;
        if (Field38 != 0)
        {
            HideElement();
            return;
        }
        float twice = scale * Scale30;
        twice = twice + twice;
        if (PcGlyphDiameter() >= twice)
        {
            HideElement();
            return;
        }
        if (Element is null) InitializeGraphics();
        if (Element is null) return;
        if (Element.PeekScene() is null) Element.AddToScene(IconScene()!);
        if (scale < Field34 || scale > Field34)
        {
            float v = scale * Scale30;
            var element = Element;
            element.Rebuild(ElementMaxPolygons, ElementMaxVertices);
            element.SetTextureSlot(Texture, false, 0);
            EnbInterfaceElementGameHelpers.SetModelShader(element.Model!, EnbTexturedQuadFactory.PresetShaderC01180, 0);
            float n = -v;
            element.FieldE4 = 0;
            element.FieldEC = 0;
            element.SetNextVertexPosition(n, n, 0f);
            EnbInterfaceElementGameHelpers.SetNextVertexUV(element, 0f, 1f, 0);
            element.AppendVertex();
            element.SetNextVertexPosition(v, n, 0f);
            EnbInterfaceElementGameHelpers.SetNextVertexUV(element, 1f, 1f, 0);
            element.AppendVertex();
            element.SetNextVertexPosition(n, v, 0f);
            EnbInterfaceElementGameHelpers.SetNextVertexUV(element, 0f, 0f, 0);
            element.AppendVertex();
            element.SetNextVertexPosition(v, v, 0f);
            EnbInterfaceElementGameHelpers.SetNextVertexUV(element, 1f, 0f, 0);
            element.AppendVertex();
            element.FieldE4 = 0;
            Field34 = scale;
        }
        if (!rotateIcon)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            float r0 = m.M11;
            m.M11 = (float)(m.M12 * s) + (float)(c * r0);
            m.M12 = (float)(m.M12 * c) - (float)(s * r0);
            r0 = m.M21;
            m.M21 = (float)(m.M22 * s) + (float)(r0 * c);
            m.M22 = (float)(m.M22 * c) - (float)(s * r0);
            r0 = m.M31;
            m.M31 = (float)(m.M32 * s) + (float)(r0 * c);
            m.M32 = (float)(m.M32 * c) - (float)(s * r0);
        }
        Element.SetTransform(in m);
    }

    /// <summary>007BEE12..007BEE27: the element (+0x28), when set and in a scene (vt+0x40), removed (vt+0x38).</summary>
    private void HideElement()
    {
        if (Element is { } element && element.PeekScene() is not null) Element.RemoveFromScene();
    }
}
