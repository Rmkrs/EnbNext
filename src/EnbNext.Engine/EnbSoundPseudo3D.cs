using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 109 slots of SoundPseudo3DClass's vtable 00B15EE4, in retail's order; the first 105 are those of its base.</summary>
public unsafe struct EnbSoundPseudo3DVt
{
    /// <summary>vt+0 .. +0x1A0.</summary>
    public EnbSound3DVt Base;
    /// <summary>vt+0x1A4 009FFA90: does nothing, and nothing calls it; null here.</summary>
    public void* Slot1A4;
    /// <summary>vt+0x1A8(distance to the listener).</summary>
    public delegate*<EnbSoundPseudo3D*, float, void> UpdateVolumeAt;
    /// <summary>vt+0x1AC.</summary>
    public delegate*<EnbSoundPseudo3D*, void> UpdateDistance;
    /// <summary>vt+0x1B0.</summary>
    public delegate*<EnbSoundPseudo3D*, void> UpdatePan;
}

/// <summary>SoundPseudo3DClass 009FF910 (0x170 bytes, vtables 00B15EE4, 00B15ED0, 00B15EC8) over Sound3DClass, on the retail heap: a sound with a place that goes
/// through a 2D sample, its volume and pan worked out here. For what a 3D sample does not take: a stream, two channels, compressed sound.
/// <para>FilteredSoundClass 00A03530 over it is not ported: only vt+0x13C makes one (see <see cref="EnbAudibleSound"/>), and its copies 00A035C0 ..
/// 00A03628 have no reference.</para></summary>
public unsafe struct EnbSoundPseudo3D
{
    /// <summary>All of it.</summary>
    public EnbSound3D Base;

    /// <summary>The vtable with all its slots.</summary>
    public readonly EnbSoundPseudo3DVt* Vt => (EnbSoundPseudo3DVt*)Base.Base.Base.Listed.Vt;

    /// <summary>00B15EE4.</summary>
    public static readonly EnbSoundPseudo3DVt* Table = MakeTable();

