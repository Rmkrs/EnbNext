using System.Numerics;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: a texture of the ported client as an element of a window of the Modern UI: the icon of an item or a skill. Counted while it is shown; its place and colours are those of a picture
/// (<see cref="EnbInterfaceTextElement"/>).</summary>
internal sealed class EnbOwnIcon
{
    public EnbTextureClass? Texture { get; private set; }
    public EnbUiRect Bounds { get; private set; }
    public EnbRgb? Fill { get; private set; }
    public float Opacity { get; private set; } = 1;
    public float Brightness { get; private set; } = 1;
    public EnbUiRect? Clip { get; private set; }

    public EnbOwnIcon Show(EnbTextureClass texture, EnbUiRect bounds, EnbRgb? fill = null, float opacity = 1, float brightness = 1, EnbUiRect? clip = null)
    {
        if (Texture != texture)
        {
            texture.AddRef();
            Texture?.ReleaseRef();
            Texture = texture;
        }
        (Bounds, Fill, Opacity, Brightness, Clip) = (bounds, fill, opacity, brightness, clip);
        return this;
    }

    public void LetGo()
    {
        Texture?.ReleaseRef();
        Texture = null;
    }
}

/// <summary>Not in the original client: a part of a model of the interface, or the whole model, as an element of a window of the Modern UI. Written in place; what is not written after <see cref="Show"/> is as the model has it.</summary>
internal sealed class EnbOwnModel
{
    public EnbOwnModelArt Art { get; private set; } = null!;
    public EnbUiRect Bounds { get; private set; }

    /// <summary>What of the model's own plane lies in the bounds, down from its middle: usually its own size.</summary>
    public EnbUiRect Design { get; private set; }

    /// <summary>The mouse is on it: it is drawn once more, bright, over itself.</summary>
    public bool Lit;

    /// <summary>The colour it shines with instead of its own.</summary>
    public Vector3? Colour;

    /// <summary>Of a gauge: how full it is, 0 to 1.</summary>
    public float? Filled;

    /// <summary>What moves on it moves; else it stands as at the beginning.</summary>
    public bool Runs;

    /// <summary>When it began to move, by the clock of the client.</summary>
    public uint Since;

    /// <summary>Of the ring of a range: its picture and how far it is turned.</summary>
    public (int Picture, float Angle)? Range;

    /// <summary>What a button has that cannot be used now, or is held down.</summary>
    public static readonly Vector3 Dim = new(.35f);

    public EnbOwnModel Show(EnbOwnModelArt art, EnbUiRect bounds, EnbUiRect? design = null)
    {
        (Art, Bounds, Design) = (art, bounds, design ?? art.Design);
        (Lit, Colour, Filled, Runs, Since, Range) = (false, null, null, false, 0, null);
        return this;
    }
}

/// <summary>Not in the original client: a scene with its camera as an element of a window of the Modern UI: a face, a ship. The window has made both, moves them and lets them go; here they get their part of the screen.
/// (A scene of <see cref="EnbUiView.AddPipScene"/> is drawn before Next's windows, and would lie behind them.)</summary>
internal sealed class EnbOwnView
{
    public EnbSimpleSceneClass? Scene { get; private set; }
    public EnbCameraClass? Camera { get; private set; }
    public EnbUiRect Bounds { get; private set; }
    /// <summary>So many polygons its objects may have together: what the client's window gives the view (<see cref="EnbUiView.AddPipScene"/>). Their levels of detail follow from it, and an object that nothing else draws has none without it.</summary>
    public float Polygons { get; private set; }

    /// <summary>More than any person has, so he is shown at his highest level. Only for the face of who speaks, which is large enough to see it, and alone: it takes 0.045 ms of a frame at 2560 x 1440. All small faces, eight of them with a full group, would take 0.37 ms;
    /// they keep retail's number, a tenth of the polygons of space (007E4520), as the classic windows do.</summary>
    public const float FullDetail = 100_000f;

