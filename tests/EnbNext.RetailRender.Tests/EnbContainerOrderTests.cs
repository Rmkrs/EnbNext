using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The orders of 00978170, a destroyed model's lists, the destructors that free every channel, and the colours of a second line
/// run.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbContainerOrderTests
{
    private static string Names(ListView<RangeView> list) => string.Concat(list.Items().Select(r => (char)r.IndexStart));

    [Fact]
    public void MovedRangesStandInTheirOldOrderInFrontOfTheTargetsOwn()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device());
        var renderer = new EnbMeshRenderer(dx8);
        var container = new EnbRigidContainer(0x112, false);
        EnbTextureClass old = new(dx8, "old.tga", 0, 0, false), made = new(dx8, "new.tga", 0, 0, false), other = new(dx8, "other.tga", 0, 0, false);
        CategoryView Category(EnbTextureClass t, uint shader)
        {
            var c = new CategoryView(container, t, null, shader, null, 0);
            container.Categories(0).AddTail(c);
            return c;
        }
        EnbMeshModelClass model = new(), neighbour = new();
        RangeView Range(EnbMeshModelClass owner, CategoryView c, char name)
        {
            var r = new RangeView(3, owner, c, 0, name, false);
            c.Ranges().AddTail(r);
            return r;
        }
        var first = Category(old, 1);
        var second = Category(old, 2);
        var gap = Category(other, 1);
        var late = Category(old, 3);
        var target = Category(made, 1);
        Range(model, first, 'a');
        Range(model, first, 'b');
        Range(model, second, 'c');
        Range(model, gap, 'g');
        Range(model, late, 'l');
        Range(neighbour, target, 'z');

        container.ReplaceModelTexture(model, old, made, 0, 0, renderer);

        // The moves are taken from the last one made (c, b, a) and each range goes to the head of its target.
        Assert.Equal("abz", Names(target.Ranges()));
        // The one without a matching category has a new one behind the first with the new texture.
        var all = container.Categories(0).Items();
        Assert.Equal([gap, late, target], all[..3]);
        Assert.Equal(4, all.Length);
        Assert.Equal(("c", 2u), (Names(all[3].Ranges()), all[3].Shader));
        // The run of old categories ended at the gap.
        Assert.Equal("l", Names(late.Ranges()));
        // The categories left empty wait for their delete in the order the moves emptied them.
        Assert.Equal([second, first], renderer.PendingCategories().Items());
        Assert.True(renderer.PendingFVFContainerDeletes.IsEmpty);
    }

    [Fact]
    public void ADestroyedModelLeavesEveryListItIsOn()
    {
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()));
        EnbMeshModelClass model = new(), stays = new();
        renderer.RegisteredModels.AddTail(model);
        renderer.RegisteredModels.AddTail(stays);
        model.ReleaseRef();
        Assert.Equal([stays], renderer.RegisteredModels.Items());
        Assert.False(EnbMultiListObject.IsListed(model));
    }

    [Fact]
    public void ADestroyedSphereAndRingPrototypeFreeAllFourChannels()
    {
        var sphere = new EnbSphereRenderObjClass(new EnbW3dSphereHeader { Name = "S", TextureName = "" });
        sphere.ColorChannel.Add(new(Vector3.One, 0f));
        sphere.AlphaChannel.Add(new(1f, 0f));
        sphere.ScaleChannel.Add(new(Vector3.One, 0f));
        sphere.VectorChannel.Add(new(new EnbSphereVector(Quaternion.Identity, 1f), 0f));
        sphere.ReleaseRef();
        Assert.Equal((0, 0, 0, 0), (sphere.ColorChannel.Keys.Capacity, sphere.AlphaChannel.Keys.Capacity,
            sphere.ScaleChannel.Keys.Capacity, sphere.VectorChannel.Keys.Capacity));

        var ring = new EnbRingPrototype();
        ring.ColorChannel.Add(new(Vector3.One, 0f));
        ring.AlphaChannel.Add(new(1f, 0f));
        ring.InnerScaleChannel.Add(new(Vector2.One, 0f));
        ring.OuterScaleChannel.Add(new(Vector2.One, 0f));
        ring.Destroy();
        Assert.Equal((0, 0, 0, 0), (ring.ColorChannel.Keys.Capacity, ring.AlphaChannel.Keys.Capacity,
            ring.InnerScaleChannel.Keys.Capacity, ring.OuterScaleChannel.Keys.Capacity));
    }

    [Fact]
    public void TheLoadContextFreesItsTextureVector()
    {
        var context = new EnbMeshLoadContext();
        context.Textures.Add(new EnbTextureClass(new EnbDX8Wrapper(new RecordingDX8Device()), "t.tga", 0, 0, false));
        context.Destroy();
        Assert.Equal((0, 0), (context.Textures.Count, context.Textures.VectorMax));
    }

    [Fact]
    public void TheSecondRunOfALineIsDrawnInItsOwnColours()
    {
        var saved = EnbW3DAssetManager.Instance;
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = dx8 };
        EnbVertexMaterialPresets.Init();
        try
        {
            static EnbParticleProperty<float> F(float start) => new() { Start = start };
            var b = new EnbParticleBufferClass(null, 8, new EnbParticleProperty<Vector3> { Start = Vector3.One },
                F(1f), F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero, 1f, null, 0, false, 2, 2, EnbParticleLineProperties.Default);
            b.LineRenderer!.Shader = 0;
            b.LineRenderer.Width = 1f;
            for (int i = 0; i < 8; i++) b.Position0[i] = new Vector3(i, 0.5f * (i & 1), 5f);
            new byte[] { 1, 1, 1, 2, 2, 2 }.CopyTo(b.GroupID.Span);
            b.Color = EnbShareBuffer<Vector3>.MakeZeroed(8);
            for (int i = 0; i < 8; i++) b.Color[i] = i < 3 ? new Vector3(1f, 0f, 0f) : new Vector3(0f, 0f, 1f);
            (b.Start, b.End) = (0, 6);
            EnbRenderInfoClass info = default!;
            b.DrawSegmentLines(ref info);
            var bytes = ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Lock(0, 12 * 0x2C, 0).ToArray();
            var words = Enumerable.Range(0, 12).Select(v => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(v * 0x2C + 0x18)) & 0xFFFFFF).ToArray();
            Assert.Equal([0xFF0000u, 0x0000FFu], words.Where(w => w != 0).Distinct());
        }
        finally
        {
            EnbVertexMaterialPresets.Release();
            EnbW3DAssetManager.Instance = saved;
            EnbDynamicVBAccess.ReleaseGlobalBuffers();
        }
    }
}
