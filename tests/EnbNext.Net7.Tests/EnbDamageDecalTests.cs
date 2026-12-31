using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The decals of a ship's damage, 006FD310, 007633E0, 00763050 and the decal system 00B12F24.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbDamageDecalTests : IDisposable
{
    private const string Kinds = "[Decal000]\nBaseSize=0.5\nTexture=a.tga\n[Decal001]\nBaseSize=1\nTexture=B.tga\nLighting=1\n[Decal002]\nTexture=a.tga\n[Decal003]\nBaseSize=2\n[Decal005]\nBaseSize=1\nTexture=c.tga\n";
    private readonly IDisposable _jets;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbMeshRenderer? _savedRenderer = EnbWW3D.MeshRenderer;
    private readonly (Action<uint, uint, int>?, Action<uint, uint, int>?) _savedHooks
        = (EnbClientGameObject.ReportFailIfTriggered, EnbClientGameObject.ReportAssertionFailure);
    private readonly List<(uint Text, int Line)> _reports = [];
    private readonly EnbGameAssetManager _assets;
    private readonly World _client;

    public EnbDamageDecalTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) => _reports.Add((text.Address, line));
        EnbClientGameObject.ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;
        EnbClientGameObject.ReportAssertionFailure = EnbRetailReport.ReportAssertionFailure;
        _jets = EnbTestJets.Make();
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        EnbW3DAssetManager.Instance = _assets = new EnbGameAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(_assets.Dx8!);
        _client = new World { FrameTime = 1000, DecalManager = new(EnbRetailIniDocument.Parse(Kinds), _assets) };
        _made = [.. _reports];
        _reports.Clear();
    }

    private readonly (uint, int)[] _made;

    public void Dispose()
    {
        _client.Destroy();
        EnbRetailReport.DiagnosticManager = _savedManager;
        (EnbClientGameObject.ReportFailIfTriggered, EnbClientGameObject.ReportAssertionFailure) = _savedHooks;
        _jets.Dispose();
        EnbClientGameObject.Files = _savedFiles;
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbWW3D.MeshRenderer = _savedRenderer;
    }

    private sealed class World : EnbClientBase, IEnbGameObjectFrameClient
    {
        public bool CameraRunsEngine => false;
        public bool CameraFollows => false;
        public EnbProjectedDecalManager? DecalManager { get; set; }
        public int Mode => 0;
        public uint TakeOwnEffectId() => 1;
        public void AddChatMessage(int kind, ReadOnlySpan<byte> text, bool plain) { }
        public void QueueCameraEvent(int cameraEvent) { }
        public void AddEffect(EnbEffectBase effect) { }
    }

    // A cube of two units; each side is two triangles that face out.
    private static EnbMeshClass Cube()
    {
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<ushort>();
        foreach (var (n, u) in new[] { (Vector3.UnitX, Vector3.UnitY), (Vector3.UnitY, Vector3.UnitZ), (Vector3.UnitZ, Vector3.UnitX) })
            foreach (float s in new[] { 1f, -1f })
            {
                var side = n * s;
                var v = Vector3.Cross(side, u);
                ushort first = (ushort)positions.Count;
                positions.AddRange([side - u - v, side + u - v, side + u + v, side - u + v]);
                normals.AddRange([side, side, side, side]);
                foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) indices.Add((ushort)(first + k));
            }
        var model = new EnbMeshModelClass
        {
            Name = "CUBE", VertexCount = 24, PolygonCount = 12, PolygonIndices = [.. indices], Positions = [.. positions], Normals = [.. normals],
        };
        model.SphereRadius = 2f;
        return new EnbMeshClass { Model = model };
    }

    private (EnbClientGameObject, EnbMeshClass) Add(uint id, byte type)
    {
        var obj = EnbClientGameObject.Create(_client, type, id);
        var mesh = Cube();
        obj.SetRenderObj(mesh, 3, 1f);
        _client.AddGameObject(obj);
        _reports.Clear();
        return (obj, mesh);
    }

    private static EnbAuxDataObject*[] Arrays(EnbClientGameObject obj)
    {
        if (obj.ObjectType == 0x19)
        {
            var hulk = (EnbHulkAuxData*)obj.AuxDataTree;
            return [&hulk->DamageSpot, &hulk->DamageLine, &hulk->DamageBlotch];
        }
        var ship = (EnbShipAuxData*)obj.AuxDataTree;
        return [&ship->DamageSpot, &ship->DamageLine, &ship->DamageBlotch];
    }

    // As a packet leaves it: the entry and its array changed.
    private static void Set(EnbClientGameObject obj, int pool, int slot, Vector3 from, int kind, float scale = 1f)
    {
        var array = Arrays(obj)[pool];
        var entry = (EnbAuxDataValue<EnbDamageVisual>*)array->Begin[slot];
        entry->Value = new() { Direction = from, AssetId = kind, Scale = scale };
        entry->Property.State = array->Property.State = obj.AuxDataTree->Property.State = 2;
    }

    private static uint[] Ids(EnbMeshClass mesh)
    {
        if (mesh.DecalMesh is not EnbRigidDecalMeshClass decals) return [];
        var ids = new uint[decals.Decals.Count];
        for (int i = 0; i < ids.Length; i++) ids[i] = decals.GetDecalId(i);
        return [.. ids.Order()];
    }

    private static Vector3[] Places(EnbMeshClass mesh)
    {
        var places = ((EnbRigidDecalMeshClass)mesh.DecalMesh!).Positions;
        var all = new Vector3[places.Count];
        for (int i = 0; i < all.Length; i++) all[i] = places[i];
        return all;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(0x19)]
    public void TheDecalsFollowTheTree(int type)
    {
        var (obj, mesh) = Add(5, (byte)type);
        obj.Process();
        Assert.Empty(Ids(mesh));
        Set(obj, 0, 14, Vector3.UnitX, 0);
        Set(obj, 1, 9, Vector3.UnitY, 1, 0.5f);
        Set(obj, 2, 4, -Vector3.UnitY, 1, 3f);
        obj.Process();
        Assert.Equal([14u, 0x10009u, 0x20004u], Ids(mesh));
        Assert.True(obj.Decals.Holds(0, 14, mesh) && obj.Decals.Holds(1, 9, mesh) && obj.Decals.Holds(2, 4, mesh) && !obj.Decals.Holds(0, 9, mesh));
        // The two small ones are a quarter wide to each side, on the side they come from; the large one covers its side.
        var on = Places(mesh);
        Assert.All(on.Where(p => p.X > 0.99f && MathF.Abs(p.Z) < 0.9f), p => Assert.True(MathF.Abs(p.Y) < 0.2501f && MathF.Abs(p.Z) < 0.2501f, $"{p}"));
        Assert.All(on.Where(p => p.Y > 0.99f && MathF.Abs(p.Z) < 0.9f), p => Assert.True(MathF.Abs(p.X) < 0.2501f && MathF.Abs(p.Z) < 0.2501f, $"{p}"));
        Assert.True(on.Count(p => p.X > 0.99f) >= 4 && on.Count(p => p.Y > 0.99f) >= 4 && on.Count(p => p.Y < -0.99f) >= 4);
        Assert.DoesNotContain(on, p => p.X < -0.99f && MathF.Abs(p.Z) < 0.9f);
        // Straight from above or below there is none: the other two axes of retail's matrix are as long as the level part of the way.
        Set(obj, 2, 4, Vector3.UnitZ, 1, 3f);
        Set(obj, 0, 14, Vector3.UnitX, 0);
        Set(obj, 1, 9, Vector3.UnitY, 1, 0.5f);
        obj.Process();
        Assert.Equal([14u, 0x10009u], Ids(mesh));
        on = Places(mesh);
        // Told once: with nothing changed, nothing is done.
        obj.NormalizeAuxData();
        obj.Process();
        Assert.Equal(on, Places(mesh));

        // The same place anew: the old one goes. The other two arrays did not change, so theirs go too.
        Set(obj, 0, 14, -Vector3.UnitX, 0);
        obj.Process();
        Assert.Equal([14u], Ids(mesh));
        Assert.All(Places(mesh), p => Assert.True(p.X < -0.99f, $"{p}"));
        obj.NormalizeAuxData();
        // A second one in the same array: the first stays.
        Set(obj, 0, 3, Vector3.UnitX, 1);
        obj.Process();
        Assert.Equal([3u, 14u], Ids(mesh));
        obj.NormalizeAuxData();
        // A negative kind takes its place's away, and only that.
        Set(obj, 0, 14, Vector3.UnitX, -1);
        obj.Process();
        Assert.Equal([3u], Ids(mesh));
        Assert.Empty(_reports);
        // An array that changed without any of its entries keeps all.
        obj.NormalizeAuxData();
        Arrays(obj)[0]->Property.State = obj.AuxDataTree->Property.State = 2;
        obj.Process();
        Assert.Equal([3u], Ids(mesh));
        obj.NormalizeAuxData();
        Arrays(obj)[1]->Property.State = obj.AuxDataTree->Property.State = 2;
        obj.Process();
        Assert.Empty(Ids(mesh));
        Assert.False(obj.Decals.Holds(0, 3, mesh));
        Assert.Equal(0, EnbMultiListObject.Of(mesh));
    }

    [Fact]
    public void WhatMakesNoSenseShowsNothing()
    {
        var (obj, mesh) = Add(5, 0x19);
        Set(obj, 0, 1, Vector3.UnitX, 0);
        obj.Process();
        Assert.Equal([1u], Ids(mesh));
        var bad = new (Vector3 From, int Kind, float Scale, uint Text)[]
        {
            (Vector3.UnitX, 4, 1f, 0x00B9B4C8), (Vector3.UnitX, int.MaxValue, 1f, 0x00B9B4C8), (Vector3.UnitX, 0, 0f, 0x00B9B43C), (Vector3.UnitX, 0, -1f, 0x00B9B43C),
            (Vector3.UnitX, 0, float.NaN, 0x00B9B43C), (Vector3.UnitX, 0, float.PositiveInfinity, 0x00B9B43C), (Vector3.UnitX, 2, 1f, 0x00B9B43C),
            (new(float.NaN, 0, 0), 0, 1f, 0x00B9B43C), (new(0, float.NaN, 0), 0, 1f, 0x00B9B43C), (new(0, 0, float.NegativeInfinity), 0, 1f, 0x00B9B43C),
            (new(3e30f, 0, 0), 0, 1f, 0x00B9B43C),
        };
        foreach (var (from, kind, scale, text) in bad)
        {
            obj.NormalizeAuxData();
            Set(obj, 0, 1, Vector3.UnitX, 0);
            obj.Process();
            Assert.Equal([1u], Ids(mesh));
            _reports.Clear();
            obj.NormalizeAuxData();
            Set(obj, 0, 1, from, kind, scale);
            obj.Process();
            Assert.Empty(Ids(mesh));
            Assert.Equal([(text, 0x36)], _reports);
        }
        // No direction at all: nothing faces it. A kind without a texture is shown without one.
        _reports.Clear();
        Set(obj, 0, 1, default, 0);
        obj.Process();
        Assert.Empty(Ids(mesh));
        Set(obj, 0, 1, Vector3.UnitX, 3);
        obj.Process();
        Assert.Equal([1u], Ids(mesh));
        Assert.Empty(_reports);
        // An array with fewer entries than there are places.
        var array = Arrays(obj)[2];
        array->Property.State = 2;
        array->End--;
        obj.Process();
        array->End++;
        Assert.Equal([(0x00B80078u, 0x5D)], _reports);
        _reports.Clear();
        // Without the manager each ship reports in each frame, any other object does not.
        _client.DecalManager!.Destroy();
        _client.DecalManager = null;
        obj.Process();
        Assert.Equal([(0x00B9420Cu, 0x704)], _reports);
        var (other, _) = Add(6, 0x22);
        other.Process();
        Assert.Empty(_reports);
    }

    [Fact]
    public void TheKindsComeFromTheFile()
    {
        // The third has no size, the fourth no texture; the fifth is missing, so the sixth does not count.
        Assert.Equal([(0x00B9B43Cu, 0x29), (0x00B9B42Cu, 0x2A)], _made);
        Assert.Equal(4, _client.DecalManager!.Count);
        var a = _assets.GetTexture("a.tga", 0, 0, true)!;
        var b = _assets.GetTexture("b.tga", 0, 0, true)!;
        Assert.Equal((1, 1, 1, 1), (a.AddressU, a.AddressV, b.AddressU, b.AddressV));
        int held = a.RefCount;
        _client.DecalManager.Destroy();
        Assert.Equal(held - 2, a.RefCount);
        a.ReleaseRef();
        b.ReleaseRef();
    }

    [Fact]
    public void TheGeneratorIsRetailsToTheLastBit()
    {
        var random = new Random(247);
        var mesh = Cube();
        mesh.Model!.SphereRadius = 1.7f;
        mesh.Model.SphereCenter = new(0.3f, -0.1f, 0.2f);
        var a = _assets.GetTexture("a.tga", 0, 0, true)!;
        var b = _assets.GetTexture("b.tga", 0, 0, true)!;
        for (int i = 0; i < 200; i++)
        {
            mesh.SetTransform(EnbMatrix3D.FromQuaternion(Quaternion.Normalize(new(random.NextSingle(), random.NextSingle(), random.NextSingle(), 1f))) with { M14 = i * 3.7f, M24 = -i, M34 = i * 0.3f });
            var d = Vector3.Normalize(new(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f));
            var generator = new EnbDecalGeneratorClass(1, null);
            float scale = 0.1f + random.NextSingle();
            Assert.True(_client.DecalManager!.SetUp(generator, new() { Direction = d, AssetId = i % 2, Scale = scale }, mesh));
            var sphere = mesh.GetBoundingSphere();
            float two = sphere.Radius + sphere.Radius, ny = -d.Y;
            float x = two * d.X, y = two * d.Y, z = two * d.Z;
            float half = scale * (i % 2 == 0 ? 0.5f : 1f);
            half *= 0.5f;
            float l = d.X * d.Z, r = d.Z * ny, p = d.X * d.X, q = ny * d.Y;
            Assert.Equal(new EnbMatrix3D
            {
                M11 = ny, M12 = -l, M13 = d.X, M14 = sphere.Center.X + x, M21 = d.X, M22 = r, M23 = d.Y, M24 = sphere.Center.Y + y, M32 = p - q, M33 = d.Z, M34 = sphere.Center.Z + z,
            }, generator.GetTransform());
            // It sees what is between half a radius and a diameter before it.
            Assert.Equal((new Vector3(half, half, (two - sphere.Radius * 0.5f) * 0.5f), 2f / (half + half), 0), (generator.LocalBox.Extent, generator.Projection.M11, generator.Mapper!.Type));
            Assert.Equal((0f, 0f, (sphere.Radius * 0.5f + two) * -0.5f), (generator.LocalBox.Center.X, generator.LocalBox.Center.Y, generator.LocalBox.Center.Z));
            var middle = sphere.Center + d * (two - (sphere.Radius * 0.5f + two) * 0.5f);
            Assert.True(Vector3.Distance(middle, generator.WorldBox.Center) < 0.001f * (1 + i));
            Assert.Equal(generator.LocalBox.Extent, generator.WorldBox.Extent);
            Assert.True(MathF.Abs(generator.WorldBox.M13 - d.X) + MathF.Abs(generator.WorldBox.M23 - d.Y) + MathF.Abs(generator.WorldBox.M33 - d.Z) < 0.0001f);
            var pass = generator.MaterialPass!;
            Assert.Same(i % 2 == 0 ? a : b, pass.Textures[0]);
            Assert.Equal(EnbMeshModelClass.FogShader(i % 2 == 0 ? 0x984B3u & 0xFFFFE3FFu : 0x984B3u), pass.Shader);
            if (i % 2 == 0) Assert.Null(pass.Material);
            else
            {
                var m = pass.Material!;
                Assert.Equal((1, Vector4.One), (m.RefCount, m.Material.Diffuse));
                Assert.Equal((Vector3.One, Vector3.Zero, Vector3.Zero), (Three(m.Material.Ambient), Three(m.Material.Specular), Three(m.Material.Emissive)));
            }
            int held = a.RefCount;
            generator.Destroy();
            Assert.Equal(i % 2 == 0 ? held - 1 : held, a.RefCount);
            Assert.True(generator.MaterialPass == null && generator.Mapper == null);
        }

        static Vector3 Three(Vector4 v) => new(v.X, v.Y, v.Z);
    }

    [Fact]
    public void ManyChangesLeaveWhatTheTreeSays()
    {
        var random = new Random(6);
        var (obj, mesh) = Add(5, 1);
        int[] sizes = [15, 10, 5];
        var there = new HashSet<uint>();
        Vector3[] sides = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];
        for (int i = 0; i < 1500; i++)
        {
            obj.NormalizeAuxData();
            var changed = new bool[3];
            for (int n = random.Next(4); n > 0; n--)
            {
                int pool = random.Next(3), slot = random.Next(sizes[pool]), kind = random.Next(-1, 2);
                changed[pool] = true;
                int side = random.Next(6);
                Set(obj, pool, slot, sides[side], kind, 0.2f + random.NextSingle());
                uint id = (uint)(pool << 16 | slot);
                if (kind < 0 || side > 3) there.Remove(id);
                else there.Add(id);
            }
            if (changed.Any(c => c)) there.RemoveWhere(id => !changed[id >> 16]);
            obj.Process();
            Assert.Equal([.. there.Order()], Ids(mesh));
        }
        Assert.Empty(_reports);
        // The old one is gone when the generator for the new one is there.
        Set(obj, 0, 0, Vector3.UnitX, 0);
        obj.Process();
        Assert.Contains(0u, Ids(mesh));
        // What a decal mesh says of each of its decals when it ends.
        Set(obj, 1, 3, Vector3.UnitX, 0);
        obj.Process();
        Assert.True(obj.Decals.Holds(1, 3, mesh));
        obj.Decals.DecalRemoved(0x10003, mesh.DecalMesh!);
        Assert.True(!obj.Decals.Holds(1, 3, mesh) && obj.Decals.Holds(0, 0, mesh));
        (obj.Decals.Pool, obj.Decals.Slot) = (0, 0);
        var generator = obj.Decals.LockGenerator();
        Assert.DoesNotContain(0u, Ids(mesh));
        generator.SetTransform(EnbMatrix3D.Identity with { M14 = 5f, M34 = -2f });
        Assert.Equal((new Vector3(5f, 0f, -2f), Vector3.One), (generator.WorldBox.Center, generator.WorldBox.Extent));
        obj.Decals.UnlockGenerator(generator);
        // Another mesh: the places of the system forget the one that is gone.
        obj.Process();
        Assert.True(obj.Decals.Holds(0, 0, mesh));
        var other = Cube();
        obj.SetRenderObj(other, 3, 1f);
        Assert.Equal(1, mesh.RefCount);
        mesh.ReleaseRef();
        Assert.False(obj.Decals.Holds(0, 0, mesh));
        Assert.Equal(0, EnbMultiListObject.Of(mesh));
        // Then the object goes: it lets go of the mesh, whose decal stays on it.
        obj.NormalizeAuxData();
        Set(obj, 0, 0, Vector3.UnitX, 0);
        obj.Process();
        Assert.True(obj.Decals.Holds(0, 0, other));
        obj.Destroy();
        Assert.Equal((1, 0), (other.RefCount, EnbMultiListObject.Of(other)));
        Assert.Equal([0u], Ids(other));
        other.ReleaseRef();
    }

    [Fact]
    public void AFrameWithoutAChangeTakesNothingFromTheHeap()
    {
        var (obj, mesh) = Add(5, 0x19);
        Set(obj, 0, 1, Vector3.UnitX, 0);
        for (int i = 0; i < 50; i++) obj.Process();
        obj.NormalizeAuxData();
        obj.Process();
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => obj.Process());
        Assert.Equal([1u], Ids(mesh));
    }

    private static class EnbMultiListObject
    {
        // How many lists hold it.
        public static int Of(EnbMeshClass mesh)
        {
            int count = 0;
            for (var node = mesh.MultiListHead; node != null; node = node.ChainNext) count++;
            return count;
        }
    }
}
