using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a sound tells its observer: a class with this vtable and, behind it, the list of the sounds it observes.</summary>
public unsafe struct EnbSoundObserverVt
{
    /// <summary>vt+0.</summary>
    public delegate*<EnbSoundObserver*, byte, void*> ScalarDeletingDestructor;
    /// <summary>vt+4, event 1.</summary>
    public delegate*<EnbSoundObserver*, EnbSoundSceneObj*, void> OnSoundStarted;
    /// <summary>vt+8, event 2.</summary>
    public delegate*<EnbSoundObserver*, EnbSoundSceneObj*, void> OnSoundEnded;
    /// <summary>vt+0xC, event 4: the event's two values.</summary>
    public delegate*<EnbSoundObserver*, nint, nint, void> OnLogicalHeard;
}

/// <summary>The base of an observer, on the retail heap.</summary>
public unsafe struct EnbSoundObserver
{
    /// <summary>+0x00.</summary>
    public EnbSoundObserverVt* Vt;
    /// <summary>+0x04: the sounds it observes, each once.</summary>
    public EnbHeapDynamicVector<nint> Sounds;

    private static int IndexOf(EnbSoundObserver* self, EnbSoundSceneObj* sound)
    {
        for (int i = 0; i < self->Sounds.ActiveCount; i++) if (self->Sounds.Vector[i] == (nint)sound) return i;
        return -1;
    }

    /// <summary>00A02780.</summary>
    public static void Add(EnbSoundObserver* self, EnbSoundSceneObj* sound)
    {
        if (IndexOf(self, sound) == -1) self->Sounds.Add((nint)sound);
    }

    /// <summary>00A027E0.</summary>
    public static void Remove(EnbSoundObserver* self, EnbSoundSceneObj* sound)
    {
        int index = IndexOf(self, sound);
        if (index != -1) self->Sounds.Delete(index);
    }
}

