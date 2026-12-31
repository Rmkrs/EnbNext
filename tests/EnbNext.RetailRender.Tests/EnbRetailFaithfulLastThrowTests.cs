using System.Buffers.Binary;
using System.Text.RegularExpressions;

namespace EnbNext.RetailRender.Tests;

/// <summary>The two DX8 paths that threw now do what retail does: the sorting pair's staging draw 00925070 and
/// 0093B510's second caps path.</summary>
// The dynamic buffers and their cursors are process globals, as in retail.
[Collection("RetailRenderStatics")]
public sealed class EnbRetailFaithfulLastThrowTests
{
    private static (EnbDX8Wrapper Dx8, RecordingDX8Device Device) Fresh()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.GpuCapacity = 5000;
        EnbDynamicIBAccess.GpuCursor = 0;
        EnbDynamicIBAccess.GpuInUse = false;
        EnbDynamicIBAccess.StagingBuffer = null;
        EnbDynamicIBAccess.StagingCapacity = 0;
        EnbDynamicIBAccess.StagingCursor = 0;
        var device = new RecordingDX8Device();
        return (new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }, device);
    }

    private static (EnbDX8Wrapper Dx8, RecordingDX8Device Device) BoundSorting(ushort[] indices)
    {
        var (dx8, device) = Fresh();
        var vb = EnbVertexBufferClass.CreateSorting(8);
        for (int i = 0; i < vb.SystemVertices!.Length; i++) vb.SystemVertices[i] = (byte)(i / 0x2C + 1);
        var ib = EnbIndexBufferClass.CreateSorting((ushort)indices.Length);
        indices.CopyTo(ib.SystemIndices!, 0);
        dx8.SetVertexBuffer(vb, 0);
        dx8.SetIndexBuffer(ib, 0);
        return (dx8, device);
    }

    [Fact]
    public void SortingPairsDrawThroughTheStagingPath()
    {
        var (dx8, device) = BoundSorting([0, 3, 4, 5, 9, 9]);
        dx8.DrawTriangleList(1, 1, 3, 3);
        // Vertices 3..5 copied to the GPU ring's first three slots.
        var vertices = ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Bytes;
        Assert.Equal(4, vertices[0]);
        Assert.Equal(5, vertices[0x2C]);
        Assert.Equal(6, vertices[2 * 0x2C + 0x2B]);
        // Indices 1..3 of the bound IB less minVertex.
        var indices = ((RecordingDX8Device.Buffer)EnbDynamicIBAccess.GpuBuffer!.DeviceBuffer!).Bytes;
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(indices));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(indices.AsSpan(2)));
        Assert.Equal(2, BinaryPrimitives.ReadUInt16LittleEndian(indices.AsSpan(4)));
        Assert.Contains("SetStreamSource 0 44", device.Calls);
        Assert.Contains("SetIndices 0", device.Calls);
        Assert.Equal("DrawIndexedPrimitive 4 0 3 0 1", device.Calls[^1]);
        // Both accesses retired: the cursors moved past their ranges.
        Assert.Equal(3, EnbDynamicVBAccess.GpuCursor);
        Assert.Equal(3, EnbDynamicIBAccess.GpuCursor);
        Assert.False(EnbDynamicVBAccess.GpuInUse);
        Assert.False(EnbDynamicIBAccess.GpuInUse);
    }

    [Fact]
    public void AStagedStripCopiesPrimitivesPlusTwoIndicesAndDrawsAList()
    {
        var (dx8, device) = BoundSorting([0, 1, 2, 3, 4, 5]);
        dx8.DrawTriangleStrip(0, 2, 0, 4);
        Assert.Equal(4, EnbDynamicIBAccess.GpuCursor);
        Assert.Equal("DrawIndexedPrimitive 4 0 4 0 2", device.Calls[^1]);
    }

    [Fact]
    public void AMixedPairDrawsNothing()
    {
        var (dx8, device) = Fresh();
        dx8.SetVertexBuffer(EnbVertexBufferClass.CreateSorting(4), 0);
        dx8.SetIndexBuffer(new RecordingDX8Device.Buffer(8), 0);
        dx8.DrawTriangleList(0, 1, 0, 3);
        Assert.DoesNotContain(device.Calls, call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
    }

    private const uint Texturing = 0x10000, Gradient1 = 1u << 10, ColourFuncModulate = 2u << 20;

    private static string? Stage(RecordingDX8Device device, int stage, uint type)
        => device.Calls.LastOrDefault(call => call.StartsWith($"SetTextureStageState {stage} {type:X} ", StringComparison.Ordinal));

    private static (RecordingDX8Device Device, EnbDX8Wrapper Wrapper) SecondPath()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(textureOpCaps: uint.MaxValue), ForceShader = false };
        wrapper.Caps!.VendorClass = 7; wrapper.Caps.DeviceIndex = 2;
        return (device, wrapper);
    }

    [Fact]
    public void SecondCapsPathMovesStageZerosOpsToStageTwo()
    {
        var (device, wrapper) = SecondPath();
        wrapper.SetShader(Texturing | Gradient1 | ColourFuncModulate);
        wrapper.ApplyDirtyState();
        // Stage 0 selects the texture; stage 2 takes the MODULATE of CURRENT and DIFFUSE.
        Assert.Equal("SetTextureStageState 0 1 2", Stage(device, 0, 1));
        Assert.Equal("SetTextureStageState 2 1 4", Stage(device, 2, 1));
        Assert.Equal("SetTextureStageState 2 2 1", Stage(device, 2, 2));
        Assert.Equal("SetTextureStageState 2 3 0", Stage(device, 2, 3));
        Assert.Equal("SetTextureStageState 2 4 4", Stage(device, 2, 4));
        Assert.Equal("SetTextureStageState 2 B 0", Stage(device, 2, 0xB));
        Assert.Contains("SetTexture 2", device.Calls);
        Assert.Equal("SetTextureStageState 1 1 4", Stage(device, 1, 1));
        // 00BBB034 set: the next apply sends every group.
        Assert.True(wrapper.ForceShader);
    }

    [Fact]
    public void SecondCapsPathFollowsANormalStageZeroWithStageTwoDisabled()
    {
        var (device, wrapper) = SecondPath();
        wrapper.SetShader(Texturing);
        wrapper.ApplyDirtyState();
        Assert.Equal("SetTextureStageState 0 1 2", Stage(device, 0, 1));
        Assert.Equal("SetTextureStageState 2 1 1", Stage(device, 2, 1));
        Assert.Equal("SetTextureStageState 2 4 1", Stage(device, 2, 4));
        Assert.Equal("SetTextureStageState 2 B 0", Stage(device, 2, 0xB));
        Assert.Contains("SetTexture 2", device.Calls);
        Assert.False(wrapper.ForceShader);
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "EnbNext.slnx"))) return dir.FullName;
        throw new InvalidOperationException("No folder holding EnbNext.slnx above the test assembly.");
    }

    // Each throw in src that names an address of retail is a check on the data of the installed client.exe (no file,
    // sha256, PE section): none is the port's own where retail continues.
    private static readonly Regex RvaThrow = new(@"throw new [A-Za-z]+Exception\(.*\b00[0-9a-f]{6}\b", RegexOptions.IgnoreCase);
    private static readonly string[] RetailDataChecks = ["no installed client.exe", "(sha256)", "no PE section"];

    [Fact]
    public void EveryRvaThrowLeftChecksRetailData()
    {
        var src = Path.Combine(RepositoryRoot(), "src");
        var offenders = new List<string>();
        int seen = 0;
        foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal)) continue;
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                if (!RvaThrow.IsMatch(lines[i])) continue;
                seen++;
                if (RetailDataChecks.Any(check => lines[i].Contains(check, StringComparison.Ordinal))) continue;
                offenders.Add($"{Path.GetRelativePath(src, file)}:{i + 1}: {lines[i].Trim()}");
            }
        }
        Assert.True(seen > 0, "the grep found no throw at all: the pattern or the source root is wrong");
        Assert.Empty(offenders);
    }

    [Fact]
    public void AnOwnThrowIsFound()
    {
        Assert.Matches(RvaThrow, "throw new InvalidOperationException(\"00995960: unset slot\");");
    }
}
