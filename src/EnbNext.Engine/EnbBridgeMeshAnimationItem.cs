using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The bridge mesh's animation request (0x30, vtable 00AF5D94): vt+0 005DCED0 (005DD2E0, then FreeMemory), vt+4 the
/// base 005B9790, vt+8 005DD3C0 (the frame step), vt+0xC 005DD720, vt+0x10 005DCEB0; +0x20 the combo data (a
/// HAnimComboDataClass from the 0x18 pool C00708), +0x24 Cycle, +0x25 DeleteSelf, +0x26 the reverse flag, +0x28 the start
/// frame, +0x2C the end frame (-1: the last). Made by ConstructUiMeshAnimationRequest 00413A66 (by name) and 005DCF00 (with an
/// animation). Type: +0x30.</summary>
public sealed class EnbBridgeMeshAnimationItem : EnbBridgeMeshItem
{
    /// <summary>+0x20</summary>
    public EnbHAnimComboEntry? Combo20;
    /// <summary>+0x24</summary>
    public byte Cycle24;
    /// <summary>+0x25</summary>
    public byte DeleteSelf25;
    /// <summary>+0x26</summary>
    public byte Reverse26;
    /// <summary>+0x28</summary>
    public int StartFrame28;
    /// <summary>+0x2C</summary>
    public int EndFrame2C;

    /// <summary>DAT_00B84AD4: the -FASTANIM test still to run (1 in the image).</summary>
    public static bool FastAnimCheckPending = true;
    /// <summary>DAT_00BE5D80: -FASTANIM was given.</summary>
    public static bool FastAnim;
    // "-FASTANIM" 00B84B80.
    private static readonly byte[] FastAnimArgument = "-FASTANIM\0"u8.ToArray();

    // The common head of 00413A66 / 005DCF00: +8 / +0xC = 0, +4's vtable 00AF3274, +0x14 the mesh, +0x10 = this, +0x18 =
    // +0x1C = -1, the three bytes, +0x20 = 0, +0x28 / +0x2C the frames, the vtable 00AF5D94.
    private EnbBridgeMeshAnimationItem(EnbBridgeInterfaceMesh? mesh, byte cycle, byte deleteSelf, byte reverse, int start, int end)
        : base(mesh!)
    {
        Cycle24 = cycle;
        DeleteSelf25 = deleteSelf;
        Reverse26 = reverse;
        Combo20 = null;
        StartFrame28 = start;
        EndFrame2C = end;
    }

    /// <summary>ConstructUiMeshAnimationRequest 00413A66(mesh, name, cycle, deleteSelf, reverse, start, end) (thiscall on
    /// the 0x30 block): the head; no mesh -&gt; ReportFailIfTriggered("!uimesh" 00B7F1D4, 00B84AF8, 0x24); no name -&gt;
    /// ("!anim_name" 00B84AE8, 0x25); else the asset manager (DAT_00BFAEE0) Get_HAnim vt+0x28(name): none -&gt; "%s.w3d"
    /// (00B84AE0) loaded through vt+8 (Load_3D_Assets), vt+0x28(name) again (its result not kept) and
    /// ReportFailIfTriggered("!anim" 00B84AD8, 0x34); found -&gt; 005DD030(it).</summary>
    public static EnbBridgeMeshAnimationItem Construct(EnbBridgeInterfaceMesh? mesh, string? name, byte cycle, byte deleteSelf,
        byte reverse, int start, int end)
    {
        var item = new EnbBridgeMeshAnimationItem(mesh, cycle, deleteSelf, reverse, start, end);
        if (mesh is null)
            EnbRetailReport.ReportFailIfTriggered(0x00B7F1D4, 0x00B84AF8, 0x24);
        else if (name is null)
            EnbRetailReport.ReportFailIfTriggered(0x00B84AE8, 0x00B84AF8, 0x25);
        else
        {
            var assets = EnbW3DAssetManager.Instance!;
            var anim = assets.GetHAnim(name);
            if (anim is null)
            {
                assets.Load3DAssets(name + ".w3d");
                assets.GetHAnim(name)?.ReleaseRef(); // retail drops the answer with its reference
                EnbRetailReport.ReportFailIfTriggered(0x00B84AD8, 0x00B84AF8, 0x34);
            }
            else
            {
                item.SetAnimation(anim);
            }
        }
        return item;
    }