    public EnbOwnView Show(EnbSimpleSceneClass? scene, EnbCameraClass? camera, EnbUiRect bounds, float polygons)
    {
        (Scene, Camera, Bounds, Polygons) = (scene, camera, bounds, polygons);
        return this;
    }
}

/// <summary>Not in the original client: a line between two places, in a picture of one colour, cut at the edge of what it lies in.</summary>
internal sealed class EnbOwnLine
{
    /// <summary>Its corners, one after the other round it.</summary>
    public readonly EnbUiPoint[] Corners = new EnbUiPoint[4];
    public EnbTextureImage? Fill { get; private set; }
    public EnbUiRect Clip { get; private set; }

    /// <summary>As wide as the earlier client's lines of the maps, whose width is one of the 640 x 480 screen: on a wider one a line that goes down is wider than one that goes across.</summary>
    public EnbOwnLine Show(EnbUiPoint from, EnbUiPoint to, double width, EnbTextureImage fill, EnbUiRect clip, EnbUiSize screen)
    {
        double across = 640 / screen.Width, down = 480 / screen.Height;
        Vector2 a = new((float)(from.X * across), (float)(from.Y * down)), b = new((float)(to.X * across), (float)(to.Y * down)), way = b - a;
        bool isNone = way.LengthSquared() < .000001f;
        var beside = isNone ? default : Vector2.Normalize(new(-way.Y, way.X)) * ((float)(width * down) * .5f);
        EnbUiPoint On(Vector2 at) => new(at.X / across, at.Y / down);
        (Corners[0], Corners[1], Corners[2], Corners[3]) = (On(a + beside), On(a - beside), On(b - beside), On(b + beside));
        (Fill, Clip) = (isNone ? null : fill, clip);
        return this;
    }
}

/// <summary>A model that is one mesh with one picture, drawn by its shader over what is there, that does not move: most boxes and buttons of the interface. It needs no camera: its corners, 0 to 1 across and down its design, can go with the other pictures of a window.</summary>
internal sealed class EnbOwnFlat(EnbMeshModelClass mesh, (Vector2 At, Vector2 Uv)[] corners, ushort[] triangles, uint shader, Vector3 colour, float opacity)
{
    public readonly (Vector2 At, Vector2 Uv)[] Corners = corners;
    public readonly ushort[] Triangles = triangles;
    public readonly uint Shader = shader;
    /// <summary>What its material shines with, and how much is seen of it.</summary>
    public readonly Vector3 Colour = colour;
    public readonly float Opacity = opacity;
    /// <summary>The one it has now.</summary>
    public EnbTextureClass? Texture => mesh.CurrentMaterial.GetTexture(0, 0, 0);
}

/// <summary>A model of the interface or one part of it, of its own: in no scene, with materials that are written before it is drawn (<see cref="Set"/>), so one serves every element that shows it.</summary>
internal sealed class EnbOwnModelArt
{
    public readonly EnbRenderObjClass Model;
    private EnbOwnModelArt? _lit;
    private readonly List<(EnbVertexMaterialClass Material, Vector3 Emissive)> _materials = [];
    private readonly EnbTextureMapperClass? _first;
    private bool _coloured, _looked;
    private EnbOwnFlat? _flat;
    private float _angle;

    /// <summary>Where it lies in its own plane, down from the middle.</summary>
    public readonly EnbUiRect Design;

    /// <summary>How near and how far its corners are.</summary>
    public readonly float Back, Front;

