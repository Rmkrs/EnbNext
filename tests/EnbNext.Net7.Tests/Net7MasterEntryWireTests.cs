using EnbNext.Net7.Protocol;

namespace EnbNext.Net7.Tests;

public sealed class Net7MasterEntryWireTests
{

    [Fact]
    public void CurrentGalaxyMapFixtureMaterializesExactNativeInventory()
    {
        Net7GalaxyMapData map = Net7GalaxyMapCodec.DecodeCurrentGeometry(TestProtocolFixtures.BuildCurrentGalaxyMap());
        Assert.Equal(63, map.AuxiliaryBlob.Length);
        Assert.Equal(19, map.Systems.Count);
        Assert.Equal(86, map.Sectors.Count);
        Assert.Equal(199, map.Gates.Count);
        Assert.Equal((uint)6, map.Sectors[0].Subtype);
        Assert.Equal((uint)7, map.Sectors[75].Subtype);
        Assert.Equal((uint)8, map.Sectors[82].Subtype);
    }

    [Fact]
    public void CurrentGalaxyMapRejectsWrongFileGeometry()
        => Assert.Throws<InvalidDataException>(() => Net7GalaxyMapCodec.DecodeCurrentGeometry(new byte[12646]));
}
