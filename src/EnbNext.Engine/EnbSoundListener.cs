using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>The first 107 slots of Listener3DClass's vtable 00B163D0, in retail's order. Fifteen more (+0x1AC .. +0x1E4, 00A02D00 .. 00A02DE0) do nothing and
/// nothing calls them.</summary>
public unsafe struct EnbListener3DVt
{
    /// <summary>vt+0 .. +0x1A0.</summary>
    public EnbSound3DVt Base;
    /// <summary>vt+0x1A4: the scene takes it as its second listener.</summary>
    public delegate*<EnbListener3D*, void> OnEnterScene;
    /// <summary>vt+0x1A8.</summary>
    public delegate*<EnbListener3D*, void> OnLeaveScene;
}

/// <summary>Listener3DClass 00A02C30 (0x170 bytes, vtables 00B163D0, 00B163BC, 00B163B4) over Sound3DClass, on the retail heap: who hears. It never plays, and it
/// never has a handle: 009F1820, which asks Miles for its listener, has no reference in the file, and no other place gives it one. So Miles' listener stays
/// where Miles puts it, and the 3D sounds say where they are for him (009F8680). The slots for a handle stand here as retail has them.
/// <para>Of the other two classes of this file in retail nothing is ported: LogicalSoundClass 00A01AD0 is made by a definition (see
/// <see cref="EnbAudibleSound"/>) and by 009F36B0, LogicalListenerClass 00A02160 by 009F36E0; neither has a reference in the file.</para></summary>
public unsafe struct EnbListener3D
{
    /// <summary>All of it.</summary>
    public EnbSound3D Base;

    /// <summary>The vtable with all its slots.</summary>
    public readonly EnbListener3DVt* Vt => (EnbListener3DVt*)Base.Base.Base.Listed.Vt;

    /// <summary>00B163D0.</summary>
    public static readonly EnbListener3DVt* Table = MakeTable();

    private static EnbListener3DVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbListener3DVt>(typeof(EnbListener3D));
        EnbSound3D.FillTable(&t->Base);
        EnbAudibleSoundVt* sound = &t->Base.Base;
        sound->Base.ScalarDeletingDestructor = &Delete;
        sound->Base.AsListener3D = &This;
        sound->Base.SetDropOffRadius = &NoRadius;
        sound->Base.GetDropOffRadius = &Zero;
        sound->GetClassNumber = &ClassNumber;
        sound->Pause = &No;
        sound->Resume = &No;
        sound->Stop = &No;
        sound->Seek = &NoSeek;
        sound->GetState = &Stopped;
        sound->FreeMilesHandle = &Nothing;
        sound->InitializeMilesHandle = &InitializeMilesHandleBase;
        sound->AllocateMilesHandle = &Nothing;
        t->Base.SetMaxVolumeRadius = &NoRadius;
        t->Base.GetMaxVolumeRadius = &Zero;
        t->OnEnterScene = &OnEnterSceneBase;
        t->OnLeaveScene = &OnLeaveSceneBase;
        return t;
    }

    /// <summary>00A02C30.</summary>
    public static EnbListener3D* Construct(EnbListener3D* self) => (EnbListener3D*)EnbSound3D.Construct(&self->Base, &Table->Base);

    private static void* Delete(EnbSoundSceneObj* self, byte flags)   // 00A02DF0
    {
        try { EnbSound3D.Destruct((EnbSound3D*)self); }
        finally { if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self); }
        return self;
    }

    /// <summary>00A02E50: at the origin, face z, up y.</summary>
    private static void InitializeMilesHandleBase(EnbAudibleSound* sound)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            if (sound->Handle == null) return;
            EnbMiles.Device.AIL_set_3D_position(sound->Handle->Vt->Get3DSample(sound->Handle), 0f, 0f, 0f);
            EnbMiles.Device.AIL_set_3D_orientation(sound->Handle->Vt->Get3DSample(sound->Handle), 0f, 0f, 1f, 0f, 1f, 0f);
            sound->Handle->Vt->SetSampleUserData(sound->Handle, 0, (nint)sound);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    private static void* This(EnbSoundSceneObj* self) => self;                                                                      // 00A02C60
    private static int ClassNumber(EnbAudibleSound* self) => 3;                                                                     // 00A02C50
    private static bool No(EnbAudibleSound* self) => false;                                                                         // 00A02C70, 00A02C80
    private static bool No(EnbAudibleSound* self, bool remove) => false;                                                            // 00A02C90
    private static void NoSeek(EnbAudibleSound* self, uint milliseconds) { }                                                        // 00A02CA0
    private static int Stopped(EnbAudibleSound* self) => 0;                                                                         // 00A02CB0
    private static void NoRadius(EnbSoundSceneObj* self, float radius) { }                                                          // 00A02CE0
    private static void NoRadius(EnbSound3D* self, float radius) { }                                                                // 00A02CC0
    private static float Zero(EnbSoundSceneObj* self) => 0f;                                                                        // 00A02CF0
    private static float Zero(EnbSound3D* self) => 0f;                                                                              // 00A02CD0
    private static void Nothing(EnbAudibleSound* self) { }                                                                          // 00A02EC0, 00A02EB0
    private static void OnEnterSceneBase(EnbListener3D* self) => self->Base.Base.Vt->AllocateMilesHandle(&self->Base.Base);         // 00A02ED0
    private static void OnLeaveSceneBase(EnbListener3D* self) => self->Base.Base.Vt->FreeMilesHandle(&self->Base.Base);             // 00A02EE0
}
