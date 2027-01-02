using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Somebody in a room of a station as the room knows him (0x38 bytes, end 00632E50): the player, one of those who belong to it, or another player. Managed, for it holds counted managed
/// objects; it is made with the room or when somebody comes, never in a frame.</summary>
public sealed class EnbStationOccupant
{
    /// <summary>+0x04: the person, or (+0x08) one who walks about by himself. A trader who is only a booth has neither.</summary>
    public EnbClientAvatarObject? Person04;
    public EnbAmbientAvatarObject? Ambient08;
    /// <summary>+0x0C: the text with his name; +0x10: the one with his guild, or with what he is.</summary>
    public EnbInterfaceTextElementRenderObj? Name0C;
    public EnbInterfaceTextElementRenderObj? Guild10;
    /// <summary>+0x14.</summary>
    public EnbUiButtonGadget? Gadget14;
    /// <summary>+0x24: what stands in <see cref="Guild10"/>.</summary>
    public EnbHeapString Tag24;
    /// <summary>+0x34: his rank in the guild, -1 without one.</summary>
    public int Rank34 = -1;
    /// <summary>+0x00: the id of another player.</summary>
    public uint Id00;
    /// <summary>+0x18: what he does, as the server says it: bit 0 he runs, 0x3E something with his hands, 0x40 he comes in a beam.</summary>
    public int Doing18;
    /// <summary>+0x20: so many seconds more it stands over him that he speaks.</summary>
    public float Speaks20;

    public EnbStationOccupant() => Tag24.Construct();

    /// <summary>00632E50, and the block.</summary>
    public void End()
    {
        if (Person04 is { } person)
        {
            person.EndBeam();
            person.RemoveFromScene();
            person.ReleaseRef();
            Person04 = null;
        }

        Drop(ref Name0C);
        Drop(ref Guild10);
        if (Gadget14 is { } gadget) EnbGadget.Destroy(gadget);
        Gadget14 = null;
        Tag24.Destruct();
        Ambient08?.ReleaseRef();
        Ambient08 = null;
    }

    /// <summary>A text out of its scene, and let go.</summary>
    internal static void Drop(ref EnbInterfaceTextElementRenderObj? text)
    {
        text?.RemoveFromScene();
        text?.ReleaseRef();
        text = null;
    }

    /// <summary>00633180: his texts say who he is, hidden until somebody wants to see them. One without a person or without a text for his name is reported ("!Avatar &amp;&amp; !AmbientAvatar" 00B8B21C, line 0x170; "!NameTag" 00B8B210, line 0x171).</summary>
    public unsafe void ShowNames()
    {
        if ((Person04 ?? Ambient08) is not { } person)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8B21C, EnbStationRoom.File, 0x170);
            return;
        }
        if (Name0C is not { } name)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8B210, EnbStationRoom.File, 0x171);
            return;
        }

        byte* text = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
        int length = EnbClientAvatarData.FullName(person.AvatarData, text);
        SetHiddenText(name, new ReadOnlySpan<byte>(text, length + 1));
        if (Guild10 is { } guild) SetHiddenText(guild, TextOf(in Tag24));
    }

    /// <summary>The colour of a text and, the same, its second one.</summary>
    internal static void SetColour(EnbInterfaceTextElementRenderObj text, Vector3 colour)
    {
        (text.Colour494.X, text.Colour494.Y, text.Colour494.Z) = (colour.X, colour.Y, colour.Z);
        text.Colour4A4 = text.Colour494;
    }

    /// <summary>What <see cref="Guild10"/> says of the guild of his ship (006FFFF0, 00700670, 006FFF50), in the colour of the tag, or in the given one.</summary>
    internal void TakeGuild(EnbClientGameObject ship, Vector3 colour)
    {
        ship.GetGuildTag(ref Tag24);
        ship.GetGuildTagColour(ref colour);
        SetColour(Guild10!, colour);
        Rank34 = ship.GetGuildRank();
    }

    internal static unsafe ReadOnlySpan<byte> TextOf(ref readonly EnbHeapString text) => new(text.CStr(), (int)text.Length + 1);

    internal static void SetHiddenText(EnbInterfaceTextElementRenderObj text, ReadOnlySpan<byte> what)
    {
        text.SetTextWidgetText(what, 0);
        text.SetHidden(true);
        text.RestartText(2);
    }
}

