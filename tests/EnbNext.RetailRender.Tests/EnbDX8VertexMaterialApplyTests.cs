using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The mappers stamp the sync time (DAT_00BFAE3C) from the asset manager global that other tests set.
[Collection("RetailRenderStatics")]
public sealed class EnbDX8VertexMaterialApplyTests
{
    private static EnbVertexMaterialClass Plain()
    {
        var vm = new EnbVertexMaterialClass();
        for (int i = 0; i < 8; i++) vm.SetUVSource(i, i);
        return vm;
    }

    private static string[] StageStates(Func<int, uint> uv)
        => [.. Enumerable.Range(0, 8).SelectMany(s => new[] { $"SetTextureStageState {s} B {uv(s):X}", $"SetTextureStageState {s} 18 0" })];

    [Fact]
    public void AFreshWrapperSendsEveryStateInRetailOrder()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.ApplyVertexMaterial(Plain());
        Assert.Equal([
            "SetMaterial", "SetRenderState 89 0", "SetRenderState 93 0", "SetRenderState 91 0", "SetRenderState 94 0",
            .. StageStates(s => (uint)s)], device.Calls);
        Assert.DoesNotContain(device.Calls, c => c.StartsWith("SetRenderState 92", StringComparison.Ordinal));
    }

    [Fact]
    public void LightingAndSourcesAreSent()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var vm = Plain();
        vm.Lighting = true;
        vm.SetEmissiveSource(1);
        vm.SetDiffuseSource(2);
        vm.SetAmbientSource(1);
        vm.SetUVSource(0, 1);
        vm.Material = new EnbDX8Material { Diffuse = new Vector4(0.5f, 0.25f, 1, 1), Power = 3 };
        wrapper.ApplyVertexMaterial(vm);
        Assert.Equal(["SetMaterial", "SetRenderState 89 1", "SetRenderState 93 1", "SetRenderState 91 2", "SetRenderState 94 1",
            "SetTextureStageState 0 B 1"], device.Calls.Take(6));
        Assert.Equal(vm.Material, Assert.Single(device.Materials));
    }

    [Fact]
    public void AfterTheNullMaterialOnlyTheMaterialAndUncachedStatesGo()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.SetMaterial(null);
        wrapper.SetMaterial(Plain());
        wrapper.SetMaterial(null);
        wrapper.ApplyDirtyState();
        device.Calls.Clear();
        var vm = Plain();
        wrapper.SetMaterial(vm);
        wrapper.ApplyDirtyState();
        var first = device.Calls.ToArray();
        Assert.Equal("SetMaterial", first[0]);
        Assert.DoesNotContain(first, c => c.StartsWith("SetRenderState", StringComparison.Ordinal) || c.Contains(" B ", StringComparison.Ordinal));
        device.Calls.Clear();
        wrapper.ApplyVertexMaterial(vm);
        Assert.Equal(first, device.Calls);
    }

    [Fact]
    public void AMapperStageAppliesThroughTheMapper()
    {
        var vm = Plain();
        vm.Mappers[1] = new EnbEnvironmentMapperClass(1);
        vm.SetUVSource(1, 3);
        var device = new RecordingDX8Device();
        new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }.ApplyVertexMaterial(vm);
        // 00934FB0: the transposed matrix to D3DTS_TEXTURE1, TCI = CAMERASPACEREFLECTIONVECTOR (not the UV source), COUNT2.
        Assert.Contains("SetTransform 11", device.Calls);
        Assert.Contains("SetTextureStageState 1 B 30000", device.Calls);
        Assert.Contains("SetTextureStageState 1 18 2", device.Calls);
        Assert.DoesNotContain("SetTextureStageState 1 B 3", device.Calls);
    }
}