/// <summary>The 34 slots of SoundSceneObjClass's vtable 00B16114. The ones it leaves to its derived classes (009CCD10 in retail) are null here.</summary>
public unsafe struct EnbSoundSceneObjVt
{
    /// <summary>vt+0.</summary>
    public delegate*<EnbSoundSceneObj*, byte, void*> ScalarDeletingDestructor;
    /// <summary>vt+4: this object when it is a Sound3DClass, else null; the next four ask for the other classes.</summary>
    public delegate*<EnbSoundSceneObj*, void*> AsSound3D;
    /// <summary>vt+8.</summary>
    public delegate*<EnbSoundSceneObj*, void*> AsSoundPseudo3D;
    /// <summary>vt+0xC.</summary>
    public delegate*<EnbSoundSceneObj*, void*> AsFilteredSound;
    /// <summary>vt+0x10.</summary>
    public delegate*<EnbSoundSceneObj*, void*> AsListener3D;
    /// <summary>vt+0x14.</summary>
    public delegate*<EnbSoundSceneObj*, void*> AsAudibleSound;
    /// <summary>vt+0x18.</summary>
    public delegate*<EnbSoundSceneObj*, uint> GetId;
    /// <summary>vt+0x1C.</summary>
    public delegate*<EnbSoundSceneObj*, uint, void> SetId;
    /// <summary>vt+0x20(milliseconds).</summary>
    public delegate*<EnbSoundSceneObj*, uint, bool> OnFrameUpdate;
    /// <summary>vt+0x24(event, value, value).</summary>
    public delegate*<EnbSoundSceneObj*, uint, nint, nint, void> OnEvent;
    /// <summary>vt+0x28(events, observer).</summary>
    public delegate*<EnbSoundSceneObj*, uint, EnbSoundObserver*, void> RegisterObserver;
    /// <summary>vt+0x2C.</summary>
    public delegate*<EnbSoundSceneObj*, void> RemoveObserver;
    /// <summary>vt+0x30.</summary>
    public delegate*<EnbSoundSceneObj*, System.Numerics.Vector3*, void> SetPosition;
    /// <summary>vt+0x34(result).</summary>
    public delegate*<EnbSoundSceneObj*, System.Numerics.Vector3*, void> GetPosition;
    /// <summary>vt+0x38.</summary>
    public delegate*<EnbSoundSceneObj*, EnbMatrix3D*, void> SetListenerTransform;
    /// <summary>vt+0x3C.</summary>
    public delegate*<EnbSoundSceneObj*, EnbMatrix3D*, void> SetTransform;
    /// <summary>vt+0x40(result).</summary>
    public delegate*<EnbSoundSceneObj*, EnbMatrix3D*, void> GetTransform;
    /// <summary>vt+0x44.</summary>
    public delegate*<EnbSoundSceneObj*, bool, void> CullSound;
    /// <summary>vt+0x48.</summary>
    public delegate*<EnbSoundSceneObj*, bool> IsSoundCulled;
    /// <summary>vt+0x4C(object, number).</summary>
    public delegate*<EnbSoundSceneObj*, IEnbRefCounted?, uint, void> SetUserData;
    /// <summary>vt+0x50.</summary>
    public delegate*<EnbSoundSceneObj*, uint> GetUserNumber;
    /// <summary>vt+0x54.</summary>
    public delegate*<EnbSoundSceneObj*, IEnbRefCounted?> GetUserData;
    /// <summary>vt+0x58(object, bone name).</summary>
    public delegate*<EnbSoundSceneObj*, EnbRenderObjClass?, string?, void> AttachToBoneName;
    /// <summary>vt+0x5C(object, bone).</summary>
    public delegate*<EnbSoundSceneObj*, EnbRenderObjClass?, int, void> AttachToBone;
    /// <summary>vt+0x60.</summary>
    public delegate*<EnbSoundSceneObj*, EnbRenderObjClass?> GetAttachedObject;
    /// <summary>vt+0x64.</summary>
    public delegate*<EnbSoundSceneObj*, int> GetAttachedBone;
    /// <summary>vt+0x68.</summary>
    public delegate*<EnbSoundSceneObj*, void> ApplyAutoPosition;
    /// <summary>vt+0x6C(start it).</summary>
    public delegate*<EnbSoundSceneObj*, bool, void> AddToScene;
    /// <summary>vt+0x70.</summary>
    public delegate*<EnbSoundSceneObj*, void> RemoveFromScene;
    /// <summary>vt+0x74.</summary>
    public delegate*<EnbSoundSceneObj*, bool> IsInScene;
    /// <summary>vt+0x78.</summary>
    public delegate*<EnbSoundSceneObj*, float, void> SetDropOffRadius;
    /// <summary>vt+0x7C.</summary>
    public delegate*<EnbSoundSceneObj*, float> GetDropOffRadius;
    /// <summary>vt+0x80: +0x1C.</summary>
    public delegate*<EnbSoundSceneObj*, EnbSoundCullObj?> GetCullingWrapper;
    /// <summary>vt+0x84.</summary>
    public delegate*<EnbSoundSceneObj*, EnbSoundCullObj?, void> SetCullingWrapper;
}

/// <summary>SoundSceneObjClass 00A00290 (0x3C bytes, vtables 00B16114, 00B16100, 00B160F8), the base of every sound and listener, on the retail heap.
/// It can lie in multi-lists, is found by its id, tells an observer of its events, and follows a render object it is attached to.
/// <para>The second base (+8, vtable 00B16100) is what saves and loads it: 00A00C70 and 00A00D40. They are not ported: what would call them, 00A03D80
/// (save) and 00A03DD0 (load), has no caller and stands in no table.</para></summary>
public unsafe struct EnbSoundSceneObj
{
    /// <summary>+0x00 the vtable, +0x04 its list nodes.</summary>
    public EnbHeapMultiListObject Listed;
    // +0x08, +0x0C: the base that saves it (see above); its byte is 0.
    /// <summary>+0x10: the second table and the count +0x14, 1 after the constructor.</summary>
    public EnbHeapRefCountClass Counted;
    /// <summary>+0x18: the scene it is in, not counted.</summary>
    public EnbSoundSceneClass* Scene;
    /// <summary>+0x1C: not counted.</summary>
    public EnbManagedPointer CullingWrapper;
    /// <summary>+0x20: not counted.</summary>
    public EnbSoundObserver* Observer;
    /// <summary>+0x24: the events it is told of.</summary>
    public uint ObservedEvents;
    /// <summary>+0x28.</summary>
    public uint Id;
    /// <summary>+0x2C: the render object it is attached to, counted.</summary>
    public EnbManagedRef AttachedObject;
    /// <summary>+0x30: its bone, below 0 for none. The constructor leaves it as it is.</summary>
    public int AttachedBone;
    /// <summary>+0x34.</summary>
    public uint UserNumber;
    /// <summary>+0x38: counted.</summary>
    public EnbManagedRef UserData;

