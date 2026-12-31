using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>An object whose step or drawing throws goes alone; not in retail (<see cref="EnbObjectFaults"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbObjectFaultsTests : IDisposable
{
    private readonly EnbSClientFaultTests _around = new();
    private readonly List<(string Text, Exception Fault)> _told = [];

    public EnbObjectFaultsTests() => EnbObjectFaults.Failed = (text, fault) => _told.Add((text, fault));

    public void Dispose()
    {
        EnbObjectFaults.Failed = null;
        _around.Dispose();
    }

    private sealed class Client : EnbSClient { }

    private static void With(Action<Client> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        var client = new Client { FrameTime = 1000, PlayerObjectId = 9, Options = EnbSClientSequenceTests.OwnOptions() };
        client.MakeParts();
        client.Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
        try { body(client); }
        finally
        {
            var connection = client.Connection1124;
            EnbSClientSequenceTests.EndClient(client);
            if (connection != null) EnbConnection.Delete(&connection->Base.Base);
        }
    });

    // What is shown of an object: it counts, and throws when it is told to.
    private sealed class Thing(string name) : EnbRenderObjClass
    {
        public override string ToString() => name;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
        public int Steps, Drawn, Looked;
        public Exception? Step, Draw, Look;

        public override void SetTransform(in EnbMatrix3D m)
        {
            Steps++;
            if (Step is not null) throw Step;
            base.SetTransform(in m);
        }

        public override void Render(ref EnbRenderInfoClass rinfo)
        {
            Drawn++;
            if (Draw is null) return;
            rinfo.PushPass(null);
            rinfo.PushOverrideFlags(4);
            throw Draw;
        }

        public override bool IsForceVisible()
        {
            Looked++;
            return Look is null ? true : throw Look;
        }
    }

    private static EnbClientGameObject Add(EnbSClient client, uint id, Thing thing)
    {
        var obj = EnbClientGameObject.Create(client, 0, id);
        client.AddGameObject(obj);
        obj.SetRenderObj(thing, 0, 1f);
        thing.Steps = 0;
        return obj;
    }

    private static void Update(EnbPositionState* state, EnbClientBase client, int* data) { }
    private static EnbPositionState* MakeNull(EnbClientBase client, int* data) => EnbNullPositionState.New();
    private static EnbPositionState* MakeNothing(EnbClientBase client, int* data) => throw new InvalidOperationException("no state");

    private static void Put(EnbClientGameObject obj, EnbClientBase client, bool made = true)
    {
        int data = 0;
        EnbPositionProcess.Put(obj, 77, client, &data, &Update, made ? &MakeNull : &MakeNothing);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void OneStepsAlone() => With(client =>
    {
        Thing[] things = [new("A"), new("B"), new("C")];
        var objects = things.Select((x, i) => Add(client, 20u + (uint)i, x)).ToArray();
        things[1].Step = new InvalidOperationException("broken");
        var first = things[1].Step;
        client.MainView1354!.Byte130 = false;
        for (int i = 1; i <= 9; i++) client.ProcessObjects();
        Assert.Equal((9, 9, 9), (things[0].Steps, things[1].Steps, things[2].Steps));
        Assert.True(client.MainView1354.Byte130);           // and what comes behind the objects

        // Not ten in a row: the count begins anew.
        things[1].Step = null;
        client.ProcessObjects();
        things[1].Step = new InvalidOperationException("broken");
        for (int i = 0; i < 9; i++) client.ProcessObjects();
        Assert.False(objects[1].Fault!.Rests(EnbObjectFaults.Step));
        client.ProcessObjects();
        Assert.True(objects[1].Fault!.Rests(EnbObjectFaults.Step));
        Assert.Equal((20, 20), (things[0].Steps, things[1].Steps));
        for (int i = 0; i < 5; i++) client.ProcessObjects();
        Assert.Equal((25, 20, 25), (things[0].Steps, things[1].Steps, things[2].Steps));
        Assert.Null(objects[0].Fault);

        // Told once, with its number and without a name; another kind of fault once more.
        var told = Assert.Single(_told);
        Assert.Contains("00000015", told.Text);
        Assert.Same(first, told.Fault);

        // A place from the server: ten times more, and nothing is told.
        Put(objects[1], client);
        for (int i = 0; i < 15; i++) client.ProcessObjects();
        Assert.Equal((40, 30), (things[0].Steps, things[1].Steps));
        Assert.Single(_told);
        things[1].Step = new NotSupportedException("something else");
        // Its parts anew.
        var parts = new Thing("D") { Step = new NotSupportedException("something else") };
        objects[1].SetRenderObj(parts, 0, 1f);
        parts.Steps = 0;
        for (int i = 0; i < 15; i++) client.ProcessObjects();
        Assert.Equal((10, 2), (parts.Steps, _told.Count));
        // And well again.
        parts.Step = null;
        Put(objects[1], client);
        for (int i = 0; i < 15; i++) client.ProcessObjects();
        Assert.Equal(25, parts.Steps);
    });

    /// <summary>The player's own ship, and a memory that is full, are the host's.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatGoesOnToTheHost() => With(client =>
    {
        var own = new Thing("OWN") { Step = new InvalidOperationException("own") };
        var ship = Add(client, 9, new Thing("OLD"));
        ship.SetRenderObj(own, 0, 1f);
        Assert.Same(own.Step, Assert.Throws<InvalidOperationException>(client.ProcessObjects));
        own.Step = null;
        client.ProcessObjects();
        var other = new Thing("OTHER");
        Add(client, 20, other);
        other.Step = new OutOfMemoryException();
        Assert.Throws<OutOfMemoryException>(client.ProcessObjects);
        Assert.Empty(_told);
        Assert.Null(ship.Fault);
        // Who writes it down may fail too.
        EnbObjectFaults.Failed = (_, _) => throw new InvalidOperationException("no disk");
        other.Step = new InvalidOperationException("broken");
        client.ProcessObjects();
    });

    /// <summary>The same for the picture.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OneIsDrawnAlone() => With(client =>
    {
        Thing[] things = [new("A"), new("B"), new("C")];
        var objects = things.Select((x, i) => Add(client, 20u + (uint)i, x)).ToArray();
        var free = new Thing("FREE");           // no object of the client has it
        client.ProcessObjects();
        var scene = client.MainView1354!.GetWorldScene()!;
        scene.AddRenderObject(free);
        foreach (var thing in things)
            if (thing.PeekScene() is null) scene.AddRenderObject(thing);
        var camera = client.MainView1354.GetCamera()!;
        void Draw(int times)
        {
            for (int i = 0; i < times; i++)
            {
                var rinfo = new EnbRenderInfoClass(camera);
                scene.CustomizedRender(ref rinfo, EnbWW3D.MeshRenderer!.Dx8);
                Assert.Equal((0, 0), (rinfo.PassCount, rinfo.OverrideDepth));      // what it had begun is ended
            }
        }

        Draw(1);
        Assert.Equal((1, 1, 1, 1), (things[0].Drawn, things[1].Drawn, things[2].Drawn, free.Drawn));
        Assert.False(client.Faults.Any);
        (things[1].Draw, free.Draw) = (new InvalidOperationException("B"), new InvalidOperationException("free"));
        Draw(9);
        things[1].Draw = null;
        Draw(1);
        things[1].Draw = new InvalidOperationException("B");
        Draw(15);
        Assert.Equal((26, 21, 26, 11), (things[0].Drawn, things[1].Drawn, things[2].Drawn, free.Drawn));
        Assert.Equal(2, _told.Count);
        Assert.Contains(_told, x => x.Text.Contains("00000015", StringComparison.Ordinal));
        Put(objects[1], client);
        things[1].Draw = null;
        Draw(3);
        Assert.Equal(24, things[1].Drawn);

        // One that cannot even be looked at is not drawn.
        things[2].Look = new InvalidOperationException("C");
        (int drawn, int looked) = (things[2].Drawn, things[2].Looked);
        Draw(15);
        Assert.Equal((drawn, looked + 10), (things[2].Drawn, things[2].Looked));
        Assert.Equal(26 + 3 + 15, things[0].Drawn);

        // The player's own.
        var own = new Thing("OWN") { Draw = new InvalidOperationException("own") };
        Add(client, 9, own);
        if (own.PeekScene() is null) scene.AddRenderObject(own);
        Assert.Throws<InvalidOperationException>(() => Draw(1));
        scene.RemoveRenderObject(own);
        scene.RemoveRenderObject(free);
    });

    /// <summary>An object without a place. Whole frames with their pictures go on, and it is where the server says as soon as it does.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OneWithoutAPlace() => With(client =>
    {
        client.IsLoading = false;
        client.SetMode(0);
        Add(client, 9, new Thing("OWN"));
        var thing = new Thing("LOST");
        var obj = Add(client, 20, thing);
        var behind = new Thing("BEHIND");
        Add(client, 21, behind);
        obj.DropPositionStates();
        for (uint i = 1; i <= 30; i++)
        {
            Assert.Equal(EnbSClient.FrameResult.GoOn, client.RunFrame(1000 + 16 * i, true));
            client.UpdatePicture();
        }

        Assert.Equal((0, 30), (thing.Steps, behind.Steps));
        Assert.Contains(_told, x => x.Text.Contains("step", StringComparison.Ordinal));
        Put(obj, client);
        client.RunFrame(2000, true);
        Assert.Equal(1, thing.Steps);

        // A state that cannot be made leaves it the one it has.
        var state = obj.PositionState;
        Assert.Throws<InvalidOperationException>(() => Put(obj, client, false));
        Assert.True(state == obj.PositionState);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothing() => With(client =>
    {
        for (uint i = 0; i < 20; i++) Add(client, 20 + i, new Thing("A"));
        client.ProcessObjects();
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 200; i++) client.ProcessObjects();
            if (round == 1) Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    });
}