    private EnbOwnModelArt(EnbRenderObjClass model, bool isDeformed = false)
    {
        Model = model;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(model, false);
        Vector3 least = new(float.PositiveInfinity), most = new(float.NegativeInfinity);
        Look(model, ref least, ref most);
        if (isDeformed)
        {
            // Its corners hang on bones: they are where those are now.
            var mesh = FirstMesh(model)!;
            var (corners, normals) = (new Vector3[mesh.Model!.VertexCount], new Vector3[mesh.Model.VertexCount]);
            model.UpdateSubObjectTransforms();
            mesh.DeformUsingParentHierarchy(corners, normals);
            (least, most) = (new(float.PositiveInfinity), new(float.NegativeInfinity));
            foreach (var corner in corners) (least, most) = (Vector3.Min(least, corner), Vector3.Max(most, corner));
        }

        _first = _materials.Count == 0 ? null : FirstMesh(model)!.Model!.CurrentMaterial.GetVertexMaterial(0, 0)?.Mappers[0];
        Design = new(least.X, -most.Y, most.X - least.X, most.Y - least.Y);
        (Back, Front) = (least.Z, most.Z);
    }

    /// <summary>The thumb of retail's lying sliders (0066E460), so many units of the 640 x 480 screen long.</summary>
    public static EnbOwnModelArt? LoadThumb(int length)
    {
        var assets = EnbW3DAssetManager.Instance!;
        var model = assets.CreateRenderObj("slider_hor");
        var lengths = assets.GetHAnim("slider_hor.slider_hor-1");
        try
        {
            if (model is null || lengths is null || FirstMesh(model) is null) return null;
            model.SetAnimation(lengths, Math.Max(0, length - 16), 0); // its first frame is 16 long
            var art = new EnbOwnModelArt(model, true);
            model = null;
            return art;
        }
        finally
        {
            model?.ReleaseRef();
            lengths?.ReleaseRef();
        }
    }

    /// <summary>A window that folds out, as it is when it has.</summary>
    public static EnbOwnModelArt? LoadUnfolded(string file)
    {
        var assets = EnbW3DAssetManager.Instance!;
        if (assets.CreateRenderObj(file) is not { } model) return null;
        var unfolds = assets.GetHAnim(file + "." + file + "-1");
        if (FirstMesh(model) is null || unfolds is null)
        {
            model.ReleaseRef();
            unfolds?.ReleaseRef();
            return null;
        }

        model.SetAnimation(unfolds, unfolds.GetNumFrames() - 1, 0);
        model.UpdateSubObjectTransforms();
        unfolds.ReleaseRef();
        return new(model);
    }

    /// <summary>None when the installation has no such model, or the model no such part.</summary>
    public static EnbOwnModelArt? Load(string file, string? part, string? picture = null)
    {
        if (EnbW3DAssetManager.Instance!.CreateRenderObj(file) is not { } model) return null;
        if (part is not null)
        {
            var found = model.GetSubObjectByName(part);
            // It stands alone from now on, where the model has it.
            found?.ValidateTransform();
            var alone = found?.Clone();
            found?.ReleaseRef();
            model.ReleaseRef();
            if (alone is null) return null;
            model = alone;
        }
        if (FirstMesh(model) is null)
        {
            model.ReleaseRef();
            return null;
        }

        var art = new EnbOwnModelArt(model);
        if (picture is null) return art;
        var texture = EnbW3DAssetManager.Instance!.GetTexture(picture, 0, 0, true);
        EnbClientAvatarObject.ReplaceMaterialTexture(model, texture, 0);
        texture?.ReleaseRef();
        return art;
    }

    public void Release()
    {
        _lit?.Release();
        _lit = null;
        foreach (var (material, _) in _materials) material.ReleaseRef();
        _materials.Clear();
        Model.ReleaseRef();
    }

    // Not counted.
    private static EnbMeshClass? FirstMesh(EnbRenderObjClass model)
    {
        if (model is EnbMeshClass { Model: not null } mesh) return mesh;
        for (int i = 0; i < model.GetNumSubObjects(); i++)
        {
            var part = model.GetSubObject(i);
            part?.ReleaseRef();
            if (part is not null && FirstMesh(part) is { } first) return first;
        }
        return null;
    }

