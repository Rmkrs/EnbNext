using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The AttachEffect activation 006E4BE0 with the source transform 006E7850 / 006E7AA0 and the game object's
/// bone chain transform 006FED80.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAttachEffectActivateTests
{
    /// <summary>The 0xF4 effect 006E4750 with no client and the +0x7C bits the factory sets (9 / 10).</summary>
    private static EnbAttachEffectObject Attach(EnbRenderObjClass model, string? filter, uint flags, EnbClientGameObject? source = null)
    {
        var effect = new EnbAttachEffectObject(null, 0, 0, 0, 0, model, filter) { Source = source };
        effect.Flags |= flags;
        return effect;
    }

    private sealed class Controller : IEnbGameObjectAttachmentController
    {
        public void Update() { }
        public readonly List<string[]> Chains = [];
        public EnbMatrix3D Result = Pose(7f, 8f, 9f);
        public void RenderObjectChanged(int baseId, EnbRenderObjClass? renderObject) { }
        public void DestroyChildren() { }
        public void Release() { }
        public EnbMatrix3D GetChainTransform(EnbBoneChainView chain)
        {
            var names = new string[chain.Count];
            for (int i = 0; i < names.Length; i++) names[i] = chain[i];
            Chains.Add(names);
            return Result;
        }
    }

    private sealed class Client : IEnbGameObjectClient
    {
        public EnbClientGameObject? FindObject(uint id) => null;
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public uint Time10BC { get; init; } = 1234;
        public float ZMin10D4 { get; init; } = -1000f;
        public float ZMax10D8 { get; init; } = 1000f;
        public float XMin10DC { get; init; } = -1000f;
        public float YMin10E0 { get; init; } = -1000f;
        public float XMax10E4 { get; init; } = 1000f;
        public float YMax10E8 { get; init; } = 1000f;
    }

    private static EnbMatrix3D Pose(float tx, float ty, float tz) => new()
    {
        M11 = 0.6f, M12 = -0.8f, M13 = 0f, M14 = tx,
        M21 = 0.8f, M22 = 0.6f, M23 = 0f, M24 = ty,
        M31 = 0f, M32 = 0f, M33 = 1f, M34 = tz,
    };

    private static EnbMeshClass Mesh(string name)
    {
        var model = new EnbMeshModelClass { Name = name, VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], Positions = [new(-1f, -1f, 0f), new(1f, 0f, 0f), new(0f, 1f, 1f)] };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        return new EnbMeshClass { Model = model };
    }

    private static EnbHLodClass Hlod(string name, params string[] bones)
    {
        var mesh = Mesh(name + ".HULL");
        var hlod = new EnbHLodClass(name, [mesh], 1);
        mesh.ReleaseRef();
        var root = EnbTestPivot.Of(hlod.HTree, 0);
        hlod.HTree!.SetPivots([root, .. bones.Select((b, i) => new EnbTestPivot { Name = b, Index = i + 1, Parent = root })]);
        hlod.Transform = Pose(100f, 200f, 300f);
        return hlod;
    }

    [Fact]
    public void ActivationReadsTheSourceTransformThenAttachesToTheSourceRenderObject()
    {
        var hlod = Hlod("SHIP", "MOUNT01", "ENGINE");
        var go = new EnbClientGameObject { Client = new Client() };
        using (EnbTestJets.Make()) go.SetRenderObj(hlod, 7, 1f);
        go.LocalTransform = Pose(1f, 2f, 3f);
        int refs = hlod.RefCount;
        var effect = Attach(Mesh("FX"), "MOUNT", 0, go);
        effect.Activate();
        Assert.Equal(go.GetSourceTransform(), effect.SourceTransform);
        Assert.Single(effect.Attached.AsSpan().ToArray());
        Assert.Equal(refs, hlod.RefCount);
    }

    [Fact]
    public void WithoutAControllerTheChainGivesTheRenderObjectTransformOrTheIdentity()
    {
        var hlod = Hlod("SHIP");
        var go = new EnbClientGameObject();
        using (EnbTestJets.Make()) go.SetRenderObj(hlod, 7, 1f);
        Assert.Equal(hlod.Transform, go.GetBoneChainTransform(new(["A", "EMITTER"])));

        var reports = new List<(uint, uint, int)>();
        EnbClientGameObject.ReportAssertionFailure = (a, b, c) => reports.Add((a, b, c));
        try
        {
            Assert.Equal(EnbMatrix3D.Identity, new EnbClientGameObject().GetBoneChainTransform(new(["A", "EMITTER"])));
            Assert.Equal([(0x00B94314u, 0x00B93B80u, 0x8D3)], reports);
        }
        finally { EnbClientGameObject.ReportAssertionFailure = null; }
    }

    [Fact]
    public void NoSourceLeavesTheTransformAndAttachesNothing()
    {
        var effect = Attach(Mesh("FX"), null, 0);
        effect.Activate();
        Assert.Equal(EnbMatrix3D.Identity, effect.SourceTransform);
        Assert.Empty(effect.Attached.AsSpan().ToArray());

        var reports = new List<(uint, uint, int)>();
        EnbClientGameObject.ReportFailIfTriggered = (a, b, c) => reports.Add((a, b, c));
        try
        {
            effect.ReadSourceTransform();
            Assert.Equal([(0x00B93044u, 0x00B92F90u, 0x234)], reports);
        }
        finally { EnbClientGameObject.ReportFailIfTriggered = null; }
    }

    [Fact]
    public void Bit10RefreshesTheModelMaterialsBeforeAttaching()
    {
        var hlod = Hlod("SHIP", "MOUNT01");
        var go = new EnbClientGameObject { Client = new Client() };
        using (EnbTestJets.Make()) go.SetRenderObj(hlod, 7, 1f);
        var effect = Attach(Mesh("FX"), null, 0x400, go);
        effect.Activate();
        Assert.Equal(2, effect.Attached.Count);
    }
}
