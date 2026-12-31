using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The sclient's shared resources (sclient vtable 00B03240: vt+0x5C = SClientAcquireSharedResources 00740F60, thunk 00413269; vt+0x60 =
/// SClientReleaseSharedResources 00741B70, thunk 0041894E). 00741180 calls vt+0x5C at 0074128E after its \"rs.ini\" load; the sclient destructor 00741BB0 calls vt+0x60 at
/// 00742187. Not here: 006766E0 / 00676A00 (action.ini) and 0074CA90 (testeffects.ini), whose tables nobody reads (00BE6004; 00BE7D84 only 00750C20, which nothing
/// calls).</summary>
public static class EnbSClientSharedResources
{
    /// <summary>g_sClientSharedResourceRefCount.</summary>
    public static int RefCount;

    /// <summary>00740F60: with the count 0 the pictures of the mouse (007228C0), the skills (00817070), what they can do (00814620), the colours of the gutter, then 00729BF0(the shared string \"cbasset.ini\" 00B93BCC); the count + 1.</summary>
    public static void Acquire(IEnbFileFactory files)
    {
        if (RefCount == 0)
        {
            EnbMousePictures.Acquire();
            EnbSkillNames.Load(files);
            EnbSkillAbilities.Load(files);
            EnbPlayerRelationship.LoadGutterColours(files, "gutter_color.ini");
            EnbLegoDefinition.LoadIni(files, "cbasset.ini");
        }
        RefCount++;
    }

    /// <summary>00741B70: the count - 1; at 0 the pictures of the mouse (00723150), the skills (00816E60), what they can do (00814430), the colours of the gutter (0070AD70), then 00729D60.</summary>
    public static void Release()
    {
        RefCount--;
        if (RefCount == 0)
        {
            EnbMousePictures.Release();
            EnbSkillNames.Release();
            EnbSkillAbilities.Release();
            EnbPlayerRelationship.ReleaseGutterColours();
            EnbLegoDefinition.ReleaseIni();
        }
    }
}
