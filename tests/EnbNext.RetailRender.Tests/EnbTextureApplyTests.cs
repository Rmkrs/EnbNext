namespace EnbNext.RetailRender.Tests;

public sealed class EnbTextureApplyTests
{
    [Fact]
    public void TexturesOffClearsTheStageCache()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), TexturesEnabled = false };
        var texture = new EnbTextureClass(dx8, "a.tga", 0, 0, false) { Surface = new RecordingDX8Device.Texture() };
        dx8.TexturesEnabled = true;
        texture.Apply(0);
        dx8.TexturesEnabled = false;
        device.Calls.Clear();
        texture.Apply(0);
        texture.Apply(0);
        Assert.Equal(["SetTexture 0"], device.Calls.Where(c => c.StartsWith("SetTexture ", StringComparison.Ordinal)));
        Assert.Null(dx8.AppliedTextures[0]);
        dx8.TexturesEnabled = true;
        device.Calls.Clear();
        texture.Apply(0);
        Assert.Equal(["SetTexture 0"], device.Calls.Where(c => c.StartsWith("SetTexture ", StringComparison.Ordinal)));
        Assert.Same(texture.Surface, dx8.AppliedTextures[0]);
    }
}