/// <summary>The whole screen under a room: a click that nobody else takes (0x44 bytes, vtable 00AFE174, constructor 006B6050). Its listener hears nothing; the window has its event.</summary>
public sealed class EnbStationFloorGadget() : EnbRectGadget(0, 0, 640, 480, 0xFF)
{
    /// <summary>Not in retail: whose mouse it is.</summary>
    internal IEnbInterfaceClient? Client;

    // Not while an item is dragged: with the interface hidden nobody sees where it goes, and here it would be thrown away.
    internal override bool IsOfSpace => Client?.Mouse1274.Drag2C is null;

    /// <summary>vt+0x1C 006B60A0 (raw: itself): an item that is let go here is thrown away, as in space (005A0740).</summary>
    public override int Slot1C() => 1;

    /// <summary>vt+0x2C 006B6110 (RET 0x10; raw).</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        WasPressed |= (events & 1) != 0;
        return (events & EventMask10) != 0;
    }

    /// <summary>Not in retail: the left button went down on it (<see cref="EnbNextStationWalk"/> takes it).</summary>
    internal bool WasPressed;

    /// <summary>vt+0x34 006B6130 (RET 0x10; raw): the double clicks 4 and 0x40 of an event that is not its own are asked once more, and still not taken.</summary>
    public override bool HandleInput(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (base.HandleInput(ref e, x, y, events)) return true;
        if ((events & 0x44) != 0) OnEvent(ref e, x, y, events & 0x44);
        return false;
    }
}

/// <summary>A room of a station (0x224 bytes, vtable 00AF836C; ui_starbase.cpp 00633010..00645250): the hangar, the main deck, the bazaar or the lounge, with the people, the terminals and the doors in it. The view makes it at the first visit and keeps it (<see cref="EnbStationView.ShowRoom"/>). Who is where stands in <see cref="EnbStationInfo"/>, the places are bones of the room's model. <para>Made, loaded, opened, closed, let go; 20d: the other
/// players in it; 20e: where the player comes in, his ship and the lights; 20f: its frame, the keys and the camera; 20g: the doors; 20h: the clicks; 20i: the names, the floor; 20j: those who walk about; 20k: the menu over another player. The parts of the later chunks are partial methods that nobody fills yet: those who walk about (20j), the window of the signs (20k).</para> <para>Not as in retail: +0xB4, what there is in the room, is asked of the
/// view each time, for a second packet 0x52 frees the first one's; a room the server has not told of has nothing in it, where retail reads through a null.</para></summary>
public sealed unsafe partial class EnbStationRoom : EnbMeshWindow, IEnbStationRoom
{
    /// <summary>00B8B23C: ui_starbase.cpp.</summary>
    internal const uint File = 0x00B8B23C;

    /// <summary>How many people belong to a room, and how many terminals and doors it can have.</summary>
    public const int MaxPeople = 14, MaxPlaces = 4;

    /// <summary>The ids of the events: the ship; the people, from their slot 0 on; the terminals; the doors; the floor.</summary>
    public const int ActionShip = 1, ActionPeople = 2, ActionTerminals = 0x11, ActionDoors = 0x16, ActionFloor = 0x2D;

    /// <summary>+0xAC: which room of the view it is; +0xB0: the view.</summary>
    public int RoomAC { get; }
    public EnbStationView ViewB0 { get; }

    /// <summary>+0xB8: the floor; the window's own.</summary>
    public EnbStationFloorGadget? FloorB8 { get; private set; }

    /// <summary>+0xBC: the bones the model of the room does not have: where the ship stands, the wall terminals. In the model of the room.</summary>
    public EnbRenderObjClass? ExtraBC { get; private set; }

    /// <summary>+0xC0, +0xC4, +0xC8: -1 for none.</summary>
    public int ChosenC0 = -1, SpeakerC4 = -1, FieldC8 = -1;

    /// <summary>+0xCC: the player.</summary>
    public EnbStationOccupant? PlayerCC { get; private set; }

    /// <summary>+0xF8 and +0x108: the terminals.</summary>
    public readonly EnbUiButtonGadget?[] TerminalsF8 = new EnbUiButtonGadget?[MaxPlaces];
    public readonly EnbRenderObjClass?[] Terminals108 = new EnbRenderObjClass?[MaxPlaces];

