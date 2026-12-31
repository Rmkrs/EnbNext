using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The line of a way on the star map (nav_list_line_draw.cpp 00B9EF98, 0x40 bytes; the star map has two): from the player to the first object of the way, from there to the next, and so on; a
/// way that is new grows, half a second for each part. 007BA2C0 is reached by nothing. <para>Its report of no client (line 0x89) and its assertion of what is drawn behind the part that grows
/// (00B9EF34, line 0xD2) are left out: neither can be.</para></summary>
public sealed unsafe class EnbStarMapRouteLine
{
    private const uint File = 0x00B9EF98;

    /// <summary>00B062E8: how high a part begins; it ends at the height of the object's icon.</summary>
    private const float Height = 0.05f;

    /// <summary>+0: the client.</summary>
    private readonly EnbSClient _client00;

    /// <summary>+4: where it begins; none: there is no line.</summary>
    public EnbClientGameObject? From04 { get; private set; }

    /// <summary>+8: a copy of the ids of the way.</summary>
    private EnbObjectIdList _ids08;

    /// <summary>+0xC..+0x18: a part for each of them (0x10C bytes each, vtable 00B06320).</summary>
    internal readonly EnbStdVector<EnbLine3DClass> Lines0C = new();

    /// <summary>+0x1C: the part that grows; those behind it are not there yet. +0x20: how far it is.</summary>
    internal int Growing1C { get; private set; }

    /// <inheritdoc cref="Growing1C"/>
    internal float Grown20 { get; private set; }

    // +0x24: the scene, counted. +0x28..+0x3C: the colour, the opacity, the width and the level of a part.
    private IEnbSceneClass? _scene24;
    private readonly Vector3 _colour28;
    private readonly float _opacity34, _width38;
    private readonly int _level3C;

    /// <summary>ConstructStarMapObjectIdPath 007B97F0(client, width, level, colour, opacity) (RET 0x14; raw).</summary>
    public EnbStarMapRouteLine(EnbSClient client, float width, int level, Vector3 colour, float opacity)
    {
        _client00 = client;
        _width38 = width;
        _level3C = level;
        _colour28 = colour;
        _opacity34 = opacity;
        _ids08.Construct();
    }

    /// <summary>DestroyStarMapObjectIdPath 007B98E0.</summary>
    public void Destroy()
    {
        _ids08.Destruct();
        ReleaseLines();
    }

    /// <summary>008469B0(-1) of +8: the last id of the way, 0 without one.</summary>
    public uint LastId => _ids08.Ids.Count is > 0 and var count ? _ids08.Ids.First[count - 1] : 0;

    /// <summary>007B9CD0: no line any more.</summary>
    public void Clear()
    {
        From04 = null;
        foreach (var line in Lines0C.AsSpan())
            if (line.PeekScene() is not null) line.RemoveFromScene();
        ReleaseLines();
    }

    // 007BA3E0 of all parts, 007BA340 of the scene.
    private void ReleaseLines()
    {
        foreach (var line in Lines0C.AsSpan()) line.ReleaseRef();
        Lines0C.Erase(0, Lines0C.Count);
        (_scene24 as EnbRefCountClass)?.ReleaseRef();
        _scene24 = null;
    }

    /// <summary>007B99C0(from, ids, scene, whole) (RET 0x10; raw): another way. With <paramref name="whole"/> it is there at once, else it grows. The first id is the current one of the copy. No start: no
    /// line.</summary>
    public void Set(EnbClientGameObject? from, ref EnbObjectIdList ids, IEnbSceneClass scene, bool whole)
    {
        Clear();
        From04 = from;
        if (from == null) return;
        (scene as EnbRefCountClass)?.AddRef();
        _scene24 = scene;
        fixed (EnbObjectIdList* list = &ids) _ids08.Ids.Assign(&list->Ids);
        _ids08.Current = ids.Current;
        _ids08.SetCurrent(0);
        int count = _ids08.Ids.Count;
        if (count == 0) return;
        Grown20 = 0f;
        Growing1C = whole ? count : 0;
        var place = new Vector3(0f, 0f, Height);
        for (int i = 0; i < count; i++) Lines0C.PushBack(new EnbLine3DClass(default, place, _width38, _colour28.X, _colour28.Y, _colour28.Z, _opacity34) { SortLevel = _level3C });
    }

    /// <summary>StarMapRouteRendererUpdateAnimation 007B9DC0(first) (RET 4; raw), once a frame, when the icons have their places: the parts from <paramref name="first"/> on, those that were flown before
    /// it not. With a sound when a part is there, "starmap_build_1.wav", for the last "starmap_build_destination_1.wav". The line ends when the start is not on the star map (reported, 00B9EF90, line
    /// 0x95), when an object of the way is not there or not on the star map (asserted when it is not the only one, 00B9EF00, line 0xBB), and behind the last.</summary>
    public void Update(uint first)
    {
        if (From04 is not { } from) return;
        int count = _ids08.Ids.Count;
        if (first >= (uint)count)
        {
            Clear();
            return;
        }
        if (EnbStarMapObjectPresentation.FindOrCreate(from, false) is not { } start)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EF90, File, 0x95);
            Clear();
            return;
        }
        var place = start.GetIconPlace();
        int drawn = 0;
        for (int i = 0; i < count; i++)
        {
            bool shown = false;
            if (first == 0) shown = drawn <= Growing1C;
            else first--;
            if (i == Lines0C.Count)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B9EF1C, File, 0xAC);
                Clear();
                return;
            }
            if (_client00.FindClientObjectByObjectId(_ids08.Ids.First[i]) is not { } obj)
            {
                Clear();
                return;
            }
            if (EnbStarMapObjectPresentation.FindOrCreate(obj, false) is not { } data)
            {
                if (count != 1) EnbRetailReport.ReportAssertionFailure(0x00B9EF00, File, 0xBB);
                Clear();
                return;
            }
            var line = Lines0C[i];
            if (!shown)
            {
                if (line.PeekScene() is not null) line.RemoveFromScene();
                continue;
            }
            var to = data.GetIconPlace();
            if (drawn == Growing1C)
            {
                var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
                Grown20 = (dx8.TextureClock - dx8.PreviousTextureClock) * 0.002f + Grown20;
                if (Grown20 >= 1f)
                {
                    Growing1C++;
                    Grown20 = 0f;
                    EnbRslSoundSystem.LoadAudioResource(Growing1C < count ? "starmap_build_1.wav"u8 : "starmap_build_destination_1.wav"u8, 2);
                }
                else to = (to - place) * Grown20 + place;
            }
            line.SetEndpoints(place with { Z = Height }, to);
            if (line.PeekScene() is null) line.AddToScene(_scene24!);
            drawn++;
            place = to;
        }
    }
}
