using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Both = EnbNext.Net7.Tests.NextModernSkillsTests.Both;

namespace EnbNext.Net7.Tests;

/// <summary>The factions and the commands of the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernFactions, .ModernCommands).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernFactionsTests : IDisposable
{
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enb-commands-" + Guid.NewGuid().ToString("N"));

    public NextModernFactionsTests()
    {
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        _globals.Dispose();
        EnbOwnWords.Forget();
        Directory.Delete(_folder, true);
    }

    // ---- factions

    private static readonly string[] s_keys = [.. EnbFactionKillReactions.All.SelectMany(r => new[] { r.Affected, r.Killed }).Distinct(), "Nobody", "Freelancer"];

    // The first of a number is listed, and one without a name takes its number; one the client does not know is called by its key.
    private static void Know(Both both, Random random, int place)
    {
        float standing = random.Next(6) switch { 0 => random.Next(-1002, -997), 1 => random.Next(1997, 2003), 2 => random.Next(-20000, 20001), 3 => (float)(random.NextDouble() * 3000 - 1500), 4 => 0, _ => random.Next(-10000, 10001) };
        // Each faction is in the list once.
        string key = random.Next(10) == 0 ? "" : s_keys[random.Next(s_keys.Length)];
        both.Faction(place, Enumerable.Range(0, 32).Any(i => i != place && both.FactionAt(i) == key) ? "" : key, standing, random.Next(26));
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1)]
    [InlineData(1.25, 2)]
    [InlineData(1.5, 3)]
    public void TheFactionsLookAsTodays(double scale, int seed) => NextModernSkillsTests.With(both =>
    {
        both.OpenFactions();
        both.Compare("none");
        // All of the chart, each once.
        for (int i = 0; i < Math.Min(22, s_keys.Length); i++) both.Faction(i, s_keys[i], i * 900 - 9000, 21 - i);
        both.Frame();
        both.Everywhere("the chart");
        var random = new Random(seed);
        for (int round = 0; round < 4; round++)
        {
            for (int i = 0; i < 32; i++) Know(both, random, i);
            string? own = random.Next(3) == 0 ? null : both.FactionAt(random.Next(32));
            both.Belong(own is null ? "" : random.Next(2) == 0 ? own : " " + both.Person.FactionName(own)?.ToUpperInvariant() + " ");
            both.Frame();
            both.Everywhere("round " + round);
            foreach (int place in both.Factions.Hits.Where(h => h.Part == EnbOwnFactions.Row).Select(h => h.Index).ToArray())
            {
                if (both.Factions.Chosen is not null) both.On(both.Factions, EnbOwnCharacterPage.PaneCross);
                both.On(both.Factions, EnbOwnFactions.Row, place);
                Assert.Equal(both.FactionAt(place), both.Factions.Chosen);
                both.Compare("chosen: " + both.Factions.Chosen);
                foreach (var hit in both.Factions.Hits.Where(h => h.Part is EnbOwnFactions.Words_ or EnbOwnCharacterPage.Pane or EnbOwnCharacterPage.PaneCross or EnbOwnWindow.ScrollThumb or EnbOwnWindow.ScrollTrack).ToArray())
                {
                    both.Point(both.Factions, hit.Part, hit.Index);
                    both.Compare($"chosen: {both.Factions.Chosen}, mouse on {hit.Part}");
                }
            }
            both.SameDeeds("looked at all");
        }
        Assert.True(both.Compared > 10000, both.Compared.ToString());
    }, scale);

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameClicksOnTheFactionsDoTheSame() => NextModernSkillsTests.With(both =>
    {
        var random = new Random(7);
        for (int i = 0; i < 32; i++) Know(both, random, i);
        both.OpenFactions();
        int chosen = 0, turned = 0;
        for (int step = 0; step < 500; step++)
        {
            string what = "step " + step;
            if (random.Next(4) == 0) Know(both, random, random.Next(32));
            if (random.Next(20) == 0) both.Belong(both.FactionAt(random.Next(32)));
            both.Frame();
            both.Pair.Point(new(1, 1));
            var hits = both.Factions.Hits.Where(h => h.Part is not (EnbOwnWindow.CloseButton or EnbOwnWindow.Gear or EnbOwnWindow.Body)).ToArray();
            var others = hits.Where(h => h.Part is not (EnbOwnFactions.Row or EnbOwnFactions.Word)).ToArray();
            var hit = others.Length > 0 && random.Next(2) == 0 ? others[random.Next(others.Length)] : hits[random.Next(hits.Length)];
            both.To(both.Factions, hit.Part, hit.Index);
            both.Compare(what);
            if (random.Next(3) == 0)
            {
                int by = random.Next(2) * 2 - 1;
                string? over = both.Factions.Hover.Part == EnbOwnWindow.Nothing ? null : Both.IdOf(both.Factions, both.Factions.Hover.Part, both.Factions.Hover.Index);
                both.Pair.Put((ushort)(by > 0 ? 0x101 : 0x102));
                both.Frame();
                turned++;
            }
            else both.Click((byte)(random.Next(6) == 0 ? 2 : 1));
            if (both.Factions.Chosen is not null) chosen++;
            both.SameDeeds(what);
            both.Compare(what + " done");
        }
        Assert.True(chosen > 100 && turned > 100, $"{chosen} {turned}");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherFactionUnderAHeldButtonIsNotChosen() => NextModernSkillsTests.With(both =>
    {
        both.Faction(3, "PW", 10, 0);
        both.OpenFactions();
        both.Point(both.Factions, EnbOwnFactions.Row, 3);
        both.Pair.Press(1);
        both.Faction(3, "TW", 10, 0);
        both.Frame();
        both.Pair.Put(1, 0x1000);
        Assert.Null(both.Factions.Chosen);
        both.Frame();
        both.On(both.Factions, EnbOwnFactions.Row, 3);
        Assert.Equal("TW", both.Factions.Chosen);
        // Gone, and what stood beside the list goes with it.
        both.Pair.Point(new(1, 1));
        both.Faction(3, "", 0, 0);
        both.Pair.Frame();
        Assert.Null(both.Factions.Chosen);
        Assert.DoesNotContain(both.Factions.Hits, h => h.Part == EnbOwnCharacterPage.Pane);
    });

    // The server says it by its name or by its key.
    [InstalledRetailFact(windowsOnly: true)]
    public void HisOwnStandsFirst() => NextModernSkillsTests.With(both =>
    {
        both.Faction(3, "PW", 10, 0);
        both.Faction(4, "TW", 10, 1);
        both.OpenFactions();
        string name = both.Person.FactionName("TW")!;
        Assert.NotEqual("TW", name);
        foreach (var (own, frames) in new[] { (name, 2), ("tw", 2), (" " + name.ToUpperInvariant() + " ", 2), ("Somebody", 1), ("", 1) })
        {
            both.Belong(own);
            both.Frame();
            Assert.Equal(frames, both.Factions.Elements.OfType<EnbOwnFrame>().Count(f => f.Kind == EnbOwnFrameKind.Info));
            both.Compare("his own: " + own);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheTextOfAnotherBeginsAtItsTop() => NextModernSkillsTests.With(both =>
    {
        for (int i = 0; i < 22; i++) both.Faction(i, s_keys[i], 10, i);
        both.OpenFactions();
        // Those whose text is longer than its place.
        var bars = new List<int>();
        for (int i = 0; i < 22; i++)
        {
            both.Factions.Choose(s_keys[i]);
            both.Pair.Frame();
            if (both.Factions.Hits.Any(h => h.Part == EnbOwnWindow.ScrollThumb)) bars.Add(i);
        }
        Assert.True(bars.Count >= 2, string.Join(',', bars));
        both.Person.Toggle(both.Factions);
        both.Person.Toggle(both.Factions);
        both.Frame();
        // The wheel turns the text for the line under the mouse too, once the mouse has gone to it.
        both.Point(both.Factions, EnbOwnFactions.Row, bars[0]);
        both.To(both.Factions, EnbOwnFactions.Words_, 0);
        double top = both.Factions.Hits.Single(h => h.Part == EnbOwnWindow.ScrollThumb).Bounds.Y;
        both.Pair.Put(0x102);
        both.Pair.Frame();
        Assert.True(both.Factions.Hits.Single(h => h.Part == EnbOwnWindow.ScrollThumb).Bounds.Y > top);
        Assert.Null(both.Factions.Chosen);
        both.On(both.Factions, EnbOwnFactions.Row, bars[0]);
        for (int i = 0; i < 2; i++)
        {
            both.Point(both.Factions, EnbOwnFactions.Words_);
            both.Pair.Put(0x102);
            both.Frame();
            both.Compare("scrolled " + i);
        }
        both.Point(both.Factions, EnbOwnFactions.Row, bars[1]);
        both.Compare("another one");
        both.Pair.Point(new(1, 1));
        both.Compare("the chosen one again");
    }, 1.5);

    // Today the text goes as soon as the mouse leaves the line, though it stands there for the mouse to come to it.
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMouseGoesFromALineToItsText() => NextModernSkillsTests.With(both =>
    {
        both.Faction(3, "PW", 10, 0);
        both.Faction(4, "TW", 10, 1);
        both.OpenFactions();
        both.Point(both.Factions, EnbOwnFactions.Row, 3);
        foreach (int part in new[] { EnbOwnFactions.Words_, EnbOwnCharacterPage.PaneCross, EnbOwnCharacterPage.Pane })
        {
            both.To(both.Factions, part, 0);
            Assert.Equal(part, both.Factions.Hover.Part);
        }
        Assert.Null(both.Factions.Chosen);
        both.Pair.Point(new(1, 1));
        Assert.DoesNotContain(both.Factions.Hits, h => h.Part == EnbOwnCharacterPage.Pane);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientOpensThemAndTheTargetShowsIts() => NextModernSkillsTests.With(both =>
    {
        both.Faction(3, "PW", 10, 0);
        both.Faction(4, "TW", 10, 1);
        both.World.Triggers.Clear();
        both.Pair.Sounds.Clear();
        both.Person.Toggle(both.Factions);
        both.Frame();
        Assert.True(both.Factions.IsOpen);
        both.Person.Toggle(both.Factions);
        both.Frame();
        Assert.False(both.Factions.IsOpen);
        Assert.Equal([2, 6, 3], both.World.Triggers); // the third page of the window of the character
        // By the key a ship has, whatever its letters, or by one that is called the same; not one that is not in the list.
        foreach (string key in new[] { "PW", "tw", "GC", "", "nothing" })
        {
            NextFixed.Is(both.Person.FactionName(key));
            bool shown = both.Person.ShowFaction(key);
            NextFixed.Is(shown);
            both.Frame();
            if (shown) both.Compare("shown: " + key);
        }
        Assert.Equal("TW", both.Factions.Chosen);
        Assert.Equal(["TextClick03.wav", "TextClick03.wav", "TextClick03.wav", "TextClick03.wav"], both.Pair.Sounds);
        for (int step = 0; step < 2; step++)
        {
            Assert.True(both.Pair.Put(0x1B));
            both.Frame();
            both.Compare("Escape " + step);
        }
        Assert.False(both.Factions.IsOpen);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameOfTheFactionsMakesNothingAndNothingIsLeft() => NextModernSkillsTests.With(both =>
    {
        for (int i = 0; i < 22; i++) both.Faction(i, s_keys[i], i * 900 - 9000, i);
        both.Belong(s_keys[4]);
        both.OpenFactions();
        void Quiet()
        {
            both.Pair.Desk.Step();
            EnbOwnInterface.Draw(both.Pair.View);
        }

        foreach (bool chosen in new[] { false, true })
        {
            both.Point(both.Factions, EnbOwnFactions.Row, 6);
            if (chosen) both.Click();
            for (int i = 0; i < 300; i++) Quiet();
            int layouts = both.Factions.Layouts;
            EnbAllocations.None(300, Quiet);
            Assert.Equal(layouts, both.Factions.Layouts);
        }
        NextModernChatTests.NoFault();
        both.Person.Toggle(both.Factions);
        uint heap = 0;
        for (int i = 0; i < 100; i++)
        {
            both.Person.Toggle(both.Factions);
            both.Pair.Frame();
            both.Factions.Choose("PW");
            both.Pair.Frame();
            Assert.True(both.Factions.IsOpen && both.Factions.Hits.Any(h => h.Part == EnbOwnCharacterPage.Pane));
            both.Person.Toggle(both.Factions);
            both.Pair.Frame();
            Assert.False(both.Factions.IsOpen);
            if (i == 5) heap = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }
        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    });

    // ---- commands

    /// <summary>The earlier client's windows, and the ported client with its chat.</summary>
    private sealed class Chats : IDisposable
    {
        public readonly NextModernSocialTests.Pair Pair;
        public readonly List<string> Sounds = [];
        public int Compared;

        public Chats(EnbInstalledInterfaceRig rig, string folder, double scale)
        {
            Pair = new(rig, folder, scale);
            Desk.Sound = Sounds.Add;
        }

        public void Dispose() => Pair.Dispose();
        public NextModernChatTests.Stage Stage => Pair.Stage;
        public EnbOwnDesk Desk => Pair.Stage.Desk;
        public EnbOwnCommands Window => Pair.Stage.Chat.Commands;

        public static string IdOf(EnbOwnWindow window, int part, int index) => part switch
        {
            EnbOwnWindow.Body => "mcommand/frame",
            EnbOwnWindow.CloseButton => "mcommand/close",
            EnbOwnWindow.Line => "mcommand/search",
            EnbOwnWindow.ScrollTrack => "mcommand/list/scrollTrack",
            EnbOwnWindow.ScrollThumb => "mcommand/list/scrollThumb",
            EnbOwnPage.ListPart => "mcommand/list",
            EnbOwnCommands.Row => "mcommand/row/" + index,
            EnbOwnCommands.Pane => "mcommand/detail",
            EnbOwnCommands.PaneCross => "mcommand/detail/close",
            EnbOwnCommands.Chat => "mcommand/detail/chat",
            _ => $"?{part}",
        };

        public void Frame()
        {
            NextModernSocialTests.Pass(Stage);
        }

        public void Open()
        {
            Window.Show();
            Frame();
            Frame();
            Assert.True(Window.IsOpen);
        }

        public void Compare(string what) => Compared += NextModernSame.Compare(Desk, Window.IsOpen ? [Window] : [], what);

        public void Point(int part, int index = 0)
        {
            Stage.Point(new(1, 1));
            Frame();
            var hit = Window.Hits.Last(h => (h.Part, h.Index) == (part, index));
            Stage.Point(new(hit.Bounds.X + Math.Min(3, hit.Bounds.Width / 2), hit.Bounds.Y + Math.Min(3, hit.Bounds.Height / 2)));
            Frame();
        }

        public void Click(bool right = false)
        {
            var (part, index) = Window.Hover;
            string id = IdOf(Window, part, index);
            ushort key = (ushort)(right ? 2 : 1);
            Assert.True(Stage.Put(key));
            Assert.True(Stage.Put(key, 0x1000));
            Frame();
        }

        public void Wheel(int by)
        {
            string id = IdOf(Window, Window.Hover.Part, Window.Hover.Index);
            Stage.Put((ushort)(by > 0 ? 0x101 : 0x102));
            Frame();
            Frame(); // the mouse is on another line now
        }

        public void Type(string text)
        {
            foreach (char letter in text) Assert.True(Stage.Put(char.ToUpperInvariant(letter)));
            Frame();
        }

        public void SameSounds(string what)
        {
            NextFixed.Is(what, Sounds.ToArray());
            Sounds.Clear();
        }

        /// <summary>What stands in the line of the client's chat; null: nobody types.</summary>
        public string? Line
        {
            get
            {
                if (Pair.Panel.Input140 is not { Active3C: true } line) return null;
                byte* text = stackalloc byte[0x100];
                line.GetText(text, 0x100, null, null);
                return Encoding.Latin1.GetString(EnbGadget.TextOf(text));
            }
        }
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void TheCommandsLookAsTodays(double scale) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Chats(rig, _folder, scale);
        both.Open();
        both.Compare("opened");
        foreach (var (part, index) in both.Window.Hits.Select(h => (h.Part, h.Index)).ToArray())
        {
            both.Point(part, index);
            both.Compare("mouse on " + Chats.IdOf(both.Window, part, index));
        }
        // Each command beside the list, down to the last one.
        var seen = new HashSet<int>();
        for (int turn = 0; turn < 60; turn++)
        {
            foreach (int index in both.Window.Hits.Where(h => h.Part == EnbOwnCommands.Row).Select(h => h.Index).ToArray())
            {
                if (!seen.Add(index)) continue;
                if (both.Window.Chosen >= 0)
                {
                    both.Point(EnbOwnCommands.PaneCross);
                    both.Click();
                }
                both.Point(EnbOwnCommands.Row, index);
                both.Click();
                Assert.Equal(index, both.Window.Chosen);
                both.Compare("beside: " + index);
                both.Point(EnbOwnCommands.Chat);
                both.Compare("beside: " + index + ", mouse on the button");
            }
            if (seen.Count == both.Window.Count) break;
            if (both.Window.Chosen >= 0)
            {
                both.Point(EnbOwnCommands.PaneCross);
                both.Click();
            }
            both.Point(EnbOwnPage.ListPart);
            both.Wheel(-1);
        }
        Assert.True(seen.Count == both.Window.Count && seen.Count > 50, $"{seen.Count} {both.Window.Count}");
        both.SameSounds("looked at all");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameClicksOnTheCommandsDoTheSame() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Chats(rig, _folder, 1);
        both.Open();
        both.SameSounds("opened");
        var random = new Random(12);
        int chosen = 0, typed = 0, chatted = 0;
        for (int step = 0; step < 400; step++)
        {
            string what = "step " + step;
            var hits = both.Window.Hits.Where(h => h.Part is not (EnbOwnWindow.CloseButton or EnbOwnWindow.Gear or EnbOwnWindow.ScrollThumb or EnbOwnWindow.ScrollTrack or EnbOwnWindow.ClearLine)).ToArray();
            var others = hits.Where(h => h.Part != EnbOwnCommands.Row).ToArray();
            var hit = random.Next(2) == 0 ? others[random.Next(others.Length)] : hits[random.Next(hits.Length)];
            both.Point(hit.Part, hit.Index);
            both.Compare(what);
            switch (random.Next(4))
            {
                case 0: both.Wheel(random.Next(2) * 2 - 1); break;
                case 1 when both.Desk.Typing is not null:
                    if (random.Next(3) == 0) Assert.True(both.Stage.Put(8));
                    else both.Type(((string[])["a", "group", "x", "/", "e"])[random.Next(5)]);
                    both.Frame();
                    typed++;
                    break;
                default: both.Click(random.Next(6) == 0); break;
            }
            if (both.Line is { } line)
            {
                NextFixed.Is(line);
                chatted++;
                Assert.False(both.Stage.Put(0x1B)); // the player takes it back: Escape is for that line, and not for the window
                both.Pair.Panel.Input140!.SetActive(false);
                both.Frame();
                Assert.Null(both.Line);
            }
            if (both.Window.Chosen >= 0) chosen++;
            both.SameSounds(what);
            both.Compare(what + " done");
        }
        Assert.True(chosen > 80 && typed > 5 && chatted > 5, $"{chosen} {typed} {chatted}");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ALetterShowsTheListFromItsTopAndACommandTakesThePlaceOfWhatWasTyped() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Chats(rig, _folder, 1);
        both.Open();
        for (int i = 0; i < 3; i++)
        {
            both.Point(EnbOwnPage.ListPart);
            both.Wheel(-1);
        }
        both.Compare("turned");
        int first = both.Window.Hits.First(h => h.Part == EnbOwnCommands.Row).Index;
        Assert.True(first > 3, first.ToString());
        // Opened again it begins at the top.
        both.Window.Close();
        both.Frame();
        both.Open();
        both.Compare("opened again");
        Assert.Equal(0, both.Window.Hits.First(h => h.Part == EnbOwnCommands.Row).Index);
        // A page with either button.
        foreach (ushort button in new ushort[] { 1, 2 })
        {
            first = both.Window.Hits.First(h => h.Part == EnbOwnCommands.Row).Index;
            var track = both.Window.Hits.Last(h => h.Part == EnbOwnWindow.ScrollTrack).Bounds;
            both.Stage.Point(new(track.Center.X, track.Bottom - 2));
            both.Frame();
            Assert.True(both.Stage.Put(button) && both.Stage.Put(button, 0x1000));
            both.Frame();
            Assert.True(both.Window.Hits.First(h => h.Part == EnbOwnCommands.Row).Index > first, "button " + button);
        }
        both.Point(EnbOwnWindow.Line);
        both.Click();
        both.Type("e");
        both.Frame();
        both.Compare("a letter");
        both.Point(EnbOwnCommands.Row, both.Window.Hits.First(h => h.Part == EnbOwnCommands.Row).Index);
        both.Click();
        string? was = null;
        for (int i = 0; i < 2; i++)
        {
            both.Point(EnbOwnCommands.Chat);
            both.Click();
            was ??= both.Line;
            Assert.False(string.IsNullOrEmpty(was));
            Assert.Equal(was, both.Line);
            NextFixed.Is(was);
            fixed (byte* more = "and more\0"u8) both.Pair.Panel.Input140!.Text30->InsertText(more);
            Assert.NotEqual(was, both.Line);
        }
        both.Pair.Panel.Input140!.SetActive(false);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientsOwnWindowOfTheCommandsOpensIt() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Chats(rig, _folder, 1);
        both.Pair.Panel.Choose("Commands"u8); // the menu of the ported chat
        both.Frame();
        both.Frame();
        Assert.True(both.Window.IsOpen);
        Assert.Null(both.Pair.Panel.PageF8);
        // It stays beside another page of the chat.
        both.Pair.Panel.Choose("Friends List"u8);
        both.Frame();
        Assert.True(both.Window.IsOpen && both.Pair.Social.Friends.IsOpen);
        both.Pair.Social.Friends.Close();
        // Escape: the text, the pane, the window.
        both.Point(EnbOwnWindow.Line);
        Assert.True(both.Stage.Put(1) && both.Stage.Put(1, 0x1000));
        Assert.True(both.Stage.Put('G'));
        Assert.Equal("g", both.Window.SearchText);
        both.Frame();
        both.Point(EnbOwnWindow.ClearLine);
        Assert.True(both.Stage.Put(1) && both.Stage.Put(1, 0x1000));
        Assert.Equal(("", false), (both.Window.SearchText, both.Desk.Typing is null));
        Assert.True(both.Stage.Put('G'));
        Assert.Equal("g", both.Window.SearchText);
        Assert.True(both.Stage.Put(0x1B));
        Assert.Equal(("", true), (both.Window.SearchText, both.Desk.Typing is null));
        both.Frame();
        both.Point(EnbOwnCommands.Row, 3);
        Assert.True(both.Stage.Put(1) && both.Stage.Put(1, 0x1000));
        Assert.Equal(3, both.Window.Chosen);
        Assert.True(both.Stage.Put(0x1B));
        Assert.Equal((-1, true), (both.Window.Chosen, both.Window.IsOpen));
        Assert.True(both.Stage.Put(0x1B));
        Assert.False(both.Window.IsOpen);
        // The chat of the Modern UI goes, and it with it.
        both.Window.Show();
        both.Frame();
        Assert.True(both.Window.IsOpen);
        both.Stage.Chat.Close();
        Assert.False(both.Window.IsOpen);
        both.Stage.Chat.Open();
        both.Frame();
        Assert.False(both.Window.IsOpen);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameOfTheCommandsMakesNothingAndNothingIsLeft() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Chats(rig, _folder, 1);
        both.Open();
        both.Point(EnbOwnCommands.Row, 3);
        both.Click();
        both.Point(EnbOwnCommands.Row, 4);
        void Quiet()
        {
            both.Window.Follow();
            EnbOwnInterface.Draw(null!);
        }
        for (int i = 0; i < 300; i++) Quiet();
        int layouts = both.Window.Layouts;
        EnbAllocations.None(300, Quiet);
        Assert.Equal(layouts, both.Window.Layouts);
        NextModernChatTests.NoFault();
        uint heap = 0;
        for (int i = 0; i < 100; i++)
        {
            both.Window.Close();
            NextModernSocialTests.Pass(both.Stage);
            Assert.False(both.Window.IsOpen);
            both.Window.Show();
            NextModernSocialTests.Pass(both.Stage);
            NextModernSocialTests.Pass(both.Stage);
            Assert.True(both.Window.IsOpen && both.Window.Chosen == -1);
            if (i == 5) heap = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }
        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    });
}
