using System.Text;
using EnbNext.RetailRender.Tests;
using Pair = EnbNext.Net7.Tests.NextModernChatDialogTests.Pair;

namespace EnbNext.Net7.Tests;

/// <summary>Which channels and messages are heard, in the look of the Modern UI over the client's own pages, beside the earlier client's (EnbChatUi.ModernDialogs: ModernChannels, ModernMessages): the same rows, texts, colours and places, and the same clicks change the
/// same options and ask the server the same.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernChatFilterTests : IDisposable
{
    private readonly NextModernChatDialogTests _globals = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-own-filters-" + Guid.NewGuid().ToString("N"));

    public NextModernChatFilterTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        _globals.Dispose();
        Directory.Delete(_folder, true);
    }

    private static void Pass(Pair both) => NextModernChatDialogTests.Pass(both.Stage);

    private static readonly string?[] s_channels =
    [
        "Channel_Broadcast", "Channel_General", "Channel_Explorers", "Channel_Private", "Channel_OOC", "Channel_Warriors", "Channel_Group", "Channel_Market", "Channel_Traders", "Channel_Guild", "Channel_Newbie", "Channel_Sentinels",
        "Channel_Local", "Channel_Terran", "Channel_Defenders", null, "Channel_Jenquai", "Channel_Enforcers", null, "Channel_Progen", null,
    ];
    private static readonly string[] s_messages = ["Chat_Tell", "Chat_NPC", "Chat_Tips", "Chat_Status_IC", "Chat_Warnings", "Chat_Errors_IC", "Chat_Attention"];

    private static byte* Option(Pair both, string name) => &both.Stage.Panel.Client.Options!.FindBoolean(Encoding.ASCII.GetBytes(name))->Value;

    /// <summary>What is kept: the options by name, and the kinds of lines that are not shown.</summary>
    private static readonly Dictionary<string, int> s_kinds = new()
    {
        ["Channel_Broadcast"] = 2, ["Channel_Private"] = 13, ["Channel_Group"] = 4, ["Channel_Guild"] = 8, ["Channel_Local"] = 7,
        ["Chat_Tell"] = 3, ["Chat_NPC"] = 5, ["Chat_Tips"] = 6, ["Chat_Status_IC"] = 0, ["Chat_Warnings"] = 21, ["Chat_Errors_IC"] = 17, ["Chat_Attention"] = 22,
    };

    private static void Hears(Pair both, string name, bool on)
    {
        *Option(both, name) = on ? (byte)1 : (byte)0;
        if (!s_kinds.TryGetValue(name, out int kind)) return;
    }

    private static string Heard(Pair both, string name) => $"{name} {*Option(both, name)}";

    private static void Same(Pair both, string what)
    {
        foreach (string? name in s_channels.Concat(s_messages)) if (name is not null) NextFixed.Is((what, Heard(both, name)));
        both.SameRequests(what);
    }

    private static void Open(Pair both, bool messages)
    {
        both.Panel.Choose(messages ? "Set Messages"u8 : "Set Channels"u8);
        Pass(both);
        both.Point(new(1, 1));
        both.Compare("opened");
    }

    /// <summary>Played by lot: what is heard at first, the switches, the ways out.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, 1, 1)]
    [InlineData(false, 1.25, 2)]
    [InlineData(true, 1, 3)]
    [InlineData(true, 1.5, 4)]
    public void TheSwitchesAreAsToday(bool messages, double scale, int seed) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, scale);
        var random = new Random(seed);
        string[] names = messages ? s_messages : [.. s_channels.OfType<string>()];
        foreach (string? name in s_channels.Concat(s_messages)) if (name is not null) Hears(both, name, random.Next(2) == 0);
        Assert.False(both.Dialog.IsOpen);
        var ways = new Dictionary<string, int>();
        int asked = 0;
        for (int round = 0; round < 24; round++)
        {
            Open(both, messages);
            var page = Assert.IsAssignableFrom<EnbOptionSwitchWindow>(both.Panel.PageF8);
            Assert.True(EnbOwnInterface.Replaces(page.Key));
            Assert.Equal(names.Length + 4, both.Dialog.Hits.Count); // the switches, OK, Cancel, the cross and the window
            // Each lights up, and turns by itself. At first all of them, then some.
            foreach (var hit in both.Dialog.Hits.Where(h => h.Part == EnbOwnChatDialog.Switch).ToArray())
            {
                if (round > 0 && random.Next(3) != 0) continue;
                both.Point(new(1, 1));
                both.Point(hit.Bounds.Center);
                both.Compare($"mouse on {hit.Index}");
                bool before = page.Switch(hit.Index)!.On64;
                both.Stage.Panel.Sounds.Clear();
                both.Click(both.Id(hit.Part, hit.Index)!, right: random.Next(5) == 0 && round > 0);
                both.Compare($"clicked {hit.Index}");
                if (round == 0) Assert.Equal((!before, 1), (page.Switch(hit.Index)!.On64, both.Stage.Panel.Sounds.Count(s => s.StartsWith("fontclick"))));
            }
            Same(both, "nothing is changed yet");
            if (random.Next(3) == 0)
            {
                // The client itself turns one: it is seen in the next frame.
                var one = both.Dialog.Hits.First(h => h.Part == EnbOwnChatDialog.Switch).Index;
                page.Switch(one)!.SetOn(!page.Switch(one)!.On64);
                Pass(both);
                both.Point(new(1, 1));
                both.Compare("turned by the client");
            }
            int way = round < 4 ? round : random.Next(4);
            both.Point(new(1, 1));
            switch (way)
            {
                case 0 or 3: both.On(EnbOwnChatDialog.Press, EnbOptionSwitchWindow.Ok); break;
                case 1: both.On(EnbOwnChatDialog.Press, EnbOptionSwitchWindow.Cancel); break;
                default: both.On(EnbOwnWindow.CloseButton); break;
            }
            ways[way.ToString()] = 1;
            Assert.False(both.Dialog.IsOpen || page.Open7C);
            Assert.Null(both.Panel.PageF8);
            Assert.Equal(0, both.Panel.NextPage108); // it does not go to the menu of the options
            asked += both.Asked.Count;
            Same(both, $"round {round}, way {way}");
        }
        Assert.True(ways.Count == 4 && both.Compared > 2000 && (asked > 10) == !messages, $"{ways.Count} {both.Compared} {asked}");
    });

    /// <summary>The page that comes from the menu of the options looks the same; that of the cameras is the client's own.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePageOfTheOptionsLooksTheSame() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        foreach (string name in s_messages) Hears(both, name, name.Length % 2 == 0);
        both.Panel.SetNextOptionsPage(3);
        Pass(both);
        both.Asked.Clear(); // the windows of the player go
        both.Point(new(1, 1));
        both.Compare("from the options");
        var page = both.Panel.Page104!;
        Assert.True(both.Panel.PageF8 is null && EnbOwnInterface.Replaces(page.Key));
        both.On(EnbOwnChatDialog.Switch, 2);
        both.Compare("a click");

        // One of the chat's comes over it; then this one is seen again.
        both.Panel.Choose("Ignore List"u8);
        both.Stage.Panel.Frame();
        Pass(both);
        Assert.True(both.Dialog.IsOpen && EnbOwnInterface.Replaces(both.Panel.PageF8!.Key) && !EnbOwnInterface.Replaces(page.Key));
        both.Dialog.Close();
        Pass(both);
        both.Point(new(1, 1));
        both.Compare("again");
        Assert.True(EnbOwnInterface.Replaces(page.Key));
        both.On(EnbOwnChatDialog.Press, EnbOptionSwitchWindow.Ok);
        both.Asked.Clear();
        foreach (string name in s_messages) NextFixed.Is(Heard(both, name));

        // Its "Cancel" and "OK" lead to the menu, which is the client's own, and so are the cameras.
        both.Panel.SetNextOptionsPage(0);
        both.Panel.CloseOptionsPage();
        both.Panel.SetNextOptionsPage(4);
        Pass(both);
        Assert.True(both.Panel.Page104 is EnbOptionMessagesWindow { What: EnbOptionMessagesWindow.Cameras, Open7C: true });
        Assert.False(both.Dialog.IsOpen || EnbOwnInterface.Replaces(both.Panel.Page104!.Key));
    });

    /// <summary>A switch that is held while the other page comes is not turned there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ASwitchHeldWhileTheOtherPageComesTurnsNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        foreach (bool messages in new[] { false, true })
        {
            both.Panel.Choose(messages ? "Set Messages"u8 : "Set Channels"u8);
            Pass(both);
            both.Stage.Point(both.Dialog.Hits.Single(h => h.Part == EnbOwnChatDialog.Switch && h.Index == 4).Bounds.Center);
            Assert.True(both.Stage.Put(1));
            both.Panel.Choose(messages ? "Set Channels"u8 : "Set Messages"u8);
            Pass(both);
            var page = (EnbOptionSwitchWindow)both.Page;
            var on = Enumerable.Range(0, page.Places).Select(i => page.Switch(i)!.On64).ToArray();
            both.Stage.Point(both.Dialog.Hits.Single(h => h.Part == EnbOwnChatDialog.Switch && h.Index == 4).Bounds.Center);
            both.Stage.Put(1, 0x1000);
            Assert.Equal(on, Enumerable.Range(0, page.Places).Select(i => page.Switch(i)!.On64));
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheyMakeNothingInAQuietFrameAndLeaveNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        foreach (bool messages in new[] { false, true })
        {
            both.Panel.Choose(messages ? "Set Messages"u8 : "Set Channels"u8);
            Pass(both);
            void Quietly()
            {
                both.Stage.Now += 20;
                EnbOwnInterface.Draw(null!);
            }
            for (int i = 0; i < 1500; i++) Quietly();
            int laid = both.Dialog.Layouts;
            EnbAllocations.None(300, Quietly);
            NextModernChatTests.NoFault();
            Assert.Equal(laid, both.Dialog.Layouts);
        }
        both.Panel.ClosePage();
        Pass(both);
        var open = new List<int>();
        for (int i = 0; i < 100; i++)
        {
            both.Panel.Choose(i % 2 == 0 ? "Set Messages"u8 : "Set Channels"u8);
            Pass(both);
            Assert.True(both.Dialog.IsOpen);
            both.Dialog.Close();
            Pass(both);
            Assert.True(!both.Dialog.IsOpen && both.Panel.PageF8 is null);
            open.Add(both.Dialog.Elements.Count());
        }
        Assert.Equal(2, open.Distinct().Count()); // each page has its own number of elements, and it does not grow
    });
}
