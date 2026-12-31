using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>The proof for the black box: all recorded sessions of this PC through the client's own readers into a box, its file unpacked, and each text of the server's frames looked for in it. Nothing is told but counts, opcodes and the names of properties. <para>It does not
/// ask the box where a text was: a text is what looks like one in the bytes that came, and what stands in the file at the same place is compared with it.</para></summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[Trait("Category", "Heavy")]
public sealed unsafe class NextBlackBoxSessionsTests(ITestOutputHelper output) : EnbEffectPacketTestBase
{
    // Letters, digits and all above them, with three letters at the least.
    private static readonly Regex s_word = new("[0-9A-Za-z\\x80-\\xFF]{4,}", RegexOptions.CultureInvariant);
    // Numbers seldom look like this many letters in a row; whether these can be a text says CanBeText.
    private static readonly Regex s_long = new("[A-Za-z]{6,}", RegexOptions.CultureInvariant);
    private static bool IsText(string word) => word.Count(char.IsAsciiLetter) >= 3;

    // Whose texts are the game's own: opcodes of the parts of models, of effects, of kinds of items, of the galaxy, of gadgets and the sectors of a handoff; and in a tree these properties.
    private static readonly int[] s_ofTheGame = [0x0B, 0x0C, 0x0D, 0x0E, 0x25, 0x67, 0x6A, 0x97, 0xB4, 0x3A];
    private static readonly HashSet<string> s_properties =
    [
        "BoneName", "EquipMountModel", "BuffType", "ScrubTypeName", "SectorName", "RegistrationStarbase", "RegistrationStarbaseSector", "TargetThreatSound", "FactionIdentifier", "InterruptibleAbilityName",
    ];

    // Their readers and writers were looked at one by one: no field of theirs is a text. Four bytes of a number can look like letters.
    private static readonly HashSet<int> s_numbersAlone =
    [
        0x04, 0x05, 0x07, 0x08, 0x09, 0x0A, 0x0F, 0x10, 0x11, 0x19, 0x1F, 0x26, 0x2A, 0x2B, 0x2F, 0x30, 0x31, 0x32, 0x34, 0x37, 0x3C, 0x3E, 0x3F, 0x40, 0x41, 0x42, 0x46, 0x47, 0x4A, 0x4C, 0x4F, 0x50, 0x56, 0x59, 0x5B, 0x5C, 0x60, 0x64, 0x66, 0x69, 0x6B, 0x7F,
        0x89, 0x8A, 0x8B, 0x8C, 0x92, 0x99, 0x9A, 0x9C, 0x9E, 0xA0, 0xA2, 0xBA, 0x06, 0x12, 0x13, 0x14, 0x17, 0x18, 0x1A, 0x2C, 0x2E, 0x44, 0x4E, 0x51, 0x5A, 0x5D, 0x9D, 0x9F, 0xA1, 0xB9,
    ];

    private readonly SortedDictionary<string, int> _leftOut = [], _stayed = [], _leaks = [], _alsoOurs = [], _numbers = [];
    private readonly HashSet<string> _people = [];
    // A made-up word can have four letters of the real one by chance: a hit is one that is there with two keys.
    private HashSet<(int, int, int)> _before = [], _hits = [];
    private (int Session, int Frame) _at;
    private long _frames, _texts, _properties, _byChance, _sent, _bytes;

    private static void Count(SortedDictionary<string, int> to, string what) => to[what] = to.GetValueOrDefault(what) + 1;

    private sealed record Frame(byte[] Raw, List<(string Property, byte[] Value)>? Texts);

    // For each session the part of it after which the box is turned on; another seed, other places.
    private static readonly int s_seed = int.Parse(Environment.GetEnvironmentVariable("ENB_SEED") ?? "1");
    private bool _middle;

