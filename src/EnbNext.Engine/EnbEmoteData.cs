using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The emotes of an object in space (emote_data.cpp; 0x48 bytes on the heap, vtable 00B075CC), made by the packet 0xA2 (0073A8E0) and found through <see cref="EnbSharedDataRegistry"/>:
/// those that wait, and the one that is shown. While one is shown the object has a position state of kind 0xE before its own, into which each frame puts where the object is, turned by the
/// emote.</summary>
public unsafe struct EnbEmoteData
{
    /// <summary>+0x3C, when none is shown.</summary>
    public const int None = 7;
    private const uint File = 0x00BA14AC, NoStateText = 0x00BA147C, OtherStateText = 0x00BA1404, ZeroText = 0x00B6E944;
    private const int MovedByOther = 0xE;
    private const int CameraToShip = 0x15;

    /// <summary>+0</summary>
    private EnbClientObjectBoundDataVt* _vt;
    /// <summary>+4: the client object (<see cref="EnbClientGameObject.Address"/>).</summary>
    private uint _clientObject;
    /// <summary>+8: the emotes that wait (a std::deque in retail).</summary>
    private EnbHeapVector<int> _waiting08;
    /// <summary>+0x38: when the one that is shown began.</summary>
    private uint _started38;
    /// <summary>+0x3C</summary>
    public int Shown3C { get; private set; }
    /// <summary>+0x40: they are shown; false after the camera has left the emote.</summary>
    public bool Runs40 { get; private set; }
    /// <summary>+0x44: its sound at the place of the object, counted.</summary>
    public EnbAudibleSound* Sound44 { get; private set; }

    /// <summary>The name of the type, as in <see cref="EnbNavigationData.TypeName"/>: 00B9E818, ".PAVEmoteDataClass@@".</summary>
    public static ReadOnlySpan<byte> TypeName => "class EmoteDataClass *"u8;

    /// <summary>How many wait (+0x34).</summary>
    public readonly int WaitingCount => _waiting08.Count;

    /// <summary>0079DC90 (0079F450): the emotes of the object; without any, null, or with <paramref name="create"/> new ones, bound to it (007E62F0).</summary>
    public static EnbEmoteData* FindOrCreate(EnbClientGameObject obj, bool create)
    {
        if (EnbSharedDataRegistry.TryGet(TypeName, obj.Address, out void* found)) return (EnbEmoteData*)found;
        if (!create) return null;
        var data = EnbRetailHeap.AllocateMemory<EnbEmoteData>();
        data->_vt = null;
        data->_clientObject = obj.Address;
        data->_waiting08.Construct();
        data->_started38 = 0;
        data->Shown3C = None;
        data->Runs40 = true;
        data->Sound44 = null;
        EnbSharedDataRegistry.Bind(TypeName, obj.Address, data);
        return data;
    }

    /// <summary>The last part of 0079D390 with 007E6370 and 007E63A0: they go with their object, which has its own position state again before.</summary>
    public static void Delete(EnbClientGameObject obj)
    {
        if (!EnbSharedDataRegistry.TryGet(TypeName, obj.Address, out void* found)) return;
        var self = (EnbEmoteData*)found;
        EnbSharedDataRegistry.Unbind(TypeName, obj.Address);
        TakeStateBack(obj);
        self->SetSound(null);
        self->_waiting08.Destruct();
        EnbRetailHeap.FreeMemory(self);
    }

    /// <summary>007E6650</summary>
    public void Queue(int emote) => _waiting08.Append(emote);

    /// <summary>007E7A40: none is shown and one waits.</summary>
    public readonly bool IsNext() => Shown3C == None && _waiting08.Count != 0;

    /// <summary>007E76E0</summary>
    public void Allow() => Runs40 = true;

    /// <summary>007E7A70: the two loops want the engine.</summary>
    public readonly bool RunsEngine() => Shown3C is 1 or 2;

    /// <summary>007E7700: the camera goes away from it. Those that wait stay.</summary>
    public void Stop(EnbClientGameObject obj)
    {
        Runs40 = false;
        Shown3C = None;
        TakeStateBack(obj);
    }

    /// <summary>007E6860, once a frame. The next one begins with its sound: for a player's ship without a place, for any other at the origin until the end of the frame puts it to the object.
    /// The one that is over ends; the next begins with the next frame.</summary>
    public void Update(EnbClientGameObject obj)
    {
        if (!Runs40) return;
        uint now = obj.Client!.Time10BC;
        if (Shown3C == None)
        {
            if (_waiting08.Count == 0) return;
            PutState(obj, now);
            Shown3C = _waiting08[0];
            _waiting08.Entries[1..].CopyTo(_waiting08.Entries);
            _waiting08.Last--;
            _started38 = now;
            var name = SoundName(Shown3C);
            if (name.IsEmpty) SetSound(null);
            else if (obj.IsActivePlayerType()) EnbRslSoundSystem.LoadAudioResource(name, 2);
            else
            {
                var origin = EnbMatrix3D.Identity;
                SetSound((EnbAudibleSound*)EnbSoundLibrary.Create(name, &origin, 1, 1f));
            }
        }

        uint gone = now - _started38;
        float part = 0f;
        bool known = true;
        switch (Shown3C)
        {
            case 0 or 3 or 4: part = EnbX87.DivU32(gone, 2000f); break;     // 00B07598, 00B075A0
            case 1 or 2: part = EnbX87.DivU32(gone, 3000f); break;          // 00B0759C
            case 5 or 6: part = EnbX87.DivU32(gone, 1000f); break;          // 00B075A4
            default: known = false; break;
        }

        if (!known || part > 1f)
        {
            // 007E7620
            Shown3C = None;
            TakeStateBack(obj);
            var client = (IEnbGameObjectFrameClient)obj.Client;
            if (obj.ObjectId == client.Id112C) client.QueueCameraEvent(CameraToShip);
            return;
        }

        var turn = Pose(Shown3C, part, obj.Radius);
        EnbPositionState* state = obj.PositionState;
        if (state == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoStateText, File, 0x87);
            return;
        }

