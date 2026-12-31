using EnbNext.Assets;
namespace EnbNext.Net7.Tests;
public sealed class EnbPresentationRandomTests
{
    [Fact] public void MusicInterleavesThemeAndComponentDrawsAndQueuesOnlyChosenComponent()
    {
        var calls=new List<(int,int)>();
        int Draw(int low,int high){calls.Add((low,high));return high;}
        var catalog=new EnbRetailMusicCatalog([
            new(1,8,"Wander",0,-1,0,[new("a",0,0),new("b",0,0)]),
            new(2,8,"Wander",0,-1,0,[new("c",0,0),new("d",0,0),new("e",0,0)])],0,0);
        var playlist=catalog.Playlist("Wander",0,0,null,Draw);
        Assert.Equal(new[]{(0,1),(0,2),(0,0),(0,1)},calls);
        Assert.Equal(new[]{"e","b"},playlist.Select(t=>Assert.Single(t.Components).ResourceName));
    }
}
