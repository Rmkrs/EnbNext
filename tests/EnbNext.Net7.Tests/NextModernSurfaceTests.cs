using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What Next's own windows are drawn with on the ported client, beside the earlier renderer.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextModernSurfaceTests : IDisposable
{
    private readonly EnbW3DAssetManager? _before = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;
    private readonly EnbOwnSurface _surface;

    public NextModernSurfaceTests()
    {
        Rings();
        var caps = TestCaps.Make(maxWidth: 4096, maxHeight: 4096);
        _device.DeviceCaps = caps.DeviceCaps;
        _dx8 = new(_device) { Caps = caps, TextureClock = 1 };
        EnbVertexMaterialPresets.Init();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        _surface = new(_dx8);
    }

    public void Dispose()
    {
        _surface.Dispose();
        EnbVertexMaterialPresets.Release();
        EnbW3DAssetManager.Instance = _before;
        Rings();
    }

    // The rings of corners are one for the process, and belong to the device they were made on.
    private static void Rings()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
    }

    internal static EnbTextureImage Picture(int width, int height, int seed = 1)
    {
        var random = new Random(seed);
        var pixels = new EnbColor32[width * height];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
        return EnbTextureImage.CreateRuntimeArgb8(width, height, pixels);
    }

    // Too high for a shared texture.
    private const int High = EnbOwnSurface.HighestShared + 1;

    private void Frame(params EnbInterfaceTextElement[] elements)
    {
        _surface.Begin(new(800, 600), 1);
        foreach (var element in elements) _surface.Draw(element, EnbUiPlacement.Identity);
        _surface.End();
    }

    private int Draws() => _device.Calls.Count(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));

    private readonly record struct Corner(float X, float Y, uint Colour, float U, float V);

    /// <summary>The corners of the last draw as they went to the device, in pixels from the top left.</summary>
    private Corner[] LastCorners(int count)
    {
        const int Stride = EnbDynamicVBAccess.StagingStride;
        var buffer = _device.Buffers.Single(b => b.Bytes.Length == 5000 * Stride);
        var bytes = buffer.Bytes.AsSpan(buffer.Locks[^1].Offset, count * Stride);
        var corners = new Corner[count];
        for (int i = 0; i < count; i++)
        {
            var at = bytes[(i * Stride)..];
            float F(ReadOnlySpan<byte> from) => BinaryPrimitives.ReadSingleLittleEndian(from);
            corners[i] = new((F(at) + 1) * 400 + 0.5f, (1 - F(at[4..])) * 300 + 0.5f, BinaryPrimitives.ReadUInt32LittleEndian(at[0x18..]), F(at[0x1C..]), F(at[0x20..]));
        }
        return corners;
    }

    // ---- where

    /// <summary>What the renderer before the ported one did: its viewport, the corners it sends, the scissor. For each pixel the place in the picture, or none.</summary>
    private static Func<int, int, (double U, double V)?> Today(EnbUiRect r, EnbUiRect? clip, double scaling, float verticalScale, int screenHeight)
    {
        int x = (int)Math.Round(r.X * scaling), y = screenHeight - (int)Math.Round(r.Bottom * scaling);
        int width = Math.Max(1, (int)Math.Round(r.Width * scaling)), height = Math.Max(1, (int)Math.Round(r.Height * scaling));
        double offset = clip is null ? 0 : Math.Round(r.Bottom * scaling) - r.Bottom * scaling;
        int viewY = offset == 0 ? y : y - 1, viewHeight = offset == 0 ? height : height + 2;
        double bottom = offset == 0 ? -1 : -1 + 2 * (1 + offset) / (height + 2), top = offset == 0 ? 1 : 1 - 2 * (1 - offset) / (height + 2);
        double centre = (bottom + top) * .5, half = (top - bottom) * .5 * verticalScale;
        bottom = centre - half;
        top = centre + half;
        return (px, py) =>
        {
            double gx = px + 0.5, gy = screenHeight - py - 0.5;
            if (gx < x || gx > x + width || gy < viewY || gy > viewY + viewHeight) return null;
            if (clip is { } c)
            {
                int cx = (int)Math.Ceiling(c.X * scaling), cy = screenHeight - (int)Math.Floor(c.Bottom * scaling);
                int cw = Math.Max(0, (int)Math.Floor(c.Right * scaling) - (int)Math.Ceiling(c.X * scaling)), ch = Math.Max(0, (int)Math.Floor(c.Bottom * scaling) - (int)Math.Ceiling(c.Y * scaling));
                if (gx < cx || gx > cx + cw || gy < cy || gy > cy + ch) return null;
            }
            double ndc = (gy - viewY) / viewHeight * 2 - 1;
            if (ndc < bottom || ndc > top) return null;
            return ((gx - x) / width, 1 - (ndc - bottom) / (top - bottom));
        };
    }

    [Fact]
    public void AnElementLiesWhereTodaysClientDrawsIt()
    {
        var random = new Random(291);
        double[] scales = [1, 1.25, 1.5, 2, 1.1];
        int seen = 0, cut = 0, none = 0;
        for (int round = 0; round < 6000; round++)
        {
            double scale = scales[random.Next(scales.Length)];
            double Some(double most) => random.Next(3) == 0 ? random.Next((int)most) : random.NextDouble() * most;
            var bounds = new EnbUiRect(Some(20) + 3, Some(20) + 3, Some(14), Some(14));
            EnbUiRect? clip = random.Next(2) == 0 ? null : new(Some(24), Some(24), Some(16), Some(16));
            float vertical = random.Next(3) switch { 0 => 0.4f, 1 => 1.3f, _ => 1 };
            var today = Today(bounds, clip, scale, vertical, 90);
            bool any = EnbOwnSurface.Place(bounds, clip, scale, vertical, out var quad);
            Assert.True(!any || quad.Right > quad.Left && quad.Bottom > quad.Top, $"round {round}: {quad}");
            bool some = false;
            for (int y = -3; y < 80; y++)
                for (int x = -3; x < 80; x++)
                {
                    var there = today(x, y);
                    some |= there is not null;
                    double cx = x + 0.5, cy = y + 0.5;
                    // An edge that runs through the middle of a pixel belongs to one of its sides, by the rules of the card: either will do.
                    if (Math.Abs(cy - quad.Top) < 1e-3 || Math.Abs(cy - quad.Bottom) < 1e-3) continue;
                    bool here = any && cx > quad.Left && cx < quad.Right && cy > quad.Top && cy < quad.Bottom;
                    if (here != there is not null) Assert.Fail($"round {round}: {bounds}, clip {clip}, scale {scale}, {vertical}: pixel {x}, {y}: today {there}, here {(any ? quad : null)}");
                    if (there is not { } place) continue;
                    double u = quad.U0 + (cx - quad.Left) / (quad.Right - quad.Left) * (quad.U1 - quad.U0), v = quad.V0 + (cy - quad.Top) / (quad.Bottom - quad.Top) * (quad.V1 - quad.V0);
                    Assert.Equal(place.U, u, 0.001);
                    Assert.Equal(place.V, v, 0.001);
                }
            if (some) seen++;
            else none++;
            if (some && clip is not null) cut++;
        }
        Assert.True(seen > 3000 && cut > 500 && none > 300, $"{seen} {cut} {none}"); // each kind was there
    }

    [Fact]
    public void TheCornersGoToTheDevice()
    {
        var picture = Picture(5, 3);
        var element = new EnbInterfaceTextElement().Show(picture, new(10, 20, 5, 3), new EnbRgb(1, 0.5f, 0), opacity: 0.4f, brightness: 0.5f);
        Frame(element);
        // The picture is the first on a shared texture, behind its edge.
        const float T = 1f / EnbOwnSurface.PageSize;
        Corner[] wanted = [new(10, 20, 0x66804000, T, T), new(10, 23, 0x66804000, T, 4 * T), new(15, 20, 0x66804000, 6 * T, T), new(15, 23, 0x66804000, 6 * T, 4 * T)];
        var got = LastCorners(4);
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(wanted[i].X, got[i].X, 3f);
            Assert.True(Vector4.Distance(new(wanted[i].X, wanted[i].Y, wanted[i].U, wanted[i].V), new(got[i].X, got[i].Y, got[i].U, got[i].V)) < 0.0002f, $"{i}: {got[i]}");
            Assert.Equal(wanted[i].Colour, got[i].Colour);
        }
        // Where the layout has put its part of the interface, and as large; and with more pixels to a unit.
        _surface.Begin(new(400, 300), 2);
        _surface.Draw([element], new(0.25, 0.5, 2));
        _surface.End();
        got = LastCorners(4);
        Assert.True(Vector2.Distance(new(240, 380), new(got[0].X, got[0].Y)) < 0.001f && Vector2.Distance(new(260, 392), new(got[3].X, got[3].Y)) < 0.001f, $"{got[0]} {got[3]}");
        // The clip lies in the same part.
        element.Clip = new(10, 20, 2.5, 3);
        _surface.Begin(new(400, 300), 2);
        _surface.Draw(element, new(0.25, 0.5, 2));
        _surface.End();
        got = LastCorners(4);
        Assert.True(Vector2.Distance(new(250, 392), new(got[3].X, got[3].Y)) < 0.001f, $"{got[3]}");
        // The first texture stage reads up to the edge and no further.
        Assert.Equal((1, 1, 3, 3, 0), _dx8Texture() is { } t ? (t.AddressU, t.AddressV, t.MinFilter, t.MagFilter, t.MipFilter) : default);
        EnbTextureClass? _dx8Texture()
        {
            EnbTextureClass? texture = null;
            var held = picture.DeviceTexture!;
            held = held.GetType().GetField("Page")!.GetValue(held)!;
            foreach (var field in held.GetType().GetFields()) if (field.FieldType == typeof(EnbTextureClass)) texture = (EnbTextureClass?)field.GetValue(held);
            return texture;
        }
    }

    [Fact]
    public void WhatIsNotSeenAsksForNothing()
    {
        var picture = Picture(4, 4);
        Frame(new EnbInterfaceTextElement { Bounds = new(1, 1, 4, 4) }, new EnbInterfaceTextElement().Show(picture, new(1, 1, 4, 4), opacity: 0), new EnbInterfaceTextElement().Show(picture, new(1, 1, 4, 4), clip: new(9, 9, 4, 4)),
            new EnbInterfaceTextElement().Show(picture, new(800, 1, 4, 4)), new EnbInterfaceTextElement().Show(picture, new(1, 600, 4, 4)), new EnbInterfaceTextElement().Show(picture, new(-4, 1, 4, 4)),
            new EnbInterfaceTextElement().Show(picture, new(1, -4, 4, 4)));
        Assert.Equal((0, 0), (Draws(), _surface.Textures));
        Frame(new EnbInterfaceTextElement().Show(picture, new(799, 599, 4, 4)), new EnbInterfaceTextElement().Show(picture, new(-3, -3, 4, 4)));
        Assert.Equal((1, 1), (Draws(), _surface.Textures));
        Assert.Equal("8", _device.Calls.Last(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).Split(' ')[3]); // both: one pixel of each is seen
    }

    // ---- in which order

    [Fact]
    public void WhatStandsTogetherIsDrawnTogetherAndTheOrderStays()
    {
        EnbTextureImage a = Picture(4, High, 1), b = Picture(4, High, 2);
        EnbInterfaceTextElement At(EnbTextureImage picture, int x) => new EnbInterfaceTextElement().Show(picture, new(x, 1, 4, 4));
        Frame(At(a, 1), At(a, 2), At(b, 3), At(a, 4));
        var draws = _device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).Select(c => c.Split(' ')).Select(c => (Corners: c[3], Triangles: c[5])).ToArray();
        Assert.Equal([("8", "4"), ("4", "2"), ("4", "2")], draws);
        Assert.Equal(4, LastCorners(4)[0].X, 3f);
        // More than fit in one go.
        _device.Calls.Clear();
        _surface.Begin(new(800, 600), 1);
        var many = At(a, 1);
        for (int i = 0; i < EnbOwnSurface.MostQuads * 2 + 1; i++) _surface.Draw(many, EnbUiPlacement.Identity);
        _surface.End();
        Assert.Equal(3, Draws());
        // A second End has nothing left.
        _surface.End();
        Assert.Equal(3, Draws());
    }

    /// <summary>Boxes and names in turn, as the slots of the hold and the sectors of the galaxy are, are two calls to the device and one buffer, not one for each; who lies over another stays over it.</summary>
    [Fact]
    public void WhatLiesOverNothingIsDrawnWithItsOwnKind()
    {
        EnbTextureImage box = Picture(4, High, 1), name = Picture(4, High, 2);
        EnbInterfaceTextElement At(EnbTextureImage picture, double x) => new EnbInterfaceTextElement().Show(picture, new(x, 1, 4, 4));
        (string Corners, string Triangles)[] Drawn() => [.. _device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).Select(c => c.Split(' ')).Select(c => (c[3], c[5]))];
        Frame([.. Enumerable.Range(0, 60).SelectMany(i => new[] { At(box, i * 10), At(name, i * 10 + 1) })]);
        Assert.Equal([("240", "120"), ("240", "120")], Drawn());
        const int Stride = EnbDynamicVBAccess.StagingStride;
        Assert.Single(_device.Buffers.Single(b => b.Bytes.Length == 5000 * Stride).Locks);
        // A box on a name, and a name on that; what lies beside all of it goes with the last of its kind.
        _device.Calls.Clear();
        Frame(At(box, 1), At(name, 3), At(box, 5), At(name, 8), At(box, 40), At(name, 60));
        Assert.Equal([("4", "2"), ("4", "2"), ("8", "4"), ("8", "4")], Drawn());
        // Edge to edge is not one over the other.
        _device.Calls.Clear();
        Frame(At(box, 1), At(name, 5), At(box, 9), At(name, 13));
        Assert.Equal([("8", "4"), ("8", "4")], Drawn());
    }

    [Fact]
    public void ItIsDrawnOverWhatIsThereByItsAlphaWithoutTheDepth()
    {
        Frame(new EnbInterfaceTextElement().Show(Picture(4, 4), new(1, 1, 4, 4)));
        // D3DRS_ALPHABLENDENABLE, SRCBLEND = SRCALPHA, DESTBLEND = INVSRCALPHA, ZFUNC = ALWAYS, ZWRITEENABLE off, ALPHATESTENABLE off
        Assert.Equal((1u, 5u, 6u, 8u, 0u, 0u), (_device.RenderStates[27], _device.RenderStates[19], _device.RenderStates[20], _device.RenderStates[23], _device.RenderStates[14], _device.RenderStates[15]));
    }

    // ---- the pictures

    private static uint[] Texels(RecordingDX8Device.Texture texture) => MemoryMarshal.Cast<byte, uint>(texture.Levels[0]).ToArray();

    [Fact]
    public void APictureIsWrittenOnceAndAnewWhenItWasChanged()
    {
        var pixels = new EnbColor32[] { new(1, 2, 3, 4), new(5, 6, 7, 8), new(9, 10, 11, 12), new(13, 14, 15, 16), new(17, 18, 19, 20), new(21, 22, 23, 24) };
        var picture = EnbTextureImage.CreateSurface(3, 2);
        pixels.CopyTo(picture.Resize(3, 2));
        picture.Written();
        var element = new EnbInterfaceTextElement().Show(picture, new(1, 1, 3, 2));
        _device.TextureResults.Enqueue(unchecked((int)0x8007000E)); // no shared one: it has its own
        Frame(element);
        _device.TextureRequests.RemoveAt(0);
        var texture = Assert.Single(_device.Textures);
        Assert.Equal((4, 2, 1, 0u, 21u, 1), _device.TextureRequests[0]);
        // A8R8G8B8, and beyond the third column the third again.
        Assert.Equal([0x04010203u, 0x08050607, 0x0C090A0B, 0x0C090A0B, 0x100D0E0F, 0x14111213, 0x18151617, 0x18151617], Texels(texture));
        texture.Levels[0].AsSpan().Clear();
        Assert.Equal((1, 1), (texture.Locks, texture.Unlocks));
        Frame(element);
        Assert.All(Texels(texture), t => Assert.Equal(0u, t)); // not written a second time
        Assert.Equal((1, 1), (texture.Locks, texture.Unlocks));
        // Another text in the same element, and it still has room.
        picture.Resize(2, 1).Fill(new(1, 1, 1, 255));
        picture.Written();
        element.Bounds = new(1, 1, 2, 1);
        Frame(element);
        Assert.Same(texture, Assert.Single(_device.Textures));
        Assert.Equal([0xFF010101u, 0xFF010101, 0xFF010101, 0, 0xFF010101u, 0xFF010101, 0xFF010101, 0], Texels(texture));
        Assert.Equal(0.5f, LastCorners(4)[3].U, 5);
        // One that is wider than its texture: a larger one, and the old one goes.
        picture.Resize(5, 1).Fill(new(2, 2, 2, 255));
        picture.Written();
        Frame(element);
        Assert.Equal((8, 2, 1, 0u, 21u, 1), _device.TextureRequests[1]);
        Assert.Equal((0, 1, 1), (_device.Textures[0].Refs, _device.Textures[1].Refs, _surface.Textures));
        // And one that is only higher.
        picture.Resize(5, 3).Fill(new(3, 3, 3, 255));
        picture.Written();
        element.Bounds = new(1, 1, 5, 3);
        Frame(element);
        Assert.Equal((8, 4, 1, 0u, 21u, 1), _device.TextureRequests[2]);
        Assert.Equal((0, 1, 1), (_device.Textures[1].Refs, _device.Textures[2].Refs, _surface.Textures));
    }

    /// <summary>The card has no room for a larger texture: the one there was stays, and the next try has a larger one.</summary>
    [Fact]
    public void WithoutRoomForALargerTextureTheOldOneStays()
    {
        const int OutOfMemory = unchecked((int)0x8007000E);
        var picture = EnbTextureImage.CreateSurface(4, 2);
        picture.Resize(4, 2).Fill(new(1, 1, 1, 255));
        picture.Written();
        var element = new EnbInterfaceTextElement().Show(picture, new(1, 1, 4, 2));
        // Not even a first one: nothing is held.
        _device.TextureResults.Enqueue(OutOfMemory); // nor for a shared one
        _device.TextureResults.Enqueue(OutOfMemory);
        Assert.Throws<InvalidOperationException>(() => Frame(element));
        Assert.Equal((0, 0), (_surface.Textures, _device.Textures.Count));
        Frame(element);
        Assert.Equal((1, 1), (_surface.Textures, _device.Textures[0].Refs));
        picture.Resize(5, 2).Fill(new(2, 2, 2, 255));
        picture.Written();
        _device.TextureResults.Enqueue(OutOfMemory);
        Assert.Throws<InvalidOperationException>(() => Frame(element));
        Assert.Equal((1, 1, 1), (_surface.Textures, _device.Textures.Count, _device.Textures[0].Refs));
        Frame(element);
        _dx8.SetTexture(0, null);
        Assert.Equal((1, 0, 1), (_surface.Textures, _device.Textures[0].Refs, _device.Textures[1].Refs));
        Assert.Equal(0xFF020202u, Texels(_device.Textures[1])[0]);
    }

    [Fact]
    public void APictureThatChangesWhileItWaitsIsDrawnAsItWas()
    {
        var picture = EnbTextureImage.CreateSurface(2, 2);
        picture.Resize(2, 2).Fill(new(1, 1, 1, 255));
        picture.Written();
        var element = new EnbInterfaceTextElement().Show(picture, new(1, 1, 2, 2));
        _device.TextureResults.Enqueue(unchecked((int)0x8007000E)); // no shared one: it has its own
        _surface.Begin(new(800, 600), 1);
        _surface.Draw(element, EnbUiPlacement.Identity);
        picture.Resize(2, 2).Fill(new(2, 2, 2, 255));
        picture.Written();
        Assert.Equal(0, Draws());
        _surface.Draw(element, EnbUiPlacement.Identity);
        Assert.Equal(1, Draws()); // the first went out before its texture was written over
        _surface.End();
        Assert.Equal(2, Draws());
        Assert.All(Texels(_device.Textures[0]), t => Assert.Equal(0xFF020202u, t));
    }

    [Fact]
    public void ATextureThatNobodyDrawsGoesAndComesBack()
    {
        EnbTextureImage a = Picture(4, High, 1), b = Picture(4, High, 2), c = Picture(4, High, 3);
        EnbInterfaceTextElement Of(EnbTextureImage picture) => new EnbInterfaceTextElement().Show(picture, new(1, 1, 4, 4));
        EnbInterfaceTextElement ea = Of(a), eb = Of(b), ec = Of(c);
        Frame(ea, eb, ec);
        for (uint now = 1000; now <= EnbOwnSurface.KeptFor; now += 1000)
        {
            _dx8.TextureClock = now;
            Frame(ec);
        }
        Assert.Equal(3, _surface.Textures);
        _dx8.TextureClock = EnbOwnSurface.KeptFor + 1001;
        Frame(ec);
        Assert.Equal((1, 0, 0, 1), (_surface.Textures, _device.Textures[0].Refs, _device.Textures[1].Refs, _device.Textures[2].Refs));
        Frame(ea, ec);
        Assert.Equal((2, 4), (_surface.Textures, _device.Textures.Count));
        Assert.Equal(Texels(_device.Textures[0]), Texels(_device.Textures[3]));
    }

    /// <summary>Between two frames the surface holds no texture but its own: the last one that was drawn goes in time too, though nothing else is drawn after it.</summary>
    [Fact]
    public void TheLastTextureOfAFrameIsNotHeldAnyLonger()
    {
        Frame(new EnbInterfaceTextElement().Show(Picture(4, 4), new(0, 0, 4, 4)));
        Assert.Equal((1, 1), (_surface.Textures, _device.Textures.Count));
        _dx8.TextureClock += EnbOwnSurface.KeptFor;
        Frame();
        _dx8.SetTexture(0, null); // the wrapper keeps what it gave to the device last
        Assert.Equal((0, 0), (_surface.Textures, _device.Textures[0].Refs));
    }

    private static EnbTextureImage Text(int width, int height, byte colour)
    {
        var picture = EnbTextureImage.CreateSurface(width, height);
        picture.Resize(width, height).Fill(new(colour, 2, 3, 255));
        picture.Written();
        return picture;
    }

    // The frame at that time; how many calls it was.
    private int DrawsAt(uint now, IEnumerable<EnbInterfaceTextElement> elements)
    {
        _dx8.TextureClock = now;
        _device.Calls.Clear();
        Frame([.. elements]);
        return Draws();
    }

    // Where the upper left texel of the n-th that was drawn last stands on its texture.
    private int TexelOf(int n, int count) => LastCorners(count * 4)[n * 4] is var corner ? (int)Math.Round(corner.V * EnbOwnSurface.PageSize) * EnbOwnSurface.PageSize + (int)Math.Round(corner.U * EnbOwnSurface.PageSize) : 0;

    /// <summary>The names of the sectors, the numbers of a hold: each is a picture of its own, and all are one call to the device from the first frame on, whatever becomes of them.</summary>
    [Fact]
    public void SmallPicturesAreDrawnTogether()
    {
        var pictures = Enumerable.Range(0, 10).Select(i => i == 0 ? Picture(5, 3) : Text(4 + i, 5, (byte)i)).ToArray();
        var elements = pictures.Select((p, i) => new EnbInterfaceTextElement().Show(p, new(i * 20, 1, p.Width, p.Height))).ToArray();
        Assert.Equal((1, 1, 10), (DrawsAt(1000, elements), _surface.Pages, _surface.Textures));
        var page = Assert.Single(_device.Textures);
        Assert.Equal(1 + 10, page.Unlocks); // all of it once, then each
        // The first one, and its edge once more all round it.
        var texels = Texels(page);
        var own = MemoryMarshal.Cast<EnbColor32, uint>(pictures[0].MipLevels[0].PixelsWithoutKeeping().Span);
        for (int y = -1; y <= 3; y++)
            for (int x = -1; x <= 5; x++)
            {
                uint at = own[Math.Clamp(y, 0, 2) * 5 + Math.Clamp(x, 0, 4)];
                Assert.Equal(at & 0xFF00FF00 | (at & 0xFF) << 16 | at >> 16 & 0xFF, texels[(y + 1) * EnbOwnSurface.PageSize + x + 1]);
            }
        var corner = LastCorners(4)[3];
        Assert.Equal((6f / EnbOwnSurface.PageSize, 4f / EnbOwnSurface.PageSize), (corner.U, corner.V));
        Assert.Equal((1, 11), (DrawsAt(1016, elements), page.Unlocks)); // a frame without a change writes nothing

        // One is another one now, and has room at its place: it stays there, with its edge.
        int place = TexelOf(4, 10);
        pictures[4].Resize(3, 3).Fill(new(9, 9, 9, 255));
        pictures[4].Written();
        elements[4].Bounds = new(80, 1, 3, 3);
        Assert.Equal((1, 12, place), (DrawsAt(1032, elements), page.Unlocks, TexelOf(4, 10)));
        texels = Texels(page);
        for (int y = -1; y <= 3; y++) for (int x = -1; x <= 3; x++) Assert.Equal(0xFF090909u, texels[place + y * EnbOwnSurface.PageSize + x]);
        Assert.Equal(3f / EnbOwnSurface.PageSize, LastCorners(40)[4 * 4 + 3].U - LastCorners(40)[4 * 4].U, 1e-6f);

        // It is too large for that: it gets another place, and the next one that is small enough gets the old one.
        pictures[4].Resize(60, 5).Fill(new(8, 8, 8, 255));
        pictures[4].Written();
        elements[4].Bounds = new(80, 1, 60, 5);
        Assert.Equal((1, 13), (DrawsAt(1048, elements), page.Unlocks));
        Assert.NotEqual(place, TexelOf(4, 10));
        Assert.Equal(0xFF080808u, Texels(page)[TexelOf(4, 10)]);
        var late = new EnbInterfaceTextElement().Show(Text(8, 5, 70), new(300, 1, 8, 5));
        Assert.Equal((1, 11, 1), (DrawsAt(1064, [.. elements, late]), _surface.Textures, _surface.Pages));
        Assert.Equal((place, 0xFF460203u), (TexelOf(10, 11), Texels(page)[place]));

        // Nobody draws them any more: all goes.
        for (uint now = 2000; now < 13000; now += 1000) DrawsAt(now, []);
        _dx8.SetTexture(0, null);
        Assert.Equal((0, 0, 0), (_surface.Textures, _surface.Pages, page.Refs));
    }

    /// <summary>What waits to be drawn from a shared texture goes out before its place is written over or given to another; what others do needs nothing.</summary>
    [Fact]
    public void WhatChangesOnASharedOneWhileItWaitsIsDrawnAsItWas()
    {
        var pictures = Enumerable.Range(0, 5).Select(i => Text(4, 4, (byte)i)).ToArray();
        var elements = pictures.Select((p, i) => new EnbInterfaceTextElement().Show(p, new(i * 20, 1, 4, 4))).ToArray();
        DrawsAt(1000, elements);
        void Change(int which, int width, byte colour)
        {
            pictures[which].Resize(width, 4).Fill(new(colour, 0, 0, 255));
            pictures[which].Written();
        }

        _device.Calls.Clear();
        _surface.Begin(new(800, 600), 1);
        for (int i = 0; i < 3; i++) _surface.Draw(elements[i], EnbUiPlacement.Identity);
        Change(4, 4, 77);
        _surface.Draw(elements[4], EnbUiPlacement.Identity);
        Assert.Equal(0, Draws()); // nobody waits for what was there
        Change(1, 4, 78);
        _surface.Draw(elements[1], EnbUiPlacement.Identity);
        Assert.Equal(1, Draws());
        Change(1, 100, 79);
        _surface.Draw(elements[1], EnbUiPlacement.Identity);
        Assert.Equal(2, Draws());
        _surface.Draw(elements[2], EnbUiPlacement.Identity);
        _surface.End();
        Assert.Equal((3, 1), (Draws(), _surface.Pages));
    }

    /// <summary>The same when it was the first that had no room any more with those that waited: it waits with the next ones.</summary>
    [Fact]
    public void WhatBeginsTheNextOnesIsDrawnAsItWasToo()
    {
        EnbTextureImage many = Text(4, 4, 1), one = Text(4, 4, 2);
        EnbInterfaceTextElement each = new EnbInterfaceTextElement().Show(many, new(1, 1, 4, 4)), last = new EnbInterfaceTextElement().Show(one, new(20, 1, 4, 4));
        _surface.Begin(new(800, 600), 1);
        for (int i = 0; i < EnbOwnSurface.MostQuads; i++) _surface.Draw(each, EnbUiPlacement.Identity);
        Assert.Equal(0, Draws());
        _surface.Draw(last, EnbUiPlacement.Identity);
        Assert.Equal(1, Draws());
        one.Resize(4, 4).Fill(new(3, 0, 0, 255));
        one.Written();
        _surface.Draw(last, EnbUiPlacement.Identity);
        Assert.Equal(2, Draws()); // it went out before its place was written over
        _surface.End();
        Assert.Equal(3, Draws());
    }

    /// <summary>A long play: texts of all widths come, change and go. No two ever have the same place, and what has gone makes room.</summary>
    [Fact]
    public void PlacesAreUsedAgain()
    {
        var random = new Random(3);
        var all = new List<EnbInterfaceTextElement>();
        for (int n = 0; n < 3000; n++)
        {
            uint now = 1000 + (uint)n * 100;
            if (all.Count < 60) all.Add(new EnbInterfaceTextElement().Show(EnbTextureImage.CreateSurface(1, 1), new(0, 0, 4, 4)));
            else if (random.Next(3) == 0) all.RemoveAt(random.Next(all.Count));
            foreach (var one in all.Where(e => e.Texture.Width == 1 || random.Next(10) == 0))
            {
                one.Texture.Resize(random.Next(2, 400), random.Next(12, 30)).Fill(new((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), 255));
                one.Texture.Written();
            }

            for (int i = 0; i < all.Count; i++) all[i].Bounds = new(i % 10 * 50, i / 10 * 50, 4, 4);
            Assert.InRange(DrawsAt(now, all), 1, EnbOwnSurface.MostPages * 2);
        }

        Assert.InRange(_surface.Pages, 1, 3);
        // Each has its own colour at its corners, on whatever texture it is: nobody has written over it.
        foreach (var one in all)
        {
            Frame(one);
            var corners = LastCorners(4);
            uint colour = MemoryMarshal.Cast<EnbColor32, uint>(one.Texture.MipLevels[0].PixelsWithoutKeeping().Span)[0];
            colour = colour & 0xFF00FF00 | (colour & 0xFF) << 16 | colour >> 16 & 0xFF;
            int Texel(in Corner c, int less) => ((int)Math.Round(c.V * EnbOwnSurface.PageSize) - less) * EnbOwnSurface.PageSize + (int)Math.Round(c.U * EnbOwnSurface.PageSize) - less;
            Assert.Contains(_device.Textures.Where(static x => x.Refs > 0), x => Texels(x) is var texels && texels[Texel(corners[0], 0)] == colour && texels[Texel(corners[3], 1)] == colour);
        }
    }

    [Fact]
    public void WhenAllIsFullOfWhatHasGoneItIsPutTogetherAnew()
    {
        // Seven of these are a whole one.
        var elements = Enumerable.Range(0, 30).Select(i => new EnbInterfaceTextElement().Show(Text(EnbOwnSurface.WidestShared, EnbOwnSurface.HighestShared, (byte)i), new(i % 2 * 400, i * 10, 40, 5))).ToArray();
        var large = new EnbInterfaceTextElement().Show(Text(EnbOwnSurface.WidestShared + 1, 1, 1), new(0, 500, 40, 5));
        var high = new EnbInterfaceTextElement().Show(Text(1, EnbOwnSurface.HighestShared + 1, 1), new(0, 520, 40, 5));
        Assert.Equal((4 + 2 + 2, 4), (DrawsAt(1000, [.. elements, large, high]), _surface.Pages)); // two found no room, two are too large
        // One of each stays, and there are new ones, which need more than the row that is left.
        var left = elements.Where((_, i) => i % 7 == 0 && i < 28).Concat(Enumerable.Range(0, 6).Select(i => new EnbInterfaceTextElement().Show(Text(EnbOwnSurface.WidestShared - 1, 60, (byte)(100 + i)), new(700, i * 30, 20, 20)))).ToArray();
        for (uint now = 3000; now < 15000; now += 1000) DrawsAt(now, left);
        Assert.Equal((1, 1, 10), (_surface.Pages, DrawsAt(15016, left), _surface.Textures));
        _dx8.SetTexture(0, null);
        var page = _device.Textures.Single(t => t.Refs > 0);
        foreach (int i in new[] { 0, 2, 9 }) Assert.Equal((uint)(i < 4 ? i * 7 : 100 + i - 4), Texels(page)[TexelOf(i, 10)] >> 16 & 0xFF);
    }

    [Fact]
    public void WithoutRoomForASharedOneEachHasItsOwn()
    {
        var elements = Enumerable.Range(0, 6).Select(i => new EnbInterfaceTextElement().Show(Text(4, 4, (byte)i), new(i * 20, 1, 4, 4))).ToArray();
        _device.TextureResults.Enqueue(unchecked((int)0x8007000E));
        Assert.Equal((6, 0, 6), (DrawsAt(1000, elements), _surface.Pages, _surface.Textures));
        // There is room again: they go there with the next look.
        DrawsAt(2000, elements);
        Assert.Equal((1, 6, 1), (_surface.Pages, _surface.Textures, DrawsAt(2016, elements)));
    }

    [Fact]
    public void AnotherSurfaceHasTexturesOfItsOwn()
    {
        var element = new EnbInterfaceTextElement().Show(Picture(4, 4), new(1, 1, 4, 4));
        Frame(element);
        using (var other = new EnbOwnSurface(_dx8))
        {
            other.Begin(new(800, 600), 1);
            other.Draw(element, EnbUiPlacement.Identity);
            other.End();
            Assert.Equal((2, 1, 1), (_device.Textures.Count, other.Textures, _surface.Textures));
        }
        _dx8.SetTexture(0, null); // what was drawn last is held by its stage, as in retail
        Assert.Equal((1, 0), (_device.Textures[0].Refs, _device.Textures[1].Refs));
    }

    [Fact]
    public void QuietFramesMakeNothingNorDoesATextThatChanges()
    {
        var elements = new List<EnbInterfaceTextElement>();
        for (int i = 0; i < 400; i++) elements.Add(new EnbInterfaceTextElement().Show(i % 3 == 0 ? EnbTextureImage.WhiteTexel : Picture(20, 12, i % 40), new(i, i, 20, 12), new EnbRgb(1, 1, 0), clip: i % 2 == 0 ? null : new(i, i, 9.5, 9.5)));
        var text = EnbTextureImage.CreateSurface(40, 14);
        elements.Add(new EnbInterfaceTextElement().Show(text, new(1, 1, 40, 14)));
        int frame = 0;
        void One()
        {
            _dx8.TextureClock += 16;
            text.Resize(33 + frame++ % 31, 14).Fill(new(1, 2, 3, (byte)frame));
            text.Written();
            _surface.Begin(new(800, 600), 1);
            _surface.Draw(elements, EnbUiPlacement.Identity);
            _surface.End();
            _device.Calls.Clear();
            _device.Transforms.Clear();
            _device.Viewports.Clear();
            _device.Materials.Clear();
        }
        One();
        int drawn = _surface.Textures;
        // The device of the test writes down what it is told, which is not what is counted: the same frames on one that keeps nothing.
        EnbInstalledQuiet(elements, text);
        Assert.Equal(268, drawn); // each picture above has its own
    }

    // The frames on a device whose GL answers nothing, as in the client but for the card.
    private static void EnbInstalledQuiet(List<EnbInterfaceTextElement> elements, EnbTextureImage text)
    {
        Rings();
        var before = EnbW3DAssetManager.Instance;
        var gl = new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve);
        var dx8 = new EnbDX8Wrapper(new EnbOpenGlDX8Device(gl, 10, 11, 12, 13, 14, 15, texTransformLocation: 20, texGenLocation: 21, texGenStateLocation: 22)) { Caps = TestCaps.Make(maxWidth: 4096, maxHeight: 4096), TextureClock = 1 };
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = dx8 };
        try
        {
            using var surface = new EnbOwnSurface(dx8);
            int frame = 0;
            void Frame()
            {
                dx8.TextureClock += 16;
                text.Resize(33 + frame++ % 31, 14).Fill(new(1, 2, 3, (byte)frame));
                text.Written();
                surface.Begin(new(800, 600), 1);
                surface.Draw(elements, EnbUiPlacement.Identity);
                surface.End();
            }
            for (int i = 0; i < 200; i++) Frame(); // the textures are made, and the text was as wide as it gets
            EnbAllocations.None(300, Frame);
            Assert.True(surface.Textures > 200);
        }
        finally
        {
            EnbW3DAssetManager.Instance = before;
            Rings();
        }
    }

    [Fact]
    public void NothingIsLeftOfIt()
    {
        var element = new EnbInterfaceTextElement().Show(Picture(4, 4), new(1, 1, 4, 4));
        long blocks = 0;
        for (int i = 0; i < 10; i++) // the device of the test keeps each shared texture, of 4 MB
        {
            using (var one = new EnbOwnSurface(_dx8))
            {
                one.Begin(new(800, 600), 1);
                for (int n = 0; n < 200; n++) one.Draw(element, EnbUiPlacement.Identity); // more than the block of the start holds
                one.End();
                Assert.Equal(1, one.Textures);
            }
            if (i == 0) blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        }
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        _dx8.SetTexture(0, null);
        Assert.All(_device.Textures, t => Assert.Equal(0, t.Refs));
    }
}

