using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>SoundSceneObjClass 00A00290 and the multi-list for objects on the retail heap. Expected values by hand from the client's code.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSoundSceneObjTests
{
    // The smallest class over it: it only has the transform slot.
    private static readonly EnbSoundSceneObjVt* s_table = MakeTable();
    private static EnbMatrix3D s_transform;
    private static int s_transforms;

    private static EnbSoundSceneObjVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundSceneObjVt>(typeof(EnbSoundSceneObjTests));
        EnbSoundSceneObj.FillBase(t);
        t->SetTransform = &Moved;
        return t;
    }

    private static void Moved(EnbSoundSceneObj* self, EnbMatrix3D* transform)
    {
        s_transform = *transform;
        s_transforms++;
    }

    private static EnbSoundSceneObj* New()
    {
        EnbSoundSceneObj* o = EnbRetailHeap.AllocateMemory<EnbSoundSceneObj>();
        new Span<byte>(o, sizeof(EnbSoundSceneObj)).Fill(0xCD);
        EnbSoundSceneObj.Construct(o, s_table);
        return o;
    }

    private sealed class Model(int classId) : EnbRenderObjClass
    {
        public int Validated, Destructed;
        public EnbMatrix3D Bone;
        public Action? OnDestruct;
        public override int GetClassId() => classId;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetBoneIndex(ReadOnlySpan<char> name) => name is "gun" ? 3 : 0;
        public override EnbMatrix3D GetBoneTransform(int index) => index == 3 ? Bone : default;
        public override void ValidateTransform() => Validated++;
        protected override void Destruct() { Destructed++; OnDestruct?.Invoke(); base.Destruct(); }
    }

    private static uint Id(EnbSoundSceneObj* o) => o->Vt->GetId(o);

    [Fact]
    public void ANewObjectHasACountOfOneAndTheNextId()
    {
        EnbSoundSceneObj* a = New(), b = New();
        Assert.Equal((1, Id(a) + 1), (a->Counted.RefCount, Id(b)));
        Assert.True(Id(a) >= 1000000000);
        Assert.True(a->Vt->GetUserData(a) == null && a->Vt->GetAttachedObject(a) == null && a->Vt->GetCullingWrapper(a) == null && a->Observer == null && a->Listed.Head == null);
        Assert.False(a->Vt->IsInScene(a));
        Assert.True(a->Vt->AsSound3D(a) == null && a->Vt->AsAudibleSound(a) == null);
        a->Scene = (EnbSoundSceneClass*)b;
        Assert.True(a->Vt->IsInScene(a));
        var wrapper = (EnbSoundCullObj)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbSoundCullObj));
        a->Vt->SetCullingWrapper(a, wrapper);
        Assert.Same(wrapper, a->Vt->GetCullingWrapper(a));
        a->Vt->SetCullingWrapper(a, null);
        Assert.Null(a->Vt->GetCullingWrapper(a));
        EnbSoundSceneObj.ReleaseRef(a);
        EnbSoundSceneObj.ReleaseRef(b);
    }

    [Fact]
    public void TheTableIsInOrderOfTheIdsAndTakesEachOnce()
    {
        EnbSoundSceneObj.InTable(1, out int before);
        const int n = 25;   // the vector grows by 10
        var objects = new nint[n];
        for (int i = 0; i < n; i++) objects[i] = (nint)New();
        var ids = new uint[n];
        for (int i = 0; i < n; i++)
        {
            var o = (EnbSoundSceneObj*)objects[i];
            ids[i] = (uint)(i * 7 % n * 10 + 100);   // a mixed order
            o->Vt->SetId(o, ids[i]);
        }
        for (int i = 0; i < n; i++) Assert.Equal(objects[i], (nint)EnbSoundSceneObj.InTable(ids[i], out _));
        Assert.True(EnbSoundSceneObj.InTable(105, out int count) == null);
        Assert.Equal(before + n, count);

        // An id that is there already: the second object stays out, and when it goes, it takes the first one along.
        EnbSoundSceneObj* twin = New();
        twin->Vt->SetId(twin, 100);
        nint first = (nint)EnbSoundSceneObj.InTable(100, out count);
        Assert.Equal((objects[0], before + n), (first, count));
        EnbSoundSceneObj.ReleaseRef(twin);
        Assert.True(EnbSoundSceneObj.InTable(100, out count) == null);
        Assert.Equal(before + n - 1, count);

        for (int i = 0; i < n; i++) EnbSoundSceneObj.ReleaseRef((EnbSoundSceneObj*)objects[i]);
        EnbSoundSceneObj.InTable(1, out count);
        Assert.Equal(before, count);
    }

    [Fact]
    public void ObjectsWithTheIdZeroAreAllInFront()
    {
        EnbSoundSceneObj.InTable(1, out int before);
        EnbSoundSceneObj* a = New(), b = New();
        a->Vt->SetId(a, 0);
        b->Vt->SetId(b, 0);
        EnbSoundSceneObj.InTable(1, out int count);
        Assert.Equal(before + 2, count);
        EnbSoundSceneObj.ReleaseRef(a);   // its own entry goes, whichever the search finds first
        Assert.True(EnbSoundSceneObj.InTable(0, out _) == b);
        EnbSoundSceneObj.ReleaseRef(b);
        EnbSoundSceneObj.InTable(1, out count);
        Assert.Equal(before, count);
    }

    [Fact]
    public void TheUsersNumberIsSlot50AndHisObjectSlot54()
    {
        EnbSoundSceneObj* o = New();
        var data = new Model(1);
        o->Vt->SetUserData(o, data, 77);
        nint* slots = (nint*)o->Vt;
        Assert.Equal(77u, ((delegate*<EnbSoundSceneObj*, uint>)slots[0x50 / 4])(o));
        Assert.Same(data, ((delegate*<EnbSoundSceneObj*, IEnbRefCounted?>)slots[0x54 / 4])(o));
        Assert.Equal(34 * 8, sizeof(EnbSoundSceneObjVt));
        EnbSoundSceneObj.ReleaseRef(o);
        EnbSoundSceneObj.ReleaseObjects();
        data.ReleaseRef();
    }

    // ---- The observer ----

    private static readonly List<string> s_told = [];
    private static void Started(EnbSoundObserver* self, EnbSoundSceneObj* sound) => s_told.Add("started " + (sound->Observer == self));
    private static void Ended(EnbSoundObserver* self, EnbSoundSceneObj* sound) => s_told.Add("ended " + (sound->Observer == self));
    private static void Heard(EnbSoundObserver* self, nint a, nint b) => s_told.Add($"heard {a} {b}");

    private static EnbSoundObserver* NewObserver()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundObserverVt>(typeof(EnbSoundSceneObjTests));
        t->OnSoundStarted = &Started;
        t->OnSoundEnded = &Ended;
        t->OnLogicalHeard = &Heard;
        EnbSoundObserver* o = EnbRetailHeap.AllocateMemory<EnbSoundObserver>();
        o->Vt = t;
        o->Sounds.Construct();
        return o;
    }

    [Fact]
    public void TheObserverIsToldOfTheEventsItAskedFor()
    {
        s_told.Clear();
        EnbSoundObserver* first = NewObserver(), second = NewObserver();
        EnbSoundSceneObj* s = New();
        s->Vt->OnEvent(s, 1, 0, 0);   // nobody
        s->Vt->RegisterObserver(s, 1 | 4, first);
        s->Vt->RegisterObserver(s, 1 | 4, first);
        EnbSoundObserver.Add(first, s);   // each once
        Assert.Equal((1, (nint)s), (first->Sounds.ActiveCount, first->Sounds.Vector[0]));
        s->Vt->OnEvent(s, 1, 5, 6);
        s->Vt->OnEvent(s, 2, 5, 6);   // not asked for
        s->Vt->OnEvent(s, 4, 5, 6);
        s->Vt->OnEvent(s, 5, 5, 6);   // two at once are none
        Assert.Equal(["started True", "heard 5 6"], s_told);
        s->Vt->RegisterObserver(s, 2, second);
        Assert.Equal((0, 1), (first->Sounds.ActiveCount, second->Sounds.ActiveCount));
        s->Vt->OnEvent(s, 2, 0, 0);
        Assert.Equal("ended True", s_told[^1]);

        EnbSoundSceneObj* t = New();
        t->Vt->RegisterObserver(t, 1, second);
        EnbSoundSceneObj.ReleaseRef(s);   // it goes out of the observer's list, the other moves up
        Assert.Equal((1, (nint)t), (second->Sounds.ActiveCount, second->Sounds.Vector[0]));
        t->Vt->RemoveObserver(t);
        Assert.True(t->Observer == null && t->ObservedEvents == 0);
        Assert.Equal(1, second->Sounds.ActiveCount);
        EnbSoundSceneObj.ReleaseRef(t);
        first->Sounds.Destruct();
        second->Sounds.Destruct();
        EnbRetailHeap.FreeMemory(first);
        EnbRetailHeap.FreeMemory(second);
    }

    // ---- What it is attached to ----

    [Fact]
    public void ItTakesTheTransformOfTheObjectOrOfTheBone()
    {
        var model = new Model(0) { Transform = Numbers(1), Bone = Numbers(100) };
        EnbSoundSceneObj* s = New();
        s_transforms = 0;
        Assert.True(s->Vt->OnFrameUpdate(s, 16));   // attached to nothing
        Assert.Equal(0, s_transforms);
        s->Vt->AttachToBoneName(s, model, "gun");
        Assert.Equal((0, 3, 2), (s_transforms, s->Vt->GetAttachedBone(s), model.RefCount));
        Assert.Same(model, s->Vt->GetAttachedObject(s));
        Assert.True(s->Vt->OnFrameUpdate(s, 16));
        Assert.Equal((1, Numbers(100), 0), (s_transforms, s_transform, model.Validated));
        s->Vt->AttachToBone(s, model, 3);   // the same: nothing
        Assert.Equal(1, s_transforms);
        s->Vt->AttachToBone(s, model, -1);   // at once
        Assert.Equal((2, Numbers(1), 1, 2), (s_transforms, s_transform, model.Validated, model.RefCount));
        s->Vt->AttachToBoneName(s, model, null);
        Assert.Equal(-1, s->Vt->GetAttachedBone(s));
        s->Vt->AttachToBoneName(s, null, "gun");
        Assert.Equal((-1, 1, true), (s->Vt->GetAttachedBone(s), model.RefCount, s->Vt->GetAttachedObject(s) == null));
        EnbSoundSceneObj.ReleaseRef(s);
    }

    [Fact]
    public void ACameraIsTurned()
    {
        // m * ((0,-1,0), (0,0,1), (-1,0,0)): the columns are -third, -first, second; the place stays.
        var camera = new Model(8) { Transform = Numbers(1) };
        EnbSoundSceneObj* s = New();
        s->Vt->AttachToBone(s, camera, -1);
        Assert.Equal(new EnbMatrix3D { M11 = -3, M12 = -1, M13 = 2, M14 = 4, M21 = -7, M22 = -5, M23 = 6, M24 = 8, M31 = -11, M32 = -9, M33 = 10, M34 = 12 }, s_transform);
        EnbSoundSceneObj.ReleaseRef(s);
        EnbSoundSceneObj.ReleaseObjects();
    }

    private static EnbMatrix3D Numbers(float from) => new()
    {
        M11 = from, M12 = from + 1, M13 = from + 2, M14 = from + 3, M21 = from + 4, M22 = from + 5, M23 = from + 6, M24 = from + 7,
        M31 = from + 8, M32 = from + 9, M33 = from + 10, M34 = from + 11,
    };

    [Fact]
    public void WhatADestructedSoundHeldIsReleasedLater()
    {
        EnbSoundSceneObj.ReleaseObjects();
        int live = EnbManagedHandles.Live;
        Model model = new(0), data = new(0), late = new(0);
        EnbSoundSceneObj* s = New(), other = New();
        s->Vt->SetUserData(s, data, 77);
        Assert.Equal((2, 77u, true), (data.RefCount, s->Vt->GetUserNumber(s), ReferenceEquals(data, s->Vt->GetUserData(s))));
        s->Vt->AttachToBone(s, model, 0);
        other->Vt->SetUserData(other, late, 0);
        late.ReleaseRef();
        data.ReleaseRef();
        model.ReleaseRef();
        EnbSoundSceneObj.ReleaseRef(s);
        Assert.Equal((1, 1, 0, 0), (model.RefCount, data.RefCount, model.Destructed, data.Destructed));
        // The owner's object goes first; its destructor lets another sound go, and what that one held goes in the same round.
        data.OnDestruct = () => { Assert.Equal(0, model.Destructed); EnbSoundSceneObj.ReleaseRef(other); };
        EnbSoundSceneObj.ReleaseObjects();
        Assert.Equal((1, 1, 1, live), (model.Destructed, data.Destructed, late.Destructed, EnbManagedHandles.Live));
        EnbSoundSceneObj.ReleaseObjects();
        Assert.Equal(1, data.Destructed);
    }

    [Fact]
    public void TheUserDataMayBeSetToItself()
    {
        var data = new Model(0);
        EnbSoundSceneObj* s = New();
        s->Vt->SetUserData(s, data, 1);
        data.ReleaseRef();
        s->Vt->SetUserData(s, data, 2);
        Assert.Equal((1, 0, 2u), (data.RefCount, data.Destructed, s->Vt->GetUserNumber(s)));
        s->Vt->SetUserData(s, null, 3);
        Assert.Equal(1, data.Destructed);
        EnbSoundSceneObj.ReleaseRef(s);
    }

    private static void Round(Model model)
    {
        EnbSoundSceneObj* s = New();
        s->Vt->AttachToBoneName(s, model, "gun");
        s->Vt->OnFrameUpdate(s, 16);
        s->Vt->AttachToBone(s, model, -1);
        s->Vt->SetUserData(s, model, 1);
        EnbSoundSceneObj.ReleaseRef(s);
        EnbSoundSceneObj.ReleaseObjects();
    }

    [Fact]
    public void ASoundThatComesFollowsAndGoesTakesNothingFromTheGcHeap()
    {
        var model = new Model(8);
        Round(model);
        int live = EnbManagedHandles.Live;
        EnbAllocations.None(1000, () => Round(model));
        Assert.Equal((1, live), (model.RefCount, EnbManagedHandles.Live));
    }

    // ---- The multi-list ----

    private static string Order(EnbHeapMultiList* list, params nint[] objects)
    {
        string forth = "", back = "";
        for (EnbHeapMultiListNode* n = list->Sentinel.Next; n != &list->Sentinel; n = n->Next) forth += (char)('a' + Array.IndexOf(objects, (nint)n->Object));
        for (EnbHeapMultiListNode* n = list->Sentinel.Prev; n != &list->Sentinel; n = n->Prev) back = (char)('a' + Array.IndexOf(objects, (nint)n->Object)) + back;
        Assert.Equal(forth, back);
        return forth;
    }

    private static EnbHeapMultiList* NewList()
    {
        EnbHeapMultiList* list = EnbRetailHeap.AllocateMemory<EnbHeapMultiList>();
        EnbHeapMultiList.Construct(list);
        return list;
    }

    [Fact]
    public void AListKeepsTheOrderOfHeadTailAndAfter()
    {
        EnbSoundSceneObj* a = New(), b = New(), c = New(), d = New();
        nint[] all = [(nint)a, (nint)b, (nint)c, (nint)d];
        EnbHeapMultiList* one = NewList(), two = NewList();
        Assert.True(EnbHeapMultiList.PopFirst(one) == null);
        Assert.True(EnbHeapMultiList.AddTail(one, &a->Listed, true));
        Assert.True(EnbHeapMultiList.AddTail(one, &b->Listed, true));
        Assert.True(EnbHeapMultiList.AddHead(one, &c->Listed, true));
        Assert.Equal("cab", Order(one, all));
        Assert.True(EnbHeapMultiList.AddAfter(one, &d->Listed, &a->Listed, true));
        Assert.Equal("cadb", Order(one, all));
        Assert.False(EnbHeapMultiList.AddHead(one, &a->Listed, true));
        Assert.False(EnbHeapMultiList.AddTail(one, &a->Listed, true));
        Assert.False(EnbHeapMultiList.AddAfter(one, &a->Listed, &b->Listed, true));
        Assert.True(EnbHeapMultiList.AddTail(one, &a->Listed, false));   // twice when that is asked for
        Assert.Equal("cadba", Order(one, all));

        Assert.True(EnbHeapMultiList.AddHead(two, &a->Listed, true));
        Assert.True(EnbHeapMultiList.AddHead(two, &d->Listed, true));
        Assert.False(EnbHeapMultiList.Contains(two, &b->Listed));
        Assert.False(EnbHeapMultiList.Remove(two, &b->Listed));
        Assert.True(EnbHeapMultiList.Remove(one, &a->Listed));   // the first of its chain with this list: the one added last
        Assert.Equal(("cadb", "da"), (Order(one, all), Order(two, all)));
        Assert.True(EnbHeapMultiList.PopFirst(one) == &c->Listed && c->Listed.Head == null);

        EnbHeapMultiListNodePoolCount(out int free);
        EnbSoundSceneObj.ReleaseRef(a);   // out of both lists
        Assert.Equal(("db", "d"), (Order(one, all), Order(two, all)));
        EnbHeapMultiListNodePoolCount(out int after);
        Assert.Equal(free + 2, after);
        EnbHeapMultiList.Destruct(one);
        EnbHeapMultiList.Destruct(two);
        Assert.True(b->Listed.Head == null && d->Listed.Head == null);
        EnbSoundSceneObj.ReleaseRef(b);
        EnbSoundSceneObj.ReleaseRef(c);
        EnbSoundSceneObj.ReleaseRef(d);
        EnbRetailHeap.FreeMemory(one);
        EnbRetailHeap.FreeMemory(two);
    }

    private static void EnbHeapMultiListNodePoolCount(out int free) => free = EnbHeapMultiListNodePool.FreeCount;

    [Fact]
    public void ThePoolGrowsByBlocksOf256()
    {
        EnbSoundSceneObj* a = New();
        EnbHeapMultiList* list = NewList();
        int total = EnbHeapMultiListNodePool.TotalCount, free = EnbHeapMultiListNodePool.FreeCount; // the rest belongs to somebody before this test
        for (int i = 0; i < free + 1; i++) EnbHeapMultiList.AddTail(list, &a->Listed, false);
        Assert.Equal((total + 256, 255), (EnbHeapMultiListNodePool.TotalCount, EnbHeapMultiListNodePool.FreeCount));
        for (int i = 0; i < 255; i++) EnbHeapMultiList.AddTail(list, &a->Listed, false);
        Assert.Equal((total + 256, 0), (EnbHeapMultiListNodePool.TotalCount, EnbHeapMultiListNodePool.FreeCount));
        EnbSoundSceneObj.ReleaseRef(a);
        Assert.Equal(free + 256, EnbHeapMultiListNodePool.FreeCount);
        Assert.True(list->Sentinel.Next == &list->Sentinel);
        EnbRetailHeap.FreeMemory(list);
    }
}
