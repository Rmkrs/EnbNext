using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 26 slots of SoundSceneClass's vtable 00B15A40, in retail's order.</summary>
public unsafe struct EnbSoundSceneVt
{
    /// <summary>vt+0.</summary>
    public delegate*<EnbSoundSceneClass*, byte, void*> ScalarDeletingDestructor;
    /// <summary>vt+4(least, greatest corner).</summary>
    public delegate*<EnbSoundSceneClass*, Vector3*, Vector3*, void> SetExtents;
    /// <summary>vt+8(at most so many, -1 for four): for logical sounds, null here.</summary>
    public delegate*<EnbSoundSceneClass*, int, void> CollectLogicalSounds;
    /// <summary>vt+0xC(object, bone).</summary>
    public delegate*<EnbSoundSceneClass*, EnbRenderObjClass?, int, void> AttachListenerToObject;
    /// <summary>vt+0x10.</summary>
    public delegate*<EnbSoundSceneClass*, Vector3*, void> SetListenerPosition;
    /// <summary>vt+0x14(result).</summary>
    public delegate*<EnbSoundSceneClass*, Vector3*, void> GetListenerPosition;
    /// <summary>vt+0x18.</summary>
    public delegate*<EnbSoundSceneClass*, EnbMatrix3D*, void> SetListenerTransform;
    /// <summary>vt+0x1C(result).</summary>
    public delegate*<EnbSoundSceneClass*, EnbMatrix3D*, void> GetListenerTransform;
    /// <summary>vt+0x20.</summary>
    public delegate*<EnbSoundSceneClass*, EnbAudibleSound*> GetSecondListener;
    /// <summary>vt+0x24.</summary>
    public delegate*<EnbSoundSceneClass*, EnbAudibleSound*, void> SetSecondListener;
    /// <summary>vt+0x28: every sound out of it.</summary>
    public delegate*<EnbSoundSceneClass*, void> Flush;
    /// <summary>vt+0x2C(the culling wrapper of a sound that moved).</summary>
    public delegate*<EnbSoundSceneClass*, EnbSoundCullObj?, void> UpdateSound;
    /// <summary>vt+0x30(sound, start it).</summary>
    public delegate*<EnbSoundSceneClass*, EnbAudibleSound*, bool, void> AddSound;
    /// <summary>vt+0x34(sound, stop it).</summary>
    public delegate*<EnbSoundSceneClass*, EnbAudibleSound*, bool, void> RemoveSound;
    /// <summary>vt+0x38(sound, start it).</summary>
    public delegate*<EnbSoundSceneClass*, EnbAudibleSound*, bool, void> AddStaticSound;
    /// <summary>vt+0x3C(sound, stop it).</summary>
    public delegate*<EnbSoundSceneClass*, EnbAudibleSound*, bool, void> RemoveStaticSound;
    /// <summary>vt+0x40 009FAAD0, vt+0x44 009FABF0, vt+0x48 009FAD30, vt+0x4C 009FADA0: the logical sounds and listeners.</summary>
    public void* AddLogicalSound, RemoveLogicalSound, AddLogicalListener, RemoveLogicalListener;
    /// <summary>vt+0x50(milliseconds).</summary>
    public delegate*<EnbSoundSceneClass*, uint, void> OnFrameUpdate;
    /// <summary>vt+0x54: the listener's Miles handle given back and taken again.</summary>
    public delegate*<EnbSoundSceneClass*, void> InitializeListener;
    /// <summary>vt+0x58 009FAE90, for logical sounds; vt+0x5C 009FAF40 and vt+0x60 009FAFC0, which save and load.</summary>
    public void* IsLogicalSoundInScene, SaveStatic, LoadStatic;
    /// <summary>vt+0x64(listener, list).</summary>
    public delegate*<EnbSoundSceneClass*, EnbAudibleSound*, EnbHeapMultiList*, void> CollectAudibleSounds;
}

