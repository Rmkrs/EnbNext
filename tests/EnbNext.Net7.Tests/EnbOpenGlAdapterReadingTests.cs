using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What reading the whole GL adapter found.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlAdapterReadingTests
{
    private const int InvalidCall = unchecked((int)0x8876086C);
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;
    // vs.1.1: mov oPos, v0; v0 is FLOAT4.
    internal static readonly uint[] Declaration = [0x20000000, 0x40030000, 0xFFFFFFFF];
    internal static readonly uint[] Function = [0xFFFE0101, 0x00000001, 0xC00F0000, 0x90E40000, 0x0000FFFF];
    internal static byte[] Bytes(params uint[] tokens) => MemoryMarshal.AsBytes<uint>(tokens).ToArray();

    [Fact]
    public void A_deleted_current_shader_leaves_the_adapters_program_bound()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((_, gl) =>
        {
            var device = new EnbOpenGlDX8Device(gl, 10, 11, 12, fixedProgram: 99);
            Assert.Equal(0, device.CreateVertexShader(Declaration, Bytes(Function), out uint current, 0));
            Assert.Equal(0, device.CreateVertexShader(Declaration, Bytes(Function), out uint other, 0));
            device.SetVertexShader(current);
            int program = device.CurrentVertexShader!.Program;
            Calls.Clear();
            device.DeleteVertexShader(other);
            Assert.DoesNotContain(Calls, c => c.StartsWith("UseProgram", StringComparison.Ordinal));
            Calls.Clear();
            device.DeleteVertexShader(current);
            Assert.Equal(["UseProgram 99", $"DeleteProgram {program}"], Calls);
            Assert.Null(device.CurrentVertexShader);
        });

    [Fact]
    public void Constants_past_the_registers_are_refused()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            Vector4[] two = [new(1), new(2)];
            device.SetVertexShaderConstant(94, two);
            Assert.Equal((two[0], two[1]), (device.VertexShaderConstants[94], device.VertexShaderConstants[95]));
            device.SetVertexShaderConstant(95, [new(3), new(4)]);
            device.SetVertexShaderConstant(96, two);
            device.SetVertexShaderConstant(-1, two);
            device.SetVertexShaderConstant(int.MaxValue, two);
            Assert.Equal(two[1], device.VertexShaderConstants[95]);
            Assert.Equal(Vector4.Zero, device.VertexShaderConstants[0]);
            device.SetPixelShaderConstant(6, two);
            device.SetPixelShaderConstant(7, [new(3), new(4)]);
            Assert.Equal(two[1], device.PixelShaderConstants[7]);
        });

    [Fact]
    public void A_shader_that_is_cut_off_or_names_a_constant_there_is_not_is_refused()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            uint Const(uint address, uint count) => 0x80000000 | count << 25 | address;
            int Create(uint[] declaration, uint[] function) => device.CreateVertexShader(declaration, Bytes(function), out _, 0);
            Assert.Equal(0, Create([0x20000000, 0x40030000, Const(95, 1), 0, 0, 0, 0, 0xFFFFFFFF], Function));
            Assert.Equal(InvalidCall, Create([0x20000000, 0x40030000, Const(96, 1), 0, 0, 0, 0, 0xFFFFFFFF], Function));
            Assert.Equal(InvalidCall, Create([0x20000000, 0x40030000, Const(95, 2), 0, 0, 0, 0, 0, 0, 0, 0, 0xFFFFFFFF], Function));
            Assert.Equal(InvalidCall, Create([0x20000000, 0x40030000, Const(0, 1), 0, 0, 0], Function));
            Assert.Equal(InvalidCall, Create([0x20000000, 0x40030000, Const(0, 1), 0, 0, 0, 0], Function));
            for (int length = 0; length < Function.Length; length++) Assert.Equal(InvalidCall, Create(Declaration, Function[..length]));
        });

    /// <summary>A power of 0: 1 where the normal looks at the half vector, and nothing beside it or behind.</summary>
    [Theory]
    [InlineData(0.6f, 1f)]
    [InlineData(-0.8f, 0f)]
    [InlineData(-0.9f, 0f)]
    public void A_specular_power_of_0(float eyeZ, float expected)
    {
        // The light is 37 degrees off the normal; with the eye at z -0.8 the half vector is at a right angle to it.
        var lights = new EnbOpenGlDX8Lighting.LightSet();
        lights.Add(new EnbDX8Light { Type = 3, Direction = new(-0.6f, 0, -0.8f), Specular = Vector4.One });
        var state = new EnbOpenGlDX8Lighting.State(true, true, true, false, true, 0, 0, 0, 0, default, new EnbDX8Material { Specular = Vector4.One }, lights,
            new Vector3(0.6f, 0, eyeZ), false, false);
        var (_, specular) = EnbOpenGlDX8Lighting.Evaluate(state, Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector4.Zero);
        Assert.Equal(expected, specular.X);
    }

    /// <summary>A texture on its way when the host ends, on either list, goes with the host: the next one neither loads nor uploads it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void A_texture_that_loads_while_the_host_ends_goes_with_it(bool copied)
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((_, gl) =>
        {
            var files = new EnbRetailStaticMeshesTests.Files("a.tga", Tga());
            try
            {
                Assert.True(EnbRetailHost.Start(gl, files, EnbOneRetailHostTests.ClientExecutable, null, 640, 480), EnbRetailHost.Diagnostic);
                // The loader stands still, so the task stays where it is put.
                EnbTextureLoader.LoaderThread.Running = false;
                EnbTextureLoader.LoaderThread.Handle!.Join();
                var texture = EnbRetailHost.Current!.Assets.GetTexture("a.tga", 0, 0, false)!;
                EnbTextureLoader.RequestBackground(texture);
                Assert.False(EnbTextureLoader.ToLoader.IsEmpty);
                var task = texture.BackgroundTask!;
                int name = ((EnbOpenGlDX8Texture)task.D3DTexture!).Name;
                if (copied)
                {
                    Assert.Same(task, EnbTextureLoader.ToLoader.PopFront());
                    task.Copy();
                    EnbTextureLoader.ToDevice.AppendTail(task);
                }
                Calls.Clear();
                EnbRetailHost.Stop();
                Assert.True(EnbTextureLoader.ToLoader.IsEmpty && EnbTextureLoader.ToDevice.IsEmpty);
                Assert.Null(texture.BackgroundTask);
                Assert.Contains($"DeleteTexture {name}", Calls);

                Assert.True(EnbRetailHost.Start(gl, files, EnbOneRetailHostTests.ClientExecutable, null, 640, 480), EnbRetailHost.Diagnostic);
                Calls.Clear();
                EnbTextureLoader.Update(null);
                Assert.DoesNotContain(Calls, c => c.StartsWith("Tex", StringComparison.Ordinal) || c.StartsWith("BindTexture", StringComparison.Ordinal));
            }
            finally
            {
                EnbRetailHost.Stop();
            }
        });

    // Holds the loader's thread in its first file until the asset manager is gone, as it is when the host ends (Assets.Destroy).
    private sealed class HeldFiles : IEnbFileFactory
    {
        internal readonly ManualResetEventSlim Inside = new();
        public IEnbFileClass? GetFile(string name)
        {
            if (Thread.CurrentThread.Name == "Texture loader thread")
            {
                Inside.Set();
                SpinWait.SpinUntil(() => EnbW3DAssetManager.Instance is null);
            }
            return name.EndsWith(".tga", StringComparison.OrdinalIgnoreCase) ? new EnbRetailStaticMeshesTests.Files(name, Tga()).GetFile(name) : null;
        }
        public void ReturnFile(IEnbFileClass file) { }
    }

    /// <summary>The host ends while the loader's thread is in a file and has more to do: the thread reads on without the asset manager,
    /// as retail's does with its global factory 00BC77DC, and has ended before the tasks go.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void The_host_ends_while_the_loader_is_busy()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((_, gl) =>
        {
            try
            {
                for (int round = 0; round < 20; round++)
                {
                    var files = new HeldFiles();
                    EnbGameFiles.StartOver();
                    EnbGameFiles.Start(files); // as the client does
                    Assert.True(EnbRetailHost.Start(gl, files, EnbOneRetailHostTests.ClientExecutable, null, 640, 480), EnbRetailHost.Diagnostic);
                    var loader = EnbTextureLoader.LoaderThread.Handle!;
                    // Compressed ones are asked for twice, as .dds and as .tga: the second time the manager is gone.
                    var textures = new List<EnbTextureClass>();
                    for (int i = 0; i < 1 + round * 2; i++)
                    {
                        var texture = EnbRetailHost.Current!.Assets.GetTexture($"a{i}.tga", 0, 0, true)!;
                        EnbTextureLoader.RequestBackground(texture);
                        textures.Add(texture);
                    }
                    var tasks = textures.ConvertAll(t => t.BackgroundTask!);
                    files.Inside.Wait();
                    EnbRetailHost.Stop();
                    Assert.False(loader.IsAlive);
                    Assert.True(EnbTextureLoader.ToLoader.IsEmpty && EnbTextureLoader.ToDevice.IsEmpty);
                    Assert.All(textures, t => Assert.Null(t.BackgroundTask));
                    Assert.All(tasks, t => Assert.Null(t.Failure));
                    Assert.Contains(tasks, t => t.State == 2);
                }
            }
            finally
            {
                EnbRetailHost.Stop();
                EnbGameFiles.StartOver();
            }
        });

    private sealed class Unreadable : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => name.EndsWith(".tga", StringComparison.Ordinal) ? throw new IOException("the disk is gone") : null;
        public void ReturnFile(IEnbFileClass file) { }
    }

    /// <summary>A file that cannot be read leaves the loader's lock free: every later request would wait for it for ever.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void A_file_that_throws_leaves_no_lock_behind()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((_, gl) =>
        {
            try
            {
                Assert.True(EnbRetailHost.Start(gl, new Unreadable(), EnbOneRetailHostTests.ClientExecutable, null, 640, 480), EnbRetailHost.Diagnostic);
                var texture = EnbRetailHost.Current!.Assets.GetTexture("a.tga", 0, 0, false)!;
                Assert.Throws<IOException>(() => EnbTextureLoader.RequestBackground(texture));
                Assert.Equal(0, EnbTextureLoader.UpdateLock);
            }
            finally
            {
                EnbTextureLoader.UpdateLock = 0;
                EnbRetailHost.Stop();
            }
        });

    // 4 x 4, 32 bits, top row first.
    internal static byte[] Tga()
    {
        var bytes = new byte[18 + 4 * 4 * 4];
        bytes[2] = 2; bytes[12] = 4; bytes[14] = 4; bytes[16] = 32; bytes[17] = 0x28;
        bytes.AsSpan(18).Fill(0xFF);
        return bytes;
    }
}

