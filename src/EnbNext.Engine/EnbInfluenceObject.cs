using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The client object node an object carries at +0x04 (007E9940, vtable 00B07744): +0x04 / +0x08 its list links,
/// +0x10 the owner, +0x14 the id (the owner's +0x18) and +0x18 the flags (the owner's +0x1C).</summary>
public sealed class EnbClientObjectNode(EnbInfluenceObject owner)
{
    /// <summary>+0x10.</summary>
    public EnbInfluenceObject Owner { get; } = owner;
    /// <summary>+0x14 (-1 from 007E9940).</summary>
    public int Id = -1;
    /// <summary>+0x18 (4 from 007E9940).</summary>
    public uint Flags = 4;
    /// <summary>+0x04 / +0x08: the place in the registry list; null when not linked.</summary>
    internal LinkedListNode<EnbClientObjectNode>? Link;
}

/// <summary>The client's object-node registry at +0x86C (vtable 00B02DF0; ClientBaseCtor 00726100: the sentinel list
/// +0x870 (ConstructClientRegistrySentinelList), the 0x101 buckets +0x888 zeroed, +0xC8C / +0xC90 = 0).</summary>
public sealed class EnbClientObjectRegistry
{
    /// <summary>The list between the sentinels (+0x870 head; its +4 the first node).</summary>
    public readonly LinkedList<EnbClientObjectNode> List = new();
    /// <summary>+0x888: by id % 0x101 (unsigned).</summary>
    public readonly EnbClientObjectNode?[] Buckets = new EnbClientObjectNode?[0x101];
    /// <summary>+0xC8C.</summary>
    public int CountC8C;
    /// <summary>+0xC90.</summary>
    public int CountC90;

    /// <summary>ClientRegisterObjectNodeById 00727B40 (client vt+0x54): the node's id = the owner's +0x24, its flags |=
    /// 0x58; an empty bucket: the node (unlinked first when linked) goes to the head of the list, its flags |= 3, the
    /// bucket = the node, +0xC90 + 1; else the node (unlinked first) goes after the bucket's node and, when that one has
    /// bit 2, the bit moves to the new node; +0xC8C + 1 either way.</summary>
    public void Register(EnbClientObjectNode node)
    {
        node.Id = node.Owner.Word24;
        node.Flags |= 0x58;
        uint bucket = (uint)node.Id % 0x101;
        var head = Buckets[bucket];
        Unlink(node);
        if (head is null)
        {
            node.Link = List.AddFirst(node);
            node.Flags |= 3;
            Buckets[bucket] = node;
            CountC90++;
        }
        else
        {
            node.Link = List.AddAfter(head.Link!, node);
            if ((head.Flags & 2) != 0)
            {
                head.Flags &= ~2u;
                node.Flags |= 2;
            }
        }
        CountC8C++;
    }

    /// <summary>007572E0(node) (thiscall on +0x86C): flags bit 0 (the bucket's node) set: cleared; with bit 1 too both are
    /// cleared, the bucket (unsigned id % 0x101) = 0 and +0xC90 - 1; else the bucket = the next node (none when it is the
    /// list's end: retail then writes through null, thrown here) and its bit 0 set. Bit 0 clear and bit 1 set: bit 1
    /// cleared and set on the previous node. Then bits 3 / 4 cleared; bit 5 clear: unlinked (both links set), else the
    /// node deleted through its vt+0(1) (no writer of bit 5 is traced: thrown); +0xC8C - 1.</summary>
    public void Remove(EnbClientObjectNode node)
    {
        uint bucket = (uint)node.Id % 0x101;
        uint flags = node.Flags;
        if ((flags & 1) != 0)
        {
            node.Flags = flags & ~1u;
            if ((flags & 2) != 0)
            {
                node.Flags = flags & ~3u;
                Buckets[bucket] = null;
                CountC90--;
            }
            else
            {
                var next = node.Link?.Next?.Value!;
                Buckets[bucket] = next;
                next.Flags |= 1;
            }
        }
        else if ((flags & 2) != 0)
        {
            node.Flags = flags & ~2u;
            var previous = node.Link?.Previous?.Value!;
            previous.Flags |= 2;
        }
        flags = node.Flags;
        node.Flags = flags & ~0x18u;
        // 007572E0: flag 0x20 -> the node's vt+0(1) (00B07744: 007E99D0 -> 007E9A00: the list-node vtable 00AE7D54 set, both links
        // set -> unlinked, then freed) instead of the plain unlink; count - 1 either way.
        Unlink(node);
        CountC8C--;
    }

