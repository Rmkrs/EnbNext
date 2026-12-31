using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The client (SClient) a game object holds at +0x7C, as 006F4610 / 006F3ED0 / 006F4290 read it.</summary>
public interface IEnbGameObjectClient
{
    /// <summary>+0x10BC: the frame start time.</summary>
    uint Time10BC { get; }
    /// <summary>+0x10D4 / +0x10D8: the sector's z range; +0x10DC / +0x10E4 its x range; +0x10E0 / +0x10E8 its y range
    /// (ClientBaseCtor 00726100 sets them, ProcessServerParameters 00737F00 / 00737520 / 00737590 write them).</summary>
    float ZMin10D4 { get; }
    float ZMax10D8 { get; }
    float XMin10DC { get; }
    float YMin10E0 { get; }
    float XMax10E4 { get; }
    float YMax10E8 { get; }
    /// <summary>FindClientObjectByObjectId 00407C0C(client, id): the client's game object of that id, or none.</summary>
    EnbClientGameObject? FindObject(uint id);
    /// <summary>Client vt+0x44 = SClientRemoveGameObjectAndNotify 00744BD0(id).</summary>
    void RemoveGameObjectAndNotify(uint id);
    /// <summary>+0x112C: the local player's object id (the line effect's 006E5860 / 006E58E0 read it off the effect's
    /// +0x20).</summary>
    uint Id112C { get; }
    /// <summary>vt+0x18: the sclient (InitializeShipVisualEffects 006FCB70 reads its +0x112C).</summary>
    IEnbMainViewSClient? GetSClient();
    /// <summary>Client vt+0x50 = SClientFindLiveEffectById 00727AD0 (thunk 00408FEE): the effect hash at +0x460 (257
    /// buckets, id % 0x101; a node's +4 the next, +0x10 the effect, +0x14 the id, +0x18 bit 1 the bucket's last), the
    /// effect of that id or none. The hash is EnbSClientEffectHash.</summary>
    EnbEffectBase? FindLiveEffectById(uint id);
    /// <summary>+0x1140 = 1: the star map has to look at the objects anew (007BE640, 007BB1D0). A client without a star map has nothing to note.</summary>
    void MarkObjectsChanged() { }
}

/// <summary>An AuxData property a lookup found: +0x70 its state (0 = not yet materialised), +0x84 its value.</summary>
public readonly record struct EnbAuxDataEntry(int State70, int Value84);

/// <summary>The accelerated value of app/shared/accel (0x10): +0 active, +4 the target, +8 the rate, +0xC the current
/// value. The game object's bank rate is one at +0x134 (so +0x140 is its current value).</summary>
public struct EnbAccelerator
{
    /// <summary>ReportAssertionFailure 0040AA51(expression, file, line).</summary>
    public static Action<uint, uint, int>? ReportAssertionFailure = EnbRetailReport.ReportAssertionFailure;

    /// <summary>+0</summary>
    public bool Active;
    /// <summary>+4</summary>
    public float Target;
    /// <summary>+8</summary>
    public float Rate;
    /// <summary>+0xC</summary>
    public float Current;

    /// <summary>00498C10: the active byte, +4, +8 and +0xC all 0.</summary>
    public void Clear()
    {
        Active = false;
        Target = 0f;
        Rate = 0f;
        Current = 0f;
    }

    /// <summary>00498D40(value, clearRate): inactive; +4 = +0xC = value; with clearRate +8 = 0.</summary>
    public void Reset(float value, bool clearRate)
    {
        Active = false;
        Target = value;
        Current = value;
        if (clearRate) Rate = 0f;
    }

    /// <summary>00498F00(current, target, rate): active when |current - target| is above 1e-4 (00AE7840).</summary>
    public void Construct(float current, float target, float rate)
    {
        Target = target;
        Current = current;
        Rate = rate;
        Active = MathF.Abs(current - target) > Epsilon;
    }

