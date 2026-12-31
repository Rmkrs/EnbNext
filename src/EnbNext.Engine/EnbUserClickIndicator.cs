using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the arrows need of a view (uiview.cpp): its size on the screen and its scene.</summary>
public interface IEnbGadgetView
{
    /// <summary>+0x40 / +0x44, the second pair of 0065B610.</summary>
    Vector2 Size40 { get; }
    /// <summary>vt+0x44: the mouse's picture; none in the base view (00514D50), the client's +0x1274 in a client view (0065B8D0).</summary>
    IEnbInterfaceMouse? GetMouse() => null;
    /// <summary>vt+0x50.</summary>
    IEnbSceneClass? GetScene();
}

/// <summary>The four arrows that close in on a gadget the player shall click (0x3C bytes, user_click_indicator.cpp): the model "hud04a"
/// whose bones T, R, B and L are moved by hand. Managed: its parts are counted render objects. Type: +0x3C.</summary>
public sealed class EnbUserClickIndicator
{
    private const uint File = 0x00B91CA0;

    /// <summary>One arrow (0xC bytes): its bone, its mesh's material info and that one's first vertex material.</summary>
    private struct Arrow
    {
        public int Bone;
        public EnbMaterialInfoClass Info;
        public EnbVertexMaterialClass? Material;
    }

    /// <summary>+0: the model.</summary>
    public EnbRenderObjClass? Model00;
    /// <summary>+4: T, R, B, L.</summary>
    private Arrow _top, _right, _bottom, _left;
    /// <summary>+0x34: how far the arrows stand from the middle.</summary>
    public float Distance34;
    /// <summary>+0x38: they still move.</summary>
    public bool Moving38 = true;

    /// <summary>006B3A90: the model (none: reported, "!Indicator" 00B91C90, line 0x40, and nothing more); each arrow's bone captured, its
    /// materials made its own, the first one counted; the model's transform the identity.</summary>
    public EnbUserClickIndicator()
    {
        Model00 = EnbW3DAssetManager.Instance!.CreateRenderObj("hud04a");
        if (Model00 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B91C90, File, 0x40);
            return;
        }
        Take(ref _top, "T");
        Take(ref _right, "R");
        Take(ref _bottom, "B");
        Take(ref _left, "L");
        Model00.SetTransform(EnbMatrix3D.Identity);
    }

    private void Take(ref Arrow arrow, string name)
    {
        arrow.Bone = Model00!.GetBoneIndex(name);
        Model00.CaptureBone(arrow.Bone);
        var part = Model00.GetSubObjectByName(name)!;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
        arrow.Info = part.GetMaterialInfo();
        arrow.Info!.VertexMaterials[0]?.AddRef();
        arrow.Material = arrow.Info.VertexMaterials[0];
        part.ReleaseRef();
    }

    private void Release(ref Arrow arrow)
    {
        Model00!.ReleaseBone(arrow.Bone);
        if (!arrow.Info.IsNull) arrow.Info.ReleaseRef();
        arrow.Info = default;
        arrow.Material?.ReleaseRef();
        arrow.Material = null;
    }

    /// <summary>006B3C20, the destructor: out of the scene; the bones, materials and the model released. No model: reported (line 0xC1),
    /// and the first bone's release reads through it, as in retail.</summary>
    public void Destroy()
    {
        Hide();
        Release(ref _top);
        Release(ref _right);
        Release(ref _bottom);
        Release(ref _left);
        Model00?.ReleaseRef();
        Model00 = null;
    }

    /// <summary>006B4400: out of its scene; no model: reported (line 0xC1).</summary>
    public void Hide()
    {
        if (Model00 is null) EnbRetailReport.ReportFailIfTriggered(0x00B91C90, File, 0xC1);
        else if (Model00.PeekScene() is not null) Model00.RemoveFromScene();
    }

    /// <summary>006B3D00(view): no model (line 0x68) or no view ("!view" 00B8A79C, line 0x6D): reported, false. The distance =
    /// the larger side of the view * 1.5f; into the view's scene, hidden until the first step; no scene: reported ("!scene"
    /// 00B7960C, line 0x7D), false.</summary>
    public bool Show(IEnbGadgetView? view)
    {
        if (Model00 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B91C90, File, 0x68);
            return false;
        }
        if (Model00.PeekScene() is not null) Model00.RemoveFromScene();
        if (view is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A79C, File, 0x6D);
            return false;
        }
        var size = view.Size40;
        Moving38 = true;
        Distance34 = (size.X > size.Y ? size.X : size.Y) * 1.5f;
        return AddTo(view.GetScene());
    }

    /// <summary>006B3ED0(scene), inline in 006B3D00.</summary>
    public bool AddTo(IEnbSceneClass? scene)
    {
        if (scene is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7960C, File, 0x7D);
            return false;
        }
        if (Model00!.PeekScene() is not null) Model00.RemoveFromScene();
        Model00.AddToScene(scene);
        Model00.SetHidden(true);
        return true;
    }

    /// <summary>006B3F50(sphere) (raw), a frame: the model goes to the sphere's centre; the first time it is shown and turned
    /// by pi/4 about z. The distance goes to 0.8f of the radius by 0.5f a millisecond and the four bones with it; there, the arrows stand and the
    /// model turns by 0.15 degrees a millisecond.</summary>
    public void Step(in EnbSphereClass sphere)
    {
        if (Model00 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B91C90, File, 0x89);
            return;
        }
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        uint elapsed = dx8.TextureClock - dx8.PreviousTextureClock;
        float target = sphere.Radius * 0.8f;
        float step = (float)(elapsed * 0.5);
        float degrees = (float)(elapsed * (double)0.15f);
        Model00.ValidateTransform();
        var m = Model00.Transform;
        m.M14 = sphere.Center.X;
        m.M24 = sphere.Center.Y;
        m.M34 = sphere.Center.Z;
        if (Model00.IsHidden())
        {
            Model00.SetHidden(false);
            double a = BitConverter.UInt64BitsToDouble(0x3FE921FB60000000);
            Turn(ref m, Math.Cos(a), Math.Sin(a));
        }
        float at = Distance34;
        if (at < target || at > target)
        {
            if (at > target)
            {
                float next = at - step;
                if (!(next >= target)) at = target;
                else if (!(next > at)) at = next;
            }
            else
            {
                float next = step + at;
                if (next >= at) at = next > target ? target : next;
            }
            Distance34 = at;
            Move(_top.Bone, 0f, at);
            Move(_right.Bone, at, 0f);
            Move(_left.Bone, -at, 0f);
            Move(_bottom.Bone, 0f, -at);
        }
        else Moving38 = false;
        if (!Moving38)
        {
            float a = degrees * 0.01745329238474369f;
            Turn(ref m, (float)Math.Cos(a), Math.Sin(a));
        }
        Model00.SetTransform(m);
    }

    private void Move(int bone, float x, float y)
    {
        var m = EnbMatrix3D.Identity;
        m.M14 = x;
        m.M24 = y;
        Model00!.ControlBone(bone, m, false);
    }

    /// <summary>The matrix turned about its z axis: the first column c * m1 + m2 * s, the second m2 * c - m1 * s, each
    /// operation rounded to a float.</summary>
    private static void Turn(ref EnbMatrix3D m, double c, double s)
    {
        Turn(ref m.M11, ref m.M12, c, s);
        Turn(ref m.M21, ref m.M22, c, s);
        Turn(ref m.M31, ref m.M32, c, s);
    }

    private static void Turn(ref float a, ref float b, double c, double s)
    {
        float old = a;
        a = (float)(b * s) + (float)(c * old);
        b = (float)(b * c) - (float)(old * s);
    }
}