    /// <param name="middle">The box is turned on somewhere in the middle of each session, as most players will do it: what was there already came before.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoNameAndNoTextOfTheSessionsIsInTheFiles(bool middle)
    {
        _middle = middle;
        string[] files = EnbRecordedSessions.Files();
        if (files.Length == 0)
        {
            output.WriteLine(EnbRecordedSessions.NotSet);
            return;
        }

        string own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnbNext", "recordings");
        string[] recordings = Directory.Exists(own) ? Directory.GetFiles(own, "*.enbrec") : [];
        var assets = new StringBuilder();
        for (int i = 0; i < 6000; i++) assets.Append("[BASE-").Append(i).Append("]\nNULLOBJECT=1\n");
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse(assets.Append("[BASE-19206]\nNULLOBJECT=1\n").ToString());
        Client.LocalPlayer.Initialize(1);
        using var texts = new EnbInterfaceTextTestSetup();
        var galaxy = Client.Galaxy12A0 = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
        EnbGalaxyMapClient.Construct(galaxy, false);
        using var login = new EnbLoginPacketTests.LoginTask();
        var seen = new HashSet<string>();
        int sessions = 0;
        try
        {
            for (int round = 0; round < int.Parse(Environment.GetEnvironmentVariable("ENB_ROUNDS") ?? "2"); round++)
            {
                (_before, _hits, sessions) = (_hits, [], 0);
                seen.Clear();
                foreach (var all in new[] { _leftOut, _stayed, _leaks, _alsoOurs }) all.Clear();
                (_frames, _texts, _properties, _byChance, _sent, _bytes) = (0, 0, 0, 0, 0, 0);
                foreach (string file in files.Concat(recordings))
                {
                    var wire = file.EndsWith(".enbrec", StringComparison.Ordinal) ? Recorded(file) : EnbWireFile.ReadFrames(file);
                    using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
                    foreach (var frame in wire) hash.AppendData(frame.WireBytes);
                    if (!seen.Add(Convert.ToHexString(hash.GetHashAndReset()))) continue;
                    Client.DeleteGameObjects();
                    Client.LocalPlayer.Destroy();
                    Client.LocalPlayer.Initialize(1);
                    _at.Session = sessions++;
                    Session(wire, login);
                }
            }
        }
        finally
        {
            Client.DeleteGameObjects();
            Client.LocalPlayer.Destroy();
            EnbGalaxyMapClient.Destruct(galaxy);
            EnbRetailHeap.FreeMemory(galaxy);
            Client.Galaxy12A0 = null;
        }

        static string All(SortedDictionary<string, int> of) => of.Count == 0 ? "none" : string.Join(", ", of.Select(static x => $"{x.Key} x{x.Value}"));
        output.WriteLine($"{sessions} sessions ({recordings.Length} of them recordings of --record), {_frames} messages of the server, {_sent} of the client, {_bytes >> 10} KB of files");
        output.WriteLine($"{_texts} words in the messages and {_properties} texts of trees looked for, {_people.Count} different words that are not in a place of the game's own");
        output.WriteLine("messages left out: " + All(_leftOut));
        output.WriteLine("words of the game's own that stayed, by place: " + All(_stayed));
        output.WriteLine("of them also said or worn by somebody, by place: " + All(_alsoOurs));
        output.WriteLine($"made-up words that are by chance one of somebody's: {_byChance}");
        output.WriteLine("HITS, texts: " + All(_leaks));
        output.WriteLine("HITS, numbers of players: " + All(_numbers));
        Assert.True(_frames > 1000 && _people.Count > 100 && _properties > 100);
        Assert.Empty(_leaks);
        Assert.Empty(_numbers);
    }

    private static List<EnbWireFrame> Recorded(string file)
    {
        byte[] all = File.ReadAllBytes(file);
        List<EnbWireFrame> frames = [];
        long per = BitConverter.ToInt64(all, 8), first = -1;
        for (int at = 24; at + 13 <= all.Length;)
        {
            int length = BitConverter.ToInt32(all, at + 1);
            if (at + 13 + length > all.Length) break;
            long when = BitConverter.ToInt64(all, at + 5);
            if (first < 0) first = when;
            if (all[at] is 1 or 2) frames.Add(new(frames.Count, (when - first) * 1_000_000 / per, default, all[at] == 1 ? EnbWireDirection.Inbound : EnbWireDirection.Outbound, EnbWireTransport.Udp, "sector", "", "", all[(at + 13)..(at + 13 + length)]));
            at += 13 + length;
        }

        return frames;
    }

    private static bool IsPlayer(uint number) => number >> 24 is not (0 or 0xFF) && (number & 0xFFFFFF) != 0;

