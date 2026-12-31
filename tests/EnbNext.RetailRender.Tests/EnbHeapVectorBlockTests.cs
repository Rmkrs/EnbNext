using System.Buffers.Binary;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The blocks of retail's vectors of plain data lie on the retail heap, each freed where retail frees it.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbHeapVectorBlockTests
{
    private static uint Blocks() => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    // What the work leaves on the heap; done once before, for what is made the first time and kept.
    private static int Left(Action work)
    {
        work();
        uint before = Blocks();
        work();
        return (int)(Blocks() - before);
    }

    [Fact]
    public void ACurveAndASplineFreeTheirKeysAndTangents() => Assert.Equal(0, Left(() =>
    {
        var curve = new EnbLinearCurve3DClass();
        var spline = new EnbCatmullRomSpline3DClass();
        uint before = Blocks();
        for (int i = 0; i < 25; i++)
        {
            curve.AddKey(new Vector3(i), 25 - i);
            spline.AddKey(new Vector3(i), 25 - i);
        }
        Assert.Equal(before + 3, Blocks());
        Assert.Equal((25, 30), (curve.Keys.Count, curve.Keys.VectorMax));
        // Each went in front of the ones before it.
        for (int i = 0; i < 25; i++) Assert.Equal((new Vector3(24 - i), i + 1f), (spline.Keys[i].Point, spline.Keys[i].Time));
        spline.Evaluate(1.5f, out var between);
        Assert.InRange(between.X, 23f, 24f);
        curve.Destruct();
        spline.Destruct();
        Assert.Equal(before, Blocks());
        curve = new EnbLinearCurve3DClass();
        spline = new EnbCatmullRomSpline3DClass();
        curve.AddKey(default, 0f);
        spline.AddKey(default, 0f);
        curve.ClearKeys();
        spline.ClearKeys();
    }));

    [Fact]
    public void TheSnapPointsGoWithTheLastReference() => Assert.Equal(0, Left(() =>
    {
        var points = new EnbSnapPointsClass();
        points.Points.Add(Vector3.One);
        points.AddRef();
        points.ReleaseRef();
        Assert.Equal(Vector3.One, points.Points[0]);
        points.ReleaseRef();
        Assert.Equal(0, points.Points.VectorMax);
    }));

    [Fact]
    public void TheLoadContextFreesItsEntriesAndVectors() => Assert.Equal(0, Left(() =>
    {
        var context = new EnbMeshLoadContext();
        var a = new EnbVertexMaterialClass();
        for (uint i = 0; i < 12; i++) context.AddMaterialRecord(i, a, null);
        context.UVBuffer.UninitialisedGrow(3);
        Assert.Equal(20, context.MaterialRecords.VectorMax);
        Assert.Throws<IndexOutOfRangeException>(() => context.MaterialRecord(12));
        // An entry the vector cannot take is not kept.
        context.MaterialRecords.GrowthStep = 0;
        for (uint i = 12; i < 21; i++) context.AddMaterialRecord(i, null, null);
        Assert.Equal((20, 21), (context.MaterialRecords.Count, context.Shaders.Count));
        Assert.Equal((11, 0, -1), (context.MaterialRecord(11).Shader, context.MaterialRecord(11).VertexMaterial, context.MaterialRecord(11).Texture));
        Assert.Throws<IndexOutOfRangeException>(() => context.MaterialRecord(20));
        Assert.Equal(EnbShaderSlot.Default, context.Shaders[29]);
        Assert.Equal(2, a.RefCount);
        context.Destroy();
        Assert.Equal(1, a.RefCount);
        a.ReleaseRef();
    }));

    [Fact]
    public void ThePackageFreesItsDirectoryAndRefusesACountTheFileCannotHold() => Assert.Equal(0, Left(() =>
    {
        foreach (int count in new[] { 1, 2, int.MaxValue, -1, 0x15555556 })
        {
            var bytes = new byte[12 + 4 + 12];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, EnbMixFileFactoryClass.Mix1Magic);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), 12);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), count);
            var files = new TestFileFactory();
            files.Files["p.mix"] = new ByteFile(bytes);
            var mix = new EnbMixFileFactoryClass("p.mix", files);
            Assert.Equal((count == 1, count == 1 ? 1 : 0), (mix.IsValid, mix.SubBlocks.VectorMax));
            mix.Destruct();
        }
    }));

    [Fact]
    public void TheTextRendererFreesItsSlotsAndTheBlocksItGrewInto() => Assert.Equal(0, Left(() =>
    {
        var r = new EnbRender2DRenderer(null);
        ushort* first = r.Indices.Vector;
        for (int q = 0; q < 10; q++) r.AddQuadIndices((ushort)(q * 4), false);
        // Each vector has its own sixty slots.
        for (int i = 0; i < 60; i++)
        {
            r.Vertices[r.Vertices.UninitializedAdd()] = new Vector2(i, -i);
            r.UVCoordinates[r.UVCoordinates.UninitializedAdd()] = new Vector2(100 + i, 1);
            r.Colors[r.Colors.UninitializedAdd()] = 0xFF000000u + (uint)i;
        }
        for (int i = 0; i < 60; i++)
            Assert.Equal((new Vector2(i, -i), new Vector2(100 + i, 1), 0xFF000000u + (uint)i), (r.Vertices[i], r.UVCoordinates[i], r.Colors[i]));
        Assert.False(r.Vertices.IsAllocated || r.UVCoordinates.IsAllocated || r.Colors.IsAllocated);
        Assert.Equal((ushort)39, r.Indices[59]);
        Assert.True(first == r.Indices.Vector && !r.Indices.IsAllocated);
        r.AddQuadIndices(40, false);
        Assert.True(first != r.Indices.Vector && r.Indices.IsAllocated);
        Assert.Equal([(ushort)37, (ushort)36, (ushort)38, (ushort)37, (ushort)38, (ushort)39, (ushort)41], r.Indices.Items()[54..61]);
        r.Destruct();
    }));

    [Fact]
    public void TheDecalMeshesFreeTheirVectors() => Assert.Equal(0, Left(() =>
    {
        foreach (bool skin in new[] { false, true })
        {
            var material = new EnbVertexMaterialClass();
            EnbDecalMeshClass mesh = skin ? new EnbSkinDecalMeshClass(null, new NoSystem()) : new EnbRigidDecalMeshClass(null, new NoSystem());
            if (mesh is EnbSkinDecalMeshClass s)
            {
                Fill(ref s.Triangles, ref s.UVs, ref s.Shaders, ref s.Decals);
                s.VertexIndices.Add(5, 40);
                s.Materials.Add(material);
            }
            else if (mesh is EnbRigidDecalMeshClass r)
            {
                Fill(ref r.Triangles, ref r.UVs, ref r.Shaders, ref r.Decals);
                r.Positions.Add(Vector3.One);
                r.Normals.Add(Vector3.One);
                r.Materials.Add(material);
            }
            mesh.ReleaseRef();
        }
    }));

    private static void Fill(ref EnbHeapSimpleDynVec<EnbDecalTriangle> triangles, ref EnbHeapSimpleDynVec<Vector2> uvs, ref EnbHeapSimpleDynVec<uint> shaders,
        ref EnbHeapSimpleDynVec<EnbDecalEntry> decals)
    {
        triangles.Resize(1);
        uvs.Add(Vector2.One);
        shaders.Add(1, &EnbShaderSlot.Construct);
        Assert.Equal((1u, EnbShaderSlot.Default), (shaders[0], shaders[3]));
        decals.Add(new EnbDecalEntry { DecalId = 7, VertexCount = 1 });
    }

    private sealed class NoSystem : IEnbDecalSystem
    {
        public void DecalRemoved(uint decalId, EnbDecalMeshClass mesh) { }
    }

    [Fact]
    public void AVectorMovesTheElementsBehindAGapAndShrinksToWhatIsLeft()
    {
        var v = new EnbHeapSimpleDynVec<int>();
        for (int i = 0; i < 20; i++) v.Add(i);
        v.RemoveRange(2, 3);
        Assert.Equal([0, 1, 5, 6, 7], v.Items()[..5]);
        Assert.Equal((17, 19), (v.Count, v[16]));
        v.RemoveRange(4, 13);
        int room = v.Capacity;
        Assert.True(v.Shrink());
        Assert.Equal((4, 4), (v.Count, v.Capacity));
        Assert.Equal([0, 1, 5, 6], v.Items());
        Assert.True(room > 16);
        // The value may lie in the block that the growth frees.
        v[0] = 77;
        v.Add(v[0]);
        Assert.Equal((77, 77), (v[0], v[4]));
        v.Free();

        var d = EnbHeapDynamicVector<int>.Empty;
        for (int i = 0; i < 10; i++) d.Add(i);
        d.Insert(0, 50);
        Assert.Equal([50, 0, 1, 2], d.Items()[..4]);
        Assert.Equal((11, 20, 9), (d.Count, d.VectorMax, d[10]));
        Assert.Throws<IndexOutOfRangeException>(() => d[20]);
        d.Destruct();
    }

    // A block of this size that holds 0xCD goes back, so that the next one of its size holds it.
    private static void Dirty(int byteCount)
    {
        void* block = EnbRetailHeap.AllocateMemory((uint)byteCount);
        new Span<byte>(block, byteCount).Fill(0xCD);
        EnbRetailHeap.FreeMemory(block);
    }

    [Fact]
    public void ANewBlockIsConstructedWhereRetailConstructsIt() => Assert.Equal(0, Left(() =>
    {
        Dirty(10 * 2 * sizeof(void*));
        var map = new EnbNamedPivotMap();
        map.AddName("bone", 0.5f);
        Assert.Equal((1, 0.5f), (map.NameCount, map.WeightAt(0)));
        map.Map.ReleaseRef();

        Dirty(4 * sizeof(EnbShatterPolygon));
        var piece = new EnbHeapSimpleDynVec<EnbShatterPolygon>();
        EnbShatterMeshBuilder.GrowPiece(ref piece, 0);
        for (int i = 0; i < 4; i++) Assert.Equal((0, 0u, new Vector4(0f, 0f, 1f, 0f)), (piece[i].VertexCount, ~piece[i].Vertices[23].ColourB[3], piece[i].Plane));
        piece.Free();
    }));

    /// <summary>A vector whose elements hold no reference to a managed object has its block on the retail heap.</summary>
    [Fact]
    public void NoManagedVectorHoldsPlainData()
    {
        var managed = new HashSet<Type> { typeof(EnbDynamicVectorClass<>), typeof(EnbSimpleDynVecClass<>), typeof(EnbStdVector<>) };
        var plain = typeof(EnbMethodsOfPlain).GetMethod(nameof(EnbMethodsOfPlain.IsPlain))!;
        var found = new List<string>();
        foreach (var type in typeof(EnbMeshClass).Assembly.GetTypes())
        {
            if (type.ContainsGenericParameters) continue;
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var t = field.FieldType.IsArray ? field.FieldType.GetElementType()! : field.FieldType;
                if (!t.IsGenericType || !managed.Contains(t.GetGenericTypeDefinition())) continue;
                if ((bool)plain.MakeGenericMethod(t.GetGenericArguments()[0]).Invoke(null, null)!) found.Add(type.Name + "." + field.Name);
            }
        }
        Assert.Empty(found);
    }

    private static class EnbMethodsOfPlain
    {
        public static bool IsPlain<T>() => !RuntimeHelpers.IsReferenceOrContainsReferences<T>();
    }
}
