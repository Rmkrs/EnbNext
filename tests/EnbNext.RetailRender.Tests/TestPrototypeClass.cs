namespace EnbNext.RetailRender.Tests;

/// <summary>A test prototype: a fixed name; Create returns a new TestRenderObjClass and counts the calls.</summary>
public sealed class TestPrototypeClass(string name, Func<EnbRenderObjClass>? create = null) : EnbPrototypeClass
{
    public int Creates { get; private set; }
    public override string? GetName() => name;
    public override int GetClassId() => -1;
    public override EnbRenderObjClass Create() { Creates++; return create?.Invoke() ?? new TestRenderObjClass(); }
    public int Destroys;
    public override void Destroy() => Destroys++;
}