    /// <summary>The vtable with its own slots.</summary>
    public readonly EnbSoundSceneObjVt* Vt => (EnbSoundSceneObjVt*)Listed.Vt;

    // ---- What all of them share. Retail's locks are critical sections: the one who has one may take it again. ----

    private static readonly object s_tableLock = new();                                    // 00C405B0
    private static uint s_nextId = 1000000000;                                             // 00BCB750
    private static EnbHeapDynamicVector<nint> s_table = MakeVector<nint>();                // 00C405C0, by id
    private static readonly object s_releaseLock = new();                                  // 00C40590
    private static EnbHeapDynamicVector<EnbManagedRef> s_releases = MakeVector<EnbManagedRef>();   // 00C40598

    private static readonly EnbHeapRefCountClassVt* s_countedTable = MakeCountedTable();   // 00B160F8
    private static readonly nint s_countedOffset = CountedOffset();
    // For class id 8, the camera: rows (0,-1,0), (0,0,1), (-1,0,0).
    private static readonly EnbMatrix3D s_fromCamera = new() { M12 = -1f, M23 = 1f, M31 = -1f };

    private static EnbHeapDynamicVector<T> MakeVector<T>() where T : unmanaged
    {
        EnbHeapDynamicVector<T> v = default;
        v.Construct();
        return v;
    }

    private static nint CountedOffset()
    {
        EnbSoundSceneObj o;
        return (nint)((byte*)&o.Counted - (byte*)&o);
    }

