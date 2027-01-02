using System.Numerics;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The frames of dynawin.ini that Next's own windows have.</summary>
internal enum EnbOwnFrameKind { Window, Info, Option, Tooltip, Signs }

/// <summary>Not in the original client: a frame of dynawin.ini as an element of a window of the Modern UI. Written in place, as the pictures and texts beside it.</summary>
internal sealed class EnbOwnFrame
{
    public EnbOwnFrameKind Kind { get; private set; }
    public EnbUiRect Bounds { get; private set; }

    /// <summary>So many units of the screen are one of the frame's model.</summary>
    public double Unit { get; private set; } = 1;

    /// <summary>The same for its height, where that is another: a frame drawn out with a screen of 640 x 480.</summary>
    public double Tall { get; private set; } = 1;

    // Where the corners of its model lie for the size it has: 0 to 1 across and down.
    internal readonly Vector2[] Places = new Vector2[EnbOwnFrameArt.Corners];
    internal EnbOwnFrameArt? PlacedBy;
    internal int PlacedWidth, PlacedHeight;

    /// <summary>The mouse is on it: it shines, as the client's own does.</summary>
    public bool Shines { get; private set; }

    /// <summary>How much of it is seen: the ground of a window that the game is seen through.</summary>
    public float Opacity { get; private set; } = 1;

    public EnbOwnFrame Show(EnbOwnFrameKind kind, EnbUiRect bounds, double unit, bool shines = false, double? tall = null, float opacity = 1)
    {
        (Kind, Bounds, Unit, Shines, Tall, Opacity) = (kind, bounds, unit, shines, tall ?? unit, opacity);
        return this;
    }
}

/// <summary>The model of one frame, with its two animations, a frame for each unit of width and of height, as <see cref="EnbDynamicBackground"/> has it. It is in no scene: only where its corners stand is asked, and its texture.</summary>
internal sealed class EnbOwnFrameArt
{
    /// <summary>Each of the three models is one skin of 16 corners: four pieces, each on a bone of its own.</summary>
    public const int Corners = 16;

    private readonly EnbDynamicBackgroundData _data;
    private readonly EnbRenderObjClass _model;
    private readonly EnbMeshClass _mesh;
    private readonly EnbHAnimComboClass _combo = new();
    private readonly EnbHAnimComboEntry _across = EnbHAnimComboEntryPool.Allocate(true), _down = EnbHAnimComboEntryPool.Allocate(true);
    private readonly Vector3[] _positions = new Vector3[Corners], _normals = new Vector3[Corners];

    private EnbOwnFrameArt(EnbDynamicBackgroundData data, EnbRenderObjClass model, EnbMeshClass mesh, EnbHAnimClass across, EnbHAnimClass down)
    {
        (_data, _model, _mesh) = (data, model, mesh);
        (_across.Anim, _down.Anim) = (across, down);
        _across.BuildDefaultPivotMap();
        _down.BuildDefaultPivotMap();
    }

    /// <summary>None when the installation does not have it as it is known: then the window has no frame, and goes on.</summary>
    public static EnbOwnFrameArt? Load(ReadOnlySpan<byte> section)
    {
        var data = EnbDynamicBackgroundData.Load(section);
        if (data.Mesh20.Length == 0 || data.AnimX30.Length == 0 || data.AnimY40.Length == 0) return null;
        var assets = EnbW3DAssetManager.Instance!;
        var model = assets.CreateRenderObj(data.Mesh20);
        var mesh = model?.GetSubObject(0) as EnbMeshClass;
        EnbHAnimClass? across = assets.GetHAnim(data.AnimX30), down = assets.GetHAnim(data.AnimY40);
        if (mesh?.Model is { VertexCount: Corners } && across is not null && down is not null) return new(data, model!, mesh, across, down);
        mesh?.ReleaseRef();
        model?.ReleaseRef();
        across?.ReleaseRef();
        down?.ReleaseRef();
        return null;
    }

    public void Release()
    {
        _combo.Delete(_across);
        _combo.Delete(_down);
        foreach (var entry in (ReadOnlySpan<EnbHAnimComboEntry>)[_across, _down])
        {
            entry.Release();
            EnbHAnimComboEntryPool.Free(entry);
        }
        _combo.Destroy();
        _mesh.ReleaseRef();
        _model.ReleaseRef();
    }

    public EnbTextureClass? Texture => _mesh.Model!.CurrentMaterial.GetTexture(0, 0, 0);
    public ReadOnlySpan<Vector2> UVs => _mesh.Model!.CurrentMaterial.UVArrays[0];
    public ReadOnlySpan<ushort> Triangles => _mesh.Model!.PolygonIndices;

    /// <summary>The corners for the size the frame has now; worked out again only for another size.</summary>
    public void Place(EnbOwnFrame frame)
    {
        // As (EnbInventoryUi.ModernFrame): to a tenth of a unit, then cut to a whole one, within what the model can be.
        int width = Cut(frame.Bounds.Width / frame.Unit, _data.LeastX08, _data.MostX10), height = Cut(frame.Bounds.Height / frame.Tall, _data.LeastY0C, _data.MostY14);
        if (frame.PlacedBy == this && frame.PlacedWidth == width && frame.PlacedHeight == height) return;
        (frame.PlacedBy, frame.PlacedWidth, frame.PlacedHeight) = (this, width, height);
        _combo.ClearEntries();
        Add(_across, width - _data.LeastX08);
        Add(_down, height - _data.LeastY0C);
        _model.SetAnimation(_combo);
        _model.UpdateSubObjectTransforms();
        _mesh.DeformUsingParentHierarchy(_positions, _normals);
        Vector2 least = new(float.MaxValue), most = new(float.MinValue);
        foreach (var corner in _positions)
        {
            least = Vector2.Min(least, new(corner.X, corner.Y));
            most = Vector2.Max(most, new(corner.X, corner.Y));
        }
        for (int i = 0; i < Corners; i++) frame.Places[i] = new((_positions[i].X - least.X) / (most.X - least.X), (most.Y - _positions[i].Y) / (most.Y - least.Y));
    }

    private static int Cut(double size, int least, int most) => (int)Math.Clamp((float)Math.Round(size, 1), least, most);

    private void Add(EnbHAnimComboEntry entry, int frame)
    {
        entry.PrevFrame = entry.Frame;
        entry.Frame = frame;
        _combo.Add(entry);
    }
}

/// <summary>The frames, each read when it is first shown.</summary>
internal sealed class EnbOwnFrames
{
    private readonly EnbOwnFrameArt?[] _art = new EnbOwnFrameArt?[5];
    private int _asked;

    public EnbOwnFrameArt? this[EnbOwnFrameKind kind]
    {
        get
        {
            int i = (int)kind;
            if ((_asked & 1 << i) != 0) return _art[i];
            _asked |= 1 << i;
            return _art[i] = EnbOwnFrameArt.Load(kind switch { EnbOwnFrameKind.Window => "DIALOG_BOX_WINDOW"u8, EnbOwnFrameKind.Info => "DIALOG_BOX_INFO"u8, EnbOwnFrameKind.Option => "DIALOG_BOX_OPTION"u8, EnbOwnFrameKind.Signs => "SYMBOL_CHAT_WINDOW"u8, _ => "TOOLTIPS"u8 });
        }
    }

    public void Release()
    {
        foreach (var art in _art) art?.Release();
        Array.Clear(_art);
        _asked = 0;
    }
}
