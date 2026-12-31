using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The four levels inside a game object, +0x104..+0x110.</summary>
[System.Runtime.CompilerServices.InlineArray(Count)]
public struct EnbDamageLevels
{
    public const int Count = 4;
    private int _first;
}

public partial class EnbClientGameObject
{
    /// <summary>+0xE8: the object-space bounding sphere 006FCB70 takes (the render object's vt+0xF8, or a zero centre
    /// with the radius +0x9C via 006FD290).</summary>
    public EnbSphereClass BoundingSphere;

    /// <summary>+0xFC (006FCB70: 0).</summary>
    public bool Byte0FC;

    /// <summary>+0x104..+0x110: the four part levels, 1 from 006F2820; 006FCB70 sets them to 1 after handing four 1s to 00810CF0.</summary>
    public EnbDamageLevels DamageLevels;

    /// <summary>+0x114: the tractor level 006FCB70 sets to 1 after handing 1 to 00810CF0.</summary>
    public int TractorLevel;

    /// <summary>+0x150: the effect id 00810CF0 returns (0 once it marked the old effect for removal).</summary>
    public int DamageEffectId;

    /// <summary>006F58B0 (fastcall; thunk 004023C9): byte +0x94 as a signed char in 0..1 or 0x19: the AuxData root
    /// (+0x88) "IsOrganic" (00B93C1C) Boolean property (GetOrCreateAuxDataLookup, FindAuxDataByName; a property of
    /// another type is the auxdata.h line 0x9B assert and counts as none); a materialised one (+0x70 not 0) gives its
    /// value (+0x84) == 0, anything else true. Other types: false.</summary>
    public bool IsInorganicShipType()
    {
        sbyte type = (sbyte)ObjectType;
        if (type < 0 || (type >= 2 && type != 0x19)) return false;
        if (FindIsOrganic() is { } entry && entry.State70 != 0)
            return entry.Value84 == 0;
        return true;
    }

    /// <summary>006F5880 (fastcall; thunk 0040A092): byte +0x94 as a signed char in 0..1 or 0x19.</summary>
    public bool IsShipType()
    {
        sbyte type = (sbyte)ObjectType;
        return type >= 0 && (type < 2 || type == 0x19);
    }

    /// <summary>007008B0 (fastcall), in its order: byte +0x94 as a signed char below 0, or above 1 and not 0x19 -> false.
    /// The AuxData root (+0x88) "IsOrganic" (00B93C1C) Boolean property (GetOrCreateAuxDataLookup, FindAuxDataByName;
    /// another type is the auxdata.h line 0x9B assert and counts as none): materialised (+0x70 not 0) with its byte +0x84
    /// set -> false. Otherwise no render object (+0xAC) -> false; else 00810750(+0xAC, 0), byte +0xFC = 0 and
    /// true.</summary>
    public bool HideEngineGlowUnlessOrganic()
    {
        sbyte type = (sbyte)ObjectType;
        if (type < 0 || (type > 1 && type != 0x19)) return false;
        if (FindIsOrganic() is { } entry && entry.State70 != 0 && (byte)entry.Value84 != 0)
            return false;
        if (RenderObject is not { } robj) return false;
        EnbShipUtils.SetEngineGlow(robj, false);
        Byte0FC = false;
        return true;
    }

    // The stack hsv 006FCB70 passes to each creation: three zero floats (read only by the factory).

