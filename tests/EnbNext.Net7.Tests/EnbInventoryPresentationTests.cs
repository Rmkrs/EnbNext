using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

public sealed class EnbInventoryPresentationTests
{
    [Theory]
    [InlineData(14,100,1)] [InlineData(15,102,2)] [InlineData(16,101,3)] [InlineData(10,103,4)]
    [InlineData(2,122,5)] [InlineData(7,120,6)] [InlineData(6,121,7)] [InlineData(11,110,8)]
    public void FilterUsesRuntimeItemTypeAndSubtitleUsesSubcategory(uint type,uint subcategory,int filter)
    {
        bool Matches(int by)=>EnbItemInformation.Matches(type,0,10,subcategory,by);
        Assert.True(Matches(filter));Assert.True(Matches(0));
        Assert.DoesNotContain(Enumerable.Range(1,11).Where(i=>i!=filter),Matches);
        Assert.NotEqual("Item",EnbItemInformation.TypeName(subcategory));
    }
    [Fact]
    public void GeneralItemFiltersRetainCurrentRetailFlagsAndCategoryDistinction()
    {
        static bool Matches(int filter,uint flags=0x80,uint category=80)=>EnbItemInformation.Matches(13,flags,category,200,filter);
        Assert.True(Matches(10));Assert.False(Matches(9));
        Assert.True(Matches(11,flags:0x88));
        Assert.True(Matches(9,category:81));
    }
}
