using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a name on the star map belongs to: its style in fc_radar.ini, its layer, and whether it blinks (the switch at 007C32B3).</summary>
public enum EnbStarMapLabelKind
{
    /// <summary>"RADAR_GROUP": the player, or one of the group.</summary>
    Group = 0,
    /// <summary>"RADAR_PLAYER": another player.</summary>
    Player = 1,
    /// <summary>"RADAR_OBJECT": anything else.</summary>
    Object = 2,
    /// <summary>"RADAR_JUMPSTART": a ship that calls for help.</summary>
    CallsForHelp = 3,
    /// <summary>"RADAR_NAME": the target, or what is under the mouse.</summary>
    Chosen = 4,
}

/// <summary>A name that goes with an icon of the star map (0x1C bytes; starmap_pip.cpp, ConstructStarMapObjectLabelBinding 007C3220, 007C3720, 007C3830, 007C3A90). <para>Managed:
/// it counts the scene and its text. Its name is on the retail heap.</para></summary>
public sealed unsafe class EnbStarMapObjectLabel
{
    private static readonly byte[] s_file = "fc_radar.ini\0"u8.ToArray(); // 00B79260
    private static readonly byte* s_unknown = EnbInternedText.Intern("Unknown"u8); // 00B74C2C

    /// <summary>+0: the object, 0: none.</summary>
    public uint ObjectId00 { get; private set; }

    /// <summary>+4, counted.</summary>
    internal EnbInterfaceTextElementRenderObj Text04 { get; private set; }

    /// <summary>+8, counted.</summary>
    private readonly EnbSimpleSceneClass _scene08;

    /// <summary>+0xC: the name it was made for, shown while the object says "Unknown".</summary>
    private EnbHeapString _name0C;

    /// <summary>Not in the original client: the map of the Modern UI, which says where a name stands.</summary>
    internal EnbStarMapPip? Map;

    /// <summary>Not in the original client: words behind the name.</summary>
    internal byte[]? Behind;

    /// <summary>Not in the original client: the place on the map lies in the name; how far that is from its icon.</summary>
    internal bool Covers(Vector2 at, out float distance)
    {
        distance = 0f;
        if (ObjectId00 == 0 || Text04.PeekScene() is null || Text04.IsHidden()) return false;
        var box = default(EnbAABoxClass);
        Text04.GetObjectBox(ref box);
        Text04.GetTextPlace(out var place);
        if (Math.Abs(at.X - place.X - box.Center.X) > box.Extent.X || Math.Abs(at.Y - place.Y - box.Center.Y) > box.Extent.Y) return false;
        Text04.ValidateTransform();
        distance = Vector2.Distance(at, new(Text04.Transform.M14, Text04.Transform.M24));
        return true;
    }

    /// <summary>007C3220(scene, under the mouse, kind) (RET 0xC). <paramref name="underMouse"/> is asked with <see cref="EnbStarMapLabelKind.Chosen"/> alone: the target lies over it and has the colour of an active text.</summary>
    public EnbStarMapObjectLabel(EnbSimpleSceneClass scene, bool underMouse, EnbStarMapLabelKind kind)
    {
        scene.AddRef();
        _scene08 = scene;
        _name0C.Construct();
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, s_file);
        var style = kind switch
        {
            EnbStarMapLabelKind.Group => "RADAR_GROUP\0"u8,
            EnbStarMapLabelKind.Player => "RADAR_PLAYER\0"u8,
            EnbStarMapLabelKind.Object => "RADAR_OBJECT\0"u8,
            EnbStarMapLabelKind.CallsForHelp => "RADAR_JUMPSTART\0"u8,
            _ => "RADAR_NAME\0"u8,
        };
        Text04 = new EnbInterfaceTextElementRenderObj(style, null, default);
        switch (kind)
        {
            case EnbStarMapLabelKind.Group: Text04.SetStaticSortLevel(4); break;
            case EnbStarMapLabelKind.Player: Text04.SetStaticSortLevel(5); break;
            case EnbStarMapLabelKind.Object: Text04.SetStaticSortLevel(6); break;
            case EnbStarMapLabelKind.CallsForHelp:
                Text04.SetStaticSortLevel(3);
                Text04.SetBlinking(true);
                break;
            default:
                Text04.SetStaticSortLevel(underMouse ? 1 : 2);
                Text04.SetActiveColour(!underMouse);
                break;
        }
    }

    /// <summary>007C3720.</summary>
    public void Destroy()
    {
        Text04.RemoveFromScene();
        Text04.ReleaseRef();
        Text04 = null!;
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, s_file);
        _name0C.Destruct();
        _scene08.ReleaseRef();
    }

    /// <summary>007C25B0(name) (RET 0x10).</summary>
    public void SetName(ref readonly EnbHeapString name) => _name0C.Assign(in name);

    /// <summary>StarMapLabelBindingSetScreenBounds 007C3A90(left, top, right, bottom) (RET 0x10): the text stays within them.</summary>
    public void SetBounds(int left, int top, int right, int bottom) => Text04.SetScreenBounds(left, top, right, bottom);

    /// <summary>StarMapObjectLabelBindingSetObject 007C3830(object) (RET 4), once a frame: its name, when that is another, where its icon is. One that is not on the star map has none; no object: none.</summary>
    public void SetObject(EnbClientGameObject? obj)
    {
        if (obj == null)
        {
            if (ObjectId00 == 0) return;
            ObjectId00 = 0;
            Text04.RemoveFromScene();
            return;
        }
        EnbHeapString name = default;
        name.Construct();
        obj.GetDisplayName(ref name);
        if (Behind is { } behind) fixed (byte* more = behind) name.Append(more);
        if (ObjectId00 != obj.ObjectId || !Text04.Text.Text.SequenceEqual(name.Span))
        {
            ObjectId00 = obj.ObjectId;
            if (name.Compare(s_unknown) == 0 && _name0C.Length != 0) name.Assign(in _name0C);
            Text04.SetTextWidgetText(new ReadOnlySpan<byte>(name.CStr(), (int)name.Length + 1), 0);
            if (Text04.PeekScene() is null) Text04.AddToScene(_scene08);
        }
        name.Destruct();
        if (ObjectId00 == 0) return;
        if (EnbStarMapObjectPresentation.FindOrCreate(obj, false) is { } shown)
        {
            if (Map is { } map) map.PlaceName(Text04, shown);
            else Text04.SetPosition(shown.GetIconPlace());
            return;
        }
        ObjectId00 = 0;
        Text04.RemoveFromScene();
    }
}
