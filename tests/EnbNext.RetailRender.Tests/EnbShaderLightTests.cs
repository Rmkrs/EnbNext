using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The light setup of the shaders 00A0FC60.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbShaderLightTests : IDisposable
{
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;

    public EnbShaderLightTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
    }

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    [Fact]
    public void Light_setup_sends_each_enabled_light_and_whitens_light_0()
    {
        _dx8.SetSceneAmbient(new Vector3(0.2f, 0.3f, 0.4f));
        _dx8.SetLight(0, new EnbDX8Light { Type = 3, Diffuse = new Vector4(0.5f), Specular = new Vector4(0.1f), Ambient = new Vector4(0.9f) });
        _dx8.SetLight(1, null);
        _dx8.SetLight(2, new EnbDX8Light { Type = 1 });
        _dx8.BeginStatistics();
        _device.Calls.Clear();
        _device.Lights.Clear();
        _dx8.ApplyShaderLights();
        // Light 2 is enabled but not copied (its run stops at the clear light 1): it goes out as the frame holds it.
        Assert.Equal(["SetLight 0", "LightEnable 0 True", "SetLight 2", "LightEnable 2 True"], _device.Calls);
        Assert.Equal(new Vector4(1f, 1f, 1f, 0.1f), _device.Lights[0].Specular);
        Assert.Equal(new Vector4(0.2f, 0.3f, 0.4f, 0.9f), _device.Lights[0].Ambient);
        Assert.Equal(new Vector4(0.5f), _device.Lights[0].Diffuse);
        Assert.Equal(2, _dx8.C00688);
        Assert.Equal(4, _dx8.CallCount);
        // The wrapper's own light 0 is not whitened.
        _device.Calls.Clear();
        _device.Lights.Clear();
        _dx8.ApplyShaderLights();
        Assert.Equal(new Vector4(0.1f), _dx8.Light(0).Specular);
    }

    [Fact]
    public void Light_setup_releases_the_references_it_took()
    {
        var texture = EnbW3DAssetManager.Instance!.GetTexture("t.tga", 0, 0, true)!;
        _dx8.SetTexture(0, texture);
        int before = texture.RefCount;
        _dx8.ApplyShaderLights();
        Assert.Equal(before, texture.RefCount);
    }
}