        if (state->Vt->Kind(state) != MovedByOther)
        {
            EnbRetailReport.ReportFailIfTriggered(OtherStateText, File, 0x88);
            return;
        }

        var place = EnbMatrix3D.Identity;
        EnbPositionState* own = state->Vt->GetPrevious(state);
        if (own != null) own->Vt->GetTransform(own, &place, now);
        place = EnbMatrix3D.Multiply(place, turn);
        ((EnbHistoryPositionState*)state)->Update(now, place);
        if (Sound44 != null) Sound44->Base.Vt->SetTransform(&Sound44->Base, &place);
    }

    // 00BA13D8. A number that no emote has reads what stands behind the table in retail, which is no sound; it ends at once.
    private static ReadOnlySpan<byte> SoundName(int emote) => emote switch
    {
        0 => "wave.wav"u8,
        1 or 2 => "loop.wav"u8,
        3 or 4 => "roll.wav"u8,
        5 or 6 => "spin.wav"u8,
        _ => default,
    };

    private void SetSound(EnbAudibleSound* sound)
    {
        if (Sound44 != null) EnbHeapRefCountClass.ReleaseRef(&Sound44->Base.Counted);
        Sound44 = sound;
    }

    // 007E7780: the state of the object goes behind one that starts where it is. One that something else moves already stays: reported.
    private static void PutState(EnbClientGameObject obj, uint now)
    {
        var place = EnbMatrix3D.Identity;
        EnbPositionState* state = obj.PositionState;
        if (state != null)
        {
            int kind = state->Vt->Kind(state);
            if (kind is < 0 or > 0xB)
            {
                EnbRetailReport.ReportAssertionFailure(ZeroText, File, kind is >= 0 and <= MovedByOther ? 0x113 : 0x123);
                return;
            }

            state->Vt->GetTransform(state, &place, now);
        }

        obj.PositionState = &EnbHistoryPositionState.New(now, place, state)->Base;
    }

    // 007E79D0
    private static void TakeStateBack(EnbClientGameObject obj)
    {
        EnbPositionState* state = obj.PositionState;
        if (state == null || state->Vt->Kind(state) != MovedByOther) return;
        obj.PositionState = state->Vt->GetPrevious(state);
        EnbPositionState.Delete(state);
    }

    private const float Quarter = 0.25f, Round = 6.2831855f, TwoRounds = 12.566371f;      // 00AE7A38 and 00B075A8, 00AE9B28 (00B075DC negative), 00B075E0 (00B075D8 negative)

    /// <summary>007E70A0(emote, how far it is from 0 to 1): how the emote turns and moves an object of that size. 0: it nods; 1 and 2: a loop forward and one backward; 3 and 4: a roll to either
    /// side; 5 and 6: it spins to either side. In the loops the sine and the cosine are floats, in a roll and in a spin as the FPU has them.</summary>
    internal static EnbMatrix3D Pose(int emote, float part, float radius)
    {
        var m = EnbMatrix3D.Identity;
        switch (emote)
        {
            case 0:
                float nod = (float)Math.Sin(part * TwoRounds) * Quarter;
                float sine = (float)Math.Sin(nod), cosine = (float)Math.Cos(nod);
                m.M22 = m.M33 = cosine;
                m.M23 = 0f - sine;
                m.M32 = sine + 0f;
                break;
            case 1:
                float up = (part - Quarter) * Round;
                PutLoop(ref m, (float)Math.Sin(up) + 1f, (float)Math.Cos(up), part * Round, radius * 2f);
                break;
            case 2:
                float down = (Quarter - part) * Round;
                PutLoop(ref m, (float)Math.Sin(down) - 1f, (float)Math.Cos(down), part * -Round, radius * 2f);
                break;
            case 3:
                float roll = part * Round;
                m.M22 = m.M33 = (float)Math.Cos(roll);
                m.M23 = 0f - (float)Math.Sin(roll);
                m.M32 = (float)Math.Sin(roll) + 0f;
                break;
            case 4:
                EnbMatrix3D.ApplyRotationA(ref m, part * -Round);
                break;
            case 5:
                EnbMatrix3D.ApplyRotationB(ref m, part * -TwoRounds);
                break;
            case 6:
                EnbMatrix3D.ApplyRotationB(ref m, part * TwoRounds);
                break;
        }

        return m;
    }

    // 007E71F6: a circle of the size, whose lowest (or highest) point is where the object is; its nose goes along it.
    private static void PutLoop(ref EnbMatrix3D m, float height, float width, float angle, float size)
    {
        float x = (float)Math.Cos(angle), z = (float)Math.Sin(angle);
        Normalize(ref x, ref z);
        float sideX = 0f - z, sideZ = x - 0f;
        Normalize(ref sideX, ref sideZ);
        (m.M11, m.M13, m.M14) = (x, sideX, width * size);
        (m.M31, m.M33, m.M34) = (z, sideZ, height * size);
    }

    private static void Normalize(ref float x, ref float z)
    {
        float square = z * z + x * x;
        if (square == 0f || float.IsNaN(square)) return;
        float k = EnbCollisionMath.InvSqrt(square);
        x *= k;
        z *= k;
    }
}
