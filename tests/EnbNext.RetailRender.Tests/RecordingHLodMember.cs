namespace EnbNext.RetailRender.Tests;

/// <summary>A test render object for HLOD members: a name, a Class_ID, and every slot call it gets, in order.</summary>
public sealed class RecordingHLodMember(string name, int classId = -4) : EnbRenderObjClass
{
    public List<string> Calls { get; } = [];
    public override string? GetName() => name;
    public override int GetClassId() => classId;
    public override EnbRenderObjClass Clone() { Calls.Add("Clone"); return new RecordingHLodMember(name, classId); }
    public override void SetContainer(EnbRenderObjClass? container) { Calls.Add("SetContainer"); base.SetContainer(container); }
    public override void SetTransform(in EnbMatrix3D m) { Calls.Add("SetTransform"); Log?.Add($"SetTransform {GetName()}"); base.SetTransform(m); }
    public override void SetSceneField(IEnbSceneClass? scene) { Calls.Add("SetSceneField"); base.SetSceneField(scene); }
    public override void ClearSceneField(IEnbSceneClass? scene) { Calls.Add("ClearSceneField"); base.ClearSceneField(scene); }
    public override void UpdateSubObjectTransforms() { Calls.Add("UpdateSubObjectTransforms"); base.UpdateSubObjectTransforms(); }

    /// <summary>A log shared between members (and the test), for call order across objects.</summary>
    public List<string>? Log;
    public int Polys;
    public override void Render(ref EnbRenderInfoClass rinfo) { Calls.Add("Render"); Log?.Add($"Render {GetName()}"); }
    public override int GetNumPolys() { Calls.Add("GetNumPolys"); return Polys; }
    public int Level;
    public float Bias;
    public float Cost;
    public float Value;
    public float PostIncrementValue;
    public int LodCount = 1;
    public override void IncrementLod() { Calls.Add("IncrementLod"); Level++; }
    public override void DecrementLod() { Calls.Add("DecrementLod"); Level--; }
    public override float GetCost() { Calls.Add("GetCost"); return Cost; }
    public override float GetValue() { Calls.Add("GetValue"); return Value; }
    public override float GetPostIncrementValue() { Calls.Add("GetPostIncrementValue"); return PostIncrementValue; }
    public override void SetLodLevel(int level) { Calls.Add($"SetLodLevel {level}"); Log?.Add($"SetLodLevel {GetName()} {level}"); Level = level; }
    public override int GetLodLevel() { Calls.Add("GetLodLevel"); return Level; }
    public override int GetLodCount() { Calls.Add("GetLodCount"); return LodCount; }
    public override void SetLodBias(float bias) { Calls.Add("SetLodBias"); Bias = bias; }
}
