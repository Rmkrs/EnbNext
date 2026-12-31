namespace EnbNext.RetailRender.Tests;

/// <summary>A test subclass of the base: Clone is the copy constructor, Class_ID -1.</summary>
public sealed class TestRenderObjClass : EnbRenderObjClass
{
    public TestRenderObjClass() { }
    public TestRenderObjClass(TestRenderObjClass source) : base(source) { }
    public override EnbRenderObjClass Clone() => new TestRenderObjClass(this);
    public override int GetClassId() => -1;

    /// <summary>A settable name; null keeps the base's.</summary>
    public string? Name { get; set; }
    public override string? GetName() => Name ?? base.GetName();

    /// <summary>Settable sub-objects; null keeps the base's none.</summary>
    public List<EnbRenderObjClass>? SubObjects { get; set; }
    public override int GetNumSubObjects() => SubObjects?.Count ?? base.GetNumSubObjects();
    public override EnbRenderObjClass? GetSubObject(int index) => SubObjects is null ? base.GetSubObject(index) : SubObjects[index];

    /// <summary>How often UpdateSubObjectTransforms ran.</summary>
    public int SubObjectTransformUpdates { get; private set; }
    public override void UpdateSubObjectTransforms() => SubObjectTransformUpdates++;

    /// <summary>Each RemoveSubObject call, when RecordRemovals is set (the base result otherwise).</summary>
    public List<EnbRenderObjClass> Removed { get; } = [];
    public bool RecordRemovals { get; set; }
    public override int RemoveSubObject(EnbRenderObjClass obj)
    {
        if (!RecordRemovals) return base.RemoveSubObject(obj);
        Removed.Add(obj);
        return 1;
    }
}