/// <summary>The same on the graphics card.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbOpenGlAdapterReadingRealDriverTests(EnbRealDriver driver)
{
    /// <summary>GLSL's own light against the C# one, the power 0 and the half vector on both sides of the vertex.</summary>
    [RealDriverFact]
    public void A_specular_power_of_0_lights_only_what_looks_at_the_half_vector()
        => driver.Run(s =>
        {
            const uint Fvf = EnbRealScene.Xyz | EnbRealScene.Normal;
            s.State(0x89, 1); s.State(0x8B, 0); s.State(0x8D, 0); s.State(0x1D, 1);
            s.Device.SetMaterial(new EnbDX8Material { Diffuse = new(0, 0, 0, 1f), Specular = new(1f, 0.5f, 0.25f, 1f), Power = 0f });
            s.Device.LightEnable(0, true);
            void Quad(int x, Vector3 normal, Vector3 toLight)
            {
                s.Device.SetLight(0, new EnbDX8Light { Type = 3, Specular = Vector4.One, Direction = -toLight });
                s.Quad(Fvf, s.At(x, 0, 0.5f) with { Normal = normal }, s.At(x + 8, 0, 0.5f) with { Normal = normal }, s.At(x, 8, 0.5f) with { Normal = normal }, s.At(x + 8, 8, 0.5f) with { Normal = normal });
            }
            s.State(0x8E, 0); // the eye straight before every vertex, towards -z
            Quad(0, new(0, 0, -1), new(0.6f, 0, -0.8f));
            // The normal looks away from the eye; the light is before it by a little, the half vector behind it.
            Quad(10, new(0, 0, 1), new(0.99f, 0, 0.141067f));
            var p = s.Window();
            p.Is(0xFFFF8040, 4, 4, "before", 1);
            p.Is(0xFF000000, 14, 4, "behind", 1);
        });

    /// <summary>A draw with an FVF after the current shader was deleted.</summary>
    [RealDriverFact]
    public void A_deleted_current_shader_leaves_a_program_to_draw_with()
        => driver.Run(s =>
        {
            Assert.Equal(0, s.Device.CreateVertexShader(EnbOpenGlAdapterReadingTests.Declaration, EnbOpenGlAdapterReadingTests.Bytes(EnbOpenGlAdapterReadingTests.Function), out uint handle, 0));
            s.Device.SetVertexShader(handle);
            s.Device.DeleteVertexShader(handle);
            s.Rect(0, 0, 8, 8, 0.5f, 0xFF00FF00);
            s.Window().Is(0xFF00FF00, 4, 4, "after the delete");
        });
}
