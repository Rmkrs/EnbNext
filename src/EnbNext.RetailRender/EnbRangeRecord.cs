using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>A range record (0x28, vtable 00B14544): one model's triangles of one texture category, as a range of the
/// container's index buffer. It holds no state of its own beyond these fields. On the retail heap: 00979CD0 makes it with
/// AllocateMemory, 009C4880 frees it.</summary>
public unsafe struct EnbRangeRecord
{
    /// <summary>+0x00 (its one virtual function is <see cref="Delete"/>, which its callers name), +0x04 its nodes.</summary>
    public EnbHeapMultiListObject Listed;
    /// <summary>+0x08: the model, which is managed here. Retail neither counts it nor ever clears it: the handle is made with the
    /// record and freed with it.</summary>
    private EnbManagedPointer _model;
    /// <summary>+0x0C: the category, cleared by EnbTextureCategoryRemovePolygonRange 00977830.</summary>
    public EnbTextureCategory* Category;
    /// <summary>+0x10.</summary>
    public int IndexStart;
    /// <summary>+0x14.</summary>
    public int VertexBase;
    /// <summary>+0x18.</summary>
    public int IndexCount;
    /// <summary>+0x1C: the lowest vertex the range uses, written after the index fill.</summary>
    public int MinVertex;
    /// <summary>+0x20: highest - lowest vertex + 1, written after the index fill.</summary>
    public int VertexSpan;
    /// <summary>+0x24.</summary>
    public bool Strip;

    public readonly EnbMeshModelClass Model => _model.Known<EnbMeshModelClass>()!;

    /// <summary>AllocateMemory(0x28) and 009C4820. It adds itself to the model's list +0x84 with 009D1160(list, record, 1), Add_Tail,
    /// unless it is in the list already. The category's list is filled by 00979CD0 (also at the tail), not here.</summary>
    public static EnbRangeRecord* Create(int indexCount, EnbMeshModelClass model, EnbTextureCategory* category, int vertexBase, int indexStart, bool strip)
    {
        var self = (EnbRangeRecord*)EnbRetailHeap.AllocateMemory((uint)sizeof(EnbRangeRecord));
        self->Listed = default;
        self->Category = category;
        self->IndexStart = indexStart;
        self->MinVertex = 0;
        self->VertexSpan = 0;
        self->VertexBase = vertexBase;
        self->Strip = strip;
        self->_model.Construct();
        self->_model.Set(model);
        self->IndexCount = indexCount;
        EnbHeapMultiList.AddTail(model.OpenRangeRecords(), &self->Listed, true);
        return self;
    }

    /// <summary>vt+0 = 009C4880(1): with a category (+0xC), EnbTextureCategoryRemovePolygonRange
    /// 00977830(category, this); then 009D0F50 unlinks it from every list it is on, and FreeMemory.</summary>
    public static void Delete(EnbRangeRecord* self, EnbMeshRenderer renderer)
    {
        if (self->Category != null) EnbTextureCategory.RemovePolygonRange(self->Category, self, renderer);
        EnbHeapMultiListObject.Destruct(&self->Listed);
        self->_model.Clear();
        EnbRetailHeap.FreeMemory(self);
    }

    /// <summary>The record of a node; its list is the object's first field.</summary>
    internal static EnbRangeRecord* Of(EnbHeapMultiListNode* node) => (EnbRangeRecord*)node->Object;
}
