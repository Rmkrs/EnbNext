using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The game object vt+4 007251C0 (the cbasset.ini Mount%d table), 00725E70, 00831950 and strtok_r
/// 009DEBF0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbGameObjectMountTableTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private static EnbClientGameObject Load(string ini, int baseId, float radius = 7.5f)
    {
        EnbReadFiles.Mounts = EnbRetailIniDocument.Parse(ini);
        var go = new EnbClientGameObject { Radius = radius };
        go.LoadMountTable(baseId);
        return go;
    }

    [Fact]
    public void MountLinesFillTheArrayInOrderWithTheirTokens()
    {
        var go = Load("[BASE-5]\nMount0=3 1,0,0,2,0,1,0,3,0,0,1,4 0 9\nMount1=\t7  0.5,0,0,0,0,0.5,0,0,0,0,0.5,-1\nMount3=9\n", 5);
        Assert.Equal(7.5f, go.MountRadius);
        Assert.Equal(2, go.Mounts.Count);
        Assert.Equal(10, go.Mounts.Capacity);
        ref var a = ref go.Mounts[0];
        Assert.Equal(3, a.Index);
        Assert.False(a.Flag);
        Assert.Equal(9, a.Value38);
        Assert.Equal(2f, a.Transform.M14);
        Assert.Equal(3f, a.Transform.M24);
        Assert.Equal(4f, a.Transform.M34);
        ref var b = ref go.Mounts[1];
        Assert.Equal(7, b.Index);
        Assert.True(b.Flag);
        Assert.Equal(0, b.Value38);
        Assert.Equal(0.5f, b.Transform.M11);
        Assert.Equal(-1f, b.Transform.M34);
    }

    [Fact]
    public void ALineWithoutAMatrixKeepsThePreviousLinesMatrix()
    {
        var go = Load("[BASE-6]\nMount0=1 1,0,0,5,0,1,0,6,0,0,1,7\nMount1=2\n", 6);
        Assert.Equal(2, go.Mounts.Count);
        Assert.Equal(5f, go.Mounts[1].Transform.M14);
        Assert.Equal(7f, go.Mounts[1].Transform.M34);
        Assert.Equal(2, go.Mounts[1].Index);
    }

    [Fact]
    public void NoMountLinesGiveOneZeroEntry()
    {
        var go = Load("[BASE-8]\nRadius=3\n", 8);
        Assert.Equal(1, go.Mounts.Count);
        Assert.Equal(0, go.Mounts[0].Index);
        Assert.False(go.Mounts[0].Flag);
        Assert.Equal(EnbMatrix3D.Identity.M11, go.Mounts[0].Transform.M11);
        Assert.Equal(1f, go.Mounts[0].Transform.M33);
    }

    [Fact]
    public void BaseIdMinusOneLeavesTheObjectAlone()
    {
        var go = Load("[BASE--1]\nMount0=1\n", -1);
        Assert.Equal(0, go.Mounts.Count);
        Assert.Equal(0f, go.MountRadius);
    }

    [Fact]
    public void AShortMatrixIsTheRetailFault()
    {
        EnbReadFiles.Mounts = EnbRetailIniDocument.Parse("[BASE-9]\nMount0=1 1,0,0\n");
        // 00831950 hands strtok_r's null token to atof: retail's own fault.
        Assert.NotNull(Record.Exception(() => new EnbClientGameObject().LoadMountTable(9)));
    }

    [Fact]
    public void TheArrayGrowsAsRetailDoes()
    {
        var array = new EnbGameObjectMountArray();
        for (int i = 0; i < 11; i++) array.Insert(new EnbGameObjectMountEntry { Index = i }, array.Count);
        Assert.Equal(11, array.Count);
        Assert.Equal(22, array.Capacity);
        array.Insert(new EnbGameObjectMountEntry { Index = 99 }, 1);
        Assert.Equal(99, array[1].Index);
        Assert.Equal(1, array[2].Index);
        Assert.Equal(12, array.Count);
    }

    [Fact]
    public void StrtokSkipsLeadingDelimitersAndEmptyFields()
    {
        var t = new EnbCrtStrtok(" \ta,,b ");
        Assert.Equal(" \ta", t.Next(","));
        Assert.Equal("b ", t.Next(","));
        Assert.Null(t.Next(","));
    }
}