    private void Look(EnbRenderObjClass model, ref Vector3 least, ref Vector3 most)
    {
        if (model is EnbMeshClass { Model: { } data })
        {
            model.ValidateTransform();
            ref readonly var at = ref model.Transform;
            foreach (var p in data.Positions.Span)
            {
                var corner = new Vector3(at.M11 * p.X + at.M12 * p.Y + at.M13 * p.Z + at.M14, at.M21 * p.X + at.M22 * p.Y + at.M23 * p.Z + at.M24, at.M31 * p.X + at.M32 * p.Y + at.M33 * p.Z + at.M34);
                least = Vector3.Min(least, corner);
                most = Vector3.Max(most, corner);
            }
            var info = model.GetMaterialInfo();
            for (int i = 0; !info.IsNull && i < info.VertexMaterials.Count; i++)
            {
                if (info.VertexMaterials[i] is not { } material) continue;
                material.AddRef();
                _materials.Add((material, material.GetEmissive()));
            }
            if (!info.IsNull) info.ReleaseRef();
            return;
        }
        for (int i = 0; i < model.GetNumSubObjects(); i++)
        {
            if (model.GetSubObject(i) is not { } part) continue;
            Look(part, ref least, ref most);
            part.ReleaseRef();
        }
    }

    /// <summary>What it is when it is only a flat picture; null: it is more than that.</summary>
    public EnbOwnFlat? Flat
    {
        get
        {
            if (!_looked) (_looked, _flat) = (true, LookIfFlat());
            return _flat;
        }
    }

    private EnbOwnFlat? LookIfFlat()
    {
        if (Model is not EnbMeshClass { Model: { } mesh } || _materials.Count != 1 || Design.Width <= 0 || Design.Height <= 0) return null;
        var material = mesh.CurrentMaterial;
        uint shader = material.GetShader(0, 0);
        // One pass and one picture for all of it, no colours of its corners; what is behind it does not count, and it hides nothing behind it (bits 0 to 3).
        if (material.PassCount != 1 || (shader & 0xF) != 7 || material.GetTexture(0, 0, 0) is null || material.GetTexture(0, 0, 1) is not null || !material.DiffuseColors.IsNull || !material.SpecularColors.IsNull ||
            !material.PolygonTextures[0].IsNull || !material.PolygonShaders[0].IsNull || !material.PolygonVertexMaterials[0].IsNull || material.UVSetIndex[0] < 0) return null;
        var own = _materials[0].Material;
        if (own.Mappers[0] is not null || own.Mappers[1] is not null) return null;
        var places = mesh.Positions.Span;
        var uvs = material.UVArrays[material.UVSetIndex[0]];
        var corners = new (Vector2, Vector2)[mesh.VertexCount];
        Model.ValidateTransform();
        ref readonly var to = ref Model.Transform;
        for (int i = 0; i < corners.Length; i++)
        {
            var p = places[i];
            float x = to.M11 * p.X + to.M12 * p.Y + to.M13 * p.Z + to.M14, y = to.M21 * p.X + to.M22 * p.Y + to.M23 * p.Z + to.M24;
            corners[i] = (new((float)((x - Design.X) / Design.Width), (float)((-y - Design.Y) / Design.Height)), uvs[i]);
        }

        ReadOnlySpan<ushort> triangles = mesh.PolygonIndices;
        return new(mesh, corners, triangles[..(mesh.PolygonCount * 3)].ToArray(), shader, _materials[0].Emissive, own.GetOpacity());
    }

    /// <summary>The same once more, bright and added to what lies there: retail's flash (006603A0), which stands still here.</summary>
    public EnbOwnModelArt? Lit
    {
        get
        {
            if (_lit is not null) return _lit;
            var lit = Model.Clone();
            if (!EnbRenderObjFunctions.MakeFirstPassAdditive(lit))
            {
                lit.ReleaseRef();
                return null;
            }
            _lit = new(lit);
            for (int i = 0; i < _lit._materials.Count; i++)
            {
                _lit._materials[i] = (_lit._materials[i].Material, Vector3.One);
                _lit._materials[i].Material.SetEmissive(Vector3.One);
            }
            return _lit;
        }
    }