/// <summary>The interface a window belongs to, as the local interface sort reads it: the key of the layers in the sort
/// list.</summary>
public interface IEnbLocalInterface
{
    /// <summary>+0x48: its view.</summary>
    IEnbGadgetView? View48 { get; }
    /// <summary>+0x74: 0 a layer of its own, 1 the list's base layer (+8), 2 its bottom layer (+0xC).</summary>
    int Layer74 { get; }
}

/// <summary>What has an interface at +0x78: the windows, which give it to their gadgets as the group.</summary>
public interface IEnbLocalInterfaceOwner
{
    /// <summary>+0x78.</summary>
    IEnbLocalInterface? Local78 { get; }
}

/// <summary>The local interface sort (8 bytes on the stack, local_interface_sort.cpp): while it is open, what goes into the
/// scene of a render object or of a window goes into that one's own interface layer.</summary>
public ref struct EnbLocalInterfaceSort
{
    private const uint File = 0x00B92C00;
    /// <summary>+0: the scene's sort list.</summary>
    private EnbUiLayeredSortList? _list;
    /// <summary>+4: the interface that was the list's (counted in retail).</summary>
    private object? _before;
    // Not in retail: who shares one of the two common layers (EnbUiLayeredSortList.Sharing) from before.
    private object? _shares;

    /// <summary>006E1730(object): its scene ("!scene" 00B7960C, line 0x93), which must be an interface view's (Get_Scene_ID 0x10000;
    /// 00B92CB4, line 0x94) with its sort list +0x9C ("!SortList" 00B92C40, line 0x99); the list's interface = the one of the object's layer
    /// (006DC5F0, 006DBC00).</summary>
    public EnbLocalInterfaceSort(EnbRenderObjClass obj)
    {
        var scene = obj.PeekScene();
        if (scene is null) EnbRetailReport.ReportFailIfTriggered(0x00B7960C, File, 0x93);
        else if (scene is not EnbClientUiView view) EnbRetailReport.ReportFailIfTriggered(0x00B92CB4, File, 0x94);
        else if (view.List9C.SortList is not EnbUiLayeredSortList list) EnbRetailReport.ReportFailIfTriggered(0x00B92C40, File, 0x99);
        else
        {
            _list = list;
            _before = list.SetCurrentInterface(list.SelectSubList(obj));
            (_shares, list.Sharing) = (list.Sharing, list.SharerOf(obj)); // what goes in beside it is its window's too
        }
    }

    /// <summary>006E0E80(window) (thunk 0041924F): none, or one without an interface (+0x78): reported (00B8CE08, lines 0x3D and 0x3F). The
    /// interface's view's scene's list (00541800; without one nothing), whose layer becomes the one its +0x74 names; another number is
    /// asserted ("false" 00B6F5E0, line 0x48) and taken as 0.</summary>
    public EnbLocalInterfaceSort(IEnbLocalInterfaceOwner? owner)
    {
        if (owner is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8CE08, File, 0x3D);
            return;
        }
        if (owner.Local78 is not { } local)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8CE08, File, 0x3F);
            return;
        }
        _list = (local.View48?.GetScene() as EnbClientUiView)?.List9C.SortList as EnbUiLayeredSortList;
        if (_list is null) return;
        (_shares, _list.Sharing) = (_list.Sharing, local.Layer74 is 1 or 2 ? local : null);
        switch (local.Layer74)
        {
            case 1:
                _before = _list.SetCurrentToBaseLayer();
                return;
            case 2:
                _before = _list.SetCurrentToBottomLayer();
                return;
            case 0:
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x48);
                break;
        }
        _before = _list.SetCurrentInterface(local);
    }

    private const uint NoList = 0x00B92C40, NoUiScene = 0x00B92C4C;

    /// <summary>What the other constructors do with a list: the top layer (006DBD70) or the bottom one (006DBDE0).</summary>
    private void Select(EnbUiLayeredSortList? list, bool top, int line)
    {
        _list = list;
        if (list is null) EnbRetailReport.ReportFailIfTriggered(NoList, File, line);
        else
        {
            _before = top ? list.SetCurrentToBaseLayer() : list.SetCurrentToBottomLayer();
            (_shares, list.Sharing) = (list.Sharing, null);
        }
    }

    /// <summary>006E1090(list, top) (RET 8): this list; none is reported ("!SortList" 00B92C40, line 0x5B).</summary>
    public EnbLocalInterfaceSort(EnbUiLayeredSortList? list, bool top) => Select(list, top, 0x5B);

    /// <summary>006E1200(the interface's scene, top) (RET 8): its list; no scene is reported ("!ui_scene" 00B92C4C, line 0x64), no list too (line 0x67).</summary>
    public EnbLocalInterfaceSort(EnbClientUiView? scene, bool top)
    {
        if (scene is null) EnbRetailReport.ReportFailIfTriggered(NoUiScene, File, 0x64);
        else Select(scene.List9C.SortList as EnbUiLayeredSortList, top, 0x67);
    }

    /// <summary>006E1390(scene, top) (RET 8): the same for a scene that must be asked what it is (Get_Scene_ID): none reported ("!castable_ui_scene" 00B92C9C, line
    /// 0x71), another kind too (00B92C58, line 0x72), no list too (line 0x77).</summary>
    public EnbLocalInterfaceSort(IEnbSceneClass? scene, bool top)
    {
        if (scene is null) EnbRetailReport.ReportFailIfTriggered(0x00B92C9C, File, 0x71);
        else if (scene is not EnbClientUiView view) EnbRetailReport.ReportFailIfTriggered(0x00B92C58, File, 0x72);
        else Select(view.List9C.SortList as EnbUiLayeredSortList, top, 0x77);
    }

    /// <summary>006E1560(view, top) (RET 8): the view's scene's list; no view is reported ("!uiview" 00B8327C, line 0x82), no scene (line 0x85), no list (line
    /// 0x88).</summary>
    public EnbLocalInterfaceSort(EnbUiView? view, bool top)
    {
        if (view is null) EnbRetailReport.ReportFailIfTriggered(0x00B8327C, File, 0x82);
        else if (view.GetScene() is null) EnbRetailReport.ReportFailIfTriggered(NoUiScene, File, 0x85);
        else Select(view.GetSortList(), top, 0x88);
    }

    /// <summary>006E18B0, the destructor: the interface from before again. None before: the top or bottom layer stays the list's, for it has no interface either (006DBC00).</summary>
    public void Close()
    {
        _list?.SetCurrentInterface(_before);
        if (_list is not null) _list.Sharing = _shares;
        _list = null;
        _before = _shares = null;
    }
}
