using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The non-empty bone-chain paths of 006E7AA0 and 006E8F80 (retail's stack copy 00843B50 with "EMITTER"
/// pushed by 00844680, read as an EnbBoneChainView) into the source's 006FED80.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed class EnbEffectBoneChainTests
{
    private sealed class Controller : IEnbGameObjectAttachmentController
    {
        public readonly List<string[]> Chains = [];
        public EnbMatrix3D Result = new()
        {
            M11 = 0.6f, M12 = -0.8f, M13 = 0f, M14 = 7f,
            M21 = 0.8f, M22 = 0.6f, M23 = 0f, M24 = 8f,
            M31 = 0f, M32 = 0f, M33 = 1f, M34 = 9f,
        };
        public void Update() { }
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

    [Fact]
    public void TheSourceTransformOfAChainAsksTheControllerWithEmitterAppended()
    {
        var controller = new Controller();
        var go = new EnbClientGameObject { AttachmentController = controller };
        var effect = new EnbAttachEffectObject(null, 0, 0, 0, 0, null, null) { Source = go };
        effect.BoneNameChain.PushBack("SHIP");
        effect.BoneNameChain.PushBack("WEAPON");
        effect.ReadSourceTransform();
        Assert.Equal([new[] { "SHIP", "WEAPON", "EMITTER" }], controller.Chains);
        Assert.Equal(2, effect.BoneNameChain.Count);
        Assert.Equal(controller.Result, effect.SourceTransform);
    }

    [Fact]
    public void TheSourcePointOfAChainIsTheTranslationOfTheChainTransform()
    {
        var controller = new Controller();
        var go = new EnbClientGameObject { AttachmentController = controller };
        var effect = new EnbRenderObjectEffect(null, 1, 0, 0, 0, new EnbNullRenderObjClass("NULL")) { SourceObject = go };
        effect.BoneNameChain.PushBack("MOUNT");
        effect.ReadSourcePoint();
        Assert.Equal([new[] { "MOUNT", "EMITTER" }], controller.Chains);
        Assert.Equal((7f, 8f, 9f), (effect.SourceX, effect.SourceY, effect.SourceZ));
    }

    [Fact]
    public void TheViewReadsTheChainThenTheAppendedName()
    {
        var chain = new EnbStdVector<string>();
        chain.PushBack("A");
        var view = new EnbBoneChainView(chain, "EMITTER");
        Assert.Equal((2, "A", "EMITTER"), (view.Count, view[0], view[1]));
        EnbBoneChainView plain = chain;
        Assert.Equal((1, "A"), (plain.Count, plain[0]));
        chain.PushBack("B");
        var grown = new EnbBoneChainView(chain, "EMITTER");
        Assert.Equal((3, "B", "EMITTER"), (grown.Count, grown[1], grown[2]));
        var rest = grown.Slice(1);
        Assert.Equal((2, "B", "EMITTER"), (rest.Count, rest[0], rest[1]));
        Assert.Equal(0, grown.Slice(3).Count);
        long before = GC.GetAllocatedBytesForCurrentThread();
        int n = 0;
        for (int i = 0; i < 1000; i++)
            foreach (string name in new EnbBoneChainView(chain, "EMITTER")) n += name.Length;
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(9000, n);
    }
}