    private void Session(IReadOnlyList<EnbWireFrame> wire, EnbLoginPacketTests.LoginTask login)
    {
        using var box = new NextBlackBox(static text => throw new InvalidOperationException(text));
        long begin = _middle && wire.Count > 0 ? (long)(new Random(s_seed * 100_000 + _at.Session).NextDouble() * wire[^1].ElapsedMicroseconds / 1000) : 0;
        bool begun = false;
        // Whose the datagrams are: all of the session, also of the part before the box.
        HashSet<uint> players = [], starts = [];
        foreach (var frame in wire) if (frame.Transport == EnbWireTransport.Udp && frame.WireBytes.Length >= 12 && IsPlayer(BitConverter.ToUInt32(frame.WireBytes, 4))) players.Add(BitConverter.ToUInt32(frame.WireBytes, 4));
        int arrived = 0;

        List<Frame> frames = [];
        HashSet<uint> objects = [.. players];
        int fed = 0;
        EnbRecordedSessions.Session(wire, (opcode, body, now) =>
        {
            if (!begun && now >= begin)
            {
                begun = true;
                ((IEnbHostFeature)box.Recording).Session(null!);
                if (_middle) NextRecording.LearnAll(Client); // as it does with a client
            }

            // The recorder hears whose a datagram is before the client reads it.
            for (; arrived < wire.Count && wire[arrived].ElapsedMicroseconds / 1000 <= now; arrived++)
                if (begun && wire[arrived].Transport == EnbWireTransport.Udp && wire[arrived].WireBytes.Length >= 12) EnbFrameTexts.Learn(BitConverter.ToUInt32(wire[arrived].WireBytes, 4));
            Client.FrameTime = 10000 + now;
            if (opcode == 0x34 && body.Length >= 12) Client.ServerTimeOffset = (long)BitConverter.ToUInt32(body[8..]) - Client.FrameTime;
            byte[] raw = [.. BitConverter.GetBytes((short)(body.Length + 4)), (byte)opcode, (byte)(opcode >> 8), .. body];
            if (opcode == 0x05 && body.Length >= 4 && BitConverter.ToUInt32(body) > 0xFFFF) starts.Add(BitConverter.ToUInt32(body));
            if (opcode == 0x41 && body.Length >= 8) objects.Add(BitConverter.ToUInt32(body[4..]));
            if (opcode == 0x61 && body.Length >= 4 && IsPlayer(BitConverter.ToUInt32(body))) players.Add(BitConverter.ToUInt32(body));
            if (body.Length >= 4 && opcode is 0x04 or 0x07 or 0x08 or 0x1B or 0x37 or 0x40 or 0x41 or 0x46 or 0x47 or 0x61 or 0x9E or 0xA0 or 0xB2) objects.Add(BitConverter.ToUInt32(body));
            byte* frame = (byte*)EnbRetailHeap.AllocateMemory((uint)raw.Length);
            raw.CopyTo(new Span<byte>(frame, raw.Length));
            var packet = EnbPacketFactory.FromFrame(frame);
            EnbRetailHeap.FreeMemory(frame);
            if (packet != null)
            {
                try { packet->Vt->ProcessPacket(packet, opcode is 0x01 or 0x6F or 0x70 or 0x75 or 0x76 or 0x78 ? login : Client); }
                catch (Exception fault) when (fault is not OutOfMemoryException) { } // this client has no bridge and no font: the box leaves out what was not read to its end
                if (begun) frames.Add(new(raw, opcode is 0x1B or 0x1C && raw.Length >= 10 ? TextsOf(raw) : null));
                EnbPacket.Delete(packet);
            }
            else if (begun) frames.Add(new(raw, null));

            EnbFrameTexts.Finish();
            Lines.Clear();
            if (opcode == 0x3A) Client.DeleteGameObjects();
            if ((fed += raw.Length) > 1 << 20)
            {
                fed = 0;
                Thread.Sleep(300); // the thread that packs
            }
        });
        List<(byte[] Raw, byte[] Kept)> sent = [];
        byte[] head = new byte[64];
        foreach (var frame in wire)
            if (frame.Transport == EnbWireTransport.Udp && frame.Direction == EnbWireDirection.Outbound && frame.WireBytes.Length >= 12 && begun && frame.ElapsedMicroseconds / 1000 >= begin)
                sent.Add((frame.WireBytes, head[..NextRecording.HeadOf(true, frame.WireBytes, head)]));
        ((IEnbHostFeature)box.Recording).End(TimeSpan.FromSeconds(5));
        if (frames.Count == 0) return;
        using var file = new MemoryStream();
        Assert.NotNull(box.Write(file));
        _bytes += file.Length;
        byte[][] there = [.. NextBlackBoxTests.Read(file.ToArray()).Where(static x => x.Kind == NextRecording.Kind.Frame).Select(static x => x.What)];
        Assert.Equal(frames.Count, there.Length);
        _frames += frames.Count;
        _sent += sent.Count;
        // The words of this session that are somebody's or could be, those that the file has at places of the game's own, and what was made up.
        HashSet<string> people = [], made = [];
        Dictionary<string, string> stays = [];
        for (int i = 0; i < frames.Count; i++, _at.Frame = i) Compare(frames[i].Raw, there[i], frames[i].Texts, people, stays, made, "");
        foreach (var (raw, kept) in sent)
        {
            _at.Frame++;
            Compare(raw, kept, null, people, stays, made, "sent ");
        }

        _at.Frame = 0;
        _people.UnionWith(people);
        string all = string.Join('\n', stays.Keys);
        foreach (string word in people)
        {
            if (made.Contains(word)) _byChance++;
            if (word.Length < 5 || !all.Contains(word, StringComparison.Ordinal)) continue;
            foreach (var (stay, place) in stays) if (stay.Contains(word, StringComparison.Ordinal)) Count(_alsoOurs, place);
        }

        // Also those that came before the box, and the other number that is his.
        foreach (byte[] kept in there) Numbers(kept, players, "");
        foreach (byte[] kept in there.Concat(sent.Select(static x => x.Kept))) foreach (uint one in starts) if (kept.AsSpan(4).IndexOf(BitConverter.GetBytes(one)) >= 0 || kept.AsSpan(4).IndexOf(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(one))) >= 0) Count(_numbers, "the number of 0x05 in " + BitConverter.ToUInt16(kept, 2).ToString("X2"));
        for (int i = 0; i < there.Length; i++) Others(frames[i].Raw, there[i], objects);
        foreach (var (_, kept) in sent) Numbers(kept, players, "sent ");
        for (int i = 0; i < there.Length; i++) if (BitConverter.ToUInt16(there[i], 2) == 0x05 && there[i].AsSpan().SequenceEqual(frames[i].Raw)) Count(_numbers, "05 as it came");
    }

    private void Compare(byte[] raw, byte[] kept, List<(string Property, byte[] Value)>? texts, HashSet<string> people, Dictionary<string, string> stays, HashSet<string> made, string way)
    {
        int opcode = BitConverter.ToUInt16(raw, 2);
        string place = way + opcode.ToString("X2");
        if (way.Length == 0)
        {
            if (kept.Length < raw.Length) Count(_leftOut, place);
            Assert.Equal(raw[..4], kept[..4]);
            Assert.True(kept.Length == 4 || kept.Length == raw.Length);
        }

        string before = Encoding.Latin1.GetString(raw), after = Encoding.Latin1.GetString(kept);
        List<(string Property, int From, int Length)>? places = texts is null ? null : [];
        if (texts is not null)
            foreach (var (property, value) in texts)
            {
                byte[] whole = [.. BitConverter.GetBytes((ushort)value.Length), .. value];
                for (int at = 10; at < raw.Length && raw.AsSpan(at).IndexOf(whole) is >= 0 and var next; at += next + 1) places!.Add((property, at + next + 2, value.Length));
            }

        var fields = way.Length == 0 && opcode is 0x61 or 0x52 ? FieldsOf(raw) : null;
        foreach (Match match in s_word.Matches(before))
        {
            string word = match.Value.ToLowerInvariant();
            if (match.Index < 4 || !IsText(word)) continue;
            _texts++;
            // Any four characters in a row that are still there.
            bool stayed = false;
            for (int i = match.Index; !stayed && i + 4 <= match.Index + match.Length && i + 4 <= after.Length; i++) stayed = string.Compare(before, i, after, i, 4, StringComparison.OrdinalIgnoreCase) == 0;
            if (!stayed)
            {
                people.Add(word);
                if (match.Index + match.Length <= after.Length) made.Add(after.Substring(match.Index, match.Length).ToLowerInvariant());
                continue;
            }

            string where = place;
            bool ofTheGame = way.Length == 0 && Array.IndexOf(s_ofTheGame, opcode) >= 0;
            if (texts is not null)
            {
                // By its place: a word can run on into the number behind it.
                string[] its = [.. places!.Where(x => x.From < match.Index + match.Length && match.Index < x.From + x.Length).Select(static x => x.Property).Distinct().Order(StringComparer.Ordinal)];
                if (its.Length == 0)
                {
                    if (s_long.IsMatch(match.Value) && CanBeText(raw, match.Index)) Leak(match.Index, place + " a word of no property");
                    else Count(_stayed, place + " numbers that look like letters");
                    continue;
                }

                // What stays has to be in the text, not in the number behind it.
                bool still = false;
                foreach (var (_, from, length) in places!)
                    for (int i = Math.Max(from, match.Index); !still && i + 4 <= Math.Min(from + length, match.Index + match.Length); i++) still = string.Compare(before, i, after, i, 4, StringComparison.OrdinalIgnoreCase) == 0;
                if (!still)
                {
                    people.Add(word);
                    continue;
                }

                where += " " + string.Join('/', its);
                ofTheGame = its.Any(s_properties.Contains); // what the other property of the same word has is looked at below, at its own place
            }
            else if (!ofTheGame && s_numbersAlone.Contains(opcode))
            {
                Count(_stayed, place + " numbers that look like letters");
                continue;
            }

            if (fields is not null)
            {
                // Of a word that begins in a number the part in the text counts.
                bool still = false;
                foreach (var (from, length) in fields)
                    for (int i = Math.Max(from, match.Index); !still && i + 4 <= Math.Min(from + length, match.Index + match.Length); i++) still = string.Compare(before, i, after, i, 4, StringComparison.OrdinalIgnoreCase) == 0;
                if (!still)
                {
                    Count(_stayed, place + " numbers that look like letters");
                    continue;
                }
            }

            if (!ofTheGame)
            {
                Leak(match.Index, where);
                continue;
            }

            Count(_stayed, where);
            stays.TryAdd(word, where);
        }

        if (texts is null || kept.Length < raw.Length) return;
        foreach (var (property, value) in texts)
        {
            if (s_properties.Contains(property) || value.Length < 3 || !value.Any(static c => char.IsAsciiLetter((char)c))) continue;
            _properties++;
            // With its length before it: a short one can be anywhere.
            byte[] whole = [.. BitConverter.GetBytes((ushort)value.Length), .. value];
            // Where a property of the game's own has the same text, that one's place may keep it.
            int may = texts.Count(x => s_properties.Contains(x.Property) && x.Value.AsSpan().SequenceEqual(value));
            for (int at = 10; at < raw.Length && raw.AsSpan(at).IndexOf(whole) is >= 0 and var next; at += next + 1)
                if (kept.AsSpan(at + next + 2, value.Length).SequenceEqual(value) && --may < 0) Leak(at + next, "whole: " + property);
        }
    }

    // A text of a tree has its length in the two bytes before it, and no 0 in it but at its end. Where no such length reaches over the first four letters of a word, only numbers can stand.
    private static bool CanBeText(byte[] raw, int word)
    {
        for (int at = 10; at + 2 <= word; at++)
        {
            int length = BitConverter.ToUInt16(raw, at);
            if (at + 2 + length >= word + 4 && at + 2 + length <= raw.Length && raw.AsSpan(at + 2, length - 1).IndexOf((byte)0) < 0) return true;
        }

        return false;
    }

    /// <summary>What can be a text of a tree and what cannot.</summary>
    [Fact]
    public void ATextHasItsLengthBeforeIt()
    {
        byte[] head = [0, 0, 0x1B, 0, 1, 2, 3, 4, 0, 0], word = [.. "Abcdefg"u8];
        Assert.True(CanBeText([.. head, 7, 0, .. word], 12));
        Assert.True(CanBeText([.. head, 9, 0, (byte)'9', (byte)' ', .. word], 14)); // the second word of a text
        Assert.True(CanBeText([.. head, 8, 0, .. word, 0], 12)); // its length counts the 0 behind it
        Assert.True(CanBeText([.. head, 4, 0, .. word], 12)); // it runs on into the number behind it
        Assert.False(CanBeText([.. head, 3, 0, .. word], 12));
        Assert.False(CanBeText([.. head, 0, 0, 0, 0, 0, .. word], 15));
        Assert.False(CanBeText([.. head, 60, 0, .. word], 12)); // longer than the message
    }

    private void Leak(int at, string where)
    {
        _hits.Add((_at.Session, _at.Frame, at));
        if (_before.Contains((_at.Session, _at.Frame, at))) Count(_leaks, where);
    }

    // Where the texts are in the looks of an avatar (0x61) and in those of a lounge (0x52): written down here once more, and it has to come out within the frame. Null: it does not, and then every word counts.
    private static List<(int From, int Length)>? FieldsOf(byte[] raw)
    {
        const int Behind = 40, Third = 200; // the ten numbers behind the third text; what is before it, with the two names of 0x14 bytes
        List<(int, int)> all = [];
        bool Avatar(ref int at)
        {
            if (at + Third >= raw.Length) return false;
            int end = Array.IndexOf(raw, (byte)0, at + Third);
            if (end < 0 || end + 1 + Behind > raw.Length) return false;
            all.AddRange([(at, 0x14), (at + 0x14, 0x14), (at + Third, end - at - Third)]);
            at = end + 1 + Behind;
            return true;
        }

        int place = 8;
        if (raw[2] == 0x61) return Avatar(ref place) ? all : null; // bytes behind it are read by nobody
        if (raw.Length < 20) return null;
        place = 12 + BitConverter.ToInt32(raw, 8) * 0x1C;
        place += 4 + BitConverter.ToInt32(raw, place) * 0x10;
        int count = BitConverter.ToInt32(raw, place);
        place += 4;
        for (int i = 0; i < count; i++)
        {
            int size = BitConverter.ToInt32(raw, place + 0x14);
            all.Add((place + 0x18, size));
            place += 0x18 + size;
            if (!Avatar(ref place)) return null;
        }

        return all;
    }

    // In a message of numbers alone nothing else is another one than those of players: a number taken for one that is none would spoil the playing, and can hide a real one that lies across it.
    private void Others(byte[] raw, byte[] kept, HashSet<uint> objects)
    {
        int opcode = BitConverter.ToUInt16(raw, 2);
        if (raw.Length != kept.Length || opcode == 0x05 || !s_numbersAlone.Contains(opcode)) return;
        for (int i = 4; i < raw.Length; i++)
        {
            if (raw[i] == kept[i]) continue;
            bool his = false;
            for (int from = Math.Max(4, i - 3); !his && from <= i && from + 4 <= raw.Length; from++)
            {
                uint little = BitConverter.ToUInt32(raw, from), big = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(little);
                his = IsPlayer(little) && objects.Contains(little) || IsPlayer(big) && objects.Contains(big);
            }

            if (!his && kept[i] != 0) Count(_numbers, opcode.ToString("X2") + " has another number that is no player's"); // what nobody read is 0
        }
    }

    private void Numbers(byte[] kept, HashSet<uint> players, string way)
    {
        for (int i = 4; i + 4 <= kept.Length; i++)
        {
            uint little = BitConverter.ToUInt32(kept, i);
            if (players.Contains(little) || players.Contains(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(little))) Count(_numbers, way + BitConverter.ToUInt16(kept, 2).ToString("X2") + " at " + (i < 40 ? i.ToString("X") : "28 or more"));
        }
    }

    // The texts of the tree this frame went into that stand in the frame, by the name of their property.
    private List<(string Property, byte[] Value)> TextsOf(byte[] raw)
    {
        uint id = BitConverter.ToUInt32(raw, 4);
        var tree = raw[2] == 0x1C ? Client.LocalPlayer.PlayerVar : id == 0 ? Client.LocalPlayer.Player : Client.FindClientObjectByObjectId(id) is { } its ? its.AuxDataTree : null;
        List<(string Property, byte[] Value)> all = [];
        if (tree == null) return all;
        var lookup = EnbAuxDataLookup.Of(tree);
        for (int i = 0; i < lookup->PropertyCount; i++)
        {
            var text = EnbAuxDataString.From(lookup->Resolve(i));
            if (text == null || *text->Value == 0) continue;
            byte[] value = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text->Value).ToArray();
            if (raw.AsSpan(10).IndexOf(value) >= 0) all.Add((Marshal.PtrToStringAnsi((nint)text->Property.Name.Text)!, value));
        }

        return all;
    }
}
