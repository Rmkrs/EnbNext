using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The client's ship utilities (shipu*.cpp, 00BA7530): the engine-glow toggle 00810750 InitializeShipVisualEffects
/// 006FCB70 runs on a ship's render object.</summary>
public static partial class EnbShipUtils
{
    /// <summary>00810750(robj, on) (cdecl; thunk 004164E6), in its order: a null robj reports
    /// ReportFailIfTriggered("!robj" 00B7200C, 00BA7530, 0x219) and returns. Every bone i below vt+0xA8 (Get_Num_Bones),
    /// its name vt+0xAC(i): a name whose first 7 characters are "exhaust" (00B9425C, _strnicmp 00A3EE70) -&gt; each of the
    /// vt+0x74(i) objects on the bone (vt+0x78(j, i), referenced) Set_Hidden vt+0x184(!on) and released; else a
    /// 4-character name starting "eng" (00BA7720, 3 characters) with a digit last -&gt; with no object on the bone
    /// (vt+0x74) the asset manager's (00BDADC0) Create_Render_Obj vt+0x14 of "p-eng1" .. "p-eng4" (00BA7718, 00BA7710,
    /// 00BA7708, 00BA7700), each one made put on the bone (vt+0x84) and held in one slot until the next is made (the last
    /// released at the end); then each object on the bone as for "exhaust". Then each sub-object k below vt+0x60
    /// (vt+0x64(k), referenced) gets 00810750(it, on) and is released.</summary>
    public static void SetEngineGlow(EnbRenderObjClass? robj, bool on)
    {
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00BA7530, 0x219);
            return;
        }
        int bones = robj.GetNumBones();
        for (int i = 0; i < bones; i++)
        {
            string name = robj.GetBoneName(i)!;
            if (EnbAttachEffectObject.StrNICmp(name, "exhaust", 7) == 0)
            {
                HideOnBone(robj, i, on);
                continue;
            }
            if (name.Length != 4 || EnbAttachEffectObject.StrNICmp(name, "eng", 3) != 0 || name[3] <= '/' || name[3] >= ':')
                continue;
            if (robj.GetNumSubObjectsOnBone(i) == 0)
            {
                var assets = EnbW3DAssetManager.Instance!;
                EnbRenderObjClass? held = null;
                foreach (var glow in EngineGlowNames)
                {
                    var made = assets.CreateRenderObj(glow);
                    held?.ReleaseRef();
                    held = made;
                    if (made is not null) robj.AddSubObjectToBone(made, i);
                }
                held?.ReleaseRef();
            }
            HideOnBone(robj, i, on);
        }
        int count = robj.GetNumSubObjects();
        for (int k = 0; k < count; k++)
        {
            var sub = robj.GetSubObject(k);
            SetEngineGlow(sub, on);
            sub?.ReleaseRef();
        }
    }

    /// <summary>00BA7718, 00BA7710, 00BA7708, 00BA7700.</summary>
    private static readonly string[] EngineGlowNames = ["p-eng1", "p-eng2", "p-eng3", "p-eng4"];

    // The loop both branches of 00810750 run: the count read once (vt+0x74), each object (vt+0x78, referenced; retail calls
    // through it without a test) Set_Hidden(!on) (vt+0x184), then released.
    private static void HideOnBone(EnbRenderObjClass robj, int bone, bool on)
    {
        int n = robj.GetNumSubObjectsOnBone(bone);
        for (int j = 0; j < n; j++)
        {
            var obj = robj.GetSubObjectOnBone(j, bone)!;
            obj.SetHidden(!on);
            obj.ReleaseRef();
        }
    }
}