    /// <summary>00498CC0(value): +4 = value; active = |+0xC - value| above 1e-4 (FCOMP, TEST AH,0x41: unordered is
    /// not); value equal to 0.0f or unordered (TEST AH,0x40) and not active -> +0xC = 0.</summary>
    public void SetTarget(float value)
    {
        float d = MathF.Abs(Current - value);
        Target = value;
        bool active = d > Epsilon;
        Active = active;
        if ((value == 0f || float.IsNaN(value)) && !active) Current = 0f;
    }

    /// <summary>00498C30(value, rate) (thunk 00416432, RET 8): the rate, and <see cref="SetTarget(float)"/>.</summary>
    public void SetTarget(float value, float rate)
    {
        Rate = rate;
        SetTarget(value);
    }

    /// <summary>00498E00(dt): not active -> ReportAssertionFailure("IsActive" 00B72670, 00B7267C, 0x59). p = dt * +8;
    /// +0xC below +4 (or unordered): +0xC = p + +0xC, then not below +4 -> inactive, +0xC = +4; else +0xC = +0xC - p
    /// (FSUBR), then at most +4 (or unordered) -> inactive, +0xC = +4. Returns +0xC.</summary>
    public float Update(float dt)
    {
        if (!Active) ReportAssertionFailure?.Invoke(0x00B72670, 0x00B7267C, 0x59);
        float p = dt * Rate;
        if (!(Current >= Target))
        {
            Current = p + Current;
            if (!(Current < Target))
            {
                Active = false;
                Current = Target;
            }
        }
        else
        {
            Current = Current - p;
            if (!(Current > Target))
            {
                Active = false;
                Current = Target;
            }
        }
        return Current;
    }

    private static readonly float Epsilon = BitConverter.Int32BitsToSingle(0x38D1B717);
}

/// <summary>The six thrust jets inside a game object, +0x158..+0x16C.</summary>
[System.Runtime.CompilerServices.InlineArray(Count)]
public struct EnbThrustJetSlots
{
    public const int Count = 6;
    private EnbRenderObjClass? _first;
}

/// <summary>The game object's spatial part: the spatial base ConstructClientSpatialObjectBase 004133B3 (+4 / +8 the object
/// itself, +0x1C..+0x48 the local 3x4, the identity), the source transform 00725AD0 and the game object slot vt+0x28
/// 006F4610 (thunk 0041125C, the same slot in the vtables 00B0070C, 00B02294 and 00B0230C) with the bank 006F3FA0 and the
/// thrust jets. Functions: 00725AD0 raw, 006F2820, 006F4610 raw, 006F3FA0 raw, 0040948F, 00417F80 (the null provider),
/// 006F3ED0, 006F45E0, 007079B0, 00498CC0 / 00498E00 / 00498F00 raw, 006F4290 (ObjectIsActivePlayerType
/// 0041203F).</summary>
public partial class EnbClientGameObject
{
    /// <summary>+0x1C..+0x48: the spatial base's local transform (004133B3: the identity).</summary>
    public EnbMatrix3D LocalTransform = EnbMatrix3D.Identity;

    /// <summary>+0x7C: the client (the first argument of 006F2820).</summary>
    public IEnbGameObjectClient? Client;

    /// <summary>+0x88: the AuxData tree of the object's type (006F6000), null for a type that has none. The packets 1B write into it; it is read
    /// with <see cref="EnbAuxDataTrees"/>. The object's own.</summary>
    public unsafe EnbAuxDataObject* AuxDataTree { get; private set; }

