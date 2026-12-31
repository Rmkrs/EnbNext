using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 105 slots of Sound3DClass's vtable 00B15894, in retail's order; the first 95 are those of its base.</summary>
public unsafe struct EnbSound3DVt
{
    /// <summary>vt+0 .. +0x178.</summary>
    public EnbAudibleSoundVt Base;
    /// <summary>vt+0x17C: it does not move; asked when it enters a scene.</summary>
    public delegate*<EnbSound3D*, bool, void> SetStatic;
    /// <summary>vt+0x180.</summary>
    public delegate*<EnbSound3D*, bool> IsStatic;
    /// <summary>vt+0x184(units a millisecond, milliseconds since the last one).</summary>
    public delegate*<EnbSound3D*, Vector3*, float, void> SetVelocity;
    /// <summary>vt+0x188(result).</summary>
    public delegate*<EnbSound3D*, Vector3*, void> GetVelocity;
    /// <summary>vt+0x18C(result): the same.</summary>
    public delegate*<EnbSound3D*, Vector3*, void> GetVelocityAgain;
    /// <summary>vt+0x190.</summary>
    public delegate*<EnbSound3D*, bool, void> SetAutoVelocity;
    /// <summary>vt+0x194.</summary>
    public delegate*<EnbSound3D*, bool> IsAutoVelocity;
    /// <summary>vt+0x198: nearer than that it is as loud as it gets.</summary>
    public delegate*<EnbSound3D*, float, void> SetMaxVolumeRadius;
    /// <summary>vt+0x19C.</summary>
    public delegate*<EnbSound3D*, float> GetMaxVolumeRadius;
    /// <summary>vt+0x1A0: +0x128 here.</summary>
    public delegate*<EnbSound3D*, float> GetOuterRadius;
}

/// <summary>Sound3DClass 009F76A0 (0x170 bytes, vtables 00B15894, 00B15880, 00B15878) over AudibleSoundClass, on the retail heap: a sound with a place that
/// goes through a 3D sample of Miles.
/// <para>Not ported, as no way leads there: the copies 009F7C90 and 009F7DB0 (their callers, 00A035C0 .. 00A03628, have no reference) and what saves and
/// loads (009F9020 .. 009F9380).</para></summary>
public unsafe struct EnbSound3D
{
    /// <summary>+0x000 .. +0x134.</summary>
    public EnbAudibleSound Base;
    /// <summary>+0x138: it was given a place; the first one has none before it.</summary>
    public bool HasPlace;
    /// <summary>+0x139: its velocity comes from its places. The constructor sets it.</summary>
    public bool AutoVelocity;
    /// <summary>+0x13C.</summary>
    public Vector3 Velocity;
    /// <summary>+0x148: the listener's.</summary>
    public Vector3 ListenerVelocity;
    /// <summary>+0x154.</summary>
    public float MaxVolumeRadius;
    /// <summary>+0x158.</summary>
    public bool IsStatic;
    /// <summary>+0x15C.</summary>
    public uint LastUpdate;
    /// <summary>+0x160: 0 before the first one.</summary>
    public uint LastListenerUpdate;
    /// <summary>+0x164: the pitch does not go below that. The game writes this and the next two itself (0043E530).</summary>
    public float MinPitchFactor;
    /// <summary>+0x168.</summary>
    public float MaxPitchFactor;
    /// <summary>+0x16C: the speeds are taken times that.</summary>
    public float DopplerFactor;

    /// <summary>00C404F8: the option Doppler_Enabled; 00514480 writes it when the options are read.</summary>
    public static bool IsDopplerOn;

    /// <summary>The vtable with all its slots.</summary>
    public readonly EnbSound3DVt* Vt => (EnbSound3DVt*)Base.Base.Listed.Vt;

    /// <summary>00B15894.</summary>
    public static readonly EnbSound3DVt* Table = MakeTable();