    /// <summary>InitializeShipVisualEffects 006FCB70 (fastcall; thunk 0041415F), in its order: <list type="bullet"> <item>006F58B0 or 006F5880, with a render object (+0xAC):
    /// 00810750(+0xAC, off); +0x150 = 00810CF0(+0xAC, {1, 1, 1, 1}, 1, the client +0x7C, the id +0x90, +0x150); byte +0xFC = 0; +0x104..+0x114 = 1.</item> <item>+0xE8: without a
    /// render object 006FD290 (centre 0, 0, 0, radius +0x9C), else its vt+0xF8.</item> <item>00700E30 of +0xC8 not 0 with a render object: 0080F220(+0xAC, +0xC8).</item> <item>The
    /// client's vt+0x18 (read without a test); a sclient whose +0x112C is +0x90: OnLocalPlayerSpaceObjectInitialized 0074D950.</item> <item>Byte +0x94 as a signed char in 0..1 and
    /// no materialised "IsOrganic" set (00705450 on +0x88): the thrust jets made by the client's base-asset creation (006F51D0 inline as 006F5140 does it for the first three: the
    /// asset manager's +0x4075 = 1, DAT_00BFAE52 from the sclient's +0x1320, both reset after; 006F5140 for the last three), scale 1.0 and a zero hsv: 0x618 into +0x158, 0x618 into
    /// +0x160, 0x617 into +0x15C, 0x617 into +0x164, 0x73F into +0x168, 0x73F into +0x16C, each a counted swap (new referenced, old released, the creation reference released); byte
    /// +0x170 = 1; each of the six in order Set_Hidden vt+0x184(1), a null one the co_cp line 0x6E7 assert ("0" 00B6E944, 00B93B80) with +0x170 = 0; then with +0x170
    /// 006F3810(+0xAC).</item> </list> Its callers are 006F33F0 (<see cref="SetRenderObj"/>), 006FEF70 (<see cref="SetParts"/>) and 00732790 (<see
    /// cref="EnbLegoAttachmentController.ApplyAuxData"/>), and no others. Not as in retail: an object without a client is done here, and the jets of one without a render object hang
    /// on nothing, where retail reads through the null.</summary>
    public void InitializeShipVisuals()
    {
        if (IsInorganicShipType() || IsShipType())
        {
            if (RenderObject is { } robj)
            {
                Span<int> levels = [1, 1, 1, 1];
                EnbShipUtils.SetEngineGlow(robj, false);
                DamageEffectId = EnbShipUtils.UpdateDamageAndTractorEffects(robj, levels, 1, Client, unchecked((int)ObjectId), DamageEffectId);
                Byte0FC = false;
                DamageLevels[0] = 1;
                DamageLevels[1] = 1;
                DamageLevels[2] = 1;
                DamageLevels[3] = 1;
                TractorLevel = 1;
            }
        }
        if (RenderObject is null)
            BoundingSphere = new EnbSphereClass { Center = default, Radius = Radius };
        else
            RenderObject.GetObjectSphere(ref BoundingSphere);
        ReadOnlySpan<EnbRegionMaterialDef> defs = RegionMaterialSpan();
        if (EnbShipUtils.RegionMaterialCount(defs) != 0 && RenderObject is { } owner)
            EnbShipUtils.ApplyRegionMaterials(owner, defs);
        if (Client is not { } client) return;
        var sclient = client.GetSClient();
        if (sclient is not null && sclient.Id112C == ObjectId)
            OnLocalPlayerSpaceObjectInitialized(sclient);
        sbyte type = (sbyte)ObjectType;
        if (type < 0 || type > 1) return;
        if (FindIsOrganic() is { State70: not 0, Value84: not 0 }) return;
        SwapThrustJet(0, 0x618);
        SwapThrustJet(2, 0x618);
        SwapThrustJet(1, 0x617);
        SwapThrustJet(3, 0x617);
        SwapThrustJet(4, 0x73F);
        SwapThrustJet(5, 0x73F);
        ThrustJetsReady = true;
        for (int i = 0; i < EnbThrustJetSlots.Count; i++)
        {
            if (ThrustJets[i] is { } jet) jet.SetHidden(true);
            else
            {
                ReportAssertionFailure?.Invoke(0x00B6E944, 0x00B93B80, 0x6E7);
                ThrustJetsReady = false;
            }
        }
        if (ThrustJetsReady && RenderObject is { } ship)
            AttachThrustJets(ship);
    }

    private unsafe ReadOnlySpan<EnbRegionMaterialDef> RegionMaterialSpan() => new(RegionMaterialDefs.First, RegionMaterialDefs.Count);

    // One creation of 006FCB70's jet block: made (its creation reference), referenced, the old slot released, stored,
    // the creation reference released.
    private void SwapThrustJet(int slot, int baseId)
    {
        var assetClient = Client as IEnbBaseAssetClient;
        var made = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(baseId, assetClient, 1.0f, stackalloc float[3]);
        made?.AddRef();
        ThrustJets[slot]?.ReleaseRef();
        ThrustJets[slot] = made;
        made?.ReleaseRef();
    }
}
