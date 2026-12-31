using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The sclient's cockpit view (+0x135C) as OnLocalPlayerSpaceObjectInitialized 0074D950 reads it: a presented view
/// whose +0x174 object takes the byte +0x18C (the cockpit's own use of it is user-interface state).</summary>
public interface IEnbCockpitView : IEnbPresentedView
{
    /// <summary>+0x174 (null: none).</summary>
    IEnbCockpitObject174? Object174 { get; }
}

/// <summary>The cockpit view's +0x174 object as 0074D950 writes it.</summary>
public interface IEnbCockpitObject174
{
    /// <summary>byte +0x18C</summary>
    bool Byte18C { get; set; }
}

public partial class EnbClientGameObject
{
    /// <summary>The bone names 006F3810 looks up for the six thrust jets +0x158..+0x16C: "~FL" (00B93B5C), "~FR"
    /// (00B93B58), "~BL" (00B93B54), "~BR" (00B93B50), then "~FL" and "~FR" again.</summary>
    private static readonly string[] ThrustJetBones = ["~FL", "~FR", "~BL", "~BR", "~FL", "~FR"];

    /// <summary>006F3810(robj) (thiscall, RET 4), in its order: for each thrust jet +0x158, +0x15C, +0x160, +0x164,
    /// +0x168, +0x16C (read before the lookup) the bone index robj vt+0xB0 of its name; a nonzero index -&gt; robj
    /// vt+0x84 Add_Sub_Object_To_Bone(jet, index). Then each sub-object k below vt+0x60 (vt+0x64, StorePointerResult)
    /// gets 006F3810 (thunk 00410FA0) and is released. robj is read without a test, so a null sub-object faults in
    /// retail; a null jet is passed to vt+0x84 as it is (thrown here).</summary>
    public void AttachThrustJets(EnbRenderObjClass robj)
    {
        for (int i = 0; i < ThrustJetBones.Length; i++)
        {
            var jet = ThrustJets[i];
            int bone = robj.GetBoneIndex(ThrustJetBones[i]);
            if (bone != 0)
                robj.AddSubObjectToBone(jet!, bone);
        }
        int count = robj.GetNumSubObjects();
        for (int k = 0; k < count; k++)
        {
            var sub = robj.GetSubObject(k);
            AttachThrustJets(sub!);
            sub!.ReleaseRef();
        }
    }

    /// <summary>OnLocalPlayerSpaceObjectInitialized 0074D950 (fastcall on the sclient; thunk 0041884A): with an active
    /// view (+0x1350) that is the cockpit view (+0x135C) and the cockpit's +0x174 set, that object's byte +0x18C =
    /// 1.</summary>
    public static void OnLocalPlayerSpaceObjectInitialized(IEnbMainViewSClient sclient)
    {
        var active = sclient.ActiveView1350;
        if (active is null) return;
        var cockpit = sclient.CockpitView135C;
        if (!ReferenceEquals(active, cockpit)) return;
        if (cockpit!.Object174 is { } obj) obj.Byte18C = true;
    }
}
