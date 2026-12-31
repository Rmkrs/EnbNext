namespace EnbNext.Net7.Tests;

/// <summary>The device holds a reference to the texture on a stage, as D3D8 does: the GL texture goes with the last one.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStageTextureReferenceTests
{
    [Fact]
    public void A_released_texture_lives_until_its_stage_is_cleared()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Assert.Equal(0, device.CreateTexture(4, 4, 1, 0, 21, 1, out var texture));
            device.SetTexture(0, texture);
            device.SetTexture(0, texture);
            Assert.Equal(1u, texture!.Release());
            Assert.DoesNotContain("DeleteTexture 1", EnbOpenGlDX8DeviceTests.Calls);
            device.SetTexture(0, null);
            Assert.Contains("DeleteTexture 1", EnbOpenGlDX8DeviceTests.Calls);
        });
}
