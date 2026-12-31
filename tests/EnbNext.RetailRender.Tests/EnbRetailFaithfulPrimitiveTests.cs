using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>The particle / point group / line / ring / sphere rows do what retail does: a plain read where retail reads
/// through (iii), the frame's or heap's unwritten byte as 0 (i-unset), a mode the switch does not handle falling through
/// (i-fall).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRetailFaithfulPrimitiveTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();

    public EnbRetailFaithfulPrimitiveTests()
    {
        var dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = dx8 };
        EnbVertexMaterialPresets.Init();
    }

    public void Dispose()
    {
        EnbVertexMaterialPresets.Release();
        EnbW3DAssetManager.Instance = _saved;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
    }

    private static byte[] Le(params int[] v) => v.SelectMany(BitConverter.GetBytes).ToArray();

    /// <summary>iii: 00914F20's strdup reads a null name and faults there; no custom exception.</summary>
    [Fact]
    public void ANullNameFaultsOnTheRead()
    {
        var d = new EnbParticleEmitterDefinition();
        Assert.Throws<NullReferenceException>(() => d.SetName(null!));
    }

    /// <summary>i-unset: 009154F0's text without a NUL is taken whole (the malloc'd byte past it as 0).</summary>
    [Fact]
    public void UserTextWithoutANulIsTakenWhole()
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x502, [.. Le(9, 3, 0), (byte)'a', (byte)'b', (byte)'c'])));
        var d = new EnbParticleEmitterDefinition();
        Assert.Equal(0, d.LoadUserData(loader));
        Assert.Equal("abc", d.UserString);
    }

    /// <summary>i-unset: 00915460's 16-byte name without a NUL is taken whole (the frame byte past auStack_10 as 0).</summary>
    [Fact]
    public void AHeaderNameWithoutANulIsTakenWhole()
    {
        var name = "ABCDEFGHIJKLMNOP"u8.ToArray();
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x501, [.. Le(0x20000), .. name])));
        var d = new EnbParticleEmitterDefinition();
        Assert.Equal(0, d.LoadHeader(loader));
        Assert.Equal("ABCDEFGHIJKLMNOP", d.Name);
    }

    /// <summary>i-fall: 009BEB20 with a mapping mode above 2 runs on (ChunkUs writes no u; the buffer keeps 0).</summary>
    [Fact]
    public void AMappingModeAboveTwoFallsThroughAndDraws()
    {
        var r = new EnbSegLineRendererClass { Width = 1f, Bits = 3u << 24, Shader = 0 };
        Vector3[] pts = [new(0f, 0f, 5f), new(1f, 0f, 5f)];
        r.Render(new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f }, 2, pts, new EnbSphereClass(), null);
        Assert.Single(_device.Calls, c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
    }
}