/// <summary>The culling wrapper of a sound (0x7C bytes, vtables 00B15B2C and 00B15B24, made inline in 009FA2E0 and 009FA840): what the culling systems know of it.
/// A managed object, because its base is: one for each time a sound enters the scene. The scene's lists hold the sounds themselves where retail's hold the
/// wrappers; there is one for one.</summary>
public sealed unsafe class EnbSoundCullObj : EnbCullableClass
{
    /// <summary>+0x30: counted, until it leaves the scene.</summary>
    public EnbAudibleSound* Sound;

    /// <summary>vt+0x14 009FA600 on a new one; vt+0x18 009FA4A0 reads it.</summary>
    public EnbSoundCullObj(EnbAudibleSound* sound)
    {
        EnbSoundSceneObj.AddRef(&sound->Base);
        Sound = sound;
        SetCullBox(GetBox());
    }

    /// <summary>vt+4 009FA6A0: the sound's place, and its radius to each side.</summary>
    public EnbAABoxClass GetBox()
    {
        EnbMatrix3D m;
        Sound->Base.Vt->GetTransform(&Sound->Base, &m);
        Vector3 extent;
        extent.X = Sound->Base.Vt->GetDropOffRadius(&Sound->Base);
        extent.Y = Sound->Base.Vt->GetDropOffRadius(&Sound->Base);
        extent.Z = Sound->Base.Vt->GetDropOffRadius(&Sound->Base);
        return new EnbAABoxClass { Center = new Vector3(m.M14, m.M24, m.M34), Extent = extent };
    }
}

/// <summary>The culling systems of the scene, which are managed: the ones the renderer has. Made once, with the scene.</summary>
internal sealed class EnbSoundSceneCulling
{
    /// <summary>+0x16C (vtable 00B15ADC): the sounds that move.</summary>
    public readonly EnbGridCullSystem Moving = new();
    /// <summary>+0x1D4 (vtable 00B15AA8): the static ones.</summary>
    public readonly EnbAABTreeCullSystem Static = new();
}

/// <summary>What 009F9B10 finds (0x10 bytes, vtable 00B15B1C), from a pool of its own (00C40500): blocks of 0x40, never given back.</summary>
public unsafe struct EnbAudibleInfo
{
    /// <summary>+0x00, +0x04. Its first word is the next free one while it is in the pool.</summary>
    public EnbHeapMultiListObject Listed;
    /// <summary>+0x08: not counted.</summary>
    public EnbAudibleSound* Sound;
    /// <summary>+0x0C: the square of its distance to the listener.</summary>
    public float SquareDistance;

    private const int InABlock = 0x40;
    private static readonly object s_lock = new();   // 00C40510
    private static EnbAudibleInfo* s_free;           // 00C40500
    private static void** s_blocks;                  // 00C40504: +0 of a block is the one before it

    /// <summary>00C40508 and 00C4050C.</summary>
    internal static int FreeCount, TotalCount;

    /// <summary>009FB720 and the constructor inline in 009F9B10.</summary>
    internal static EnbAudibleInfo* New(EnbAudibleSound* sound, float squareDistance)
    {
        EnbAudibleInfo* info;
        lock (s_lock)
        {
            if (s_free == null)
            {
                void** before = s_blocks;
                s_blocks = (void**)EnbRetailHeap.AllocateMemory((uint)(sizeof(void*) + InABlock * sizeof(EnbAudibleInfo)));
                *s_blocks = before;
                s_free = (EnbAudibleInfo*)(s_blocks + 1);
                for (int i = 0; i < InABlock; i++) s_free[i].Listed.Vt = s_free + i + 1;
                s_free[InABlock - 1].Listed.Vt = null;
                FreeCount += InABlock;
                TotalCount += InABlock;
            }
            info = s_free;
            s_free = (EnbAudibleInfo*)info->Listed.Vt;
            FreeCount--;
        }
        info->Listed.Vt = null;
        info->Listed.Head = null;
        info->Sound = sound;
        info->SquareDistance = squareDistance;
        return info;
    }

