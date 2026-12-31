namespace EnbNext.RetailRender.Tests;

/// <summary>A test scene: appends each call to a list.</summary>
public sealed class RecordingSceneClass : EnbRefCountClass, IEnbSceneClass
{
    public List<string> Calls { get; } = [];
    public void AddRenderObject(EnbRenderObjClass obj) => Calls.Add("Add");
    public void RemoveRenderObject(EnbRenderObjClass obj) => Calls.Add("Remove");
    public void Register(object obj, int type) => Calls.Add($"Register {type}");
    public void Unregister(object obj, int type) => Calls.Add($"Unregister {type}");
    /// <summary>vt+0x44: a test scene that sees every point.</summary>
    public float ComputePointVisibility(ref EnbRenderInfoClass rinfo, System.Numerics.Vector3 point) => 1f;
}
