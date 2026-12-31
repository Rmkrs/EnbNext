using EnbUiPlace = (float X, float Y, float Scale);

namespace EnbNext.RetailRender;

/// <summary>The 0x34C UI sort sub-list (vtable 00AFF304) the 0x74 layered list builds: twice in its
/// constructor 006DA930 and once for each pushed UI (006DB380). Built inline at each site: 0097CF10 (the static-sort
/// list, <see cref="EnbStaticSortList"/>), then +0x324 the reference-count mixin (vtable 00AE7FB0, then 00AFF2F8) with its
/// count +0x328 = 1, +0x32C the UI (0 from 006DA930), +0x330 the vector's allocator byte, +0x334..+0x33C the
/// picture-in-picture scene vector (empty), +0x340 the index (0 from 006DA930, the layered list's count from 006DB380),
/// +0x344 = 0x20 (the lowest level added), +0x348 = 0 (the highest). Vtable 00AFF304: vt+0 006DAD10 (the scalar deleting
/// destructor), vt+4 006DC8B0 (<see cref="Add"/>), vt+8 0097D0A0 (the base's RenderBuckets). The mixin's vt+0 is 0045CC10
/// (Delete_This); its release is inline at every site: <c>if (--obj-&gt;+0x328 == 0) obj-&gt;+0x324-&gt;vt[0]()</c>.</summary>
public sealed class EnbUiSortSubList : EnbStaticSortList
{
    /// <summary>+0x328: the mixin's reference count, 1 after the constructor.</summary>
    public int RefCount = 1;
    /// <summary>+0x32C: the UI 006DB380 builds the sub-list for (its argument); null from 006DA930.</summary>
    public readonly object? Interface;
    /// <summary>+0x334..+0x33C (allocator byte +0x330): the picture-in-picture scenes, highest level first (006DCAD0).
    /// Plain pointers: the vector holds no reference.</summary>
    public readonly EnbStdVector<EnbUiPipScene> PipScenes = new();
    /// <summary>+0x340: the sub-list's position in the layered list's vector: the count when 006DB380 built it (0 from
    /// 006DA930), rewritten by 006DB380 / 006DB6D0 / 006DB950 as entries move.</summary>
    public int Index;
    /// <summary>+0x344: the lowest level <see cref="Add"/> saw; 0x20 after the constructor and after each render.</summary>
    public uint LowestLevel = 0x20;
    /// <summary>+0x348: the highest level <see cref="Add"/> saw; 0 after the constructor and after each render.</summary>
    public uint HighestLevel;

    /// <summary>The two sub-lists 006DA930 builds (+0x32C 0, +0x340 0).</summary>
    public EnbUiSortSubList() { }

    /// <summary>The sub-list 006DB380 builds for a pushed interface: +0x32C the interface, +0x340 the layered list's
    /// count at that point.</summary>
    public EnbUiSortSubList(object? ui, int index)
    {
        Interface = ui;
        Index = index;
    }

    /// <summary>The inline add: +0x328 + 1.</summary>
    public void AddRef() => RefCount++;

    /// <summary>The inline release: +0x328 - 1, and at 0 the mixin's vt+0 (0045CC10, Delete_This: the scalar deleting
    /// destructor with 1).</summary>
    public void ReleaseRef()
    {
        if (--RefCount == 0) ScalarDeletingDestructor(1);
    }

    /// <summary>vt+4 006DC8B0(obj, level): +0x344 = level when level is below it, +0x348 = level when level is above it
    /// (unsigned), then 0097D060(obj, level) (the base's Add).</summary>
    public override void Add(EnbRenderObjClass obj, uint level)
    {
        if (level < LowestLevel) LowestLevel = level;
        if (level > HighestLevel) HighestLevel = level;
        base.Add(obj, level);
    }

