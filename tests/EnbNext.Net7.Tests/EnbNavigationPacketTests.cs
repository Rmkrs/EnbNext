using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What the packets of a turret's target, of the relationships and of the navigation data do.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbNavigationPacketTests : EnbEffectPacketTestBase
{
    private static EnbPacketTestFrame Nav(int id, float signature = 1500, int type = 2, byte visited = 1, byte huge = 1)
        => new EnbPacketTestFrame().Int(id).Float(signature).Byte(visited).Int(type).Byte(huge);

    [Fact]
    public void NavigationDataComeChangeAndGo()
    {
        var obj = Add(5);
        Run(0x99, Nav(5));
        var data = EnbNavigationData.FindOrCreate(obj.Address, create: false);
        Assert.Equal((1500f, 1, 2, 1), (data->Signature, data->ByteC, data->Value10, data->Byte14));
        Run(0x99, Nav(5, 20, 7, 1, 0));
        Assert.True(data == EnbNavigationData.FindOrCreate(obj.Address, create: false));
        Assert.Equal((20f, 1, 7, 0), (data->Signature, data->ByteC, data->Value10, data->Byte14));
        Run(0x9A, new EnbPacketTestFrame().Int(5));
        Assert.True(EnbNavigationData.FindOrCreate(obj.Address, create: false) == null);
        Run(0x9A, new EnbPacketTestFrame().Int(5));
        Assert.Empty(Lines);
    }

    [Fact]
    public void NavigationDataOfNobodyAreReported()
    {
        Run(0x99, Nav(9));
        Run(0x9A, new EnbPacketTestFrame().Int(9));
        Assert.Equal([0x8CE, 0x8E1], Lines);
    }

    [Fact]
    public void OnlyATurretAims()
    {
        var turret = (EnbClientGameObjectType1C)EnbClientGameObject.Create(Client, 0x1C, 7);
        Client.AddGameObject(turret);
        Add(5);
        Lines.Clear();
        Run(0x19, new EnbPacketTestFrame().Int(5, 7));
        Assert.Equal(5u, turret.AimId);
        Run(0x19, new EnbPacketTestFrame().Int(7, 5));       // no turret
        Run(0x19, new EnbPacketTestFrame().Int(6, 99));      // nobody
        Run(0x19, new EnbPacketTestFrame().Int(6, -1));
        Assert.Equal(5u, turret.AimId);
        var nobody = (EnbClientGameObjectType1C)EnbClientGameObject.Create(Client, 0x1C, uint.MaxValue);
        Client.AddGameObject(nobody);
        Lines.Clear();                      // it has no base; whether that is told depends on a hook other tests leave empty
        uint aimed = nobody.AimId;
        Run(0x19, new EnbPacketTestFrame().Int(6, -1));
        Assert.Equal((aimed, false), (nobody.AimId, aimed == 6));
        Run(0x19, new EnbPacketTestFrame().Int(-1, 7));
        Assert.Equal(uint.MaxValue, turret.AimId);
        Assert.Empty(Lines);
    }

    [Fact]
    public void TheRelationshipsOfTheObjectsChange()
    {
        EnbClientGameObject a = Add(5), b = Add(6);
        Run(0x89, new EnbPacketTestFrame().Net(5).Int(3).Byte(1));
        Assert.Equal((3, 1), ((int)a.Relationship.Reaction, a.Relationship.IsAttacking));
        Run(0x8A, new EnbPacketTestFrame().Net(2).Net(5).Int(1).Net(6).Int(4));
        Assert.Equal((1, 1, 4, 0), ((int)a.Relationship.Reaction, a.Relationship.IsAttacking, (int)b.Relationship.Reaction, b.Relationship.IsAttacking));
        Run(0x8B, new EnbPacketTestFrame().Byte(1).Net(1, 6));
        Assert.Equal((4, 1), ((int)b.Relationship.Reaction, b.Relationship.IsAttacking));
        Assert.Empty(Lines);
        Run(0x89, new EnbPacketTestFrame().Net(77).Int(3).Byte(1));
        Assert.Equal([0x136], Lines);
    }

    [Fact]
    public void ThePacketsMakeNothingOnTheHeapOfTheCollector()
    {
        Add(5);
        var turret = EnbClientGameObject.Create(Client, 0x1C, 7);
        Client.AddGameObject(turret);
        Run(0x99, Nav(5));
        EnbPacketTestFrame[] bodies = [Nav(5), new EnbPacketTestFrame().Int(5, 7), new EnbPacketTestFrame().Net(5).Int(3).Byte(1)];
        short[] opcodes = [0x99, 0x19, 0x89];
        void All()
        {
            for (int i = 0; i < bodies.Length; i++)
            {
                var packet = bodies[i].Make(opcodes[i]);
                packet->Vt->ProcessPacket(packet, Client);
                EnbPacket.Delete(packet);
            }
        }
        for (int i = 0; i < 50; i++) All();
        EnbAllocations.None(1000, All);
    }
}