    private static EnbSoundPseudo3DVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundPseudo3DVt>(typeof(EnbSoundPseudo3D));
        EnbSound3D.FillTable(&t->Base);
        EnbAudibleSoundVt* sound = &t->Base.Base;
        sound->Base.ScalarDeletingDestructor = &Delete;
        sound->Base.AsSoundPseudo3D = &This;
        sound->Base.OnFrameUpdate = &OnFrameUpdateBase;
        sound->Base.SetPosition = &SetPositionBase;
        sound->Base.SetListenerTransform = &SetListenerTransformBase;
        sound->Base.SetTransform = &SetTransformBase;
        sound->Base.SetDropOffRadius = &SetDropOffRadiusBase;
        sound->GetClassNumber = &ClassNumber;
        sound->UpdateVolume = &UpdateVolumeBase;
        sound->SetMilesHandle = &EnbAudibleSound.SetMilesHandleBase;             // 009FFBC0
        sound->InitializeMilesHandle = &InitializeMilesHandleBase;
        sound->AllocateMilesHandle = &EnbAudibleSound.AllocateMilesHandleBase;   // 009FDE50: a 2D sample again
        t->Base.SetMaxVolumeRadius = &SetMaxVolumeRadiusBase;
        t->UpdateVolumeAt = &UpdateVolumeAtBase;
        t->UpdateDistance = &UpdateDistanceBase;
        t->UpdatePan = &UpdatePanBase;
        return t;
    }

    /// <summary>009FF910.</summary>
    public static EnbSoundPseudo3D* Construct(EnbSoundPseudo3D* self) => (EnbSoundPseudo3D*)EnbSound3D.Construct(&self->Base, &Table->Base);

    private static void* Delete(EnbSoundSceneObj* self, byte flags)   // 009FFAF0
    {
        self->Listed.Vt = Table;
        try { EnbAudibleSound.FreeMilesHandleBase((EnbAudibleSound*)self); }
        finally
        {
            try { EnbSound3D.Destruct((EnbSound3D*)self); }
            finally { if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self); }
        }
        return self;
    }

    /// <summary>009FFF70.</summary>
    private static bool OnFrameUpdateBase(EnbSoundSceneObj* obj, uint milliseconds)
    {
        var self = (EnbSoundPseudo3D*)obj;
        if (self->Base.Base.Handle != null)
        {
            self->Vt->UpdateDistance(self);
            self->Vt->UpdatePan(self);
        }
        return EnbSound3D.OnFrameUpdateBase(obj, 0);
    }

    /// <summary>009FFBD0.</summary>
    private static void InitializeMilesHandleBase(EnbAudibleSound* sound)
    {
        EnbAudibleSound.InitializeMilesHandleBase(sound);
        UpdateVolumeBase(sound);
    }

    /// <summary>009FFBF0: full within the inner radius, from there a straight line down to nothing at the outer one.</summary>
    private static void UpdateVolumeAtBase(EnbSoundPseudo3D* self, float distance)
    {
        EnbAudibleSound* sound = &self->Base.Base;
        EnbMiles.Device.AIL_lock();
        try
        {
            if (sound->Handle == null) return;
            float volume = sound->Vt->GetRealVolume(sound);
            float outer = sound->Vt->Base.GetDropOffRadius(&sound->Base);
            float inner = self->Base.Vt->GetMaxVolumeRadius(&self->Base);
            float part = 1f;
            if (distance > inner) part = EnbAudibleSound.Clamp(1f - (distance - inner) / (outer - inner));
            sound->Handle->Vt->SetSampleVolume(sound->Handle, EnbAudibleSound.Chop(part * volume * 127f));
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FFCC0: the estimate of the distance as in 009F8180.</summary>
    private static void UpdateDistanceBase(EnbSoundPseudo3D* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            if (self->Base.Base.Handle == null) return;
            self->Vt->UpdateVolumeAt(self, EnbSound3D.EstimateDistance(&self->Base.Base));
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FFDF0: by the sine of the angle between the listener's face and the sound; to his left it goes to the left side.</summary>
    private static void UpdatePanBase(EnbSoundPseudo3D* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            EnbAudibleSound* sound = &self->Base.Base;
            EnbSoundHandleClass* handle = sound->Handle;
            if (handle == null) return;
            ref EnbMatrix3D listener = ref sound->ListenerTransform;
            float x = sound->Transform.M14 - listener.M14;
            float y = sound->Transform.M24 - listener.M24;
            float z = sound->Transform.M34 - listener.M34;
            float ahead = z * listener.M31 + y * listener.M21 + x * listener.M11;
            float left = z * listener.M32 + y * listener.M22 + x * listener.M12;
            float angle = EnbX87.MulToFloat(Math.Atan2(left, ahead), 162.97466f);   // 00B0C654: 1024 for a turn
            float pan = -EnbFastSineTable.Lookup(angle) * 0.5f + 0.5f;
            handle->Vt->SetSamplePan(handle, EnbAudibleSound.Chop(pan * 127f));
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FF9E0: always taken, and nothing is kept of the place before.</summary>
    private static void SetPositionBase(EnbSoundSceneObj* obj, Vector3* position)
    {
        var sound = (EnbAudibleSound*)obj;
        sound->Vt->SetDirty(sound, true);
        sound->Transform.M14 = position->X;
        sound->Transform.M24 = position->Y;
        sound->Transform.M34 = position->Z;
    }

    /// <summary>009FFA10.</summary>
    private static void SetTransformBase(EnbSoundSceneObj* obj, EnbMatrix3D* transform)
    {
        var sound = (EnbAudibleSound*)obj;
        sound->Vt->SetDirty(sound, true);
        sound->Transform = *transform;
    }

    private static void* This(EnbSoundSceneObj* self) => self;                                                   // 009FF940
    private static int ClassNumber(EnbAudibleSound* self) => 4;                                                  // 009FF930
    private static void UpdateVolumeBase(EnbAudibleSound* sound)                                                 // 009FF950
    {
        var self = (EnbSoundPseudo3D*)sound;
        self->Vt->UpdateDistance(self);
    }
    private static void SetListenerTransformBase(EnbSoundSceneObj* self, EnbMatrix3D* transform) => ((EnbAudibleSound*)self)->ListenerTransform = *transform;   // 009FF960
    private static void SetDropOffRadiusBase(EnbSoundSceneObj* self, float radius) => ((EnbAudibleSound*)self)->DropOffRadius = radius;   // 009FFAC0
    private static void SetMaxVolumeRadiusBase(EnbSound3D* self, float radius) => self->MaxVolumeRadius = radius;   // 009FFAA0
}