    /// <summary>The unlink 00727B40 and 007E9380 share (both links set: the neighbours joined, the links cleared). The
    /// bucket is not touched. The node destructor 007E9A00 (vt+0 of 00B07744, which 007572E0 calls on a flag-0x20 node)
    /// unlinks the same way.</summary>
    public static void Unlink(EnbClientObjectNode node)
    {
        if (node.Link is not { } link) return;
        link.List!.Remove(link);
        node.Link = null;
    }
}

/// <summary>The influence / nebula object (0xB8; constructor 007E87C0 = 004061A4's target, vtable 00B07778 over the bases 00B07748 / 00B07730 /
/// 00AF0DD0). +0x04 the client node (007E9940, vtable 00B07744: +0x08 / +0x0C links, +0x10 the node, +0x14 this, +0x18 = -1, +0x1C = 4), +0x20 the
/// client, +0x24 the second argument, +0x28 the tracked game object, +0x2C its update listener (007E9910, vtable 00AF0DDC), +0x3C the sphere
/// (006FD290, zero), +0x4C the name, +0x50 the room cull system (008D9000 under vtable 00B0779C: vt+0 007E9350 -> 008D91B0, vt+0x2C 008D9360,
/// vt+0x30 008D9430), +0x78 the room holding the point, +0x7C room 0, byte +0x80 the rooms-placed flag, +0x84 the 0x137 object, +0x88..+0x98 the
/// Room fog (colour, near, far), +0x9C..+0xAC the Between fog, +0xB0 the room table, +0xB4 the room count. Decompiles, 007E87C0 raw, 007E9380, the
/// vtable slots, 007E8520, 007E8620, the HLOD slots, 006F3BC0. 00733700's type 0x0A path makes it and registers it (client vt+0x54 00727B40); vt+8
/// 007E9560 is <see cref="Update"/>, called per frame by SClientProcessAI's walk. Its render pieces (the rooms, the cull system, the fog fields, the
/// 0x137 material) are the walled <see cref="EnbInfluenceRoom"/> and <see cref="EnbAABTreeCullSystem"/>.</summary>
public sealed class EnbInfluenceObject
{
    /// <summary>+0x04 (007E9940; +0x14 = this).</summary>
    public readonly EnbClientObjectNode Node;
    /// <summary>+0x20.</summary>
    public IEnbBaseAssetClient? Client { get; }
    /// <summary>+0x24.</summary>
    public int Word24 { get; }
    /// <summary>+0x28.</summary>
    public EnbClientGameObject? Tracked;
    /// <summary>+0x2C.</summary>
    private readonly TrackListener _listener;
    /// <summary>+0x3C..+0x48.</summary>
    public EnbSphereClass Sphere;
    /// <summary>+0x4C.</summary>
    public string? Name;
    /// <summary>+0x50.</summary>
    public readonly EnbAABTreeCullSystem RoomSystem;
    /// <summary>+0x78.</summary>
    public EnbInfluenceRoom? CurrentRoom;
    /// <summary>+0x7C.</summary>
    public EnbInfluenceRoom? Room0;
    /// <summary>+0x80.</summary>
    public bool RoomsPlaced;
    /// <summary>+0x84.</summary>
    public EnbRenderObjClass? NebulaObject;
    /// <summary>+0x88..+0x90.</summary>
    public Vector3 RoomFogColour;
    /// <summary>+0x94 / +0x98.</summary>
    public float RoomFogNear, RoomFogFar;
    /// <summary>+0x9C..+0xA4.</summary>
    public Vector3 BetweenFogColour;
    /// <summary>+0xA8 / +0xAC.</summary>
    public float BetweenFogNear, BetweenFogFar;
    /// <summary>+0xB0 (null when 004061A4 made none, or once 007E9560 placed them).</summary>
    public EnbInfluenceRoom?[]? Rooms;
    /// <summary>+0xB4.</summary>
    public int RoomCount;
    private readonly Action<uint, uint, int> _report;

