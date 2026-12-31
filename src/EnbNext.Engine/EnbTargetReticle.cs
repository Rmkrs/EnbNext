using System.Globalization;
using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The four corners round an object in the picture (target_reticle.cpp 00B9F85C, 0x44 bytes): the model "hud01a" whose bones UL, UR, BR and BL are moved by hand, in the colour of the radar, and for
/// what is under the mouse how far it is and what is left of its shield. The gutter's radar has two. 007C6000 is reached by nothing.</summary>
public sealed unsafe class EnbTargetReticle
{
    private const uint File = 0x00B9F85C;

    /// <summary>One corner (0xC bytes; 007C54E0, 007C5500): its bone, the material info of its mesh and the first vertex material of that, both counted.</summary>
    private struct Corner
    {
        public int Bone;
        public EnbMaterialInfoClass Info;
        public EnbVertexMaterialClass? Material;
    }

    private static readonly string[] s_bones = ["UL", "UR", "BR", "BL"];     // 00B9F818

    /// <summary>+0: the client.</summary>
    private readonly EnbSClient _client00;
    /// <summary>+4, counted: the scene it is shown in.</summary>
    private readonly IEnbSceneClass _scene04;
    /// <summary>+8, counted: the model.</summary>
    internal EnbRenderObjClass? Model08 { get; private set; }
    // +0xC
    private readonly Corner[] _corners0C = new Corner[4];
    /// <summary>+0x3C, counted: the text, or none.</summary>
    internal EnbInterfaceTextElementRenderObj? Text3C { get; private set; }
    /// <summary>+0x40: the object it is round.</summary>
    public EnbClientGameObject? Object40 { get; private set; }

