using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>What the mesh renderer makes for a model that comes into the picture (its categories, its range records and the list of them) lies on retail's
/// heap, where 00978FD0, 00979CD0 and 00978170 take it. So a mesh that comes again makes nothing for the GC, and what goes leaves nothing.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbMeshComesAgainTests : IDisposable
{
    private readonly EnbMeshRenderer? _saved = EnbWW3D.MeshRenderer;
    private readonly EnbMeshRenderer _renderer;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;
    private EnbRenderInfoClass _info = new(new EnbCameraClass());

    public EnbMeshComesAgainTests()
    {
        // The free blocks are full of 0xEE: nothing is 0 that nobody made 0.
        void** dirty = stackalloc void*[16];
        for (uint bytes = 12; bytes < 0x200; bytes += 16)
        {
            for (int i = 0; i < 16; i++) new Span<byte>(dirty[i] = EnbRetailHeap.AllocateMemory(bytes), (int)bytes).Fill(0xEE);
            for (int i = 0; i < 16; i++) EnbRetailHeap.FreeMemory(dirty[i]);
        }
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbWW3D.MeshRenderer = _renderer = new EnbMeshRenderer(_dx8);
    }

    public void Dispose() => EnbWW3D.MeshRenderer = _saved;

    private static (uint Used, uint Blocks, int Handles) Held()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        return (heap->UsedTotal, heap->GetUsedBlocks(), EnbManagedHandles.Live);
    }

    private static EnbMeshModelClass Triangle(EnbTextureClass? texture = null)
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            BoxMin = Vector3.Zero, BoxMax = new Vector3(1, 1, 0), SphereCenter = new Vector3(0.5f, 0.5f, 0), SphereRadius = 0.75f,
        };
        model.CurrentMaterial.UVArrays[0] = [Vector2.Zero, Vector2.UnitX, Vector2.UnitY];
        if (texture is not null) model.CurrentMaterial.SetTexture(texture, 0, 0);
        return model;
    }

    private static EnbMeshClass MeshOf(EnbMeshModelClass model)
    {
        var mesh = new EnbMeshClass { Model = model };
        mesh.SetPosition(new Vector3(0, 0, -10));
        return mesh;
    }

    // The device of the tests writes down each lock too: it has the room for that.
    private void Room()
    {
        foreach (var buffer in _device.Buffers) buffer.Locks.EnsureCapacity(1000);
    }

    // Into the picture, and what waits is dropped (the device of the tests writes down each draw, and that makes something).
    private void Comes(EnbMeshClass mesh)
    {
        mesh.Render(ref _info, _renderer, false);
        for (int i = 0; i < _renderer.FvfGroups.Count; i++)
            foreach (var container in _renderer.FvfGroups[i]) container.Empty();
    }

    [Fact]
    public void AMeshThatComesAgainMakesNothing()
    {
        // Another one keeps the container; what comes and goes alone in one makes that anew, as in retail.
        Comes(MeshOf(Triangle()));
        var texture = new EnbTextureClass(_dx8, "a", 1, 0, false);
        var model = Triangle(texture);
        var mesh = MeshOf(model);
        void Again()
        {
            Comes(mesh);
            model.UnregisterFromRenderer();
            _renderer.DrainPendingDeletes();
        }

        Again();
        Room();
        int references = texture.RefCount;
        var held = Held();
        long had = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) Again();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - had);
        Assert.Equal(held, Held());
        Assert.Equal(references, texture.RefCount);
        Assert.False(model.HasRangeRecords);
        Assert.Single(_renderer.RegisteredModels.Items());
    }

    [Fact]
    public void AnEffectThatBeginsAHundredTimesMakesNothingInTheRenderer()
    {
        Comes(MeshOf(Triangle()));
        var texture = new EnbTextureClass(_dx8, "a", 1, 0, false);
        var model = Triangle(texture);
        int references = 0;
        (uint, uint, int) held = default;
        for (int i = 0; i < 101; i++)
        {
            // Its own copy each time, as an effect has one. The copy is the maker's; what the renderer adds is counted.
            var copy = EnbMeshModelClass.ConstructFromCopy(model);
            var mesh = MeshOf(copy);
            long had = GC.GetAllocatedBytesForCurrentThread();
            Comes(mesh);
            Assert.True(copy.HasRangeRecords);
            mesh.ReleaseRef();
            _renderer.DrainPendingDeletes();
            long made = GC.GetAllocatedBytesForCurrentThread() - had;
            if (i != 0) Assert.Equal(0, made);
            else
            {
                (held, references) = (Held(), texture.RefCount);
                Room();
            }
        }

        Assert.Equal(held, Held());
        Assert.Equal(references, texture.RefCount);
    }

    [Fact]
    public void NothingIsLeftOfWhatWasInThePicture()
    {
        var before = Held();
        var texture = new EnbTextureClass(_dx8, "a", 1, 0, false);
        var other = new EnbTextureClass(_dx8, "b", 1, 0, false);
        var models = new[] { Triangle(texture), Triangle(other), Triangle(), Triangle(texture) };
        var meshes = models.Select(MeshOf).ToArray();
        foreach (var mesh in meshes) Comes(mesh);
        var made = Held();
        // three categories with two textures between them, their container, their material when they have one; four records with the model of each
        Assert.True(made.Blocks >= before.Blocks + 3 + 4 + 4 && made.Handles >= before.Handles + 3 + 2 + 4);
        // a texture that changes meanwhile: a move, and a category for it
        var record = models[0].FirstRange;
        record->Category->Container.ReplaceModelTexture(models[0], texture, other, 0, 0, _renderer);
        Assert.Same(other, models[0].FirstRange->Category->Texture(0));
        foreach (var model in models) model.UnregisterFromRenderer();
        _renderer.DrainPendingDeletes();
        _renderer.DrainPendingDeletes();
        Assert.Equal((1, 1), (Counted(texture, models), Counted(other, models)));
        Assert.All(models, m => Assert.True(m.RangeRecords == null));
        foreach (var mesh in meshes) mesh.ReleaseRef();

        Assert.Equal((before.Used, before.Blocks, before.Handles), Held());
    }

    // Its count without those of the models' own materials.
    private static int Counted(EnbTextureClass texture, EnbMeshModelClass[] models) => texture.RefCount - models.Count(m => ReferenceEquals(m.CurrentMaterial.GetTexture(0, 0, 0), texture));

    [Fact]
    public void AnotherSecondTextureIsAnotherCategory()
    {
        var first = new EnbTextureClass(_dx8, "a", 1, 0, false);
        EnbTextureClass[] second = [new(_dx8, "b", 1, 0, false), new(_dx8, "c", 1, 0, false)];
        var model = new EnbMeshModelClass { PolygonCount = 4, VertexCount = 4, PolygonIndices = [0, 1, 2, 1, 2, 3, 0, 2, 3, 0, 1, 3] };
        model.CurrentMaterial.SetTexture(first, 0, 0);
        model.CurrentMaterial.PolygonTextures[1] = EnbRefPointerArray.Create<EnbTextureClass>([second[0], second[1], second[0], second[1]]);
        var container = new EnbRigidContainer(0x112, false);
        container.GenerateCategories(model, 0, _dx8, false, 1);
        var made = container.Categories(0).Items();
        Assert.Equal(second, made.Select(c => c.Texture(1)));
        Assert.All(made, c => Assert.Equal((first, 6), (c.Texture(0), Assert.Single(c.Ranges().Items()).IndexCount)));
    }

    [Fact]
    public void TheListsLieStill()
    {
        // An array of its own heap, which nobody moves, says so from the beginning.
        const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        object Array(object owner, string field)
        {
            var type = owner is EnbFVFContainer ? typeof(EnbFVFContainer) : owner.GetType();
            object lists = type.GetField(field, own)!.GetValue(owner)!;
            return lists.GetType().GetField("_lists", own)!.GetValue(lists)!;
        }

        Assert.Equal((GC.MaxGeneration, GC.MaxGeneration), (GC.GetGeneration(Array(new EnbRigidContainer(0x112, false), "_lists")), GC.GetGeneration(Array(new EnbMeshRenderer(_dx8), "_pendingCategories"))));
    }

    [Fact]
    public void ATaskIsFoundByItsNumber()
    {
        var taken = new List<EnbPolyTask>();
        do taken.Add(EnbPolyTaskPool.Take()); while (EnbPolyTaskPool.FreeCount > 0);
        taken.Add(EnbPolyTaskPool.Take()); // from a slab of its own
        Assert.Equal(taken.Count, taken.Select(t => t.Number).Distinct().Count());
        Assert.All(taken, t => Assert.Same(t, EnbPolyTaskPool.At(t.Number)));
        Assert.DoesNotContain(0, taken.Select(t => t.Number));
        foreach (var task in taken) EnbPolyTaskPool.Return(task);
    }
}