/// <summary>The elements on the graphics card, against the picture that the renderer before the ported one drew of them (to six steps of colour at each pixel while both were there); what is kept of it is the mean colour of its squares.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class NextModernSurfaceDriverTests(EnbRealDriver driver)
{
    private const string Means =
        "M2aZM2aZM2aZM2aZM2aZNmSUNGaZM2aZM2aYNGWYM2aZM2aZNGaYM2aZM2aZN2iYO2mXM2aZM2aZM2aZNmeYM2aZOGiXPGmWM2aZM2aZOGqbU36pNGeaM2aZM2aZM2aYNl18M2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZMmSSM2yQOWucM2aZM2aYM2eVM2GPRXKgSnOe" +
        "M2aZM2aZOWeXP2uUNGaYM2aZM2aZM2aZM2aZM2aZM2aZNWeYXIasYYmwM2aZM2aZNGaZM2aZQHCfO2iVMmGPM2WWM2aZOmiWNGaZM2aZM2aZM2aYM2aYM2aZOmiWOGiXM2aZM2aZM2aZM2aZM2aZNGaYNGWVM2aZM2aZM2aZNGaZNWeYNWeZNGaZNGaYPmuVM2aZM2aZ" +
        "M2aZNGaZM2aZM2aYOGSSM2aZM2aZNmeYM2aZNmeXM2aZM2aZM2aZN2eYNmiYM2aZM2aZM2aZM2aZM2aZM2aZM2aZNWSUK05vM2aZNWeZOmiVRmySRXOiUX2oNGaYNGaZOWiXOWeWOWiXOWSKO2ydNmmbM2aZM2aZM2aZM2KSNWCNQmaPN2aVM2WYNGWXMWaRTHmhWYKs" +
        "NWaZOmmXNGaZM2aZM2aZM2aZM2aZM2aZNGSXM2aZM2aZLUplLkdlMluFM2aZL1Z8MmCPM2aZOmeXNV2MPmqTQmuPOGiYNGKQM2aZM2aZM2aZM2aZM2aZM2aZM2aZNmeZOGuXP2+fSXajOmqaM2aZM2aZM2aZM2aZM2aZM2aZMFuJMlh4MlyKMmKSZouuM2aZM2aZM2aZ" +
        "M2aZOW2YTnqUucna3ebucZW4QmqUM2aZM2aZOGiXM2aZOGiWMl6OLFR3NGaYM2aZQ3KgM2aZM2aZM2aZO1qNN2CTOWiXTHmlUn2pVnWXNWWYM2aZNGaZN2eXOGiXN2iYOWqcM2aZOmSNMmORM2aZM2aZM2aZM2aZNmKUNmWWNmiZNWeYN2eZO2yVNGaYM2aZM2aZM2aZ" +
        "QV56TGF4SG+WM2aZQGeQMmORM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZPFx8UGh7QmePPWiWNmaYM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZM2aZ";

    [InstalledRealDriverFact]
    public void ThePictureIsTheOneFromBefore() => driver.Run(s =>
    {
        using var host = new EnbRetailStaticMeshes(new EnbRetailStaticMeshesTests.Files("box.w3d", EnbRetailStaticMeshesTests.BoxFile()), s.Device);
        host.CreateDevice(new EnbOpenGlD3D8(s.Gl, s.Device), s.Width, s.Height, EnbMissingTexture.Load(EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath));
        var random = new Random(7);
        const double Scale = 1.25;
        var elements = new List<EnbInterfaceTextElement>();
        for (int i = 0; i < 120; i++)
        {
            int width = random.Next(1, 40), height = random.Next(1, 30);
            double x = random.NextDouble() * (s.Width / Scale - 50), y = random.NextDouble() * (s.Height / Scale - 50);
            // As large as the picture (a text), or stretched.
            var bounds = i % 3 == 0 ? new EnbUiRect(x, y, random.Next(1, 60), random.Next(1, 40)) : new(x, y, width / Scale, height / Scale);
            EnbUiRect? clip = i % 4 == 0 ? new(x + random.NextDouble() * 10, y + random.NextDouble() * 10, 20, 12.3) : null;
            elements.Add(new EnbInterfaceTextElement().Show(i % 7 == 0 ? EnbTextureImage.WhiteTexel : NextModernSurfaceTests.Picture(width, height, i), bounds,
                i % 5 == 0 ? new EnbRgb((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble()) : null, i % 2 == 0 ? 1 : (float)random.NextDouble(), clip, i % 6 == 0 ? .3f : 1, i % 9 == 0 ? .37f : 1)); // .5 lets an edge run through the middle of pixels, and whose they are the card says
        }

        using var surface = new EnbOwnSurface(host.Dx8);
        EnbWW3D.BeginRender(true, true, new Vector3(0.2f, 0.4f, 0.6f), null);
        surface.Begin(new(s.Width / Scale, s.Height / Scale), Scale);
        surface.Draw(elements, EnbUiPlacement.Identity);
        surface.End();
        EnbWW3D.EndRender(false);
        s.CheckErrors("the ported one");
        var here = s.Window();
        Assert.Equal(1, surface.Pages);
        // And when each was several others before, at the same place or another, in the same textures.
        var texts = elements.Where(static e => e.Texture != EnbTextureImage.WhiteTexel).ToArray();
        var pictures = texts.Select(static e => e.Texture).ToArray();
        foreach (var one in texts) one.Texture = EnbTextureImage.CreateSurface(1, 1);
        foreach (int by in (ReadOnlySpan<int>)[1, 2, 7, 0])
        {
            for (int i = 0; i < texts.Length; i++)
            {
                var from = pictures[(i + by) % pictures.Length];
                from.MipLevels[0].PixelsWithoutKeeping().Span.CopyTo(texts[i].Texture.Resize(from.Width, from.Height));
                texts[i].Texture.Written();
            }

            EnbWW3D.BeginRender(true, true, new Vector3(0.2f, 0.4f, 0.6f), null);
            surface.Begin(new(s.Width / Scale, s.Height / Scale), Scale);
            surface.Draw(elements, EnbUiPlacement.Identity);
            surface.End();
            EnbWW3D.EndRender(false);
        }

        s.CheckErrors("what was written over");
        for (int i = 0; i < texts.Length; i++) texts[i].Texture = pictures[i];
        var shared = s.Window();
        int others = 0;
        for (int y = 0; y < s.Height; y++)
            for (int x = 0; x < s.Width; x++)
                if (!Picture.Near(here[x, y] | 0xFF000000, shared[x, y] | 0xFF000000, 2)) others++;
        Assert.Equal(0, others);

        // Each square of 32 pixels by its mean colour.
        var means = new List<byte>();
        for (int top = 0; top < s.Height; top += 32)
            for (int left = 0; left < s.Width; left += 32)
            {
                var (r, g, b, n) = (0, 0, 0, 0);
                for (int y = top; y < Math.Min(s.Height, top + 32); y++)
                    for (int x = left; x < Math.Min(s.Width, left + 32); x++, n++) (r, g, b) = (r + (int)(here[x, y] >> 16 & 255), g + (int)(here[x, y] >> 8 & 255), b + (int)(here[x, y] & 255));
                means.AddRange([(byte)((r + n / 2) / n), (byte)((g + n / 2) / n), (byte)((b + n / 2) / n)]);
            }

        int drawn = 0;
        for (int y = 0; y < s.Height; y++) for (int x = 0; x < s.Width; x++) if ((here[x, y] & 0xFFFFFF) != (here[0, 0] & 0xFFFFFF)) drawn++;
        Assert.True(drawn > 20_000, $"{drawn} pixels were drawn");
        byte[] wanted = Convert.FromBase64String(Means);
        Assert.Equal(wanted.Length, means.Count);
        var wrong = Enumerable.Range(0, wanted.Length).Where(i => Math.Abs(wanted[i] - means[i]) > 2).Select(i => $"square {i / 3}, colour {i % 3}: {wanted[i]} was, {means[i]} is").ToArray();
        Assert.True(wrong.Length == 0, string.Join('\n', wrong.Take(12)));
    });
}
