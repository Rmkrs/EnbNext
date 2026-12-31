using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The client's splines (004845F0, 00484810, 00484AB0, 00485440, 00486F60, 00487660, 00488500; the curves
/// 008D43B0..008D6A50).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class EnbSplineDatabaseTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly List<int> _lines = [];
    private readonly string _folder = Directory.CreateTempSubdirectory("enbspline").FullName;

    public EnbSplineDatabaseTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        Directory.Delete(_folder, true);
    }

    private static float At(EnbCurve1D* curve, float time)
    {
        float value;
        curve->Vt->Evaluate(curve, time, &value);
        return value;
    }

    private static EnbCurve1D* Curve(bool spline, bool looping, params (float Value, float Time)[] keys)
    {
        var curve = spline ? EnbCatmullRomSpline1D.New() : EnbCurve1D.NewLinear();
        curve->Vt->SetLooping(curve, looping);
        foreach (var (value, time) in keys) curve->Vt->AddKey(curve, value, time, 0);
        return curve;
    }

    private static uint Crc(string name) => EnbCRC.CString(name);

    // ---- a file ----

    private static byte[] Chunk(uint id, Action<BinaryWriter> body)
    {
        var inner = new MemoryStream();
        body(new BinaryWriter(inner));
        var outer = new MemoryStream();
        var w = new BinaryWriter(outer);
        w.Write(id);
        w.Write((uint)inner.Length);
        w.Write(inner.ToArray());
        return outer.ToArray();
    }

    private static void Text(BinaryWriter w, string text)
    {
        w.Write(text.Length + 1);
        w.Write(System.Text.Encoding.Latin1.GetBytes(text + "\0"));
    }

    private static byte[] Spline(EnbSplineType type, string name, Action<BinaryWriter>? data = null, string? description = null)
        => Chunk(description is null ? 0x810u : 0x811u, w =>
        {
            w.Write((int)type);
            w.Write(name.Length + 1);
            w.Write(0x55u);
            for (uint i = 0; i < 6; i++) w.Write(i + 1);
            w.Write(System.Text.Encoding.Latin1.GetBytes(name + "\0"));
            if (description is not null) Text(w, description);
            data?.Invoke(w);
        });

    private static Action<BinaryWriter> Keys(bool tangents, bool looping, params (float Value, float Time)[] keys) => w =>
    {
        w.Write(looping);
        w.Write(keys.Length);
        foreach (var (value, time) in keys)
        {
            w.Write(value);
            w.Write(time);
            w.Write(7u);
            if (!tangents) continue;
            w.Write(100f);
            w.Write(200f);
        }
    };

    private static void Apply(EnbSplineDatabase* database, byte[] data)
    {
        fixed (byte* p = data) database->ApplyPacket(p, data.Length);
    }

    private EnbSplineDatabase* Load(out bool loaded, uint version, params byte[][] splines)
    {
        var file = new List<byte>();
        file.AddRange(Chunk(0x800, w => { w.Write(version); w.Write(splines.Length); w.Write(0L); }));
        file.AddRange(Chunk(0x808, w => { w.Write(2); Text(w, "one"); w.Write(0); }));
        foreach (var s in splines) file.AddRange(s);
        File.WriteAllBytes(Path.Combine(_folder, "splines.wsd"), [.. file]);
        var database = EnbSplineDatabase.New();
        loaded = database->LoadFile(new EnbRawFileFactory(_folder), "splines.wsd"u8);
        return database;
    }

    [Fact]
    public void ALinearCurveGoesFromKeyToKeyAndALoopingOneOverTheEnd()
    {
        // Out of order: the curve sorts by time.
        var curve = Curve(false, false, (6f, 0.75f), (2f, 0.25f));
        Assert.Equal((2f, 2f, 4f, 6f, 6f), (At(curve, 0f), At(curve, 0.25f), At(curve, 0.5f), At(curve, 0.75f), At(curve, 1f)));
        curve->Vt->SetLooping(curve, true);
        // From the last key to the first over 1 - 0.75 + 0.25.
        Assert.Equal(4.8f, At(curve, 0.9f), 5);
        Assert.Equal(3.2f, At(curve, 0.1f), 5);
        Assert.Equal(4f, At(curve, 0.5f));
        curve->Vt->RemoveKey(curve, 0);
        Assert.Equal(1, curve->Vt->KeyCount(curve));
        float value, time;
        curve->Vt->GetKey(curve, 0, &value, &time, null);
        Assert.Equal((6f, 0.75f), (value, time));
        EnbCurve1D.Free(curve);
    }

    [Fact]
    public void ASplineWeighsItsTangentsByTheIntervals()
    {
        var curve = Curve(true, false, (0f, 0f), (1f, 0.25f), (3f, 1f));
        Assert.Equal(2.1875f, At(curve, 0.625f));
        var expected = new (float, float)[] { (0f, 0.125f), (0.75f, 2.25f), (0.75f, 0f) };
        for (int i = 0; i < 3; i++)
        {
            float tangentIn, tangentOut;
            curve->Vt->GetTangents(curve, i, &tangentIn, &tangentOut);
            Assert.Equal(expected[i], (tangentIn, tangentOut));
        }
        Assert.Equal((0f, 0f, 1f, 3f, 3f), (At(curve, -1f), At(curve, 0f), At(curve, 0.25f), At(curve, 1f), At(curve, 2f)));
        EnbCurve1D.Free(curve);

        // The last key is the first one's copy: both ends take (1 - 3) / 2, times 2 * interval / both intervals.
        curve = Curve(true, true, (0f, 0f), (1f, 0.25f), (3f, 0.5f), (0f, 1f));
        curve->Vt->UpdateTangents(curve);
        float ignored, first, last;
        curve->Vt->GetTangents(curve, 0, &ignored, &first);
        curve->Vt->GetTangents(curve, 3, &last, &ignored);
        Assert.Equal(-2f / 3f, first, 6);
        Assert.Equal(-4f / 3f, last, 6);
        EnbCurve1D.Free(curve);

        // One key is its value at any time.
        curve = Curve(true, false, (5f, 0.5f));
        Assert.Equal((5f, 5f), (At(curve, 0f), At(curve, 9f)));
        EnbCurve1D.Free(curve);
    }

    private static (float In, float Out) Tangents(EnbCurve1D* curve, int index)
    {
        float tangentIn, tangentOut;
        curve->Vt->GetTangents(curve, index, &tangentIn, &tangentOut);
        return (tangentIn, tangentOut);
    }

    [Fact]
    public void TangentsAreMadeOnceAndAgainAfterAChange()
    {
        var curve = Curve(true, false, (0f, 0f), (1f, 0.25f), (3f, 1f));
        var spline = (EnbCatmullRomSpline1D*)curve;
        Assert.True(spline->TangentsDirty);
        At(curve, 0.5f);
        Assert.False(spline->TangentsDirty);
        // Set after an evaluation they are used: half way t3 - 2 t2 + t is 0.125.
        curve->Vt->SetTangents(curve, 0, 0f, 8f);
        curve->Vt->SetTangents(curve, 1, 0f, 0f);
        Assert.Equal(0.5f + 8f * 0.125f, At(curve, 0.125f));
        // The same loop flag changes nothing, the other one has them made again: both ends (1 - 1) / 2.
        curve->Vt->SetLooping(curve, false);
        Assert.False(spline->TangentsDirty);
        curve->Vt->SetLooping(curve, true);
        At(curve, 0.5f);
        Assert.Equal(((0f, 0f), (0.75f, 2.25f)), (Tangents(curve, 0), Tangents(curve, 1)));
        EnbCurve1D.Free(curve);
    }

    [Fact]
    public void AKeyOfATimeThatIsThereGoesBeforeIt()
    {
        foreach (bool isSpline in (bool[])[false, true])
        {
            var curve = Curve(isSpline, false, (1f, 0.5f), (3f, 0.75f));
            Assert.Equal(0, curve->Vt->AddKey(curve, 2f, 0.5f, 0));
            float value;
            curve->Vt->GetKey(curve, 0, &value, null, null);
            Assert.Equal(2f, value);
            EnbCurve1D.Free(curve);
        }
    }

    [Fact]
    public void ASecondSplineOfANameInAFileHasItsTangentsMadeAtOnce()
    {
        var database = Load(out bool loaded, 0x100, Spline(EnbSplineType.CatmullRom, "a", Keys(true, false, (9f, 0f), (9f, 0.5f), (9f, 1f))),
            Spline(EnbSplineType.CatmullRom, "a", Keys(true, false, (0f, 0f), (1f, 0.25f), (3f, 1f))));
        Assert.True(loaded);
        var curve = database->FindSpline(Crc("a"))->Curve;
        Assert.False(((EnbCatmullRomSpline1D*)curve)->TangentsDirty);
        Assert.Equal(((0f, 0.125f), (0.75f, 2.25f), (0.75f, 0f)), (Tangents(curve, 0), Tangents(curve, 1), Tangents(curve, 2)));
        EnbSplineDatabase.Delete(database);
    }

    [Fact]
    public void ABucketIsHandedOnWhenItsSplinesGo()
    {
        // Three names of one bucket, loaded twice: the first load's nodes give the bucket back.
        var names = new List<string>();
        for (int i = 0; names.Count < 3; i++)
            if ((Crc("s" + i) & 0x1FF) == (Crc("s0") & 0x1FF)) names.Add("s" + i);
        var database = Load(out bool loaded, 0x100, [.. names.Select(n => Spline(EnbSplineType.Linear, n, Keys(false, false, (1f, 0f))))]);
        Assert.True(loaded);
        Assert.Equal((3, 1), (database->Count, database->UsedBuckets));
        Assert.True(database->LoadFile(new EnbRawFileFactory(_folder), "splines.wsd"u8));
        Assert.Equal((3, 1), (database->Count, database->UsedBuckets));
        // The list is the first, the third, the second. Without its last one the third ends the bucket.
        var third = database->Find(Crc(names[2]));
        Assert.Equal(0u, third->Flags & 3);
        var spline = database->FindSpline(Crc(names[1]));
        database->Remove(database->Find(Crc(names[1])));
        EnbSpline.Delete(spline);
        Assert.Equal(2u, third->Flags & 3);
        Assert.True(database->Find(Crc(names[1])) == null);
        // Without the first one the third is the first and the last.
        spline = database->FindSpline(Crc(names[0]));
        database->Remove(database->Find(Crc(names[0])));
        EnbSpline.Delete(spline);
        Assert.Equal((3u, 1, 1), (third->Flags & 3, database->Count, database->UsedBuckets));
        EnbSplineDatabase.Delete(database);
    }

    private static int s_deleted;

    private static void* CountedDelete(EnbCurve1D* curve, byte flags)
    {
        s_deleted += flags;
        return curve;
    }

    [Fact]
    public void ASplineDeletesItsCurve()
    {
        var database = EnbSplineDatabase.New();
        Apply(database, Packet(1, w => { w.Write(1u); w.Write((byte)3); w.Write(false); w.Write(1); w.Write(8f); w.Write(0f); }));
        var curve = database->FindSpline(1)->Curve;
        var counted = stackalloc EnbCurve1DVt[1];
        *counted = *curve->Vt;
        counted->ScalarDeletingDestructor = &CountedDelete;
        curve->Vt = counted;
        s_deleted = 0;
        EnbSplineDatabase.Delete(database);
        Assert.Equal(1, s_deleted);
        curve->Vt = EnbCurve1D.LinearTable;
        EnbCurve1D.Free(curve);
    }

    [Fact]
    public void AFileGivesEveryTypeAndASecondSplineOfANameGivesItsKeys()
    {
        var database = Load(out bool loaded, 0x100,
            Spline(EnbSplineType.Colour, "sun"),
            Spline(EnbSplineType.Linear, "sun_R", Keys(false, false, (1f, 0f), (3f, 1f)), "red"),
            Spline(EnbSplineType.CatmullRom, "sun_G", Keys(true, true, (4f, 0f), (4f, 1f))),
            Spline(EnbSplineType.CatmullRom, "sun_B", Keys(true, false, (0f, 0f), (1f, 0.25f), (3f, 1f))),
            Spline(EnbSplineType.Blend, "mix", w => { Keys(true, false, (0.5f, 0.5f))(w); Text(w, "sun_R"); Text(w, "sun_G"); }),
            Spline(EnbSplineType.Blend, "mix2", w => { Keys(true, false, (0.5f, 0.5f))(w); w.Write(Crc("sun_B")); w.Write(Crc("sun_R")); }, "two"),
            Spline(EnbSplineType.Linear, "sun_R", Keys(false, true, (5f, 0f), (7f, 0.5f), (9f, 1f))));
        Assert.True(loaded);
        Assert.True(database->HasSplines);
        Assert.Equal(6, database->Count);
        Assert.Equal("splines.wsd", new string((sbyte*)database->FileName));
        Assert.Equal(3, database->Texts.ActiveCount);
        Assert.Equal(0, database->Texts.Vector[0]);
        Assert.Equal("one", new string((sbyte*)database->Texts.Vector[1]));

        var sun = database->FindSpline(Crc("sun"));
        Assert.True(sun->Curve == null && sun->Description == null);
        Assert.Equal((Crc("sun_R"), Crc("sun_G"), Crc("sun_B")), (sun->RedCrc, sun->GreenCrc, sun->BlueCrc));
        Assert.Equal((0x55, 1u, 2u, 3u, 4u), (sun->ByteD, sun->Word10, sun->Word14, sun->Word18, sun->Word1C));
        var red = database->FindSpline(Crc("sun_R"));
        // The first one's name, description and object, the second one's keys and loop.
        Assert.Equal("red", new string((sbyte*)red->Description));
        Assert.True(red->IsColourPart && red->Curve->Looping);
        Assert.Equal((3, 6f), (red->Curve->Vt->KeyCount(red->Curve), At(red->Curve, 0.25f)));
        // The tangents of the file are not used.
        Assert.Equal(2.1875f, At(database->FindSpline(Crc("sun_B"))->Curve, 0.625f));
        var mix = database->FindSpline(Crc("mix"));
        Assert.Equal((Crc("sun_R"), Crc("sun_G"), false), (mix->BlendCrcA, mix->BlendCrcB, mix->IsColourPart));
        Assert.Equal((Crc("sun_B"), Crc("sun_R")), (database->FindSpline(Crc("mix2"))->BlendCrcA, database->FindSpline(Crc("mix2"))->BlendCrcB));

        EnbCurve1D* r = null, g = null, b = null;
        fixed (byte* name = "sun\0"u8) Assert.True(database->FindColour(name, &r, &g, &b));
        Assert.True(r == red->Curve && g != null && b != null);
        r = g = b = null;
        fixed (byte* name = "moon\0"u8) Assert.False(database->FindColour(name, &r, &g, &b));
        Assert.True(r == null);

        // Loaded again: the same splines, none left of the old ones; the empty text stays behind (a null one is not taken out). A file that is not there changes only the name.
        Assert.True(database->LoadFile(new EnbRawFileFactory(_folder), "splines.wsd"u8));
        Assert.Equal((6, 4), (database->Count, database->Texts.ActiveCount));
        Assert.False(database->LoadFile(new EnbRawFileFactory(_folder), "none.wsd"u8));
        Assert.Equal(6, database->Count);
        Assert.Empty(_lines);
        EnbSplineDatabase.Delete(database);
    }

    [Fact]
    public void AMissingPartFailsTheCheckAndKeepsWhatWasRead()
    {
        var database = Load(out bool loaded, 0x100, Spline(EnbSplineType.Colour, "sun"),
            Spline(EnbSplineType.Linear, "sun_R", Keys(false, false, (1f, 0f))));
        Assert.False(loaded);
        Assert.Equal(2, database->Count);
        Assert.True(database->FindSpline(Crc("sun_R"))->IsColourPart);
        EnbCurve1D* r = null, g = null, b = null;
        fixed (byte* name = "sun\0"u8) Assert.False(database->FindColour(name, &r, &g, &b));
        Assert.True(r != null && g == null && b == null);
        EnbSplineDatabase.Delete(database);

        // Another version: nothing is read.
        database = Load(out loaded, 0x101, Spline(EnbSplineType.Colour, "sun"));
        Assert.False(loaded);
        Assert.Equal((0, 1, false), (database->Count, database->Texts.ActiveCount, database->HasSplines));
        // A type that is none: line 0xB2A, and the file ends there.
        EnbSplineDatabase.Delete(database);
        database = Load(out loaded, 0x100, Spline(EnbSplineType.Linear, "a", Keys(false, false, (1f, 0f))), Spline((EnbSplineType)5, "b"),
            Spline(EnbSplineType.Linear, "c", Keys(false, false, (1f, 0f))));
        Assert.False(loaded);
        Assert.Equal((1, false), (database->Count, database->HasSplines));
        Assert.Equal([0xB2A], _lines);
        EnbSplineDatabase.Delete(database);
    }

    private static byte[] Packet(int count, Action<BinaryWriter> body)
    {
        var stream = new MemoryStream();
        var w = new BinaryWriter(stream);
        w.Write((ushort)count);
        body(w);
        return stream.ToArray();
    }

    [Fact]
    public void APacketMakesAndChangesSplines()
    {
        var database = EnbSplineDatabase.New();
        // 0x201 and 1 share a bucket.
        Apply(database, Packet(5, w =>
        {
            w.Write(1u); w.Write((byte)3); w.Write(true); w.Write(2); w.Write(2f); w.Write(0.25f); w.Write(6f); w.Write(0.75f);
            w.Write(0u);
            w.Write(0x201u); w.Write((byte)4); w.Write(false); w.Write(3); w.Write(0f); w.Write(0f); w.Write(1f); w.Write(0.25f); w.Write(3f); w.Write(1f);
            w.Write(5u); w.Write((byte)2); w.Write(0.75f); w.Write(1u); w.Write(0x201u);
            w.Write(6u); w.Write((byte)1); w.Write(10u); w.Write(11u); w.Write(12u);
        }));
        Assert.Equal((4, 3, true), (database->Count, database->UsedBuckets, database->HasSplines));
        var linear = database->FindSpline(1);
        Assert.Equal(4.8f, At(linear->Curve, 0.9f), 5);
        Assert.Equal(2.1875f, At(database->FindSpline(0x201)->Curve, 0.625f));
        var blend = database->FindSpline(5);
        Assert.Equal((0.75f, 1u, 0x201u), (At(blend->Curve, 0f), blend->BlendCrcA, blend->BlendCrcB));
        var colour = database->FindSpline(6);
        Assert.Equal((10u, 11u, 12u), (colour->RedCrc, colour->GreenCrc, colour->BlueCrc));
        Assert.True(colour->Curve == null);

        // The same spline object with a new curve.
        Apply(database, Packet(1, w => { w.Write(1u); w.Write((byte)3); w.Write(false); w.Write(1); w.Write(8f); w.Write(0f); }));
        Assert.True(linear == database->FindSpline(1));
        Assert.Equal(8f, At(linear->Curve, 0.9f));
        Assert.Empty(_lines);
        // Another type: refused.
        Apply(database, Packet(1, w => { w.Write(1u); w.Write((byte)4); w.Write(false); w.Write(0); }));
        Assert.Equal([0xC1B], _lines);
        Assert.Equal((EnbSplineType.Linear, 8f), (linear->Type, At(linear->Curve, 0f)));
        EnbSplineDatabase.Delete(database);
    }

    [Fact]
    public void SplinePacketsAndReadsMakeNoGarbage()
    {
        var database = EnbSplineDatabase.New();
        var data = Packet(1, w => { w.Write(9u); w.Write((byte)4); w.Write(false); w.Write(3); w.Write(0f); w.Write(0f); w.Write(1f); w.Write(0.25f); w.Write(3f); w.Write(1f); });
        fixed (byte* p = data)
        {
            float sum = 0;
            for (int i = 0; i < 50; i++) { database->ApplyPacket(p, data.Length); sum += At(database->FindSpline(9)->Curve, 0.625f); }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                database->ApplyPacket(p, data.Length);
                sum += At(database->FindSpline(9)->Curve, 0.625f);
            }
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            Assert.Equal(1050 * 2.1875f, sum);
        }
        EnbSplineDatabase.Delete(database);
    }

    [Fact]
    public void TheClientLoadsTheInstalledSplinesWhenItIsMade()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        Assert.True(paths.TryResolveRetailLooseResource("splines.wsd", out string file));
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.GetDirectoryName(file)!);
        var client = new EnbClientBase();
        var database = client.Splines;
        Assert.True(database->Count > 100);
        List<byte> at = [];
        int linear = 0, splines = 0, none = 0;
        for (var node = database->First; node != null; node = EnbSplineDatabase.Next(node))
        {
            Assert.Equal(node->Crc, Crc(new string((sbyte*)node->Spline->Name)));
            var curve = node->Spline->Curve;
            if (curve == null) { none++; continue; }
            if (node->Spline->Type == EnbSplineType.Linear) linear++;
            else splines++;
            for (float time = 0; time <= 1; time += 0.0625f)
            {
                Assert.True(float.IsFinite(At(curve, time)));
                at.AddRange(BitConverter.GetBytes(At(curve, time)));
            }
        }
        Assert.Equal(database->Count, linear + splines + none);
        Assert.True(linear > 0 || splines > 0);
        NextFixed.Is(at.ToArray());
        Assert.Equal((0x8B85BF6Cu, 0xE6585B87u, 0x9632AF08u), (Crc("SkyColor.Earth_R"), Crc("SkyColor.Earth_G"), Crc("SkyColor.Earth_B")));
        Assert.Empty(_lines);
        client.DeleteSplines();
        Assert.True(client.Splines == null);
    }
}
