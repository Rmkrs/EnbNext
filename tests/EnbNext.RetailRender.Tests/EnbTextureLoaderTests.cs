namespace EnbNext.RetailRender.Tests;

// The loader's lists and thread are process globals, as in retail; each test leaves them empty (Stop frees the free list).
[Collection("RetailRenderStatics")]
public sealed class EnbTextureLoaderTests
{
    private static void WaitForDeviceList()
        => Assert.True(SpinWait.SpinUntil(() => !EnbTextureLoader.ToDevice.IsEmpty, 5000), "the loader thread did not hand the task back");

    [Fact]
    public void ADeviceThreadRequestCreatesLocksAndTheLoaderCopies()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            try
            {
                factory.Files["t.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
                var texture = new EnbTextureClass(dx8, "t.tga", 0, 0, false);
                EnbTextureLoader.RequestBackground(texture);
                var request = Assert.Single(device.TextureRequests);
                Assert.Equal((4, 4), (request.Width, request.Height));
                var task = Assert.IsType<EnbTextureLoadTask>(texture.BackgroundTask);
                Assert.Equal((1, 2, false), (task.State, task.Kind, task.Foreground));
                Assert.Same(EnbTextureLoader.ToLoader, task.List);
                var surface = Assert.IsType<RecordingDX8Device.Texture>(task.D3DTexture);
                Assert.Equal(surface.GetLevelCount(), surface.Locks);
                // A second request while the task holds the texture (+0x4C) does nothing.
                EnbTextureLoader.RequestBackground(texture);
                Assert.Single(device.TextureRequests);

                EnbTextureLoader.Start();
                WaitForDeviceList();
                Assert.Equal(2, task.State);
                EnbTextureLoader.Update(null);
                Assert.True(texture.Loaded);
                Assert.Same(surface, texture.Surface);
                Assert.Equal(surface.GetLevelCount(), surface.Unlocks);
                Assert.Equal(3, task.State);
                Assert.Null(texture.BackgroundTask);
                Assert.Null(task.Texture);
                Assert.Same(EnbTextureLoader.FreeTasks, task.List);
                Assert.True(EnbTextureLoader.ToDevice.IsEmpty && EnbTextureLoader.ToLoader.IsEmpty);
            }
            finally { EnbTextureLoader.Stop(); }
            Assert.True(EnbTextureLoader.FreeTasks.IsEmpty);
            return 0;
        });

    [Fact]
    public void AnotherThreadsRequestIsQueuedForTheDeviceThread()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            try
            {
                factory.Files["t.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
                var texture = new EnbTextureClass(dx8, "t.tga", 0, 0, false);
                // A thread of its own (a Task could run inline on this, the device thread).
                var other = new Thread(() => EnbTextureLoader.RequestBackground(texture));
                other.Start();
                other.Join();
                Assert.Empty(device.TextureRequests);
                var task = Assert.IsType<EnbTextureLoadTask>(texture.BackgroundTask);
                Assert.Same(EnbTextureLoader.ToDevice, task.List);
                // The update creates it on the device thread and hands it to the loader.
                EnbTextureLoader.Update(null);
                Assert.Single(device.TextureRequests);
                Assert.Same(EnbTextureLoader.ToLoader, task.List);
                EnbTextureLoader.Start();
                WaitForDeviceList();
                EnbTextureLoader.Update(null);
                Assert.True(texture.Loaded);
                Assert.Same(EnbTextureLoader.FreeTasks, task.List);
            }
            finally { EnbTextureLoader.Stop(); }
            return 0;
        });

    private static void OnAnotherThread(Action work)
    {
        var other = new Thread(() => work());
        other.Start();
        other.Join();
    }

    /// <summary>00949550 off the device thread: a task the loader has is moved to the device's list with its foreground byte set; a
    /// locked-surface task still in the list gets state 4, so the update makes no thumbnail for a texture that comes whole.</summary>
    [Fact]
    public void AForegroundRequestOfAnotherThreadTakesTheLoadersTaskAndEndsTheThumbnails()
        => WithThumbnail((dx8, device) =>
        {
            // The loader thread is not to take the task before the request does.
            EnbTextureLoader.Stop();
            ((TestFileFactory)EnbW3DAssetManager.Instance!.FileFactory!).Files["t.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
            var texture = new EnbTextureClass(dx8, "t.tga", 0, 0, false);
            OnAnotherThread(() => EnbTextureLoader.LoadLockedSurface(texture));
            var locked = texture.LockedSurfaceTask!;
            EnbTextureLoader.RequestBackground(texture);
            var task = texture.BackgroundTask!;
            Assert.Same(EnbTextureLoader.ToLoader, task.List);
            OnAnotherThread(() => EnbTextureLoader.RequestForeground(texture));
            Assert.Same(task, texture.BackgroundTask);
            Assert.Same(EnbTextureLoader.ToDevice, task.List);
            Assert.Equal((true, 4), (task.Foreground, locked.State));
            Assert.True(EnbTextureLoader.ToLoader.IsEmpty);
            EnbTextureLoader.Update(null);
            Assert.True(texture.Loaded);
            Assert.Equal((null, null), (texture.LockedSurfaceTask, texture.BackgroundTask));
            Assert.Same(Assert.Single(device.Textures), texture.Surface); // no thumbnail was made
            return 0;
        });

    /// <summary>What throws under the loader's lock gives it back: a task that cannot be made ready, and the end with a texture that cannot go. The next one gets his.</summary>
    [Fact]
    public void TheLoadersLockIsNotKept()
        => EnbTextureLoadTests.WithFiles((dx8, _, factory) =>
        {
            factory.Files["t.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
            EnbTextureClass broken = new(dx8, "t.tga", 0, 0, false) { HsvShift = new float[9] }, next = new(dx8, "t.tga", 0, 0, false);
            try
            {
                Exception? fault = null;
                OnAnotherThread(() => { try { EnbTextureLoader.RequestForeground(broken); } catch (ArgumentException e) { fault = e; } });
                Assert.NotNull(fault);
                Assert.Null(broken.BackgroundTask);
                var other = new Thread(() => EnbTextureLoader.RequestForeground(next)) { IsBackground = true };
                other.Start();
                Assert.True(other.Join(10000));
                Assert.Same(EnbTextureLoader.ToDevice, next.BackgroundTask!.List);
                EnbTextureLoader.Update(null);
                Assert.True(next.Loaded);

                var gone = new EnbTextureClass(dx8, "t.tga", 0, 0, false) { Surface = System.Reflection.DispatchProxy.Create<IEnbDX8Texture, NoTexture>() };
                EnbTextureLoader.FreeTasks.PushFront(new EnbTextureLoadTask { Texture = gone });
                Assert.Throws<InvalidOperationException>(EnbTextureLoader.Stop);
                Assert.Equal(0, EnbTextureLoader.LoaderLock);
            }
            finally
            {
                EnbTextureLoader.LoaderLock = EnbTextureLoader.UpdateLock = 0;
                EnbTextureLoader.Stop();
            }
            return 0;
        });

    public class NoTexture : System.Reflection.DispatchProxy
    {
        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) => throw new InvalidOperationException("it cannot go");
    }

    [Fact]
    public void AMissingFileGetsTheMissingTexture()
        => EnbTextureLoadTests.WithFiles((dx8, _, _) =>
        {
            try
            {
                var missing = new RecordingDX8Device.Texture(8, 8, 1, 21);
                dx8.MissingTexture = missing;
                var texture = new EnbTextureClass(dx8, "gone.tga", 0, 0, false);
                EnbTextureLoader.RequestBackground(texture);
                Assert.Same(missing, texture.Surface);
                Assert.True(texture.Loaded);
                Assert.Null(texture.BackgroundTask);
                Assert.False(EnbTextureLoader.FreeTasks.IsEmpty);
                Assert.True(EnbTextureLoader.ToLoader.IsEmpty);
            }
            finally
            {
                dx8.MissingTexture = null;
                EnbTextureLoader.Stop();
            }
            return 0;
        });

    /// <summary>The device has no memory for a texture, before the old ones went and after (00925980): the missing texture, for a picture and for a dds, asked for in the background and at once.
    /// Retail goes on through the null.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ATextureWithoutMemoryIsTheMissingOne(bool dds, bool foreground)
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            var renderer = EnbWW3D.MeshRenderer;
            try
            {
                EnbWW3D.MeshRenderer ??= new EnbMeshRenderer(dx8);
                var missing = new RecordingDX8Device.Texture(8, 8, 1, 21);
                dx8.MissingTexture = missing;
                if (dds) factory.Files["t.dds"] = new ByteFile(EnbDdsImageTests.Dds(0x31545844, 16, 16, 3, 8));
                else factory.Files["t.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
                for (int i = 0; i < 2; i++) device.TextureResults.Enqueue(unchecked((int)0x8876017C));
                var texture = new EnbTextureClass(dx8, "t.tga", 0, 0, dds);
                if (foreground) EnbTextureLoader.RequestForeground(texture);
                else EnbTextureLoader.RequestBackground(texture);
                Assert.Same(missing, texture.Surface);
                Assert.True(texture.Loaded);
                Assert.Equal((2, 0), (device.TextureRequests.Count, device.Textures.Count));
                Assert.True(EnbTextureLoader.ToLoader.IsEmpty && EnbTextureLoader.ToDevice.IsEmpty);
            }
            finally
            {
                EnbWW3D.MeshRenderer = renderer;
                dx8.MissingTexture = null;
                EnbTextureLoader.Stop();
            }
            return 0;
        });

    [Fact]
    public void StopJoinsTheThread()
    {
        EnbTextureLoader.Start();
        var thread = EnbTextureLoader.LoaderThread;
        Assert.True(thread.Running);
        Assert.Equal(-4, thread.Priority);
        var handle = thread.Handle!;
        Assert.Equal(ThreadPriority.Normal, handle.Priority);
        // 00948C40 makes the global thumbnail manager; 00948C70 frees it (0091B920).
        Assert.Equal("global.th6", EnbThumbnailManager.Global!.Name);
        EnbTextureLoader.Stop();
        Assert.Null(EnbThumbnailManager.Global);
        Assert.False(thread.Running);
        Assert.Null(thread.Handle);
        Assert.False(handle.IsAlive);
    }

    [Fact]
    public void AStartMakesAThreadOfItsOwnAndNoneIsLeftBehind()
    {
        EnbTextureLoader.Start();
        var first = EnbTextureLoader.LoaderThread;
        var handle = first.Handle!;
        EnbTextureLoader.Start(); // without a stop in between
        Assert.NotSame(first, EnbTextureLoader.LoaderThread);
        Assert.False(first.Running);
        Assert.False(handle.IsAlive);
        EnbTextureLoader.Stop();
    }

    /// <summary>Whoever holds the loader lock (retail: 00948C70 itself), a thread that waits for it ends when it is told to.</summary>
    [Fact]
    public void AThreadThatWaitsForTheLoaderLockEndsWhenItIsTold()
        => EnbTextureLoadTests.WithFiles((dx8, _, factory) =>
        {
            factory.Files["t.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
            EnbTextureLoader.Start();
            var handle = EnbTextureLoader.LoaderThread.Handle!;
            var stop = new Thread(EnbTextureLoader.Stop);
            EnbTextureLoader.Acquire(ref EnbTextureLoader.LoaderLock);
            try
            {
                EnbTextureLoader.RequestBackground(new EnbTextureClass(dx8, "t.tga", 0, 0, false));
                stop.Start();
                Assert.True(handle.Join(30_000), "the loader still waits for its lock");
            }
            finally { EnbTextureLoader.Release(ref EnbTextureLoader.LoaderLock); }
            stop.Join();
            Assert.False(EnbTextureLoader.ToLoader.IsEmpty); // the task was not taken
            EnbTextureLoader.ToLoader.PopFront()!.Release();
            return 0;
        });

    private sealed class LoaderFiles(Func<string, IEnbFileClass?> onLoader) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name)
            => Thread.CurrentThread.Name == "Texture loader thread" ? onLoader(name) : new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
        public void ReturnFile(IEnbFileClass file) { }
    }

    /// <summary>Longer than retail's 3000 ms, after which it ends the thread by force.</summary>
    [Fact]
    public void StopWaitsForTheFileTheThreadIsIn()
        => EnbTextureLoadTests.WithFiles((dx8, _, _) =>
        {
            using var inside = new ManualResetEventSlim();
            using var gate = new ManualResetEventSlim();
            EnbW3DAssetManager.Instance!.FileFactory = new LoaderFiles(_ =>
            {
                inside.Set();
                gate.Wait();
                return new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
            });
            EnbTextureLoader.Start();
            var handle = EnbTextureLoader.LoaderThread.Handle!;
            EnbTextureLoader.RequestBackground(new EnbTextureClass(dx8, "t.tga", 0, 0, false));
            inside.Wait();
            var stop = new Thread(EnbTextureLoader.Stop);
            stop.Start();
            Assert.False(stop.Join(3500));
            gate.Set();
            stop.Join();
            Assert.False(handle.IsAlive);
            EnbTextureLoader.ToDevice.PopFront()!.Release(); // copied, and handed over before the thread ended
            return 0;
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACopyThatThrowsGivesTheMissingTextureAndTheThreadGoesOn(bool foreground)
        => EnbTextureLoadTests.WithFiles((dx8, device, _) =>
        {
            var missing = new RecordingDX8Device.Texture(8, 8, 1, 21);
            var failures = new List<(string, string)>();
            EnbW3DAssetManager.Instance!.FileFactory = new LoaderFiles(name => name == "bad.tga" ? throw new InvalidOperationException("damaged")
                : new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32)));
            try
            {
                dx8.MissingTexture = missing;
                EnbTextureLoader.LoadFailed = (name, e) => failures.Add((name, e.Message));
                var bad = new EnbTextureClass(dx8, "bad.tga", 0, 0, false);
                EnbTextureLoader.RequestBackground(bad);
                bad.BackgroundTask!.Foreground = foreground;
                EnbTextureLoader.Start();
                WaitForDeviceList();
                Assert.Empty(failures);
                EnbTextureLoader.Update(null);
                Assert.Equal([("bad.tga", "damaged")], failures);
                Assert.Same(missing, bad.Surface);
                Assert.True(bad.Loaded);
                Assert.Null(bad.BackgroundTask);
                var given = Assert.Single(device.Textures);
                Assert.Equal((given.GetLevelCount(), 0), (given.Unlocks, given.Refs));

                // The task is used again and has forgotten the failure.
                var good = new EnbTextureClass(dx8, "good.tga", 0, 0, false);
                EnbTextureLoader.RequestBackground(good);
                WaitForDeviceList();
                EnbTextureLoader.Update(null);
                Assert.Same(device.Textures[^1], good.Surface);
                Assert.Single(failures);
            }
            finally
            {
                EnbTextureLoader.LoadFailed = null;
                dx8.MissingTexture = null;
                EnbTextureLoader.Stop();
            }
            return 0;
        });

    // A 4x4 A4R4G4B4 thumbnail of "rock.dds": pixel (x, y) = 0xA000 | x << 8 | y << 4 | x + y.
    private static T WithThumbnail<T>(Func<EnbDX8Wrapper, RecordingDX8Device, T> body)
        => EnbTextureLoadTests.WithFiles((dx8, device, _) =>
        {
            var pixels = new byte[32];
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(pixels.AsSpan((y * 4 + x) * 2), (ushort)(0xA000 | x << 8 | y << 4 | x + y));
            var mixfiles = new TestFileFactory();
            mixfiles.Files["global.th6"] = new ByteFile(EnbThumbnailManagerTests.Th6(100, pixels,
                new EnbThumbnailManagerTests.Th6Entry(0, 100, 4, 4, 64, 64, 7, 0x16, "rock.dds")));
            var saved = EnbThumbnailManager.MixfileFiles;
            EnbThumbnailManager.MixfileFiles = mixfiles;
            try
            {
                EnbTextureLoader.Start();
                return body(dx8, device);
            }
            finally
            {
                EnbTextureLoader.Stop();
                EnbThumbnailManager.MixfileFiles = saved;
            }
        });

    // The thumbnail pixel unpacked from A4R4G4B4 (0099B250's format 7 unpack) as an A8R8G8B8 dword.
    private static uint Thumb(int x, int y) => 0xA0000000u | (uint)(x << 4) << 16 | (uint)(y << 4) << 8 | (uint)((x + y) << 4 & 0xFF);

    private static uint At(RecordingDX8Device.Texture texture, int level, int x, int y)
        => System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(texture.Levels[level].AsSpan((y * Math.Max(1, 4 >> level) + x) * 4));

    private static uint Average(uint a, uint b, uint c, uint d)
        => (a >> 2 & 0x3F3F3F3F) + (b >> 2 & 0x3F3F3F3F) + (c >> 2 & 0x3F3F3F3F) + (d >> 2 & 0x3F3F3F3F);

    [Fact]
    public void TheDeviceThreadGivesALockedSurfaceItsThumbnail()
        => WithThumbnail((dx8, device) =>
        {
            var texture = new EnbTextureClass(dx8, "rock.tga", 0, 0, false);
            EnbTextureLoader.LoadLockedSurface(texture);
            // 009689A0(7, 0) at 32 bit without A4R4G4B4 support: format 2; all levels (0, which D3DX 008E3754 makes 3 for
            // 4x4 on a MIPMAP device), pool 1.
            var request = Assert.Single(device.TextureRequests);
            Assert.Equal((4, 4, 3, EnbDX8Wrapper.ToD3DFormat(2), 1), (request.Width, request.Height, request.Levels, request.Format, request.Placement));
            var surface = Assert.IsType<RecordingDX8Device.Texture>(texture.Surface);
            Assert.False(texture.Loaded);
            Assert.Equal(1, surface.Refs); // the texture's; the loader has let its own go
            Assert.Equal((3, 3), (surface.Locks, surface.Unlocks));
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    Assert.Equal(Thumb(x, y), At(surface, 0, x, y));
            // Level 1 is the next pass's copy of level 0's top-left 2x2 at the halved size (over the first pass's
            // averages); level 2 holds that pass's average.
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                    Assert.Equal(Thumb(x, y), At(surface, 1, x, y));
            Assert.Equal(Average(Thumb(1, 0), Thumb(1, 1), Thumb(0, 0), Thumb(0, 1)), At(surface, 2, 0, 0));
            // With a surface, nothing more happens.
            EnbTextureLoader.LoadLockedSurface(texture);
            Assert.Single(device.TextureRequests);
            return 0;
        });

    [Fact]
    public void AnotherThreadsLockedSurfaceIsQueuedAndTheUpdateGivesTheThumbnail()
        => WithThumbnail((dx8, device) =>
        {
            var texture = new EnbTextureClass(dx8, "rock.tga", 0, 0, false);
            var other = new Thread(() => EnbTextureLoader.LoadLockedSurface(texture));
            other.Start();
            other.Join();
            var task = Assert.IsType<EnbTextureLoadTask>(texture.LockedSurfaceTask);
            Assert.Equal((1, 0, false), (task.Kind, task.State, task.Foreground));
            Assert.Same(EnbTextureLoader.ToDevice, task.List);
            Assert.Empty(device.TextureRequests);
            // A second request while the task is queued does nothing.
            other = new Thread(() => EnbTextureLoader.LoadLockedSurface(texture));
            other.Start();
            other.Join();
            Assert.Same(task, EnbTextureLoader.ToDevice.Next);
            Assert.Same(EnbTextureLoader.ToDevice, task.Next);

            EnbTextureLoader.Update(null);
            Assert.IsType<RecordingDX8Device.Texture>(texture.Surface);
            Assert.Single(device.TextureRequests);
            Assert.Null(texture.LockedSurfaceTask);
            Assert.Null(task.Texture);
            Assert.Same(EnbTextureLoader.FreeTasks, task.List);
            return 0;
        });

    [Fact]
    public void TheDeviceThreadTakesAQueuedLockedSurfaceTaskBack()
        => WithThumbnail((dx8, device) =>
        {
            var texture = new EnbTextureClass(dx8, "rock.tga", 0, 0, false);
            var other = new Thread(() => EnbTextureLoader.LoadLockedSurface(texture));
            other.Start();
            other.Join();
            var task = texture.LockedSurfaceTask!;
            EnbTextureLoader.LoadLockedSurface(texture);
            Assert.NotNull(texture.Surface);
            Assert.Null(texture.LockedSurfaceTask);
            Assert.True(EnbTextureLoader.ToDevice.IsEmpty);
            Assert.Same(EnbTextureLoader.FreeTasks, task.List);
            return 0;
        });

    [Fact]
    public void NoThumbnailGivesTheMissingTextureAndAShiftedOneLoads()
        => WithThumbnail((dx8, device) =>
        {
            var missing = new RecordingDX8Device.Texture(8, 8, 1, 21);
            dx8.MissingTexture = missing;
            try
            {
                var texture = new EnbTextureClass(dx8, "gone.tga", 0, 0, false);
                EnbTextureLoader.LoadLockedSurface(texture);
                Assert.Same(missing, texture.Surface);
                Assert.False(texture.Loaded);
                // The shift reaches only the first pass's averages (level 1), which the next pass overwrites with its copy
                // of level 0's top-left quarter, so a 4x4 thumbnail comes out as it does unshifted.
                var shifted = new EnbTextureClass(dx8, "rock.tga", 0, 0, false);
                shifted.HsvShift[0] = 30f;
                EnbTextureLoader.LoadLockedSurface(shifted);
                var surface = Assert.IsType<RecordingDX8Device.Texture>(shifted.Surface);
                Assert.Equal(Thumb(1, 1), At(surface, 1, 1, 1));
                Assert.Equal(Average(Thumb(1, 0), Thumb(1, 1), Thumb(0, 0), Thumb(0, 1)), At(surface, 2, 0, 0));
            }
            finally { dx8.MissingTexture = null; }
            return 0;
        });

    [Fact]
    public void CopyAndHalveKeepsA4R4G4B4AndPacksItsAverage()
    {
        byte[] src = [0x12, 0xF3, 0x45, 0xE6, 0x78, 0xD9, 0xAB, 0xCC];
        var dst = new byte[8];
        var next = new byte[2];
        EnbTextureLoadTask.CopyAndHalve(2, 2, dst, 4, 7, src, 4, 7, next, 2, [0f, 0f, 0f]);
        Assert.Equal(src, dst);
        static uint Unpack(int v) => (uint)((v >> 8 & 0xF0) << 24 | (v >> 4 & 0xF0) << 16 | (v & 0xF0) << 8 | (v << 4 & 0xF0));
        uint average = Average(Unpack(0xF312), Unpack(0xE645), Unpack(0xD978), Unpack(0xCCAB));
        int packed = (int)((average >> 24 & 0xF0) << 8 | (average >> 16 & 0xF0) << 4 | (average >> 8 & 0xF0) | (average & 0xFF) >> 4);
        Assert.Equal(packed, next[0] | next[1] << 8);
        // Source format 5 has no unpack: the slots keep their 0 bytes, so every pixel and the average pack 0.
        EnbTextureLoadTask.CopyAndHalve(2, 2, dst, 4, 7, src, 4, 5, next, 2, [0f, 0f, 0f]);
        Assert.All(dst, b => Assert.Equal(0, b));
        Assert.Equal(0, next[0] | next[1] << 8);
    }

    [Fact]
    public void AgeOutReleasesAnAgedSurfaceAndResetsTheForegroundCount()
        => EnbTextureLoadTests.WithFiles((dx8, _, _) =>
        {
            var manager = EnbW3DAssetManager.Instance!;
            dx8.InGame = true;
            var texture = manager.GetTexture("old.tga", 1, 0, false)!;
            texture.Loaded = true;
            texture.Surface = new RecordingDX8Device.Texture();
            texture.InactivityTime = 100;
            texture.LastUsed = 1000;
            dx8.TextureClock = 1200;
            dx8.ForegroundInitCount = 5;
            EnbTextureLoader.AgeOut(0);
            Assert.Equal((5, 0), (EnbTextureLoader.PreviousForegroundCount, dx8.ForegroundInitCount));
            Assert.False(texture.Loaded);
            Assert.Null(texture.Surface);
            Assert.Equal((1200u, 1200u), (texture.LastUsed, texture.AgedAt));
            return 0;
        });

    [Fact]
    public void TheCallbackRunsWhenMoreThanTwentyMillisecondsWentBySinceTheLast()
    {
        var saved = EnbTextureLoader.TimeGetTime;
        // The start of the drain, then one reading a task: 20 ms are not enough, 21 are, and they count from the last callback.
        uint[] times = [uint.MaxValue - 9, 10, 11, 31, 32, 33];
        int read = 0;
        var calls = new List<int>();
        void Drain(Action? callback)
        {
            read = 0;
            for (int i = 0; i < 5; i++) EnbTextureLoader.ToDevice.AppendTail(new EnbTextureLoadTask());
            EnbTextureLoader.Update(callback);
            Assert.True(EnbTextureLoader.ToDevice.IsEmpty); // the time never ends the drain
        }
        try
        {
            EnbTextureLoader.TimeGetTime = () => times[read++];
            Drain(() => calls.Add(read));
            Assert.Equal([3, 5], calls); // at 11 and at 32
            Assert.Equal(6, read);
            Drain(null);
            Assert.Equal(1, read); // without a callback only the start is read
        }
        finally { EnbTextureLoader.TimeGetTime = saved; }
    }
}