    /// <summary>005DCF00(mesh, anim, cycle, deleteSelf, reverse, start, end) (thiscall RET 0x1C): the head; no mesh -&gt;
    /// ReportFailIfTriggered("!uimesh" 00B7F1D4, 00B84AF8, 0x42); no animation -&gt; (00B84B28, 0x43); else
    /// 005DD030(anim) (thunk 0040C63A).</summary>
    public static EnbBridgeMeshAnimationItem Construct(EnbBridgeInterfaceMesh? mesh, EnbHAnimClass? anim, byte cycle,
        byte deleteSelf, byte reverse, int start, int end)
    {
        var item = new EnbBridgeMeshAnimationItem(mesh, cycle, deleteSelf, reverse, start, end);
        if (mesh is null)
            EnbRetailReport.ReportFailIfTriggered(0x00B7F1D4, 0x00B84AF8, 0x42);
        else if (anim is null)
            EnbRetailReport.ReportFailIfTriggered(0x00B84B28, 0x00B84AF8, 0x43);
        else
            item.SetAnimation(anim);
        return item;
    }

    /// <summary>005DD030(anim) (thiscall RET 4): the first time (00B84AD4) a CommandLineIterator Reset(0, 0) and
    /// NextArgMatch("-FASTANIM") sets 00BE5D80 on a match, then 00B84AD4 = 0. Cycle and DeleteSelf both set -&gt;
    /// ReportFailIfTriggered("Cycle &amp;&amp; DeleteSelf" 00B84B68, 00B84AF8, 0x55), Cycle = 0. +0x20 = a 0x18 block of the
    /// pool C00708 (005170F0) made by 00931350(1); none -&gt; ("!AnimComboData" 00B84B54, 0x59) and return. Its old
    /// animation released, +0 = anim (no reference added: Get_HAnim gave one), 009314F0. start = the start frame clamped to
    /// 0 .. frames - 1 (FILD, stored as a float, compared with 0.0f 00AE7244 and the exact frames - 1), __ftol; end = -1
    /// -&gt; frames - 1, else clamped alike; start above end -&gt; ("StartFrame &gt; EndFrame" 00B84B38, 0x69) and swapped.
    /// The combo's +8 = its +4, +4 = (float)(reverse ? end: start).</summary>
    public void SetAnimation(EnbHAnimClass anim)
    {
        if (FastAnimCheckPending)
        {
            var arguments = new EnbCommandLineIterator();
            arguments.Reset(0, 0);
            arguments.Index0 = -1;
            if (arguments.NextArgMatch(FastAnimArgument) is not null) FastAnim = true;
            FastAnimCheckPending = false;
        }
        if (Cycle24 != 0 && DeleteSelf25 != 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B84B68, 0x00B84AF8, 0x55);
            Cycle24 = 0;
        }
        // 005170F0(C00708), then 00931350(1).
        EnbHAnimComboEntry? combo = EnbHAnimComboEntryPool.Allocate(true);
        Combo20 = combo;
        if (combo is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B84B54, 0x00B84AF8, 0x59);
            return;
        }
        combo.Anim?.ReleaseRef();
        combo.Anim = anim;
        combo.BuildDefaultPivotMap();
        int last = anim.GetNumFrames() - 1;
        StartFrame28 = ClampFrame(StartFrame28, last);
        EndFrame2C = EndFrame2C == -1 ? anim.GetNumFrames() - 1 : ClampFrame(EndFrame2C, last);
        if (StartFrame28 > EndFrame2C)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B84B38, 0x00B84AF8, 0x69);
            (StartFrame28, EndFrame2C) = (EndFrame2C, StartFrame28);
        }
        float frame = Reverse26 != 0 ? EndFrame2C : StartFrame28;
        combo.PrevFrame = combo.Frame;
        combo.Frame = frame;
    }

    // 005DD14B..005DD180: the frame as a float (FST), below 0.0f -> 0.0f; above the exact last frame (FCOMP, neither C0
    // nor C3) -> the last; else the float; __ftol.
    private static int ClampFrame(int frame, int last)
    {
        float f = frame;
        if (frame < 0) return 0;
        if ((double)f > last) return last;
        return unchecked((int)EnbX87.Ftol(f));
    }

    /// <summary>vt+8 = 005DD3C0(dt) (thiscall RET 4), the frame step: no +0x20 -&gt;
    /// ReportFailIfTriggered("!AnimComboData" 00B84B54, 00B84AF8, 0x82), false; no animation -&gt; ("!anim" 00B84AD8,
    /// 0x87), false. rate = the animation's vt+0x14 (a float), cur = the combo's frame; 00BE5D80 and 0042EC60(0x10, 0),
    /// (0x11, 0), (0x12, 0) all true -&gt; rate = rate * 4.0 (00AF3F10). The mesh's +0x70: bit 1 -&gt; step 0.0f, else
    /// bit 0 -&gt; 1.0f (00AE7240), else rate * dt. Reverse: f = cur - step, past = start above f; else f = step + cur,
    /// past = end below f (or unordered). Past: the entry flag (+0x60[+0x18]) cleared and +0x18 = -1 when set (noted);
    /// Cycle -&gt; r = fmod(f - start, end - start) (00A26E5A), the frame = (r below 0 or unordered ? end: start) + r;
    /// else clamped to the start (reverse; f below it or unordered) or the end (f above it). A frame unequal to cur
    /// (ordered) -&gt; the combo's +8 = its +4, +4 = the frame. 00931D10(mesh +0x2C, combo). Noted -&gt; the event
    /// {this, 3, -1}; changed -&gt; {this, 0, __ftol(f)} (f before the past handling). False only when past with
    /// DeleteSelf.</summary>
    public override bool Slot08(float dt)
    {
        var combo = Combo20;
        if (combo is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B84B54, 0x00B84AF8, 0x82);
            return false;
        }
        var anim = combo.Anim;
        if (anim is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B84AD8, 0x00B84AF8, 0x87);
            return false;
        }
        float rate = anim.GetFrameRate();
        float current = combo.Frame;
        if (FastAnim && EnbInputHandlers.KeyboardQuery(0x10, 0) && EnbInputHandlers.KeyboardQuery(0x11, 0)
            && EnbInputHandlers.KeyboardQuery(0x12, 0))
            rate = (float)(rate * 4.0);
        int flags = Mesh14.Field70;
        float step;
        if ((flags & 2) == 2) step = 0f;
        else if ((flags & 1) == 1) step = 1f;
        else step = rate * dt;
        float f;
        bool past;
        if (Reverse26 != 0)
        {
            f = current - step;
            past = StartFrame28 > (double)f;
        }
        else
        {
            f = step + current;
            past = !(EndFrame2C >= (double)f);
        }
        bool noted = false;
        float frame = f;
        if (past)
        {
            if (Entry18 != -1)
            {
                Mesh14.Flags5C.Vector![Entry18] = 0;
                Entry18 = -1;
                noted = true;
            }
            if (Cycle24 != 0)
            {
                float start = StartFrame28;
                int length = EndFrame2C - StartFrame28;
                double r = EnbX87.CrtFmod(f - start, length);
                frame = !(r >= 0.0) ? (float)(EndFrame2C + r) : (float)(start + r);
            }
            else if (Reverse26 != 0)
            {
                if (!(f >= (double)StartFrame28)) frame = StartFrame28;
            }
            else if (f > (double)EndFrame2C)
            {
                frame = EndFrame2C;
            }
        }
        bool changed = false;
        if (!(frame == current || float.IsNaN(frame) || float.IsNaN(current)))
        {
            changed = true;
            combo.PrevFrame = combo.Frame;
            combo.Frame = frame;
        }
        Mesh14.HAnimCombo2C!.Add(combo);
        if (noted) NotifyMesh(3);
        if (changed) NotifyMesh(0, unchecked((int)EnbX87.Ftol(f)));
        return !(past && DeleteSelf25 != 0);
    }

    /// <summary>vt+0xC = 005DD720: 00931D60(mesh +0x2C, +0x20) (the entry deleted from the combo), then the event
    /// {this, 2, -1}.</summary>
    public override void Slot0C()
    {
        Mesh14.HAnimCombo2C!.Delete(Combo20);
        NotifyMesh(2);
    }

    /// <summary>vt+0x10 = 005DCEB0: this.</summary>
    public override EnbBridgeMeshItem? Slot10() => this;

    /// <summary>005DD2E0 (fastcall): the vtable 00AF5D94; +0x20 set -&gt; 00931410 (its references released) and back onto
    /// the C00708 pool (under the lock C00718, the free count C00710 + 1), +0x20 = 0; then the base's 005B9740 steps.</summary>
    protected override void Destruct()
    {
        var combo = Combo20;
        if (combo is not null)
        {
            combo.Release();
            EnbHAnimComboEntryPool.Free(combo);
            Combo20 = null;
        }
        base.Destruct();
    }
}
