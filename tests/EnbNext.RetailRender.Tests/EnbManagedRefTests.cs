using System.Runtime.CompilerServices;
using EnbNext.RetailMath;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>A counted retail pointer from an object on the retail heap to an object of a managed class. The count is the one of <see
/// cref="EnbRefCountClass"/>. Runs alone: the handles are counted for the whole process.</summary>
[Collection(LoadSensitiveCollection.Name)]
public unsafe class EnbManagedRefTests
{
    private sealed class Counted : EnbRefCountClass
    {
        public Action? OnDestruct;
        protected override void Destruct() => OnDestruct?.Invoke();
    }

    private struct Owner
    {
        public EnbManagedRef Object;
        public EnbManagedRef Other;
        public EnbManagedPointer Plain;
    }

    private static Owner* NewOwner()
    {
        Owner* o = EnbRetailHeap.AllocateMemory<Owner>();
        new Span<byte>(o, sizeof(Owner)).Fill(0xCD);    // a block of the heap holds what its last user left
        return o;
    }

    [Fact]
    public void AReferenceIsOnePointerLong()
    {
        Assert.Equal((sizeof(nint), sizeof(nint)), (sizeof(EnbManagedRef), sizeof(EnbManagedPointer)));
    }

    [Fact]
    public void TakeCountsAndReleaseGivesTheCountAndTheHandleBack()
    {
        int live = EnbManagedHandles.Live;
        var a = new Counted();
        Owner* o = NewOwner();
        o->Object.Take(a);
        Assert.Equal((2, live + 1), (a.RefCount, EnbManagedHandles.Live));
        Assert.Same(a, o->Object.Get<Counted>());
        o->Object.Release();
        Assert.Equal((1, live, true), (a.RefCount, EnbManagedHandles.Live, o->Object.IsNull));
        Assert.Null(o->Object.Get<Counted>());
        o->Object.Release();    // null: nothing
        Assert.Equal((1, live, false), (a.RefCount, EnbManagedHandles.Live, a.Freed));
        EnbRetailHeap.FreeMemory(o);
    }

    [Fact]
    public void NullTakesNothing()
    {
        int live = EnbManagedHandles.Live;
        Owner* o = NewOwner();
        o->Object.Take(null);
        o->Other.Construct();
        o->Plain.Construct();
        Assert.Equal((true, true, true, live), (o->Object.IsNull, o->Other.IsNull, o->Plain.IsNull, EnbManagedHandles.Live));
        o->Object.Set(null);
        o->Plain.Clear();
        Assert.Equal((true, true, live), (o->Object.IsNull, o->Plain.IsNull, EnbManagedHandles.Live));
        EnbRetailHeap.FreeMemory(o);
    }

    [Fact]
    public void TheLastReleaseDestructsWhileTheFieldStillNamesTheObject()
    {
        int live = EnbManagedHandles.Live;
        var a = new Counted();
        Owner* o = NewOwner();
        o->Object.TakeOver(a);
        Assert.Equal(1, a.RefCount);
        bool seen = false;
        a.OnDestruct = () => seen = ReferenceEquals(o->Object.Get<Counted>(), a) && a.RefCount == 0;
        o->Object.Release();
        Assert.Equal((true, true, true, live), (seen, a.Freed, o->Object.IsNull, EnbManagedHandles.Live));
        EnbRetailHeap.FreeMemory(o);
    }

    [Fact]
    public void SetCountsTheNewOneBeforeItReleasesTheOld()
    {
        int live = EnbManagedHandles.Live;
        Counted a = new(), b = new();
        Owner* o = NewOwner();
        o->Object.TakeOver(a);
        o->Object.Set(a);    // the only owner sets the same object again: it must live on
        Assert.Equal((1, false, live + 1), (a.RefCount, a.Freed, EnbManagedHandles.Live));
        int countOfNew = 0;
        Counted? named = null;
        a.OnDestruct = () => (countOfNew, named) = (b.RefCount, o->Object.Get<Counted>());
        o->Object.Set(b);
        Assert.Same(a, named);    // the field names the old one until it is written
        Assert.Equal((true, 2, 2, live + 1), (a.Freed, countOfNew, b.RefCount, EnbManagedHandles.Live));
        Assert.Same(b, o->Object.Get<Counted>());
        o->Object.Set(null);
        Assert.Equal((1, true, live), (b.RefCount, o->Object.IsNull, EnbManagedHandles.Live));
        EnbRetailHeap.FreeMemory(o);
    }

