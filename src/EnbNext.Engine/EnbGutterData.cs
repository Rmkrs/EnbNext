using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>An object in the gutter, the frame round the picture that shows what lies to the side (gutter_data.cpp 00B9EC38, 0x2C bytes, vtable 00B06068 over <see cref="EnbObjectIconData"/>'s): its icon and,
/// beside it, its name with the level and its guild, when it is the target, under the mouse, or a player in the picture. It is bound to its object (<see cref="EnbObjectDataMap{T}"/>, name of the type
/// 00B9E7A0). 007B5FF0 and 007B61F0 are reached by nothing.</summary>
public sealed unsafe class EnbGutterData : EnbObjectIconData, IEnbHoverMarker
{
    private const uint File = 0x00B9EC38, NoObject = 0x00B7EAFC;

    /// <summary>00B06094: no way is smaller.</summary>
    private const float Least = 0.0176776684820652f;

    /// <summary>00B0608C and 00B06090: the edges of the picture for the icon.</summary>
    private const float NearEdge = 0.0125f, FarEdge = 0.9875f;

    /// <summary>00B9EC7C, with its marks: the name while the object has something else to tell (+0x174 of it).</summary>
    private static ReadOnlySpan<byte> Dots => "\"....................\""u8;

    private static readonly EnbObjectDataMap<EnbGutterData> s_bound = new();

    /// <summary>How many objects have it.</summary>
    internal static int BoundCount => s_bound.Count;

    /// <summary>+0x1C and +0x20, counted: the name and the guild.</summary>
    internal EnbInterfaceTextElementRenderObj? Name1C { get; private set; }
    internal EnbInterfaceTextElementRenderObj? Guild20 { get; private set; }

    /// <summary>+0x24: it was in the picture when it was placed last.</summary>
    private bool _inPicture24;

    /// <summary>Not in the original client: how far it is, below its name.</summary>
    internal EnbInterfaceTextElementRenderObj? OwnDistance { get; private set; }

    // Of Next's own label: that the name is one, whether it speaks and the level in it; when the distance was written; the icon is away; the name is larger than usual.
    private bool _isOwnName, _speaks, _hasNoIcon, _isGrown;
    private int? _level;
    private uint _toldAt;

    /// <summary>Not in the original client: the label says how far it is, so nobody else has to.</summary>
    internal bool TellsDistance => OwnDistance?.PeekScene() is not null;

    bool IEnbHoverMarker.HasIcon => !_hasNoIcon;

    /// <summary>+0x28: the arrows that show the player where to click.</summary>
    internal EnbUserClickIndicator? Arrows28 { get; private set; }

    /// <summary>GutterRadarObjectPresentationCtor 007B4F30(object) (RET 4; raw) over 007BC040 with the model "gutter_icon": the picture of its kind on it. None of that name is reported
    /// ("!icon" 00B91784, line 0x4C).</summary>
    private EnbGutterData(EnbClientGameObject? obj) : base(obj)
    {
        ChangeIcon("gutter_icon");
        var texture = EnbW3DAssetManager.Instance!.GetTexture(IconName(obj), 1, 0, true);
        if (texture is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B91784, File, 0x4C);
            return;
        }
        EnbClientAvatarObject.ReplaceMaterialTexture(IconRenderObject, texture, 0);
        texture.ReleaseRef();
    }

    /// <summary>0079D840 over GetOrCreateGutterRadarPresentation 0079E8B0 (object, create): the data of the object; without any, null, or with <paramref name="create"/> new data bound to it.</summary>
    public static EnbGutterData? FindOrCreate(EnbClientGameObject obj, bool create)
    {
        if (s_bound.Find(obj.Address) is { } found) return found;
        if (!create) return null;
        var data = new EnbGutterData(obj);
        s_bound.Bind(obj.Address, data);
        return data;
    }

    /// <summary>0079FBB0, the second part of 0079D390: the object's data taken out and deleted. Whether there was any.</summary>
    public static bool Delete(uint obj)
    {
        if (s_bound.Take(obj) is not { } data) return false;
        data.Destroy();
        return true;
    }

    /// <summary>vt+4, 007B50A0 over 007B57D0 (raw): the arrows go, the texts and the icon out of their scene, the guild and the name let go.</summary>
    public override void Destroy()
    {
        ShowArrows(false, null);
        HideTexts();
        RemoveIcon();
        Guild20?.ReleaseRef();
        Guild20 = null;
        Name1C?.ReleaseRef();
        Name1C = null;
        OwnDistance?.ReleaseRef();
        OwnDistance = null;
        base.Destroy();
    }

    /// <summary>vt+0x18, 007B58F0(scene) (RET 4; raw): the icon into the scene, and the arrows with it, into the bottom layer. False when it was in one already.</summary>
    public bool Show(IEnbSceneClass scene)
    {
        if (!AddToScene(scene)) return false;
        if (Arrows28 is { } arrows)
        {
            var sort = new EnbLocalInterfaceSort(scene as EnbClientUiView, false);
            arrows.AddTo(scene);
            sort.Close();
        }
        return true;
    }

    /// <summary>vt+0x10, 007B5A60: all of it out of the scene; the answer is the icon's.</summary>
    public override bool RemoveFromScene()
    {
        HideTexts();
        Arrows28?.Hide();
        return RemoveIcon();
    }

    private void HideTexts()
    {
        if (Name1C?.PeekScene() is not null) Name1C.RemoveFromScene();
        if (Guild20?.PeekScene() is not null) Guild20.RemoveFromScene();
        HideDistance();
    }

    private void HideDistance()
    {
        if (OwnDistance?.PeekScene() is not null) OwnDistance.RemoveFromScene();
    }

    /// <summary>vt+0x14, 007B5AD0: the model of the object in the world, counted for the caller. No object: reported (line 0xE6).</summary>
    public override EnbRenderObjClass? GetElement()
    {
        if (GetGameObject() is not { } obj)
        {
            EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0xE6);
            return null;
        }
        obj.RenderObject?.AddRef();
        return obj.RenderObject;
    }

    // What the mouse asks of it (007B7880).
    EnbClientGameObject? IEnbHoverMarker.GetObject() => GetGameObject();
    float IEnbHoverMarker.ScreenX => MapPositionX;
    float IEnbHoverMarker.ScreenY => MapPositionY;
    EnbRenderObjClass? IEnbHoverMarker.GetRenderObject() => GetElement();

    /// <summary>007B5B50(before, choice) (RET 8; raw): what is under the mouse lies over the target, and that over the others; the texts one level over their icon. <paramref name="choice"/> is what
    /// the radar makes of it from now on. No icon: reported ("!Get_Icon_RObj()" 00B9ECA8, line 0xFC).</summary>
    internal void SetChoice(EnbRadarChoice choice)
    {
        if (IconRenderObject is not { } icon)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9ECA8, File, 0xFC);
            return;
        }
        int level = IconSortLevel;
        if (choice == EnbRadarChoice.UnderMouse) level -= 4;
        else if (choice == EnbRadarChoice.Target) level -= 2;
        icon.SetStaticSortLevel(level);
        Name1C?.SetStaticSortLevel(level - 1);
        Guild20?.SetStaticSortLevel(level - 1);
    }

    /// <summary>007B6040(on, view) (RET 8; raw): the arrows that show where to click, new ones each time (packet ClickIndicator, 007393D0, with the main view), or none. No view is reported
    /// ("!view" 00B8A79C, line 0x16B). False when they are asked for and do not come.</summary>
    public bool ShowArrows(bool on, IEnbGadgetView? view)
    {
        Arrows28?.Destroy();
        Arrows28 = null;
        if (!on) return true;
        if (view is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A79C, File, 0x16B);
            return false;
        }
        Arrows28 = new EnbUserClickIndicator();
        if (Arrows28.Show(view)) return true;
        ShowArrows(false, null);
        return false;
    }

    /// <summary>007B6170(place, size) (RET 8; raw): the arrows go to the icon.</summary>
    public void StepArrows(Vector2 place, float size)
        => Arrows28?.Step(new EnbSphereClass { Center = new Vector3(place.X * 640f - 320f, place.Y * -480f + 240f, 0f), Radius = size * 640f });

    /// <summary>007B5BF0(place, size, in the picture, scene, scale) (RET 0x14; raw): the icon is shown at that place, 0..1 of the picture. In the picture it lies beside the object, away from the middle, by as
    /// much as the object is large there, between <see cref="Least"/> and 0.15, and not over the edge. With a scale of 0 to 1 it has that one, of 0.1 at least. Answers how far it lies from the place.</summary>
    public float Place(Vector2 place, float size, bool inPicture, IEnbSceneClass scene, float scale)
    {
        Show(scene);
        float x = place.X, y = place.Y, away = Least;
        _inPicture24 = inPicture;
        if (inPicture)
        {
            away = size - Least;
            if (!(away > Least)) away = Least;
            float dx = x - 0.5f, dy = y - 0.5f, square = dy * dy + dx * dx;
            if (square != 0f && !float.IsNaN(square))
            {
                float inverse = EnbCollisionMath.InvSqrt(square);
                dx = inverse * dx;
                dy = inverse * dy;
            }
            if (away > 0.15f) away = 0.15f;
            if (away + place.X > FarEdge) away = FarEdge - place.X;
            else if (!(place.X - away >= NearEdge)) away = place.X - NearEdge;
            if (away + place.Y > FarEdge) away = FarEdge - place.Y;
            else if (!(place.Y - away >= NearEdge)) away = place.Y - NearEdge;
            x = dx * away + place.X;
            y = dy * away + place.Y;
        }
        (MapPositionX, MapPositionY) = (x, y);
        if (IconRenderObject is { } icon)
        {
            icon.SetPosition(new Vector3(x * 640f - 320f, y * -480f + 240f, 0f));
            if (scale >= 0f && !(scale > 1f))
            {
                icon.ValidateTransform();
                if (0.1f > scale) scale = 0.1f;
                icon.SetTransform(new EnbMatrix3D { M11 = scale, M14 = icon.Transform.M14, M22 = scale, M24 = icon.Transform.M24, M33 = scale, M34 = icon.Transform.M34 });
            }
        }
        ShowTexts();
        return away;
    }

    // 6D47C0 with "RADAR_NAME" (00B9EC98) and 51C600: a text without an owner.
    private static EnbInterfaceTextElementRenderObj MakeText(ref EnbHeapString text) => new("RADAR_NAME\0"u8, null, new ReadOnlySpan<byte>(text.CStr(), (int)text.Length + 1));

    private static void SetText(EnbInterfaceTextElementRenderObj to, ref EnbHeapString text) => to.SetTextWidgetText(new ReadOnlySpan<byte>(text.CStr(), (int)text.Length + 1), 0);

    private static void SetColour(EnbInterfaceTextElementRenderObj text, Vector3 colour)
    {
        text.Colour494 = new Vector4(colour, text.Colour494.W);
        text.Colour4A4 = text.Colour494;
    }

    /// <summary>007B50D0(object) (RET 4; raw): the name, with the level of a ship that is no player's. It is made once and then looked at only when the last update changed it; while the object has
    /// something else to tell it is <see cref="Dots"/> and blinks. No AuxData: reported (00B7FAA8, line 0x57).</summary>
    private void UpdateName(EnbClientGameObject obj)
    {
        if (obj.AuxDataTree == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7FAA8, File, 0x57);
            return;
        }
        if (Name1C is { } shown && obj.TimeLeft174 > 0f)
        {
            shown.SetTextWidgetText("\"....................\"\0"u8, 0);
            shown.SetBlinking(true);
            return;
        }
        EnbHeapString name = default, level = default;
        name.Construct();
        level.Construct();
        if (obj.IsShip() && obj.ObjectType != 1) obj.GetLevelText(ref level);
        bool wasOwn = _isOwnName;
        _isOwnName = false;
        if (Name1C is not { } text)
        {
            obj.GetDisplayName(ref name);
            name.Append(in level);
            Name1C = MakeText(ref name);
        }
        else
        {
            bool changed = obj.TakeChangedDisplayName(ref name);
            if (!changed && (wasOwn || text.Text.Text.SequenceEqual(Dots)))
            {
                obj.GetDisplayName(ref name);
                changed = true;
            }
            if (changed)
            {
                name.Append(in level);
                SetText(text, ref name);
                text.SetBlinking(false);
            }
        }
        level.Destruct();
        name.Destruct();
    }

    /// <summary>Next's own, in place of <see cref="UpdateName"/>: the level stands before the name, two spaces between them, of whatever has one. Written when something of it is another.</summary>
    private void UpdateOwnName(EnbClientGameObject obj)
    {
        EnbHeapString name = default;
        name.Construct();
        bool speaks = Name1C is not null && obj.TimeLeft174 > 0f;
        int? level = EnbOwnContacts.LevelOf(obj);
        bool changed = obj.TakeChangedDisplayName(ref name);
        if (Name1C is null || !_isOwnName || speaks != _speaks || level != _level || changed && !speaks)
        {
            (_isOwnName, _speaks, _level) = (true, speaks, level);
            EnbHeapString text = default;
            text.Construct();
            if (level is { } number)
            {
                byte* digits = stackalloc byte[16];
                number.TryFormat(new Span<byte>(digits, 13), out int length, default, System.Globalization.CultureInfo.InvariantCulture);
                (digits[length], digits[length + 1], digits[length + 2]) = ((byte)' ', (byte)' ', 0);
                text.Append(digits);
            }
            if (speaks) fixed (byte* dots = "\"....................\"\0"u8) text.Append(dots);
            else
            {
                if (!changed) obj.GetDisplayName(ref name);
                text.Append(in name);
            }
            if (Name1C is { } shown) SetText(shown, ref text);
            else Name1C = MakeText(ref text);
            text.Destruct();
        }
        name.Destruct();
    }

    /// <summary>007B54E0(object) (RET 4; raw): the guild in its colour, looked at again only when the last update changed it or the player's own; hidden for an object without one.</summary>
    private void UpdateGuild(EnbClientGameObject obj)
    {
        if (Guild20 is not null && !obj.HasGuildChanged() && !((obj.Client as EnbClientBase)?.HasOwnGuildChanged() ?? false)) return;
        EnbHeapString guild = default;
        guild.Construct();
        obj.GetGuildTag(ref guild);
        if (Guild20 is { } text) SetText(text, ref guild);
        else Guild20 = text = MakeText(ref guild);
        Vector3 colour = default;
        if (obj.GetGuildTagColour(ref colour)) SetColour(text, colour);
        text.SetHidden(guild.Length == 0);
        guild.Destruct();
    }

    /// <summary>007B63C0 (raw): the icon in the colour of the radar, and the texts. They are shown for the target, for what is under the mouse and for a player in the picture, in the same colour or in
    /// their own, beside the icon: to its right, on the right side of the picture to its left (above and below the same), and the side changes only at 0.4 and 0.6. Under the mouse they lie beside the mouse's picture, which would
    /// cover them. Without data of the radar nothing happens.</summary>
    private void ShowTexts()
    {
        if (GetGameObject() is not { } obj || EnbRadarData.FindOrCreate(obj, false) is not { } radar) return;
        var colour = ShowColour();
        // Not in the original client: the label stays there (isKept); all labels have its form while such are wanted.
        var client = obj.Client as EnbSClient;
        var labels = client?.OwnLabels;
        bool isKept = labels?.Labels(obj, _inPicture24) == true, breathes = labels?.Breathes(obj) == true;
        ShowIcon(!isKept || !labels!.HidesIcon(obj));
        if (isKept || breathes) colour = radar.LabelColour(isKept, breathes);
        if (labels is { AlwaysShown: true }) UpdateOwnName(obj);
        else UpdateName(obj);
        UpdateGuild(obj);
        if (!isKept && radar.Choice is not (EnbRadarChoice.UnderMouse or EnbRadarChoice.Target) && !(obj.ObjectType == 1 && _inPicture24))
        {
            HideTexts();
            return;
        }
        // Without AuxData there is no name (reported); retail reads through a null pointer here.
        if (Name1C is not { } name || Guild20 is not { } guild || IconRenderObject is not { } icon) return;
        SetColour(name, obj.TimeLeft174 > 0f ? obj.Place178 : colour);
        name.SetBlinking(obj.IsRescueBeaconActive());
        Vector3 own = default;
        if (!obj.GetGuildTagColour(ref own)) SetColour(guild, colour);
        if (icon.PeekScene() is { } scene)
        {
            if (name.PeekScene() is null) name.AddToScene(scene);
            if (guild.PeekScene() is null) guild.AddToScene(scene);
        }
        bool wasBelow = name.Style.Dword2C == 1, wasRight = name.Style.Dword30 == 3;
        var place = EnbGalaxyLineRenderObj.PlaceOf(icon);
        int across = 3, down = 1;
        float offsetX, offsetY;
        var mouse = radar.Choice == EnbRadarChoice.UnderMouse && !isKept ? (obj.Client as EnbSClient)?.Mouse : null;
        if (mouse?.Sprite04 is { } sprite)
        {
            EnbInputHandlers.GetMousePosition(out float x, out float y);
            x -= mouse.Size1C.X * 0.5f;
            y = mouse.Size1C.Y * 0.5f + y;
            if (x > (wasRight ? 0.6 : 0.4)) across = 4;
            float beside = sprite.GetBoundingBox().Extent.X;
            offsetX = (across == 4 ? -0.001f : beside) * 640f;
            offsetY = 0f;
            place.X = x * 640f - 320f;
            place.Y = y * -480f + 240f;
            name.ClipSize(out _, out float high);
            high = (guild.Byte300 != 0 ? 3f : 2f) * high;
            if (!(place.Y - high >= -240f)) place.Y = high - 240f;
        }
        else
        {
            if (MapPositionX > (wasRight ? 0.6 : 0.4)) across = 4;
            if (MapPositionY > (wasBelow ? 0.6 : 0.4)) down = 2;
            offsetX = (across == 4 ? -0.011f : 0.011f) * 640f;
            offsetY = (down == 1 ? -0.011f : 0.011f) * 480f;
        }
        guild.ClipSize(out _, out float height);
        bool tells = labels is { AlwaysShown: true } && (isKept || radar.Choice != EnbRadarChoice.UnderMouse) && UpdateDistance(client!, obj);
        float far = 0f;
        if (tells) OwnDistance!.ClipSize(out _, out far);
        // Above the object Next's label stands on its last line, retail's on its first.
        if (labels is { AlwaysShown: true } && mouse is null && down == 2) place.Y += (guild.Byte300 != 0 ? height : 0f) + far;
        PlaceText(name, place, offsetX, offsetY, down, across);
        if (breathes || _isGrown) Grow(name, place, breathes ? 1f + 0.075f * EnbNextLabels.BreathAt(EnbTimerOrigin.GetMilliseconds()) : 1f);
        place.Y -= height;
        PlaceText(guild, place, offsetX, offsetY, down, across);
        if (!tells)
        {
            HideDistance();
            return;
        }
        // The guild that is not shown leaves no gap.
        name.ClipSize(out _, out float first);
        place.Y += guild.Byte300 != 0 ? -height : height - first;
        PlaceText(OwnDistance!, place, offsetX, offsetY, down, across);
        OwnDistance!.SetStaticSortLevel(name.GetStaticSortLevel());
        if (OwnDistance.PeekScene() is null && name.PeekScene() is { } at) OwnDistance.AddToScene(at);
    }

    private void ShowIcon(bool on)
    {
        if (on != _hasNoIcon) return;
        _hasNoIcon = !on;
        IconRenderObject?.SetHidden(!on);
    }

    // About its middle. The place of a text is its edge, as it is set.
    private void Grow(EnbInterfaceTextElementRenderObj text, Vector3 place, float scale)
    {
        _isGrown = scale != 1f;
        text.ClipSize(out float wide, out float high);
        place.X -= (text.Style.Dword30 == 4 ? -wide : wide) * 0.5f * (scale - 1f);
        place.Y += (text.Style.Dword2C == 1 ? high : -high) * 0.5f * (scale - 1f);
        text.SetTransform(new EnbMatrix3D { M11 = scale, M14 = place.X, M22 = scale, M24 = place.Y, M33 = 1f, M34 = place.Z });
    }

    /// <summary>"1.25k", from 1 on, and "(80%)" behind it for a player whose shield is known; written five times a second at most. False: there is nothing to say.</summary>
    private bool UpdateDistance(EnbSClient client, EnbClientGameObject obj)
    {
        if (client.GetPlayerObject() is not { } player) return false;
        if (TellsDistance && client.FrameTime - _toldAt < 200) return true;
        _toldAt = client.FrameTime;
        float distance = EnbClientDistance.BetweenSurfaces(obj, player), shield = obj.ObjectType == 1 ? EnbTargetReticle.ShieldOf(client, obj) : -1f;
        Span<byte> line = stackalloc byte[0x80];
        int length = 0;
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        if (distance >= 1f && (distance / 1000f).TryFormat(line[..0x60], out length, "0.00", culture)) line[length++] = (byte)'k';
        if (shield >= 0f)
        {
            if (length != 0) line[length++] = (byte)' ';
            line[length++] = (byte)'(';
            EnbX87.Ftol(shield * 100f).TryFormat(line[length..], out int digits, default, culture);
            length += digits;
            line[length++] = (byte)'%';
            line[length++] = (byte)')';
        }
        if (length == 0) return false;
        line[length++] = 0;
        if (OwnDistance is { } text) text.SetTextWidgetText(line[..length], 0);
        else OwnDistance = new("RADAR_DIST\0"u8, null, line[..length]);
        return true;
    }

    private static void PlaceText(EnbInterfaceTextElementRenderObj text, Vector3 place, float x, float y, int down, int across)
    {
        (text.Position47C.X, text.Position47C.Y) = (x, y);
        (text.Style.Dword2C, text.Style.Dword30) = (down, across);
        text.SetPosition(place);
    }

    /// <summary>GutterRadarGetIconAssetNameForObjectType 007B6A00(object) (cdecl; its table 007B6AF4 read from client.exe): the picture of a kind of object. No object: reported (line 0x24D); a type
    /// without a picture: an assertion (00B6F5E0, line 0x267); both have that of a wreck.</summary>
    internal static string IconName(EnbClientGameObject? obj)
    {
        if (obj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x24D);
            return "g_dead.tga";
        }
        switch (obj.ObjectType)
        {
            case 0: return "g_npc.tga";
            case 1: return "g_pc.tga";
            case 2: return "g_cap.tga";
            case 3: return "g_planet.tga";
            case 4: return "g_item.tga";
            case 9: return "g_misile.tga";
            case 0xA: return "g_nebula.tga";
            case 0xB: return "g_gate.tga";
            case 0xC: return "g_sbase.tga";
            case 0x18: return "g_build.tga";
            case 0x19: return "g_dead.tga";
            case 0x1B: return "g_mine.tga";
            case 0x22 or 0x26: return "g_resrce.tga";
            case 0x23: return "g_drone.tga";
            case 0x25: return "g_deco.tga";
        }
        EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x267);
        return "g_dead.tga";
    }
}
