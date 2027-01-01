using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using static EnbNext.Net7.Tests.EnbSymbolChatTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The group (ui_group.cpp) with its installed models and texts. That the client makes it, and what comes from the server, is in <see cref="EnbSClientSequenceTests.TheGroupStandsInTheMainView"/>.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGroupWindowTests : IDisposable
{
    // What the world of the persons sets is put back.
    private readonly EnbChatPanelTests _before = new();
    public void Dispose()
    {
        EnbPlayerRelationship.Forget();
        _before.Dispose();
    }

    private int _heard;
    private static void Heard(object target, ref EnbClientGroupEvent e, nuint key, object? sender) => ((EnbGroupWindowTests)target)._heard++;

    /// <summary>As the server's last packet has it: the state is 2 until <see cref="EndPacket"/>.</summary>
    internal static void SetGroup(EnbSClient client, bool leads, int place, string formation, params (string Name, uint Id, int Place)[] members)
    {
        var group = &((EnbLocalPlayerAuxData*)client.LocalPlayer.Player)->GroupInfo;
        group->Object.Property.State = 2;
        group->IsGroupLeader.Value = leads ? (byte)1 : (byte)0;
        group->Formation.Value = (EnbGroupFormation)(place >= 0 && formation.Length != 0 ? 1 : 0);
        SetText(&group->FormationName, formation);
        group->Position.Value = place;
        for (int i = 0; i < 5; i++)
        {
            var member = (EnbGroupMemberAuxData*)group->Members.Begin[i];
            var (name, id, at) = i < members.Length ? members[i] : ("", 0u, -1);
            SetText(&member->Name, name);
            member->GameID.Value = (int)id;
            member->Position.Value = at;
            member->Formation.Value = (EnbGroupFormation)(at >= 0 ? 1 : 0);
        }
    }

    // The text is a block of the C runtime, which the tree frees.
    private static void SetText(EnbAuxDataString* to, string text)
    {
        EnbRuntimeHeap.Free(to->Value);
        fixed (byte* bytes = Encoding.ASCII.GetBytes(text + "\0")) to->Value = EnbRuntimeHeap.StrDup(bytes);
    }

    internal static void EndPacket(EnbSClient client) => ((EnbLocalPlayerAuxData*)client.LocalPlayer.Player)->GroupInfo.Object.Property.State = 1;

    private static EnbGroupWindow Make(Stage s, bool withoutButtons = false)
    {
        EnbPlayerRelationship.Forget();
        EnbPlayerRelationship.LoadGutterColours(s.Rig.Files, "gutter_color.ini"); // as the client has them from its start; who is made the target is asked for them
        var window = new EnbGroupWindow(s.Client) { WithoutButtonsF1 = withoutButtons };
        window.Load();
        window.SetView(s.View, false);
        window.Open();
        return window;
    }

    private static void Free(EnbGroupWindow window)
    {
        window.SetView(null, false);
        window.Release();
        Assert.Equal(0, window.Count3C);
    }

    private static void Step(Stage s, EnbGroupWindow window, uint milliseconds = 16)
    {
        s.Rig.Pass(milliseconds);
        EnbSymbolChatTests.Step(window);
    }

    private static void Take(Stage s, EnbGroupWindow window)
    {
        Step(s, window);
        EndPacket(s.Client);
    }

    private static string Name(EnbGroupWindow window, int row)
    {
        var text = EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes($"NAME0{row}_TSI03A\0"), window.Mesh84.Model1C);
        return text.IsHidden() ? "-" : Rig.TextOf(text);
    }

    private static string Names(EnbGroupWindow window) => string.Join(" ", Enumerable.Range(0, 5).Select(i => Name(window, i)));

    /// <summary>The nine buttons: '+' can be pressed, 'o' cannot, '-' is hidden.</summary>
    private static string Buttons(EnbGroupWindow window)
        => string.Concat(Enumerable.Range(1, 9).Select(id => window.Button(id).IsEnabled() ? '+' : window.Button(id).Object30 is { } robj && !robj.IsHidden() ? 'o' : '-'));

    private static bool FindEmissive(EnbRenderObjClass robj, ref System.Numerics.Vector3 colour)
    {
        var info = robj is EnbMeshClass mesh ? mesh.GetMaterialInfo() : default;
        if (!info.IsNull)
        {
            colour = info.VertexMaterials[0]!.GetEmissive();
            info.ReleaseRef();
            return true;
        }
        for (int i = 0; i < robj.GetNumSubObjects(); i++)
        {
            var part = robj.GetSubObject(i)!;
            bool found = FindEmissive(part, ref colour);
            part.ReleaseRef();
            if (found) return true;
        }
        return false;
    }

    private static bool Flashes(EnbGadget? gadget) => gadget!.Flash20.Present;

    [InstalledRetailFact(windowsOnly: true)]
    public void They_come_and_go() => EnbCharacterViewTests.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var window = Make(s);
        Assert.Empty(rig.Said); // every part, bone, text, tooltip and key is in tsi03a, fa_tsi03a.ini and the texts
        Assert.Equal((true, "---------", 1), (window.Open7C, Buttons(window), window.Keys4C.Count));
        Assert.All(Enumerable.Range(0, window.SignsAC!.Count), i => Assert.NotNull(window.SignsAC.GetGadget(i)));
        s.Sounds.Clear();
        Step(s, window);
        Assert.Empty(s.Sounds);
        Assert.Equal((0, ""), (window.Count, Names(window).Trim())); // nobody has been in it: the texts of the model, which are empty

        var dax = s.Add(20, 1);
        EnbSignalMap.Game.Connect<EnbClientGroupEvent>(dax.Address, this, Heard);
        var person = s.Person(21, "Annabel");
        int held = person.RefCount;
        s.Client.LooksForGroup13C0 = false;
        SetGroup(s.Client, false, -1, "", ("Dax", 20, -1), ("Ann", 21, -1));
        Step(s, window);
        Assert.Equal((2, "Dax Annabel - - -", "Group_Increase SR_ziprollover02.wav"), (window.Count, Names(window), string.Join(" ", s.Sounds)));
        Assert.Empty(rig.Said); // his frame with its parts and texts too
        Assert.Empty(MissingTooltips(s.View));
        Assert.Equal(((true, dax), (false, null)), ((window.Member(0).IsThere1C, window.Member(0).Gauges2C!.Target04), (window.Member(1).IsThere1C, window.Member(1).Gauges2C!.Target04)));
        Assert.Equal("+++------", Buttons(window));
        Assert.False(s.Client.LooksForGroup13C0);
        Assert.Equal(held, person.RefCount);
        Assert.True(_heard > 0); // his data of the radar and the maps
        EnbSignalMap.Game.Disconnect<EnbClientGroupEvent>(dax.Address, this, Heard);
        for (int row = 0; row < 2; row++)
        {
            var member = window.Member(row);
            Assert.Equal((true, true, true, true, false), (member.Info40!.IsEnabled(), member.Menu44!.IsEnabled(), member.Assist48!.IsEnabled(), member.Help4C!.IsEnabled(), member.Boot50!.IsEnabled()));
            Assert.True(member.Boot50.Object30!.IsHidden());
            Assert.True(member.Gauges2C!.Energy1C.Present60 || member.Gauges2C.Shield20.Present60 && member.Gauges2C.Hull24.Present60);
        }
        // The bars of one who is there lie before his frame, of one who is not behind it; his name one level before it.
        int Level(int row, string part)
        {
            var found = window.Member(row).Frame34!.GetSubObjectByName(part)!;
            int level = found.GetStaticSortLevel();
            found.ReleaseRef();
            return level;
        }
        int main = Level(0, "main");
        Assert.Equal((main - 2, main - 2, main - 1, main - 1), (Level(0, "hull_bar0"), Level(0, "shield_bar0"), Level(0, "hull_bar1"), Level(0, "shield_bar1")));
        main = Level(1, "main");
        Assert.Equal((main + 2, main + 2, main + 1, main + 1), (Level(1, "hull_bar0"), Level(1, "shield_bar0"), Level(1, "hull_bar1"), Level(1, "shield_bar1")));
        Assert.Equal(main - 1, EnbAttachedTexts.Instance!.Get("NAME01_TSI03A\0"u8, window.Mesh84.Model1C).GetStaticSortLevel());

        // The same packet's state in a second frame makes it up once more; then nothing, until an object comes or goes.
        var frame = window.Member(0).Frame34;
        EndPacket(s.Client);
        s.Sounds.Clear();
        for (int i = 0; i < 5; i++) Step(s, window);
        Assert.Same(frame, window.Member(0).Frame34);
        Assert.Empty(s.Sounds);
        var ann = s.Add(21, 1);
        Step(s, window);
        Assert.Equal((true, ann, "SR_ziprollover02.wav"), (window.Member(1).IsThere1C, window.Member(1).Gauges2C!.Target04, string.Join(" ", s.Sounds)));
        Assert.NotSame(frame, window.Member(0).Frame34);
        s.Sounds.Clear();
        s.Client.RemoveGameObject(ann.ObjectId);
        Step(s, window);
        Assert.Equal((false, null, 1), (window.Member(1).IsThere1C, window.Member(1).Gauges2C!.Target04, s.Sounds.Count));
        Step(s, window);
        Assert.Single(s.Sounds);

        // Five is the most.
        s.Sounds.Clear();
        SetGroup(s.Client, true, -1, "", ("Dax", 20, -1), ("Ann", 31, -1), ("Bob", 22, -1), ("Cid", 23, -1), ("Eva", 24, -1));
        Take(s, window);
        Assert.Equal((5, "Dax Ann Bob Cid Eva", "Group_Max SR_ziprollover02.wav", 31u), (window.Count, Names(window), string.Join(" ", s.Sounds), window.Member(1).Id14));
        Assert.All(Enumerable.Range(0, 5), i => Assert.Equal((true, false), (window.Member(i).Boot50!.IsEnabled(), window.Member(i).Boot50!.Object30!.IsHidden()))); // the leader can

        // Two go, in the middle and at the end; the others keep their order, whatever that of the packet.
        s.Sounds.Clear();
        SetGroup(s.Client, false, -1, "", ("Dax", 20, -1), ("Cid", 23, -1), ("Ann", 31, -1));
        Take(s, window);
        Assert.Equal((3, "Dax Ann Cid - -", "Group_Decrease SR_ziprollover02.wav"), (window.Count, Names(window), string.Join(" ", s.Sounds)));
        Assert.True(window.Open7C);
        s.Sounds.Clear();
        SetGroup(s.Client, false, -1, "");
        s.Client.LooksForGroup13C0 = true;
        window.SignsAC.Open();
        Take(s, window);
        Assert.Equal((0, "- - - - -", "Group_Empty SR_ziprollover02.wav", "---------"), (window.Count, Names(window), string.Join(" ", s.Sounds.Where(static x => x != "fontclick.wav")), Buttons(window)));
        Assert.Equal((false, false), (s.Client.LooksForGroup13C0, window.SignsAC.Open7C));
        Assert.Empty(rig.Said);

        // The view of the station gives it the group that is there, changed or not.
        SetGroup(s.Client, false, -1, "", ("Dax", 20, -1));
        EndPacket(s.Client);
        Step(s, window);
        Assert.Equal(0, window.Count);
        window.Refill(true);
        Assert.Equal(1, window.Count);
        Free(window);

        // Without the buttons: only that to leave it.
        window = Make(s, true);
        Assert.Equal(0, window.Keys4C.Count);
        int gadgets = window.Gadgets64.Count;
        window.Refill(true);
        Assert.True(window.Gadgets64.Count > gadgets);
        Assert.Equal("oo+------", Buttons(window));
        var only = window.Member(0);
        Assert.Equal((false, false, false, false), (only.Info40!.IsEnabled(), only.Menu44!.IsEnabled(), only.Assist48!.IsEnabled(), only.Help4C!.IsEnabled()));
        window.OnAction(EnbGroupWindow.FormationId);
        window.StartLooking();
        window.OfferPlayer(20);
        Assert.Equal((false, 0f, 0f), (window.OpenF0, window.CallsEC, only.Offers20));
        SetGroup(s.Client, false, -1, "");
        window.Refill(true);
        Assert.Equal((0, gadgets), (window.Count, window.Gadgets64.Count)); // and all that was his
        SetGroup(s.Client, false, -1, "", ("Dax", 20, -1));
        EndPacket(s.Client);
        Free(window);
        Assert.Empty(rig.Said);

        // No tree of the player.
        var tree = s.Client.LocalPlayer.Player;
        s.Client.LocalPlayer.Player = null;
        window = Make(s);
        Assert.True(window.PictureE8!.Model04!.IsHidden());
        Step(s, window);
        Assert.Equal(["1266"], rig.Said);
        rig.Said.Clear();
        s.Client.LocalPlayer.Player = tree;
        Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_the_player_does_with_them() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var window = Make(s);
        s.Add(9, 0); // the player's own ship: whether another one may be attacked is asked of both
        var dax = s.Add(20, 1);
        s.Client.Targeting12A4 = new EnbTargeting(s.Client);
        SetGroup(s.Client, true, -1, "", ("Dax", 20, -1), ("Ann", 21, -1));
        Take(s, window);
        s.Client.Asked.Clear();
        s.Sounds.Clear();

        // The mouse on the middle of his frame: the left button makes him the target, the right one opens the signs.
        void Press(EnbUiButtonGadget button, ushort key, uint down)
        {
            button.Object30!.ValidateTransform();
            var middle = button.Object30.GetBoundingBox().Center;
            float x = (middle.X + 320f) / 640f, y = (240f - middle.Y) / 480f;
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);
            var e = new EnbInputEvent { Key = key };
            Assert.True(button.HitTest(x, y));
            Assert.True(button.HandleInput(ref e, x, y, down));
            Assert.True(s.View.Dispatcher04.Dispatch(in e));
        }
        Assert.True(window.OnAction(EnbGroupWindow.InfoId));
        Assert.Equal((EnbTargetKinds.Group, true, "fontclick.wav"), (s.Client.Targeting12A4.Filter08, s.Client.Targeting12A4.IsPending10, string.Join(" ", s.Sounds)));
        Press(window.Member(0).Menu44!, 2, 0x10);
        Assert.True(window.SignsAC!.Open7C);
        EnbGadget.EventFlags = 0;
        Assert.True(window.OnAction(EnbGroupWindow.InfoId + 1));
        Assert.False(window.SignsAC.Open7C);

        // The small buttons on it. The right button only closes the signs.
        s.Client.Asked.Clear();
        s.Sounds.Clear();
        Assert.True(window.OnAction(EnbGroupWindow.HelpHimId + 1) && window.OnAction(EnbGroupWindow.BootId) && window.OnAction(EnbGroupWindow.BootId + 1) && window.OnAction(EnbGroupWindow.AssistId + 1));
        Assert.Equal(["group 21 12", "action 15 20 0", "action 15 Ann 0", "target of 21"], s.Client.Asked);
        Assert.Equal(4, s.Sounds.Count);
        window.SignsAC.Open();
        s.Client.Asked.Clear();
        s.Sounds.Clear();
        EnbGadget.EventFlags = 0x10;
        foreach (int id in new[] { EnbGroupWindow.HelpHimId, EnbGroupWindow.BootId, EnbGroupWindow.AssistId })
        {
            window.SignsAC.Open();
            s.Sounds.Clear();
            Assert.True(window.OnAction(id));
            Assert.Equal((false, 0), (window.SignsAC.Open7C, s.Sounds.Count));
        }
        for (int id = 1; id <= 9; id++) Assert.True(window.OnAction(id));
        Assert.True(window.OnAction(EnbGroupWindow.KeyId));
        Assert.Empty(s.Client.Asked);
        Assert.False(window.OpenF0 || window.View48!.Object34 is EnbQuestionWindow { Open7C: true });
        EnbGadget.EventFlags = 0;

        // A row nobody has, and numbers that are none.
        foreach (int first in new[] { EnbGroupWindow.InfoId, EnbGroupWindow.SignId, EnbGroupWindow.HelpHimId, EnbGroupWindow.BootId, EnbGroupWindow.AssistId }) Assert.True(window.OnAction(first + 4));
        foreach (int id in new[] { 0, 10, 0x10, 0x16, 0x1C, 0x22, 0x28, 0x2E, 0x30 }) Assert.False(window.OnAction(id));
        Assert.Empty(s.Client.Asked);

        // Help for all; out of the group, or the end of it, after a question.
        window.OnAction(EnbGroupWindow.HelpId);
        Assert.Equal(["group -1 12"], s.Client.Asked);
        var question = Assert.IsType<EnbQuestionWindow>(window.View48!.Object34);
        foreach (var (leads, answer, sent) in new[] { (true, 1, "action 13 9 0"), (false, 1, "action 14 9 0"), (false, 2, null) })
        {
            ((EnbLocalPlayerAuxData*)s.Client.LocalPlayer.Player)->GroupInfo.IsGroupLeader.Value = leads ? (byte)1 : (byte)0;
            s.Client.Asked.Clear();
            window.OnAction(EnbGroupWindow.LeaveId);
            Assert.Equal((true, "GROUP_LEAVE"), (question.Open7C, Encoding.ASCII.GetString(question.Name18C)));
            Step(s, window);
            Assert.True(question.Open7C);
            Assert.Empty(s.Client.Asked);
            question.OnAction(answer);
            Step(s, window);
            Assert.False(question.Open7C);
            Assert.Equal(sent is null ? [] : [sent], s.Client.Asked);
        }
        foreach (var (answer, sent) in new[] { (1, "action 11 9 0"), (2, "action 12 9 0") })
        {
            s.Client.Asked.Clear();
            question.Ask("GROUP_INVITE\0"u8, false, default, 0, false, false);
            question.OnAction(answer);
            Step(s, window);
            Assert.Equal((false, sent), (question.Open7C, string.Join(" ", s.Client.Asked)));
        }

        s.Client.Targeting12A4 = null;
        Assert.Empty(rig.Said);
        Assert.False(window.OnAction(EnbGroupWindow.InfoId));
        Assert.Equal(["751"], rig.Said);
        rig.Said.Clear();
        Free(window);
        Assert.NotNull(dax);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_formation() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var window = Make(s);
        (string, uint, int)[] Two(int first, int second) => [("Dax", 20, first), ("Ann", 21, second)];
        string Ships() => string.Concat(Enumerable.Range(0, 6).Select(i => window.PictureE8!.Ship(i)?.GetName() is { } name ? name.EndsWith("Lrg", StringComparison.OrdinalIgnoreCase) ? 'L' : 's' : '.'));

        // What can be pressed: the leader without and with one; another one without, with one that is there, and in it.
        foreach (var (leads, place, name, open, sent) in new[]
        {
            (true, -1, "", "+++ooo+++", "group 0 4,group 0 6,group 0 5"),
            (true, 0, "Pipe", "+++oo++++", "group 0 9,group 0 4,group 0 6,group 0 5"),
            (false, -1, "", "+++oooooo", "group 0 7,group 0 8"),
            (false, -1, "Block", "++++ooooo", "group 0 7,group 0 8"),
            (false, 2, "Block", "+++o+oooo", "group 0 7,group 0 8"),
        })
        {
            SetGroup(s.Client, leads, place, name, Two(-1, -1));
            Take(s, window);
            Assert.Equal("+++------", Buttons(window));
            s.Sounds.Clear();
            Assert.True(window.OnAction(EnbGroupWindow.FormationId));
            Assert.Equal((leads, place, name, open, "fontclick.wav"), (leads, place, name, Buttons(window), string.Join(" ", s.Sounds)));
            Assert.True(window.OnAction(EnbGroupWindow.FormationId));
            Assert.Equal((false, "+++------"), (window.OpenF0, Buttons(window)));
            s.Client.Asked.Clear();
            for (int id = 4; id <= 9; id++)
            {
                if (leads && place < 0 && id == 6) continue; // none to end
                window.OnAction(EnbGroupWindow.FormationId);
                window.OnAction(id);
                Assert.Equal(leads == id > 5, !window.OpenF0); // whoever may not is not heard
                if (window.OpenF0) window.OnAction(EnbGroupWindow.FormationId);
            }
            Assert.Equal(sent, string.Join(",", s.Client.Asked));

            // The key "Formation" of one who does not lead: in, or out.
            s.Client.Asked.Clear();
            window.OnAction(EnbGroupWindow.KeyId);
            Assert.Equal(leads || place < 0 && name.Length == 0 ? "" : place < 0 ? "group 0 7" : "group 0 8", string.Join(",", s.Client.Asked));
        }

        // The picture: a ship on the place of each, the player's own the large one; the leader's place is orange.
        SetGroup(s.Client, false, 1, "Slot Back", Two(0, 3));
        Take(s, window);
        Assert.Equal(("sL.s..", 0, 3), (Ships(), window.Member(0).Place18, window.Member(1).Place18));
        Assert.True(s.Client.LooksForGroup13C0); // the leader flies in one
        foreach (var (name, model) in new[] { ("slot back", "tsi03a_form1"), ("BLOCK", "tsi03a_form2"), ("Pipe", "tsi03a_form3"), ("Cloud", "tsi03a_form0") })
        {
            SetGroup(s.Client, false, 1, name, Two(0, 3));
            Take(s, window);
            Assert.Equal(model, window.PictureE8!.Model04!.GetName(), ignoreCase: true);
            Assert.Same(window.PictureE8.Model04, window.Button(EnbGroupWindow.FormationId).Object30);
            Assert.Equal(window.Mesh84.Model1C, window.PictureE8.Model04.GetContainer());
            Assert.Equal(name == "Cloud" ? "......" : "sL.s..", Ships());
        }
        SetGroup(s.Client, false, -1, "Block", Two(-1, -1)); // it has a name, and nobody flies it
        Take(s, window);
        Assert.Equal("tsi03a_form0", window.PictureE8!.Model04!.GetName(), ignoreCase: true);
        SetGroup(s.Client, false, 1, "Pipe", Two(0, 7)); // one place too many
        Take(s, window);
        Assert.Equal("sL....", Ships());

        // Who is made the target flashes for two seconds.
        SetGroup(s.Client, false, 1, "Pipe", Two(0, 3));
        Take(s, window);
        s.Client.Targeting12A4 = new EnbTargeting(s.Client);
        var picture = window.PictureE8!;
        System.Numerics.Vector3 Colour(int place)
        {
            System.Numerics.Vector3 colour = default;
            Assert.True(FindEmissive(picture.Ship(place)!, ref colour));
            return colour;
        }
        System.Numerics.Vector3 orange = new(1f, 0.6f, 0f), white = System.Numerics.Vector3.One;
        Assert.Equal((orange, white, white), (Colour(0), Colour(1), Colour(3)));
        window.OnAction(EnbGroupWindow.InfoId);
        Assert.Equal(0, picture.Flashing2C);
        Step(s, window, 250);
        Assert.InRange((new System.Numerics.Vector3(0.75f, 0f, 0f) - Colour(0)).Length(), 0f, 0.00001f);
        window.OnAction(EnbGroupWindow.InfoId + 1);
        Assert.Equal((3, orange), (picture.Flashing2C, Colour(0)));
        Step(s, window, 1500);
        Assert.InRange((new System.Numerics.Vector3(0.5f, 0f, 0f) - Colour(3)).Length(), 0f, 0.00001f);
        Step(s, window, 501);
        Assert.Equal((-1, white), (picture.Flashing2C, Colour(3)));
        picture.Flash(4); // nobody flies there
        Assert.Equal(-1, picture.Flashing2C);

        // A call: the button flashes for 15 seconds, or until it is pressed or the call ends.
        var button = window.Button(EnbGroupWindow.FormationId);
        window.OnAction(EnbGroupWindow.FormationId);
        window.StartLooking();
        Assert.Equal((15f, true, 0x800u, false), (window.CallsEC, Flashes(button), button.Flags2C & 0x800, window.OpenF0));
        Step(s, window, 14990);
        Assert.True(Flashes(button) && window.CallsEC > 0f);
        Step(s, window, 20);
        Assert.Equal((0f, false, 0u), (window.CallsEC, Flashes(button), button.Flags2C & 0x800));
        window.StartLooking();
        window.OnAction(EnbGroupWindow.FormationId);
        Assert.Equal((0f, false, true), (window.CallsEC, Flashes(button), window.OpenF0));
        window.StartLooking();
        window.StopLooking();
        Assert.Equal((0f, false, false), (window.CallsEC, Flashes(button), window.OpenF0));

        // Help for one.
        window.OfferPlayer(99);
        window.OfferPlayer(21);
        var assist = window.Member(1).Assist48;
        Assert.Equal((false, true, 15f), (Flashes(window.Member(0).Assist48), Flashes(assist), window.Member(1).Offers20));
        Step(s, window, 14990);
        Assert.True(Flashes(assist));
        Step(s, window, 20);
        Assert.Equal((0f, false, 0u), (window.Member(1).Offers20, Flashes(assist), assist!.Flags2C & 0x800));
        window.OfferPlayer(21);
        window.OnAction(EnbGroupWindow.AssistId + 1);
        Assert.Equal((0f, false), (window.Member(1).Offers20, Flashes(assist)));
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Their_signs() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var window = Make(s);
        SetGroup(s.Client, false, -1, "", ("Dax", 20, -1), ("Ann", 21, -1));
        Take(s, window);
        var signs = window.SignsAC!;

        // The player sends one, with the name of the owner of his ship.
        signs.Open();
        signs.OnAction(1);
        s.Client.Asked.Clear();
        Step(s, window);
        Assert.Equal((false, "1388"), (signs.Open7C, string.Join(" ", rig.Said))); // no ship
        rig.Said.Clear();
        var own = s.Add(9, 1);
        signs.Open();
        signs.OnAction(1);
        Step(s, window);
        Assert.Equal("1391", string.Join(" ", rig.Said)); // no name
        rig.Said.Clear();
        var owner = own.FindAuxDataText("Owner"u8);
        Assert.True(owner == null);
        EnbAuxDataName key = default;
        fixed (byte* text = "Owner\0"u8) key.Construct(text);
        owner = EnbAuxDataTrees.FindString(own.AuxDataTree, &key);
        SetText(owner, "Captain Una");
        owner->Property.State = 1;
        int last = signs.Count;
        Span<byte> asset = stackalloc byte[0x20];
        foreach (int sign in new[] { 1, last })
        {
            signs.Open();
            Step(s, window);
            Assert.True(signs.Open7C);
            signs.OnAction(sign);
            bool context = false;
            signs.TakeChosen(asset, ref context);
            signs.OnAction(sign);
            s.Client.Asked.Clear();
            Step(s, window);
            Assert.False(signs.Open7C);
            Assert.Equal([$"line <S>{(context ? 1 : 0)}Una`{Encoding.ASCII.GetString(asset[..asset.IndexOf((byte)0)])} 1"], s.Client.Asked);
        }
        SetText(owner, "Una");
        signs.Open();
        signs.OnAction(1);
        s.Client.Asked.Clear();
        Step(s, window);
        Assert.StartsWith("line <S>0Una`", Assert.Single(s.Client.Asked));

        // One of them sends one: five seconds on his frame, with a button when it is about his target.
        var member = window.Member(1);
        void Show(string sign, string name, int about)
        {
            fixed (byte* text = Encoding.ASCII.GetBytes(sign + "\0"), who = Encoding.ASCII.GetBytes(name + "\0")) window.ShowSign(text, who, about);
        }
        s.Sounds.Clear();
        Show("G_TARGET", "Nobody", 1);
        Show("G_TARGET", "Ann", -1);
        window.ShowSign(null, null, 0);
        Assert.Empty(s.Sounds);
        Show("G_TARGET", "Ann", 1);
        Assert.Equal(("symbol_chat_1.wav", true, true, 5f), (string.Join(" ", s.Sounds), window.Open7C, member.AboutTarget1D, member.SignLeft24));
        Assert.Same(member.Shown30, member.SignObject38!.GetContainer());
        s.Client.Asked.Clear();
        var button = member.SignButton3C!;
        button.Object30!.ValidateTransform();
        var middle = button.Object30.GetBoundingBox().Center;
        Assert.Same(button, FirstUnder(s.View, (middle.X + 320f) / 640f, (240f - middle.Y) / 480f)); // it lies before his frame
        Assert.True(window.OnAction(EnbGroupWindow.SignId + 1));
        Assert.Equal(["target of 21"], s.Client.Asked);

        // It stays when the window is made up anew, for the time that is left.
        Step(s, window, 2000);
        float left = member.SignLeft24;
        Assert.InRange(left, 2.9f, 3.1f);
        window.Refill(true);
        Assert.Equal((left, true, true), (member.SignLeft24, member.SignObject38 is not null, member.SignButton3C is not null));
        Assert.Same(member.Shown30, member.SignObject38!.GetContainer());
        Step(s, window, 2900);
        Assert.NotNull(member.SignObject38);
        Step(s, window, 200);
        Assert.Equal((true, true, 0f, false, true), (member.SignObject38 is null, member.SignButton3C is null, member.SignLeft24, member.AboutTarget1D, window.Open7C));

        // Another one in its place, not about a target: no button.
        Show("G_TARGET", "Ann", 1);
        Assert.True(signs.Count > 0);
        Show("g_target", "Ann", 0);
        Assert.Equal((false, true), (member.SignButton3C is not null, member.SignObject38 is not null));
        s.Client.Asked.Clear();
        window.OnAction(EnbGroupWindow.SignId + 1); // not that name to the letter
        Assert.Empty(s.Client.Asked);
        Assert.Empty(rig.Said);
        Show("no_such_sign", "Ann", 1);
        Assert.StartsWith("563", Assert.Single(rig.Said, static line => line.StartsWith("563")));
        Assert.Equal((true, 0f, false), (member.SignObject38 is null, member.SignLeft24, member.AboutTarget1D));
        rig.Said.Clear();
        Show("G_TARGET", "Dax", 1); // it goes with him
        SetGroup(s.Client, false, -1, "", ("Ann", 21, -1));
        Take(s, window);
        Assert.Equal((1, "Ann", true), (window.Count, window.Member(0).Name04.ToString(), window.Member(0).SignObject38 is null));
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_of_them_leave_nothing_and_a_frame_makes_nothing() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        s.Add(20, 1);
        var window = Make(s);
        SetGroup(s.Client, false, 1, "Pipe", ("Dax", 20, 0), ("Ann", 21, 2), ("Cid", 22, 3));
        Take(s, window);
        window.StartLooking();
        for (int i = 0; i < 20; i++) Step(s, window);
        EnbAllocations.None(300, () => Step(s, window));
        long start = GC.GetAllocatedBytesForCurrentThread();
        window.Refill(true);
        long rebuilt = GC.GetAllocatedBytesForCurrentThread() - start;
        Free(window);
        (uint, int, int, int, int, int) before = default;
        long made = 0;
        for (int i = 0; i < 130; i++)
        {
            start = GC.GetAllocatedBytesForCurrentThread();
            window = Make(s);
            made = GC.GetAllocatedBytesForCurrentThread() - start;
            SetGroup(s.Client, false, 1, "Pipe", ("Dax", 20, 0), ("Ann", 21, 2), ("Cid", 22, 3));
            Take(s, window);
            fixed (byte* sign = "G_TARGET\0"u8, other = "g_target\0"u8, name = "Ann\0"u8)
            {
                window.ShowSign(sign, name, 1);
                window.ShowSign(other, name, 1);
            }
            window.OfferPlayer(20);
            if (i % 2 == 0) window.StartLooking();
            Step(s, window);
            SetGroup(s.Client, true, -1, "", ("Ann", 21, -1), ("Eva", 24, -1));
            Take(s, window);
            if (i % 3 == 0) window.SignsAC!.Open();
            Assert.Equal(2, window.Count);
            if (i % 5 == 0) window.Close();
            Free(window);
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbSignalMap.Interface.Count, (int)s.View.Dispatcher04.Count, EnbAttachedTexts.Instance!.Count, EnbManagedHandles.Live,
                EnbHAnimComboEntryPool.TotalCount - EnbHAnimComboEntryPool.FreeCount);
            if (i == 29) before = now;
            else if (i > 29) Assert.True(before == now, $"{i}: {before} {now}");
        }
        Assert.InRange(made, 1, 900_000); // with the main view, once
        Assert.InRange(rebuilt, 1, 200_000); // three of them made up anew, when the group changes or one comes into the sector or leaves it
        Assert.Empty(rig.Said);
    });
}