    /// <summary>00417F80 and 0040948F -> 00514B60: "EngineThrustState" (00B93C28) of the tree, or none.</summary>
    private unsafe EnbAuxDataEntry? FindEngineThrustState()
    {
        if (AuxDataTree == null) return null;
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.EngineThrustState);
        var value = EnbAuxDataTrees.FindValue<int>(AuxDataTree, &name);
        return value == null ? null : new EnbAuxDataEntry((int)value->Property.State, value->Value);
    }

    /// <summary>007079B0: "IsOrganic" (00B93C1C) of the tree, or none.</summary>
    private unsafe EnbAuxDataEntry? FindIsOrganic()
    {
        if (AuxDataTree == null) return null;
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.IsOrganic);
        var value = EnbAuxDataTrees.FindValue<byte>(AuxDataTree, &name);
        return value == null ? null : new EnbAuxDataEntry((int)value->Property.State, value->Value);
    }

    /// <summary>vt+0x1C 006F5120: every changed property of the tree is valid from now on; nothing without a tree.</summary>
    public unsafe void NormalizeAuxData()
    {
        if (AuxDataTree != null) AuxDataTree->Property.Vt->NormalizeUpdatedState(&AuxDataTree->Property);
    }

    /// <summary>+0x98: the position state, on the retail heap and the object's own (006F2820: a new null state).</summary>
    public unsafe EnbPositionState* PositionState;

    /// <summary>The last walk of <see cref="EnbPositionUpdateChecks"/> over links or mounts, or of <see cref="ComputeMountRadius(float, float, float, float)"/>, that looked at this object; not in retail.</summary>
    internal uint LinkWalk;

    /// <summary>What the walk <see cref="LinkWalk"/> of <see cref="EnbPositionUpdateChecks.RefusesLink"/> found for this object; not in retail.</summary>
    internal EnbPositionUpdateChecks.Questions LinkFound;

    /// <summary>The next of the objects that ask another one where it is (<see cref="EnbClientBase.FirstAsker"/>), and whether this is one; not in retail.</summary>
    internal EnbClientGameObject? NextAsker;
    /// <summary>See <see cref="NextAsker"/>.</summary>
    internal bool IsAsker;
    /// <summary>Another object may ask this one where it is; the next walk for this object that finds none clears it. Not in retail.</summary>
    internal bool IsAsked;

    private unsafe EnbMatrix3D StateTransform(uint time)
    {
        EnbMatrix3D m;
        PositionState->Vt->GetTransform(PositionState, &m, time);
        return m;
    }

    private unsafe Vector3 StatePosition(uint time)
    {
        Vector3 v;
        PositionState->Vt->GetPosition(PositionState, &v, time);
        return v;
    }

    private unsafe Vector3 StateTurnRate(uint time)
    {
        Vector3 v;
        PositionState->Vt->GetTurnRate(PositionState, &v, time);
        return v;
    }

    private unsafe Vector3 StateTurnTarget(uint time)
    {
        Vector3 v;
        PositionState->Vt->GetTurnTarget(PositionState, &v, time);
        return v;
    }

    private unsafe int StateKind() => PositionState->Vt->Kind(PositionState);

    /// <summary>+0xF8 (006F2820: 0); 006F4610 tests it against 2.</summary>
    public int StateF8;

    /// <summary>+0x134..+0x140: the bank rate (006F2820: 00498F00(0, 0, rate) with rate = 0.02f * 0.1f (00B93AE0 *
    /// 00B93AD8) for type 1, else 0.025f * 0.0125f (00B93AE4 * 00B93ADC)).</summary>
    public EnbAccelerator BankRate;

    /// <summary>+0x144: the bank angle (006F2820: 0).</summary>
    public float BankAngle;

    /// <summary>+0x158..+0x16C: the six thrust jet render objects (006F2820: null; InitializeShipVisualEffects 006FCB70
    /// fills them).</summary>
    public EnbThrustJetSlots ThrustJets;

    /// <summary>+0x170: the thrust jets are set (006F2820: 0; 006FCB70).</summary>
    public bool ThrustJetsReady;

    private byte _objectType;

    /// <summary>+0x94 (a signed char where 006F3FA0 / 006F4610 read it). 006F2820 builds the +0x134 bank rate from it.</summary>
    public byte ObjectType
    {
        get => _objectType;
        init
        {
            _objectType = value;
            ConstructBankRate();
        }
    }

    /// <summary>An object of a test: as 006F2820 makes it, without a client, a tree or a controller.</summary>
    public unsafe EnbClientGameObject()
    {
        PositionState = EnbNullPositionState.New();
        NodeObject = this;
        ConstructEnd();
    }

    /// <summary>ConstructClientGameObject 006F2820(client, type, id). In its order: the fields; the AuxData tree of the type; the null position
    /// state; the node of the client's registry +0x60 (the base class here) gets its object; the Lego controller 00731FA0; the bank rate; the five
    /// levels +0x104..+0x114 = 1. The radius is 1 until a render object is set.</summary>
    public unsafe EnbClientGameObject(IEnbGameObjectClient client, byte type, uint objectId)
    {
        Client = client;
        Decals = new EnbMultiFixedPoolDecalSystem(15, 10, 5);
        _objectId = objectId;
        _objectType = type;
        Radius = 1f;
        AuxDataTree = EnbAuxDataTrees.CreateByType(unchecked((uint)(sbyte)type), objectId);
        PositionState = EnbNullPositionState.New();
        NodeObject = this;
        AttachmentController = new EnbLegoAttachmentController(this);
        ConstructEnd();
    }

    /// <summary>The first part of ProcessCreateObjectPacket 00733700: the class of the packet's type.</summary>
    public static EnbClientGameObject Create(IEnbGameObjectClient client, byte type, uint objectId) => type switch
    {
        0x18 => new EnbClientGameObjectType18(client, type, objectId),
        0x1C => new EnbClientGameObjectType1C(client, objectId),
        _ => new EnbClientGameObject(client, type, objectId),
    };

    private void ConstructEnd()
    {
        ConstructBankRate();
        for (int i = 0; i < EnbDamageLevels.Count; i++) DamageLevels[i] = 1;
        TractorLevel = 1;
    }

    private void ConstructBankRate()
    {
        float rate = (sbyte)_objectType == 1 ? K(0x3CA3D70A) * K(0x3DCCCCCD) : K(0x3CCCCCCD) * K(0x3C4CCCCD);
        BankRate.Construct(0f, 0f, rate);
    }

    /// <summary>00725AD0 (fastcall, RET 4): the +8 object's vt+0x28(tmp, 1) times the local +0x1C (008C2CD0(that, +0x1C,
    /// out)), copied to the result.</summary>
    public EnbMatrix3D GetSourceTransform() => EnbMatrix3D.MultiplyTransform(SpatialRoot.GetTransform28(true), LocalTransform);

    /// <summary>vt+0x28 006F4610(out, bank) (RET 8): m = +0x98 vt+8(the client's +0x10BC). With bank: 00409EB2 (006F3FA0)
    /// on m, then the bank angle +0x144 and with +0x170 the thrust jets. Type 1 (+0x94): unless the provider's kind
    /// (vt+4, asked anew each time) is 0xC / 0xD / 0xE, z (m[11]) below +0x10D4 (or unordered) is +0x10D4, above +0x10D8
    /// is +0x10D8 (both written to m[11]); then again unless 0xC / 0xD / 0xE, x (m[3]) below +0x10DC (or unordered) /
    /// above +0x10E4 and y (m[7]) below +0x10E0 (or unordered) / above +0x10E8 are clamped, and with either clamped m[3],
    /// m[7] and m[11] (z as the first clamp left it) are written. The result is m.</summary>
    public EnbMatrix3D GetTransform28(bool bank)
    {
        var client = Client!;
        var m = StateTransform(client.Time10BC);
        if (bank)
        {
            ApplyBank(ref m);
            float angle = BankAngle;
            if (ThrustJetsReady) UpdateThrustJets(angle);
        }
        if ((sbyte)_objectType == 1)
        {
            float a = m.M14, b = m.M24, c = m.M34;
            if (!ClampSkipped())
            {
                float lo = client.ZMin10D4, hi = client.ZMax10D8;
                if (!(c >= lo)) { c = lo; m.M34 = c; }
                else if (c > hi) { c = hi; m.M34 = c; }
            }
            if (!ClampSkipped())
            {
                bool cx, cy;
                if (!(a >= client.XMin10DC)) { a = client.XMin10DC; cx = true; }
                else if (a > client.XMax10E4) { a = client.XMax10E4; cx = true; }
                else cx = false;
                if (!(b >= client.YMin10E0)) { b = client.YMin10E0; cy = true; }
                else if (b > client.YMax10E8) { b = client.YMax10E8; cy = true; }
                else cy = false;
                if (cy || cx)
                {
                    m.M14 = a;
                    m.M24 = b;
                    m.M34 = c;
                }
            }
        }
        return m;
    }

    /// <summary>vt+0x24 GetClientObjectPosition 006F4C20(out) (thunk 004045A2; RET 4; the type 0x18 object's 0070DD40 calls
    /// it): v = +0x98 vt+0xC(the client's +0x10BC). Type 1 (+0x94): unless the provider's kind (vt+4, asked anew each time)
    /// is 0xC / 0xD / 0xE, z below +0x10D4 (or unordered) is +0x10D4, else above +0x10D8 is +0x10D8; then again unless 0xC
    /// / 0xD / 0xE, x against +0x10DC / +0x10E4 and y against +0x10E0 / +0x10E8 the same way. Any of x, y, z with an
    /// all-ones exponent: ReportAssertionFailure("pos.Is_Valid" 00B93C40, 00B93B80, 0x2FA). The result is v.</summary>
    public virtual Vector3 GetPosition()
    {
        var client = Client!;
        var v = StatePosition(client.Time10BC);
        if ((sbyte)_objectType == 1)
        {
            if (!ClampSkipped())
            {
                float lo = client.ZMin10D4, hi = client.ZMax10D8;
                if (!(v.Z >= lo)) v.Z = lo;
                else if (v.Z > hi) v.Z = hi;
            }
            if (!ClampSkipped())
            {
                if (!(v.X >= client.XMin10DC)) v.X = client.XMin10DC;
                else if (v.X > client.XMax10E4) v.X = client.XMax10E4;
                if (!(v.Y >= client.YMin10E0)) v.Y = client.YMin10E0;
                else if (v.Y > client.YMax10E8) v.Y = client.YMax10E8;
            }
        }
        if (NotFinite(v.X) || NotFinite(v.Y) || NotFinite(v.Z))
            ReportAssertionFailure?.Invoke(0x00B93C40, 0x00B93B80, 0x2FA);
        return v;
    }

    /// <summary>vt+0x2C 006F5050 (the type 0x18 object's 0070DDE0 calls it): the position state's velocity at the client's time.</summary>
    public unsafe Vector3 GetVelocity()
    {
        Vector3 v;
        PositionState->Vt->GetVelocity(PositionState, &v, Client!.Time10BC);
        return v;
    }

    private static bool NotFinite(float f) => (BitConverter.SingleToUInt32Bits(f) & 0x7F800000u) == 0x7F800000u;

    private bool ClampSkipped()
        => StateKind() == 0xC || StateKind() == 0xD || StateKind() == 0xE;

    private EnbRenderObjClass Jet(int i)
        => ThrustJets[i]!;

    private void SetJets(bool j0, bool j1, bool j2, bool j3, bool j4, bool j5)
    {
        Jet(0).SetHidden(j0);
        Jet(1).SetHidden(j1);
        Jet(2).SetHidden(j2);
        Jet(3).SetHidden(j3);
        Jet(4).SetHidden(j4);
        Jet(5).SetHidden(j5);
    }

    /// <summary>006F4610's +0x170 part (006F464C..006F48F5): the Int32 AuxData \"EngineThrustState\" (00B93C28; 00417F80
    /// names it, 0040948F looks it up in +0x88). Found with +0x70 set: keep = value 1, or type 0 / 1 with +0xF8 == 2; value
    /// 2: the effect +0x124, when set and not active (vt+0x74), vt+0x6C(1); jets hidden 1, 1, 1, 1, 0, 0; done. Otherwise
    /// by the bank angle: below -0.157f (00B007D8; or unordered): the effect not active and not keep -> vt+0x6C(1); jets
    /// 1, 0, 0, 1, 1, 1. Above 0.157f (00B007D4): the same effect test; jets 0, 1, 1, 0, 1, 1. Else: the effect set and
    /// active -> vt+0xA0(1), vt+0x70(); jets all hidden.</summary>
    private void UpdateThrustJets(float angle)
    {
        bool keep = false;
        var slot = EffectSlots[3];
        if (FindEngineThrustState() is { State70: not 0 } state)
        {
            bool two = state.Value84 == 2;
            keep = state.Value84 == 1 || ((_objectType == 0 || _objectType == 1) && StateF8 == 2);
            if (two)
            {
                if (slot is not null && !slot.IsActive()) slot.Activate(1);
                SetJets(true, true, true, true, false, false);
                return;
            }
        }
        if (!(angle >= K(0xBE20D97C)))
        {
            if (slot is not null && !slot.IsActive() && !keep) slot.Activate(1);
            SetJets(true, false, false, true, true, true);
        }
        else if (angle > K(0x3E20D97C))
        {
            if (slot is not null && !slot.IsActive() && !keep) slot.Activate(1);
            SetJets(false, true, true, false, true, true);
        }
        else
        {
            if (slot is not null && slot.IsActive())
            {
                slot.SetEnding(1);
                slot.Deactivate();
            }
            SetJets(true, true, true, true, true, true);
        }
    }

    /// <summary>00409EB2 -> 006F3FA0(m) (thiscall RET 4). Only type 0 / 1; the Boolean AuxData \"IsOrganic\" (00B93C1C)
    /// found with +0x70 set and a non-zero byte +0x84 returns. target = 006F3ED0; the rate +0x140 and angle +0x144; acc =
    /// type 1: (ObjectIsActivePlayerType ? 0.02f: 0.025f) * 0.1f, else 006F45E0 * 0.0125f; stopping = (rate * rate) / (acc
    /// + acc); limit = 0.02f (type 1) / 0.025f, raised to stopping when that is above it; |target - angle| above it:
    /// target above angle -> limit, below (or unordered) -> -limit (the type's 00B93AE0 / 00B93AE4), else 0; else 0.
    /// 00498CC0(+0x134, that); still active: 00498E00(+0x134, (float)(BFAE3C - BFAE40)). Then +0x144 = +0x140 + +0x144
    /// (float), s = FSIN, c = FCOS (left extended); per row r the pair (a, b) = (m[r,1], m[r,2]): m[r,1] = a*c + b*s,
    /// m[r,2] = b*c - a*s.</summary>
    private void ApplyBank(ref EnbMatrix3D m)
    {
        sbyte type = (sbyte)_objectType;
        if (type < 0 || type > 1) return;
        if (FindIsOrganic() is { State70: not 0 } organic && (byte)organic.Value84 != 0) return;
        float target = DesiredBankRate();
        float angle = BankAngle;
        float rate = BankRate.Current;
        float acc = type == 1
            ? (IsActivePlayerType() ? K(0x3CA3D70A) * K(0x3DCCCCCD) : K(0x3CCCCCCD) * K(0x3DCCCCCD))
            : BankLimit() * K(0x3C4CCCCD);
        float r2 = rate * rate;
        float stopping = r2 / (acc + acc);
        float diff = MathF.Abs(target - angle);
        float limit = type == 1 ? K(0x3CA3D70A) : K(0x3CCCCCCD);
        if (stopping > limit) limit = stopping;
        float push;
        if (!(diff > limit)) push = 0f;
        else if (target > angle) push = type == 1 ? K(0x3CA3D70A) : K(0x3CCCCCCD);
        else if (!(target >= angle)) push = -(type == 1 ? K(0x3CA3D70A) : K(0x3CCCCCCD));
        else push = 0f;
        BankRate.SetTarget(push);
        if (BankRate.Active)
        {
            var dx8 = EnbW3DAssetManager.Instance?.Dx8;
            uint elapsed = (dx8?.TextureClock ?? 0) - (dx8?.PreviousTextureClock ?? 0);
            BankRate.Update((float)elapsed);
        }
        float na = BankRate.Current + BankAngle;
        BankAngle = na;
        float s = (float)Math.Sin(na);
        double c = Math.Cos(na);
        Rotate(ref m.M12, ref m.M13, s, c);
        Rotate(ref m.M22, ref m.M23, s, c);
        Rotate(ref m.M32, ref m.M33, s, c);
    }

    private static void Rotate(ref float a, ref float b, float s, double c)
    {
        float a0 = a, b0 = b;
        a = EnbX87.MulToFloat(a0, c) + b0 * s;
        b = EnbX87.MulToFloat(b0, c) - a0 * s;
    }

    /// <summary>ObjectIsActivePlayerType 0041203F: type (+0x94) 1.</summary>
    public bool IsActivePlayerType() => (sbyte)_objectType - 1 == 0;

    /// <summary>006F45E0: 0.02f (00B93AE0) for type 1, else 0.025f (00B93AE4).</summary>
    private float BankLimit() => (sbyte)_objectType == 1 ? K(0x3CA3D70A) : K(0x3CCCCCCD);

    /// <summary>006F3ED0 (thunk 004091BF): v = the provider's vt+0x14 [2] * -500.0f (00B007D0, FSTP float). Type 1: k = 1.0f
    /// (00B93AE8). Else 006F4290 below 0.17453292f (00B007CC; or unordered) returns 0, else k = 1.5f (00B93AEC). r = k * v; below
    /// -0.62831855f (00B007C8; or unordered) -> that, above 0.62831855f (00B007C4) -> that.</summary>
    public float DesiredBankRate()
    {
        var client = Client!;
        float v = StateTurnRate(client.Time10BC).Z * K(0xC3FA0000);
        float k;
        if ((sbyte)_objectType == 1) k = K(0x3F800000);
        else
        {
            if (!(HeadingError() >= K(0x3E32B8C3))) return 0f;
            k = K(0x3FC00000);
        }
        float r = k * v;
        if (!(r >= K(0xBF20D97C))) return K(0xBF20D97C);
        if (r > K(0x3F20D97C)) return K(0x3F20D97C);
        return r;
    }

    /// <summary>006F4290 (thunk 0040DB61): type 1 -> 0. yaw = vt+0x18 [2], below 0 (or unordered) + 2pi (00AE9B28); spin =
    /// vt+0x14 [2], 0 (or unordered) -> 0. m = vt+8: x = m[0], y = m[4]; their squared length (y*y + x*x) not 0 (nor
    /// unordered): each times 00447C40 of it. (y*y + x*x) below 1e-4 (or unordered): x = 1, y = 0, the acos argument 1; else
    /// x clamped to [-1, 1] (below -1 or unordered: -1). a = acos (00A26B20, FSTP float), y below 0 (or unordered): a = 2pi -
    /// a. d = a - yaw; |d| not above the double 0.001 (00AF3640; or unordered) -> 0. spin above 0: yaw below a (or unordered)
    /// -> (yaw + 2pi) - a, else yaw - a; else yaw above a -> (a + 2pi) - yaw, else d.</summary>
    private float HeadingError()
    {
        if ((sbyte)_objectType == 1) return 0f;
        var client = Client!;
        uint t = client.Time10BC;
        float twoPi = K(0x40C90FDB);
        float raw = StateTurnTarget(t).Z;
        float yaw = raw;
        if (!(raw >= 0f)) yaw = raw + twoPi;
        float spin = StateTurnRate(t).Z;
        if (spin == 0f || float.IsNaN(spin)) return 0f;
        var m = StateTransform(t);
        float x = m.M11, y = m.M21;
        float len2 = y * y + x * x;
        if (!(len2 == 0f || float.IsNaN(len2)))
        {
            double k = EnbCollisionMath.InvSqrt(len2);
            x = (float)(k * x);
            y = (float)(k * y);
        }
        float arg;
        if (!(y * y + x * x >= K(0x38D1B717)))
        {
            x = 1f;
            y = 0f;
            arg = x;
        }
        else if (!(x >= -1f)) arg = -1f;
        else if (x > 1f) arg = 1f;
        else arg = x;
        float a = (float)EnbX87.CrtAcos(arg);
        if (!(y >= 0f)) a = twoPi - a;
        float d = a - yaw;
        if (!(Math.Abs(d) > 0.001)) return 0f;
        if (spin > 0f) return !(yaw >= a) ? (yaw + twoPi) - a : yaw - a;
        return yaw > a ? (a + twoPi) - yaw : d;
    }

    private static float K(uint bits) => BitConverter.Int32BitsToSingle(unchecked((int)bits));
}
