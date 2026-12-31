using EnbNext.Engine;
using EnbNext.RetailRender;
using System.Numerics;

namespace EnbNext.Net7.Tests;

/// <summary>EnbOpenGlSent: a draw gives GL what is another since the last one and nothing else, and everything after what the adapter does not know of.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlSentTests
{
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    private static List<string> Draw(EnbOpenGlDX8Device device)
    {
        Calls.Clear();
        device.DrawIndexedPrimitive(4, 0, 4, 0, 2);
        return [.. Calls];
    }

    private static void With(Action<EnbOpenGlDX8Device, EnbOpenGlDX8Texture> body) => EnbOpenGlDX8DeviceTests.WithDevice(device =>
    {
        var texture = device.MakeTexture(4, 4, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1);
        device.SetTexture(0, texture);
        device.SetViewport(new EnbDX8Viewport { Width = 640, Height = 480, MaxZ = 1f });
        EnbOpenGlDX8DeviceTests.ListDraw(device);
        body(device, texture);
    }, lightingLocation: 13, lightsLocation: 14, stagesLocation: 15);

    [Fact]
    public void The_same_draw_again_sends_the_draw_alone()
        => With((device, _) => Assert.Equal(["DrawElements 4 6 1403 0"], Draw(device)));

    [Fact]
    public void What_is_another_is_sent()
        => With((device, texture) =>
        {
            void Sends(string start, Action change)
            {
                change();
                Assert.Contains(Draw(device), c => c.StartsWith(start, StringComparison.Ordinal));
                Assert.Single(Draw(device));
            }
            Sends("UniformMatrix4fv 10 5", () => device.SetTransform(EnbOpenGlDX8Device.WorldTransform, Matrix4x4.CreateTranslation(5, 0, 0)));
            Assert.DoesNotContain(Calls, c => c.StartsWith("Uniform4fv", StringComparison.Ordinal));
            Sends("UniformMatrix4fv 12 6", () => device.SetTransform(EnbOpenGlDX8Device.ProjectionTransform, Matrix4x4.CreateTranslation(6, 0, 0)));
            // All that the lighting is made of.
            Sends("Uniform4fv 13", () => device.SetTransform(EnbOpenGlDX8Device.ViewTransform, Matrix4x4.CreateTranslation(7, 0, 0)));
            Sends("Uniform4fv 13", () => device.SetMaterial(new EnbDX8Material { Diffuse = Vector4.One }));
            Sends("Uniform4fv 13", () => device.SetRenderState(0x8B, 0xFF336699));
            Sends("Uniform4fv 13", () => device.SetRenderState(0x89, 0));
            Sends("Uniform4fv 14", () => device.LightEnable(1, true));
            Sends("Uniform4fv 14", () => device.SetLight(1, new EnbDX8Light { Type = 3, Range = 9f, Direction = Vector3.UnitZ }));
            Sends("Uniform4fv 13", () => device.SetVertexShader(0x152));
            Sends("VertexAttribPointer 2", () => { device.SetVertexShader(0x112); Draw(device); device.SetVertexShader(0x152); });
            Sends($"Uniform4fv {EnbOpenGlDX8DeviceTests.PixelLocation} ", () => device.SetRenderState(0x18, 7));
            Sends("Uniform4fv 15", () => device.SetTextureStageState(0, 1, 7));
            Sends("TexParameteri 2802 812F", () => device.SetTextureStageState(0, 13, 3));
            Sends("TexParameteri 2803 812F", () => device.SetTextureStageState(0, 14, 3));
            Sends("TexParameteri 2800 2601", () => device.SetTextureStageState(0, 16, 2));
            Sends("TexParameteri 2801 2601", () => device.SetTextureStageState(0, 17, 2));
            Sends("BindTexture DE1", () => device.SetTexture(0, device.MakeTexture(4, 4, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1)));
            // The first one still has its own states.
            device.SetTextureStageState(0, 13, 1);
            device.SetTexture(0, texture);
            Assert.Contains("TexParameteri 2802 2901", Draw(device));
        });

    [Fact]
    public void A_texture_that_is_written_is_bound_for_the_next_draw()
        => With((device, texture) =>
        {
            var other = device.MakeTexture(4, 4, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1);
            Assert.Contains($"BindTexture DE1 {texture.Name}", Draw(device));
            other.LockRect(0);
            other.UnlockRect(0);
            Assert.Contains($"BindTexture DE1 {texture.Name}", Draw(device));
            other.Release();
            Assert.Contains($"BindTexture DE1 {texture.Name}", Draw(device));
        });

    [Fact]
    public void A_buffer_that_is_written_or_goes_leaves_the_draw_its_own()
        => With((device, _) =>
        {
            var other = device.CreateIndexBuffer(64, 0, 101, 0);
            Assert.Contains("BindBuffer 8893 3", Draw(device)); // 1 is the texture
            other.Lock(0, 0, 0)[0] = 7;
            other.Unlock();
            Assert.Contains("BindBuffer 8893 3", Draw(device));
            ((EnbOpenGlDX8Device.Buffer)other).Release();
            var calls = Draw(device);
            Assert.Contains("BindBuffer 8893 3", calls);
            Assert.Contains("BindBuffer 8892 2", calls);
            Assert.Contains(calls, c => c.StartsWith("VertexAttribPointer 0", StringComparison.Ordinal));
        });

    /// <summary>The same four numbers are another viewport on another target: the supersampled picture has two samples to each side of a pixel, a texture one.</summary>
    [Fact]
    public void A_viewport_is_sent_also_when_its_numbers_are_the_same()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            var viewport = new EnbDX8Viewport { Width = 64, Height = 64, MaxZ = 1f };
            const int Large = 77;
            gl.SupersamplingFramebuffer = Large;
            gl.BindFramebuffer(0x8D40, Large);
            Calls.Clear();
            device.SetViewport(viewport);
            Assert.Equal("Viewport 0 0 128 128", Calls.Single(c => c.StartsWith("Viewport", StringComparison.Ordinal)));
            Assert.Equal(0, device.CreateTexture(64, 64, 1, 1, EnbOpenGlDX8Texture.A8R8G8B8, 0, out var texture));
            Calls.Clear();
            device.SetRenderTarget(((EnbOpenGlDX8Texture)texture!).GetSurfaceLevel(0), null);
            Assert.Equal("Viewport 0 0 64 64", Calls.Last(c => c.StartsWith("Viewport", StringComparison.Ordinal)));
            Calls.Clear();
            device.SetRenderTarget(device.GetBackBuffer(0, 0)!, null);
            device.SetViewport(viewport);
            Assert.Equal("Viewport 0 0 128 128", Calls.Last(c => c.StartsWith("Viewport", StringComparison.Ordinal)));
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void After_what_the_adapter_does_not_know_and_after_each_picture_everything_is_sent(bool picture)
        => With((device, _) =>
        {
            device.ResyncGlState();
            var all = Draw(device);
            Assert.True(all.Count > 20, string.Join("\n", all));
            Assert.Single(Draw(device));
            Calls.Clear();
            if (picture) device.Present(); else device.ResyncGlState();
            Assert.Equal(picture ? 0 : 1, Calls.Count(c => c.StartsWith("Viewport", StringComparison.Ordinal)));
            Assert.Equal(all, Draw(device));
        });
}
