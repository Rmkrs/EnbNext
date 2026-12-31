using System.Collections.Concurrent;
using System.Diagnostics;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Net7.Protocol;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;
using Xunit.Abstractions;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>Multibox as a whole. Six processes, each with the whole program, a server of its own and the same stay of a recording in space, each as another pilot; what they have in common is the player's folder. This class tells each of them
/// what its player does, and what it answers is all that is known of it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextMultiboxTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enbnext-six-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        for (int i = 0; Directory.Exists(_root); i++)
        {
            try { Directory.Delete(_root, true); }
            catch (Exception e) when (i < 50 && e is IOException or UnauthorizedAccessException) { Thread.Sleep(100); } // one that was ended a moment ago
        }
    }

    // ---- one of the six, in its own process

    /// <summary>In the process that StartupHook of EnbCrashFileTests starts.</summary>
    internal static void Play(string how)
    {
        var tell = Console.Out;
        try
        {
            string[] of = how.Split('|');
            Play(int.Parse(of[0]), of[1], of[2], tell);
            Environment.Exit(0);
        }
        catch (Exception e)
        {
            tell.WriteLine("! " + e.ToString().ReplaceLineEndings(" / "));
            tell.Flush();
            Environment.Exit(1);
        }
    }

    private static void Play(int number, string root, string file, TextWriter tell)
    {
        var orders = new ConcurrentQueue<string>();
        new Thread(() =>
        {
            while (Console.In.ReadLine() is { } line) orders.Enqueue(line);
            orders.Enqueue("end"); // whoever started it has gone
        }) { IsBackground = true }.Start();
        var (stay, pilot) = As(EnbHostLoopTests.StayOf(file), number);
        EnbHostLoopTests.Alone(server =>
        {
            using var client = new Whole(root, server, options: server.Options with { ProxyFeatures = Net7FeatureFlags.None }, folder: Path.Combine(root, "player")) { Patience = 600 };
            var session = client.Enter("madeup" + number);
            var sector = client.Host.Network.Session!.Proxy.Sector;
            client.Until(() => sector.Forwards, "the proxy part waits for the sector");
            server.Quiet = true;
            int start = Math.Max(0, sector.Cursor);
            server.Again = at =>
            {
                if (at >= start && at - start < stay.Count) EnbHostNetworkTests.Server.Send(server.Place, server.Client!, (uint)sector.Id, stay[at - start].Outer, stay[at - start].Body, at);
            };
            for (int i = 0; i < stay.Count; i++)
            {
                EnbHostNetworkTests.Server.Send(server.Place, server.Client!, (uint)sector.Id, stay[i].Outer, stay[i].Body, start + i);
                if (i % 16 == 15) client.Until(() => sector.Cursor >= start + i - 16, "the frames");
            }

            int shown = client.Surface.Presented;
            client.Until(() => client.Surface.Presented - shown > 60 && !session.IsLoading && session.LoadingView is not { Byte68: true } && session.Countdown == 0, "the world");
            Assert.Equal(pilot, session.PlayerObjectId);
            server.Quiet = false;
            var own = client.Own;
            var sent = new List<string>();
            void Say(string text) { tell.WriteLine("@ " + text); tell.Flush(); }
            Say("ready " + pilot);
            for (bool over = false; !over;)
            {
                Assert.True(client.Host.Turn(), "the client has ended");
                while (server.Seen.TryTake(out var one))
                    if (one.Opcode == 0x17) sent.Add(Convert.ToHexString(one.Body));
                Thread.Sleep(1);
                if (!orders.TryDequeue(out string? order)) continue;
                string[] words = order.Split(' ');
                switch (words[0])
                {
                    case "end": over = true; Say(client.Told.Length == 0 ? "ended" : string.Join(" / ", client.Told)); break;
                    case "things": // what stands there in the recording, by its number
                        var ids = new List<uint>();
                        for (var node = session.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
                            if (node.NodeObject is { RenderObject: not null } thing && thing.ObjectId != pilot) ids.Add(thing.ObjectId);
                        Say(string.Join(' ', ids.Order()));
                        break;
                    case "group": // as the server tells it: who leads, and the others
                        var group = &((EnbLocalPlayerAuxData*)session.LocalPlayer.Player)->GroupInfo;
                        group->Object.Property.State = 1;
                        NextOwnWorld.Set(&group->IsGroupLeader, words[1] == "leads" ? (byte)1 : (byte)0);
                        NextOwnWorld.Set(&group->Formation, (EnbGroupFormation)6);
                        for (int i = 0; i < 5; i++)
                        {
                            var member = (EnbGroupMemberAuxData*)group->Members.Begin[i];
                            NextOwnWorld.Set(&member->GameID, i + 2 < words.Length ? (int)uint.Parse(words[i + 2]) : 0);
                            NextOwnWorld.Set(&member->Name, i + 2 < words.Length ? "Pilot " + words[i + 2] : "");
                        }
                        Say("grouped");
                        break;
                    case "switch": // on the page of his options
                        own.Options.Keep(own.Options.Kept with { Multibox = own.Options.Kept.Multibox with { Enabled = true, FollowLeaderTarget = words[1] == "follow", SharedReactor = true } });
                        Say("switched");
                        break;
                    case "all": own.SetForAll(IEnbOwnScopes.Multibox, true); Say("for all"); break;
                    case "state":
                        var box = own.Box!;
                        Say($"on {box.Options.Enabled} own {box.Own.Count} led by {string.Join('+', box.Own.Where(static p => p.Leader).Select(static p => p.Avatar))} follow {box.Own.Count(static p => p.FollowTarget)} reactors {box.Own.Count(static p => p.Reactor is >= 0 and <= 100)} here {box.Own.Count(p => p.Context?.Sector == box.Context?.Sector)}");
                        break;
                    case "target": session.Targeting12A4!.Select(session.FindClientObjectByObjectId(uint.Parse(words[1]))); Say("asked"); break;
                    case "sent": Say(string.Join(' ', sent)); sent.Clear(); break;
                    default: throw new InvalidOperationException(order);
                }
            }
        });
    }

    // The same stay as another pilot: his number is another one wherever it stands.
    private static (List<(uint Milliseconds, ushort Outer, byte[] Body)> Stay, uint Pilot) As(List<(uint Milliseconds, ushort Outer, byte[] Body)> stay, int number)
    {
        byte[] was = stay.First(static f => f.Outer == 0x2016 && BitConverter.ToUInt16(f.Body, 2) == 0x37).Body[4..8];
        uint pilot = BitConverter.ToUInt32(was) + ((uint)number << 20);
        byte[] now = BitConverter.GetBytes(pilot);
        var all = new List<(uint, ushort, byte[])>(stay.Count);
        for (int i = 0; i < stay.Count;)
        {
            int parts = 1;
            while (i + parts < stay.Count && stay[i + parts].Outer == 0x201A) parts++;
            byte[] whole = [.. stay.GetRange(i, parts).SelectMany(static f => f.Body)];
            for (int at = 4; at + 4 <= whole.Length; at++)
                if (whole.AsSpan(at, 4).SequenceEqual(was)) now.CopyTo(whole, at);
            for (int from = 0, part = i; part < i + parts; from += stay[part++].Body.Length) all.Add((stay[part].Milliseconds, stay[part].Outer, whole[from..(from + stay[part].Body.Length)]));
            i += parts;
        }

        return (all, pilot);
    }

    // ---- the six together

    private sealed class Seat : IDisposable
    {
        private readonly Process _process;
        private readonly BlockingCollection<string> _said = [];
        public uint Pilot;

        public Seat(int number, string root, string file)
        {
            string program = typeof(NextMultiboxTests).Assembly.Location;
            var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add(program);
            start.Environment["DOTNET_STARTUP_HOOKS"] = program;
            start.Environment["ENBNEXT_TEST_END"] = $"six {number}|{root}|{file}";
            start.Environment["ENBNEXT_TEST_FOLDER"] = Path.Combine(root, "crashes");
            _process = Process.Start(start)!;
            _process.OutputDataReceived += (_, e) => { if (e.Data is { } line && line.Length > 1 && line[1] == ' ' && line[0] is '@' or '!') _said.Add(line); };
            _process.ErrorDataReceived += (_, e) => { if (e.Data is { Length: > 0 } line) _said.Add("! " + line); };
            _process.BeginOutputReadLine();
            _process.BeginErrorReadLine();
        }

        public string Answer()
        {
            Assert.True(_said.TryTake(out string? line, TimeSpan.FromMinutes(10)), "it says nothing");
            Assert.True(line![0] == '@', line);
            return line[2..];
        }

        public void Tell(string order) => _process.StandardInput.WriteLine(order);

        public string Ask(string order)
        {
            Tell(order);
            return Answer();
        }

        public void Until(string order, Func<string, bool> done)
        {
            string last = "";
            for (var since = Stopwatch.StartNew(); !done(last = Ask(order)); Thread.Sleep(100)) Assert.True(since.Elapsed < TimeSpan.FromSeconds(90), order + ": " + last);
        }

        /// <summary>As when the game crashes.</summary>
        public void Kill()
        {
            _process.Kill();
            _process.WaitForExit();
        }

        public void End()
        {
            Assert.Equal("ended", Ask("end"));
            Assert.True(_process.WaitForExit(TimeSpan.FromSeconds(120)), "it does not end");
            Assert.Equal(0, _process.ExitCode);
        }

        public void Dispose()
        {
            if (!_process.HasExited) Kill();
            _process.Dispose();
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    [Trait("Category", "Heavy")]
    public void SixClientsOfOnePlayer()
    {
        string[] files = EnbRecordedSessions.Files();
        if (files.Length == 0)
        {
            output.WriteLine(EnbRecordedSessions.NotSet);
            return;
        }

        // A stay in space that is long enough to have something in it; six times a very long one would only take long.
        static bool Has(List<(uint Milliseconds, ushort Outer, byte[] Body)> stay, ushort opcode) => stay.Any(f => f.Outer == 0x2016 && BitConverter.ToUInt16(f.Body, 2) == opcode);
        string file = files.OrderByDescending(static f => new FileInfo(f).Length).Take(12).Select(static f => (File: f, Stay: EnbHostLoopTests.StayOf(f))).Where(static x => x.Stay.Count > 400 && Has(x.Stay, 0x37) && !Has(x.Stay, 0x4F)).MinBy(static x => x.Stay.Count).File;
        Assert.NotNull(file);
        Directory.CreateDirectory(_root);
        var seats = new List<Seat>();
        try
        {
            seats.Add(new(0, _root, file));
            seats[0].Pilot = uint.Parse(seats[0].Answer()["ready ".Length..]); // the first start of all makes what is not there yet
            for (int i = 1; i < 6; i++) seats.Add(new(i, _root, file));
            foreach (var seat in seats[1..]) seat.Pilot = uint.Parse(seat.Answer()["ready ".Length..]);
            Assert.Equal(6, seats.Select(static s => s.Pilot).Distinct().Count());
            void Group(Seat leader)
            {
                foreach (var seat in seats) Assert.Equal("grouped", seat.Ask($"group {(seat == leader ? "leads" : "follows")} {string.Join(' ', seats.Where(s => s != seat).Select(static s => s.Pilot))}"));
            }

            // Multiboxing is off until he wants it. He switches it on in one, for all characters: all six have it, and all find each other.
            Group(seats[0]);
            foreach (var seat in seats) Assert.StartsWith("on False own 0", seat.Ask("state"));
            Assert.Equal("switched", seats[0].Ask("switch follow"));
            Assert.Equal("for all", seats[0].Ask("all"));
            foreach (var seat in seats) seat.Until("state", static s => s.StartsWith("on True"));
            seats[0].Until("state", static s => s == "on True own 5 led by  follow 5 reactors 5 here 5");
            foreach (var seat in seats[1..]) seat.Until("state", s => s == $"on True own 5 led by {seats[0].Pilot} follow 5 reactors 5 here 5");

            // Whom the leader looks at, all look at; each asks its own server with its own number, once.
            uint[] things = [.. seats.Select(static s => s.Ask("things").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(uint.Parse)).Aggregate(static (a, b) => a.Intersect(b))];
            output.WriteLine(things.Length + " things that all of them see");
            Assert.True(things.Length > 1);
            string Asked(Seat seat, uint thing) => Convert.ToHexString([.. BitConverter.GetBytes(seat.Pilot), .. BitConverter.GetBytes(thing)]);
            void Look(Seat leader, uint thing)
            {
                foreach (var seat in seats) seat.Ask("sent");
                Assert.Equal("asked", leader.Ask("target " + thing));
                foreach (var seat in seats) seat.Until("sent", s => s.Length == 0 ? false : s == Asked(seat, thing) ? true : throw new Xunit.Sdk.XunitException(s + " and not " + Asked(seat, thing)));
            }

            Look(seats[0], things[0]);

            // Another one leads.
            Group(seats[3]);
            foreach (var seat in seats) seat.Until("state", s => s.Contains($"own 5 led by {(seat == seats[3] ? "" : seats[3].Pilot)} follow"));
            Look(seats[3], things[1]);

            // Another choice in one of them holds in all: nobody follows any more.
            Assert.Equal("switched", seats[4].Ask("switch alone"));
            foreach (var seat in seats) seat.Until("state", static s => s.Contains("own 5") && s.Contains("follow 0"));

            // One of them crashes: the others know it soon and go on.
            seats[5].Kill();
            seats[5].Dispose();
            seats.RemoveAt(5);
            foreach (var seat in seats) seat.Until("state", static s => s.StartsWith("on True own 4"));
            Assert.Equal("switched", seats[1].Ask("switch follow"));
            foreach (var seat in seats) seat.Until("state", static s => s.Contains("own 4") && s.Contains("follow 4"));
            foreach (var seat in seats) seat.Ask("sent");

            // They end one after the other, and none of them has anything to complain of.
            while (seats.Count > 0)
            {
                seats[0].End();
                seats[0].Dispose();
                seats.RemoveAt(0);
                foreach (var seat in seats) seat.Until("state", s => s.StartsWith("on True own " + (seats.Count - 1)));
            }

            Assert.True(Directory.GetFiles(Path.Combine(_root, "player", "multibox"), "*.peer").Length <= 1); // the one of the crash
            Assert.False(Directory.Exists(Path.Combine(_root, "crashes")) && Directory.GetFiles(Path.Combine(_root, "crashes")).Length > 0);
        }
        finally
        {
            foreach (var seat in seats) seat.Dispose();
        }
    }
}