    /// <summary>+0x118 and +0x128: the doors, or the walls where no door leads; a wall has no gadget.</summary>
    public readonly EnbUiButtonGadget?[] Doors118 = new EnbUiButtonGadget?[MaxPlaces];
    public readonly EnbRenderObjClass?[] Doors128 = new EnbRenderObjClass?[MaxPlaces];

    /// <summary>+0x138: a byte for each door.</summary>
    public readonly bool[] Doors138 = new bool[MaxPlaces];

    /// <summary>+0x13C: those who belong here, by their slot.</summary>
    public readonly EnbStationOccupant?[] People13C = new EnbStationOccupant?[MaxPeople];

    /// <summary>+0x180, +0x184: the player's ship, in the hangar alone.</summary>
    public EnbUiButtonGadget? Ship180 { get; private set; }
    public EnbRenderObjClass? Ship184 { get; private set; }

    /// <summary>+0x18C.</summary>
    public bool Byte18C { get; set; }

    /// <summary>+0x194: what is hidden while the room is closed: the goods, the pictures over the terminals, the signs, the bar, the tables; counted.</summary>
    private readonly List<EnbRenderObjClass> _parts194 = [];

    /// <summary>+0x1A0: what is in the model of the room only while it is open; counted. (Managed lists as every list of render objects; both are filled once.)</summary>
    private readonly List<EnbRenderObjClass> _moving1A0 = [];

    public IReadOnlyList<EnbRenderObjClass> Parts194 => _parts194;
    public IReadOnlyList<EnbRenderObjClass> Moving1A0 => _moving1A0;

    /// <summary>+0x1AC: so many frames until the player's ship comes, when he has just docked.</summary>
    public int Countdown1AC { get; private set; }

    /// <summary>+0x1B1, +0x1B2, +0x1B3, +0x1FC, +0x1FD, +0x200, +0x21C.</summary>
    public bool Byte1B1, Byte1B2, Byte1B3, Byte1FC, Byte1FD, Byte200, Byte21C;

    /// <summary>+0x1F8: the menu over another player (<see cref="EnbStationPlayerMenu"/>).</summary>
    public EnbInterfaceWindow? Signs1F8 { get; private set; }

    public EnbMeshWindow Window => this;
    bool Packets.IEnbServerRoom.Open7C => Open7C;

    // 00B8A870: what the station's data call the room.
    private uint Kind => RoomAC switch { 2 => 3, 3 => 2, _ => (uint)RoomAC };

    /// <summary>+0xB4.</summary>
    public EnbStationRoomInfo* InfoB4 => ViewB0.Info1B4 == null ? null : ViewB0.Info1B4->FindRoom(Kind);

    // One of the nine flags of a room.
    private static bool Has(EnbStationRoomInfo* info, int flag) => info != null && info->Has04[flag];

    /// <summary>+0x18 of the station: whose it is.</summary>
    private int Whose => ViewB0.Info1B4 == null ? 0 : ViewB0.Info1B4->Field18;

    // 00B8A950, 00B8A978, 00B8A880, 00B8A8A0. Whoever is none of the ten is the last: retail reads behind its tables.
    private static string LetterOf(int whose) => whose switch { 0 => "t", 1 => "j", 2 => "p", _ => "n" };
    private static string HangarOf(int whose) => whose switch { 0 => "tsd01", 1 => "jsd01", 2 => "psd01", _ => "tsd07" };
    private static readonly string[] s_names = ["hangar", "main", "bazaar", "lounge"], s_walls = ["B", "08_H", "08_V", "08"];

    /// <summary>ConstructStationAvatarDisplayController 006333E0(view, layer, number, model) (RET 0x10), in its order; the layer is that of the view's rooms (+0x80).</summary>
    public EnbStationRoom(EnbStationView view, int room, string model) : base(new EnbBridgeInterfaceMesh(model, 1), view, in view.Layer80, 0x224)
    {
        (RoomAC, ViewB0) = (room, view);
        var down = new EnbInputEvent { Key = 2 };
        Keys4C.Add(in down, 0x2B);
        var up = new EnbInputEvent { Key = 2, Flags = 0x1000 };
        Keys4C.Add(in up, 0x2C);
        ExtraBC = EnbW3DAssetManager.Instance!.CreateRenderObj($"{LetterOf(Whose)}extra_{s_names[room]}{Ending(InfoB4)}");       // 00B8B290, 00B8B280, 00B8B270
        if (ExtraBC is { } extra) Mesh84.Model1C!.AddSubObject(extra);
    }

