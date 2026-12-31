using System.Diagnostics;
using System.Numerics;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>The time of a frame, and what a frame of the render objects that make their own vertices allocates.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbFrameTimeTests
{
    // The client objects on the adapter over GL functions that do nothing.
    private static void WithHost(Action<EnbRetailStaticMeshes> test)
    {
        var gl = new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve);
        var device = new EnbOpenGlDX8Device(gl, 10, 11, 12, 13, 14, 15, texTransformLocation: 20, texGenLocation: 21, texGenStateLocation: 22);
        using var host = new EnbRetailStaticMeshes(EnbOneRetailHostTests.Box, device);
        host.CreateDevice(new EnbOpenGlD3D8(gl, device), 640, 480, EnbMissingTexture.Load(EnbOneRetailHostTests.ClientExecutable));
        test(host);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_sync_time_is_the_clients_time_once_for_each_frame()
    {
        uint now = 70_000;
        EnbTimerOrigin.Reset(() => now);
        try
        {
            WithHost(host =>
            {
                (uint, uint) Times() => (host.Dx8.PreviousTextureClock, host.Dx8.TextureClock);
                now += 100;
                host.BeginClientFrame();
                Assert.Equal((0u, 100u), Times()); // since the client's start, not since the host's or the PC's
                now += 16;
                host.BeginClientFrame();
                Assert.Equal((100u, 116u), Times());
                // The pictures of the frame do not move it, however long they take.
                for (int i = 0; i < 2; i++)
                {
                    now += 5;
                    EnbWW3D.BeginRender(true, true, System.Numerics.Vector3.Zero, null);
                    EnbWW3D.EndRender(false);
                    Assert.Equal((100u, 116u), Times());
                }

                now += 6;
                host.BeginClientFrame();
                Assert.Equal((116u, 132u), Times());
            });
        }
        finally { EnbTimerOrigin.Reset(); }
    }

    private sealed class TreeHolder(EnbHTreeClass tree) : EnbRenderObjClass
    {
        public override EnbHTreeClass? GetHTree() => tree;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
    }

    private static EnbMeshClass SkinnedMesh()
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            VertexInfluences = [0, 0, 1], Bits = EnbMeshModelBits.Skin, BoxMin = -Vector3.One, BoxMax = Vector3.One, SphereRadius = 2f,
        };
        model.CurrentMaterial.UVArrays[0] = [new(0.25f, 0.5f), Vector2.UnitX, Vector2.UnitY];
        var pivot = new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M34 = -10 };
        var tree = new EnbHTreeClass().SetPivots([new EnbTestPivot { Transform = pivot }, new EnbTestPivot { Index = 1, Transform = pivot }]);
        return new EnbMeshClass { Model = model, Container = new TreeHolder(tree) };
    }

    /// <summary>A whole frame, BeginRender to EndRender, with each kind of mesh, in the scene of the main view (lights, culling, the
    /// projectors before it): nothing from the second frame on.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("rigid", 1)]
    [InlineData("skinned", 1)]
    [InlineData("rigid skinned", 2)]
    public void A_whole_frame_with_meshes_allocates_nothing_from_the_second_on(string kinds, int draws)
    {
        uint now = 1000;
        EnbTimerOrigin.Reset(() => now);
        try
        {
            WithHost(host =>
            {
                var scene = new EnbGameScene(false) { Ambient = new Vector3(0.1f) };
                scene.ProjectorManager!.DynamicProjectorsEnabled = true;
                foreach (string kind in kinds.Split(' '))
                {
                    EnbRenderObjClass mesh = kind switch
                    {
                        "rigid" => host.Create("BOX.BOX", "box.w3d", out string? diagnostic) ?? throw new InvalidOperationException(diagnostic),
                        _ => SkinnedMesh(),
                    };
                    scene.AddRenderObject(mesh);
                    mesh.SetTransform(new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M34 = -10 });
                }
                var camera = new EnbCameraClass();
                int drawn = 0;
                void Frame()
                {
                    now += 16;
                    host.BeginClientFrame();
                    camera.SetPosition(new Vector3(now % 32 * 0.01f, 0, 0));
                    scene.PreRenderProjectors(camera);
                    EnbWW3D.BeginRender(true, true, Vector3.Zero, null);
                    EnbWW3D.RenderScene(scene, camera, false, false, Vector3.Zero);
                    EnbWW3D.EndRender(true);
                    EnbPredictiveLodOptimizer.Clear();
                    drawn += host.Dx8.LastFrameStatistics[9];
                }
                Frame();
                Assert.Equal(draws, drawn);
                EnbAllocations.None(100, Frame);
                Assert.Equal(101 * draws, drawn);
                scene.RemoveAllRenderObjects();
            });
        }
        finally { EnbTimerOrigin.Reset(); }
    }

    private sealed class ModelState(EnbRenderObjClass model) : EnbRenderStateClass(null, 99, -1, 0)
    {
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override EnbRenderObjClass GetRenderObj() => model;
    }

    /// <summary>The same with a caster that moves and throws its shadow: the draw into its target before the frame and the
    /// projector's pass on the ground.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData((byte)0x58)] // the ground in the static culling system
    [InlineData((byte)0x48)] // and in the dynamic one
    public void A_frame_with_a_shadow_allocates_nothing(byte ground)
    {
        uint now = 1000;
        EnbTimerOrigin.Reset(() => now);
        try
        {
            WithHost(host =>
            {
                EnbRslRenderObjClass Object(byte flags)
                {
                    var mesh = host.Create("BOX.BOX", "box.w3d", out string? diagnostic) ?? throw new InvalidOperationException(diagnostic);
                    var made = new EnbRslRenderObjClass(flags) { CurrentState = new ModelState(mesh) };
                    made.SetModel(mesh);
                    return made;
                }
                static EnbMatrix3D At(float x, float z, float scale) => new() { M12 = scale, M14 = x, M23 = scale, M31 = scale, M34 = z };
                var scene = new EnbGameScene(false) { Ambient = new Vector3(0.1f) };
                scene.ProjectorManager!.DynamicProjectorsEnabled = true;
                scene.ProjectorManager.SetLightDirection(new Vector3(-0.8f, 0, -0.6f));
                EnbRslRenderObjClass caster = Object(0x28), receiver = Object(ground);
                scene.AddRenderObject(receiver);
                receiver.SetTransform(At(0, -15.2f, 30));
                scene.AddRenderObject(caster);
                var camera = new EnbCameraClass();
                int frame = 0, shadows = 0, drawn = 0;
                void Frame()
                {
                    now += 16;
                    host.BeginClientFrame();
                    camera.SetPosition(new Vector3(++frame % 2 * 0.01f, 0, 0));
                    caster.SetTransform(At(frame % 2, -14f, 1));
                    int before = EnbWW3D.FrameCount;
                    scene.PreRenderProjectors(camera);
                    shadows += EnbWW3D.FrameCount - before; // the shadow's own begin and end
                    EnbWW3D.BeginRender(true, true, Vector3.Zero, null);
                    EnbWW3D.RenderScene(scene, camera, false, false, Vector3.Zero);
                    EnbWW3D.EndRender(true);
                    EnbPredictiveLodOptimizer.Clear();
                    drawn += host.Dx8.LastFrameStatistics[9];
                }
                Frame();
                Assert.Equal((1, 3), (shadows, drawn)); // the caster, the ground and the shadow on it
                EnbAllocations.None(100, Frame);
                Assert.Equal((101, 303), (shadows, drawn));
                scene.RemoveRenderObject(caster);
                scene.RemoveRenderObject(receiver);
            });
        }
        finally { EnbTimerOrigin.Reset(); }
    }

    private static EnbParticleEmitterClass Emitter(int mode) => new(200f, 1, null, new Vector3(0.5f, 1f, 0f), new EnbSolidSphereRandomizer(1f), 0f, 0f,
        new EnbParticleProperty<Vector3> { Start = Vector3.One, NumKeyFrames = 1, KeyTimes = [0.5f], Values = [new Vector3(1f, 0.5f, 0f)] },
        new EnbParticleProperty<float> { Start = 1f, NumKeyFrames = 1, KeyTimes = [0.5f], Values = [0f] }, new EnbParticleProperty<float> { Start = 0.2f },
        new EnbParticleProperty<float>(), 0f, new EnbParticleProperty<float>(), new EnbParticleProperty<float> { Start = 0.1f },
        Vector3.Zero, 0.5f, 0f, null, EnbRenderStateEffectPass.ShaderPresets[0], 0, 0, false, mode, 0, EnbParticleLineProperties.Default, false);

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("ring")]
    [InlineData("sphere")]
    [InlineData("particles 0")]
    [InlineData("particles 1")]
    [InlineData("particles 2")]
    [InlineData("particles 3")]
    [InlineData("particles 4")]
    public void A_frame_of_the_scene_allocates_nothing(string what)
    {
        uint now = 1000;
        EnbTimerOrigin.Reset(() => now);
        try
        {
            WithHost(host =>
            {
                EnbRenderObjClass robj;
                if (what == "ring")
                    // Flag 1: it faces the camera.
                    robj = new EnbRingRenderObjClass(new EnbW3dRingHeader { Name = "RING", Extent = Vector3.One, TextureName = "" }) { Flags = 1 };
                else if (what == "sphere")
                    robj = new EnbSphereRenderObjClass(new EnbW3dSphereHeader { Name = "SPHERE", Extent = Vector3.One, TextureName = "" }) { Flags = 1 };
                else robj = Emitter(what[^1] - '0');
                robj.SetTransform(new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M34 = -10 });
                var scene = new EnbSimpleSceneClass();
                scene.AddRenderObject(robj);
                var camera = new EnbCameraClass();
                int drawn = 0;
                void Frame()
                {
                    now += 16;
                    host.BeginClientFrame();
                    camera.SetPosition(new Vector3(now % 32 * 0.01f, 0, 0));
                    EnbWW3D.BeginRender(true, true, Vector3.Zero, null);
                    EnbWW3D.RenderScene(scene, camera, false, false, Vector3.Zero);
                    EnbWW3D.EndRender(true);
                    EnbPredictiveLodOptimizer.Clear(); // as the main view does before each scene
                    drawn += host.Dx8.LastFrameStatistics[9];
                }
                for (int i = 0; i < 100; i++) Frame(); // longer than a particle lives
                drawn = 0;
                EnbAllocations.None(100, Frame);
                Assert.True(drawn >= 100, "drawn " + drawn);
                scene.RemoveRenderObject(robj);
                robj.ReleaseRef();
            });
        }
        finally { EnbTimerOrigin.Reset(); }
    }
}

