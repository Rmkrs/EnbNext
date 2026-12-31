using System.Reflection;
using System.Text;
using System.Text.Json;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Names = EnbNext.Net7.Tests.EnbSymbolChatTests.Names;

namespace EnbNext.Net7.Tests;

/// <summary>The windows behind the chat's settings and the menu of who can be answered, on the ported client beside the earlier client's (EnbChatUi.ModernDialogs): the same state gives the same frames, elements and places, the same clicks and keys the same requests.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernChatDialogTests : IDisposable
{
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-own-dialogs-" + Guid.NewGuid().ToString("N"));

    public NextModernChatDialogTests()
    {
        Directory.CreateDirectory(_folder);
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window(); // each key is its letter
    }

    public void Dispose()
    {
        _globals.Dispose();
        Directory.Delete(_folder, true);
    }

    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    private static void Frame()
    {
        EnbOwnInterface.Draw(null!);
        NextModernChatTests.NoFault();
    }

    /// <summary>The client's frame, with its windows that are open, and then Next's.</summary>
    internal static void Pass(NextModernChatTests.Stage stage)
    {
        stage.Panel.Frame();
        if (stage.Panel.Panel.Page104 is { Open7C: true } options) options.Step();
        if (stage.Panel.Panel.PageF8 is { Open7C: true } page)
        {
            page.Step();
            if (page is EnbIgnoredWindow { EntryAC: { Open7C: true } entry }) entry.Step();
        }
        Frame();
        Frame(); // a window that was opened by another one is drawn from the next frame on
    }

    private static string? IdOf(EnbOwnChatDialog dialog, EnbChatPanelBase page, int part, int index)
    {
        string name = page switch { EnbOptionChannelsWindow => "mchannels", EnbOptionMessagesWindow => "mmessages", EnbIgnoredWindow => "mignore", EnbChannelMembersWindow => "mprivatemembers", EnbPrivateChannelWindow => "mprivate", EnbJoinChannelWindow => "mprivatejoin", _ => "mprivatepassword" };
        return "chatdialog/" + part switch
        {
            EnbOwnWindow.CloseButton => "mclose",
            EnbOwnChatDialog.Back => "block",
            EnbOwnChatDialog.Row => $"{name}/row/{index}",
            EnbOwnWindow.ScrollTrack => name + "/scrolltrack",
            EnbOwnWindow.ScrollThumb => name + "/scrollthumb",
            EnbOwnChatDialog.EntryPress => name + (index == 3 ? "/confirm" : "/cancel"),
            EnbOwnChatDialog.Switch => $"{name}/CHECK{index:00}",
            EnbOwnChatDialog.Press when page is EnbOptionSwitchWindow => name + (index == EnbOptionSwitchWindow.Ok ? "/OK" : "/CANCEL"),
            EnbOwnChatDialog.Press => $"{name}/BUTTON{(page is EnbJoinChannelWindow ? index == 3 ? 1 : 3 : page is EnbChannelPasswordWindow ? index - 2 : index - 1):00}",
            EnbOwnChatDialog.Field => name + (page is EnbIgnoredWindow ? "/input" : page is EnbJoinChannelWindow ? "/TEXT_FIELD" : "/TEXT_FIELD0" + index),
            _ => "?" + part,
        };
    }

    /// <summary>Both show the same. <paramref name="other"/>: these texts have other words than in the earlier client; they stand at the same place.</summary>
    private static int Same(EnbOwnWindow window, Func<int, int, string?> id, string of, string what, params int[] other)
    {
        var ownFrames = window.Elements.OfType<EnbOwnFrame>().ToList();
        NextFixed.Window(what, window);
        NextFixed.Is(ownFrames.Count);
        var here = window.Elements.OfType<EnbInterfaceTextElement>().ToList();
        NextFixed.Is(here.Count);
        foreach (var hit in window.Hits)
        {
            string name = id(hit.Part, hit.Index)!;
            NextFixed.Is(name);
            NextFixed.Is(hit.Bounds);
        }
        return here.Count;
    }

    /// <summary>Both clients side by side.</summary>
    internal sealed class Pair : IDisposable
    {
        public readonly NextModernChatTests.Stage Stage;
        public int Compared;

        public Pair(EnbInstalledInterfaceRig rig, string folder, double scale)
        {
            Stage = new(rig, Path.Combine(folder, "here.json"), scale);
            Stage.Panel.Panel.Real = true;
            Stage.Chat.Open();
            Pass(Stage);
            Asked.Clear(); // what the chat asks at first
        }

        public void Dispose()
        {
            Stage.Dispose();
        }

        public EnbOwnChatDialog Dialog => Stage.Chat.Dialog;
        public EnbChatPanel Panel => Stage.Panel.Panel;
        public EnbChatPanelBase Page => (EnbChatPanelBase)(Panel.PageF8 ?? Panel.Page104)!;
        public List<string> Asked => Stage.Panel.Client.Asked;
        public string? Id(int part, int index) => IdOf(Dialog, Page, part, index);

        public void Compare(string what, params int[] other)
        {
            Assert.True(Dialog.IsOpen, what);
            Compared += Same(Dialog, Id, "chatdialog/", what, other);
        }

        public void SameRequests(string what)
        {
            NextFixed.Is((object)Asked);
            Asked.Clear();
        }

        /// <summary>The mouse goes there; both find the same place.</summary>
        public string? Point(EnbUiPoint at)
        {
            Stage.Point(at);
            Pass(Stage);
            string? id = Dialog.Hover.Part == EnbOwnWindow.Nothing ? null : Id(Dialog.Hover.Part, Dialog.Hover.Index);
            return id;
        }

        public void Click(string id, bool right = false)
        {
            ushort key = (ushort)(right ? 2 : 1);
            Assert.True(Stage.Put(key));
            Assert.True(Stage.Put(key, 0x1000));
            Pass(Stage);
        }

        /// <summary>A click on that place of my window, wherever it lies.</summary>
        public void On(int part, int index = 0, bool right = false)
        {
            var hit = Dialog.Hits.Single(h => h.Part == part && h.Index == index);
            Point(new(1, 1)); // after a press the light comes back when the mouse moves
            string? id = Point(hit.Bounds.Center);
            Assert.Equal(Id(part, index), id);
            Click(id!, right);
        }
    }

    private static readonly string[] s_people = ["Ann", "bob", "Cid", "Dax", "Eva", "Fay", "Gus", "Hal", "Ida", "Jon", "Kim", "Leo", "Max", "Ned", "Oda", "Pia", "Quin", "Rex", "Sue", "Tom", "Una", "Vic", "Wilhelmina", "Xerxes", "Zo\u00EB"];

    private static void Tell(EnbChatPanelBase page, string[] names)
    {
        using var list = new Names(names);
        if (page is EnbIgnoredWindow ignored) ignored.ShowList(&list.List);
        else ((EnbChannelMembersWindow)page).ShowList(&list.List);
    }

    /// <summary>A list played by lot on both: other names, the wheel, the bar, clicks, the window moved about.</summary>
    [InstalledRetailTheory]
    [InlineData(false, 1, 1, 250)]
    [InlineData(false, 1.25, 2, 250)]
    [InlineData(true, 1, 3, 250)]
    [InlineData(true, 1.5, 4, 250)]
    public void AListIsAsToday(bool members, double scale, int seed, int steps) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, scale);
        var stage = both.Stage;
        var random = new Random(seed);
        var did = new Dictionary<string, int>();
        void Open()
        {
            if (members)
            {
                both.Panel.SetPrivateChannel("99"u8);
                Owns(both.Panel, true);
                both.Panel.SetNextPage(10);
            }
            else
            {
                both.Panel.Choose("Ignore List"u8);
            }
            Pass(stage);
            both.Compare("asks");
        }

        Open();
        both.SameRequests("opened");
        for (int step = 0; step < steps; step++)
        {
            string what = $"step {step}: ";
            var hits = both.Dialog.Hits;
            var hit = hits[random.Next(hits.Count)];
            var at = new EnbUiPoint(hit.Bounds.X + random.NextDouble() * hit.Bounds.Width, hit.Bounds.Y + random.NextDouble() * hit.Bounds.Height);
            switch (random.Next(9))
            {
                case 0:
                {
                    string[] names = [.. s_people.OrderBy(_ => random.Next()).Take(random.Next(3) == 0 ? random.Next(11) : random.Next(26))];
                    Tell(both.Page, names);
                    Pass(stage);
                    what += "list";
                    break;
                }
                case 1 or 2:
                {
                    string? id = both.Point(at);
                    int by = random.Next(3) == 0 ? 1 : -1;
                    if (id is not null) for (int n = random.Next(1, 5); n > 0; n--)
                    {
                        // Today a wheel over a button or the cross is lost.
                        bool moves = id.EndsWith("/block", StringComparison.Ordinal) || id.Contains("/row/", StringComparison.Ordinal);
                        if (moves) Assert.True(stage.Put((ushort)(by > 0 ? 0x101 : 0x102)));
                        Pass(stage);
                    }
                    what += "wheel " + id;
                    break;
                }
                case 3 or 4 or 5 or 6:
                {
                    string? id = both.Point(at);
                    if (id is null || id.EndsWith("mclose", StringComparison.Ordinal) && random.Next(4) != 0) break;
                    both.Compare(what + "mouse on " + id);
                    both.Click(id, random.Next(8) == 0 && !id.EndsWith("mclose", StringComparison.Ordinal));
                    did[id.Split('/')[^1] is var last && int.TryParse(last, out _) ? "row" : last] = did.GetValueOrDefault(last) + 1;
                    what += "click " + id;
                    if (!both.Dialog.IsOpen)
                    {
                        Assert.False(both.Dialog.IsOpen);
                        Open();
                    }
                    break;
                }
                default:
                {
                    string? id = both.Point(at);
                    if (id is null || !id.EndsWith("block", StringComparison.Ordinal) && !id.EndsWith("scrollthumb", StringComparison.Ordinal)) break;
                    stage.Put(1);
                    for (int n = random.Next(1, 5); n > 0; n--)
                    {
                        stage.Point(new(random.NextDouble() * stage.Desk.Size.Width, random.NextDouble() * stage.Desk.Size.Height));
                        Pass(stage);
                        both.Compared += Same(both.Dialog, both.Id, "chatdialog/", what + "drag " + id);
                    }
                    stage.Put(1, 0x1000);
                    // The light comes back with the mouse.
                    both.Point(new(stage.Pointer.X + 1, stage.Pointer.Y));
                    did["drag " + id.Split('/')[^1]] = 1;
                    what += "drag " + id;
                    break;
                }
            }
            if (!members && step % 7 == 0)
            {
                // Somebody is the target, or nobody.
                bool target = step % 2 == 0;
                ((EnbIgnoredWindow)both.Page).ButtonsCC[3]!.SetEnabled(target);
                Frame();
            }
            both.Compare(what);
            both.SameRequests(what);
        }
        Assert.True(both.Compared > 5000 && did.Count >= (members ? 9 : 7), $"{both.Compared} {string.Join(", ", did.Keys)}");
    });

    private static void Owns(EnbChatPanel panel, bool on) => typeof(EnbChatPanel).GetProperty("OwnsChannel224", Own)!.SetValue(panel, on);

    /// <summary>Only the owner of the channel can do something with one of it.</summary>
    [InstalledRetailFact]
    public void WhoDoesNotOwnTheChannelCanDoNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        both.Panel.SetPrivateChannel("99"u8);
        both.Panel.SetNextPage(10);
        Pass(both.Stage);
        Tell(both.Page, ["Dax", "Ann"]);
        both.SameRequests("asked for the list");
        Pass(both.Stage);
        both.On(EnbOwnChatDialog.Row, 1);
        both.Compare("chosen");
        var bounds = both.Dialog.Bounds;
        both.Stage.Put(1);
        both.Stage.Point(new(bounds.X - 90, bounds.Y - 90));
        Frame();
        both.Stage.Put(1, 0x1000);
        Frame();
        Assert.Equal(bounds, both.Dialog.Bounds);
        for (int id = 2; id <= 6; id++) both.On(EnbOwnChatDialog.Press, id);
        both.Compare("nothing");
        Assert.Empty(both.Asked);
        both.SameRequests("nothing");
        // A name longer than any there is.
        Tell(both.Page, [new string('W', 300)]);
        Pass(both.Stage);
    });

    /// <summary>The way through the private channel: each window looks as before and asks the server the same.</summary>
    [InstalledRetailTheory]
    [InlineData(1)]
    [InlineData(1.25)]
    public void ThePrivateChannelIsAsToday(double scale) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, scale);
        var stage = both.Stage;
        void Step<T>(string what)
        {
            Pass(stage);
            Assert.IsType<T>(both.Panel.PageF8);
            both.Point(new(1, 1));
            both.Compare(what);
            foreach (var hit in both.Dialog.Hits.ToArray())
            {
                both.Point(new(hit.Bounds.X + 3, hit.Bounds.Y + 3));
                both.Compare($"{what}, mouse on {hit.Part}/{hit.Index}");
            }
            both.SameRequests(what);
        }

        // No channel: join one.
        both.Panel.Choose("Private Channel"u8);
        Step<EnbPrivateChannelWindow>("no channel");
        both.On(EnbOwnChatDialog.Press, 4);
        Step<EnbPrivateChannelWindow>("which");
        both.On(EnbOwnChatDialog.Press, 2);
        Step<EnbJoinChannelWindow>("join");
        both.On(EnbOwnChatDialog.Press, 3);
        Step<EnbPrivateChannelWindow>("back from joining");
        both.On(EnbOwnChatDialog.Press, 2);
        Step<EnbJoinChannelWindow>("join again");
        Type(both, "12x34");
        both.Compare("a number");
        both.On(EnbOwnChatDialog.Field);
        both.Compare("the line that is typed in is pressed");
        both.On(EnbOwnChatDialog.Press, 4);
        Assert.False(both.Dialog.IsOpen);
        Assert.Equal(["6 1234|-|"], both.Asked);
        both.SameRequests("joined");
        both.Panel.SetNextPage(4);
        Step<EnbJoinChannelWindow>("no such channel");
        both.On(EnbOwnWindow.CloseButton);
        Assert.False(both.Dialog.IsOpen);
        for (int wrong = 0; wrong < 2; wrong++)
        {
            both.Panel.SetNextPage(6 + wrong);
            Step<EnbChannelPasswordWindow>("password " + wrong);
            Type(both, "abcWMi");
            both.Compare("stars");
            Key(both, 0x25);
            both.Compare("caret back");
            Key(both, 0x24);
            Key(both, 0x2E);
            both.Compare("one less, the caret where it was");
            Type(both, "a");
            for (int n = 0; n < 4; n++) Key(both, 0x27);
            Type(both, "12345");
            both.Compare("no more than eight");
            both.On(EnbOwnChatDialog.Press, wrong == 0 ? 5 : 4);
            if (wrong == 0)
            {
                Assert.Equal(["6 1234|abcWM12i|"], both.Asked);
                Assert.False(both.Dialog.IsOpen);
                both.SameRequests("password sent");
            }
            else Step<EnbJoinChannelWindow>("back from the password");
        }
        both.On(EnbOwnWindow.CloseButton);

        // A channel of the player's own: a password for it.
        both.Panel.AsksToJoin225 = false;
        both.Panel.SetPrivateChannel("77"u8);
        both.Panel.SetNextPage(8);
        Step<EnbPrivateChannelWindow>("created"); // retail has a ! behind its title
        Assert.Equal(("Channel 77 Created!", "You are the first person in channel 77. Do you wish to create a password?"), (((EnbPrivateChannelWindow)both.Page).Title, ((EnbPrivateChannelWindow)both.Page).Message));
        both.On(EnbOwnChatDialog.Press, 4);
        Step<EnbChannelPasswordWindow>("new password");
        Type(both, "abc");
        both.On(EnbOwnChatDialog.Field, 1);
        both.Compare("second line");
        Type(both, "abd");
        both.Compare("two lines");
        // With Enter. (After a press on Confirm the client looks at both lines once more in its next frame, when they are empty, and says that they are invalid.)
        Key(both, 0xD);
        Assert.Empty(both.Asked);
        Assert.Equal("Passwords do not match", ((EnbChannelPasswordWindow)both.Page).Title);
        both.Compare("not the same");
        both.On(EnbOwnChatDialog.Field, 0);
        both.Compare("typed again");
        Type(both, "abc");
        both.On(EnbOwnChatDialog.Field, 1);
        Type(both, "abc");
        both.On(EnbOwnChatDialog.Press, 5);
        Assert.Equal(["22 77|abc|"], both.Asked);
        both.SameRequests("password set");
        Assert.False(both.Dialog.IsOpen);
        both.Panel.SetNextPage(1);
        Step<EnbPrivateChannelWindow>("in a channel"); // retail has a . behind its line
        both.On(EnbOwnChatDialog.Press, 3);
        Step<EnbChannelMembersWindow>("members");
        both.On(EnbOwnWindow.CloseButton);
        both.Panel.SetNextPage(1);
        Pass(stage);
        both.On(EnbOwnChatDialog.Press, 2);
        Assert.Equal(["7 77|-|"], both.Asked);
        both.SameRequests("left");
        both.Panel.SetNextPage(5);
        Step<EnbPrivateChannelWindow>("none left");
        Assert.True(both.Compared > 500);
    });

    private static void Key(Pair both, ushort key, char letter = '\0')
    {
        Assert.True(both.Stage.Put(key, (ushort)(char.IsUpper(letter) ? 0x100 : 0))); // with shift
        Assert.True(both.Stage.Put(key, 0x1000));
        Pass(both.Stage);
    }

    private static void Type(Pair both, string text)
    {
        foreach (char letter in text) Key(both, letter, letter);
    }

    /// <summary>A name that is to be ignored: typed into the client's line, with the keys of retail.</summary>
    [InstalledRetailFact]
    public void ANameIsTypedIntoTheClientsLine() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        both.Panel.Choose("Ignore List"u8);
        Pass(both.Stage);
        both.SameRequests("asked");
        var window = (EnbIgnoredWindow)both.Page;
        foreach (string way in (string[])["enter", "escape", "confirm", "cancel"])
        {
            both.On(EnbOwnChatDialog.Press, 2);
            Assert.True(window.EntryAC!.Open7C && window.EntryAC.LineAC!.Active3C);
            both.Compare("a line, " + way);
            // The line of the client is not seen either.
            Assert.True(both.Dialog.Replaces(window.Key) && both.Dialog.Replaces(window.EntryAC.Key) && !both.Dialog.Replaces(both.Panel.Key));
            Type(both, "DAXWMWMWMWMWMWMWMWMWMWMW");
            both.Compare("typed, " + way);
            Assert.False(both.Stage.Put(0x10)); // shift alone is no key
            both.On(EnbOwnChatDialog.Field);
            both.Compare("the line is pressed, " + way);
            switch (way)
            {
                case "enter": Key(both, 0xD); break;
                case "escape": Key(both, 0x1B); break;
                case "confirm": both.On(EnbOwnChatDialog.EntryPress, 3); break;
                default: both.On(EnbOwnChatDialog.EntryPress, 1); break;
            }
            Pass(both.Stage);
            Assert.False(window.EntryAC.Open7C);
            both.Point(new(1, 1));
            both.Compare("after " + way);
            Assert.Equal(way == "cancel" ? 0 : 1, both.Asked.Count);
            both.SameRequests(way);
        }
        // Nobody types: Escape closes both, and only once.
        Assert.True(both.Stage.Put(0x1B));
        Pass(both.Stage);
        Assert.False(both.Dialog.IsOpen || window.Open7C);
        Assert.Null(both.Panel.PageF8);
        both.Stage.Put(0x1B, 0x1000);
        Assert.False(both.Stage.Put(0x1B));
    });

    /// <summary>Escape is for the line of the chat while somebody types there, and for the window in front behind that.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EscapeIsForTheLineOfTheChatFirst() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        both.Panel.Choose("Ignore List"u8);
        Pass(both.Stage);
        Assert.True(both.Dialog.IsOpen);
        both.Panel.Input140!.SetActive(true);
        Assert.False(both.Stage.Put(0x1B)); // the client gets it
        both.Stage.Put(0x1B, 0x1000);
        Assert.True(both.Dialog.IsOpen);
        both.Panel.Input140.SetActive(false);
        Assert.True(both.Stage.Put(0x1B));
        Assert.False(both.Dialog.IsOpen);
    });

    /// <summary>A line that lost the keys gets them back with a press on it, empty, as in retail.</summary>
    [InstalledRetailFact]
    public void APressOnALineGivesItTheKeys() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        both.Panel.SetPrivateChannel("77"u8);
        both.Panel.SetNextPage(9);
        Pass(both.Stage);
        var window = (EnbChannelPasswordWindow)both.Page;
        Assert.True(window.FirstA4!.Active3C && !window.SecondA8!.Active3C);
        foreach (int line in (int[])[1, 0])
        {
            both.On(EnbOwnChatDialog.Field, line, right: true);
            Assert.True(window.FirstA4.Active3C == (line == 1)); // the right button does nothing
            both.On(EnbOwnChatDialog.Field, line);
            Assert.True(window.FirstA4.Active3C == (line == 0) && window.SecondA8.Active3C == (line == 1));
        }
        // Tab goes on to the second line, and Enter there sends.
        Assert.True(both.Stage.Put('a') && both.Stage.Put(9));
        Pass(both.Stage);
        Assert.True(window.SecondA8.Active3C);
        Assert.True(both.Stage.Put('a') && both.Stage.Put(0xD));
        Pass(both.Stage);
        Assert.Equal(["22 77|a|"], both.Asked);
        Assert.False(both.Dialog.IsOpen);

        both.Panel.SetNextPage(3);
        Pass(both.Stage);
        var join = (EnbJoinChannelWindow)both.Page;
        // Something else took the keys, and no frame went by.
        int elements = both.Dialog.Elements.Count();
        join.EntryA4!.SetActive(false);
        Frame();
        Assert.Equal(elements - 1, both.Dialog.Elements.Count()); // no caret
        var field = both.Dialog.Hits.Single(h => h.Part == EnbOwnChatDialog.Field).Bounds;
        both.Stage.Point(field.Center);
        Assert.True(both.Stage.Put(1) && both.Stage.Put(1, 0x1000));
        Assert.True(join.EntryA4.Active3C && join.Open7C);
        both.Dialog.Close();
        both.Panel.Choose("Ignore List"u8);
        Pass(both.Stage);
        var ignored = (EnbIgnoredWindow)both.Page;
        ignored.OnAction(2);
        ignored.EntryAC!.LineAC!.SetActive(false);
        Frame();
        both.Stage.Point(both.Dialog.Hits.Single(h => h.Part == EnbOwnChatDialog.Field).Bounds.Center);
        Assert.True(both.Stage.Put(1) && both.Stage.Put(1, 0x1000));
        Assert.True(ignored.EntryAC.LineAC.Active3C && ignored.EntryAC.Open7C);
    });

    /// <summary>The client puts another window in the place of one that is open.</summary>
    [InstalledRetailFact]
    public void AnotherPageComesInOneFrame() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        both.Panel.Choose("Private Channel"u8);
        Pass(both.Stage);
        both.On(EnbOwnChatDialog.Press, 4);
        Pass(both.Stage);
        both.Stage.Point(new(1, 1));
        Pass(both.Stage);
        both.Compare("which");
        both.Panel.Choose("Private Channel"u8);
        Frame();
        both.Compare("no channel");
    });

    /// <summary>Each page in place of each other one while a button is held: nothing of the new one is pressed.</summary>
    [InstalledRetailFact]
    public void AButtonHeldWhileAnotherPageComesPressesNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        both.Panel.SetPrivateChannel("99"u8);
        Owns(both.Panel, true);
        void Show(int page)
        {
            both.Panel.ClosePage();
            if (page == 11) both.Panel.Choose("Ignore List"u8);
            else both.Panel.SetNextPage(page);
            both.Stage.Panel.Frame();
            if (page >= 10) Tell(both.Page, ["Dax", "Ann"]);
        }

        // Each frame of the client, and what it is asked for when a page opens.
        int pressed = 0, same = 0;
        for (int from = 1; from <= 11; from++)
            for (int to = 1; to <= 11; to++)
            {
                Show(to);
                Pass(both.Stage);
                var there = both.Dialog.Hits.ToArray();
                Show(from);
                Pass(both.Stage);
                foreach (var hit in both.Dialog.Hits.ToArray())
                {
                    if (hit.Part == EnbOwnChatDialog.Back) continue;
                    Show(from);
                    Pass(both.Stage);
                    both.Stage.Point(hit.Bounds.Center);
                    Assert.True(both.Stage.Put(1));
                    Show(to);
                    Pass(both.Stage);
                    var page = both.Page;
                    // Let go of on the same button of the new page, where it has one.
                    var on = there.FirstOrDefault(h => (h.Part, h.Index) == (hit.Part, hit.Index));
                    if (on.Part != EnbOwnWindow.Nothing) same++;
                    both.Stage.Point(on.Part != EnbOwnWindow.Nothing ? on.Bounds.Center : hit.Bounds.Center);
                    both.Asked.Clear();
                    both.Stage.Put(1, 0x1000);
                    Assert.True(both.Dialog.IsOpen && both.Page == page && page.Open7C && page.Value98 == 0 && both.Panel.NextPageFC == 0 && both.Asked.Count == 0 && page is not EnbNamesPanel { SelectedA8: >= 0 } and not EnbIgnoredWindow { EntryAC.Open7C: true },
                        $"{from} to {to}, {hit.Part}/{hit.Index}: {string.Join(", ", both.Asked)}");
                    pressed++;
                }
            }
        Assert.True(pressed > 400 && same > 200, $"{pressed} {same}");
    });

    /// <summary>The windows open where the player left them, in the file.</summary>
    [InstalledRetailFact]
    public void ThePlaceIsKeptInTheFileOfToday() => EnbInstalledInterfaceRig.With(rig =>
    {
        EnbUiPoint left;
        using (var both = new Pair(rig, _folder, 1))
        {
            both.Panel.Choose("Ignore List"u8);
            Pass(both.Stage);
            var bounds = both.Dialog.Bounds;
            string? id = both.Point(new(bounds.X + 4, bounds.Y + 4));
            Assert.Equal("chatdialog/block", id);
            both.Stage.Put(1);
            both.Stage.Point(new(bounds.X - 120, bounds.Y + 71));
            Pass(both.Stage);
            both.Stage.Put(1, 0x1000);
            Pass(both.Stage);
            Assert.True(Math.Abs(both.Dialog.Bounds.X - bounds.X + 124) < 1.1 && Math.Abs(both.Dialog.Bounds.Y - bounds.Y - 67) < 1.1);
            left = both.Stage.Chat.DialogsAt;
            Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
            foreach (string name in (string[])["DialogX", "DialogY"]) NextFixed.Is(name, Number("here.json", name));
        }
        using (var both = new Pair(rig, _folder, 1))
        {
            both.Panel.Choose("Ignore List"u8);
            Pass(both.Stage);
            Assert.Equal(left, both.Stage.Chat.DialogsAt);
            both.Compare("opened again");
        }

        double Number(string file, string name) => JsonDocument.Parse(File.ReadAllText(Path.Combine(_folder, file))).RootElement.EnumerateObject().Single(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value.GetDouble();
    });

    /// <summary>Without the Modern UI's chat the client's own windows are seen again, and they stay open.</summary>
    [InstalledRetailFact]
    public void TheClientsWindowIsSeenAgainWithoutTheModernUi() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        Heard(both.Panel, "Dax");
        both.Panel.Choose("Ignore List"u8);
        both.Panel.OpenReplyMenu(true);
        Pass(both.Stage);
        var (dialog, replies) = (both.Dialog, both.Stage.Chat.Replies);
        nuint page = both.Page.Key, menu = both.Panel.Reply1E8!.Key;
        Assert.True(dialog.IsOpen && replies.IsOpen && EnbOwnInterface.Replaces(page) && EnbOwnInterface.Replaces(menu));
        foreach (bool dispose in (bool[])[false, true])
        {
            if (dispose) both.Stage.Chat.Dispose();
            else both.Stage.Chat.Close();
            Assert.False(dialog.IsOpen || replies.IsOpen || EnbOwnInterface.Replaces(page) || EnbOwnInterface.Replaces(menu));
            Assert.True(both.Page.Open7C && both.Panel.Reply1E8.Open7C);
            if (dispose) break;
            both.Stage.Chat.Open();
            Pass(both.Stage);
            Assert.True(dialog.IsOpen && replies.IsOpen);
            // The player closes them now: the client's are closed too.
            dialog.Close();
            replies.Close();
            Assert.False(both.Page.Open7C || both.Panel.Reply1E8.Open7C);
            // The friends have a window of their own.
            both.Panel.Choose("Friends List"u8);
            Pass(both.Stage);
            Assert.IsType<EnbFriendsWindow>(both.Panel.PageF8);
            Assert.True(!dialog.IsOpen && both.Stage.Chat.Social.Friends.IsOpen && EnbOwnInterface.Replaces(both.Panel.PageF8!.Key));
            both.Panel.Choose("Ignore List"u8);
            both.Panel.OpenReplyMenu(true);
            Pass(both.Stage);
            (page, menu) = (both.Page.Key, both.Panel.Reply1E8.Key);
            Assert.True(dialog.IsOpen && replies.IsOpen);
        }
    });

    /// <summary>Who can be answered: the names over the chat, the light, the one that is pressed.</summary>
    [InstalledRetailTheory]
    [InlineData(1)]
    [InlineData(1.25)]
    public void WhoCanBeAnsweredIsAsToday(double scale) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, scale);
        var (stage, panel) = (both.Stage, both.Panel);
        var replies = stage.Chat.Replies;
        static string? Id(int part, int index) => part == EnbOwnChatReplies.Back ? "replypopup/frame" : "replypopup/" + index;
        void Compare(string what)
        {
            Assert.True(replies.IsOpen, what);
            both.Compared += Same(replies, Id, "replypopup/", what);
        }

        // One short name: no narrower than its least width.
        Heard(panel, "Al");
        panel.OpenReplyMenu(true);
        Pass(stage);
        Compare("one");
        panel.Reply1E8!.Close();
        Pass(stage);
        string[] names = ["Dax", "Wilhelmina Wonderfully", "Ann"];
        foreach (string name in names)
        {
            Heard(panel, name);
            Assert.False(replies.IsOpen);
        }
        panel.OpenReplyMenu(true);
        Pass(stage);
        Compare("four");
        // One more writes while it is open.
        Heard(panel, "Zo\u00EB");
        Pass(stage);
        Compare("five");
        foreach (var hit in replies.Hits.ToArray())
        {
            stage.Point(hit.Bounds.Center);
            Pass(stage);
            Compare("mouse on " + hit.Index);
        }
        // Others, when there are as many as there can be.
        Heard(panel, "Eva");
        Pass(stage);
        Heard(panel, "Fay");
        Pass(stage);
        stage.Point(new(1, 1));
        Pass(stage);
        Compare("five, and one gone");
        // The chat stands high up: they are not beyond the screen.
        var place = stage.Chat.Windows[0].Position;
        stage.Chat.Windows[0].Position = new(0, 0);
        stage.Chat.Windows[0].Dirty();
        Pass(stage);
        Assert.True(stage.Chat.Windows[0].Bounds.Y < replies.Bounds.Height && replies.Bounds.Y == 0, $"{stage.Chat.Windows[0].Bounds} {replies.Bounds}");
        stage.Chat.Windows[0].Position = place;
        stage.Chat.Windows[0].Dirty();
        Pass(stage);
        // A press beside the names chooses nobody, nor does the right button.
        stage.Point(new(replies.Bounds.X + 2, replies.Bounds.Y + 2));
        stage.Put(1);
        stage.Put(1, 0x1000);
        stage.Point(replies.Hits.Single(h => h is { Part: EnbOwnChatReplies.Person, Index: 4 }).Bounds.Center);
        stage.Put(2);
        stage.Put(2, 0x1000);
        Pass(stage);
        Assert.True(replies.IsOpen);
        stage.Put(1);
        Pass(stage);
        stage.Put(1, 0x1000);
        Assert.Equal("Wilhelmina Wonderfully", Encoding.Latin1.GetString(panel.Player).TrimEnd('\0'));
        Assert.Contains("tell True", both.Asked);
        Assert.False(replies.IsOpen || panel.Reply1E8!.Open7C);
        // Escape closes both.
        panel.OpenReplyMenu(true);
        Pass(stage);
        Assert.True(replies.IsOpen && stage.Put(0x1B));
        stage.Put(0x1B, 0x1000);
        Pass(stage);
        Assert.False(replies.IsOpen || panel.Reply1E8.Open7C);
        // So does a press beside them, which is for them alone: with either button, over the chat and over nothing.
        foreach (var at in new[] { stage.Chat.Windows[0].Bounds.Center, new EnbUiPoint(1, 1) })
            foreach (ushort button in new ushort[] { 1, 2 })
            {
                panel.OpenReplyMenu(true);
                Pass(stage);
                stage.Point(at);
                Assert.False(replies.Bounds.Contains(at));
                Assert.True(replies.IsOpen && stage.Put(button));
                Assert.False(replies.IsOpen || panel.Reply1E8.Open7C);
                Assert.Null(stage.Desk.Holder);
                Assert.True(stage.Put(button, 0x1000));
                Pass(stage);
            }
    });

    private static void Heard(EnbChatPanel panel, string name)
    {
        fixed (byte* text = Encoding.Latin1.GetBytes(name + "\0")) panel.HeardFrom(text);
    }

    [InstalledRetailFact]
    public void QuietFramesMakeNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        Heard(both.Panel, "Dax");
        both.Panel.OpenReplyMenu(true);
        both.Panel.SetPrivateChannel("99"u8);
        void Quiet(string what)
        {
            for (int i = 0; i < 5; i++) Pass(both.Stage);
            Assert.False(both.Stage.Chat.Replies.IsOpen, what); // the page has closed it
            both.Panel.OpenReplyMenu(true);
            for (int i = 0; i < 5; i++) Pass(both.Stage);
            Assert.True(both.Dialog.IsOpen && both.Stage.Chat.Replies.IsOpen, what);
            EnbAllocations.None(300, static () => EnbOwnInterface.Draw(null!));
            NextModernChatTests.NoFault();
        }

        both.Panel.Choose("Ignore List"u8);
        Tell(both.Page, s_people);
        both.Page.OnAction(2);
        Quiet("ignored");
        int n = 0;
        both.Stage.Point(both.Dialog.Hits.First(h => h.Part == EnbOwnChatDialog.Row).Bounds.Center);
        void Scrolls()
        {
            both.Stage.Put((ushort)(n++ % 2 == 0 ? 0x101 : 0x102));
            EnbOwnInterface.Draw(null!);
        }
        for (int i = 0; i < 40; i++) Scrolls();
        EnbAllocations.None(300, Scrolls);
        for (int page = 1; page <= 10; page++)
        {
            both.Panel.ClosePage();
            both.Panel.SetNextPage(page);
            Quiet("page " + page);
        }
    });

    [InstalledRetailFact]
    public void AHundredTimesLeaveNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        Heard(both.Panel, "Dax");
        both.Panel.SetPrivateChannel("99"u8);
        (long, int, int) Now() => (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbSurfaceClass.LiveOfThread, both.Stage.Desk.Surface.Textures);
        (long, int, int) first = default;
        for (int i = 0; i < 103; i++)
        {
            both.Panel.OpenReplyMenu(true);
            for (int page = 1; page <= 11; page++)
            {
                if (page == 11) both.Panel.Choose("Ignore List"u8);
                else both.Panel.SetNextPage(page);
                Pass(both.Stage);
                Assert.True(both.Dialog.IsOpen);
                both.Dialog.Close();
                Assert.False(both.Page.Open7C);
                Pass(both.Stage);
                Assert.Null(both.Panel.PageF8);
            }
            both.Stage.Chat.Replies.Close();
            Assert.False(both.Panel.Reply1E8!.Open7C);
            both.Asked.Clear();
            both.Stage.Now += EnbOwnSurface.KeptFor + 1;
            rig.Pass(EnbOwnSurface.KeptFor + 1);
            both.Stage.Desk.Surface.Begin(both.Stage.Desk.Size, 1);
            both.Stage.Desk.Surface.End();
            rig.Assets.Dx8!.SetTexture(0, null);
            if (i == 2) first = Now();
        }
        Assert.Equal(first, Now());
    });
}
