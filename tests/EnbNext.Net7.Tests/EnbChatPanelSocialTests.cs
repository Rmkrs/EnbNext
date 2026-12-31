using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using static EnbNext.Net7.Tests.EnbSymbolChatTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The private channel of the chat with its installed models and texts: the four windows and the way from one to the next, as the chat goes it (<see cref="EnbChatPanel.SetNextPage"/> and its step).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChatPanelSocialTests : IDisposable
{
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    public void Dispose() => EnbInputHandlers.Host = _host;

    /// <summary>The chat in its next frame.</summary>
    private static T Next<T>(Stage s) where T : EnbInterfaceWindow
    {
        s.Frame();
        var page = Assert.IsType<T>(s.Panel.PageF8);
        Assert.True(page.Open7C && page.View48 == s.View);
        return page;
    }

    private static T Page<T>(Stage s, int page) where T : EnbInterfaceWindow
    {
        s.Panel.ClosePage();
        s.Panel.SetNextPage(page);
        return Next<T>(s);
    }

    private static string TextOf(EnbChatPanelBase window, string name) => Rig.TextOf(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), window.Model84));
    private static string Words(EnbPrivateChannelWindow window) => string.Join("|", new[] { "title_Cht01", "BUTTON01_CHT01", "BUTTON02_CHT01", "BUTTON03_CHT01" }.Select(name => TextOf(window, name).Trim()));
    private static string Works(EnbPrivateChannelWindow window) => string.Concat(Enumerable.Range(1, 4).Select(id => window.Button(id)!.Object30!.IsHidden() ? window.Button(id)!.IsEnabled() ? '!' : '-' : window.Button(id)!.IsEnabled() ? '+' : 'o'));

    private static void Type(EnbTextGadget? entry, string text)
    {
        fixed (byte* bytes = Encoding.ASCII.GetBytes(text + "\0")) entry!.SetText(bytes, false);
    }

    /// <summary>Typed by the player, letter by letter.</summary>
    private static void Keys(EnbTextGadget? entry, string text)
    {
        foreach (char letter in text)
        {
            var e = new EnbInputEvent { Key = letter };
            entry!.OnEvent(ref e, 0f, 0f, 0x100);
        }
    }

    private static string Typed(EnbTextGadget? entry)
    {
        byte* text = entry!.CopyText();
        string typed = Encoding.ASCII.GetString(EnbGadget.TextOf(text));
        EnbRetailHeap.FreeMemory(text);
        return typed;
    }

    private static void Changed(Stage s, int what, string channel, bool isPlayer = true)
        => With(channel, name => With("Una", who => s.Panel.ChannelChanged(what, (EnbHeapString*)name, (EnbHeapString*)who, isPlayer)));

    /// <summary>What was typed as a password is nowhere in the memory that was given back: not after it was sent, not after two that are not the same, and not when the window is gone.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void A_password_does_not_stay_in_memory() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Panel.Real = true;
        s.Frame();
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        var password = Page<EnbChannelPasswordWindow>(s, 6);
        Type(password.FirstA4, "qzwvjkxy");
        s.Client.Asked.Clear();
        password.OnAction(5);
        Assert.EndsWith("|qzwvjkxy|", s.Client.Asked[^1]);
        Assert.Equal(0, Left("jkxy"));
        password = Page<EnbChannelPasswordWindow>(s, 9);
        Type(password.FirstA4, "qzwvkkxy");
        Type(password.SecondA8, "qzwvlkxy");
        password.OnAction(5);
        Assert.Equal("Passwords do not match", TextOf(password, "TITLE01_Cht04"));
        Assert.Equal((0, 0), (Left("kkxy"), Left("lkxy")));
        // The second one's block is taken by the next text of the window at once, so nothing would be seen there: here there is no next one.
        Type(password.FirstA4, "qzwvokxy");
        Type(password.SecondA8, "qzwvpkxy");
        var texts = EnbAttachedTexts.Instance;
        EnbAttachedTexts.Instance = null;
        try { Assert.Throws<NullReferenceException>(() => password.OnAction(5)); }
        finally { EnbAttachedTexts.Instance = texts; }
        Assert.Equal((0, 0), (Left("okxy"), Left("pkxy")));
        Type(password.FirstA4, "qzwvnkxy");
        Type(password.SecondA8, "qzwvnkxy");
        password.OnAction(5);
        Assert.EndsWith("|qzwvnkxy|", s.Client.Asked[^1]);
        Assert.Equal(0, Left("nkxy"));
        password = Page<EnbChannelPasswordWindow>(s, 9);
        Type(password.FirstA4, "qzwvmkxy");
        s.Panel.ClosePage();
        Assert.Equal(0, Left("mkxy"));
    });

    /// <summary>In how many free blocks of that size the last four letters of one of eight stand; the first ones are under the link of the free blocks.</summary>
    private static int Left(string end)
    {
        var blocks = new nint[256];
        int left = 0;
        for (int i = 0; i < blocks.Length; i++)
        {
            blocks[i] = (nint)EnbRetailHeap.AllocateMemory(9);
            if (new Span<byte>((byte*)blocks[i] + 4, 4).SequenceEqual(Encoding.ASCII.GetBytes(end))) left++;
        }
        for (int i = blocks.Length - 1; i >= 0; i--) EnbRetailHeap.FreeMemory((void*)blocks[i]);
        return left;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_way_into_a_channel_and_out_of_it() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Panel.Real = true;
        s.Frame();
        s.Client.Asked.Clear();
        s.Choose(0, "Private Channel");
        s.Panel.SetNextPage(0);
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        var window = Page<EnbPrivateChannelWindow>(s, 1);
        Assert.Empty(rig.Said); // every part, text and tooltip is in cht01, cht01.ini and the texts
        Assert.Equal(("No Channel|Cancel||Join", "++-+"), (Words(window), Works(window)));
        s.Sounds.Clear();
        Assert.True(window.OnAction(EnbPrivateChannelWindow.FirstId)); // there is none to leave
        Assert.Equal((false, 1, "Roll_Select02b.wav", 0), (window.Open7C, window.Value98, string.Join(" ", s.Sounds), s.Client.Asked.Count));
        s.Frame();
        Assert.Null(s.Panel.PageF8);
        window = Page<EnbPrivateChannelWindow>(s, 1);
        Assert.True(window.OnAction(EnbPrivateChannelWindow.ExitId));
        s.Frame();
        Assert.Null(s.Panel.PageF8);
        Page<EnbPrivateChannelWindow>(s, 1).OnAction(EnbPrivateChannelWindow.ThirdId);
        window = Next<EnbPrivateChannelWindow>(s);
        Assert.Equal(("Private Channels|Existing||New", "++-+"), (Words(window), Works(window)));
        window.OnAction(EnbPrivateChannelWindow.FirstId);

        // By its number; four digits.
        var join = Next<EnbJoinChannelWindow>(s);
        Assert.Equal(("Join Private Channel", true, ""), (TextOf(join, "TITLE01_Cht03"), join.EntryA4!.Active3C, Typed(join.EntryA4)));
        Keys(join.EntryA4, "12a345");
        Assert.Equal("1234", Typed(join.EntryA4));
        s.Frame();
        EnbSymbolChatTests.Step(join);
        Assert.True(join.Open7C);
        join.OnAction(2); // from the beginning
        Assert.Equal("", Typed(join.EntryA4));
        Type(join.EntryA4, "77");
        Assert.Empty(s.Client.Asked);
        join.EntryA4.SetActive(false); // Enter
        EnbSymbolChatTests.Step(join);
        Assert.False(join.EntryA4.Active3C);
        Assert.Equal((false, "6 77|-|", "77\0", true), (join.Open7C, string.Join(",", s.Client.Asked), Encoding.ASCII.GetString(s.Panel.PrivateName), s.Panel.AsksToJoin225));

        // As long as the server has said nothing there is no other wish.
        s.Client.Asked.Clear();
        join = Page<EnbJoinChannelWindow>(s, 3);
        Type(join.EntryA4, "88");
        join.OnAction(4);
        Assert.False(join.EntryA4!.Active3C);
        Assert.Equal(["SYSTEM: Another request is pending. Cannot join a new channel. |19"], s.Lines(1));
        window = Page<EnbPrivateChannelWindow>(s, 1);
        Assert.Equal(("Channel 77|Leave|Members|Change", "++++"), (Words(window), Works(window)));
        window.OnAction(EnbPrivateChannelWindow.FirstId);
        Assert.Equal(["SYSTEM: Another request is pending. Cannot leave the channel.|19"], s.Lines(1));
        Page<EnbPrivateChannelWindow>(s, 2).OnAction(EnbPrivateChannelWindow.ThirdId);
        Assert.Equal(["SYSTEM: Another request is pending. Cannot create a new channel.|19"], s.Lines(1));
        Assert.Empty(s.Client.Asked);

        // It has a password.
        s.Panel.ClosePage();
        s.Panel.ChannelRefused(0xC);
        Assert.False(s.Panel.AsksToJoin225);
        var password = Next<EnbChannelPasswordWindow>(s);
        Assert.Equal(("Enter Password", "Password", false, true, null), (TextOf(password, "TITLE01_Cht04"), TextOf(password, "PASSWORD_Cht04"), password.Button(3)!.IsEnabled(), password.FirstA4!.AsStars5C, password.SecondA8));
        Assert.True(password.Button(3)!.Object30!.IsHidden());
        Type(password.FirstA4, "secretive");
        Assert.Equal("secretiv", Typed(password.FirstA4));
        password.OnAction(2);
        Type(password.FirstA4, "one");
        EnbSymbolChatTests.Step(password);
        Assert.Empty(s.Client.Asked);
        password.OnAction(5);
        Assert.Equal((false, "6 77|one|"), (password.Open7C, string.Join(",", s.Client.Asked)));
        s.Panel.ClosePage();
        s.Panel.ChannelRefused(0xD);
        password = Next<EnbChannelPasswordWindow>(s);
        Assert.Equal("Password Incorrect", TextOf(password, "TITLE01_Cht04"));
        Type(password.FirstA4, "two");
        password.FirstA4!.SetActive(false);
        s.Client.Asked.Clear();
        EnbSymbolChatTests.Step(password);
        Assert.Equal("6 77|two|", string.Join(",", s.Client.Asked));
        password = Page<EnbChannelPasswordWindow>(s, 7);
        password.OnAction(4); // back
        join = Next<EnbJoinChannelWindow>(s);
        join.OnAction(3); // new
        Next<EnbPrivateChannelWindow>(s);
        Changed(s, 7, "77");
        s.Sounds.Clear();
        Changed(s, 7, "77", false); // somebody else came
        Assert.Empty(s.Sounds);

        // Another one: out of the old one first.
        s.Client.Asked.Clear();
        join = Page<EnbJoinChannelWindow>(s, 3);
        Type(join.EntryA4, "88");
        join.OnAction(4);
        Assert.Equal(["7 77|-|", "6 88|-|"], s.Client.Asked);
        s.Panel.ClosePage();
        s.Panel.ChannelRefused(2);
        join = Next<EnbJoinChannelWindow>(s);
        Assert.Equal(("Channel Does not exist", "\0", false), (TextOf(join, "TITLE01_Cht03"), Encoding.ASCII.GetString(s.Panel.PrivateName), s.Panel.AsksToJoin225));
        join.OnAction(1);
        s.Frame();
        Assert.Null(s.Panel.PageF8);

        // One of his own, with a password or without.
        s.Client.Asked.Clear();
        Page<EnbPrivateChannelWindow>(s, 2).OnAction(EnbPrivateChannelWindow.ThirdId);
        Assert.Equal(("4 -|-|", true), (string.Join(",", s.Client.Asked), s.Panel.AsksToJoin225));
        s.Client.Asked.Clear();
        s.Panel.ClosePage();
        Changed(s, 9, "99");
        Assert.False(s.Panel.AsksToJoin225);
        window = Next<EnbPrivateChannelWindow>(s);
        Assert.Equal(("Channel 99 Created!|No||Yes", "++-+"), (Words(window), Works(window)));
        window.OnAction(EnbPrivateChannelWindow.FirstId);
        Assert.Equal("21 99|none|", string.Join(",", s.Client.Asked));
        s.Client.Asked.Clear();
        Page<EnbPrivateChannelWindow>(s, 8).OnAction(EnbPrivateChannelWindow.ThirdId);
        password = Next<EnbChannelPasswordWindow>(s);
        Assert.Equal(("Create Password", "Enter Password", "Verify Password", true), (TextOf(password, "TITLE01_Cht04"), TextOf(password, "PASSWORD_Cht04"), TextOf(password, "VARIFY_Cht04"), password.Button(3)!.IsEnabled()));
        Assert.Equal((true, true), (password.FirstA4!.AsStars5C, password.SecondA8!.AsStars5C));
        password.OnAction(5);
        Assert.Equal((true, "Invalid Passwords entered"), (password.Open7C, TextOf(password, "TITLE01_Cht04")));
        s.Sounds.Clear();
        password.OnAction(2);
        Type(password.FirstA4, "abc");
        password.FirstA4!.Tab39 = true;
        EnbSymbolChatTests.Step(password);
        Assert.Equal((false, true), (password.FirstA4.Active3C, password.SecondA8!.Active3C));
        Type(password.SecondA8, "abd");
        password.SecondA8.Tab39 = true;
        EnbSymbolChatTests.Step(password);
        Assert.Equal((true, "Passwords do not match", "", "", "cost.wav"), (password.Open7C, TextOf(password, "TITLE01_Cht04"), Typed(password.FirstA4), Typed(password.SecondA8), s.Sounds[^1]));
        password.OnAction(2);
        Type(password.FirstA4, "abc");
        password.OnAction(3);
        Assert.Equal((false, true), (password.FirstA4.Active3C, password.SecondA8.Active3C));
        Type(password.SecondA8, "abc");
        Assert.Empty(s.Client.Asked);
        password.OnAction(5);
        Assert.Equal((false, "22 99|abc|"), (password.Open7C, string.Join(",", s.Client.Asked)));
        Page<EnbChannelPasswordWindow>(s, 9).OnAction(4);
        Next<EnbPrivateChannelWindow>(s);
        Assert.False(s.Panel.PageF8!.OnAction(5) || s.Panel.PageF8.OnAction(0));

        // A new one while he is in one: out of that first.
        s.Client.Asked.Clear();
        Page<EnbPrivateChannelWindow>(s, 2).OnAction(EnbPrivateChannelWindow.ThirdId);
        Assert.Equal(["7 99|-|", "4 -|-|"], s.Client.Asked);
        s.Panel.ClosePage();
        Changed(s, 9, "99");
        Next<EnbPrivateChannelWindow>(s);

        // Out of it.
        s.Client.Asked.Clear();
        Page<EnbPrivateChannelWindow>(s, 1).OnAction(EnbPrivateChannelWindow.FirstId);
        Assert.Equal("7 99|-|", string.Join(",", s.Client.Asked));
        Assert.All(rig.Said, static line => Assert.Contains(line, new[] { "881", "533" })); // cht04.ini as it is installed: its STR-2 has the name of another text (0x371), so there is no PASSWORD_Cht04 (0x215)

        // The kind that nothing in the client asks for.
        window = new EnbPrivateChannelWindow(s.Client, EnbPrivateChannelWindow.NoneLeft, "\0"u8);
        window.Load();
        window.SetView(s.View, true);
        Assert.Equal(("No Channels Available|OK||", "++--"), (Words(window), Works(window)));
        window.OnAction(EnbPrivateChannelWindow.ThirdId);
        Assert.True(window.Open7C);
        window.OnAction(EnbPrivateChannelWindow.FirstId);
        Assert.False(window.Open7C);
        window.SetView(null, false);
        window.Release();
    });

    /// <summary>What is typed there is a copy of its own for the packet, and goes with it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void What_was_typed_does_not_stay() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Panel.Real = true;
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        s.Frame();
        uint before = 0;
        for (int i = 0; i < 12; i++)
        {
            var join = Page<EnbJoinChannelWindow>(s, 3);
            Type(join.EntryA4, "77");
            join.OnAction(4);
            Changed(s, 7, "77");
            var password = Page<EnbChannelPasswordWindow>(s, 6);
            Type(password.FirstA4, "one");
            password.OnAction(5);
            password = Page<EnbChannelPasswordWindow>(s, 9);
            Type(password.FirstA4, "abc");
            Type(password.SecondA8, i % 2 == 0 ? "abc" : "abd");
            password.OnAction(5);
            s.Panel.ClosePage();
            s.Frame();
            uint now = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (i == 5) before = now;
            else if (i > 5) Assert.Equal(before, now);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Who_is_in_the_channel() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Panel.Real = true;
        s.Frame();
        s.Panel.SetPrivateChannel("99"u8);
        s.Client.Asked.Clear();
        Page<EnbPrivateChannelWindow>(s, 1).OnAction(EnbPrivateChannelWindow.SecondId);
        var window = Next<EnbChannelMembersWindow>(s);
        Assert.Empty(rig.Said); // every part, text and tooltip is in cht05, cht05.ini and the texts
        Assert.Equal("27 99|-|", string.Join(",", s.Client.Asked));
        IEnbServerMembers members = window;
        Assert.Same(members, ((IEnbServerChat)s.Panel).MembersE8);
        using (var names = new Names("Dax", "Ann", "Cid")) members.ShowList(&names.List);
        string Shown() => string.Join(" ", window.RowTexts.ToArray().Select(static text => Rig.TextOf(text!).Trim())).Trim();
        string Choice() => string.Concat(Enumerable.Range(2, 5).Select(id => window.Button(id)!.IsEnabled() ? '+' : 'o'));
        Assert.Equal(("Ann Cid Dax", false), (Shown(), window.RowGadgets[3]!.IsEnabled())); // no empty row can be pressed
        Assert.Equal((-1, "ooooo"), (window.SelectedA8, Choice()));
        s.Client.Asked.Clear();
        for (int id = 2; id <= 6; id++) Assert.True(window.OnAction(id)); // nobody is chosen
        Assert.Empty(s.Client.Asked);
        With("Bob", name => members.Add((EnbHeapString*)name));
        With("Cid", name => members.Remove((EnbHeapString*)name));
        Assert.Equal("Ann Bob Dax", Shown());

        // Only the owner can do something with one of them.
        s.Client.Asked.Clear();
        window.OnAction(9 + 1);
        Assert.Equal((1, "ooooo"), (window.SelectedA8, Choice()));
        Changed(s, 0x17, "99");
        Assert.True(s.Panel.OwnsChannel224);
        window.OnAction(9 + 5); // nobody
        Assert.Equal((5, "ooooo"), (window.SelectedA8, Choice()));
        for (int id = 2; id <= 6; id++) Assert.True(window.OnAction(id));
        Assert.Empty(s.Client.Asked);
        window.OnAction(9 + 1);
        Assert.Equal("+++++", Choice());
        for (int id = 2; id <= 6; id++) Assert.True(window.OnAction(id));
        Assert.Equal(["16 @Bob 99|-|", "17 @Bob 99|-|", "14 @Bob 99|-|", "20 @Bob 99|-|", "18 @Bob 99|-|"], s.Client.Asked);
        PutMouseOn(window.RowGadgets[0]);
        EnbSymbolChatTests.Step(window);
        Assert.Equal([true, true, false], window.RowTexts.ToArray().Take(3).Select(static text => text!.Field44C != 0));
        With("Eva", name => members.Add((EnbHeapString*)name));
        Assert.Equal((-1, "ooooo"), (window.SelectedA8, Choice()));
        Assert.False(window.OnAction(8) || window.OnAction(16) || window.OnAction(0));
        window.OnAction(7);
        s.Frame();
        Assert.Equal((null, 0), (s.Panel.PageF8, window.Count3C));
        window = Page<EnbChannelMembersWindow>(s, 10);
        Assert.Equal(0, window.Entries);
        window.OnAction(1);
        Assert.False(window.Open7C);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_of_each_leave_nothing_and_a_frame_makes_nothing() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Panel.Real = true;
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        s.Frame();
        s.Panel.SetPrivateChannel("99"u8);
        s.Client.Asked.Capacity = 10_000;
        int[] pages = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        foreach (int page in pages)
        {
            s.Panel.ClosePage();
            s.Panel.SetNextPage(page);
            s.Frame();
            var window = s.Panel.PageF8!;
            Assert.All(MissingTooltips(s.View), static text => Assert.Equal("ToolTip [UI_RADIO_MAIN]:EMPTY not found!", text)); // that of a button without words, which is hidden (retail)
            for (int i = 0; i < 20; i++) EnbSymbolChatTests.Step(window);
            EnbAllocations.None(200, () => EnbSymbolChatTests.Step(window));
        }
        (uint, int, int, int, int) before = default;
        long most = 0;
        var left = new long[pages.Length];
        for (int i = 0; i < 130; i++)
        {
            foreach (int page in pages)
            {
                s.Panel.ClosePage();
                left[page - 1] -= EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
                long start = GC.GetAllocatedBytesForCurrentThread();
                s.Panel.SetNextPage(page);
                s.Frame();
                if (i > 29) most = Math.Max(most, GC.GetAllocatedBytesForCurrentThread() - start);
                if (s.Panel.PageF8 is EnbChannelMembersWindow window)
                {
                    using var names = new Names("Dax", "Ann");
                    window.ShowList(&names.List);
                }
                if (i % 2 == 0) s.Panel.PageF8!.Close();
                s.Panel.ClosePage();
                left[page - 1] += EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            }
            s.Panel.ClosePage();
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbSignalMap.Interface.Count, (int)s.View.Dispatcher04.Count, EnbAttachedTexts.Instance!.Count, EnbManagedHandles.Live);
            if (i == 29) before = now;
            else if (i > 29) Assert.True(before == now, $"{i}: {before} {now} {string.Join(",", left)}");
        }
        Assert.InRange(most, 1, 400_000); // the largest of them, of the player's own click
        Assert.All(rig.Said, static line => Assert.Contains(line, new[] { "881", "533" })); // cht04.ini as it is installed: its STR-2 has the name of another text (0x371), so there is no PASSWORD_Cht04 (0x215)
    });
}