    /// <summary>009F9F40(1): out of its list, and back to the pool.</summary>
    internal static void Delete(EnbAudibleInfo* self)
    {
        EnbHeapMultiListObject.Destruct(&self->Listed);
        lock (s_lock)
        {
            self->Listed.Vt = s_free;
            s_free = self;
            FreeCount++;
        }
    }
}

/// <summary>SoundSceneClass 009F93F0 (0x218 bytes, vtable 00B15A40) on the retail heap: the sounds that are in the world, the listener and, for a while, a second
/// one. Each frame the sounds that one of them can hear are looked for; the others lose their voice and go on by the clock.
/// <para>Not ported: what is there for logical sounds and logical listeners, which nothing makes (see <see cref="EnbListener3D"/>): the lists +0x54, +0x6C and +0x84, the
/// culling systems +0x9C and +0x104, and the slots +8 (009F9870, which has nothing to collect), +0x40 .. +0x4C and +0x58. What saves and loads (+0x5C, +0x60) has no
/// caller, and with it nothing that writes +0x214.</para></summary>
public unsafe struct EnbSoundSceneClass
{
    /// <summary>+0x00.</summary>
    public EnbSoundSceneVt* Vt;
    /// <summary>+0x04: made and counted by the scene.</summary>
    public EnbAudibleSound* Listener;
    /// <summary>+0x08: counted.</summary>
    public EnbAudibleSound* SecondListener;
    /// <summary>+0x0C: the sounds that were heard in the last frame; not counted.</summary>
    public EnbHeapMultiList Audible;
    /// <summary>+0x24: those that move; each is counted by its wrapper.</summary>
    public EnbHeapMultiList Moving;
    /// <summary>+0x3C: the static ones; the same.</summary>
    public EnbHeapMultiList Static;
    /// <summary>+0x16C and +0x1D4.</summary>
    public EnbManagedPointer Culling;
    /// <summary>+0x1FC.</summary>
    public Vector3 Least;
    /// <summary>+0x208.</summary>
    public Vector3 Greatest;
    /// <summary>+0x214: a sound that enters is not looked at, so not heard before the next frame. False.</summary>
    public bool IsBatchMode;

    // The largest sound of a cell of the grid.
    private const float LargestInTheGrid = 100f;

    /// <summary>00B15A40.</summary>
    public static readonly EnbSoundSceneVt* Table = MakeTable();

