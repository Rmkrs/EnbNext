using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>On the card: many draws one behind the other, each with something else changed since the last, are the same picture whether the
/// adapter gives GL everything for each draw or only what is another (EnbOpenGlSent).</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed unsafe class EnbOpenGlSentDriverTests(EnbRealDriver driver)
{
    // vs.1.1: mov oPos, v0; mov oD0, v1; v0 is a FLOAT4 and v1 a D3DCOLOR.
    private static readonly uint[] Declaration = [0x20000000, 0x40030000, 0x40040001, 0xFFFFFFFF];
    private static readonly byte[] Function = MemoryMarshal.AsBytes<uint>([0xFFFE0101, 0x01, 0xC00F0000, 0x90E40000, 0x01, 0xD00F0000, 0x90E40001, 0x0000FFFF]).ToArray();

    [RealDriverTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Many_draws_are_the_same_picture(int seed)
    {
        byte[] all = [], few = [];
        driver.Run(s => all = Draw(s, seed, true));
        driver.Run(s => few = Draw(s, seed, false));
        int colours = MemoryMarshal.Cast<byte, uint>(all).ToArray().Distinct().Count();
        Assert.True(colours > 200, $"only {colours} colours");
        int other = all.AsSpan().CommonPrefixLength(few);
        Assert.True(other == all.Length, $"the first byte that is another: {other} of {all.Length}");
    }

    private static byte[] Draw(EnbRealScene s, int seed, bool everything)
    {
        var random = new Random(seed);
        var device = s.Device;
        uint Colour() => (uint)random.Next() | 0x80000000;
        float Unit() => random.NextSingle();
        const uint Lit = EnbRealScene.Xyz | EnbRealScene.Normal | EnbRealScene.Tex1, Two = EnbRealScene.Plain - EnbRealScene.Tex1 + EnbRealScene.Tex2;
        uint[] kinds = [EnbRealScene.Plain, Lit, EnbRealScene.Xyz | EnbRealScene.Diffuse, Two];
        int[] strides = new int[kinds.Length];
        var vertices = new IEnbDX8VertexBuffer[kinds.Length];
        byte[] Corners(uint fvf)
        {
            var list = new RealVertex[16];
            for (int i = 0; i < list.Length; i++)
                list[i] = new RealVertex((i & 1) - .5f, .5f - (i >> 1 & 1), .5f, Colour(), Colour(), i & 1, i >> 1 & 1) { Normal = -Vector3.UnitZ, U1 = Unit(), V1 = Unit() };
            return EnbRealScene.Pack(fvf, list);
        }
        void Write(int kind)
        {
            var bytes = Corners(kinds[kind]);
            strides[kind] = bytes.Length / 16;
            vertices[kind] ??= device.CreateVertexBuffer(bytes.Length, 0x200, 0, 0);
            bytes.CopyTo(vertices[kind].Lock(0, 0, 0x2000));
            vertices[kind].Unlock();
        }
        for (int i = 0; i < kinds.Length; i++) Write(i);
        var indices = new IEnbDX8IndexBuffer[2];
        for (int i = 0; i < 2; i++)
        {
            indices[i] = device.CreateIndexBuffer(24, 0, 101, 0);
            MemoryMarshal.AsBytes<ushort>(i == 0 ? [0, 1, 2, 2, 1, 3, 4, 5, 6, 6, 5, 7] : [4, 5, 6, 6, 5, 7, 0, 1, 2, 2, 1, 3]).CopyTo(indices[i].Lock(0, 0, 0));
            indices[i].Unlock();
        }
        void Fill(EnbOpenGlDX8Texture texture)
        {
            random.NextBytes(texture.LockRect(0));
            texture.UnlockRect(0);
        }
        EnbOpenGlDX8Texture Texture()
        {
            var texture = device.MakeTexture(8, 8, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1);
            Fill(texture);
            return texture;
        }
        var textures = new[] { Texture(), Texture(), Texture() };
        uint shader = device.CreateVertexShader(Declaration, Function, 0);
        var own = device.CreateVertexBuffer(4 * 20, 0, 0, 0);
        for (int i = 0; i < 4; i++)
        {
            MemoryMarshal.Write(own.Lock(i * 20, 16, 0), new Vector4((i & 1) * .3f, .3f - (i >> 1 & 1) * .3f, .5f, 1f));
            own.Unlock();
            MemoryMarshal.Write(own.Lock(i * 20 + 16, 4, 0), Colour());
            own.Unlock();
        }
        int kind = 0;
        for (int n = 0; n < 600; n++)
        {
            switch (random.Next(20))
            {
                case 0: kind = random.Next(kinds.Length); break;
                case 1: device.SetTexture(random.Next(2), random.Next(5) == 0 ? null : textures[random.Next(3)]); break;
                case 2: device.SetTextureStageState(random.Next(2), 1, random.Next(5) switch { 0 => 1u, 1 => 2u, 2 => 4u, 3 => 5u, _ => 7u }); break;
                case 3: device.SetTextureStageState(random.Next(2), (uint)random.Next(2, 4), (uint)random.Next(4)); break;
                case 4: device.SetTextureStageState(random.Next(2), (uint)random.Next(13, 15), (uint)random.Next(1, 4)); break;
                case 5: device.SetTextureStageState(random.Next(2), (uint)random.Next(16, 18), (uint)random.Next(1, 3)); break;
                case 6: device.SetMaterial(new EnbDX8Material { Diffuse = new(Unit(), Unit(), Unit(), 1f), Ambient = new(Unit(), Unit(), Unit(), 1f), Emissive = new(Unit() * .2f, 0f, 0f, 1f) }); break;
                case 7: device.SetLight(random.Next(2), new EnbDX8Light { Type = 3, Diffuse = new(Unit(), Unit(), Unit(), 1f), Direction = new(Unit() - .5f, Unit() - .5f, 1f) }); break;
                case 8: device.LightEnable(random.Next(2), random.Next(3) != 0); break;
                case 9: device.SetRenderState(0x89, (uint)random.Next(2)); break;
                case 10: device.SetRenderState(0x8B, Colour()); break;
                case 11:
                    device.SetRenderState(0x1B, (uint)random.Next(2));
                    device.SetRenderState(0x13, 5);
                    device.SetRenderState(0x14, 6);
                    break;
                case 12: device.SetRenderState(0x3C, Colour()); break;
                case 13: device.SetTransform(EnbOpenGlDX8Device.ViewTransform, Matrix4x4.CreateTranslation(Unit() * .2f, Unit() * .2f, 0f)); break;
                case 14:
                    int w = random.Next(100, s.Width), h = random.Next(100, s.Height);
                    device.SetViewport(new EnbDX8Viewport { X = (uint)(s.Width - w), Y = (uint)(s.Height - h), Width = (uint)w, Height = (uint)h, MaxZ = 1f });
                    break;
                case 15: Write(random.Next(kinds.Length)); break;
                case 16: Fill(textures[random.Next(3)]); break;
                case 17:
                    int which = random.Next(3);
                    var old = textures[which];
                    for (int stage = 0; stage < 2; stage++) if (ReferenceEquals(device.StageTexture(stage), old)) device.SetTexture(stage, null);
                    old.Release();
                    textures[which] = Texture();
                    break;
                case 18:
                    if (everything) device.ForgetSent();
                    device.SetVertexShader(shader);
                    device.SetStreamSource(0, own, 20);
                    device.SetIndices(indices[0], 0);
                    device.DrawIndexedPrimitive(4, 0, 4, 0, 2);
                    break;
                case 19: device.SetTextureStageState(0, 24, (uint)random.Next(2) * 2); device.SetTransform(16, Matrix4x4.CreateScale(1f + Unit())); break;
            }
            device.SetVertexShader(kinds[kind]);
            device.SetStreamSource(0, vertices[kind], strides[kind]);
            device.SetIndices(indices[random.Next(2)], random.Next(3) * 4);
            device.SetTransform(EnbOpenGlDX8Device.WorldTransform, Matrix4x4.CreateScale(.1f + Unit() * .3f) * Matrix4x4.CreateTranslation(Unit() * 1.8f - .9f, Unit() * 1.8f - .9f, 0f));
            device.SetRenderState(0x7, 0);
            if (everything) device.ForgetSent();
            device.DrawIndexedPrimitive(4, 0, 4, random.Next(2) * 6, 2);
        }
        s.CheckErrors("the draws");
        var pixels = new byte[s.Width * s.Height * 4];
        fixed (byte* p = pixels) s.Gl.ReadPixels(0, 0, s.Width, s.Height, 0x1908, 0x1401, p);
        return pixels;
    }
}
