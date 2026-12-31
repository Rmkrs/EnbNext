using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The click into space and the steering with the right mouse button (viewbttn.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbViewButtonTests
{
    private static readonly List<string> s_sent = [];
    private static bool s_quiet;

    private static void Note(string what)
    {
        if (!s_quiet) s_sent.Add(what);
    }

    private static bool Send(EnbConnection* self, EnbPacket* packet)
    {
        var envelope = packet->Vt->MakeEnvelope(packet);
        var body = new ReadOnlySpan<byte>(envelope->Buffer.Data, envelope->Buffer.Length);
        Assert.Equal((0x17, 7u), (envelope->Opcode, BinaryPrimitives.ReadUInt32LittleEndian(body)));
        s_sent.Add("target " + BinaryPrimitives.ReadUInt32LittleEndian(body[4..]));
        EnbPacketEnvelope.Delete(envelope);
        return true;
    }

    private sealed class Client : EnbSClient, IEnbInterfaceClient
    {
        void IEnbInterfaceClient.SendMove(int kind) => Note(kind == 0 ? "move 0" : kind == 4 ? "move 4" : "move ?");
        void IEnbInterfaceClient.SetThrust(int direction) => Note(direction == 0 ? "thrust 0" : "thrust 1");
        void IEnbInterfaceClient.SendTurn(float part) { if (!s_quiet) Note(FormattableString.Invariant($"turn {part}")); }
        void IEnbInterfaceClient.SendTilt(float part) { if (!s_quiet) Note(FormattableString.Invariant($"tilt {part}")); }
        void IEnbInterfaceClient.Steer(float sideways, float upwards) { if (!s_quiet) Note(FormattableString.Invariant($"steer {sideways} {upwards}")); }
        void IEnbInterfaceClient.StopSteering() => Note("let go");
        void IEnbInterfaceClient.RestoreCamera00744D80() => Note("camera");
    }

    private sealed class Pointer : IEnbInterfaceMouse
    {
        public int Picture;
        public void Restore00515400() { }
        public void Hide005153B0() { }
        public int SetPicture00515120(int picture)
        {
            int before = Picture;
            Picture = picture;
            return before;
        }
        public Vector2 Place14 => default;
        public Vector2 Size1C => default;
        public EnbMouseDrag? Drag2C { get; set; }
    }

    private sealed class Drag() : EnbMouseDrag(null)
    {
        public override bool Step(float x, float y) => true;
    }

    private sealed class Keyboard : EnbKeyboardHandler
    {
        public bool Shift;
        public override bool Query(int key, int withModifiers) => key == 0x10 && Shift;
    }

    private sealed class Listener : IEnbGadgetListener
    {
        public readonly List<uint> Told = [];
        public void OnGadgetEvent(uint events, ref EnbInputEvent e, EnbGadget gadget)
        {
            if (!s_quiet) Told.Add(events);
        }
    }

    private sealed class Stage : IDisposable
    {
        private readonly EnbPacketCacheConnectionVt* _vt = (EnbPacketCacheConnectionVt*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
        private readonly EnbPacketCacheConnection* _connection = (EnbPacketCacheConnection*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnection));
        private readonly EnbKeyboardHandler? _keyboardBefore = EnbInputHandlers.Keyboard;
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundBefore = EnbRslSoundSystem.LoadAudioResource;
        private readonly uint _flagsBefore = EnbGadget.EventFlags;
        private readonly EnbInputEvent _eventBefore = EnbGadget.LastEvent;
        public readonly Rig Rig;
        public readonly Client Client;
        public readonly Pointer Mouse = new();
        public readonly Keyboard Keys = new();
        public readonly EnbRadarSystem Radar;
        public readonly EnbMainView View;
        public readonly EnbSpaceGadget Gadget;
        public readonly EnbClientGameObject Player, Other;

        public Stage(Rig rig)
        {
            Rig = rig;
            s_sent.Clear();
            s_quiet = false;
            _vt->Base.SendPacket = &Send;
            _connection->Base.Base.Vt = &_vt->Base;
            EnbInputHandlers.Keyboard = Keys;
            EnbRslSoundSystem.LoadAudioResource = (name, _) =>
            {
                s_sent.Add("sound " + EnbRslSoundSystem.Text(name));
                return null;
            };
            EnbPlayerRelationship.Forget();
            EnbPlayerRelationship.LoadGutterColours(rig.Files, "gutter_color.ini");
            Client = new() { FrameTime = 1000, PlayerObjectId = 7, Connection1124 = _connection, Mouse = Mouse };
            Client.LocalPlayer.Initialize(7);
            ((EnbLocalPlayerAuxData*)Client.LocalPlayer.Player)->GroupInfo.Object.Property.State = 1;
            Client.Options = EnbOptionsManager.Load(1, new EnbGraphicsDefaults(20000, 20000, 4, 0), new EnbIniTestDocs.TextFiles(""));
            Client.Targeting12A4 = new EnbTargeting(Client);
            Radar = new EnbRadarSystem(Client);
            View = new EnbMainView { Client = Client, Radar80 = Radar };
            Client.AddGameObject(Player = EnbClientGameObject.Create(Client, 1, 7));
            Client.AddGameObject(Other = EnbClientGameObject.Create(Client, 0, 8));
            Gadget = Make();
            rig.Said.Clear();
        }

        public EnbSpaceGadget Make() => new(0, 0, 640, 480, View);
        public EnbShipAuxData* Tree => (EnbShipAuxData*)Player.AuxDataTree;

        /// <summary>What it does with the events of the mouse at that place, and the picture of the mouse then.</summary>
        public (bool Done, int Picture, string Sent) Do(float x, float y, uint events)
        {
            EnbInputEvent e = default;
            s_sent.Clear();
            Mouse.Picture = -1;
            EnbGadget.EventFlags = events;
            bool done = Gadget.HandleInput(ref e, x, y, events);
            return (done, Mouse.Picture, string.Join(", ", s_sent));
        }

        public void Dispose()
        {
            EnbGadget.StickyLeft = EnbGadget.StickyRight = EnbGadget.EventGadget = null;
            EnbGadget.Destroy(Gadget);
            Radar.Destroy();
            Client.Destroy();
            Client.LocalPlayer.Destroy();
            Client.Options!.Destroy();
            NativeMemory.Free(_connection);
            NativeMemory.Free(_vt);
            EnbPlayerRelationship.Forget();
            EnbInputHandlers.Keyboard = _keyboardBefore;
            EnbRslSoundSystem.LoadAudioResource = _soundBefore;
            (EnbGadget.EventFlags, EnbGadget.LastEvent) = (_flagsBefore, _eventBefore);
        }
    }

    private static void On(Action<Stage> body) => Rig.With(rig =>
    {
        using var stage = new Stage(rig);
        body(stage);
    });

    private static void Set(EnbAuxDataValue<byte>* value, bool to)
    {
        value->Value = to ? (byte)1 : (byte)0;
        value->Property.Vt->FinalizeIncomingUpdate(&value->Property, &value->Property);
    }

    private const uint Click = 1, LetGo = 4, RightPress = 0x10, RightHeld = 0x20, RightLetGo = 0x40, Nothing = 0x80;
    private const string End = "turn 0, tilt 0, let go";

    [InstalledRetailFact(windowsOnly: true)]
    public void AClickTakesWhatIsUnderTheMouse() => On(s =>
    {
        var listener = new Listener();
        s.Gadget.SetListener(listener);
        Assert.Equal((true, 2, ""), s.Do(0.5f, 0.5f, Click));
        Assert.Same(s.Gadget, EnbGadget.StickyLeft);
        Assert.Equal((true, 2, ""), s.Do(0.5f, 0.5f, LetGo));
        Assert.Null(EnbGadget.StickyLeft);
        s.Radar.SetUnderMouse(s.Other);
        Assert.Equal((true, 2, ""), s.Do(0.5f, 0.5f, Nothing));
        Assert.Equal((true, 2, "target 8, sound TextClick01.wav"), s.Do(0.5f, 0.5f, Click));
        Assert.Equal((true, 2, ""), s.Do(0.5f, 0.5f, LetGo));
        Assert.Equal([Click, LetGo, Nothing, Click, LetGo], listener.Told);

        // The own ship brings the camera back.
        s.Radar.SetUnderMouse(s.Player);
        Assert.Equal((true, 2, "camera"), s.Do(0.5f, 0.5f, Click));
        s.Do(0.5f, 0.5f, LetGo);
        Assert.Empty(s.Rig.Said);

        // Without a choice of targets.
        s.Radar.SetUnderMouse(s.Other);
        var targeting = s.Client.Targeting12A4;
        s.Client.Targeting12A4 = null;
        Assert.Equal((true, 2, ""), s.Do(0.5f, 0.5f, Click));
        s.Client.Targeting12A4 = targeting;
        Assert.Equal([$"{0xED}"], s.Rig.Said);
        s.Rig.Said.Clear();

        // A button that is held already: asserted, and nothing is done (once more for the events that let go: none here).
        Assert.Equal((false, -1, ""), s.Do(0.5f, 0.5f, Click));
        Assert.Equal([$"{0x309}"], s.Rig.Said);
        s.Rig.Said.Clear();

        // Pressed and let go at once: the press is not taken, the letting go is told once more.
        Assert.True(s.Do(0.5f, 0.5f, Click).Done);
        listener.Told.Clear();
        Assert.Equal((false, 2, ""), s.Do(0.5f, 0.5f, Click | LetGo));
        Assert.Equal([Click | LetGo, LetGo], listener.Told);
        Assert.Equal([$"{0x309}"], s.Rig.Said);
        s.Rig.Said.Clear();

        // While the mouse drags something, and events that are not its own.
        s.Mouse.Drag2C = new Drag();
        Assert.Equal((false, -1, ""), s.Do(0.5f, 0.5f, Click));
        s.Mouse.Drag2C = null;
        Assert.Equal((false, -1, ""), s.Do(0.5f, 0.5f, 0x1000));
        EnbInputEvent other = default;
        Assert.False(s.Gadget.OnEvent(ref other, 0.5f, 0.5f, 0x1000));
        Assert.Equal(-1, s.Mouse.Picture);
        Assert.NotEqual(0, s.Gadget.Slot18());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheRightButtonTurnsTheShipToTheMouse() => On(s =>
    {
        s.Gadget.Throttles48 = false;
        // On something it only takes the button; held on it goes on.
        s.Radar.SetUnderMouse(s.Other);
        Assert.Equal((true, 2, ""), s.Do(0.75f, 0.25f, RightPress));
        Assert.False(s.Gadget.Steers4A);
        s.Do(0.75f, 0.25f, RightLetGo);
        s.Radar.SetUnderMouse(null);
        Assert.Equal((true, 8 + 5, "turn 0.5, tilt 0.5, steer 0.5 0.5"), s.Do(0.75f, 0.25f, RightPress));
        Assert.Same(s.Gadget, EnbGadget.StickyRight);
        Assert.True(s.Gadget.Steers4A);
        // Only another of the 32 by 32 cells is told.
        Assert.Equal((true, 8 + 5, ""), s.Do(0.78f, 0.28f, RightHeld));
        Assert.Equal((true, 8 + 5, "turn 0.5625, tilt 0.5, steer 0.5625 0.5"), s.Do(0.78125f, 0.25f, RightHeld));
        Assert.Equal((true, 8 + 5, "turn 0.5625, tilt 0.4375, steer 0.5625 0.4375"), s.Do(0.78125f, 0.28125f, RightHeld));
        foreach (var (x, picture) in ((float, int)[])[(0f, 8), (0.14f, 8), (0.15f, 9), (0.5f, 11), (0.9f, 14), (1f, 14)]) Assert.Equal((x, picture), (x, s.Do(x, 0.5f, RightHeld).Picture));
        // Something under the mouse makes it an arrow, and the ship goes on turning.
        s.Radar.SetUnderMouse(s.Other);
        Assert.Equal((true, 2, "turn -1, tilt -0, steer -1 -0"), s.Do(0f, 0.5f, RightHeld));
        s.Radar.SetUnderMouse(null);
        Assert.Equal((true, 2, End), s.Do(0f, 0.5f, RightLetGo));
        Assert.Null(EnbGadget.StickyRight);
        Assert.False(s.Gadget.Steers4A);
        Assert.Equal((true, 2, ""), s.Do(0f, 0.5f, Nothing));
        // The same cell is told again after that.
        Assert.Equal((true, 8, "turn -1, tilt -0, steer -1 -0"), s.Do(0f, 0.5f, RightPress));
        // Shift ends it.
        s.Keys.Shift = true;
        Assert.Equal((true, 2, End), s.Do(0f, 0.5f, RightHeld));
        Assert.Equal((true, 2, ""), s.Do(0f, 0.5f, RightHeld));
        s.Keys.Shift = false;
        s.Do(0f, 0.5f, RightLetGo);
        Assert.Empty(s.Rig.Said);

        // A place outside the screen is asserted, and used.
        Assert.Equal((true, 14, "turn 2, tilt 2, steer 2 2"), s.Do(1.5f, -0.5f, RightHeld));
        Assert.Equal([$"{0x185}", $"{0x186}"], s.Rig.Said);
        s.Rig.Said.Clear();
        Assert.Equal((true, 8, "turn -2, tilt -2, steer -2 -2"), s.Do(-0.5f, 1.5f, RightHeld));
        Assert.Equal([$"{0x185}", $"{0x186}"], s.Rig.Said);
        s.Rig.Said.Clear();
        // A button that is let go while the mouse drags something: the ship turns on (as in retail).
        s.Mouse.Drag2C = new Drag();
        Assert.Equal((false, -1, ""), s.Do(0.5f, 0.5f, RightLetGo));
        s.Mouse.Drag2C = null;
        Assert.True(s.Gadget.Steers4A);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void InTheMiddleTheShipFliesToo() => On(s =>
    {
        s.Gadget.Throttles48 = true;
        string Did(float x, float y, uint events)
        {
            var (done, picture, sent) = s.Do(x, y, events);
            Assert.True(done);
            if (s.Gadget.Steers4A) Assert.Equal(s.Gadget.Thrusts49, picture >= 0xF);
            return string.Join(", ", sent.Split(", ").Where(t => t.StartsWith("move") || t.StartsWith("thrust")));
        }
        const string Flies = "move 0, thrust 1", Stops = "move 4, thrust 0";
        Assert.Equal((true, 0xF + 3, "turn 0, tilt -0, steer 0 -0, move 0, thrust 1"), s.Do(0.5f, 0.5f, RightPress));
        Assert.Equal("", Did(0.5f, 0.5f, RightHeld));
        // The edges are outside.
        foreach (var (x, y) in ((float, float)[])[(0.25f, 0.5f), (0.75f, 0.5f), (0.5f, 0.2f), (0.5f, 0.8f)])
        {
            Assert.Equal((x, y, Stops), (x, y, Did(x, y, RightHeld)));
            Assert.Equal("", Did(x, y, RightHeld));
            Assert.Equal(Flies, Did(x == 0.25f ? 0.2501f : x == 0.75f ? 0.7499f : x, y == 0.2f ? 0.2001f : y == 0.8f ? 0.7999f : y, RightHeld));
        }
        Assert.Equal(Stops, Did(0.5f, 0.5f, RightLetGo));
        Assert.False(s.Gadget.Thrusts49);
        Assert.Equal("", Did(0.5f, 0.5f, Nothing));

        // Not with the option off, and then it is not stopped either.
        Assert.Equal(Flies, Did(0.5f, 0.5f, RightPress));
        s.Gadget.Throttles48 = false;
        Assert.Equal("", Did(0.5f, 0.5f, RightHeld));
        Assert.False(s.Gadget.Thrusts49);
        s.Gadget.Throttles48 = true;
        Assert.Equal(Flies, Did(0.5f, 0.5f, RightHeld));
        s.Gadget.Throttles48 = false;
        Assert.Equal("", Did(0.5f, 0.5f, RightLetGo));
        Assert.False(s.Gadget.Thrusts49);
        s.Gadget.Throttles48 = true;

        // The server locks the speed: what the mouse did goes on.
        Assert.Equal(Flies, Did(0.5f, 0.5f, RightPress));
        Set(&s.Tree->LockSpeed, true);
        Assert.Equal("", Did(0.1f, 0.5f, RightHeld));
        Assert.True(s.Gadget.Thrusts49);
        Assert.Equal((true, 2, End), s.Do(0.1f, 0.5f, RightLetGo));
        Assert.False(s.Gadget.Thrusts49);
        Assert.Equal((true, 8, "turn -1, tilt -0, steer -1 -0"), s.Do(0f, 0.5f, RightPress));
        // Both: an arrow, and the ship turns on until the button is let go.
        Set(&s.Tree->LockOrient, true);
        Assert.Equal((true, 2, ""), s.Do(1f, 0.5f, RightHeld));
        Assert.True(s.Gadget.Steers4A);
        Assert.Equal((true, 2, End), s.Do(1f, 0.5f, RightLetGo));
        // The steering alone: it flies.
        Set(&s.Tree->LockSpeed, false);
        Assert.Equal((true, 0xF + 3, Flies), s.Do(0.5f, 0.5f, RightPress));
        Assert.Equal((true, 2, End + ", " + Stops), s.Do(0.5f, 0.5f, RightLetGo));
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheOptionStaysAsItIs() => On(s =>
    {
        bool Option() => s.Client.Options!.GetBoolean("Cpit_ThrottleRightMouse"u8);
        Assert.Equal(Option(), s.Gadget.Throttles48);
        foreach (bool on in (bool[])[false, true, false])
        {
            var gadget = s.Make();
            gadget.Throttles48 = on;
            EnbGadget.Destroy(gadget);
            Assert.Equal(on, Option());
            Assert.Equal(on ? 1 : 0, s.Client.Options!.FindBoolean("Cpit_ThrottleRightMouse"u8)->Value);
            gadget = s.Make();
            Assert.Equal(on, gadget.Throttles48);
            EnbGadget.Destroy(gadget);
        }
        Assert.True(s.Gadget.HitTest(0f, 0f) && s.Gadget.HitTest(1f, 1f));
        // Without options it flies.
        var options = s.Client.Options;
        s.Client.Options = null;
        var alone = s.Make();
        Assert.True(alone.Throttles48);
        EnbGadget.Destroy(alone);
        s.Client.Options = options;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void SteeringLeavesNothingBehind() => On(s =>
    {
        s.Gadget.Throttles48 = true;
        s_quiet = true;
        void Turn()
        {
            EnbInputEvent e = default;
            for (int i = 0; i < 300; i++)
            {
                uint events = i % 50 == 0 ? RightPress : i % 50 == 49 ? RightLetGo : RightHeld;
                EnbGadget.EventFlags = events;
                Assert.True(s.Gadget.HandleInput(ref e, i / 300f, 0.5f, events));
            }
        }
        Turn();
        uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        long before = GC.GetAllocatedBytesForCurrentThread();
        Turn();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    });
}
