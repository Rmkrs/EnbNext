using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8DefaultStateTailTests
{
    [Fact]
    public void TheCachedMaterialIsReferenceCounted()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var a = new EnbVertexMaterialClass();
        var b = new EnbVertexMaterialClass();
        dx8.Dirty = 0;
        dx8.SetCachedMaterial(a);
        Assert.Equal(2, a.RefCount);
        Assert.Equal(EnbDX8DirtyMask.Material, dx8.Dirty);
        dx8.SetCachedMaterial(b);
        Assert.Equal((1, 2), (a.RefCount, b.RefCount));
        dx8.Dirty = 0;
        dx8.SetCachedMaterial(b);
        Assert.Equal((EnbDX8DirtyMask)0, dx8.Dirty);
        dx8.SetCachedMaterial(null);
        Assert.Equal(1, b.RefCount);
        Assert.Null(dx8.CachedMaterial);
    }

    [Fact]
    public void ConstantsGoOutOnlyWhenTheyDiffer()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        dx8.SetVertexShaderConstants(0, new Vector4[0x60]);
        dx8.SetPixelShaderConstants(0, new Vector4[8]);
        Assert.Empty(device.Calls);
        dx8.SetVertexShaderConstants(4, [new Vector4(1, 2, 3, 4)]);
        dx8.SetVertexShaderConstants(4, [new Vector4(1, 2, 3, 4)]);
        dx8.SetPixelShaderConstants(1, [Vector4.One, Vector4.One]);
        dx8.SetVertexShaderConstants(0, new Vector4[0x60]);
        Assert.Equal(["SetVertexShaderConstant 4 1", "SetPixelShaderConstant 1 2", "SetVertexShaderConstant 0 96"], device.Calls);
        Assert.Equal(3, dx8.CallCount);
    }

    [Fact]
    public void ConstantCompareIsBytewise()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        dx8.SetVertexShaderConstants(0, [new Vector4(-0f, 0, 0, 0)]);
        dx8.SetPixelShaderConstants(0, [new Vector4(-0f, 0, 0, 0)]);
        var nan = new Vector4(float.NaN, 0, 0, 0);
        dx8.SetVertexShaderConstants(1, [nan]);
        dx8.SetVertexShaderConstants(1, [nan]);
        Assert.Equal(["SetVertexShaderConstant 0 1", "SetPixelShaderConstant 0 1", "SetVertexShaderConstant 1 1"], device.Calls);
    }

    [Fact]
    public void CallCountAndC00678AreSeparate()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.SetVertexShaderHandle(1);
        dx8.SetTransformCached(3, Matrix4x4.Identity);
        dx8.SetTransformCached(2, Matrix4x4.Identity);
        Assert.Equal((2, 0), (dx8.CallCount, dx8.C00678));
        dx8.SetTransformCached(0x101, Matrix4x4.Identity);
        Assert.Equal((3, 1), (dx8.CallCount, dx8.C00678));
    }

    [Fact]
    public void ShaderHandlesAreCached()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        dx8.SetVertexShaderHandle(0x252);
        dx8.SetVertexShaderHandle(0x252);
        dx8.SetPixelShaderHandle(0);
        dx8.SetPixelShaderHandle(7);
        Assert.Equal(["SetVertexShader 252", "SetPixelShader 7"], device.Calls);
        Assert.Equal((0x252u, 7u, 2), (dx8.VertexShaderHandle, dx8.PixelShaderHandle, dx8.CallCount));
    }

    [Fact]
    public void TheDefaultTailReleasesTheMaterialAndSetsFvf252()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var vm = new EnbVertexMaterialClass();
        dx8.SetCachedMaterial(vm);
        dx8.SetPixelShaderHandle(3);
        dx8.SetVertexShaderConstants(0, [Vector4.One]);
        device.Calls.Clear();
        dx8.SetDefaultStates();
        Assert.Equal(1, vm.RefCount);
        Assert.Null(dx8.CachedMaterial);
        Assert.Equal(["SetVertexShaderConstant 0 96", "SetVertexShader 252", "SetPixelShader 0"], device.Calls.Skip(30).ToList());
    }
}
