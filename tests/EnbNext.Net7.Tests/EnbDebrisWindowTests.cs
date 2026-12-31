using System.Globalization;
using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatCommandTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The debris that passes the ship (006B8F20 and its window 0053D250).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbDebrisWindowTests : IDisposable
{
    private readonly EnbChatCommandTests _client = new();

    public void Dispose() => _client.Dispose();

    private static EnbDebrisWindow Window(EnbSClient client) => Assert.IsType<EnbDebrisWindow>(client.MainView1354!.Interface138);

    private static uint Hash<T>(ReadOnlySpan<T> items) where T : unmanaged
    {
        uint hash = 0x811C9DC5;
        if (typeof(T) == typeof(byte)) foreach (byte b in System.Runtime.InteropServices.MemoryMarshal.AsBytes(items)) hash = (hash ^ b) * 0x01000193;
        else foreach (uint word in System.Runtime.InteropServices.MemoryMarshal.Cast<T, uint>(items)) hash = (hash ^ word) * 0x01000193;
        return hash;
    }

    private static EnbDebrisField Make(int primitive = 0, bool additive = true, float spacing = 100f, float blur = 0f)
        => new(spacing, 2f, 10f, 600f, new Vector4(1f, 0.5f, 0.25f, 0.75f), additive, null, 0.9f, 0.1f, primitive, 2, blur);

    private static EnbRenderInfoClass Looking(Vector3 from)
    {
        var camera = new EnbCameraClass();
        camera.SetPosition(from);
        return new EnbRenderInfoClass(camera);
    }

    /// <summary>What the raw 006B9BF0 and 006BB640 make of forty fields before forty cameras, bit for bit: each number that went in, then how many specks there are, how near and how far, and the hashes of their places, colours, pictures and of the
    /// other ends of the lines. The simulator answers itself: the copy of the camera, its planes, floor and ceil, and the calls that draw.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSpecksAreThoseOfRetail() => Rig.With(rig =>
    {
        EnbWW3D.StaticSortAdmissionEnabled = false;
        int most = 0;
        foreach (string line in EnbDebrisRuns.Rows.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] row = line.Split(' ');
            int next = 2;
            float F() => BitConverter.UInt32BitsToSingle(uint.Parse(row[next++], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            uint U() => uint.Parse(row[next++], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            Vector3 V() => new(F(), F(), F());
            int primitive = row[0][0] - '0';
            bool additive = row[1] == "1";
            var camera = new EnbCameraClass();
            var m = new EnbMatrix3D { M11 = F(), M12 = F(), M13 = F(), M14 = F(), M21 = F(), M22 = F(), M23 = F(), M24 = F(), M31 = F(), M32 = F(), M33 = F(), M34 = F() };
            camera.SetTransform(in m);
            var plane = new Vector2(F(), F());
            camera.SetProjectionBounds(-plane, plane);
            camera.SetClipPlanes(F(), F());
            float spacing = F(), size = F(), nearest = F(), farthest = F();
            var colour = new Vector4(F(), F(), F(), F());
            float fadeIn = F(), fadeOut = F(), brightness = F(), blur = F();
            var field = new EnbDebrisField(spacing, size, nearest, farthest, colour, additive, null, fadeIn, fadeOut, primitive, 0, blur) { BrightnessC8 = brightness };
            field.Move(V());
            field.Move(V());
            var rinfo = new EnbRenderInfoClass(camera);
            field.Render(ref rinfo);
            int count = int.Parse(row[next++], CultureInfo.InvariantCulture);
            Assert.Equal((line[..60], count), (line[..60], field.CountD4));
            Assert.Equal((U(), U()), (BitConverter.SingleToUInt32Bits(field.Nearest94), BitConverter.SingleToUInt32Bits(field.Farthest98)));
            Assert.Equal((line[..60], U(), U()), (line[..60], Hash(field.Places), Hash(field.Colours)));
            uint pictures = U(), tails = U(), ends = U();
            if (primitive < 2) Assert.Equal((pictures, true, true), (Hash(field.Pictures), field.LinePictures.IsEmpty, field.Tails.IsEmpty));
            else
            {
                Assert.Equal((line[..60], pictures, tails), (line[..60], Hash(field.LinePictures), Hash(field.Tails)));
                if (additive) Assert.True(field.TailColours.IsEmpty);
                else Assert.Equal(ends, Hash(field.TailColours));
            }
            Assert.Equal(count * (primitive switch { 0 => 1, 1 => 2, 2 => 4, _ => 8 }), field.GetNumPolys());
            most = Math.Max(most, count);
            field.ReleaseRef();
        }
        Assert.Equal(EnbDebrisField.Capacity, most);
    });

    /// <summary>How they are drawn: added to the picture or laid over it, and what is laid over it waits for its turn in the list of the static sort.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HowTheyAreDrawn() => Rig.With(rig =>
    {
        bool admission = EnbWW3D.StaticSortAdmissionEnabled;
        var list = EnbWW3D.StaticSortList;
        try
        {
            for (int primitive = 0; primitive < 4; primitive++)
                foreach (bool additive in new[] { true, false })
                {
                    var field = Make(primitive, additive);
                    Assert.Equal((additive ? 0x94033u : 0xD80BBu, 0x10006, true), (field.PointsC0?.Shader ?? field.LinesC4!.Shader, field.GetClassId(), field.IsForceVisible()));
                    Assert.Equal((primitive < 2 ? primitive : -1, primitive < 2 ? -1 : primitive - 2), (field.PointsC0?.PointMode ?? -1, field.LinesC4?.Mode ?? -1));
                    if (field.PointsC0 is { } p) Assert.Equal(2, p.FrameLog2Width);
                    var rinfo = Looking(new Vector3(50f, 60f, 70f));
                    EnbWW3D.StaticSortAdmissionEnabled = false;
                    field.Render(ref rinfo);
                    Assert.True(field.CountD4 > 100);
                    Assert.Equal(2f, field.PointsC0?.DefaultSize ?? field.LinesC4!.DefaultSize);
                    int before = field.CountD4;

                    // What is added waits in the list and is drawn with it; what is laid over the picture goes at once (level 0 of 0093CE90).
                    var waiting = new EnbStaticSortList();
                    EnbWW3D.StaticSortList = waiting;
                    EnbWW3D.StaticSortAdmissionEnabled = true;
                    int held = field.RefCount;
                    var elsewhere = Looking(new Vector3(5000f, 60f, 70f));
                    field.Render(ref elsewhere);
                    Assert.Equal((additive, additive ? held + 1 : held), (before == field.CountD4, field.RefCount));
                    EnbWW3D.StaticSortAdmissionEnabled = false;
                    waiting.RenderBuckets(ref elsewhere, EnbWW3D.MeshRenderer!);
                    Assert.Equal(held, field.RefCount);
                    Assert.NotEqual(before, field.CountD4);
                    field.ReleaseRef();
                }
        }
        finally
        {
            EnbWW3D.StaticSortAdmissionEnabled = admission;
            EnbWW3D.StaticSortList = list;
        }
        rig.Said.Clear();
        var none = Make(4);
        Assert.Equal(["115"], rig.Said);
        Assert.Null(none.PointsC0 as object ?? none.LinesC4);
        var copy = (EnbDebrisField)Make(1).Clone();
        Assert.Equal(["115", "161"], rig.Said);
        Assert.Equal((100f, 2f, 600f, 1), (copy.Spacing8C, copy.Size90, copy.Farthest98, copy.Primitive104));
        rig.Said.Clear();
    });

    /// <summary>006BB640: the first wind makes no step.</summary>
    [Fact]
    public void TheWind()
    {
        var field = Make();
        field.Move(new Vector3(1f, 2f, 3f));
        Assert.Equal((Vector3.Zero, new Vector3(1f, 2f, 3f)), (field.StepE8, field.WindF8));
        field.Move(new Vector3(5f, 5f, 5f));
        Assert.Equal((new Vector3(-4f, -3f, -2f), new Vector3(5f)), (field.StepE8, field.WindF8));
        field.Move(new Vector3(1e-30f, 0f, 0f));
        field.Move(Vector3.Zero);
        Assert.Equal(new Vector3(1e-30f, 0f, 0f), field.StepE8); // a square that is too small for a float still counts, for the unit has more room above and below
        field.Move(new Vector3(7f));
        Assert.Equal(new Vector3(1e-30f, 0f, 0f), field.StepE8);
        field.ReleaseRef();
    }

    /// <summary>What settings.ini may say, and what is made of it (0053D250).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheFileSays() => Rig.With(rig =>
    {
        using var ini = new EnbIniClass();
        void Put(int number, params string[] pairs)
        {
            foreach (string pair in pairs)
            {
                int at = pair.IndexOf('=', StringComparison.Ordinal);
                ini.PutString(System.Text.Encoding.Latin1.GetBytes($"Debris{number:00}\0"), System.Text.Encoding.Latin1.GetBytes(pair[..at] + "\0"), System.Text.Encoding.Latin1.GetBytes(pair[(at + 1)..] + "\0"));
            }
        }
        Put(0, "Nothing=1");
        Put(1, "Spacing=50", "Size=3", "MinDist=-5", "MaxDist=0.5", "R=0.1", "G=0.2", "B=0.3", "A=0.4", "Additive=0", "FadeIn=0", "FadeOut=7", "Primitive=3", "RowsColumnsLog2=9", "BlurTime=20");
        Put(2, "MinDist=100", "MaxDist=100", "FadeIn=0.5", "FadeOut=0.25", "Primitive=1", "RowsColumnsLog2=3");
        Put(3, "FadeIn=0.2", "FadeOut=0.4", "RowsColumnsLog2=-1");
        Put(5, "Spacing=1"); // no 4: nothing behind it is read
        var window = new EnbDebrisWindow(null, null, ini);
        Assert.Equal(4, window.FieldCount);
        var f = window.Field(0);
        Assert.Equal((200f, 0.0001f, 0f, 900f, Vector4.One, true), (f.Spacing8C, f.Size90, f.Nearest94, f.Farthest98, f.Colour9C, f.AdditiveB8));
        Assert.Equal(((0.01f + 1f) * 0.5f, 0.01f, 0, 0f, (byte)0), (f.FadeInAC, f.FadeOutB0, f.Primitive104, f.BlurTimeF4, f.PointsC0!.FrameLog2Width));
        f = window.Field(1);
        Assert.Equal((50f, 3f, 0f, 1f, new Vector4(0.1f, 0.2f, 0.3f, 0.4f), false), (f.Spacing8C, f.Size90, f.Nearest94, f.Farthest98, f.Colour9C, f.AdditiveB8));
        Assert.Equal(((0.99f + 1f) * 0.5f, 0.99f, 3, 20f), (f.FadeInAC, f.FadeOutB0, f.Primitive104, f.BlurTimeF4));
        f = window.Field(2);
        Assert.Equal((100f, 100f * 1.1f, 0.5f, 0.25f, 1, (byte)3), (f.Nearest94, f.Farthest98, f.FadeInAC, f.FadeOutB0, f.Primitive104, f.PointsC0!.FrameLog2Width));
        f = window.Field(3);
        Assert.Equal(((0.4f + 1f) * 0.5f, 0.4f, (byte)4), (f.FadeInAC, f.FadeOutB0, f.PointsC0!.FrameLog2Width));
        window.Release();
        // No more than 16 pictures across and down. The points have that limit too (EnbPointGroupClass.SetFrameLog2Width), but behind the byte the number becomes: 256 would be 0 there.
        foreach (var (said, taken) in new[] { (3, 3), (4, 4), (5, 4), (9, 4), (256, 4) })
        {
            using var one = new EnbIniClass();
            one.PutString("Debris00\0"u8, "RowsColumnsLog2\0"u8, System.Text.Encoding.Latin1.GetBytes(said + "\0"));
            window = new EnbDebrisWindow(null, null, one);
            Assert.Equal((byte)taken, window.Field(0).PointsC0!.FrameLog2Width);
            window.Release();
        }
    });

    /// <summary>In a client that made itself: the last window of the main view, open, one field for each section of the installed settings.ini with its texture; and each picture has the specks round the camera.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientHasIt() => _client.With(client =>
    {
        var view = client.MainView1354!;
        var window = Window(client);
        IEnbMainViewInterface? last = null;
        int stand = 0, at = 0;
        for (var node = view.Windows08.Head; node is not null; node = node.Next0, at++)
        {
            last = EnbSList<IEnbMainViewInterface>.DataOf(node);
            if (ReferenceEquals(last, window)) stand = at;
            if (ReferenceEquals(last, view.Interface1DC)) Assert.Equal(0, stand); // the sky is before it
        }
        Assert.True(stand > 0);
        Assert.Equal((true, 2), (window.Open7C, window.Count3C));
        using var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(EnbClientGameObject.Files!, "settings.ini"));
        int sections = 0;
        while (ini.FindSection(System.Text.Encoding.Latin1.GetBytes($"Debris{sections:00}\0")) is not null) sections++;
        Assert.True(sections > 1);
        Assert.Equal(sections, window.FieldCount);
        for (int i = 0; i < sections; i++)
        {
            var field = window.Field(i);
            byte[] section = System.Text.Encoding.Latin1.GetBytes($"Debris{i:00}\0");
            Assert.Equal((ini.GetFloat(section, "Spacing\0"u8, 200f), ini.GetFloat(section, "MaxDist\0"u8, 900f)), (field.Spacing8C, field.Farthest98));
            var name = new byte[0x40];
            var texture = field.PointsC0 is { } points ? points.Texture : field.LinesC4!.Texture;
            Assert.Equal(ini.GetString(section, "Texture\0"u8, "\0"u8, name) != 0, texture is not null);
            if (texture is not null) Assert.Equal(System.Text.Encoding.Latin1.GetString(name, 0, EnbIniClass.StrLen(name)), texture.Name, ignoreCase: true);
        }
        Assert.Same(view.GameScene, window.Field(window.Shown9C).Scene);

        // The client itself draws them, in each picture where the camera is.
        Frame(client);
        var shown = window.Field(window.Shown9C);
        Assert.True(shown.CountD4 > 0, "the picture of the main view has them");

        // Another kind of debris, as the server names it with the sector (+0x10F4), an influence, and one there is not.
        client.Value10F4 = 1;
        Frame(client);
        Assert.Equal((1, null, (object)view.GameScene!), (window.Shown9C, (object?)shown.Scene, (object?)window.Field(1).Scene));
        Assert.True(window.Field(1).CountD4 > 0);
        client.Value10F4 = 0xFFFFFFFF;
        Frame(client);
        Assert.Equal((sections - 1, (object)view.GameScene!), (window.Shown9C, (object?)window.Field(sections - 1).Scene));
        client.Value10F4 = 0;
        Frame(client);
        Assert.Equal((0, (object)view.GameScene!), (window.Shown9C, (object?)shown.Scene));

        view.ApplyInterfaceValue(0.25f);
        Assert.Equal(0.25f, shown.BrightnessC8);
        view.ApplyInterfaceValue(-1f);
        Assert.Equal(0f, shown.BrightnessC8);
        view.ApplyInterfaceValue(3f);
        Assert.Equal(1f, shown.BrightnessC8);
        view.Interface138!.Move0053E470(new Vector3(1f, 2f, 3f));
        Assert.Equal(new Vector3(1f, 2f, 3f), shown.WindF8);

        // It goes with its scene when the client changes its mode, and another one is chosen while it is closed.
        window.Close();
        Assert.Equal((false, null), (window.Open7C, shown.Scene));
        window.SelectView(1);
        Assert.Equal((1, null), (window.Shown9C, window.Field(1).Scene));
        window.Open();
        Assert.Same(view.GameScene, window.Field(1).Scene);
        window.SelectView(0);
        Assert.Empty(_client.Reports);
    });

    /// <summary>A flight through them takes nothing from the garbage collector.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFlightMakesNoGarbage() => _client.With(client =>
    {
        var window = Window(client);
        int most = 0;                   // indices of the lines, which retail counts in 16 bits
        for (int number = 0; number < window.FieldCount; number++)
        {
            client.Value10F4 = (uint)number;
            Frame(client);
            var field = window.Field(number);
            var rinfo = Looking(default);
            float z = 0f;
            int seen = 0;
            bool admission = EnbWW3D.StaticSortAdmissionEnabled;
            EnbWW3D.StaticSortAdmissionEnabled = false;
            EnbAllocations.None(200, () =>
            {
                rinfo.Camera.SetPosition(new Vector3(3f * z, z, z += 7f));
                field.Move(new Vector3(z, 0f, 1f));
                field.Render(ref rinfo);
                seen += field.CountD4;
                if (field.LinesC4 is { } lines) most = Math.Max(most, field.CountD4 * (lines.Mode == 0 ? 12 : 24));
            });
            EnbWW3D.StaticSortAdmissionEnabled = admission;
            Assert.True(seen > 200);
        }
        Assert.InRange(most, 1, 0xFFFF);
        for (int i = 0; i < 5; i++) Frame(client);
        EnbAllocations.None(200, () => Frame(client));
    });

    /// <summary>A hundred of them leave nothing behind.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothing() => _client.With(client =>
    {
        var view = client.MainView1354!;
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbClientGameObject.Files!, "settings.ini");
        void Once(int i)
        {
            var window = new EnbDebrisWindow(view, view.GameScene, ini);
            window.Load();
            window.Open();
            window.SelectView((uint)(i % window.FieldCount));
            var rinfo = Looking(new Vector3(i));
            bool admission = EnbWW3D.StaticSortAdmissionEnabled;
            EnbWW3D.StaticSortAdmissionEnabled = false;
            window.Field(window.Shown9C).Render(ref rinfo);
            EnbWW3D.StaticSortAdmissionEnabled = admission;
            Assert.True(window.Field(window.Shown9C).CountD4 > 0);
            rinfo.Camera.ReleaseRef();
            window.Count3C++;
            window.SetView(null, false);
            window.Release();
            if (window.Count3C > 0) window.Release();
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
        }
        (long, long, long, long, long) Now() => (EnbManagedHandles.Live, EnbSignalMap.Interface.Count, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        for (int i = 0; i < 12; i++) Once(i);
        var before = Now();
        // The textures stay with the asset manager: how often each is held.
        var window = Window(client);
        var textures = Enumerable.Range(0, window.FieldCount).Select(i => window.Field(i).PointsC0?.Texture ?? window.Field(i).LinesC4?.Texture).OfType<EnbTextureClass>().ToArray();
        Assert.NotEmpty(textures);
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        dx8.SetTexture(0, null);        // the one of the last draw is held there too
        int[] held = [.. textures.Select(texture => texture.RefCount)];
        for (int i = 0; i < 102; i++) Once(i);
        Assert.Equal(before, Now());
        dx8.SetTexture(0, null);
        Assert.Equal(held, textures.Select(texture => texture.RefCount));
    });

    /// <summary>0050C690 opens it, before the client has any mode.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItIsOpenFromTheStart() => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        var client = new EnbSClient { FrameTime = 1000, PlayerObjectId = 9, ShipObjectId = 9, StartId1138 = 0x11121314, Options = EnbSClientSequenceTests.OwnOptions() };
        EnbSClientSequenceTests.GiveNobody(client);
        client.MakeParts();
        Assert.True(Window(client).Open7C);
        EnbSClientSequenceTests.EndClient(client);
    });
}