    /// <summary>006DCAD0(pip): null -&gt; ReportFailIfTriggered(00B92B18, the file 00B929C8, 0x316) and nothing more;
    /// else the scene inserted (006DDCA0, one element) before the first entry whose level (+0x10) is not above the new
    /// one's (unsigned), or at the end (the vector's growth: count + max(count, 1)).</summary>
    public void AddPipScene(EnbUiPipScene? pip)
    {
        if (pip is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92B18, 0x00B929C8, 0x316);
            return;
        }
        var scenes = PipScenes.AsSpan();
        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].Level <= pip.Level)
            {
                PipScenes.Insert(i, 1, pip);
                return;
            }
        }
        PipScenes.Insert(PipScenes.Count, 1, pip);
    }

    /// <summary>006DCD50(pip): null -&gt; ReportFailIfTriggered(00B92B18, 00B929C8, 0x324); else the first entry equal to
    /// it removed (the rest copied down one, end - 4); not found -&gt; ReportFailIfTriggered("find( ... PIPScenes.end()"
    /// 00B92B34, 00B929C8, 0x327).</summary>
    public void RemovePipScene(EnbUiPipScene? pip)
    {
        if (pip is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92B18, 0x00B929C8, 0x324);
            return;
        }
        var scenes = PipScenes.AsSpan();
        for (int i = 0; i < scenes.Length; i++)
        {
            if (ReferenceEquals(scenes[i], pip))
            {
                PipScenes.Erase(i, i + 1);
                return;
            }
        }
        EnbRetailReport.ReportFailIfTriggered(0x00B92B34, 0x00B929C8, 0x327);
    }

    /// <summary>Not in retail: <see cref="RenderPipLayers"/> will draw something; each window that is closed has a list too.</summary>
    internal bool HasSomething => PipScenes.Count > 0 || LowestLevel <= HighestLevel;

    /// <summary>Not in retail: the player has put the window there; while it is drawn.</summary>
    internal EnbUiPlace? Place;

    /// <summary>006DC8F0(scene ref, camera ref) (thiscall, RET 8; both are addresses the walk reads through at each
    /// render, here passed as what they hold), the levels between the picture-in-picture scenes. No scene in +0x334 (begin
    /// null or (end - begin) &amp; ~3 zero): +0x344 above +0x348 (unsigned) returns with both kept; otherwise 00919070(this),
    /// +4 = min(+0x344, 0x20), +8 = min(+0x348, 0x20) (unsigned), WW3DRenderScene(scene, camera, 0, 0, (0, 0, 0)). With
    /// scenes: the window top starts at +0x348; per entry (highest level first) when the top is above its level (a signed
    /// compare, JLE) 00919070(this), +8 = min(top, 0x20), +4 = min(level, 0x20) (unsigned) and the same render; the top
    /// becomes level - 1, 00919080, the entry's 006DC7C0. After the last entry (the end re-read each pass) the same window
    /// test once more against +0x344. Then +0x344 = 0x20, +0x348 = 0.</summary>
    public void RenderPipLayers(EnbSimpleSceneClass? scene, EnbCameraClass? camera)
    {
        if (PipScenes.Count == 0)
        {
            if (LowestLevel > HighestLevel) return;
            EnbWW3D.SetStaticSortList(this);
            MinLevel = LowestLevel > 0x20 ? 0x20 : LowestLevel;
            MaxLevel = HighestLevel > 0x20 ? 0x20 : HighestLevel;
            EnbWW3D.RenderScene(scene!, camera!, false, false, System.Numerics.Vector3.Zero);
        }
        else
        {
            int top = (int)HighestLevel;
            int index = 0;
            EnbUiPipScene? entry = PipScenes[0];
            uint level = entry.Level;
            while (true)
            {
                if (top > (int)level)
                {
                    EnbWW3D.SetStaticSortList(this);
                    MaxLevel = (uint)top > 0x20 ? 0x20 : (uint)top;
                    MinLevel = level > 0x20 ? 0x20 : level;
                    EnbWW3D.RenderScene(scene!, camera!, false, false, System.Numerics.Vector3.Zero);
                }
                if (entry is null) break;
                top = (int)(level - 1);
                EnbWW3D.ResetStaticSortList();
                if (entry.Scene is { } inner) inner.TakesFault ??= scene?.TakesFault;     // not in retail: what is in a window goes alone as the window's own elements do
                if (Place is { } at) entry.RenderPlaced(at);
                else entry.Render();
                index++;
                if (index != PipScenes.Count)
                {
                    entry = PipScenes[index];
                    level = entry.Level;
                    continue;
                }
                level = LowestLevel;
                entry = null;
            }
        }
        LowestLevel = 0x20;
        HighestLevel = 0;
    }

    /// <summary>006DAD40 (from vt+0 006DAD10): the vector's storage freed and +0x334..+0x33C = 0 (the entries are not
    /// released), the mixin's vtable back to 00AE7FB0, then 0097CFF0 (the base's destructor).</summary>
    protected override void Destruct()
    {
        PipScenes.Tidy();
        base.Destruct();
    }
}

/// <summary>The 0x14-byte picture-in-picture scene entry 006DC0A0 allocates and 006DC2F0 constructs, held in the sub-list's
/// +0x334 vector and rendered by 006DC7C0: +0 the sub-list (a counted pointer), +4 the scene, +8 the camera (each with its
/// count +4 raised), +0xC the polygon budget, +0x10 the level.</summary>
public sealed class EnbUiPipScene
{
    /// <summary>+0: the sub-list (its +0x328 counted).</summary>
    public EnbUiSortSubList? SubList;
    /// <summary>+4: the scene (its +4 counted).</summary>
    public EnbSimpleSceneClass? Scene;
    /// <summary>+8: the camera (its +4 counted).</summary>
    public EnbCameraClass? Camera;
    /// <summary>+0xC: the polygon budget 006DC7C0 passes to Optimize_LODs 0096F180 (006DC0A0 adds it to the layered
    /// list's +0x70, 006DC380 takes it off).</summary>
    public float PolyBudget;
    /// <summary>+0x10: the level (higher first in the vector).</summary>
    public uint Level;

