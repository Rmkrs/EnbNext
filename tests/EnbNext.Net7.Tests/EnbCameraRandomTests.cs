using System.Numerics;
using EnbNext.Rendering;
using EnbNext.Net7.Gameplay;
namespace EnbNext.Net7.Tests;
public sealed class EnbCameraRandomTests
{
    [Fact]
    public void InclusiveIntegerUsesLowBitsAndRejectsRatherThanScaling()
    {
        var words = new Queue<uint>([0x80000000, 1, 3, 7, 2, 99]);
        var random = new EnbRetailCameraRandomSource(words.Dequeue);
        Assert.Equal(0, random.Next(0,1)); // upper-half word is not a true coin
        Assert.Equal(1, random.Next(0,1));
        Assert.Equal(2, random.Next(0,2)); // rejects both 3 and 7
        Assert.Equal(4, random.Next(4,4)); // singleton consumes nothing
        Assert.Single(words);
    }
    [Theory]
    [InlineData(0x80000001u,-3)] [InlineData(0xffffffffu,-1)]
    [InlineData(0x80000000u,0)] [InlineData(3u,3)]
    public void GateUsesSignedRemainder(uint word,int quadrant)
        => Assert.Equal(quadrant,new EnbRetailCameraRandomSource(()=>word).GateQuadrant());
    [Fact]
    public void SeededCameraStreamIsIndependentOfMapperAndKeepsMixedDrawOrder()
    {
        // 00444240 seeds BDB1C0 with 1105, yielding the same words as the
        // independently seeded mapper owner, without sharing its cursor.
        var random = new EnbRetailCameraRandomSource();
        Assert.Equal(1,random.Next(0,1)); // D13C8AF5
        Assert.Equal(-2,random.GateQuadrant()); // FFC27482
        _ = new EnbW3dRetailMapperRandomSource().NextUInt32();
        Assert.Equal(1,random.Next(0,1)); // 82A6958B
        Assert.Equal(2,random.Next(0,2)); // 21AC240A
    }

}