    // Retail: the count goes to 0, the destructor lets the same field go (count -1, field 0), then the field is written once more.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADestructorThatLetsTheSameFieldGoFreesItsHandleOnce(bool set)
    {
        int live = EnbManagedHandles.Live;
        Counted a = new(), b = new();
        Owner* o = NewOwner();
        o->Object.TakeOver(a);
        a.OnDestruct = () => o->Object.Release();
        if (set) o->Object.Set(b);
        else o->Object.Release();
        Assert.Equal((-1, set ? live + 1 : live, !set), (a.RefCount, EnbManagedHandles.Live, o->Object.IsNull));
        Assert.Same(set ? b : null, o->Object.Get<Counted>());
        o->Object.Release();
        Assert.Equal((1, live), (b.RefCount, EnbManagedHandles.Live));

        // A handle freed twice would now be given to two fields.
        var references = new EnbManagedRef[1000];
        var objects = new Counted[1000];
        for (int i = 0; i < 1000; i++) references[i].Take(objects[i] = new Counted());
        for (int i = 0; i < 1000; i++) Assert.Same(objects[i], references[i].Get<Counted>());
        for (int i = 0; i < 1000; i++) references[i].Release();
        Assert.Equal(live, EnbManagedHandles.Live);
        EnbRetailHeap.FreeMemory(o);
    }

    [Fact]
    public void AnObjectPutIntoTheFieldByTheDestructorIsOverwritten()
    {
        int live = EnbManagedHandles.Live;
        Counted a = new(), b = new();
        Owner* o = NewOwner();
        o->Object.TakeOver(a);
        a.OnDestruct = () => { o->Object.Release(); o->Object.Take(b); };
        o->Object.Release();
        Assert.Equal((true, 2, live), (o->Object.IsNull, b.RefCount, EnbManagedHandles.Live));   // retail loses that count too
        EnbRetailHeap.FreeMemory(o);
    }

    [Fact]
    public void AHandleThatIsNotLiveIsNotFreed()
    {
        var a = new Counted();
        EnbManagedRef first = default;
        first.Take(a);
        EnbManagedRef copy = first;
        first.Release();
        Assert.ThrowsAny<Exception>(() => copy.Release());
        EnbManagedPointer plain = default;
        plain.Set(a);
        EnbManagedPointer other = plain;
        plain.Clear();
        Assert.Throws<InvalidOperationException>(() => other.Clear());
    }

    [Fact]
    public void AMoveClearsTheSourceAndCountsNothing()
    {
        int live = EnbManagedHandles.Live;
        var a = new Counted();
        Owner* o = NewOwner();
        o->Object.Take(a);
        o->Object.MoveTo(out o->Other);
        Assert.Equal((true, 2, live + 1), (o->Object.IsNull, a.RefCount, EnbManagedHandles.Live));
        Assert.Same(a, o->Other.Get<Counted>());
        o->Object.Release();
        Assert.Equal(2, a.RefCount);
        o->Other.Release();
        Assert.Equal((1, live), (a.RefCount, EnbManagedHandles.Live));
        EnbRetailHeap.FreeMemory(o);
    }

    [Fact]
    public void TheFormWithoutACountLeavesTheCount()
    {
        int live = EnbManagedHandles.Live;
        Counted a = new(), b = new();
        Owner* o = NewOwner();
        o->Plain.Construct();
        o->Plain.Set(a);
        Assert.Same(a, o->Plain.Get<Counted>());
        o->Plain.Set(b);
        Assert.Same(b, o->Plain.Get<Counted>());
        Assert.Equal((1, 1, live + 1), (a.RefCount, b.RefCount, EnbManagedHandles.Live));
        o->Plain.Clear();
        Assert.Equal((1, 1, live), (a.RefCount, b.RefCount, EnbManagedHandles.Live));
        EnbRetailHeap.FreeMemory(o);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference MakeAndHold(Owner* o)
    {
        var a = new Counted();
        o->Object.TakeOver(a);
        return new WeakReference(a);
    }

    [Fact]
    public void TheObjectLivesAsLongAsTheReferenceAndNoLonger()
    {
        Owner* o = NewOwner();
        WeakReference weak = MakeAndHold(o);
        GC.Collect();
        Assert.True(weak.IsAlive);
        o->Object.Release();
        GC.Collect();
        Assert.False(weak.IsAlive);
        EnbRetailHeap.FreeMemory(o);
    }

    private static int Rounds(Counted a, Counted b, int n)
    {
        int sum = 0;
        for (int i = 0; i < n; i++)
        {
            Owner* o = EnbRetailHeap.AllocateMemory<Owner>();
            o->Object.Take(a);
            o->Plain.Construct();
            o->Plain.Set(b);
            sum += o->Object.Get<Counted>()!.RefCount + o->Plain.Get<Counted>()!.RefCount;
            o->Object.Set(b);
            o->Object.MoveTo(out o->Other);
            o->Object.Release();
            o->Other.Release();
            o->Plain.Clear();
            EnbRetailHeap.FreeMemory(o);
        }
        return sum;
    }

    [Fact]
    public void TakeReadMoveAndReleaseAllocateNothingOnTheGcHeap()
    {
        Counted a = new(), b = new();
        int live = EnbManagedHandles.Live;
        Rounds(a, b, 3);
        long before = GC.GetAllocatedBytesForCurrentThread();
        int sum = Rounds(a, b, 5000);
        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0, after - before);
        Assert.Equal((15000, 1, 1, live), (sum, a.RefCount, b.RefCount, EnbManagedHandles.Live));
    }
}
