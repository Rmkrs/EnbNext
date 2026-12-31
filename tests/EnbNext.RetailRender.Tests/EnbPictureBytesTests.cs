using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>What is read of a picture file, and what it is turned into on the way to the texture, is native memory that is given back when the texture is copied, whatever comes out of it. Here
/// the test's own thread does what the loader's thread does.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbPictureBytesTests
{
    // The bytes on the GC heap for one copy of the file into a texture that is there, and that no block is left.
    private static long Copy(string name, byte[] file, bool dds, bool works = true)
    {
        long bytes = -1;
        EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            factory.Files[name] = new ByteFile(file);
            int live = EnbNativeBlock.LiveOfThread;
            for (int i = 0; i < 2; i++) // the first one makes what is made once
            {
                var task = new EnbTextureLoadTask();
                var texture = new EnbTextureClass(dx8, "t.tga", 0, 0, dds);
                task.Setup(texture, 2, true);
                Assert.True(dds ? task.CreateFromDds() : task.CreateFromImage());
                task.LockLevels();
                bytes = GC.GetAllocatedBytesForCurrentThread();
                bool copied = dds ? task.CopyFromDds() : task.CopyFromImage();
                bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
                Assert.Equal(works, copied);
                task.UnlockLevels();
                task.Release();
            }
            Assert.Equal(live, EnbNativeBlock.LiveOfThread);
            return 0;
        });
        return bytes;
    }

    [Fact]
    public void A_copy_costs_the_heap_the_same_for_a_small_and_a_large_picture()
    {
        long small = Copy("t.dds", EnbDdsImageTests.Dds(0x31545844, 16, 16, 3, 8), true), large = Copy("t.dds", EnbDdsImageTests.Dds(0x31545844, 512, 512, 8, 8), true);
        Assert.InRange(large, 1, small + 100); // two more levels have their size and their place
        Assert.InRange(small, 1, 1000);

        // 32 bits, as it is; 16 bits, turned into 32 first.
        foreach (byte bits in new byte[] { 32, 16 })
        {
            small = Copy("t.tga", EnbTextureLoadTests.Tga(16, 16, bits), false);
            large = Copy("t.tga", EnbTextureLoadTests.Tga(256, 256, bits), false);
            Assert.Equal(small, large);
            Assert.InRange(small, 1, 1500);
        }
    }

    [Fact]
    public void A_picture_that_is_cut_off_leaves_no_block()
    {
        // A run-length file is opened whatever its length; here it is over after four fifths of the picture. (One without runs is refused before anything is made.)
        var file = EnbTextureLoadTests.Tga(16, 16, 32);
        file[2] = 10;
        Copy("t.tga", file, false, false);
    }

    [Fact]
    public void The_readers_give_back_only_what_is_their_own()
    {
        int live = EnbNativeBlock.LiveOfThread;
        var factory = new TestFileFactory();
        factory.Files["a.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32, 0, [.. Enumerable.Range(1, 64).Select(i => (byte)i)]));
        factory.Files["a.dds"] = new ByteFile(EnbDdsImageTests.Dds(0x31545844, 16, 16, 3, 8));
        var own = EnbNativeBlock.TryMake(1024)!;
        var image = new EnbTargaImage(factory);
        image.SetPalette(own.Memory);
        Assert.Equal(0, image.Load("a.tga", 1, false));
        Assert.Equal((64, 1024, live + 2), (image.Pixels.Length, image.Palette.Length, EnbNativeBlock.LiveOfThread));
        Assert.Equal(0, image.Load("a.tga", 1, false)); // its own go before the next ones
        Assert.Equal(live + 2, EnbNativeBlock.LiveOfThread);
        factory.Files["b.tga"] = new ByteFile(EnbTextureLoadTests.Tga(8, 8, 32));
        Assert.Equal(0, image.Load("b.tga", 1, false)); // another one, with more pixels
        Assert.Equal((256, live + 2), (image.Pixels.Length, EnbNativeBlock.LiveOfThread));
        image.Close();
        image.Close();
        Assert.Equal((0, 1024, live + 1), (image.Pixels.Length, image.Palette.Length, EnbNativeBlock.LiveOfThread));
        Assert.Equal(1024, image.SetPalette(default).Length);
        own.Free();

        var mine = new byte[64];
        image.Pixels = mine;
        Assert.Equal(0, image.Load("a.tga", 1, false));
        Assert.Equal(Enumerable.Range(1, 64), mine.Select(b => (int)b).Order()); // read into the caller's
        image.Close();
        Assert.Equal((64, live), (image.Pixels.Length, EnbNativeBlock.LiveOfThread));

        var dds = new EnbDdsImage(factory, "a.tga", 0);
        Assert.True(dds.Data.IsEmpty);
        Assert.True(dds.LoadData());
        Assert.False(dds.LoadData());
        Assert.Equal(live + 1, EnbNativeBlock.LiveOfThread);
        dds.Free();
        dds.Free();
        Assert.Equal((live, true), (EnbNativeBlock.LiveOfThread, dds.Data.IsEmpty));
    }

    [Fact]
    public void A_colour_map_is_read_into_a_block_of_its_own()
    {
        int live = EnbNativeBlock.LiveOfThread;
        // A picture of 2 x 1 with a map of three colours.
        byte[] file = [0, 1, 1, 0, 0, 3, 0, 24, 0, 0, 0, 0, 2, 0, 1, 0, 8, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 2, 0];
        var factory = new TestFileFactory();
        factory.Files["a.tga"] = new ByteFile(file);
        var image = new EnbTargaImage(factory);
        for (int i = 0; i < 2; i++)
        {
            Assert.Equal(0, image.Load("a.tga", 3, false));
            Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9], image.Palette.ToArray());
            Assert.Equal([2, 0], image.Pixels.ToArray());
            Assert.Equal((live + 2, 3u), (EnbNativeBlock.LiveOfThread, image.Flags & 3));
        }
        // Another map with more colours; then one of the caller's in its place, which is the caller's to give back.
        file[5] = 4;
        factory.Files["b.tga"] = new ByteFile([.. file[..27], 10, 11, 12, .. file[27..]]);
        Assert.Equal(0, image.Load("b.tga", 3, false));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12], image.Palette.ToArray());
        Assert.Equal(live + 2, EnbNativeBlock.LiveOfThread);
        var mine = new byte[1024];
        Assert.True(image.SetPalette(mine).IsEmpty);
        Assert.Equal((live + 1, 1u), (EnbNativeBlock.LiveOfThread, image.Flags & 3));
        Assert.Equal(0, image.Load("b.tga", 3, false));
        Assert.Equal((12, 0, live + 1), (mine[11], mine[12], EnbNativeBlock.LiveOfThread));
        image.Close();
        Assert.Equal(1024, image.Palette.Length);
        image.SetPalette(default);
        Assert.Equal((live, true, 0u), (EnbNativeBlock.LiveOfThread, image.Palette.IsEmpty, image.Flags & 3));
    }

    /// <summary>A picture whose reading ends with an exception, for everybody who reads one: what was made for it is given back.</summary>
    [Fact]
    public void A_picture_that_throws_leaves_no_block()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            int live = EnbNativeBlock.LiveOfThread;
            // The pixels lie behind the head of a tga (0x12) and of a dds (0x80), whose first three levels a thumbnail skips.
            var tga = new ByteFile(EnbTextureLoadTests.Tga(16, 16, 32)) { ThrowsAt = 0x12 };
            factory.Files["s.tga"] = tga;
            factory.Files["d.dds"] = new ByteFile(EnbDdsImageTests.Dds(0x31545844, 64, 64, 7, 8)) { ThrowsAt = 0x80 };
            factory.Files["t.dds"] = new ByteFile(EnbDdsImageTests.Dds(0x31545844, 64, 64, 7, 8)) { ThrowsAt = 0x80 + 2048 + 512 + 128 };
            Assert.Throws<IOException>(() => dx8.LoadSurfaceImmediate(factory, "s.tga", 0, false));
            Assert.Throws<IOException>(() => EnbThumbnailManager.MakeRecord(new EnbThumbnailManager("test.th6", ""), "s.tga"));
            Assert.Throws<IOException>(() => dx8.LoadDdsTexture(factory, "d.tga", 0, 0));
            Assert.Throws<IOException>(() => EnbThumbnailManager.MakeRecord(new EnbThumbnailManager("test.th6", ""), "t.tga"));
            Assert.Equal(live, EnbNativeBlock.LiveOfThread);

            foreach (bool dds in new[] { false, true })
            {
                var task = new EnbTextureLoadTask();
                task.Setup(new EnbTextureClass(dx8, dds ? "d.tga" : "s.tga", 0, 0, dds), 2, true);
                tga.ThrowsAt = -1;
                Assert.True(dds ? task.CreateFromDds() : task.CreateFromImage());
                tga.ThrowsAt = 0x12;
                task.LockLevels();
                Assert.Throws<IOException>(() => { _ = dds ? task.CopyFromDds() : task.CopyFromImage(); });
                task.UnlockLevels();
                task.Release();
            }
            Assert.Equal(live, EnbNativeBlock.LiveOfThread);

            // The surface could not be made after the picture was turned into 32 bits: that copy is on retail's heap.
            // A megabyte each, 64 times: what other tests have there meanwhile is far less.
            factory.Files["s.tga"] = new ByteFile(EnbTextureLoadTests.Tga(512, 512, 16));
            uint before = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBytes();
            device.NoImageSurfaces = true;
            for (int i = 0; i < 64; i++) Assert.Throws<NullReferenceException>(() => dx8.LoadSurfaceImmediate(factory, "s.tga", 0, false));
            device.NoImageSurfaces = false;
            Assert.True((long)EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBytes() - before < 32 << 20);
            Assert.Equal(live, EnbNativeBlock.LiveOfThread);

            factory.Files["land.ini"] = new ByteFile("[LAND]\nCOLOR_MAP=c.tga\nDETAIL_MAP=d.tga\nPatch_Grid_Width=1\n[HEIGHTMAP]\nHEIGHT_MAP=h.hgt\n"u8.ToArray());
            factory.Files["h.hgt"] = new ByteFile("P2 2 2 255 1 2 3 4"u8.ToArray());
            factory.Files["c.tga"] = new ByteFile(EnbTextureLoadTests.Tga(2, 2, 24, 0x20)) { ThrowsAt = 0x12 };
            Assert.Throws<IOException>(() => new EnbLandClass().Setup(dx8, factory, "land.ini", false));
            Assert.Equal(live, EnbNativeBlock.LiveOfThread);
            return 0;
        });

    [Fact]
    public void Surfaces_and_thumbnails_leave_no_block()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            int live = EnbNativeBlock.LiveOfThread;
            foreach (byte bits in new byte[] { 32, 16 })
            {
                factory.Files["s.tga"] = new ByteFile(EnbTextureLoadTests.Tga(16, 16, bits));
                Assert.NotNull(dx8.LoadSurfaceImmediate(factory, "s.tga", 0, false));
                var manager = new EnbThumbnailManager("test.th6", "");
                Assert.Equal(2, EnbThumbnailManager.MakeRecord(manager, "s.tga").Width);
            }
            factory.Files["d.dds"] = new ByteFile(EnbDdsImageTests.Dds(0x31545844, 64, 64, 7, 8));
            Assert.NotNull(dx8.LoadDdsTexture(factory, "d.tga", 0, 0));
            Assert.Equal(8, EnbThumbnailManager.MakeRecord(new EnbThumbnailManager("test.th6", ""), "d.tga").Width);
            Assert.Equal(live, EnbNativeBlock.LiveOfThread);
            return 0;
        });
}