    private static EnbHeapRefCountClassVt* MakeCountedTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbHeapRefCountClassVt>(typeof(EnbSoundSceneObj));
        t->DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        t->ScalarDeletingDestructor = &DeleteCounted;
        return t;
    }

    // 00A01A70 and its like in the derived classes: back to the object, then its own vt+0.
    private static void* DeleteCounted(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = (EnbSoundSceneObj*)((byte*)counted - s_countedOffset);
        return self->Vt->ScalarDeletingDestructor(self, flags);
    }

    /// <summary>The object's count + 1.</summary>
    public static void AddRef(EnbSoundSceneObj* self) => EnbHeapRefCountClass.AddRef(&self->Counted);

    /// <summary>The object's count - 1; at 0 it is destructed and freed.</summary>
    public static void ReleaseRef(EnbSoundSceneObj* self) => EnbHeapRefCountClass.ReleaseRef(&self->Counted);

    /// <summary>The slots as 00B16114 has them; the table of a derived class starts from it.</summary>
    internal static void FillBase(EnbSoundSceneObjVt* t)
    {
        t->ScalarDeletingDestructor = &Delete;
        t->AsSound3D = t->AsSoundPseudo3D = t->AsFilteredSound = t->AsListener3D = t->AsAudibleSound = &Null;
        t->GetId = &IdOf;
        t->SetId = &SetIdBase;
        t->OnFrameUpdate = &OnFrameUpdateBase;
        t->OnEvent = &OnEventBase;
        t->RegisterObserver = &RegisterObserverBase;
        t->RemoveObserver = &RemoveObserverBase;
        t->SetListenerTransform = &Nothing;
        t->SetUserData = &SetUserDataBase;
        t->GetUserNumber = &UserNumberOf;
        t->GetUserData = &UserDataOf;
        t->AttachToBoneName = &AttachToBoneNameBase;
        t->AttachToBone = &AttachToBoneBase;
        t->GetAttachedObject = &AttachedObjectOf;
        t->GetAttachedBone = &AttachedBoneOf;
        t->ApplyAutoPosition = &ApplyAutoPositionBase;
        t->IsInScene = &InScene;
        t->GetCullingWrapper = &CullingWrapperOf;
        t->SetCullingWrapper = &SetCullingWrapperBase;
    }

    /// <summary>00A00290 with the table of the class that is made: its id is asked for through it, and no class has a slot of its own there. The
    /// object goes into the table of ids.</summary>
    public static void Construct(EnbSoundSceneObj* self, EnbSoundSceneObjVt* table)
    {
        self->Listed.Head = null;
        self->Counted.RefCount = 1;
        self->Scene = null;
        self->CullingWrapper.Construct();
        self->Observer = null;
        self->ObservedEvents = 0;
        self->Id = 0;
        self->AttachedObject.Construct();
        self->UserNumber = 0;
        self->UserData.Construct();
        self->Listed.Vt = table;
        self->Counted.Vt = s_countedTable;
        self->Id = s_nextId;
        s_nextId++;
        PutInTable(self);
    }

    /// <summary>00A007D0, the destructor. The two counted objects are not released here but put aside, under a lock;
    /// <see cref="ReleaseObjects"/> releases them.</summary>
    public static void Destruct(EnbSoundSceneObj* self)
    {
        if (self->Observer != null) EnbSoundObserver.Remove(self->Observer, self);
        self->ObservedEvents = 0;
        self->Observer = null;
        PutAside(ref self->UserData);
        PutAside(ref self->AttachedObject);
        TakeFromTable(self);
        self->CullingWrapper.Clear();   // the port's handle
        EnbHeapMultiListObject.Destruct(&self->Listed);
    }

    // 00A018A0 and inline: the reference moves, nothing is counted.
    private static void PutAside(ref EnbManagedRef field)
    {
        lock (s_releaseLock)
        {
            if (field.IsNull) return;
            field.MoveTo(out EnbManagedRef moved);
            s_releases.Add(moved);
        }
    }

    /// <summary>00A01300: releases what destructed sounds held. Its one caller is the end of the frame update 009F1150, on the game's
    /// thread: a render object's count is not made for more than one. The port has to call it there too.</summary>
    public static void ReleaseObjects()
    {
        // A destructor that runs here may put more aside: the count and the block are read again each time. Retail keeps the lock during the releases; one of them can
        // end in a sound's delayed release, whose thread may be waiting here with that list in its hands, so here nothing is released under it.
        for (int i = 0; ; i++)
        {
            EnbManagedRef held;
            lock (s_releaseLock)
            {
                if (i >= s_releases.ActiveCount)
                {
                    s_releases.ActiveCount = 0;
                    return;
                }
                s_releases.Vector[i].MoveTo(out held);
            }
            held.Release();
        }
    }

    // 00A011E0(id, place): whether the table has it, and where it is or belongs.
    private static bool FindId(uint id, out int place)
    {
        lock (s_tableLock)
        {
            int low = 0, high = s_table.ActiveCount - 1;
            place = 0;
            if (high < 0) return false;
            bool more;
            do
            {
                int middle = (high - low) / 2 + low;
                var other = (EnbSoundSceneObj*)s_table.Vector[middle];
                uint otherId = other->Vt->GetId(other);
                if (id == otherId)
                {
                    place = middle;
                    return true;
                }
                more = low < high;
                if (id < otherId)
                {
                    high = middle - 1;
                    place = middle;
                }
                else place = low = middle + 1;
            } while (more);
            return false;
        }
    }

    // Inline in 00A00290 and 00A00E40: id 0 to the front, another to its place, unless the table has it.
    private static void PutInTable(EnbSoundSceneObj* self)
    {
        uint id = self->Vt->GetId(self);
        lock (s_tableLock)
        {
            if (id == 0) s_table.Insert(0, (nint)self);
            else if (!FindId(id, out int place)) s_table.Insert(place, (nint)self);
        }
    }

    // Inline in 00A007D0 and 00A00E40: whatever object the id finds. Only the id 0 can stand there more than once, and then retail may take out
    // another object's entry and keep the one of an object it frees, which the next search reads: here it is the object's own that goes.
    private static void TakeFromTable(EnbSoundSceneObj* self)
    {
        uint id = self->Vt->GetId(self);
        lock (s_tableLock)
        {
            if (!FindId(id, out int place)) return;
            if (id == 0)
                for (int i = 0; i < s_table.ActiveCount; i++)
                    if (s_table.Vector[i] == (nint)self) place = i;
            s_table.Delete(place);
        }
    }

    /// <summary>Tests only: the object the table has for an id, and how many it has.</summary>
    internal static EnbSoundSceneObj* InTable(uint id, out int count)
    {
        lock (s_tableLock)
        {
            count = s_table.ActiveCount;
            return FindId(id, out int place) ? (EnbSoundSceneObj*)s_table.Vector[place] : null;
        }
    }

    // ---- The slots. ----

    private static void* Delete(EnbSoundSceneObj* self, byte flags)   // 00A00460
    {
        Destruct(self);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    private static void* Null(EnbSoundSceneObj* self) => null;                                       // 009FCBE0, 009F7720, 009F7730, 009F7740, 00A00440
    private static void Nothing(EnbSoundSceneObj* self, EnbMatrix3D* transform) { }                  // 00A00450
    private static uint IdOf(EnbSoundSceneObj* self) => self->Id;                                    // 009F7750
    private static IEnbRefCounted? UserDataOf(EnbSoundSceneObj* self) => self->UserData.Get<IEnbRefCounted>();   // 009F77C0
    private static uint UserNumberOf(EnbSoundSceneObj* self) => self->UserNumber;                    // 009F77B0
    private static EnbRenderObjClass? AttachedObjectOf(EnbSoundSceneObj* self) => self->AttachedObject.Get<EnbRenderObjClass>();   // 009F77D0
    private static int AttachedBoneOf(EnbSoundSceneObj* self) => self->AttachedBone;                 // 009F77E0
    private static bool InScene(EnbSoundSceneObj* self) => self->Scene != null;                      // 009F77F0
    private static EnbSoundCullObj? CullingWrapperOf(EnbSoundSceneObj* self) => self->CullingWrapper.Get<EnbSoundCullObj>();           // 009FCBF0
    private static void SetCullingWrapperBase(EnbSoundSceneObj* self, EnbSoundCullObj? wrapper) => self->CullingWrapper.Set(wrapper);   // 009FCC00

    /// <summary>00A00E40: out of the table, then in again under its new id.</summary>
    private static void SetIdBase(EnbSoundSceneObj* self, uint id)
    {
        TakeFromTable(self);
        self->Id = id;
        PutInTable(self);
    }

    /// <summary>00A00E30.</summary>
    internal static bool OnFrameUpdateBase(EnbSoundSceneObj* self, uint milliseconds)
    {
        self->Vt->ApplyAutoPosition(self);
        return true;
    }

    /// <summary>009F7800.</summary>
    private static void OnEventBase(EnbSoundSceneObj* self, uint e, nint first, nint second)
    {
        EnbSoundObserver* observer = self->Observer;
        if (observer == null || (self->ObservedEvents & e) == 0) return;
        if (e == 1) observer->Vt->OnSoundStarted(observer, self);
        else if (e == 2) observer->Vt->OnSoundEnded(observer, self);
        else if (e == 4) observer->Vt->OnLogicalHeard(observer, first, second);
    }

    /// <summary>009F7850.</summary>
    private static void RegisterObserverBase(EnbSoundSceneObj* self, uint events, EnbSoundObserver* observer)
    {
        if (self->Observer != null) EnbSoundObserver.Remove(self->Observer, self);
        self->ObservedEvents = events;
        self->Observer = observer;
        if (observer != null) EnbSoundObserver.Add(observer, self);
    }

    /// <summary>009F7880: the observer keeps the sound in its list.</summary>
    private static void RemoveObserverBase(EnbSoundSceneObj* self)
    {
        self->Observer = null;
        self->ObservedEvents = 0;
    }

    /// <summary>009F7760.</summary>
    private static void SetUserDataBase(EnbSoundSceneObj* self, IEnbRefCounted? data, uint number)
    {
        self->UserData.Set(data);
        self->UserNumber = number;
    }

    /// <summary>00A009E0. It does not take the place yet; the next frame update does.</summary>
    private static void AttachToBoneNameBase(EnbSoundSceneObj* self, EnbRenderObjClass? obj, string? bone)
    {
        self->AttachedObject.Set(obj);
        self->AttachedBone = obj != null && bone != null ? obj.GetBoneIndex(bone) : -1;
    }

    /// <summary>00A00A40: nothing for the same object and bone, else it takes its place at once.</summary>
    private static void AttachToBoneBase(EnbSoundSceneObj* self, EnbRenderObjClass? obj, int bone)
    {
        if (self->AttachedObject.Get<EnbRenderObjClass>() == obj && self->AttachedBone == bone) return;
        self->AttachedObject.Set(obj);
        self->AttachedBone = bone;
        self->Vt->ApplyAutoPosition(self);
    }

    /// <summary>00A00A90: the transform of the object, or of its bone. That of a camera (class id 8) is turned.</summary>
    private static void ApplyAutoPositionBase(EnbSoundSceneObj* self)
    {
        EnbRenderObjClass? obj = self->AttachedObject.Get<EnbRenderObjClass>();
        if (obj == null) return;
        EnbMatrix3D transform;
        if (self->AttachedBone >= 0) transform = obj.GetBoneTransform(self->AttachedBone);
        else
        {
            obj.ValidateTransform();
            transform = obj.Transform;
            if (obj.GetClassId() == 8) transform = EnbMatrix3D.Multiply(transform, s_fromCamera);
        }
        self->Vt->SetTransform(self, &transform);
    }
}