    private static EnbSoundSceneVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundSceneVt>(typeof(EnbSoundSceneClass));
        t->ScalarDeletingDestructor = &Delete;
        t->SetExtents = &SetExtentsBase;
        t->AttachListenerToObject = &AttachListenerToObjectBase;
        t->SetListenerPosition = &SetListenerPositionBase;
        t->GetListenerPosition = &GetListenerPositionBase;
        t->SetListenerTransform = &SetListenerTransformBase;
        t->GetListenerTransform = &GetListenerTransformBase;
        t->GetSecondListener = &SecondListenerOf;
        t->SetSecondListener = &SetSecondListenerBase;
        t->Flush = &FlushBase;
        t->UpdateSound = &UpdateSoundBase;
        t->AddSound = &AddSoundBase;
        t->RemoveSound = &RemoveSoundBase;
        t->AddStaticSound = &AddStaticSoundBase;
        t->RemoveStaticSound = &RemoveStaticSoundBase;
        t->OnFrameUpdate = &OnFrameUpdateBase;
        t->InitializeListener = &InitializeListenerBase;
        t->CollectAudibleSounds = &CollectAudibleSoundsBase;
        return t;
    }

    /// <summary>009F93F0.</summary>
    public static EnbSoundSceneClass* Construct(EnbSoundSceneClass* self)
    {
        self->Listener = null;
        self->SecondListener = null;
        EnbHeapMultiList.Construct(&self->Audible);
        EnbHeapMultiList.Construct(&self->Moving);
        EnbHeapMultiList.Construct(&self->Static);
        var culling = new EnbSoundSceneCulling();
        self->Culling.Construct();
        self->Culling.Set(culling);
        self->Least = new Vector3(-500f);
        self->Greatest = new Vector3(500f);
        self->IsBatchMode = false;
        self->Vt = Table;
        self->Listener = &EnbListener3D.Construct(EnbRetailHeap.AllocateMemory<EnbListener3D>())->Base.Base;
        culling.Moving.RePartition(self->Least, self->Greatest, LargestInTheGrid);
        culling.Static.Repartition();
        return self;
    }

    /// <summary>009F9670. A sound that is still in it stays as it is, as in retail: the engine empties it first (009F2940).</summary>
    private static void Destruct(EnbSoundSceneClass* self)
    {
        if (self->Listener != null) EnbSoundSceneObj.ReleaseRef(&self->Listener->Base);
        self->Listener = null;
        if (self->SecondListener != null) EnbSoundSceneObj.ReleaseRef(&self->SecondListener->Base);
        self->SecondListener = null;
        EnbSoundSceneCulling culling = CullingOf(self);
        culling.Static.Destroy();
        culling.Moving.Destroy();
        self->Culling.Clear();
        EnbHeapMultiList.Destruct(&self->Static);
        EnbHeapMultiList.Destruct(&self->Moving);
        EnbHeapMultiList.Destruct(&self->Audible);
    }

    private static void* Delete(EnbSoundSceneClass* self, byte flags)   // 009F9610
    {
        Destruct(self);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    internal static EnbSoundSceneCulling CullingOf(EnbSoundSceneClass* self) => self->Culling.Get<EnbSoundSceneCulling>()!;

    /// <summary>009F97D0.</summary>
    private static void SetExtentsBase(EnbSoundSceneClass* self, Vector3* least, Vector3* greatest)
    {
        EnbSoundSceneCulling culling = CullingOf(self);
        culling.Moving.RePartition(*least, *greatest, LargestInTheGrid);
        culling.Static.Repartition();
        self->Least = *least;
        self->Greatest = *greatest;
    }

    // ---- The listeners ----

    private static void AttachListenerToObjectBase(EnbSoundSceneClass* self, EnbRenderObjClass? obj, int bone) =>   // 009F9580
        self->Listener->Base.Vt->AttachToBone(&self->Listener->Base, obj, bone);
    private static void SetListenerPositionBase(EnbSoundSceneClass* self, Vector3* position) =>                     // 009F95A0
        self->Listener->Base.Vt->SetPosition(&self->Listener->Base, position);
    private static void GetListenerPositionBase(EnbSoundSceneClass* self, Vector3* result) =>                       // 009F95B0
        self->Listener->Base.Vt->GetPosition(&self->Listener->Base, result);
    private static void SetListenerTransformBase(EnbSoundSceneClass* self, EnbMatrix3D* transform) =>               // 009F95D0
        self->Listener->Base.Vt->SetTransform(&self->Listener->Base, transform);
    private static void GetListenerTransformBase(EnbSoundSceneClass* self, EnbMatrix3D* result) =>                  // 009F95E0
        self->Listener->Base.Vt->GetTransform(&self->Listener->Base, result);
    private static EnbAudibleSound* SecondListenerOf(EnbSoundSceneClass* self) => self->SecondListener;             // 009F9600

    /// <summary>009FB4E0.</summary>
    private static void SetSecondListenerBase(EnbSoundSceneClass* self, EnbAudibleSound* listener)
    {
        if (self->SecondListener != null)
        {
            var old = (EnbListener3D*)self->SecondListener;
            old->Vt->OnLeaveScene(old);
        }
        if (listener != null)
        {
            ((EnbListener3D*)listener)->Vt->OnEnterScene((EnbListener3D*)listener);
            EnbSoundSceneObj.AddRef(&listener->Base);
        }
        if (self->SecondListener != null) EnbSoundSceneObj.ReleaseRef(&self->SecondListener->Base);
        self->SecondListener = listener;
    }

    /// <summary>009FAE20.</summary>
    private static void InitializeListenerBase(EnbSoundSceneClass* self)
    {
        self->Listener->Vt->FreeMilesHandle(self->Listener);
        self->Listener->Vt->AllocateMilesHandle(self->Listener);
    }

    // ---- In and out ----

    /// <summary>009FAE00.</summary>
    private static void UpdateSoundBase(EnbSoundSceneClass* self, EnbSoundCullObj? wrapper) => wrapper?.SetCullBox(wrapper.GetBox());

    /// <summary>009FA2E0: one that can be heard where it is starts at once, whether that was asked or not.</summary>
    private static void AddSoundBase(EnbSoundSceneClass* self, EnbAudibleSound* sound, bool start)
    {
        if (sound == null || sound->Base.Vt->IsInScene(&sound->Base)) return;
        var wrapper = new EnbSoundCullObj(sound);
        sound->Base.Vt->SetCullingWrapper(&sound->Base, wrapper);
        CullingOf(self).Moving.AddObject(wrapper);
        EnbHeapMultiList.AddHead(&self->Moving, &sound->Base.Listed, true);
        Enter(self, sound, wrapper, start);
    }

    /// <summary>009FA840: the same, but that it asks for the wrapper; a 2D sound knows its scene already.</summary>
    private static void AddStaticSoundBase(EnbSoundSceneClass* self, EnbAudibleSound* sound, bool start)
    {
        if (sound == null || sound->Base.Vt->GetCullingWrapper(&sound->Base) != null) return;
        var wrapper = new EnbSoundCullObj(sound);
        sound->Base.Vt->SetCullingWrapper(&sound->Base, wrapper);
        CullingOf(self).Static.AddObject(wrapper);
        EnbHeapMultiList.AddHead(&self->Static, &sound->Base.Listed, true);
        Enter(self, sound, wrapper, start);
    }

    // 009FA3B1 .. 009FA470 and 009FA911 .. 009FA9D7. Only the first listener is asked.
    private static void Enter(EnbSoundSceneClass* self, EnbAudibleSound* sound, EnbSoundCullObj wrapper, bool start)
    {
        self->Vt->UpdateSound(self, wrapper);
        bool culled = true;
        if (!self->IsBatchMode)
        {
            Vector3 listener, place;
            self->Listener->Base.Vt->GetPosition(&self->Listener->Base, &listener);
            sound->Base.Vt->GetPosition(&sound->Base, &place);
            float radius = sound->Base.Vt->GetDropOffRadius(&sound->Base);
            float x = listener.X - place.X, y = listener.Y - place.Y, z = listener.Z - place.Z;
            if (radius * radius > z * z + y * y + x * x)
            {
                culled = false;
                EnbHeapMultiList.AddHead(&self->Audible, &sound->Base.Listed, true);
                start = true;
                EnbMatrix3D m;
                self->Listener->Base.Vt->GetTransform(&self->Listener->Base, &m);
                sound->Base.Vt->SetListenerTransform(&sound->Base, &m);
            }
        }
        sound->Base.Vt->CullSound(&sound->Base, culled);
        if (start) sound->Vt->Play(sound, true);
    }

    /// <summary>009FA760.</summary>
    private static void RemoveSoundBase(EnbSoundSceneClass* self, EnbAudibleSound* sound, bool stop) => Leave(self, sound, stop, false);

    /// <summary>009FA9F0.</summary>
    private static void RemoveStaticSoundBase(EnbSoundSceneClass* self, EnbAudibleSound* sound, bool stop) => Leave(self, sound, stop, true);

    // The wrapper's reference to the sound goes 2000 ms later, on the thread of the delayed release: who calls this may still work with a sound that nobody else holds.
    // In retail the wrapper goes then (009FA4B0) and takes it along.
    private static void Leave(EnbSoundSceneClass* self, EnbAudibleSound* sound, bool stop, bool isStatic)
    {
        if (sound == null) return;
        EnbHeapMultiList.Remove(&self->Audible, &sound->Base.Listed);
        EnbSoundCullObj? wrapper = sound->Base.Vt->GetCullingWrapper(&sound->Base);
        EnbHeapMultiList* list = isStatic ? &self->Static : &self->Moving;
        if (wrapper == null || !EnbHeapMultiList.Contains(list, &sound->Base.Listed)) return;
        if (stop) sound->Vt->Stop(sound, true);
        sound->Base.Vt->SetCullingWrapper(&sound->Base, null);
        if (isStatic) CullingOf(self).Static.RemoveObject(wrapper);
        else CullingOf(self).Moving.RemoveObject(wrapper);
        EnbHeapMultiList.Remove(list, &sound->Base.Listed);
        wrapper.Sound = null;
        EnbSoundDelayedRelease.Release(&sound->Base.Counted, 2000);
    }

    /// <summary>009FB110: the static ones first, each list from its end; they are counted while that goes on. A sound keeps the scene it had.</summary>
    private static void FlushBase(EnbSoundSceneClass* self)
    {
        EnbHeapMultiList still, moving;
        CopyCounted(&still, &self->Static);
        CopyCounted(&moving, &self->Moving);
        for (EnbHeapMultiListNode* n = still.Sentinel.Next; n != &still.Sentinel; n = n->Next) self->Vt->RemoveStaticSound(self, (EnbAudibleSound*)n->Object, true);
        for (EnbHeapMultiListNode* n = moving.Sentinel.Next; n != &moving.Sentinel; n = n->Next) self->Vt->RemoveSound(self, (EnbAudibleSound*)n->Object, true);
        ReleaseAll(&moving);
        ReleaseAll(&still);
    }

    private static void CopyCounted(EnbHeapMultiList* to, EnbHeapMultiList* from)
    {
        EnbHeapMultiList.Construct(to);
        for (EnbHeapMultiListNode* n = from->Sentinel.Next; n != &from->Sentinel; n = n->Next)
            if (EnbHeapMultiList.AddHead(to, n->Object, true)) EnbSoundSceneObj.AddRef((EnbSoundSceneObj*)n->Object);
    }

    private static void ReleaseAll(EnbHeapMultiList* list)
    {
        while (EnbHeapMultiList.PopFirst(list) is var item && item != null) EnbSoundSceneObj.ReleaseRef((EnbSoundSceneObj*)item);
    }

    // ---- The frame ----

    /// <summary>009F9B10(listener, list): the sounds whose radius reaches the listener, each with the square of its distance; the runtime priority of each is
    /// 1 at the listener and 0 at its radius.</summary>
    private static void CollectAudibleSoundsBase(EnbSoundSceneClass* self, EnbAudibleSound* listener, EnbHeapMultiList* found)
    {
        Vector3 position;
        listener->Base.Vt->GetPosition(&listener->Base, &position);
        EnbSoundSceneCulling culling = CullingOf(self);
        culling.Moving.ResetCollection();
        culling.Moving.CollectObjects(position);
        culling.Static.ResetCollection();
        culling.Static.CollectObjects(position);
        AddReached(culling.Moving, position, found);
        AddReached(culling.Static, position, found);
    }

    // 009F9B73 .. 009F9D4D and 009F9D4D .. 009F9F26.
    private static void AddReached(EnbCullSystemClass system, Vector3 listener, EnbHeapMultiList* found)
    {
        for (EnbCullableClass? obj = system.GetFirstCollectedObject(); obj != null; obj = EnbCullSystemClass.GetNextCollectedObject(obj))
        {
            EnbAudibleSound* sound = ((EnbSoundCullObj)obj).Sound;
            Vector3 place;
            sound->Base.Vt->GetPosition(&sound->Base, &place);
            float radius = sound->Base.Vt->GetDropOffRadius(&sound->Base);
            float x = place.X - listener.X, y = place.Y - listener.Y, z = place.Z - listener.Z;
            float square = z * z + y * y + x * x;
            if (square > radius * radius) continue;
            EnbHeapMultiList.AddHead(found, &EnbAudibleInfo.New(sound, square)->Listed, true);
            float distance = EnbSound3D.EstimateLength(x, y, z);
            sound->Vt->SetRuntimePriority(sound, distance > 0f ? 1f - distance / radius : 1f);
        }
    }

    /// <summary>009F9F90(milliseconds): what the listeners reach is no longer culled and learns where its listener is (the nearer one, if both reach it); what
    /// was heard and is out of reach now is culled.</summary>
    private static void OnFrameUpdateBase(EnbSoundSceneClass* self, uint milliseconds)
    {
        EnbHeapMultiList second, first, heard;
        EnbHeapMultiList.Construct(&second);
        EnbHeapMultiList.Construct(&first);
        if (self->SecondListener != null)
        {
            self->SecondListener->Base.Vt->OnFrameUpdate(&self->SecondListener->Base, milliseconds);
            self->Vt->CollectAudibleSounds(self, self->SecondListener, &second);
        }
        self->Listener->Base.Vt->OnFrameUpdate(&self->Listener->Base, milliseconds);
        self->Vt->CollectAudibleSounds(self, self->Listener, &first);
        EnbHeapMultiList.Construct(&heard);

        for (EnbHeapMultiListNode* n = second.Sentinel.Next; n != &second.Sentinel;)
        {
            var ofSecond = (EnbAudibleInfo*)n->Object;
            n = n->Next;
            for (EnbHeapMultiListNode* m = first.Sentinel.Next; m != &first.Sentinel; m = m->Next)
            {
                var ofFirst = (EnbAudibleInfo*)m->Object;
                if (ofSecond->Sound != ofFirst->Sound) continue;
                EnbAudibleInfo.Delete(!(ofSecond->SquareDistance >= ofFirst->SquareDistance) ? ofFirst : ofSecond);
                break;
            }
        }
        Hear(&heard, &first, self->Listener);
        Hear(&heard, &second, self->SecondListener);

        for (EnbHeapMultiListNode* n = self->Audible.Sentinel.Next; n != &self->Audible.Sentinel; n = n->Next)
        {
            var sound = (EnbAudibleSound*)n->Object;
            if (EnbHeapMultiList.Contains(&heard, &sound->Base.Listed))
            {
                sound->Base.Vt->CullSound(&sound->Base, false);
                EnbHeapMultiList.Remove(&heard, &sound->Base.Listed);
                continue;
            }
            // Retail goes to the next node, removes this one, and is at the one before.
            n = n->Next;
            EnbHeapMultiList.Remove(&self->Audible, &sound->Base.Listed);
            n = n->Prev;
            sound->Base.Vt->CullSound(&sound->Base, true);
            sound->Vt->SetRuntimePriority(sound, 0f);
        }
        for (EnbHeapMultiListNode* n = heard.Sentinel.Next; n != &heard.Sentinel; n = n->Next)
        {
            var sound = (EnbAudibleSound*)n->Object;
            sound->Base.Vt->CullSound(&sound->Base, false);
            if (sound->Base.Vt->IsInScene(&sound->Base)) EnbHeapMultiList.AddHead(&self->Audible, &sound->Base.Listed, true);
        }
        EnbHeapMultiList.Destruct(&heard);
        EnbHeapMultiList.Destruct(&first);
        EnbHeapMultiList.Destruct(&second);
    }

    // 009FA0BC .. 009FA124 and 009FA128 .. 009FA190. The next in the list is always the first: each goes out of it.
    private static void Hear(EnbHeapMultiList* heard, EnbHeapMultiList* found, EnbAudibleSound* listener)
    {
        while (found->Sentinel.Next != &found->Sentinel)
        {
            var info = (EnbAudibleInfo*)found->Sentinel.Next->Object;
            EnbAudibleSound* sound = info->Sound;
            EnbHeapMultiList.AddHead(heard, &sound->Base.Listed, true);
            EnbMatrix3D m;
            listener->Base.Vt->GetTransform(&listener->Base, &m);
            sound->Base.Vt->SetListenerTransform(&sound->Base, &m);
            EnbAudibleInfo.Delete(info);
        }
    }
}