    /// <summary>007E87C0(client, word24, hlod) in the code's order: the bases (+0x04 node, +0x20 / +0x24, +0x28 = 0, the
    /// listener, the zero sphere, +0x4C = 0), the room system (008D9000), +0x78 / +0x7C / +0x80 / +0x84 / +0xB0 = 0; the
    /// rooms (<see cref="EnbInfluenceRoom.BuildRooms"/>; with rooms: +0x7C = room 0 with a reference added, its byte +0x30
    /// = 1, then Re_Partition 008D9CB0); +0x84 = CreateClientBaseAssetRenderObject 006F5140(0x137, client, 1.0, zero hsv);
    /// nebula.ini (00BA156C, IniDocumentLoadFile: none is an empty document): Room's fog into +0x88..+0x98, Between's
    /// SkyBoxColor, then Between's fog into +0x9C..+0xAC; the 0x137 object's material takes the sky colour
    /// (<see cref="EnbInfluenceRoom.ApplyNebulaMaterial"/>). ReportAssertionFailure goes to <paramref name="report"/>.</summary>
    public EnbInfluenceObject(IEnbBaseAssetClient? client, int word24, EnbRenderObjClass hlod, EnbRetailIniDocument basset,
        IEnbFileFactory files, Action<uint, uint, int> report)
    {
        Node = new EnbClientObjectNode(this);
        _report = report;
        Client = client;
        Word24 = word24;
        _listener = new TrackListener(this);
        Sphere = new EnbSphereClass { Center = Vector3.Zero, Radius = 0f };
        RoomSystem = new EnbAABTreeCullSystem();
        try
        {
            Rooms = EnbInfluenceRoom.BuildRooms(hlod, RoomSystem, report, out RoomCount);
            if (Rooms is not null)
            {
                var first = Rooms[0]!;
                Room0 = first;
                first.AddRef();
                first.LeaveAnswer = true;
                RoomSystem.Repartition();
            }
            NebulaObject = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(basset, 0x137, client, 1f, [0f, 0f, 0f]);
            var ini = EnbRenderStateListStore.ReadIni(files, "nebula.ini") ?? EnbRetailIniDocument.Parse("");
            (RoomFogColour, RoomFogNear, RoomFogFar) = EnbInfluenceRoom.ReadNebulaFog(ini, "Room");
            var sky = EnbInfluenceRoom.ReadSkyBoxColour(ini);
            (BetweenFogColour, BetweenFogNear, BetweenFogFar) = EnbInfluenceRoom.ReadNebulaFog(ini, "Between");
            // 004061A4: retail calls the 0x137 object's vt+0x64 with no null test (a null object is retail's crash).
            EnbInfluenceRoom.ApplyNebulaMaterial(NebulaObject!, sky);
        }
        catch
        {
            // Not retail's: nobody has the object yet, so what it holds goes here.
            Destroy();
            throw;
        }
    }