    private static EnbSound3DVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSound3DVt>(typeof(EnbSound3D));
        FillTable(t);
        return t;
    }

    /// <summary>The slots as 00B15894 has them; the table of a derived class starts from it.</summary>
    internal static void FillTable(EnbSound3DVt* t)
    {
        EnbAudibleSound.FillTable(&t->Base);
        t->Base.Base.ScalarDeletingDestructor = &Delete;
        t->Base.Base.AsSound3D = &This;
        t->Base.Base.OnFrameUpdate = &OnFrameUpdateBase;
        t->Base.Base.SetPosition = &SetPositionBase;
        t->Base.Base.SetListenerTransform = &SetListenerTransformBase;
        t->Base.Base.SetTransform = &SetTransformBase;
        t->Base.Base.AddToScene = &AddToSceneBase;
        t->Base.Base.RemoveFromScene = &RemoveFromSceneBase;
        t->Base.Base.SetDropOffRadius = &SetDropOffRadiusBase;
        t->Base.GetClassNumber = &ClassNumber;
        t->Base.Play = &PlayBase;
        t->Base.GetPriority = &PriorityOf;
        t->Base.SetMilesHandle = &SetMilesHandleBase;
        t->Base.InitializeMilesHandle = &InitializeMilesHandleBase;
        t->Base.AllocateMilesHandle = &AllocateMilesHandleBase;
        t->SetStatic = &SetStaticBase;
        t->IsStatic = &IsStaticOf;
        t->SetVelocity = &SetVelocityBase;
        t->GetVelocity = &VelocityOf;
        t->GetVelocityAgain = &VelocityOf;
        t->SetAutoVelocity = &SetAutoVelocityBase;
        t->IsAutoVelocity = &IsAutoVelocityOf;
        t->SetMaxVolumeRadius = &SetMaxVolumeRadiusBase;
        t->GetMaxVolumeRadius = &MaxVolumeRadiusOf;
        t->GetOuterRadius = &OuterRadiusOf;
    }

    /// <summary>009F76A0.</summary>
    public static EnbSound3D* Construct(EnbSound3D* self) => Construct(self, Table);

    /// <summary>009F76A0 with the table of the class that is made.</summary>
    internal static EnbSound3D* Construct(EnbSound3D* self, EnbSound3DVt* table)
    {
        EnbAudibleSound.Construct(&self->Base, &table->Base);
        self->AutoVelocity = true;
        self->HasPlace = false;
        self->Velocity = default;
        self->ListenerVelocity = default;
        self->MaxVolumeRadius = 0f;
        self->IsStatic = false;
        self->LastUpdate = 0;
        self->LastListenerUpdate = 0;
        self->MinPitchFactor = 0f;
        self->MaxPitchFactor = 0f;
        self->DopplerFactor = 0f;
        return self;
    }

    /// <summary>009F7D80, the destructor: the handle first, then the base.</summary>
    internal static void Destruct(EnbSound3D* self)
    {
        self->Base.Base.Listed.Vt = Table;
        try { EnbAudibleSound.FreeMilesHandleBase(&self->Base); }
        finally { EnbAudibleSound.Destruct(&self->Base); }
    }

    private static void* Delete(EnbSoundSceneObj* self, byte flags)   // 009F7C50
    {
        try { Destruct((EnbSound3D*)self); }
        finally { if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self); }
        return self;
    }

    // FCOMP, TEST AH,0x40: equal, or one of them is no number.
    private static bool Same(float a, float b) => !(a < b || a > b);

    private static bool SamePlace(in EnbMatrix3D m, in Vector3 place) => Same(m.M14, place.X) && Same(m.M24, place.Y) && Same(m.M34, place.Z);

    /// <summary>009F8630, and inline in 009F8350.</summary>
    private static bool Same(EnbMatrix3D* a, EnbMatrix3D* b)
    {
        float* x = (float*)a, y = (float*)b;
        for (int i = 0; i < 12; i++) if (!Same(x[i], y[i])) return false;
        return true;
    }

    private static Vector3 PlaceIn(in EnbMatrix3D m) => new(m.M14, m.M24, m.M34);

    /// <summary>009F7E20: whether it asks for a voice is not the caller's to say; one that is not heard asks for none.</summary>
    private static bool PlayBase(EnbAudibleSound* sound, bool withHandle)
    {
        if (sound->State != 1) ((EnbSound3D*)sound)->LastUpdate = EnbSoundClock.Now();
        return EnbAudibleSound.PlayBase(sound, !sound->IsCulled);
    }

    /// <summary>009F7E80: the scene is told that it moved, it follows its object, its velocity comes from the way since the last frame, then what the base
    /// does.</summary>
    internal static bool OnFrameUpdateBase(EnbSoundSceneObj* obj, uint milliseconds)
    {
        var self = (EnbSound3D*)obj;
        EnbMiles.Device.AIL_lock();
        try
        {
            Vector3 before = PlaceIn(self->Base.PreviousTransform);
            if (self->Base.IsDirty && !obj->CullingWrapper.IsNull)
            {
                EnbSoundSceneClass* scene = obj->Scene;
                scene->Vt->UpdateSound(scene, obj->CullingWrapper.Get<EnbSoundCullObj>());
                self->Base.IsDirty = false;
            }
            obj->Vt->ApplyAutoPosition(obj);
            if (!self->HasPlace) before = PlaceIn(self->Base.Transform);
            if (IsDopplerOn && self->AutoVelocity && self->Base.Vt->GetClassNumber(&self->Base) != 3 && !SamePlace(self->Base.Transform, before))
            {
                Vector3 now = PlaceIn(self->Base.Transform), velocity = default;
                float elapsed = EnbSoundClock.Now() - self->LastUpdate;
                if (elapsed > 0f)
                {
                    float part = 1f / elapsed;
                    velocity = new Vector3((now.X - before.X) * part, (now.Y - before.Y) * part, (now.Z - before.Z) * part);
                }
                self->Vt->SetVelocity(self, &velocity, elapsed);
            }
            self->LastUpdate = EnbSoundClock.Now();
            self->Base.PreviousTransform = self->Base.Transform;
            if (self->Base.Handle != null) UpdateEdgeVolume(self);
            UpdateMilesPlace(self);
            return EnbAudibleSound.OnFrameUpdateBase(obj, 0);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009F8180: in the last 0.15 of its radius it gets softer, down to nothing at its end.</summary>
    private static void UpdateEdgeVolume(EnbSound3D* self)
    {
        EnbAudibleSound* sound = &self->Base;
        float radius = sound->DropOffRadius;
        if (Same(radius, 0f) || sound->Base.Vt->AsSoundPseudo3D(&sound->Base) != null) return;
        float distance = EstimateDistance(sound);
        float inner = radius * 0.85f;
        if (!(distance >= inner))
        {
            sound->Vt->SetCurrentVolume(sound, sound->Volume);
            return;
        }
        if (distance > radius) return;
        float part = 1f - (distance - inner) / (radius - inner);
        if (!(part >= 0f)) part = 0f;
        else if (part > 1f) part = 1f;
        sound->Vt->SetCurrentVolume(sound, part * sound->Volume);
    }

    /// <summary>Inline in 009F8180 and 009FFCC0: how far the listener is, from the three sides without a root.</summary>
    internal static float EstimateDistance(EnbAudibleSound* sound) => EstimateLength(sound->ListenerTransform.M14 - sound->Transform.M14,
        sound->ListenerTransform.M24 - sound->Transform.M24, sound->ListenerTransform.M34 - sound->Transform.M34);

    /// <summary>The same for three sides; inline also in 009F9B10.</summary>
    internal static float EstimateLength(float x, float y, float z)
    {
        float longest = MathF.Abs(x), middle = MathF.Abs(y);
        z = MathF.Abs(z);
        float shortest = z;
        if (!(longest >= middle)) (longest, middle) = (middle, longest);
        if (!(longest >= z))
        {
            shortest = longest;
            longest = z;
        }
        if (!(middle >= shortest)) middle = shortest;   // the shortest keeps its value
        return shortest * 0.25f + middle * 0.34375f + longest;
    }

    /// <summary>009F8350: an equal one is not taken; the first one is also the one before.</summary>
    private static void SetTransformBase(EnbSoundSceneObj* obj, EnbMatrix3D* transform)
    {
        var self = (EnbSound3D*)obj;
        if (Same(transform, &self->Base.Transform)) return;
        self->Base.Transform = *transform;
        self->Base.Vt->SetDirty(&self->Base, true);
        if (self->HasPlace) return;
        self->Base.PreviousTransform = *transform;
        self->HasPlace = true;
    }

    /// <summary>009F8760.</summary>
    private static void SetPositionBase(EnbSoundSceneObj* obj, Vector3* position)
    {
        var self = (EnbSound3D*)obj;
        EnbMiles.Device.AIL_lock();
        try
        {
            if (SamePlace(self->Base.Transform, *position)) return;
            self->Base.PreviousTransform = self->Base.Transform;
            self->Base.Transform.M14 = position->X;
            self->Base.Transform.M24 = position->Y;
            self->Base.Transform.M34 = position->Z;
            self->Base.Vt->SetDirty(&self->Base, true);
            if (self->HasPlace) return;
            self->Base.PreviousTransform = self->Base.Transform;
            self->HasPlace = true;
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009F84A0: with Doppler also the listener's velocity, units a millisecond.</summary>
    private static void SetListenerTransformBase(EnbSoundSceneObj* obj, EnbMatrix3D* transform)
    {
        var self = (EnbSound3D*)obj;
        EnbMatrix3D* listener = &self->Base.ListenerTransform;
        if (Same(listener, transform)) return;
        if (IsDopplerOn && self->AutoVelocity)
        {
            self->ListenerVelocity = new Vector3(transform->M14 - listener->M14, transform->M24 - listener->M24, transform->M34 - listener->M34);
            uint now = EnbSoundClock.Now();
            if (self->LastListenerUpdate == 0) self->LastListenerUpdate = now;
            double elapsed = now - self->LastListenerUpdate;
            float part = (float)(1.0 / (elapsed > 1.0 ? elapsed : 1.0));
            self->ListenerVelocity.X = part * self->ListenerVelocity.X;
            self->ListenerVelocity.Y = part * self->ListenerVelocity.Y;
            self->ListenerVelocity.Z = part * self->ListenerVelocity.Z;
            self->LastListenerUpdate = now;
        }
        *listener = *transform;
    }

    /// <summary>009F8680: its place and direction as the listener sees them; retail's x forward, y left and z up are Miles' z, -x and y.</summary>
    private static void UpdateMilesPlace(EnbSound3D* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            EnbSoundHandleClass* handle = self->Base.Handle;
            if (handle == null) return;
            EnbMatrix3D m = EnbMatrix3D.Multiply(self->Base.ListenerTransform.OrthonormalInverse(), self->Base.Transform);
            EnbMiles.Device.AIL_set_3D_position(handle->Vt->Get3DSample(handle), -m.M24, m.M34, m.M14);
            handle = self->Base.Handle;
            EnbMiles.Device.AIL_set_3D_orientation(handle->Vt->Get3DSample(handle), -m.M21, m.M31, m.M11, -m.M23, m.M33, m.M13);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009F8920: the velocity is kept smoothed (0.85 of the new one), and with a handle the pitch goes toward the one of the Doppler effect: 3.4 over
    /// 3.4 less (toward the listener) or more (away) the speed, by at most a step for the time that went by, between the game's two limits.</summary>
    private static void SetVelocityBase(EnbSound3D* self, Vector3* velocity, float milliseconds)
    {
        const float fresh = 0.85f, sound = 3.4f;   // 00B15864, 00B15A3C
        EnbMiles.Device.AIL_lock();
        try
        {
            Vector3 old = self->Velocity;
            self->Velocity = *velocity;
            self->Base.Vt->SetDirty(&self->Base, true);
            if (self->Base.Handle == null) return;

            float dx = self->Base.ListenerTransform.M14 - self->Base.Transform.M14;
            float dy = self->Base.ListenerTransform.M24 - self->Base.Transform.M24;
            float dz = self->Base.ListenerTransform.M34 - self->Base.Transform.M34;
            float x = self->Velocity.X - self->ListenerVelocity.X;
            float y = self->Velocity.Y - self->ListenerVelocity.Y;
            float z = self->Velocity.Z - self->ListenerVelocity.Z;
            float square = x * x + y * y + z * z;
            if (!Same(square, 0f))
            {
                float inverse = EnbCollisionMath.InvSqrt(square);
                x = inverse * x;
                y = inverse * y;
                z = inverse * z;
            }
            square = dy * dy + dz * dz + dx * dx;
            if (!Same(square, 0f))
            {
                float inverse = EnbCollisionMath.InvSqrt(square);
                dx = inverse * dx;
                dy = dy * inverse;
                dz = dz * inverse;
            }
            float toward = dz * z + dy * y + dx * x;

            x = toward * (velocity->X - self->ListenerVelocity.X);
            y = toward * (velocity->Y - self->ListenerVelocity.Y);
            z = toward * (velocity->Z - self->ListenerVelocity.Z);
            const float kept = 1f - fresh;
            x = fresh * x + kept * old.X;
            y = fresh * y + old.Y * kept;
            z = kept * old.Z + fresh * z;
            self->Velocity = new Vector3(x, y, z);
            float factor = self->DopplerFactor;
            x *= factor;
            y *= factor;
            z *= factor;
            float speed = MathF.Sqrt(z * z + y * y + x * x);
            if (speed > sound) speed = sound;
            float left = toward > 0f ? sound - speed : speed + sound;
            if (Same(left, 0f)) left = 1f;
            float pitch = sound / left;

            float current = self->Base.Vt->GetPitchFactor(&self->Base);
            float step = milliseconds * 0.05f * 0.03003003f;   // 00AE9AE4, 00B15A38
            float highest = step + current, lowest = current - step;
            if (pitch > highest) pitch = highest;
            else if (!(pitch >= lowest)) pitch = lowest;
            if (!(pitch >= self->MinPitchFactor)) pitch = self->MinPitchFactor;
            else if (pitch > self->MaxPitchFactor) pitch = self->MaxPitchFactor;
            self->Base.Vt->SetPitchFactor(&self->Base, pitch);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    // Inline in 009F8D00, 009F8D70 and 009F8DE0: at least 1 for the inner one.
    private static void SetMilesDistances(EnbSound3D* self)
    {
        float inner = self->MaxVolumeRadius > 1f ? self->MaxVolumeRadius : 1f;
        EnbMiles.Device.AIL_set_3D_sample_distances(self->Base.Handle->Vt->Get3DSample(self->Base.Handle), self->Base.DropOffRadius, inner);
    }

    /// <summary>009F8D00.</summary>
    private static void SetDropOffRadiusBase(EnbSoundSceneObj* obj, float radius)
    {
        var self = (EnbSound3D*)obj;
        EnbMiles.Device.AIL_lock();
        try
        {
            self->Base.DropOffRadius = radius;
            self->Base.Vt->SetDirty(&self->Base, true);
            if (self->Base.Handle != null) SetMilesDistances(self);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009F8D70.</summary>
    private static void SetMaxVolumeRadiusBase(EnbSound3D* self, float radius)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            self->MaxVolumeRadius = radius;
            self->Base.Vt->SetDirty(&self->Base, true);
            if (self->Base.Handle != null) SetMilesDistances(self);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009F91C0.</summary>
    private static void SetMilesHandleBase(EnbAudibleSound* sound, nint milesHandle)
    {
        sound->Vt->FreeMilesHandle(sound);
        if (milesHandle == -1 || sound->Buffer == null) return;
        EnbSoundHandleClass* handle = &EnbSound3DHandleClass.Construct(EnbRetailHeap.AllocateMemory<EnbSound3DHandleClass>())->Base;
        sound->Handle = handle;
        handle->Vt->SetMilesHandle(handle, milesHandle);
        sound->Vt->InitializeMilesHandle(sound);
    }

    /// <summary>009F8DE0.</summary>
    private static void InitializeMilesHandleBase(EnbAudibleSound* sound)
    {
        var self = (EnbSound3D*)sound;
        EnbMiles.Device.AIL_lock();
        try
        {
            if (sound->State == 1) sound->Vt->UpdatePlayPosition(sound);
            if (sound->Handle == null) return;
            sound->Handle->Vt->Initialize(sound->Handle, sound->Buffer);
            sound->Handle->Vt->GetSampleMsPosition(sound->Handle, (int*)&sound->Duration, null);
            float volume = sound->Vt->GetRealVolume(sound);
            sound->Handle->Vt->SetSampleVolume(sound->Handle, EnbAudibleSound.Chop(volume * 127f));
            sound->Handle->Vt->SetSamplePan(sound->Handle, EnbAudibleSound.Chop(sound->Pan * 127f));
            sound->Handle->Vt->SetSampleLoopCount(sound->Handle, sound->LoopCount);
            SetMilesDistances(self);
            float level = EnbWWAudio.Engine->EffectsLevel;
            EnbMiles.Device.AIL_set_3D_sample_effects_level(sound->Handle->Vt->Get3DSample(sound->Handle), level);
            UpdateMilesPlace(self);
            if (!Same(sound->PitchFactor, 1f)) sound->Vt->SetPitchFactor(sound, sound->PitchFactor);
            if (sound->State == 1)
            {
                sound->Handle->Vt->StartSample(sound->Handle);
                sound->Handle->Vt->SetSampleLoopCount(sound->Handle, sound->LoopsLeft);
            }
            sound->Vt->Seek(sound, sound->Place);
            sound->Handle->Vt->SetSampleUserData(sound->Handle, 0, (nint)sound);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009F8F40.</summary>
    private static void AllocateMilesHandleBase(EnbAudibleSound* sound)
    {
        if (sound->Handle != null) return;
        sound->Vt->SetMilesHandle(sound, EnbWWAudioClass.Take3DSampleHandle(EnbWWAudio.Engine, sound));
    }

    /// <summary>009F8F70: a static one among the static sounds. It knows its scene only after that.</summary>
    private static void AddToSceneBase(EnbSoundSceneObj* obj, bool start)
    {
        EnbSoundSceneClass* scene = EnbWWAudio.Engine->Scene;
        if (scene == null || obj->Scene != null) return;
        if (((EnbSound3D*)obj)->IsStatic) scene->Vt->AddStaticSound(scene, (EnbAudibleSound*)obj, start);
        else scene->Vt->AddSound(scene, (EnbAudibleSound*)obj, start);
        obj->Scene = scene;
    }

    /// <summary>009F8FC0.</summary>
    private static void RemoveFromSceneBase(EnbSoundSceneObj* obj)
    {
        EnbSoundSceneClass* scene = obj->Scene;
        if (scene == null) return;
        if (((EnbSound3D*)obj)->IsStatic) scene->Vt->RemoveStaticSound(scene, (EnbAudibleSound*)obj, true);
        else scene->Vt->RemoveSound(scene, (EnbAudibleSound*)obj, true);
        obj->Scene = null;
        obj->CullingWrapper.Clear();
    }

    private static void* This(EnbSoundSceneObj* self) => self;                                            // 009F7AB0
    private static int ClassNumber(EnbAudibleSound* self) => 2;                                           // 009F7A80
    private static float PriorityOf(EnbAudibleSound* self) => self->IsCulled ? 0f : self->Priority;       // 009F7AC0
    private static void SetStaticBase(EnbSound3D* self, bool isStatic) => self->IsStatic = isStatic;      // 009F7A90
    private static bool IsStaticOf(EnbSound3D* self) => self->IsStatic;                                   // 009F7AA0
    private static void VelocityOf(EnbSound3D* self, Vector3* result) => *result = self->Velocity;        // 009F7BC0, 009F7B90
    private static void SetAutoVelocityBase(EnbSound3D* self, bool on) => self->AutoVelocity = on;        // 009F7BF0
    private static bool IsAutoVelocityOf(EnbSound3D* self) => self->AutoVelocity;                         // 009F7C00
    private static float MaxVolumeRadiusOf(EnbSound3D* self) => self->MaxVolumeRadius;                    // 009F7C10
    private static float OuterRadiusOf(EnbSound3D* self) => self->Base.DropOffRadius;                     // 009F7C20
}