    /// <summary>006DC2F0(subList by value, &amp;scene, &amp;camera, time offset, level): +0 = the sub-list and its +0x328 + 1;
    /// +4 = *scene and its +4 + 1; +8 = *camera and its +4 + 1; +0xC, +0x10; then the by-value sub-list argument's
    /// destructor (+0x328 - 1, at 0 the mixin's vt+0). The caller copy-constructs that argument (+0x328 + 1) before the
    /// call (006DC0A0, RefCountedPointerCopyCtor).</summary>
    public EnbUiPipScene(EnbUiSortSubList? subList, EnbSimpleSceneClass? scene, EnbCameraClass? camera, float polyBudget, uint level)
    {
        SubList = subList;
        if (subList is not null) subList.RefCount++;
        Scene = scene;
        if (scene is not null) scene.RefCount++;
        Camera = camera;
        if (camera is not null) camera.RefCount++;
        PolyBudget = polyBudget;
        Level = level;
        subList?.ReleaseRef();
    }

    // Its part of the screen where the window lies now; what is beyond the edge of the screen is cut off, of the picture too.
    internal void RenderPlaced(EnbUiPlace at)
    {
        var camera = Camera!;
        var (from, to) = (camera.ViewportMin, camera.ViewportMax);
        camera.GetProjectionBounds(out var min, out var max);
        System.Numerics.Vector2 shift = new(at.X, at.Y), low = from * at.Scale + shift, high = to * at.Scale + shift, size = high - low;
        var (first, last) = (System.Numerics.Vector2.Clamp(low, default, System.Numerics.Vector2.One), System.Numerics.Vector2.Clamp(high, default, System.Numerics.Vector2.One));
        if (!(last.X > first.X && last.Y > first.Y)) return;
        var plane = max - min;
        var (cut, end) = ((first - low) / size, (last - low) / size);
        (camera.ViewportMin, camera.ViewportMax) = (first, last);
        camera.SetProjectionBounds(new(min.X + cut.X * plane.X, max.Y - end.Y * plane.Y), new(min.X + end.X * plane.X, max.Y - cut.Y * plane.Y));
        try { Render(); }
        finally
        {
            (camera.ViewportMin, camera.ViewportMax) = (from, to);
            camera.SetProjectionBounds(min, max); // which makes its projection anew too
        }
    }

    /// <summary>006DC7C0(scene ref, camera ref) (thiscall on the entry, RET 8; both stack arguments unused): 0096F060
    /// (RendererResetScenePassState, the predictive LOD optimizer's reset); +4's vt+0x64 (CheckVisibility) with +8;
    /// 0096F180 (Optimize_LODs) with +0xC; WW3DRenderScene 00917C80(+4, +8, no target clear, z clear, colour (0, 0, 0));
    /// then +4's vt+0x14(0) iterator: until vt+0xC (IsDone), vt+0x10 (CurrentItem) whose vt+0xC class id is 0x10002 (the
    /// proxy) with a non-null +0x8C gets (+0x8C)'s vt+0x50 (Set_Transform) with its +0x90, then vt+8 (Next); last +4's
    /// vt+0x18 with the iterator.</summary>
    public void Render() => Render(Scene!, Camera!, PolyBudget);

    /// <summary>The same for a scene that is in no list: a window of Next's own draws one over its frame.</summary>
    public static void Render(EnbSimpleSceneClass scene, EnbCameraClass camera, float polyBudget)
    {
        EnbPredictiveLodOptimizer.Clear();
        scene.CheckVisibility(camera);
        EnbPredictiveLodOptimizer.Optimize(polyBudget);
        EnbWW3D.RenderScene(scene, camera, false, true, System.Numerics.Vector3.Zero);
        var iterator = scene.CreateIterator(false);
        if (!iterator.IsDone())
        {
            do
            {
                var obj = iterator.CurrentItem()!;
                if (obj.GetClassId() == 0x10002)
                {
                    var proxy = (EnbProxyRenderObj)obj;
                    if (proxy.Wrapped is { } wrapped) wrapped.SetTransform(in proxy.WrappedTransform);
                }
                iterator.Next();
            } while (!iterator.IsDone());
        }
        scene.DestroyIterator(iterator);
    }
}