    /// <summary>vt+8 = 007E9560(point). No tracked object (+0x28): the +0x78 room object leaves its scene (vt+0x38) when
    /// there is one, and false. First time (+0x80 clear): the TempRoomPtrs assert (00BA1620, influence 00BA15E0, line 0x162)
    /// when +0xB0 is null; the tracked render object (+0xAC) vt+0x4C; per room (+0xB4) its object vt+0x4C, then 008C2CD0(the
    /// tracked object's +0x1C, a copy of the room object's +0x1C, out) and out set on the room object and on its boundary
    /// (vt+0x50 both; LEA [ESP+0x40] for each), the room released and its slot cleared; +0xB0 freed and cleared, +0x80 = 1.
    /// Then, with no +0x78, or 0093EC20(its boundary, point) equal to its byte +0x30 (XOR AL / JNZ): the +0x78 room object
    /// vt+0x38; the room system's collection reset (008C8F10) and Collect_Objects(point) (vt+0x10); the first collected room
    /// (008C8EE0, next 008C8EF0) whose 0093EC20 differs from its +0x30, and when nothing was collected +0x7C (a non-empty
    /// list where every room answers its +0x30 gives none); a found room's object is added (vt+0x34) to the tracked render
    /// object's scene (vt+0x40, no reference) and the room referenced; the old +0x78 released; +0x78 = it. Then, whenever
    /// +0x78 differs from +0x7C (CMP / JZ at 007E9792): MainView (client vt+0x18's +0x1354) 00513600(+0x84), byte +0x130 =
    /// 0, the game scene (vt+0x64) fog on (vt+0x24(1)); in a room the Room fog (vt+0x34(+0x94, +0x98), vt+0x2C(+0x88)) and
    /// 00513CD0(1), else the Between fog (+0xA8, +0xAC; +0x9C) and 00513CD0(2). Returns true (AL = 1) after the
    /// tracked-object branch.</summary>
    public bool Update(Vector3 point)
    {
        if (Tracked is null)
        {
            CurrentRoom?.RenderObject!.RemoveFromScene();
            return false;
        }
        if (!RoomsPlaced)
        {
            if (Rooms is null) _report(0x00BA1620, 0x00BA15E0, 0x162);
            var tracked = Tracked.RenderObject!;
            tracked.ValidateTransform();
            for (int i = 0; i < RoomCount; i++)
            {
                var rooms = Rooms!;
                var room = rooms[i]!;
                var obj = room.RenderObject!;
                obj.ValidateTransform();
                var copy = obj.Transform;
                var placed = EnbMatrix3D.MultiplyTransform(tracked.Transform, copy);
                room.RenderObject!.SetTransform(placed);
                room.BoundaryMesh!.SetTransform(placed);
                room.ReleaseRef();
                rooms[i] = null;
            }
            Rooms = null;
            RoomsPlaced = true;
        }
        var current = CurrentRoom;
        if (current is null || Boundary(current).ContainsPoint(point) == current.LeaveAnswer)
        {
            CurrentRoom?.RenderObject!.RemoveFromScene();
            RoomSystem.ResetCollection();
            RoomSystem.CollectObjects(point);
            EnbInfluenceRoom? found = null;
            var c = RoomSystem.GetFirstCollectedObject();
            if (c is null) found = Room0;
            else
            {
                for (; c is not null; c = EnbCullSystemClass.GetNextCollectedObject(c))
                {
                    var room = (EnbInfluenceRoom)c;
                    if (Boundary(room).ContainsPoint(point) != room.LeaveAnswer)
                    {
                        found = room;
                        break;
                    }
                }
            }
            if (found is not null)
            {
                var scene = Tracked.RenderObject!.PeekScene()!;
                found.RenderObject!.AddToScene(scene);
                found.AddRef();
            }
            CurrentRoom?.ReleaseRef();
            CurrentRoom = found;
        }
        if (!ReferenceEquals(CurrentRoom, Room0))
        {
            var client = (IEnbMainViewClient)Client!;
            var sclient = client.GetSClient()!;
            var view = sclient.MainView1354!;
            view.SetInterface1DCObject(NebulaObject);
            view.Byte130 = false;
            var scene = view.GetWorldScene()!;
            scene.SetFogEnable(true);
            if (CurrentRoom is not null)
            {
                scene.SetFogRange(RoomFogNear, RoomFogFar);
                scene.SetFogColor(RoomFogColour);
                view.SelectInterfaceView(1);
                return true;
            }
            scene.SetFogRange(BetweenFogNear, BetweenFogFar);
            scene.SetFogColor(BetweenFogColour);
            view.SelectInterfaceView(2);
        }
        return true;
    }