    // A room with its flag 7 has another look, one with its flag 6 a second one.
    private static string Ending(EnbStationRoomInfo* info) => Has(info, 7) ? "_3" : Has(info, 6) ? "_2" : "";
    private static string Number(EnbStationRoomInfo* info) => Has(info, 7) ? "3" : Has(info, 6) ? "2" : "";

    /// <summary>vt+0 00633A90 -> 00633B50, in its order. (What has a gadget of its own is lent to the window's list, which forgets it without looking at it.)</summary>
    protected override void Destruct()
    {
        EndCarrier();
        Close();
        Signs1F8?.Release();
        Signs1F8 = null;
        Mesh84.DeleteItems(-1);
        LetGo(ExtraBC);
        ExtraBC = null;
        PlayerCC?.End();
        PlayerCC = null;
        if (Ship180 is { } gadget) EnbGadget.Destroy(gadget);
        Ship180 = null;
        LetGo(Ship184);
        Ship184 = null;
        foreach (ref var person in People13C.AsSpan())
        {
            person?.End();
            person = null;
        }

        LetGo(Doors128);
        LetGo(Terminals108);
        var model = Mesh84.Model1C;
        foreach (var part in _parts194)
        {
            model?.RemoveSubObject(part);
            LetGo(part);
        }

        _parts194.Clear();
        foreach (var part in _moving1A0)
        {
            model?.RemoveSubObject(part);
            part.SetAnimation();
            LetGo(part);
        }

        _moving1A0.Clear();
        base.Destruct();
    }

    private static void LetGo(EnbRenderObjClass? part)
    {
        part?.RemoveFromScene();
        part?.ReleaseRef();
    }

    private static void LetGo(EnbRenderObjClass?[] parts)
    {
        foreach (ref var part in parts.AsSpan())
        {
            LetGo(part);
            part = null;
        }
    }

    /// <summary>vt+0x7C 00638FF0(view, open) (RET 8): it keeps its layer, the scene of the view's rooms; the window of the signs goes with it.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        SetViewBase(view, open);
        Signs1F8?.SetView(view, false);
    }

    /// <summary>vt+0x88 00638CB0: a window opens over it: nothing in it can be pressed any more. The mouse is the plain one, but while a page of the browser is open, which has its own.</summary>
    public void Leave()
    {
        Byte1B3 = false;
        Byte1FD = true;
        foreach (var gadget in TerminalsF8) gadget?.SetEnabled(false);
        foreach (var person in People13C) person?.Gadget14?.SetEnabled(false);
        var sclient = Client40!.GetSClient()!;
        ShowMouse(sclient, PlainMouse, Browses(sclient));
        ViewB0.HideMouseText();
    }

    private const int PlainMouse = 2;

    // ---- what later chunks fill ----

    public void Return() => ReturnHere();
    public void Say(ReadOnlySpan<byte> text) => SayHere(text);
    public void SetDoing(int what) => SetDoingHere(what);
    public void ShowPlayerAnew() => ShowPlayerAnewHere();
    public void PutAvatar(uint id, float orient, Vector3 position, int action) => PutAvatarHere(id, orient, position, action);
    public void MoveAvatar(uint id, int room) => MoveAvatarHere(id, room);
    public void ReplaceAvatar(uint id, EnbAvatarData* looks) => ReplaceAvatarHere(id, looks);

    // EnbStationRoom.Click.cs.
    partial void ReturnHere();
    partial void SayHere(ReadOnlySpan<byte> text);
    partial void SetDoingHere(int what);
    // EnbStationRoom.Light.cs.
    partial void ShowPlayerAnewHere();
    partial void ComeIn(string camera);
    partial void LightPeople();
    // EnbStationRoom.People.cs.
    partial void PutAvatarHere(uint id, float orient, Vector3 position, int action);
    partial void MoveAvatarHere(uint id, int room);
    partial void ReplaceAvatarHere(uint id, EnbAvatarData* looks);
    partial void ForgetOthers();
    // EnbStationRoom.Ambient.cs.
    partial void MakeAmbient(EnbStationPerson* person, EnbStationOccupant occupant);
    // 00644F80:
    partial void MakeSigns();
}