    /// <summary>Its materials for this element, which is drawn next.</summary>
    public void Set(EnbOwnModel shown, uint now, Vector3? colour)
    {
        if (_coloured || colour is not null)
        {
            _coloured = colour is not null;
            foreach (var (material, own) in _materials) material.SetEmissive(colour ?? own);
        }
        uint time = shown.Runs ? unchecked(now - shown.Since) : 0;
        foreach (var (material, _) in _materials)
        {
            At(material.Mappers[0], time, now);
            At(material.Mappers[1], time, now);
        }
        if (shown.Filled is { } value && _first is EnbLinearOffsetMapperClass gauge) (gauge.UCurrent, gauge.VCurrent, gauge.Time) = (0, Math.Clamp(value, 0, 1) * .46f, now);
        if (shown.Range is not { } range)
        {
            if (_angle != 0) Turn(0);
            return;
        }
        if (_first is EnbGridMapperClass pictures) (pictures.Frame, pictures.Accumulated, pictures.Time) = ((uint)range.Picture, 0, now);
        if (_angle != range.Angle) Turn(range.Angle);
    }

    // Where its texture is after so long, whatever was drawn before.
    private static void At(EnbTextureMapperClass? mapper, uint time, uint now)
    {
        if (mapper is null || !mapper.IsTimeVariant()) return;
        if (mapper is EnbLinearOffsetMapperClass linear)
            (linear.UCurrent, linear.VCurrent, linear.Time) = (Rest(linear.UOffset, linear.UPerMs, time, linear.ClampFix), Rest(linear.VOffset, linear.VPerMs, time, linear.ClampFix), now);
        else mapper.Reset(unchecked(now - time));
    }

    // As exact after a day as after a second.
    private static float Rest(float offset, float perMillisecond, uint time, bool ends)
    {
        double at = offset + (double)perMillisecond * time;
        return (float)(ends ? at : at - Math.Floor(at));
    }

    // About the middle of the plane.
    private void Turn(float angle)
    {
        _angle = angle;
        Model.ValidateTransform();
        var place = EnbMatrix3D.Identity;
        (place.M14, place.M24, place.M34) = (Model.Transform.M14, Model.Transform.M24, Model.Transform.M34);
        float cos = MathF.Cos(-angle), sin = MathF.Sin(-angle);
        (place.M11, place.M12, place.M21, place.M22) = (cos, -sin, sin, cos);
        Model.SetTransform(in place);
    }
}

/// <summary>The models the windows show, each read when it is first shown.</summary>
internal sealed class EnbOwnModels
{
    private readonly Dictionary<(string File, string? Part, string? Picture), EnbOwnModelArt?> _art = [];
    private readonly Dictionary<int, EnbOwnModelArt?> _thumbs = [];

    /// <summary>A model by its file, or the part of it with this name, or that with another picture on it; none when it is not there.</summary>
    public EnbOwnModelArt? this[string file, string? part = null, string? picture = null]
    {
        get
        {
            if (!_art.TryGetValue((file, part, picture), out var art)) _art[(file, part, picture)] = art = EnbOwnModelArt.Load(file, part, picture);
            return art;
        }
    }

    /// <summary>A window that folds out, as it is when it has.</summary>
    public EnbOwnModelArt? Unfolded(string file)
    {
        if (!_art.TryGetValue((file, "", null), out var art)) _art[(file, "", null)] = art = EnbOwnModelArt.LoadUnfolded(file);
        return art;
    }

    /// <summary>The thumb of a lying slider, so many units of the 640 x 480 screen long.</summary>
    public EnbOwnModelArt? Thumb(int length)
    {
        if (!_thumbs.TryGetValue(length, out var art)) _thumbs[length] = art = EnbOwnModelArt.LoadThumb(length);
        return art;
    }

    public void Release()
    {
        foreach (var art in _art.Values) art?.Release();
        foreach (var art in _thumbs.Values) art?.Release();
        _art.Clear();
        _thumbs.Clear();
    }
}