    /// <summary>007C5100(client, scene, level, text) (RET 0x10; raw): the layout file of the text's style is held for its life. No model: reported ("!TargetRObj" 00B9F84C, line 0x52), and there is no text
    /// either.</summary>
    public EnbTargetReticle(EnbSClient client, IEnbSceneClass scene, int level, bool text)
    {
        _client00 = client;
        _scene04 = scene;
        scene.AddRef();
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, "fc_radar.ini\0"u8);
        Model08 = EnbW3DAssetManager.Instance!.CreateRenderObj("hud01a");
        if (Model08 is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9F84C, File, 0x52);
            return;
        }
        for (int i = 0; i < 4; i++)
        {
            ref var corner = ref _corners0C[i];
            corner.Bone = model.GetBoneIndex(s_bones[i]);
            model.CaptureBone(corner.Bone);
            var part = model.GetSubObjectByName(s_bones[i])!;
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            part.SetStaticSortLevel(level);
            corner.Info = part.GetMaterialInfo();
            corner.Material = corner.Info.VertexMaterials[0];
            corner.Material?.AddRef();
            part.ReleaseRef();
        }
        if (text) Text3C = new EnbInterfaceTextElementRenderObj("RADAR_DIST\0"u8, null, default);
    }

    /// <summary>007C55A0: round nothing any more, then all let go.</summary>
    public void Destroy()
    {
        SetObject(null);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, "fc_radar.ini\0"u8);
        Text3C?.ReleaseRef();
        Text3C = null;
        foreach (ref var corner in _corners0C.AsSpan())
        {
            corner.Material?.ReleaseRef();
            corner.Material = null;
            if (!corner.Info.IsNull) corner.Info.ReleaseRef();
            corner.Info = default;
        }
        Model08?.ReleaseRef();
        Model08 = null;
        _scene04.ReleaseRef();
    }

    /// <summary>007C6060(object) (RET 4): round that one from now on, or none, and out of the scene then.</summary>
    public void SetObject(EnbClientGameObject? obj)
    {
        if (obj == Object40) return;
        if (Object40 is not null && obj is null)
        {
            if (Model08?.PeekScene() is not null) Model08.RemoveFromScene();
            HideText();
        }
        Object40 = obj;
        if (obj is not null && Model08 is { } model && model.PeekScene() is null) model.AddToScene(_scene04);
    }

    /// <summary>Not in the original client: its object is not shown in this frame.</summary>
    internal void Hide()
    {
        if (Model08?.PeekScene() is not null) Model08.RemoveFromScene();
        HideText();
    }

    private void HideText()
    {
        if (Text3C?.PeekScene() is not null) Text3C.RemoveFromScene();
    }

    /// <summary>007C5690(place, size) (RET 8; raw), each frame for its object: the corners stand 0.7 of the size from its place, at whole points of the 640 x 480 screen, by 6 at least, and nearer where the
    /// picture ends (308 and 228 from the middle), but not nearer than 4. Reported: no object (line 0x89), no data of the radar (0x8B), and with a text none of the gutter (0x109) and no player (0x119).</summary>
    public void Place(Vector2 place, float size)
    {
        if (Object40 is not { } obj)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9E6E0, File, 0x89);
            return;
        }
        if (EnbRadarData.FindOrCreate(obj, false) is not { } radar)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EE08, File, 0x8B);
            return;
        }
        if (Model08 is not { } model) return; // told when it was made
        if (model.PeekScene() is null) model.AddToScene(_scene04);
        if (size > 0.15f) size = 0.15f;
        size *= 0.70710677f;
        float width = size * 640f, height = size * 480f;
        if (!(width > 2f)) width = 2f;
        if (!(height > 2f)) height = 2f;
        width = (float)Math.Floor(width) + 4f;
        height = (float)Math.Floor(height) + 4f;
        var middle = new Vector3(place.X * 640f - 320f, place.Y * -480f + 240f, 0f);
        for (float over = 0f; ;)
        {
            width -= over;
            height -= over;
            int least = 0;
            if (!(width > 4f)) (width, least) = (4f, 1);
            if (!(height > 4f)) (height, least) = (4f, least + 1);
            if (least == 2) break;
            float side = middle.X + width, end = middle.Y + height;
            if (side > 308f && (over = side - 308f) > 0.0001f) continue;
            if (end > 228f && (over = end - 228f) > 0.0001f) continue;
            side = middle.X - width;
            end = middle.Y - height;
            if (side < -308f && (over = -308f - side) > 0.0001f) continue;
            if (end < -228f && (over = -228f - end) > 0.0001f) continue;
            break;
        }
        model.SetPosition(middle);
        MoveCorner(model, 0, -width, height);
        MoveCorner(model, 1, width, height);
        MoveCorner(model, 2, width, -height);
        MoveCorner(model, 3, -width, -height);
        foreach (ref var corner in _corners0C.AsSpan()) corner.Material?.SetEmissive(radar.Colour);
        if (Text3C is { } text) PlaceText(obj, text);
    }

    private void MoveCorner(EnbRenderObjClass model, int corner, float x, float y)
        => model.ControlBone(_corners0C[corner].Bone, EnbMatrix3D.Identity with { M14 = x, M24 = y }, false);

    // The rest of 007C5690: under the name, or under the guild when that has something to show: "1.25k (80%)", the first from 1 on, the second with a shield.
    private void PlaceText(EnbClientGameObject obj, EnbInterfaceTextElementRenderObj text)
    {
        if (EnbGutterData.FindOrCreate(obj, false) is not { } gutter)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9676C, File, 0x109);
            return;
        }
        if (gutter.TellsDistance)
        {
            // Next's own label says it.
            HideText();
            return;
        }
        float shield = ShieldOf(_client00, obj);
        if (_client00.GetPlayerObject() is not { } player)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7FAD4, File, 0x119);
            return;
        }
        float distance = EnbClientDistance.BetweenSurfaces(obj, player);
        Span<byte> line = stackalloc byte[0x80];
        int length = 0;
        if (distance >= 1f && ((double)(distance * 0.001f)).TryFormat(line[..0x60], out length, "F2", CultureInfo.InvariantCulture)) length += Append(line[length..], "k "u8);
        if (shield >= 0f)
        {
            length += Append(line[length..], "("u8);
            EnbX87.Ftol(shield * 100f).TryFormat(line[length..], out int digits, default, CultureInfo.InvariantCulture);
            length += digits;
            length += Append(line[length..], "%) "u8);
        }
        if (length == 0)
        {
            HideText();
            return;
        }
        line[length - 1] = 0; // the space at the end
        text.SetTextWidgetText(line[..length], 0);
        // Retail reads through a null pointer when the object has no name yet.
        if ((gutter.Guild20 is { Byte300: not 0 } guild ? guild : gutter.Name1C) is not { } above) return;
        (text.Style.Dword2C, text.Style.Dword30) = (above.Style.Dword2C, above.Style.Dword30);
        text.ClipSize(out _, out float high);
        above.GetTextPlace(out var place);
        place.Y -= high;
        text.SetPosition(place);
        text.SetStaticSortLevel(above.GetStaticSortLevel());
        if (text.PeekScene() is null) text.AddToScene(_scene04);
    }

    private static int Append(Span<byte> to, ReadOnlySpan<byte> text)
    {
        text.CopyTo(to);
        return text.Length;
    }

    // -1 for an object without a shield, or one that is not valid.
    internal static float ShieldOf(EnbSClient client, EnbClientGameObject obj)
    {
        if (obj.AuxDataTree == null) return -1f;
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.ShieldPercent);
        var shield = EnbAuxDataTrees.FindInterpolated(obj.AuxDataTree, &name);
        if (shield == null || shield->Object.Property.State == 0) return -1f;
        long now = client.FrameTime;
        if (now < shield->LastTime) EnbRetailReport.ReportAssertionFailure(0x00B731C4, 0x00B82250, 0x36);
        return shield->Ended || now == shield->LastTime ? shield->LastValue : shield->Evaluate(&now);
    }
}
