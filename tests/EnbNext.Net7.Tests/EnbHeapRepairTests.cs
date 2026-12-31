using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What still kept or freed blocks of the retail heap at the wrong time after 1r. (a) An RSL clone after a Stop, (b) the sizes of
/// the heap containers. What the objects of a sector leave: <see cref="EnbSectorLifeTests"/>.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbHeapRepairTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly Func<ReadOnlySpan<byte>, EnbMatrix3D, int, float, IEnbRslSound?> _savedSound = EnbRslSoundSystem.Create;

    /// <summary>An RSL state that wants a sound stops here, whatever sound system is there: these tests look at what an object leaves that was half made.</summary>
    public EnbHeapRepairTests()
        => EnbRslSoundSystem.Create = (name, _, _, _) => throw new NotSupportedException(EnbRslSoundSystem.Text(name));

    /// <summary>The statics.</summary>
    public void Dispose()
    {
        EnbRslSoundSystem.Create = _savedSound;
        EnbW3DAssetManager.Instance = _savedAssets;
    }

    private static (int Blocks, int Handles) Held() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live);

    private sealed class Proto(Func<EnbRenderObjClass> make) : EnbPrototypeClass
    {
        public override string? GetName() => "box";
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Create() => make();
        public override void Destroy() { }
    }

    private sealed class Owner(EnbRenderStateListClass definition) : IEnbRenderStateOwner
    {
        public EnbRenderStateClass? StateHead { get; set; }
        public EnbRenderStateNode ActiveTail { get; } = Empty();
        private static EnbRenderStateNode Empty()
        {
            EnbRenderStateNode head = new(), tail = new();
            (head.Next, tail.Prev) = (tail, head);
            return tail;
        }
        public EnbRenderStateListClass? Definition { get; } = definition;
    }

    /// <summary>0045EF80 hands the clone the definition's object, and 0045EDC0 or the destructor releases it. Without a count for it
    /// the definition's mesh would be gone while the definition still names it.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void A_clone_that_was_stopped_takes_no_reference_of_the_definition(bool instanceData, bool definitionFirst)
    {
        var assets = new EnbW3DAssetManager();
        EnbW3DAssetManager.Instance = assets;
        assets.AddPrototype(new Proto(() => new EnbMeshClass { Model = new EnbMeshModelClass() }));
        var before = Held();
        var definition = new EnbRenderStateListClass(
            EnbRetailIniDocument.Parse("[7\\STATE0]\nTYPE=object\nOBJECT=box\n" + (instanceData ? "RS_INSTANCE_DATA=1\n" : "")), "7", new EnbRenderStateFactory());
        var source = (EnbRenderStateObject)definition.StateHead!;
        var clone = (EnbRenderStateObject)EnbRenderStateLists.FindState(new Owner(definition), 0)!;
        clone.Stop();
        Assert.Equal(1, source.RenderObj!.RefCount);
        var mesh = Assert.IsType<EnbMeshClass>(clone.GetRenderObj());
        Assert.Equal(instanceData, ReferenceEquals(mesh, source.RenderObj));
        // Asked for again, as every frame does.
        if (instanceData) for (int i = 0; i < 3; i++) Assert.Same(mesh, clone.GetRenderObj());
        // Else every question makes a new one, and the one before goes.
        else for (int i = 0, live = Held().Blocks; i < 3; i++) { mesh = (EnbMeshClass)clone.GetRenderObj()!; Assert.Equal(live, Held().Blocks); }
        Assert.Equal(instanceData ? 2 : 1, source.RenderObj.RefCount);
        Assert.NotNull(((EnbMeshClass)source.RenderObj).Model);
        if (definitionFirst) definition.Destroy();
        else clone.Destroy();
        // The other one still has its model.
        Assert.NotNull((definitionFirst ? mesh : (EnbMeshClass)source.RenderObj).Model);
        if (definitionFirst) clone.Destroy();
        else definition.Destroy();
        Assert.Equal(before, Held());
    }

    /// <summary>00460260 releases the object it counted, not the new clone that a stopped state answers.</summary>
    [Fact]
    public void A_stopped_state_that_goes_on_leaves_nothing_and_keeps_its_own()
    {
        var assets = new EnbW3DAssetManager();
        EnbW3DAssetManager.Instance = assets;
        assets.AddPrototype(new Proto(() => new EnbMeshClass { Model = new EnbMeshModelClass() }));
        var before = Held();
        var definition = new EnbRenderStateListClass(EnbRetailIniDocument.Parse("[7\\STATE0]\nTYPE=object\nOBJECT=box\n"), "7", new EnbRenderStateFactory());
        var state = (EnbRenderStateObject)EnbRenderStateLists.FindState(new Owner(definition), 0)!;
        var host = new EnbRslRenderObjClass(0);
        for (int round = 0; round < 3; round++)
        {
            state.Stop();
            state.Activate(host);
        }
        // 00460260 asks the state, which makes a new clone for it, and lets the shown one go: the clone it was given is the state's.
        host.SetModel(null);
        var own = Assert.IsType<EnbMeshClass>(state.RenderObj);
        Assert.Equal((1, true), (own.RefCount, own.Model is not null));
        host.ReleaseRef();
        state.Destroy();
        definition.Destroy();
        Assert.Equal(before, Held());
    }

    [Fact]
    public void A_table_or_vector_whose_bytes_do_not_fit_is_not_made()
    {
        uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        var table = new EnbHashTemplateClass<int> { Capacity = 0x20000000 };
        Assert.Throws<OverflowException>(() => table.TakeEntry());
        var vector = new EnbHeapVector<long>();
        vector.Construct();
        vector.Last = vector.End = (long*)(0x20000000L * sizeof(long));
        Assert.Throws<OverflowException>(() => { long value = 1; vector.Append(&value); });
        // Twice the count is past an int, while its bytes would still fit.
        var bytes = new EnbHeapVector<byte>();
        bytes.Construct();
        bytes.Last = bytes.End = (byte*)0x40000000L;
        Assert.Throws<OverflowException>(() => { byte value = 1; bytes.Append(&value); });
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    }
}