/// <summary>How far the graphics card may lie behind.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed unsafe class EnbFrameQueueRealDriverTests(EnbRealDriver driver, ITestOutputHelper output)
{
    [RealDriverTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_more_than_two_frames_wait_for_the_card(bool queued)
        => driver.Run(s =>
        {
            const int Most = 1500;
            int frames = queued ? 1000 : 60; // without the queue the card is given more and more
            var fence = (delegate* unmanaged<uint, uint, nint>)s.Gl.GetProcAddress("glFenceSync");
            var wait = (delegate* unmanaged<nint, uint, ulong, uint>)s.Gl.GetProcAddress("glClientWaitSync");
            var delete = (delegate* unmanaged<nint, void>)s.Gl.GetProcAddress("glDeleteSync");
            // What the queue asks while it waits for a long time: the driver has it, and it leaves no error behind.
            var reset = (delegate* unmanaged<uint>)s.Gl.GetProcAddress("glGetGraphicsResetStatusEXT");
            Assert.True(reset != null);
            Assert.Equal(0u, reset());
            Assert.Equal(0, s.Gl.GetError());
            // The window filled many times over, each one blended with the last.
            s.State(0x1B, 1); s.State(0x13, 5); s.State(0x14, 6);
            var bytes = EnbRealScene.Pack(EnbRealScene.Plain, [s.At(0, 0, 0.5f, 0x40FF8020), s.At(s.Width, 0, 0.5f, 0x40FF8020), s.At(0, s.Height, 0.5f, 0x40FF8020), s.At(s.Width, s.Height, 0.5f, 0x40FF8020)]);
            var vertices = s.Device.CreateVertexBuffer(bytes.Length, 0, 0, 0)!;
            bytes.CopyTo(vertices.Lock(0, 0, 0));
            vertices.Unlock();
            ushort[] quad = [0, 1, 2, 2, 1, 3];
            var indices = s.Device.CreateIndexBuffer(Most * 12, 0, 101, 0)!;
            var words = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(indices.Lock(0, 0, 0));
            for (int i = 0; i < Most * 6; i++) words[i] = quad[i % 6];
            indices.Unlock();
            s.Device.SetVertexShader(EnbRealScene.Plain);
            s.Device.SetStreamSource(0, vertices, bytes.Length / 4);
            s.Device.SetIndices(indices, 0);

            // As many layers as this card draws in about 5 ms.
            void Finish(nint sync) { while (wait(sync, 1, 0) == 0x911B) Thread.Sleep(0); delete(sync); }
            Finish(fence(0x9117, 0));
            long measured = Stopwatch.GetTimestamp();
            for (int i = 0; i < 5; i++) { s.Device.DrawIndexedPrimitive(4, 0, 4, 0, 600); Finish(fence(0x9117, 0)); }
            int layers = Math.Clamp((int)(300 * 5 / (Stopwatch.GetElapsedTime(measured).TotalMilliseconds / 5)), 30, Most);

            var pending = new Queue<nint>();
            var swaps = new List<double>();
            var waits = new List<double>();
            int most = 0;
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < frames; i++)
            {
                long before = Stopwatch.GetTimestamp();
                EnbOpenGlFrameQueue.Scope frame = default;
                if (queued)
                {
                    Assert.True(EnbOpenGlFrameQueue.WaitForRoom(s.Gl));
                    EnbGlFenceWait.LastPolls = -1;
                    Assert.True(EnbOpenGlFrameQueue.TryEnter(s.Gl, out frame));
                    Assert.Equal(-1, EnbGlFenceWait.LastPolls); // the frame itself looks at no fence
                }
                waits.Add(Stopwatch.GetElapsedTime(before).TotalMilliseconds);
                using (frame)
                {
                    s.Device.DrawIndexedPrimitive(4, 0, 4, 0, layers * 2);
                    pending.Enqueue(fence(0x9117, 0)); // before the queue's own, which goes to the card with it
                }
                before = Stopwatch.GetTimestamp();
                driver.Swap();
                swaps.Add(Stopwatch.GetElapsedTime(before).TotalMilliseconds);
                while (pending.TryPeek(out nint done) && wait(done, 0, 0) != 0x911B) { delete(done); pending.Dequeue(); }
                most = Math.Max(most, pending.Count);
            }
            double each = Stopwatch.GetElapsedTime(start).TotalMilliseconds / frames;
            while (pending.TryDequeue(out nint left)) Finish(left);
            double card = Stopwatch.GetElapsedTime(start).TotalMilliseconds / frames;
            static string Of(List<double> times) { var t = times.Order().ToArray(); return FormattableString.Invariant($"median {t[t.Length / 2]:0.00}, 95 % {t[t.Length * 95 / 100]:0.00}, most {t[^1]:0.00} ms"); }
            output.WriteLine(FormattableString.Invariant($"{(queued ? "with" : "without")} the frame queue, {frames} frames of {each:0.00} ms ({card:0.00} ms until the card is done): at most {most} not drawn after a swap; the swap {Of(swaps)}; the wait for room {Of(waits)}"));
            Assert.Equal(0, s.Gl.GetError());
            if (queued) Assert.InRange(most, 1, 2);
            s.Device.SetStreamSource(0, null, 0);
        });
}
