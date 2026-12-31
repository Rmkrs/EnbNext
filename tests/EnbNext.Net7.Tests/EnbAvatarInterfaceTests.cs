using System.Numerics;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The characters of the account (ui_avsel.cpp 0055C650) on the character view, with the installed model, texts and people. The names are made up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAvatarInterfaceTests : IDisposable
{
    private readonly EnbCharacterViewTests _globals = new(); // puts back the people, the tutorial and the sound

    public void Dispose() => _globals.Dispose();

    private sealed class Question : IEnbViewQuestion
    {
        public readonly List<string> Asked = [];
        public int Answer;
        public bool Open7C { get; set; }
        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width)
        {
            Asked.Add(Of(kind) + "|" + Of(text) + "|" + width);
            Open7C = true;
        }
        public int TakeAnswer(ReadOnlySpan<byte> kind)
        {
            int answer = Answer;
            Answer = 0;
            return answer;
        }
        public void Close() => Open7C = false;
    }

    private static string Of(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)]);

    /// <summary>A character: its slot, its name (a second one after a space), race, profession, galaxy, level, place.</summary>
    private readonly record struct One(int Slot, string Name, int Race = 0, int Profession = 0, int Galaxy = 7, int Level = 12, string Place = "Somewhere");

    private sealed class Login : IEnbAvatarTask, IDisposable
    {
        public readonly List<string> Said = [];
        public readonly One?[] Slots = new One?[5];
        public EnbAvatarInterface? Window;
        private readonly EnbClientAvatarData[] _looks = new EnbClientAvatarData[5];
        private readonly EnbShipData* _ships = (EnbShipData*)EnbRetailHeap.AllocateMemory((uint)(5 * sizeof(EnbShipData)));
        private readonly EnbGlobalServerNode* _head = EnbRetailHeap.AllocateMemory<EnbGlobalServerNode>();
        private readonly EnbGlobalServerNode* _node = EnbRetailHeap.AllocateMemory<EnbGlobalServerNode>();

        public Login(params One[] all)
        {
            for (int i = 0; i < 5; i++) EnbShipData.Construct(_ships + i);
            EnbGlobalServerInfo.Construct(&_node->Server);
            _head->Next = _head->Previous = _node;
            _node->Next = _node->Previous = _head;
            Galaxy("Orion", 7, 45, 100);
            foreach (var one in all) Set(one);
        }

        public void Galaxy(string name, int id, int load, int room)
        {
            new Span<byte>(_node->Server.Name, 0x40).Clear();
            Encoding.Latin1.GetBytes(name, new Span<byte>(_node->Server.Name, 0x40));
            (_node->Server.Field48, _node->Server.Field54, _node->Server.Field58, _node->Server.Field5C) = (id, load, room, 1);
        }

        public void Set(One one)
        {
            Slots[one.Slot] = one;
            var looks = EnbClientAvatarData.CreateDefault(one.Race, one.Profession, one.Slot & 1);
            var names = one.Name.Split(' ');
            looks.Bytes.AsSpan(0xD4, 0x28).Clear();
            Encoding.Latin1.GetBytes(names[0], looks.Bytes.AsSpan(0xD4, 0x14));
            if (names.Length > 1) Encoding.Latin1.GetBytes(names[1], looks.Bytes.AsSpan(0xE8, 0x14));
            _looks[one.Slot] = looks;
            _ships[one.Slot].Hull = 40 + one.Slot;
        }

        public void Dispose()
        {
            EnbRetailHeap.FreeMemory(_ships);
            EnbRetailHeap.FreeMemory(_head);
            EnbRetailHeap.FreeMemory(_node);
        }

        public IEnbInterfaceMouse? Mouse18 => null;
        public void Quit() => Said.Add("quit");
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore) => Window = mode == 2 ? new EnbAvatarInterface(view, scene, this) : null;
        public bool Answered1D { get; set; }
        public int Slot1080 { get; set; } = -1;
        public bool HasCharacter(int slot) => Slots[slot] is not null;
        public int GalaxyOf(int slot) => Slots[slot]?.Galaxy ?? 0;
        public int LevelOf(int slot) => Slots[slot]?.Level ?? 0;
        public ReadOnlySpan<byte> LocationOf(int slot) => Encoding.Latin1.GetBytes((Slots[slot]?.Place ?? "") + "\0");
        public EnbClientAvatarData LooksOf(int slot) => _looks[slot];
        public EnbShipData* ShipOf(int slot) => _ships + slot;
        public EnbGlobalServerNode* Servers => _head;
        public void Delete() => Said.Add("delete " + Slot1080);
        public void Enter() => Said.Add("enter " + Slot1080);
        public void GoNext() => Said.Add("next " + Slot1080);
        public void GoBack() => Said.Add("back");
        public bool TutorialCompleted { get; set; }
    }

    private sealed class Stage : IDisposable
    {
        public readonly Rig Rig;
        public readonly Login Task;
        public readonly Question Question = new();
        public readonly List<string> Sounds = [];
        public readonly EnbCharacterView View;
        public EnbAvatarInterface Window => Task.Window!;
        public EnbRenderObjClass Model => View.Models1B8[0]!;

        public Stage(Rig rig, Login task)
        {
            Rig = rig;
            Task = task;
            EnbRslSoundSystem.LoadAudioResource = (sound, priority) =>
            {
                int end = sound.IndexOf((byte)0);
                Sounds.Add(Encoding.Latin1.GetString(end < 0 ? sound : sound[..end]) + " " + priority);
                return null;
            };
            View = new EnbCharacterView(Task, 1) { Object34 = Question };
            View.SetMode(2);
        }

        public void Dispose() => EnbCharacterViewTests.Drop(View);

        public void Frame(uint time = 50)
        {
            Rig.Pass(time);
            View.UpdateView();
            View.Render(true);
        }

        public void Until(Func<bool> done)
        {
            for (int i = 0; i < 3000; i++)
            {
                if (done()) return;
                Frame();
            }
            Assert.Fail("it never comes");
        }

        public void ComeIn() => Until(() => !Window.ComesFC);
        public void Choose(int slot)
        {
            Assert.True(Press(Window.Buttons9C[slot]));
            Until(() => Window.Close96);
            Frame();
        }

        public bool Press(EnbGadget? gadget) => Key((int)gadget!.GetNumber());
        public bool Key(int key)
        {
            var e = new EnbInputEvent { Key = (ushort)key };
            return View.Dispatcher04.Dispatch(in e);
        }

        public EnbInterfaceTextElementRenderObj Text(string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), Model);
        public string Words(string name) => Rig.TextOf(Text(name)).TrimEnd(); // an empty text is a space
        public string[] Names() => [.. Enumerable.Range(0, 5).Select(i => Words(TextNames[i]))];
        /// <summary>Which of the eight buttons can be used; each text is seen as its button is.</summary>
        public string On()
        {
            var on = new StringBuilder();
            for (int i = 0; i < 8; i++)
            {
                bool enabled = Window.Buttons9C[i]!.IsEnabled();
                Assert.Equal(enabled ? 1f : 0.33f, Text(TextNames[i]).Field2FC);
                on.Append(enabled ? '1' : '0');
            }
            return on.ToString();
        }
        /// <summary>The mood of a character (+0x114), which its words set.</summary>
        public int MoodOf(int slot) => Window.PeopleBC[slot]!.AvatarData.ReadInt32(0x1C);
        /// <summary>The mood that some words make, tried on another one.</summary>
        public int MoodBy(string words, int slot)
        {
            Window.PeopleBC[slot]!.Say(Encoding.ASCII.GetBytes(words + "\0"), true, false);
            return MoodOf(slot);
        }
        public string Way => View.Plays1D4[1].Animation?.GetName()!.ToUpperInvariant() ?? "";
        /// <summary>What was reported, but for the line 0x87A: now and then the avatar picks a movement at random that the installed files do not have, and says so, as in retail.</summary>
        public IEnumerable<string> Told => Rig.Said.Where(x => x != "2170");
    }

    private static readonly string[] Parts = ["name00", "name01", "name02", "name03", "name04", "delete", "continue", "cancel"];
    private static readonly string[] TextNames = ["fe12_Name_00", "fe12_Name_01", "fe12_Name_02", "fe12_Name_03", "fe12_Name_04", "fe12_Delete", "fe12_confirm", "fe12_exit"];
    private static readonly One[] Three = [new(0, "Aaa"), new(2, "Bbb Ccc", 1, 1, 7, 150), new(3, "Ddd", 2, 2, -1)];

    private static void With(Action<Stage> body, params One[] all) => EnbCharacterViewTests.With(rig =>
    {
        using var task = new Login(all);
        using var stage = new Stage(rig, task);
        body(stage);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_part_every_text_and_every_place_is_in_the_installed_models() => With(s =>
    {
        string[] models = [.. s.View.Models1B8.Take(3).Select(m => m!.GetName()!.ToUpperInvariant())];
        Assert.Equal(["FE12A", "FE01C", "FE_ROOM"], models);
        for (int i = 0; i < 8; i++)
        {
            var part = s.Model.GetSubObjectByName(Parts[i])!;
            Assert.Same(part, s.Window.Buttons9C[i]!.Object30);
            part.ReleaseRef();
            Assert.NotSame(EnbAttachedTexts.Instance!.None18, s.Text(TextNames[i]));
            Assert.Equal((0x55u, 3u), (s.Window.Buttons9C[i]!.EventMask10, s.Window.Buttons9C[i]!.Looks60));
        }
        foreach (string name in (string[])["fe12_Race_Title", "fe12_Prof_Title", "fe12_Level_Title", "fe12_Server_Title", "WRAP_fe12_Location_Title", "fe12_ReferralText", "fe12_ReferralButton"])
            Assert.NotNull(EnbAttachedTexts.Instance!.Peek(s.Model)!.Find(Encoding.ASCII.GetBytes(name + "\0")));
        for (int i = 0; i < 5; i++) Assert.True(s.View.Models1B8[1]!.GetBoneIndex($"DUDE{i:00}") > 0);
        // What was EA's is not to be seen.
        var referral = s.Model.GetSubObjectByName("click_me")!;
        Assert.True(referral.IsHidden() && s.Text("fe12_ReferralText").IsHidden() && s.Text("fe12_ReferralButton").IsHidden());
        referral.ReleaseRef();
        foreach (string name in (string[])["FE01C.FE01C-1", "FE01C.FE01C-5", "FE01C.FE01C-6", "FE01C.FE01C-7", "FE01C.FE01C-8", "FE01C.FE01C-9", "FE01C.FE01C-10", "FE12A.FE12A-1"])
        {
            var way = s.Rig.Assets.GetHAnim(name);
            Assert.NotNull(way);
            way.ReleaseRef();
        }

        Assert.Equal((new Vector3(0f, -90f, -90f), Vector3.Zero, 45f), (s.View.CameraAngles58, s.View.CameraOffset4C, s.View.FieldOfView64));
        Assert.Equal((1f, 500f), (s.View.Camera68!.ZNear, s.View.Camera68.ZFar));
        Assert.Equal(new Vector3(0.8f, 0.3f, 0.3f), s.View.RoomLights3A8[1]!.Diffuse);
        Assert.Equal(["Aaa", "New Character", "Bbb Ccc", "Ddd", "New Character"], s.Names());
        for (int i = 0; i < 5; i++)
        {
            bool there = i is 0 or 2 or 3;
            Assert.Equal((there, there, there), (s.Window.ThereE4[i], s.Window.PeopleBC[i] is not null, s.Window.GadgetsD0[i] is not null));
            if (!there) continue;
            var gadget = s.Window.GadgetsD0[i]!;
            Assert.Same(s.Window.PeopleBC[i]!.F2BC, gadget.Object30);
            Assert.Equal((0x55u, 0u, 0x2400u), (gadget.EventMask10, gadget.Looks60, gadget.Flags2C & 0x2400));
            Assert.Same(s.View.Scene6C, gadget.Layer38.Scene1C);
            Assert.Same(s.View.Camera68, gadget.Layer38.Camera20);
            Assert.Equal(1, s.Window.PeopleBC[i]!.F204);
            Assert.NotSame(s.Task.LooksOf(i), s.Window.PeopleBC[i]!.AvatarData);
        }
        Assert.Empty(s.Told);
    }, Three);

    [InstalledRetailFact(windowsOnly: true)]
    public void It_comes_in_and_the_camera_goes_to_the_one_that_is_chosen() => With(s =>
    {
        var w = s.Window;
        Assert.Equal(("00000000", "FE01C.FE01C-1", false), (s.On(), s.Way, s.View.Plays1D4[1].Backwards));
        Assert.False(s.Press(w.Buttons9C[0]) || s.Key(0x1B) || s.Key(0xD));
        s.ComeIn();
        Assert.Equal(("11111001", "FE01C.FE01C-10", 1), (s.On(), s.Way, s.View.Plays1D4[1].State));
        Assert.Empty(s.Sounds);
        // All of them move in each frame.
        var moved = w.PeopleBC.Select(p => p?.FE4).ToArray();
        s.Frame();
        for (int i = 0; i < 5; i++) Assert.Equal(i is 0 or 2 or 3, moved[i] != w.PeopleBC[i]?.FE4);
        // Without a slot there is nothing to go on with or to delete.
        Assert.True(s.Key(0xD));
        Assert.True(w.OnAction(6));
        Assert.Equal(["Login_Mouse_Click 2", "Avatar_Delete_Character 2"], s.Sounds);
        Assert.Empty(s.Question.Asked);
        Assert.False(w.OnAction(9) || w.OnAction(0x11) || w.OnAction(0) || w.OnAction(16));
        s.Sounds.Clear();

        Assert.True(s.Press(w.Buttons9C[2]));
        Assert.Equal(["ButtonClick02.wav 2"], s.Sounds);
        Assert.Equal((2, true, false, "00000000", "FE01C.FE01C-7", false), (w.Chosen90, w.Goes95, w.Close96, s.On(), s.Way, s.View.Plays1D4[1].Backwards));
        Assert.Equal(("FE12A.FE12A-1", false, 0f), (s.View.Plays1D4[0].Animation!.GetName()!.ToUpperInvariant(), s.View.Plays1D4[0].Backwards, s.View.Plays1D4[0].Frame));
        Assert.Equal([false, false, true, false, false], TextNames.Take(5).Select(n => s.Text(n).Field44C == 1));
        Assert.Equal(("Race: Jenquai", "Class: Seeker", "Level: 150", "Galaxy: Orion (50% full)"), (s.Words("fe12_Race_Title"), s.Words("fe12_Prof_Title"), s.Words("fe12_Level_Title"), s.Words("fe12_Server_Title")));
        Assert.Contains("Location: Somewhere", s.Words("WRAP_fe12_Location_Title"));
        s.Frame();
        Assert.False(s.Press(w.Buttons9C[0])); // the camera is on its way
        int normal = s.MoodBy("/normal", 3), happy = s.MoodBy("/happy", 3);
        Assert.NotEqual(normal, happy);
        s.MoodBy("/normal", 2);
        s.Until(() => w.Close96);
        Assert.Equal(happy, s.MoodOf(2)); // "at your service"
        s.Frame();
        Assert.Equal(("11111111", false, false), (s.On(), w.Goes95, w.WaitsF9));

        // The same again: only the click. Another one: back first, then to it.
        Assert.True(s.Press(w.Buttons9C[2]));
        Assert.Equal((false, true), (w.Returns94, w.Close96));
        Assert.True(s.Press(w.GadgetsD0[0])); // on the character itself
        Assert.Equal((0, true, false, "FE01C.FE01C-7", true, true), (w.Chosen90, w.Returns94, w.Close96, s.Way, s.View.Plays1D4[1].Backwards, s.View.Plays1D4[0].Backwards));
        Assert.Equal("Race: Jenquai", s.Words("fe12_Race_Title"));
        Assert.Equal(normal, s.MoodOf(2));
        s.Until(() => w.Goes95);
        Assert.Equal(("FE01C.FE01C-5", "Race: Terran", "Class: Enforcer"), (s.Way, s.Words("fe12_Race_Title"), s.Words("fe12_Prof_Title")));
        s.Until(() => w.Close96);
        s.Frame();
        Assert.Empty(s.Task.Said);

        // Cancel: back to all of them; once more: out, to the screen before.
        Assert.True(s.Press(w.Buttons9C[7]));
        Assert.Equal((-1, true, normal), (w.Chosen90, w.Returns94, s.MoodOf(0)));
        s.Until(() => !w.Returns94);
        s.Frame();
        Assert.Equal(("11111001", "FE01C.FE01C-10", 1), (s.On(), s.Way, s.View.Plays1D4[1].State));
        Assert.All(TextNames.Take(5), n => Assert.Equal(0, s.Text(n).Field44C));
        Assert.True(s.Press(w.Buttons9C[7]));
        Assert.Equal(("00000000", true, "FE01C.FE01C-1", true), (s.On(), w.GoesFD, s.Way, s.View.Plays1D4[1].Backwards));
        Assert.Empty(s.Task.Said);
        s.Until(() => s.Task.Said.Count > 0);
        s.Frame();
        Assert.Equal(["back"], s.Task.Said);
        Assert.Equal([false, true, true, false, false], s.View.Marked1CC);
        Assert.Equal("", s.Way);
        Assert.Empty(s.Told);
    }, Three);

    [InstalledRetailFact(windowsOnly: true)]
    public void Continue_enters_the_game_goes_on_with_the_making_or_makes_a_new_one()
    {
        With(s =>
        {
            s.ComeIn();
            s.Choose(0);
            Assert.True(s.Key(0xD));
            Assert.Equal(["enter 0"], s.Task.Said);
            Assert.True(s.Task.TutorialCompleted);
            Assert.Equal(("11111111", false), (s.On(), s.Window.GoesFD));
            // The task tells something meanwhile: the window waits.
            s.Question.Open7C = true;
            s.Frame();
            Assert.Equal(("00000000", true, 7), (s.On(), s.Window.WaitsF9, s.Window.WayOut8C));
            Assert.False(s.Key(0xD));
            s.Question.Open7C = false;
            s.Frame();
            Assert.Equal(("11111111", false, 0), (s.On(), s.Window.WaitsF9, s.Window.WayOut8C));

            // One that has no galaxy yet: its looks and its ship go along.
            s.Task.Said.Clear();
            s.Choose(3);
            Assert.Equal("", s.Words("fe12_Server_Title"));
            Assert.True(s.Press(s.Window.Buttons9C[6]));
            Assert.Equal(["next 3"], s.Task.Said);
            Assert.Equal((2, 2, 43), (s.View.Looks88.ReadInt32(0x10), s.View.Looks88.ReadInt32(0x14), s.View.Ship244->Hull));
            Assert.Equal("Ddd", Of(s.View.Looks88.Bytes.AsSpan(0xD4)));
            Assert.Equal([false, true, true, false, false], s.View.Marked1CC);
        Assert.Equal("", s.Way);
            Assert.Empty(s.Told);
        }, Three);
        With(s =>
        {
            s.ComeIn();
            // A free place, from all of them.
            Assert.True(s.Press(s.Window.Buttons9C[4]));
            Assert.Equal((4, 7, true, 4), (s.Window.Chosen90, s.Window.WayOut8C, s.Window.GoesFD, s.Task.Slot1080));
            Assert.Empty(s.Task.Said);
            s.Until(() => s.Task.Said.Count > 0);
            Assert.Equal(["next 4"], s.Task.Said);
        }, Three);
        With(s =>
        {
            s.ComeIn();
            // And from one of them: back first.
            s.Choose(2);
            Assert.True(s.Press(s.Window.Buttons9C[1]));
            Assert.Equal((1, true, true, false), (s.Window.Chosen90, s.Window.Fresh98, s.Window.Returns94, s.Window.GoesFD));
            s.Until(() => s.Window.GoesFD);
            Assert.Equal(("FE01C.FE01C-1", true), (s.Way, s.View.Plays1D4[1].Backwards));
            s.Until(() => s.Task.Said.Count > 0);
            Assert.Equal(["next 1"], s.Task.Said);
            Assert.Empty(s.Told);
        }, Three);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_character_is_deleted_after_a_yes() => With(s =>
    {
        s.ComeIn();
        s.Choose(2);
        var w = s.Window;
        s.Sounds.Clear();
        int angry = s.MoodBy("/angry", 0), happy = s.MoodBy("/happy", 0);
        Assert.NotEqual(angry, happy);
        Assert.True(s.Press(w.Buttons9C[5]));
        Assert.Equal(angry, s.MoodOf(2));
        Assert.Equal(["YES_NO|Confirm deletion of the character?|320"], s.Question.Asked);
        Assert.Equal(["Avatar_Delete_Character 2"], s.Sounds);
        s.Frame();
        Assert.Equal(("00000000", true), (s.On(), w.AsksDelete97));
        s.Question.Answer = 2;
        s.Frame();
        Assert.Equal(("11111111", false, false, true), (s.On(), w.AsksDelete97, s.Question.Open7C, w.Close96));
        Assert.Equal(happy, s.MoodOf(2));
        Assert.Empty(s.Task.Said);

        s.Press(w.Buttons9C[5]);
        s.Frame();
        s.Question.Answer = 1;
        s.Frame(0);
        var person = w.PeopleBC[2]!;
        Assert.Equal((2, 3.2f, false, true), (w.DeletedF4, w.DeletesInEC, w.ThereE4[2], w.Returns94));
        Assert.Equal((false, 1), (person.IsBodyHidden(), person.F380));
        Assert.True(w.OnAction(1)); // taken, and nothing done
        Assert.Equal(2, w.Chosen90);
        for (int i = 0; i < 25; i++) s.Frame(100);
        Assert.False(person.IsBodyHidden());
        for (int i = 0; i < 2; i++) s.Frame(100);
        Assert.True(person.IsBodyHidden());
        Assert.Empty(s.Task.Said);
        s.Until(() => s.Task.Said.Count > 0);
        Assert.Equal(["delete 2"], s.Task.Said);
        Assert.Equal((-1, 30f), (w.DeletedF4, w.RestsF0));
        Assert.Equal("00000000", s.On());

        // The new list: the place is free; three seconds later the window can be used. Who was there stays as it is.
        var stays = w.PeopleBC[0];
        s.Task.Slots[2] = null;
        s.Task.Set(new One(4, "Eee"));
        s.Task.Answered1D = true;
        s.Frame(0);
        Assert.Equal((false, 3f), (s.Task.Answered1D, w.RestsF0));
        Assert.Equal(["Aaa", "New Character", "New Character", "Ddd", "Eee"], s.Names());
        Assert.Equal((null, null, true), (w.PeopleBC[2], w.GadgetsD0[2], w.PeopleBC[4] is not null));
        Assert.Null(person.PeekScene());
        Assert.Same(stays, w.PeopleBC[0]);
        Assert.Equal(8 + 3, w.Gadgets64.Count);
        Assert.True(w.Open7C);
        for (int i = 0; i < 29; i++) s.Frame(100);
        Assert.Equal("00000000", s.On());
        for (int i = 0; i < 2; i++) s.Frame(100);
        Assert.Equal((0f, "11111001"), (w.RestsF0, s.On()));
        Assert.Equal((-1, false), (w.Chosen90, w.GoesFD));
        s.Choose(4);
        Assert.Empty(s.Told);
    }, Three);

    [InstalledRetailFact(windowsOnly: true)]
    public void No_list_comes_after_a_deletion_and_the_window_can_be_used_again() => With(s =>
    {
        s.ComeIn();
        s.Choose(0);
        s.Press(s.Window.Buttons9C[5]);
        s.Question.Answer = 1;
        s.Until(() => s.Task.Said.Count > 0);
        for (int i = 0; i < 299; i++) s.Frame(100);
        Assert.True(s.Window.RestsF0 > 0f);
        Assert.Equal("00000000", s.On());
        for (int i = 0; i < 2; i++) s.Frame(100);
        Assert.Equal((0f, "11111001"), (s.Window.RestsF0, s.On()));
    }, Three);

    [InstalledRetailFact(windowsOnly: true)]
    public void Whether_to_leave() => With(s =>
    {
        s.ComeIn();
        Assert.True(s.Key(0x1B));
        Assert.Equal(["YES_NO|Are you sure you want to quit?|320"], s.Question.Asked);
        Assert.Equal("00000000", s.On());
        s.Frame();
        s.Question.Answer = 2;
        s.Frame();
        Assert.Equal(("11111001", false), (s.On(), s.Window.WaitsF9));
        s.Key(0x1B);
        s.Question.Answer = 1;
        s.Frame();
        Assert.Equal(["quit"], s.Task.Said);
    }, Three);

    [InstalledRetailFact(windowsOnly: true)]
    public void A_button_under_the_mouse_that_begins_to_flash_is_heard_once() => With(s =>
    {
        // A second window: the first one hears nothing any more.
        s.View.DropScreen();
        s.View.SetMode(2);
        s.ComeIn();
        s.Sounds.Clear();
        var gadget = s.Window.Buttons9C[0]!;
        gadget.StartFlash(false, null);
        Assert.Empty(s.Sounds);
        gadget.StopFlash();
        gadget.Flags2C |= 4;
        gadget.StartFlash(false, null);
        gadget.StopFlash();
        Assert.Equal(["Login_Mouse_Over_Buttons 2"], s.Sounds);
        var nobody = new EnbFlashingGadgetEvent();
        EnbSignalMap.Interface.Emit(0, null, ref nobody);
        Assert.Equal(["1135"], s.Told);
    }, Three);

    [InstalledRetailFact(windowsOnly: true)]
    public void The_one_under_the_mouse_shines() => With(s =>
    {
        s.ComeIn();
        var w = s.Window;
        var body = w.PeopleBC[2]!.F2BC!;
        // Where it is on the screen: looked for, as the installed room has it.
        Vector2? place = null;
        for (int y = 0; y < 84 && place is null; y += 2)
            for (int x = 0; x < 100 && place is null; x++)
                if (w.GadgetsD0[2]!.HitTest(x / 100f, y / 100f) && !w.GadgetsD0[3]!.HitTest(x / 100f, y / 100f)) place = new(x / 100f, y / 100f);
        Assert.NotNull(place);
        s.Sounds.Clear();
        void Point(float x, float y) => EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);
        Point(place.Value.X, place.Value.Y);
        s.Frame();
        s.Frame();
        Assert.Equal((2, 1), (w.Under100, s.Sounds.Count(x => x == "Avatar_Highlight 2")));
        Assert.True(Shines(body));
        Assert.False(Shines(w.PeopleBC[0]!.F2BC!));
        Point(0f, 0f);
        s.Frame();
        Assert.Equal((-1, false), (w.Under100, Shines(body)));
        // Not the chosen one, and nobody while the window waits.
        Point(place.Value.X, place.Value.Y);
        s.Frame();
        Assert.True(Shines(body));
        w.Chosen90 = 2;
        s.Frame();
        Assert.False(Shines(body));
        w.Chosen90 = -1;
        s.Question.Open7C = true;
        s.Frame();
        s.Frame();
        Assert.Equal((-1, false), (w.Under100, Shines(body)));
    }, Three);

    private static bool Shines(EnbRenderObjClass obj)
    {
        var info = obj.GetMaterialInfo();
        if (!info.IsNull)
        {
            bool any = false;
            for (int i = 0; i < info.VertexMaterials.Count; i++)
                if (info.VertexMaterials[i] is { } material && material.GetEmissive() != Vector3.Zero)
                {
                    Assert.Equal(material.GetDiffuse(), material.GetEmissive());
                    any = true;
                }
            info.ReleaseRef();
            return any;
        }
        bool shines = false;
        for (int i = 0; i < obj.GetNumSubObjects(); i++)
        {
            var part = obj.GetSubObject(i)!;
            shines |= Shines(part);
            part.ReleaseRef();
        }
        return shines;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void All_nine_classes_have_their_words_and_a_galaxy_tells_how_full_it_is()
    {
        string[] races = ["Terran", "Jenquai", "Progen"];
        string[] classes = ["Enforcer", "Tradesman", "Scout", "Defender", "Seeker", "Explorer", "Warrior", "Privateer", "Sentinel"];
        for (int race = 0; race < 3; race++)
        {
            int r = race;
            With(s =>
            {
                s.ComeIn();
                for (int i = 0; i < 3; i++)
                {
                    (string name, int load, int room, string words) = i switch
                    {
                        0 => ("Orion", 90, 100, "Galaxy: Orion (FULL)"),
                        1 => ("Orion", 0, 0, "Galaxy: Orion (0% full)"),
                        _ => ("Orion", 899, 1000, "Galaxy: Orion (100% full)"),
                    };
                    s.Task.Galaxy(name, 7, load, room);
                    s.Choose(i);
                    Assert.Equal(("Race: " + races[r], "Class: " + classes[r * 3 + i], words), (s.Words("fe12_Race_Title"), s.Words("fe12_Prof_Title"), s.Words("fe12_Server_Title")));
                }
                Assert.DoesNotContain("Location", s.Words("WRAP_fe12_Location_Title"));
                Assert.Empty(s.Told);
            }, new One(0, "Aaa", r, 0), new One(1, "Bbb", r, 1), new One(2, "Ccc", r, 2, Place: ""));
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_windows_leave_nothing_behind_and_a_quiet_frame_makes_nothing() => With(s =>
    {
        s.ComeIn();
        s.Choose(2);
        for (int i = 0; i < 100; i++) s.Frame();
        EnbTextureLoader.FlushPendingLoadTasks(); // a texture that comes later is made in the frame it comes
        // Each frame in which nobody begins or ends a movement: the avatar makes the names of its animations then (EnbCharacterViewTests).
        EnbClientAvatarObject[] people = [.. s.Window.PeopleBC.Where(p => p is not null).Select(p => p!)];
        var played = new (EnbHAnimClass?, byte)[people.Length * 2];
        int quiet = 0;
        for (int i = 0; i < 400; i++)
        {
            s.Rig.Pass(16);
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            s.View.UpdateView();
            bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            s.View.Render(true);
            bool same = true;
            for (int k = 0; k < played.Length; k++)
            {
                var now = (people[k / 2].FC0[k & 1], people[k / 2].FC8[k & 1]);
                if (now != played[k]) same = false;
                played[k] = now;
            }
            if (!same) continue;
            quiet++;
            Assert.True(bytes == 0, i + ": " + bytes);
        }
        Assert.True(quiet > 200, quiet + "");

        (int, int, int, int, int, uint, int, int) before = default;
        (int, int, int, int, int, uint, int, int) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbBridgeMeshPoolNode.TotalCount,
            EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count, s.View.Dispatcher04.Count);
        for (int i = 0; i < 100; i++)
        {
            var person = s.Window.PeopleBC[0]!;
            person.AddRef();
            var button = s.Window.Buttons9C[0]!.Object30!;
            button.AddRef();
            s.View.DropScreen();
            Assert.Equal((1, 1, null), (person.RefCount, button.RefCount, person.PeekScene()));
            person.ReleaseRef();
            button.ReleaseRef();
            Assert.Null(s.View.Models1B8[0]);
            Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_fe12a.ini"));
            Assert.Equal((0, 0), (s.View.Dispatcher04.Count, EnbAttachedTexts.Instance!.Count));
            if (i == 9) before = Now();
            if (i > 9) Assert.Equal(before, Now());
            s.View.SetMode(2);
            s.View.UpdateView();
            if ((i & 1) == 0)
            {
                s.Task.Answered1D = true; // a new list too
                s.Window.ThereE4[3] = false;
                s.View.UpdateView();
            }
        }
        Assert.Empty(s.Told);
    }, Three);

    [InstalledRetailFact(windowsOnly: true)]
    public void Each_of_the_five_moves() => With(s =>
    {
        s.ComeIn();
        var heads = Enumerable.Range(0, 5).Select(_ => new HashSet<Vector3>()).ToArray();
        for (int i = 0; i < 100; i++)
        {
            s.Frame();
            for (int k = 0; k < 5; k++)
            {
                var at = s.Window.PeopleBC[k]!.F2BC!.GetBoneTransform("K_HEAD");
                heads[k].Add(new Vector3(at.M14, at.M24, at.M34));
            }
        }
        Assert.All(heads, h => Assert.True(h.Count > 10, h.Count + " places"));
    }, new One(0, "Aaa"), new One(1, "Bbb", 0, 1), new One(2, "Ccc", 1, 1), new One(3, "Ddd", 2, 2), new One(4, "Eee", 2, 0));

    [InstalledRetailFact(windowsOnly: true)]
    public void Without_a_way_of_the_camera_nothing_hangs() => With(s =>
    {
        s.View.StopPlay(1);
        s.Frame();
        Assert.False(s.Window.ComesFC);
        s.View.StopPlay(1);
        s.Window.GoesFD = true;
        s.Window.WayOut8C = 8;
        s.Frame();
        s.Frame();
        Assert.Equal(["back"], s.Task.Said);
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_rest_that_is_over_does_not_end_a_question_and_a_deleted_one_goes_before_the_window() => With(s =>
    {
        s.ComeIn();
        var w = s.Window;
        s.Question.Open7C = true;
        s.Frame();
        w.RestsF0 = 0.1f;
        s.Frame(200);
        Assert.Equal((0f, true, "00000000"), (w.RestsF0, w.WaitsF9, s.On()));
        s.Question.Open7C = false;
        s.Frame();
        Assert.Equal("11111001", s.On());
        foreach (string name in TextNames) s.Text(name).Byte4C5 = 1;

        // Out, while one is still to be deleted.
        Assert.True(s.Press(w.Buttons9C[7]));
        foreach (int i in (int[])[0, 1, 2, 3, 4, 7]) Assert.Equal(0, s.Text(TextNames[i]).Byte4C5);
        w.DeletedF4 = 2;
        s.Until(() => s.Task.Said.Count > 0);
        Assert.Equal(["delete 2", "back"], s.Task.Said);
        Assert.Equal(-1, w.DeletedF4);
    }, Three);

    [InstalledRetailFact(windowsOnly: true)]
    public void The_way_out_goes_before_the_next_one_and_the_deleted_one_has_a_word() => With(s =>
    {
        s.ComeIn();
        var w = s.Window;
        s.Choose(0);
        // The first galaxy has the number 0, and who lives there enters the game.
        Assert.True(s.Key(0xD));
        Assert.Equal(["enter 0"], s.Task.Said);
        s.Question.Open7C = true;
        s.Frame();
        s.Question.Open7C = false;
        s.Frame();

        s.Press(w.Buttons9C[5]);
        s.Frame();
        var person = w.PeopleBC[0]!;
        person.F214 = 0;
        s.Question.Answer = 1;
        s.Frame(0);
        Assert.Equal((0, 1), (w.DeletedF4, person.F214));
        (w.DeletedF4, w.DeletesInEC) = (-1, 0f);
        w.ThereE4[0] = true;
        w.WayOut8C = EnbAvatarInterface.ActionCancel;
        s.Until(() => !w.Returns94);
        Assert.Equal((true, false), (w.GoesFD, w.Goes95));
    }, new One(0, "Aaa", Galaxy: 0), new One(2, "Bbb"));

    [InstalledRetailFact(windowsOnly: true)]
    public void In_the_lowest_part_of_the_screen_nobody_shines() => With(s =>
    {
        s.ComeIn();
        var w = s.Window;
        Vector2? place = null;
        for (int y = 94; y > 85 && place is null; y--)
            for (int x = 0; x < 100 && place is null; x++)
                if (w.GadgetsD0.Any(g => g?.HitTest(x / 100f, y / 100f) == true)) place = new(x / 100f, y / 100f);
        Assert.NotNull(place);
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(place.Value.X, place.Value.Y);
        s.Sounds.Clear();
        s.Frame();
        s.Frame();
        Assert.Equal(-1, w.Under100);
        Assert.Empty(s.Sounds);
    }, Three);
}