    // 007E9560 calls 0093EC20 directly on the room's boundary (+0x2C), which 004061A4 only sets to a mesh.
    private static EnbMeshClass Boundary(EnbInfluenceRoom room)
        => (EnbMeshClass)room.BoundaryMesh!;

    /// <summary>vt+4 = 007E8520(node): the tracked object's listener (+0x2C) told of its removal -> +0x28 = 0; any other
    /// node changes nothing.</summary>
    public void OnNodeNotified(object node)
    {
        if (ReferenceEquals(node, _listener)) Tracked = null;
    }

    /// <summary>vt+0x10 = 007E8550(id): +0x28 = FindClientObjectByObjectId(id), RebindObjectUpdateListener(+0x2C) onto it;
    /// with an object the sphere is refreshed (<see cref="RefreshSphere"/>).</summary>
    public void SetTrackedObject(EnbClientGameObject? found)
    {
        Tracked = found;
        _listener.Listen(Tracked);
        if (Tracked is not null) RefreshSphere();
    }

    /// <summary>vt+0x14 = 007E8620(sphere): +0x3C..+0x48 copied.</summary>
    public void SetSphere(in EnbSphereClass sphere) => Sphere = sphere;

    /// <summary>vt+0x18 = 007E8650(name): the old +0x4C freed, +0x4C = a copy (DuplicateCString), then with a tracked
    /// object the sphere is refreshed as in 007E8550.</summary>
    public void SetName(string? name)
    {
        Name = name;
        if (Tracked is not null) RefreshSphere();
    }

    /// <summary>The tail 007E8550 and 007E8650 share: the tracked object's render object (006F3BC0, referenced; none is
    /// retail's call through null and throws); with a name, its sub-object of that name (vt+0x70, referenced) when there
    /// is one: Validate_Transform (vt+0x4C), the render object released and the sub-object used; +0x3C..+0x48 = the used
    /// object's bounding sphere (vt+0xF0); it is released.</summary>
    private void RefreshSphere()
    {
        var obj = Tracked!.RenderObject!;
        obj.AddRef();
        var used = obj;
        if (Name is not null && obj.GetSubObjectByName(Name) is { } sub)
        {
            sub.ValidateTransform();
            obj.ReleaseRef();
            used = sub;
        }
        Sphere = used.GetBoundingSphere();
        used.ReleaseRef();
    }

    /// <summary>vt+0 = 007E9300 -> 007E9380: +0x78 set -> its room object leaves its scene (vt+0x38), the room released,
    /// +0x78 = 0; +0x7C and +0x84 released and cleared; a remaining room table: each room released, the table freed; the
    /// room system's 008D91B0; +0x4C freed; the listener (+0x2C) and the client node (+0x04) unlinked. vt+0xC (007E8370)
    /// returns the object itself and has no state.</summary>
    public void Destroy()
    {
        if (CurrentRoom is { } current)
        {
            current.RenderObject!.RemoveFromScene();
            current.ReleaseRef();
            CurrentRoom = null;
        }
        Room0?.ReleaseRef();
        Room0 = null;
        NebulaObject?.ReleaseRef();
        NebulaObject = null;
        if (Rooms is { } rooms)
        {
            for (int i = 0; i < RoomCount; i++)
            {
                rooms[i]?.ReleaseRef();
                rooms[i] = null;
            }
            Rooms = null;
        }
        RoomSystem.Destroy();
        Name = null;
        _listener.Listen(null);
        EnbClientObjectRegistry.Unlink(Node);
    }

    private sealed class TrackListener(EnbInfluenceObject owner) : EnbObjectUpdateListener
    {
        protected override void ObjectRemoved(EnbClientGameObject obj) => owner.OnNodeNotified(this);
    }
}
