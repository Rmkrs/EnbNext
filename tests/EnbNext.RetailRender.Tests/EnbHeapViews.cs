using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>A texture category of the retail heap, for a test to name: two views of one block are equal.</summary>
internal readonly unsafe record struct CategoryView(nint At)
{
    public CategoryView(EnbTextureCategory* at) : this((nint)at) { }
    public CategoryView(EnbFVFContainer container, object? texture0, object? texture1, uint shader, object? vertexMaterial, int pass)
        : this(EnbTextureCategory.Create(container, texture0, texture1, shader, vertexMaterial, pass)) { }

    public EnbTextureCategory* Ptr => (EnbTextureCategory*)At;
    public bool IsNull => At == 0;
    public EnbTextureClass? Texture(int stage) => Ptr->Texture(stage);
    public EnbVertexMaterialClass? VertexMaterial => Ptr->VertexMaterial;
    public EnbFVFContainer Container => Ptr->Container;
    public uint Shader => Ptr->Shader;
    public int Pass => Ptr->Pass;
    public EnbPolyTask? TaskHead => Ptr->TaskHead == 0 ? null : EnbPolyTaskPool.At(Ptr->TaskHead);
    public void NoTasks() => Ptr->TaskHead = 0;
    public ListView<RangeView> Ranges() => new(&Ptr->RangeRecords, p => new RangeView(p));
    public void EnqueueTask(RangeView record, EnbMeshClass mesh, EnbFVFContainer container) => EnbTextureCategory.EnqueueTask(Ptr, record.Ptr, mesh, container);
    public void EnqueueTask(RangeView record, EnbMeshClass mesh) => EnqueueTask(record, mesh, Container);
    public void RenderTasks(EnbDX8Wrapper dx8, bool triangleSorting) => EnbTextureCategory.RenderTasks(Ptr, dx8, triangleSorting);
    public void DropTasks() => EnbTextureCategory.DropTasks(Ptr);
    public void RemovePolygonRange(RangeView record, EnbMeshRenderer renderer) => EnbTextureCategory.RemovePolygonRange(Ptr, record.Ptr, renderer);
    public void Destroy(EnbMeshRenderer renderer) => EnbTextureCategory.Delete(Ptr, renderer);
}

/// <summary>A range record of the retail heap, for a test to name.</summary>
internal readonly unsafe record struct RangeView(nint At)
{
    public RangeView(EnbRangeRecord* at) : this((nint)at) { }
    public RangeView(int indexCount, EnbMeshModelClass model, CategoryView category, int vertexBase, int indexStart, bool strip)
        : this(EnbRangeRecord.Create(indexCount, model, category.Ptr, vertexBase, indexStart, strip)) { }

    public EnbRangeRecord* Ptr => (EnbRangeRecord*)At;
    public EnbMeshModelClass Model => Ptr->Model;
    public CategoryView Category => new(Ptr->Category);
    public int IndexStart => Ptr->IndexStart;
    public int IndexCount => Ptr->IndexCount;
    public int VertexBase => Ptr->VertexBase;
    public int MinVertex { get => Ptr->MinVertex; init => Ptr->MinVertex = value; }
    public int VertexSpan { get => Ptr->VertexSpan; init => Ptr->VertexSpan = value; }
    public bool Strip => Ptr->Strip;
    public void Destroy(EnbMeshRenderer renderer) => EnbRangeRecord.Delete(Ptr, renderer);
}

/// <summary>A multi-list of the retail heap, seen as the things on it.</summary>
internal readonly unsafe struct ListView<T>(EnbHeapMultiList* list, Func<nint, T> of) where T : struct
{
    private readonly EnbHeapMultiList* _list = list;

    public T[] Items()
    {
        var all = new List<T>();
        if (_list != null)
            for (var node = _list->Sentinel.Next; node != &_list->Sentinel; node = node->Next) all.Add(of((nint)node->Object));
        return [.. all];
    }

    public bool IsEmpty => Items().Length == 0;
    public T? First => Items() is [var first, ..] ? first : null;

    // the list of nodes is the first field of both
    public bool AddTail(CategoryView item) => EnbHeapMultiList.AddTail(_list, (EnbHeapMultiListObject*)item.At, true);
    public bool AddTail(RangeView item) => EnbHeapMultiList.AddTail(_list, (EnbHeapMultiListObject*)item.At, true);
}

internal static unsafe class EnbHeapViews
{
    public static ListView<RangeView> Ranges(this EnbMeshModelClass model) => new(model.RangeRecords, p => new RangeView(p));
    public static ListView<CategoryView> Categories(this EnbFVFContainer container, int pass) => new(container.CategoryList(pass), p => new CategoryView(p));
    public static ListView<CategoryView> Frame(this EnbFVFContainer container, int pass) => new(container.FrameList(pass), p => new CategoryView(p));
    public static ListView<CategoryView> PendingCategories(this EnbMeshRenderer renderer) => new(renderer.PendingTextureCategoryDeletes, p => new CategoryView(p));
    public static CategoryView InsertCategory(this EnbFVFContainer container, EnbMeshModelClass model, EnbTextureClass? texture0, EnbTextureClass? texture1,
        EnbVertexMaterialClass? material, uint shader, int vertexBase, int pass) => new(container.InsertTextureCategory(model, texture0, texture1, material, shader, vertexBase, pass));
    public static RangeView Range(this EnbPolyTask task) => new(task.Record);
    public static EnbPolyTask? After(this EnbPolyTask task) => task.Next == 0 ? null : EnbPolyTaskPool.At(task.Next);
}
