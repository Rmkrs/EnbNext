using EnbNext.RetailRender;

namespace EnbNext.Engine;

public static partial class EnbShipUtils
{
    /// <summary>ShipVisuals_UpdateDamageAndTractorEffects 00810CF0 (cdecl; thunk 0040EA3E), in the asm order. A null robj reports
    /// ReportFailIfTriggered("!robj" 00B7200C, 00BA7530, 0x260) and returns effectId. With a client and a nonzero effectId: the client's
    /// vt+0x50 (SClientFindLiveEffectById 00727AD0 through 00408FEE) of the id, a found effect MarkEffectTreeForRemoval 006E6E30 (thunk
    /// 0040F20E), and the result is 0. Then each bone i below vt+0xA8, its name vt+0xAC(i): <list type="bullet"> <item>"part0q" (00BA77FC,
    /// _strnicmp 6) with character 6 in '0'..'3' and nothing after it: level = partLevels[digit]; 0 skips the bone; else the damage walk
    /// (below), then by the level: 0 the line 0x286 assert, 1 nothing, 2 / 3 / 4 "d4m03_01" / "d4m_elec01" / "d4m_fire01" for an odd digit,
    /// "d4m02_01" / "d4m_elec02" / "d4m_fire02" for an even one (FormatStringToBuffer 00A266DA of the string as its own format: no '%' in
    /// any, so the text itself), made by the asset manager's (00BDADC0) Create_Render_Obj vt+0x14 (StorePointerResult), put on the bone
    /// (vt+0x84) and released; above 4 the line 0x2AD assert.</item> <item>else "tractor" (00BA778C, 7) or "~weap_" (00BA7784, 6) with a
    /// nonzero tractorLevel: the damage walk, then by tractorLevel: 0 the line 0x2BD assert, 1 nothing, 2 "d4m_smoke01" made and put on the
    /// bone; 3 the damage generator (00BDADC8, EnbGameRandom.Bdadc8) 009D0180(0, 1): nonzero -> "d4m01_01" made and put on the bone, zero ->
    /// "d4m01_02" with the animation "dam01_02a.dam01_02a-1"; 4 "d4m01_01" with "dam01_01a.dam01_01a-1"; above 4 the line 0x2E9 assert. An
    /// animated one: made; when made, the asset manager's Get_HAnim vt+0x28 (0057B6B0 stores it as it is), with an animation the generator's
    /// 009D0180(0, frames - 1) as a float frame and the object's Set_Animation vt+0x9C(anim, frame, 1); the object put on the bone, the
    /// animation released; then the object released.</item> </list> The damage walk: the bone's objects (vt+0x74, read once) from the last
    /// down; each one (vt+0x78, referenced) whose name (vt+0x10) starts "d4m" (00BA77F8, 3) or "mobdam" (00BA77F0, 6) is removed (vt+0x6C)
    /// and released; any other is left on the bone. Retail keeps the reference vt+0x78 gave it (the jump at 008118F0 goes past the release),
    /// so every change of the damage would leak one for each of them; here it is released. The asserts are ReportAssertionFailure("0"
    /// 00B6E944, 00BA7530, line). Then each sub-object k below vt+0x60 (vt+0x64, StorePointerResult) gets 00810CF0(it, partLevels,
    /// tractorLevel, null, 0, 0) and is released. Returns effectId, or 0 when the effect was looked up. unused5 is never read.</summary>
    public static int UpdateDamageAndTractorEffects(EnbRenderObjClass? robj, ReadOnlySpan<int> partLevels, int tractorLevel,
        IEnbGameObjectClient? client, int unused5, int effectId)
    {
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00BA7530, 0x260);
            return effectId;
        }
        int result = effectId;
        if (client is not null && effectId != 0)
        {
            var effect = client.FindLiveEffectById(unchecked((uint)effectId));
            effect?.MarkTreeForRemoval();
            result = 0;
        }
        int bones = robj.GetNumBones();
        for (int bone = 0; bone < bones; bone++)
        {
            string name = robj.GetBoneName(bone)!;
            if (EnbAttachEffectObject.StrNICmp(name, "part0q", 6) == 0 && name.Length == 7 && name[6] >= '0' && name[6] <= '3')
            {
                int digit = name[6] - '0';
                int level = partLevels[digit];
                if (level == 0) continue;
                RemoveDamageObjects(robj, bone);
                bool odd = (digit & 1) != 0;
                switch (level)
                {
                    case 0: Assert(0x286); break;
                    case 1: break;
                    case 2: PutOnBone(robj, bone, odd ? "d4m03_01" : "d4m02_01"); break;
                    case 3: PutOnBone(robj, bone, odd ? "d4m_elec01" : "d4m_elec02"); break;
                    case 4: PutOnBone(robj, bone, odd ? "d4m_fire01" : "d4m_fire02"); break;
                    default: Assert(0x2AD); break;
                }
                continue;
            }
            if (EnbAttachEffectObject.StrNICmp(name, "tractor", 7) != 0 && EnbAttachEffectObject.StrNICmp(name, "~weap_", 6) != 0)
                continue;
            if (tractorLevel == 0) continue;
            RemoveDamageObjects(robj, bone);
            switch (tractorLevel)
            {
                case 0: Assert(0x2BD); break;
                case 1: break;
                case 2: PutOnBone(robj, bone, "d4m_smoke01"); break;
                case 3:
                    if (EnbGameRandom.Bdadc8.Pick(0, 1) != 0) PutOnBone(robj, bone, "d4m01_01");
                    else PutAnimatedOnBone(robj, bone, "d4m01_02", "dam01_02a.dam01_02a-1");
                    break;
                case 4: PutAnimatedOnBone(robj, bone, "d4m01_01", "dam01_01a.dam01_01a-1"); break;
                default: Assert(0x2E9); break;
            }
        }
        int count = robj.GetNumSubObjects();
        for (int k = 0; k < count; k++)
        {
            var sub = robj.GetSubObject(k);
            UpdateDamageAndTractorEffects(sub, partLevels, tractorLevel, null, 0, 0);
            sub?.ReleaseRef();
        }
        return result;
    }

    private static void Assert(int line) => EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B6E944, 0x00BA7530, line);

    private static EnbW3DAssetManager Assets() =>
        EnbW3DAssetManager.Instance!;

    // The walk both branches of 00810CF0 run before they add: from the last object on the bone down.
    private static void RemoveDamageObjects(EnbRenderObjClass robj, int bone)
    {
        for (int j = robj.GetNumSubObjectsOnBone(bone) - 1; j >= 0; j--)
        {
            var obj = robj.GetSubObjectOnBone(j, bone);
            if (obj is null) continue;
            string objName = obj.GetName()!;
            if (EnbAttachEffectObject.StrNICmp(objName, "d4m", 3) == 0 || EnbAttachEffectObject.StrNICmp(objName, "mobdam", 6) == 0)
                robj.RemoveSubObject(obj);
            obj.ReleaseRef();
        }
    }

    private static void PutOnBone(EnbRenderObjClass robj, int bone, string asset)
    {
        var made = Assets().CreateRenderObj(asset);
        if (made is null) return;
        robj.AddSubObjectToBone(made, bone);
        made.ReleaseRef();
    }

    private static void PutAnimatedOnBone(EnbRenderObjClass robj, int bone, string asset, string animation)
    {
        var made = Assets().CreateRenderObj(asset);
        if (made is null) return;
        var anim = Assets().GetHAnim(animation);
        if (anim is not null)
        {
            int frame = EnbGameRandom.Bdadc8.Pick(0, anim.GetNumFrames() - 1);
            made.SetAnimation(anim, (float)frame, 1);
        }
        robj.AddSubObjectToBone(made, bone);
        anim?.ReleaseRef();
        made.ReleaseRef();
    }
}
