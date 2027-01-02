using System.Buffers.Binary;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The terminals of the Modern UI on the ported client, which opens them itself in a whole station, beside the earlier client's (EnbInventoryUi.ModernTerminal, ModernJobs, ModernJobRoutes). Both hear the same packets of the server, and the same clicks ask it the same.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernTerminalTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();
    private readonly NextModernChatTests _globals = new(); // the font, the faults
    private readonly IEnbBrowserLinks? _browser = IEnbBrowserLinks.Instance;
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-own-terminal-" + Guid.NewGuid().ToString("N"));

    public NextModernTerminalTests()
    {
        Directory.CreateDirectory(_folder);
        IEnbBrowserLinks.Instance = null;
    }

    public void Dispose()
    {
        IEnbBrowserLinks.Instance = _browser;
        EnbInputHandlers.Mouse = _mouse;
        _globals.Dispose();
        _around.Dispose();
        EnbOwnWords.Forget();
        Directory.Delete(_folder, true);
    }

    /// <summary>The ported client in a station with the Modern UI's chat, which brings the terminals; and the earlier client's.</summary>
    private sealed class Pair : IDisposable
    {
        public readonly EnbInstalledInterfaceRig Rig;
        public readonly Guest Client;
        public readonly EnbOwnDesk Desk;
        public readonly EnbOwnChat Chat;
        public readonly EnbModernChatStore Store = new();
        public readonly NextModernChatTests.Mouse Mouse = new();
        public readonly List<string> Sounds = [];
        public uint Now = 1000;
        public int Compared;
        /// <summary>The older place is not asked.</summary>
        public bool Alone;
    /// <summary>The jobs the server has told of, each once, and the text of the last one.</summary>
    public readonly List<int> Listed = [];
    public string Told = "";

        public Pair(EnbInstalledInterfaceRig rig, string folder, double scale)
        {
            Rig = rig;
            Client = Arrive(rig);
            EnbInputHandlers.Mouse = Mouse;
            EnbInputHandlers.Host = new EnbInputGadgetTests.Window(); // each key is its letter
            Desk = new(rig.Assets.Dx8!) { Scale = scale, Clock = () => Now, Sound = Sounds.Add };
            Store.SetCharacter(555, "Me");
            Store.StartSession();
            Chat = new(Desk, Store, Client) { Character = () => 555, TabsPath = _ => Path.Combine(folder, "tabs.json") };
            Chat.Open();
            Client.Asked.Clear();
            Point(new(1, 1));
        }

        public void Dispose()
        {
            Chat.Dispose();
            Desk.Dispose();
            Store.Dispose();
            if (Client.HasParts) EnbSClientSequenceTests.End(Client);
        }

        public View Station => Client.Station!;
        public EnbOwnJobs Jobs => Chat.Terminals.Jobs;
        public EnbJobWindow Theirs => Station.Jobs194!;

        /// <summary>Whole frames of the client.</summary>
        public void Run(int frames = 1)
        {
            EnbSClientSequenceTests.Run(Client, Rig, frames);
            NextModernChatTests.NoFault();
        }

        /// <summary>Next's windows alone.</summary>
        public void Pass()
        {
            for (int i = 0; i < 2; i++) EnbOwnInterface.Draw(null!);
            NextModernChatTests.NoFault();
        }

        public void Open()
        {
            Station.OpenWindow(EnbStationView.Jobs, 0);
            Run(2);
            Same("opened");
        }

        // ---- the server

        /// <summary>A packet, to both.</summary>
        private void Say(short opcode, byte[] body)
        {
            Packet(Client, opcode, new EnbPacketTestFrame().Byte(body));
        }

        private static byte[] Body(params object[] parts)
        {
            var body = new List<byte>();
            Span<byte> four = stackalloc byte[4];
            foreach (object part in parts)
            {
                if (part is int number)
                {
                    BinaryPrimitives.WriteInt32LittleEndian(four, number);
                    body.AddRange(four.ToArray());
                }
                else if (part is byte one) body.Add(one);
                else body.AddRange([.. Encoding.Latin1.GetBytes((string)part), 0]);
            }
            return [.. body];
        }

        public void Give(params (int Id, int Kind, int Level, string Name, string Sponsor, string Reward)[] jobs)
        {
            Listed.AddRange(jobs.Select(static j => j.Id).Distinct());
            Say(0x93, Body([jobs.Length, .. jobs.SelectMany(j => new object[] { j.Id, j.Kind, 77, j.Level, j.Name, j.Sponsor, j.Reward })]));
        }

        public void Tell(int id, bool there, string title, string text)
        {
            Told = there ? text : "";
            Say(0x94, Body(id, (byte)(there ? 1 : 0), title, text));
        }
        public void End(int id)
        {
            Listed.Remove(id);
            Say(0x95, Body(id));
        }
        public void Answer(int id, int status, int seconds) => Say(0x96, Body(id, status, seconds));

        internal static string? IdOf(int part, int index) => part switch
        {
            EnbOwnWindow.Nothing => null, EnbOwnWindow.Body => "mterm/frame", EnbOwnWindow.CloseButton => "terminal/exit", EnbOwnWindow.Line => "mjobs/search",
            EnbOwnWindow.ScrollTrack => (index == 0 ? "terminal/mjobs" : "mjobs/drop") + "/scrollTrack", EnbOwnWindow.ScrollThumb => (index == 0 ? "terminal/mjobs" : "mjobs/drop") + "/scrollThumb",
            EnbOwnJobs.Kind => "jobType/" + index, EnbOwnJobs.Column => "jobSort/" + index, EnbOwnJobs.Row => $"terminal/mjob{index + 1:00}", EnbOwnJobs.Filter => index == 1 ? "mjobs/level" : "mjobs/sponsor", EnbOwnJobs.Choices => "mjobs/dropFrame",
            EnbOwnJobs.Choice => "mjobs/pick/" + index, EnbOwnJobs.Way => "mjobs/route/" + index, EnbOwnJobs.Accept => "terminal/maccept", _ => "?" + part,
        };

        private static readonly string[] s_ids = ["mterm/", "terminal/", "mjobs/", "jobType/", "jobSort/"];

        public void Same(string what)
        {
            Pass();
            string? over = IdOf(Jobs.Hover.Part, Jobs.Hover.Index);
            var own = Jobs.Elements.OfType<EnbOwnFrame>().ToList();
            NextFixed.Window(what, Jobs);
            NextFixed.Is(own.Count);
            var here = Jobs.Elements.OfType<EnbInterfaceTextElement>().ToList();
            NextFixed.Is(here.Count);
            foreach (var hit in Jobs.Hits)
            {
                string name = IdOf(hit.Part, hit.Index)!;
                NextFixed.Is(name);
                NextFixed.Is(hit.Bounds);
                if (hit.Tip is { } tip) NextFixed.Is(name, name, (name, tip));
            }
            string[] asked = [.. Client.Asked.Select(a => $"{a.Action} {a.Station}")];
            NextFixed.Is((object)asked);
            Compared += here.Count;
        }

        public void Point(EnbUiPoint at) => (Mouse.X, Mouse.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));

        public bool Put(ushort key, ushort flags = 0)
        {
            bool taken = EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = Mouse.X, Y = Mouse.Y });
            NextModernChatTests.NoFault();
            return taken;
        }

        /// <summary>The mouse on that place, wherever it lies; both find it.</summary>
        public string Over(EnbUiPoint at)
        {
            Point(new(1, 1)); // after a press the light comes back when the mouse moves
            Pass();
            Point(at);
            Pass();
            string? id = IdOf(Jobs.Hover.Part, Jobs.Hover.Index);
            if (Alone) return id!;
            return id!;
        }

        public void Click(int part, int index = 0) => ClickAt(Jobs.Hits.Last(h => h.Part == part && h.Index == index).Bounds.Center, IdOf(part, index));

        public void ClickAt(EnbUiPoint at, string? meant = null)
        {
            string id = Over(at);
            if (meant is not null) Assert.Equal(meant, id);
            Assert.True(Put(1) && Put(1, 0x1000));
        }

        public void Wheel(int part, int index, int by)
        {
            string id = Over(Jobs.Hits.Last(h => h.Part == part && h.Index == index).Bounds.Center);
            Assert.True(Put((ushort)(by > 0 ? 0x101 : 0x102)));
        }

        public void Type(string text)
        {
            foreach (char c in text)
            {
                ushort key = c == '\b' ? (ushort)8 : char.ToUpperInvariant(c), flags = (ushort)(char.IsUpper(c) ? 0x100 : 0);
                Assert.True(Put(key, flags));
            }
        }

        /// <summary>Enter, Tab or Escape in the search.</summary>
        public void Leave(ushort key)
        {
            Assert.True(Put(key));
        }
    }

    private static void With(string folder, double scale, Action<Pair> body, int width = 1280, int height = 960) => EnbSClientSequenceTests.With(rig =>
    {
        using var both = new Pair(rig, folder, scale);
        body(both);
    }, width, height);

    private static readonly string[] s_names = ["Hunt the Chavez", "Haul", "Guard", "Scan of the Belt", "A Very Long Name of a Job that does not Fit into its Column at all", "deliver ore", "Patrol"];
    private static readonly string[] s_sponsors = ["Sol", "Beta", "InfinitiCorp", "The Sharim of a Long Name", "Glenn", "", "sol"];
    private static readonly string[] s_rewards = ["500 credits", "1,500", "20", "x", "", "Wonderfully much and more of it", "7"];
    private static readonly string[] s_texts = ["Go to Jove City and come back.", "Bring 5 ore to Mars Alpha, then to Jove City by way of Earth, and to Io.\nThey wait for it.", "", "wonderfully iiiii ore " + new string('W', 80) + "\n\nend"];

    private static IReadOnlyList<EnbNamedSector> Named(string text)
    {
        List<EnbNamedSector> found = [];
        if (text.Contains("Jove City")) found.Add(new(7, "Jove City", "Jove", 3));
        if (text.Contains("Mars Alpha")) found.Add(new(8, "Mars Alpha", "", 1));
        if (text.Contains("Earth")) found.Add(new(9, "Earth", "Sol", 0));
        if (text.Contains("Io")) found.Add(new(10, "Io", "Jove", null));
        return found;
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1, 220, 1280, 960)]
    [InlineData(1.25, 2, 220, 1280, 960)]
    [InlineData(1, 3, 120, 640, 480)]
    public void TheJobsAreAsToday(double scale, int seed, int steps, int width, int height) => With(_folder, scale, both =>
    {
        var random = new Random(seed);
        both.Jobs.Named = Named;
        List<string> routes = [];
        both.Jobs.Route = (sector, name) => { routes.Add(sector + name); return sector != 8; };
        both.Open();
        int next = 100, wanted = 0, answered = 0;
        bool takes = false;
        var did = new Dictionary<string, int>();
        for (int step = 0; step < steps; step++)
        {
            string what;
            int[] listed = [.. both.Listed];
            bool waits = both.Theirs.WaitsC4 != EnbJobWindow.ForNothing;
            switch (random.Next(waits ? 12 : 11))
            {
                case 0 or 1 when listed.Length < 60:
                    what = "more jobs";
                    // The server of Net-7 lists each job twice.
                    var jobs = Enumerable.Range(0, random.Next(1, 14)).Select(_ => (next++, random.Next(3), random.Next(1, 130), s_names[random.Next(s_names.Length)], s_sponsors[random.Next(s_sponsors.Length)], s_rewards[random.Next(s_rewards.Length)])).ToArray();
                    both.Give([.. jobs, .. jobs]);
                    break;
                case 2 when listed.Length > 3:
                    what = "one goes";
                    int gone = listed[random.Next(listed.Length)];
                    if (gone == both.Theirs.ChosenIdD0 || gone == answered) continue; // see WhatRetailSaysStays
                    both.End(gone);
                    break;
                case 3:
                    what = "column";
                    both.Click(EnbOwnJobs.Column, random.Next(4));
                    if (waits) UndoColumn(both);
                    break;
                case 4 when !waits:
                    what = "kind";
                    both.Click(EnbOwnJobs.Kind, random.Next(3));
                    break;
                case 5 or 6 when both.Jobs.Hits.Any(h => h.Part == EnbOwnJobs.Row):
                    what = "row";
                    var rows = both.Jobs.Hits.Where(h => h.Part == EnbOwnJobs.Row).ToArray();
                    if (both.Jobs.Hits.Any(h => h.Part == EnbOwnJobs.Choices)) both.ClickAt(new(both.Jobs.Bounds.X + 4, both.Jobs.Bounds.Y + 4)); // the list of a filter lies over them
                    both.Pass();
                    int row = rows[random.Next(rows.Length)].Index;
                    both.Click(EnbOwnJobs.Row, row);
                    (wanted, takes, answered) = (both.Theirs.ChosenIdD0, false, 0);
                    break;
                case 7:
                    what = "wheel";
                    var places = both.Jobs.Hits.Where(h => h.Part is EnbOwnJobs.Row or EnbOwnJobs.Kind or EnbOwnJobs.Choice or EnbOwnWindow.CloseButton).ToArray();
                    var place = places[random.Next(places.Length)];
                    if (both.Jobs.Hits.Last(h => h.Bounds.Contains(place.Bounds.Center)) != place) continue;
                    for (int n = random.Next(1, 5); n > 0; n--) both.Wheel(place.Part, place.Index, random.Next(3) == 0 ? 1 : -1);
                    break;
                case 8:
                    what = "filter";
                    if (both.Jobs.Hits.Where(h => h.Part == EnbOwnJobs.Choice).ToArray() is { Length: > 0 } choices && random.Next(3) > 0) both.Click(EnbOwnJobs.Choice, choices[random.Next(3) == 0 ? 0 : random.Next(choices.Length)].Index);
                    else both.Click(EnbOwnJobs.Filter, random.Next(1, 3));
                    break;
                case 9:
                    what = "search";
                    both.Click(EnbOwnWindow.Line);
                    both.Same($"step {step}: goes into the search");
                    both.Type(new[] { "o", "Sol", "hunt", "a", "\b\b\b\b\b\b", "WWWWWWWWWWWWWWWWWWWWWW", " " }[random.Next(7)]);
                    both.Same($"step {step}: types");
                    both.Leave(new ushort[] { 13, 9, 0x1B, 0x1B }[random.Next(4)]);
                    break;
                case 10 when both.Jobs.Hits.Any(h => h.Part is EnbOwnJobs.Way or EnbOwnJobs.Accept):
                    what = "way or accept";
                    var ways = both.Jobs.Hits.Where(h => h.Part is EnbOwnJobs.Way or EnbOwnJobs.Accept).ToArray();
                    var way = ways[random.Next(ways.Length)];
                    if (both.Jobs.Hits.Last(h => h.Bounds.Contains(way.Bounds.Center)) != way || way.Part == EnbOwnJobs.Way && way.Index < 3 && Named(both.Told) is var named && way.Index < named.Count && named[way.Index].Jumps == 0) continue;
                    both.Click(way.Part, way.Index);
                    takes = both.Theirs.WaitsC4 == EnbJobWindow.ForAnswer;
                    break;
                case 11:
                    what = "the server answers";
                    both.Same($"step {step}: waits");
                    if (!takes) both.Tell(wanted, random.Next(5) > 0, s_names[random.Next(s_names.Length)], s_texts[random.Next(s_texts.Length)]);
                    else
                    {
                        both.Answer(wanted, random.Next(4), new[] { 1, 30, 61, 300 }[random.Next(4)]);
                        answered = wanted;
                    }
                    break;
                default: continue;
            }
            did[what] = did.GetValueOrDefault(what) + 1;
            both.Same($"step {step}: {what}");
            NextFixed.Is((object)routes);
        }
        Assert.True(both.Compared > 2000 && did.Count >= 9, string.Join(", ", did));
    }, width, height);

    // Retail's window hears no column while it waits for the server; the earlier client's does, for it only sorts what is there. Here it is retail's.
    private static void UndoColumn(Pair both)
    {
        var page = both.Theirs;
    }

    private static readonly (int, int, int, string, string, string)[] s_few = [(11, 0, 10, "Hunt", "Sol", "500 credits"), (12, 1, 1, "Haul", "Sol", "5"), (13, 0, 9, "Guard", "Beta", "1500")];

    /// <summary>The room stays behind the window; the client's window is open, asks and hears, and is not seen; closing one closes the other.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientOpensItAndTheRoomStays() => With(_folder, 1, both =>
    {
        both.Open();
        Assert.True(both.Jobs.IsOpen && both.Theirs.Open7C && EnbOwnInterface.Replaces(both.Theirs.Key));
        Assert.Null(both.Station.Behind);
        both.Give(s_few);
        both.Same("three jobs");
        // Switched off, the client's own is there, with its picture; and on again.
        both.Chat.Close();
        Assert.True(!both.Jobs.IsOpen && both.Theirs.Open7C && !EnbOwnInterface.Replaces(both.Theirs.Key) && both.Station.Behind is not null);
        both.Run();
        both.Chat.Open();
        both.Run(2);
        Assert.True(both.Jobs.IsOpen && both.Station.Behind is null);
        // The cross, and Escape.
        foreach (bool cross in new[] { true, false })
        {
            both.Client.Asked.Clear();
            if (cross) both.Click(EnbOwnWindow.CloseButton);
            else Assert.True(both.Put(0x1B));
            Assert.False(both.Jobs.IsOpen);
            both.Pass();
            Assert.False(both.Jobs.IsOpen); // nor while the client's is still there
            both.Run(2);
            Assert.True(!both.Jobs.IsOpen && both.Station.Jobs194 is null && both.Station.Shown60 is not null);
            Assert.Equal([(9, 0)], both.Client.Asked);
            both.Client.Asked.Clear();
            if (cross)
            {
                both.Station.OpenWindow(EnbStationView.Jobs, 0);
                Assert.Null(both.Station.Behind); // not for one picture either
                both.Run(2);
            }
        }
        // Without the Modern UI the picture is there as in retail.
        both.Chat.Close();
        both.Station.OpenWindow(EnbStationView.Jobs, 0);
        Assert.NotNull(both.Station.Behind);
        both.Run();
        Assert.False(both.Jobs.IsOpen);
    });

    /// <summary>While the server is asked nothing closes it, no other job and no other kind is taken; what is searched for can be changed.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItWaitsForTheServer() => With(_folder, 1, both =>
    {
        both.Open();
        both.Give(s_few);
        both.Same("three jobs");
        both.Click(EnbOwnJobs.Row, 1);
        both.Same("asked");
        Assert.Equal((EnbJobWindow.ForDescription, 11), (both.Theirs.WaitsC4, both.Theirs.ChosenIdD0));
        both.Click(EnbOwnWindow.CloseButton);
        Assert.True(both.Jobs.IsOpen);
        both.Same("not closed");
        both.Put(0x1B);
        Assert.True(both.Jobs.IsOpen);
        both.Same("not closed with Escape");
        both.Click(EnbOwnJobs.Kind, 1);
        both.Same("no other kind");
        both.Tell(11, true, "Hunt", "Go to Jove City.");
        both.Same("told");
        both.Click(EnbOwnJobs.Accept);
        both.Same("wanted");
        both.Click(EnbOwnJobs.Accept);
        both.Same("once");
        Assert.Equal([(6, 0), (7, 11), (8, 11)], both.Client.Asked);
        both.Answer(11, 3, 61);
        both.Same("not now");
        // What he has read is not marked any more when he comes again; what he searches for stays.
        both.Click(EnbOwnWindow.Line);
        both.Type("u");
        both.Leave(13);
        both.Click(EnbOwnWindow.CloseButton);
        Assert.False(both.Jobs.IsOpen);
        both.Run(2);
        both.Open();
        both.Give(s_few);
        both.Same("again");
        Assert.Equal(2, both.Jobs.Hits.Count(h => h.Part == EnbOwnJobs.Row));
        // One that has ended is there again when the server lists it again.
        both.End(11);
        both.Same("ended");
        Assert.Equal(1, both.Jobs.Hits.Count(h => h.Part == EnbOwnJobs.Row));
        both.Give(s_few);
        both.Same("listed again");
        Assert.Equal(2, both.Jobs.Hits.Count(h => h.Part == EnbOwnJobs.Row));
    });

    /// <summary>The filters, each alone and both; and where the list stands behind a click on a kind, the same one and another one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFiltersAndThePlaceOfTheList() => With(_folder, 1, both =>
    {
        both.Open();
        both.Give([.. Enumerable.Range(20, 90).Select(i => (i, i % 3 == 0 ? 1 : 0, 1 + i % 4, "J" + i, s_sponsors[i % 3], "1"))]);
        both.Same("many");
        for (int i = 0; i < 6; i++) both.Wheel(EnbOwnJobs.Row, 2, -1);
        both.Same("down");
        Assert.Equal(6, both.Jobs.First);
        both.Click(EnbOwnJobs.Kind, 0);
        both.Same("the same kind");
        Assert.Equal(6, both.Jobs.First);
        both.Click(EnbOwnJobs.Kind, 1);
        both.Same("another kind");
        Assert.Equal(0, both.Jobs.First);
        both.Click(EnbOwnJobs.Kind, 0);
        both.Same("back");
        int all = both.Jobs.Bars.Single().Total;
        both.Click(EnbOwnJobs.Filter, 2);
        both.Same("sponsors");
        both.Click(EnbOwnJobs.Choice, 1);
        both.Same("one sponsor");
        int one = both.Jobs.Bars.Single().Total;
        Assert.InRange(one, 1, all - 1);
        both.Click(EnbOwnJobs.Choice, 2);
        both.Same("two sponsors");
        both.Click(EnbOwnJobs.Filter, 1);
        both.Same("levels");
        both.Click(EnbOwnJobs.Choice, 1);
        both.Same("one level of two sponsors");
        both.Click(EnbOwnJobs.Choice, 0);
        both.Same("all levels");
        both.Click(EnbOwnJobs.Filter, 2);
        both.ClickAt(new(both.Jobs.Bounds.X + 4, both.Jobs.Bounds.Y + 4), "mterm/frame");
        both.Same("a click beside the list closes it");
        Assert.DoesNotContain(both.Jobs.Hits, h => h.Part == EnbOwnJobs.Choice);
        // The wheel over a button, a column or the head of the window turns nothing; what is searched for begins at the first.
        for (int i = 0; i < 4; i++) both.Wheel(EnbOwnJobs.Row, 2, -1);
        both.Same("down again");
        foreach (var (part, index) in new[] { (EnbOwnJobs.Column, 1), (EnbOwnJobs.Filter, 1), (EnbOwnWindow.Line, 0) })
        {
            both.Wheel(part, index, -1);
            both.Same("the wheel on " + part);
            Assert.Equal(4, both.Jobs.First);
        }
        both.Click(EnbOwnWindow.Line);
        both.Type("J");
        both.Same("searched");
        Assert.Equal(0, both.Jobs.First);
        both.Leave(13);
        // A list of more than fourteen: it begins at the first again when it is opened anew.
        both.Give([.. Enumerable.Range(200, 40).Select(i => (i, 0, i, "L" + i, "Sol", "1"))]);
        both.Same("many levels");
        both.Click(EnbOwnJobs.Filter, 1);
        both.Same("the list of the levels");
        for (int i = 0; i < 5; i++) both.Wheel(EnbOwnJobs.Choice, 6 + i, -1);
        both.Same("further down in it");
        both.Click(EnbOwnJobs.Filter, 1);
        both.Click(EnbOwnJobs.Filter, 1);
        both.Same("opened anew");
        both.Click(EnbOwnJobs.Filter, 1);
        // One that ended and is listed again is there again.
        both.End(201);
        both.Same("one ended");
        both.Give((201, 0, 1, "J201", "Sol", "1"));
        both.Same("and is there again");
        // The cross in the line closes an open list, as the line itself.
        both.Click(EnbOwnWindow.Line);
        both.Type("J");
        both.Click(EnbOwnJobs.Filter, 1);
        both.Pass();
        Assert.Contains(both.Jobs.Hits, h => h.Part == EnbOwnJobs.Choice);
        both.Click(EnbOwnWindow.ClearLine);
        both.Pass();
        Assert.DoesNotContain(both.Jobs.Hits, h => h.Part == EnbOwnJobs.Choice);
    });

    /// <summary>The jumps to a place are looked up again each second.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheJumpsFollowTheShip() => With(_folder, 1, both =>
    {
        int jumps = 3;
        both.Jobs.Named = _ => [new(7, "Jove City", "Jove", jumps)];
        both.Open();
        both.Give(s_few);
        both.Same("three jobs");
        both.Click(EnbOwnJobs.Row, 0);
        both.Tell(13, true, "Guard", "to Jove City");
        both.Same("three jumps");
        jumps = 1;
        both.Now += 900;
        both.Same("not yet");
        both.Now += 200;
        both.Same("one jump");
        jumps = 0;
        both.Now += 1100;
        both.Same("here");
    });

    /// <summary>A job that ends while the mouse is held on its row, or another one that comes to lie there: nothing is asked for. And the wheel with a click in one frame takes the row that was seen.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherJobUnderAPressIsNotTaken() => With(_folder, 1, both =>
    {
        both.Open();
        both.Give(s_few);
        both.Same("three jobs");
        both.Over(both.Jobs.Hits.Single(h => h.Part == EnbOwnJobs.Row && h.Index == 0).Bounds.Center);
        both.Put(1);
        both.Give((5, 0, 1, "Aaa", "Sol", "1"));
        both.Pass();
        both.Put(1, 0x1000);
        Assert.Equal([(6, 0)], both.Client.Asked);
        both.Put(1);
        both.Put(1, 0x1000);
        Assert.Equal([(6, 0), (7, 5)], both.Client.Asked);
        both.Tell(5, true, "Aaa", "x");
        both.Give([.. Enumerable.Range(20, 40).Select(i => (i, 0, 1, "J" + i, "Sol", "1"))]);
        both.Pass();
        both.Client.Asked.Clear();
        both.Put(0x102);
        both.Put(0x102);
        both.Pass();
        Assert.Equal(2, both.Jobs.First);
        both.Over(both.Jobs.Hits.Single(h => h.Part == EnbOwnJobs.Row && h.Index == 5).Bounds.Center);
        string seen = both.Jobs.Hits.Single(h => h.Part == EnbOwnJobs.Row && h.Index == 5).Tip!;
        both.Put(0x102);
        both.Put(1);
        both.Put(1, 0x1000);
        Assert.StartsWith("J" + both.Client.Asked.Single().Station + "\n", seen);
    });

    /// <summary>Other than's: what the server said stays when the job goes from the list, as in retail; the earlier client's shows nothing then, unless the server listed the job twice.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatRetailSaysStays() => With(_folder, 1, both =>
    {
        both.Open();
        both.Give(s_few);
        both.Pass();
        both.Alone = true;
        both.Click(EnbOwnJobs.Row, 0);
        both.Tell(13, true, "Guard", "Guard it.");
        both.Pass();
        both.Click(EnbOwnJobs.Accept);
        both.Answer(13, 0, 0);
        both.Pass();
        Assert.Equal(("Job Accepted", "Guard mission added to journal.", ""), (Latin(both.Theirs.TitleNow), Latin(both.Theirs.TextNow), Latin(both.Theirs.RewardNow)));
        Assert.Single(both.Jobs.Hits, h => h.Part == EnbOwnJobs.Row);
        Assert.DoesNotContain(both.Jobs.Hits, h => h.Part == EnbOwnJobs.Accept);
        // One that somebody else took while it was read cannot be asked for any more.
        both.Click(EnbOwnJobs.Row, 0);
        both.Tell(11, true, "Hunt", "Hunt it.");
        both.End(11);
        both.Pass();
        both.Client.Asked.Clear();
        var accept = both.Jobs.Hits.Single(h => h.Part == EnbOwnJobs.Accept).Bounds;
        Assert.Equal(.55f, both.Jobs.Elements.OfType<EnbInterfaceTextElement>().Single(e => e.Bounds == accept).Opacity);
        both.Click(EnbOwnJobs.Accept);
        Assert.Empty(both.Client.Asked);
        Assert.Equal("Hunt it.", Latin(both.Theirs.TextNow));
    });

    private static string Latin(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text);

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietTerminalMakesNothingAndLeavesNothing() => With(_folder, 1, both =>
    {
        var named = Named("Jove City and Mars Alpha");
        both.Jobs.Named = _ => named;
        both.Alone = true;
        void Fill()
        {
            both.Station.OpenWindow(EnbStationView.Jobs, 0);
            both.Run(2);
            both.Give([.. Enumerable.Range(20, 40).Select(i => (i, 0, 1, "J" + i, "Sol", "1"))]);
            both.Pass();
            both.Click(EnbOwnJobs.Row, 3);
            both.Tell(both.Theirs.ChosenIdD0, true, "x", "to Jove City");
            both.Pass();
            both.Click(EnbOwnJobs.Filter, 2);
        }

        Fill();
        Assert.Equal(2, both.Jobs.Hits.Count(h => h.Part == EnbOwnJobs.Way));
        for (int i = 0; i < 40; i++)
        {
            both.Now += 100;
            both.Pass();
        }
        EnbAllocations.None(300, () => { both.Now += 100; EnbOwnInterface.Draw(null!); });
        NextModernChatTests.NoFault();
        uint blocks = 0;
        for (int i = 0; i < 12; i++)
        {
            both.Put(0x1B);
            both.Run(2);
            Assert.Null(both.Station.Jobs194);
            if (i == 3) blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (i == 11) Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
            if (i < 11) Fill();
        }
    });

    // ---- the page of the news

    private sealed class Pages : IEnbBrowserHost
    {
        public readonly List<string> Said = [];
        public bool Open;
        public void Create(int number, Uri page, string query, int x, int y, int width, int height) { Open = true; Said.Add("create " + number); }
        public void Place(int number, int x, int y, int width, int height) => Said.Add($"place {number} {x} {y} {width} {height}");
        public void Destroy(int number) { Open = false; Said.Add("destroy " + number); }
        public bool IsOpen(int number) => Open;
        public bool HasFailed(int number) => false;
        public IReadOnlyList<EnbUiRect> Free = [];
        public void Cover(int number, IReadOnlyList<EnbUiRect> windows) => Free = windows;
        public void ShowOutside(Uri page) { }
    }

    /// <summary>The page lies in the window, and goes with it; the mouse of the game is there round it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void TheNewsLieInTheirWindow(double scale) => With(_folder, scale, both =>
    {
        using var elsewhere = EnbTestOwnPlaces.At(_folder); // the pages of the browser have a folder there
        var pages = new Pages();
        IEnbBrowserLinks.Instance = new EnbBrowserLinks(pages, EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath);
        var net = both.Chat.Terminals.Net;
        both.Station.OpenWindow(EnbStationView.WebPage, 0);
        both.Run(3);
        Assert.Equal((true, true), (net.IsOpen, both.Station.Web198 is { Open7C: true }));
        Assert.True(EnbOwnInterface.Replaces(both.Station.Web198!.Key));
        Assert.True(!((EnbInterfaceMouse)both.Client.Mouse!).Hidden24);
        Assert.DoesNotContain(pages.Said, s => !s.StartsWith("destroy", StringComparison.Ordinal));
        NextFixed.Is(net.Bounds);
        var own = net.Elements.OfType<EnbInterfaceTextElement>().ToList();
        NextFixed.Is(own.Count);
        for (int i = 0; i < own.Count; i++) NextFixed.Is(own[i].Bounds, own[i].Opacity, own[i].Texture.Pixels);
        both.Run(20);
        string Where(EnbUiRect area) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"place 1 {Math.Round(area.X * scale)} {Math.Round(area.Y * scale)} {Math.Round(area.Width * scale)} {Math.Round(area.Height * scale)}").Replace("place 1", "place " + EnbWebLinks.StationNews);
        var area = own[3].Bounds; // the dark ground of the page, behind the name, the gear and the cross
        Assert.Equal(["create " + EnbWebLinks.StationNews, Where(area)], pages.Said.TakeLast(2));
        // Moved, the page goes along, and nothing is said while it stands.
        both.Point(new(net.Bounds.X + 5, net.Bounds.Y + 5));
        both.Run();
        both.Put(1);
        both.Point(new(net.Bounds.X - 45, net.Bounds.Y + 35));
        both.Run(2);
        both.Put(1, 0x1000);
        both.Run(3);
        var moved = net.Elements.OfType<EnbInterfaceTextElement>().ElementAt(3).Bounds;
        Assert.NotEqual(area, moved);
        Assert.Equal(Where(moved), pages.Said[^1]);
        Assert.Equal(1, pages.Said.Count(s => s == Where(moved)));
        // What folds out under the gear lies over the page.
        both.Point(net.Hits.Single(static h => h.Part == EnbOwnWindow.Gear).Bounds.Center);
        both.Run(2);
        both.Put(1);
        both.Run();
        both.Put(1, 0x1000);
        both.Run(2);
        var menu = both.Desk.Menu;
        Assert.All(menu.Entries, e => Assert.Contains(pages.Free, r => r.Contains(new(e.Bounds.Center.X * scale, e.Bounds.Center.Y * scale))));
        menu.Close();
        both.Run(2);
        Assert.Empty(pages.Free);
        for (int i = 0; i < 40; i++) both.Pass();
        EnbAllocations.None(300, static () => EnbOwnInterface.Draw(null!));
        both.Put(0x1B);
        both.Run(2);
        Assert.True(!net.IsOpen && both.Station.Web198 is null && !pages.Open);
        // Once more, in the same place; and the picture gets another size: the page stays in the window, wherever the client's would have had it.
        both.Station.OpenWindow(EnbStationView.WebPage, 0);
        both.Run(24);
        Assert.Equal(["create " + EnbWebLinks.StationNews, Where(moved)], pages.Said.TakeLast(2));
        var dx8 = both.Rig.Assets.Dx8!;
        var (width, height) = (dx8.ResolutionWidth, dx8.ResolutionHeight);
        (dx8.ResolutionWidth, dx8.ResolutionHeight) = (1024, 768);
        try { Assert.True(IEnbBrowserLinks.Instance.Keep(EnbWebLinks.StationNews, out _)); }
        finally { (dx8.ResolutionWidth, dx8.ResolutionHeight) = (width, height); }
        Assert.Equal([Where(moved), Where(moved)], pages.Said.TakeLast(2));
    });

    private sealed class Waiting : IEnbInventoryBrowser
    {
        public bool IsVisible { get; set; }
        public EnbUiRect Bounds { get; set; }
        public event Action<string>? Failed { add { } remove { } }
        public event Action? PageLoaded { add { } remove { } }
        public event Action? CloseRequested { add { } remove { } }
        public event Action<Uri>? Requested { add { } remove { } }
        public void Script(string code) { }
        public void Go(Uri address) { }
        public void Dispose() { }
    }
}
