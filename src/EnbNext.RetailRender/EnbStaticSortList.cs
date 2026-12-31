namespace EnbNext.RetailRender;

/// <summary>The static-sort list: the 0x324-byte object 0097CF10 makes at WW3D init 00917660 (vtable 00B12CB4; DAT_00BFAE6C
/// = DAT_00BFAE68, deleted in 00917730 through vt+0(1)). 00919000 fills its buckets through vt+4 (Add); vt+8 renders and
/// empties them. Its vt+0 is the scalar deleting destructor 0097CF70 itself (not 0045CC10). 0097CF10 writes the base vtable
/// 00AFF324, +4 = 1, +8 = 0x20 and the 33 empty buckets, then 00B12CB4. The 0x34C UI sub-list
/// (<see cref="EnbUiSortSubList"/>) is built on it and carries its own reference count at +0x328; this list has none.</summary>
public class EnbStaticSortList : EnbStaticSortListClass
{
    /// <summary>+4: the lowest bucket 0097D0A0 walks; 1 after 0097CF10.</summary>
    public uint MinLevel = 1;
    /// <summary>+8: the highest bucket 0097D0A0 walks (its start); 0x20 after 0097CF10.</summary>
    public uint MaxLevel = 0x20;
    /// <summary>+0xC: 33 multi-lists, stride 0x18.</summary>
    public EnbMultiListClass<EnbRenderObjClass>[] Buckets = NewBuckets();

    private static EnbMultiListClass<EnbRenderObjClass>[] NewBuckets()
    {
        var buckets = new EnbMultiListClass<EnbRenderObjClass>[33];
        for (int i = 0; i < buckets.Length; i++) buckets[i] = new EnbMultiListClass<EnbRenderObjClass>();
        return buckets;
    }

    /// <summary>vt+4 = 0097D060(obj, level), reached through 00919000: nothing for level 0 or above 0x20; otherwise the
    /// object linked into bucket level (009D1160 on +0xC + level*0x18 with obj+0x10), and when it was linked its reference
    /// count (+4) + 1.</summary>
    public override void Add(EnbRenderObjClass obj, uint level)
    {
        if (level == 0 || level >= 0x21) return;
        if (Buckets[level].AddTail(obj)) obj.RefCount++;
    }

    /// <summary>vt+8 (slot 00B12CBC) = 0097D0A0 EnbStaticSortRenderBuckets(rinfo): from bucket +8 down to bucket +4
    /// (unsigned: nothing when +8 is below +4; the test re-reads +4 each step), each popped (009D1430) object rendered as
    /// 009661C0 does (hook +0x88 vt+4 / vt+8, or vt+0x24) and released (vt+0 at 0); after a bucket that rendered, the
    /// mesh renderer flush 0097AF40 (00C07630).
    /// Not in retail, which ends there: an object that throws is left out when the scene that is drawn says so (<see cref="EnbSimpleSceneClass.TakesFault"/>).</summary>
    public override void RenderBuckets(ref EnbRenderInfoClass rinfo, EnbMeshRenderer renderer)
    {
        uint level = MaxLevel;
        if (level < MinLevel) return;
        var scene = EnbWW3D.SceneInRender;
        do
        {
            // +4 of 0 lets the unsigned walk go below bucket 0; retail then reads before the buckets and the port's
            // index faults (the natural exception).
            var bucket = Buckets[(int)level];
            bool rendered = false;
            while (bucket.PopFirst() is { } obj)
            {
                if (scene?.RestsAfterFaults?.Invoke(obj, true) != true)
                {
                    var (passes, overflow, depth) = (rinfo.PassCount, rinfo.PassOverflow, rinfo.OverrideDepth);
                    try
                    {
                        if (obj.Hook is { } hook)
                        {
                            if (hook.PreRender(obj, ref rinfo))
                            {
                                obj.Render(ref rinfo);
                                rendered = true;
                            }
                            hook.PostRender(obj, ref rinfo);
                        }
                        else
                        {
                            obj.Render(ref rinfo);
                            rendered = true;
                        }
                        scene?.WasDrawn?.Invoke(obj, true);
                    }
                    catch (Exception fault) when (scene?.TakesFault?.Invoke(scene, obj, fault, true) == true)
                    {
                        rinfo.PopTo(passes, overflow, depth);
                        rendered = true;        // it may have given the renderer something before it threw
                    }
                }
                obj.ReleaseRef();
            }
            if (rendered) renderer.Flush();
            level--;
        } while (MinLevel <= level);
    }

    /// <summary>0097CFF0: the 33 buckets from 32 down to 0, each popping (009D1430) and releasing every object, then
    /// destroyed (009D0FE0); the base vtable 00AFF324. vt+0 0097CF70 is the scalar deleting destructor over it.</summary>
    protected override void Destruct()
    {
        for (int i = 32; i >= 0; i--)
            while (Buckets[i].PopFirst() is { } obj) obj.ReleaseRef();
    }
}
