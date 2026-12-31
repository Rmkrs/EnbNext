using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>J4: the black box, and that nobody's name and no chat comes into it. A whole session with real frames: EnbHostLoopTests.TheWayOverSeveralSectors.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextBlackBoxTests : EnbEffectPacketTestBase, IDisposable
{
    private readonly List<byte[]> _heard = [];

    public NextBlackBoxTests() => EnbFrameTexts.Tell(frame => _heard.Add(frame.ToArray()));

    void IDisposable.Dispose()
    {
        EnbFrameTexts.Tell(null);
        Dispose();
    }

    private byte[] Hear(short opcode, EnbPacketTestFrame body)
    {
        _heard.Clear();
        Run(opcode, body);
        EnbFrameTexts.Finish();
        return Assert.Single(_heard);
    }

    private static bool Has(byte[] all, string text) => all.AsSpan().IndexOf(Encoding.Latin1.GetBytes(text)) >= 0;

    // Properties by their number: this many, each with its data; none that only became valid, none that is not any more.
    private static EnbPacketTestFrame Ship(EnbClientGameObject of, int id, params (string Name, object Value)[] values)
    {
        var data = new EnbPacketTestFrame().Byte(0).Int(values.Length);
        foreach (var (name, value) in values)
        {
            data.Int(PropertyOf(of, name)->Index);
            if (value is string text) data.Shared(text);
            else data.Int((int)value);
        }

        data.Int(0, 0);
        return new EnbPacketTestFrame().Int(id).Short((short)data.Length).Append(data);
    }

    // The first one of that name: the ship's own.
    private static EnbAuxDataProperty* PropertyOf(EnbClientGameObject of, string name)
    {
        var lookup = EnbAuxDataLookup.Of(of.AuxDataTree);
        for (int i = 0; i < lookup->PropertyCount; i++)
        {
            var one = lookup->Resolve(i);
            if (one != null && Marshal.PtrToStringAnsi((nint)one->Name.Text) == name) return one;
        }

        throw new InvalidOperationException("no " + name);
    }

    /// <summary>The names in the tree of a ship are other words of the same length, the same word always the same one, and the client itself reads the real ones. What is a number, and the game's own words, stay byte for byte.</summary>
    [Fact]
    public void ANameInATreeIsAnotherOne()
    {
        var ship = Add(5);
        var sent = Ship(ship, 5, ("Name", "Zorblax Quendil"), ("Owner", "quendil"), ("CombatLevel", 42), ("FactionIdentifier", "Vrix"));
        byte[] kept = Hear(0x1B, sent), raw = [.. BitConverter.GetBytes((short)(sent.Length + 4)), 0x1B, 0, .. sent.ToArray()];
        Assert.Equal(raw.Length, kept.Length);
        Assert.False(Has(kept, "Zorblax") || Has(kept, "uendil"));
        Assert.True(Has(kept, "Vrix"));
        int name = raw.AsSpan().IndexOf("Zorblax Quendil"u8), owner = raw.AsSpan().LastIndexOf("quendil"u8);
        Assert.Equal(Encoding.Latin1.GetString(kept, name + 8, 7), Encoding.Latin1.GetString(kept, owner, 7), ignoreCase: true);
        Assert.Equal(' ', (char)kept[name + 7]);
        for (int i = 0; i < raw.Length; i++) if (i < name || i >= name + 15 && i < owner || i >= owner + 7) Assert.Equal(raw[i], kept[i]);
        Assert.Equal("Zorblax Quendil", Marshal.PtrToStringAnsi((nint)EnbAuxDataString.From(PropertyOf(ship, "Name"))->Value));
    }

    /// <summary>Two sessions make two words of one name, so nobody can try names and look for them.</summary>
    [Fact]
    public void TheNextSessionHasOtherWords()
    {
        var ship = Add(5);
        byte[] first = Hear(0x1B, Ship(ship, 5, ("Name", "Zorblaxian"))), again = Hear(0x1B, Ship(ship, 5, ("Name", "Zorblaxian")));
        Assert.Equal(first, again);
        EnbFrameTexts.Tell(frame => _heard.Add(frame.ToArray()));
        Assert.NotEqual(first, Hear(0x1B, Ship(ship, 5, ("Name", "Zorblaxian"))));
    }

    /// <summary>A tree that nobody has, so that nobody reads it, is left out: what stands in it is not known.</summary>
    [Fact]
    public void ATreeThatIsNotReadIsLeftOut()
    {
        var ship = Add(5);
        var frame = Ship(ship, 77, ("Name", "Zorblax"));
        Assert.Equal([.. BitConverter.GetBytes((short)(frame.Length + 4)), 0x1B, 0], Hear(0x1B, frame));
    }

    /// <summary>A frame that breaks off inside a text, wherever, and each of the texts of a ship's tree and of the player's own: nobody has told of the part that came, so nothing of the frame stays.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATextThatIsCutOffIsLeftOut(bool own)
    {
        var ship = Add(5);
        Client.LocalPlayer.Initialize(1);
        try
        {
            var lookup = EnbAuxDataLookup.Of(own ? Client.LocalPlayer.Player : ship.AuxDataTree);
            HashSet<string> names = [];
            for (int i = 0; i < lookup->PropertyCount; i++)
            {
                var one = lookup->Resolve(i);
                if (EnbAuxDataString.From(one) == null || !names.Add(Marshal.PtrToStringAnsi((nint)one->Name.Text)!)) continue;
                var data = new EnbPacketTestFrame().Byte(0).Int(2, one->Index).Shared("before").Int(one->Index).Shared("Zorblaxian Quendil").Int(0, 0);
                var frame = new EnbPacketTestFrame().Int(own ? 0 : 5).Short((short)data.Length).Append(data);
                Assert.Equal(frame.Length + 4, Hear(0x1B, frame).Length); // whole, it stays
                for (int cut = 7; cut < frame.Length; cut += 3)
                {
                    _heard.Clear();
                    var packet = frame.Make(0x1B, cut);
                    Assert.True(packet->Vt->ProcessPacket(packet, Client));
                    EnbPacket.Delete(packet);
                    EnbFrameTexts.Finish();
                    Assert.Equal([(byte)(cut + 4), 0, 0x1B, 0], Assert.Single(_heard));
                }
            }

            Assert.True(names.Count > 3 && names.Contains("Name"), string.Join(" ", names));
        }
        finally { Client.LocalPlayer.Destroy(); }
    }

    /// <summary>A number of a property that is not there ends the reading of a tree: what lies behind it was read by nobody.</summary>
    [Fact]
    public void ATreeThatIsNotReadToItsEndIsLeftOut()
    {
        Add(5);
        var data = new EnbPacketTestFrame().Byte(0).Int(1, 999999).Shared("Zorblaxian");
        Assert.Equal(4, Hear(0x1B, new EnbPacketTestFrame().Int(5).Short((short)data.Length).Append(data)).Length);
    }

    /// <summary>The same for the other messages with texts: cut off anywhere, and a text longer than the client takes.</summary>
    [Fact]
    public void AMessageThatIsCutOffIsLeftOut()
    {
        var lounge = new EnbPacketTestFrame().Int(1, 0, 0, 1).Int(1, 2, 3, 4, 5, 8).Chars("Yolanthe").Append(Avatar());
        foreach (var (opcode, body, from) in new[] { ((short)0x61, new EnbPacketTestFrame().Int(9).Append(Avatar()), 5), ((short)0xB2, new EnbPacketTestFrame().Int(5).Chars("Zorblax").Byte(new byte[0x20 - 7]).Float(1, 2, 3), 5), ((short)0x52, lounge, 17) })
        {
            Assert.Equal(body.Length + 4, Made(opcode, body).Length);
            for (int cut = from; cut < body.Length; cut++)
            {
                _heard.Clear();
                EnbPacket.Delete(body.Make(opcode, cut));
                EnbFrameTexts.Finish();
                Assert.True(Assert.Single(_heard).Length == 4, $"{opcode:X2} at {cut}");
            }
        }

        Assert.Equal(4, Made(0x52, new EnbPacketTestFrame().Int(1, 0, 0, 1).Int(1, 2, 3, 4, 5, 0x134).Chars(string.Concat(Enumerable.Repeat("Zorblax ", 100)))).Length);
    }

    /// <summary>The number of a player is another one, the same wherever it stands and in both orders, in what the server sends and in what the client does; the next session has another. What is no player's stays, also a float with the same highest byte.</summary>
    [Fact]
    public void TheNumberOfAPlayerIsAnotherOne()
    {
        const int Player = 0x40123456;
        uint Of()
        {
            uint other = BitConverter.ToUInt32(Made(0x37, new EnbPacketTestFrame().Int(Player)), 4);
            Assert.Equal((0x40u, false), (other >> 24, other == Player));
            Assert.Equal(BitConverter.GetBytes(other).Reverse(), Made(0xA2, new EnbPacketTestFrame().Net(Player).Int(3))[4..8]);
            byte[] sent = [28, 0, 0x2C, 0, 0x56, 0x34, 0x12, 0x40, 3, 0, 0, 0, .. BitConverter.GetBytes(Player), 1, 0, 0, 0, 5, 0, 0, 0, 0, 0, 0x40, 0x40];
            byte[] to = new byte[64];
            Assert.Equal([28, 0, 0x2C, 0, 0, 0, 0, 0, 3, 0, 0, 0, .. BitConverter.GetBytes(other), 1, 0, 0, 0, 5, 0, 0, 0, 0, 0, 0x40, 0x40], to[..NextRecording.HeadOf(true, sent, to)]);
            return other;
        }

        uint first = Of();
        Assert.Equal(first, Of());
        EnbFrameTexts.Tell(frame => _heard.Add(frame.ToArray()));
        Assert.NotEqual(first, Of());
        // The other one that is his: 0x05, which the client answers with 0x06.
        byte[] start = Made(0x05, new EnbPacketTestFrame().Int(4711))[4..], answer = new byte[64];
        Assert.NotEqual(BitConverter.GetBytes(4711), start);
        Assert.Equal(start, answer[..NextRecording.HeadOf(true, [20, 0, 0x12, 0, 1, 2, 3, 4, 5, 0, 0, 0, .. BitConverter.GetBytes(4711), 0, 0, 0, 0], answer)][12..16]);
        Assert.Equal(start.Reverse(), answer[..NextRecording.HeadOf(true, [24, 0, 0x5A, 0, 1, 2, 3, 4, 5, 0, 0, 0, .. BitConverter.GetBytes(4711).Reverse(), 0, 0, 0, 7, 1, 0, 0, 0], answer)][12..16]);
        Assert.Equal(start, answer[..NextRecording.HeadOf(true, [16, 0, 6, 0, 1, 2, 3, 4, 5, 0, 0, 0, .. BitConverter.GetBytes(4711)], answer)][12..]);
    }

    /// <summary>Messages that spoke of a player before one that says whose number it is: in the file his number is another one there too. And -1 is nobody.</summary>
    [Fact]
    public void ANumberThatIsLearntLateIsAnotherOneInTheFile()
    {
        using var box = new NextBlackBox(static text => throw new InvalidOperationException(text));
        ((IEnbHostFeature)box.Recording).Session(null!);
        Frame(0xA2, new EnbPacketTestFrame().Net(0x40123456).Int(-1));
        Frame(0x37, new EnbPacketTestFrame().Int(-1));
        Frame(0x37, new EnbPacketTestFrame().Int(0x40123456));
        ((IEnbHostFeature)box.Recording).End(TimeSpan.FromSeconds(5));
        using var file = new MemoryStream();
        Assert.NotNull(box.Write(file));
        byte[][] all = [.. Read(file.ToArray()).Where(static x => x.Kind == NextRecording.Kind.Frame).Select(static x => x.What)];
        Assert.Equal([0xFF, 0xFF, 0xFF, 0xFF], all[0][8..12]);
        Assert.Equal([0xFF, 0xFF, 0xFF, 0xFF], all[1][4..8]);
        Assert.NotEqual(BitConverter.GetBytes(0x40123456), all[2][4..8]);
        Assert.Equal(all[2][4..8], all[0][4..8].Reverse());
    }

    /// <summary>A sound is a file of the game's; anything else in its place is left out.</summary>
    [Fact]
    public void OnlyTheNameOfASoundFileStays()
    {
        static EnbPacketTestFrame Sound(string name) => new EnbPacketTestFrame().Int(name.Length).Chars(name).Int(1).Byte(0);
        Assert.True(Has(Made(0x6A, Sound("success_1.wav")), "success_1.wav"));
        Assert.True(Has(Made(0x6A, Sound("Under_Attack")), "Under_Attack"));
        Assert.Equal(4, Made(0x6A, Sound("Zorblax Quendil")).Length);
        Assert.Equal(4, Made(0x6A, Sound("Zorblaxian")).Length);
        Assert.Equal(4, Made(0x6A, Sound("Zorblax says.wav")).Length);
        Assert.False(Has(Made(0x6A, Sound("a.wav\0Zorblax")), "Zorblax"));
    }

    /// <summary>A player of whom nothing has said before whose number it is, in each message that names an object, at its place: his number is another one.</summary>
    [Fact]
    public void APlayerIsKnownWhereverHeIsNamed()
    {
        const int Player = 0x40123456, Second = 0x40654321;
        byte[] none = new byte[80];
        foreach (var (opcode, body) in new (short, EnbPacketTestFrame)[]
        {
            (0x3E, new EnbPacketTestFrame().Short(0).Int(Player).Byte(none[..40])), (0x3F, new EnbPacketTestFrame().Int(Player).Byte(none[..48])), (0x41, new EnbPacketTestFrame().Int(Second, Player).Byte(none[..12])),
            (0x46, new EnbPacketTestFrame().Int(5).Byte(none[..52]).Int(Player, 0)), (0x09, new EnbPacketTestFrame().Byte(0).Int(Player).Short(1)), (0x0B, new EnbPacketTestFrame().Short(0).Int(Second, Player).Short(1).Byte(0)),
            (0x64, new EnbPacketTestFrame().Int(1, 2, 3, 4, Second, Player)), (0x89, new EnbPacketTestFrame().Net(Player).Int(1).Byte(0)), (0x8A, new EnbPacketTestFrame().Net(2, Second).Int(1).Net(Player).Int(1)),
            (0x8B, new EnbPacketTestFrame().Byte(1).Net(2, Second, Player)), (0x19, new EnbPacketTestFrame().Int(5, Player)), (0x4A, new EnbPacketTestFrame().Net(5, Player, 1)), (0x69, new EnbPacketTestFrame().Byte(1).Int(Player)), (0x92, new EnbPacketTestFrame().Net(1, Player)),
        })
        {
            EnbFrameTexts.Tell(frame => _heard.Add(frame.ToArray()));
            byte[] kept = Made(opcode, body), raw = body.ToArray();
            Assert.True(kept.Length == raw.Length + 4, $"{opcode:X2} is left out");
            Assert.True(kept.AsSpan(4).SequenceEqual(Others(raw)), $"{opcode:X2} is not what it was with the other numbers");
        }

        foreach (var (opcode, body) in new (byte, EnbPacketTestFrame)[] { (0x2C, new EnbPacketTestFrame().Int(5, 1, Player, 0)), (0x5A, new EnbPacketTestFrame().Net(5, Player).Int(1)), (0x17, new EnbPacketTestFrame().Int(5, Player)), (0x18, new EnbPacketTestFrame().Int(5, Player)), (0x51, new EnbPacketTestFrame().Int(5, Player)) })
        {
            EnbFrameTexts.Tell(frame => _heard.Add(frame.ToArray()));
            byte[] to = new byte[64], raw = [(byte)(12 + body.Length), 0, opcode, 0, 0, 0, 0, 0, 1, 0, 0, 0, .. body.ToArray()], kept = to[..NextRecording.HeadOf(true, raw, to)];
            Assert.True(kept.Length == raw.Length && kept.AsSpan(16).SequenceEqual(Others(raw).AsSpan(16)), $"sent {opcode:X2} is not what it was with the other numbers"); // who sends it is looked at above
        }

        // The same message with the other number at each place of the two, and nothing else another.
        static byte[] Others(byte[] raw)
        {
            byte[] all = [.. raw];
            foreach (int number in new[] { Player, Second })
            {
                byte[] real = BitConverter.GetBytes(number), other = [.. real];
                EnbFrameTexts.Players(other);
                for (int way = 0; way < 2; way++, Array.Reverse(real), Array.Reverse(other))
                    for (int at; (at = all.AsSpan().IndexOf(real)) >= 0;)
                    {
                        Assert.NotEqual(real, other);
                        other.CopyTo(all, at);
                    }
            }

            return all;
        }
    }

    /// <summary>Turned on in the middle the box learns the objects the client has.</summary>
    [Fact]
    public void WhoIsThereAlreadyIsKnown()
    {
        Add(0x40123456);
        Client.LocalPlayer.Initialize(1);
        try
        {
            byte[] number = BitConverter.GetBytes(0x40123456);
            EnbFrameTexts.Players(number);
            Assert.Equal(BitConverter.GetBytes(0x40123456), number);
            NextRecording.LearnAll(Client);
            EnbFrameTexts.Players(number);
            Assert.NotEqual(BitConverter.GetBytes(0x40123456), number);
        }
        finally { Client.LocalPlayer.Destroy(); }
    }

    /// <summary>More players than there is room for: their messages are left out.</summary>
    [Fact]
    public void WithoutRoomForANumberItsMessageIsLeftOut()
    {
        for (int i = 1; i < 0x4000; i++) EnbFrameTexts.Learn(0x40000000u + (uint)i);
        Assert.Equal(8, Made(0x37, new EnbPacketTestFrame().Int(0x40000005)).Length);
        Assert.Equal(4, Made(0x37, new EnbPacketTestFrame().Int(0x41000005)).Length);
        Assert.Equal(8, Made(0x37, new EnbPacketTestFrame().Int(5)).Length);
    }

    /// <summary>The name painted on a ship: also when it fills its field, and when an older one shows behind it.</summary>
    [Fact]
    public void TheNameOnAShipIsAnotherOne()
    {
        Add(5);
        byte[] kept = Made(0xB2, new EnbPacketTestFrame().Int(5).Chars("Zorblax\0uendil").Byte(new byte[0x20 - 14]).Float(1, 2, 3));
        Assert.False(Has(kept, "Zorblax") || Has(kept, "uendil"));
        Assert.Equal(new byte[0x20 - 7], kept[(8 + 7)..(8 + 0x20)]);
        Assert.Equal([5, 0, 0, 0], kept[4..8]);
        Assert.Equal(new EnbPacketTestFrame().Float(1, 2, 3).ToArray(), kept[^12..]);
        Assert.False(Has(Made(0xB2, new EnbPacketTestFrame().Int(5).Chars(new string('Q', 0x20)).Float(1, 2, 3)), "QQ"));
    }

    // A packet that is made and not carried out: some want more of a client than there is here.
    private byte[] Made(short opcode, EnbPacketTestFrame body)
    {
        _heard.Clear();
        EnbPacket.Delete(body.Make(opcode));
        EnbFrameTexts.Finish();
        return Assert.Single(_heard);
    }

    /// <summary>The looks of an avatar: two names of a fixed size and one with its 0.</summary>
    [Fact]
    public void TheNamesOfAnAvatarAreOthers()
    {
        byte[] numbers = Numbers;
        var body = new EnbPacketTestFrame().Int(9).Append(Avatar());
        byte[] kept = Made(0x61, body), raw = body.ToArray();
        Assert.Equal(raw.Length + 4, kept.Length);
        Assert.False(Has(kept, "Zorblax") || Has(kept, "Quendil") || Has(kept, "Vrixxian"));
        Assert.Equal(raw[0x2C..(0x2C + numbers.Length - Behind)], kept[0x30..(0x30 + numbers.Length - Behind)]);
        Assert.Equal(raw[^Behind..], kept[^Behind..]);
    }

    private const int Behind = 40; // the ten numbers behind the third name
    private static byte[] Numbers => [.. Enumerable.Range(0, 0xF1 - 0x29).Select(static i => (byte)(i % 5 + 1))];
    private static EnbPacketTestFrame Avatar() => new EnbPacketTestFrame().Chars("Zorblax").Byte(new byte[0x14 - 7]).Chars("Quendil").Byte(new byte[0x14 - 7]).Byte(Numbers[..^Behind]).Text("Vrixxian").Byte(Numbers[^Behind..]);

    /// <summary>Those in the lounge of a station: what each says or is called, and his looks. All numbers stay.</summary>
    [Fact]
    public void TheTextsInTheLoungeAreOthers()
    {
        var body = new EnbPacketTestFrame().Int(1, 0, 0, 2);
        for (int i = 0; i < 2; i++) body.Int(1, 2, 3, 4, 5, 8).Chars("Yolanthe").Append(Avatar());
        byte[] kept = Made(0x52, body), raw = body.ToArray();
        Assert.Equal(raw.Length + 4, kept.Length);
        Assert.False(Has(kept, "Yolanthe") || Has(kept, "Zorblax") || Has(kept, "Quendil") || Has(kept, "Vrixxian"));
        Assert.Equal(raw[..(16 + 24)], kept[4..(20 + 24)]);
        Assert.Equal(raw[^Behind..], kept[^Behind..]);
    }

    /// <summary>Of what people say, of what is not on the list and of what nobody knows there is the size and the kind alone; in what has numbers alone, what the client does not read is 0.</summary>
    [Fact]
    public void ChatIsLeftOut()
    {
        foreach (short opcode in new short[] { 0x1D, 0x1E, 0x20, 0x21, 0x22, 0x23, 0x24, 0x33, 0x36, 0x38, 0x53, 0x54, 0x5F, 0x62, 0x6F, 0x70, 0x75, 0x76, 0x81, 0x83, 0x85, 0x90, 0x91, 0x93, 0x94, 0xA4, 0xA5, 0xA6, 0xB7, 0xB8, 0xBE, 0xC8, 0xCC, 0xD0, 0xD2, 0xD3, 0xD8, 0xEA, 0xEB, 0x1234 })
            Assert.Equal(EnbFrameTexts.Rule.LeftOut, EnbFrameTexts.RuleOf(opcode));
        byte[] kept = Made(0x20, new EnbPacketTestFrame().Text("Zorblax says hello").Text("").Int(1, 2));
        Assert.Equal([32, 0, 0x20, 0], kept);
        kept = Made(0x07, new EnbPacketTestFrame().Int(5).Chars("Zorblax"));
        Assert.Equal([15, 0, 7, 0, 5, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], kept);
    }

    /// <summary>Of the numbers of a handoff the sector alone stays: one is the character's, 0x14 bytes are the ticket, and of others nobody knows what they are. The names of the sectors stay.</summary>
    [Fact]
    public void AHandoffHasNoTicket()
    {
        byte[] join = [.. Enumerable.Repeat((byte)0xEE, 0x40)], kept = Made(0x3A, new EnbPacketTestFrame().Byte(join).Shared("Luna").Shared("Sol").Shared("Orsini").Shared("Sol"));
        for (int i = 0; i < 0x40; i++) Assert.Equal(i is >= 0x14 and < 0x18 ? 0xEE : 0, kept[4 + i]);
        Assert.True(Has(kept, "Luna") && Has(kept, "Orsini"));
    }

    /// <summary>Of a datagram its head, without whose it is; behind it only what the client sends that is numbers alone.</summary>
    [Fact]
    public void OfADatagramItsHeadStays()
    {
        static byte[] Head(bool outwards, int opcode)
        {
            byte[] datagram = [20, 0, (byte)opcode, (byte)(opcode >> 8), 9, 9, 9, 9, 3, 0, 0, 0, 0, 0, 0, 0, 5, 6, 7, 8];
            Span<byte> to = stackalloc byte[64];
            return to[..NextRecording.HeadOf(outwards, datagram, to)].ToArray();
        }

        foreach (int opcode in new[] { 0x2016, 0x201A, 0x1D, 0x12 }) Assert.Equal([20, 0, (byte)opcode, (byte)(opcode >> 8), 0, 0, 0, 0, 3, 0, 0, 0], Head(false, opcode));
        foreach (int opcode in new[] { 0x33, 0xA3, 0x02, 0x98, 0x2004 }) Assert.Equal(12, Head(true, opcode).Length);
        Assert.Equal([20, 0, 0x12, 0, 0, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0, 5, 6, 7, 8], Head(true, 0x12));
    }

    /// <summary>A frame costs nothing of the heap, with a listener or without.</summary>
    [Fact]
    public void AFrameMakesNothing()
    {
        var ship = Add(5);
        var body = Ship(ship, 5, ("Name", "Zorblax Quendil"), ("CombatLevel", 3));
        long bytes = 0;
        foreach (bool on in new[] { true, false })
        {
            EnbFrameTexts.Tell(on ? frame => bytes += frame.Length : null);
            byte* frame = body.Frame(0x1B);
            void Work()
            {
                var packet = EnbPacketFactory.FromFrame(frame);
                packet->Vt->ProcessPacket(packet, Client);
                EnbPacket.Delete(packet);
                EnbFrameTexts.Finish();
            }

            for (int i = 0; i < 50; i++) Work();
            EnbAllocations.None(500, Work);
            EnbRetailHeap.FreeMemory(frame);
        }

        Assert.True(bytes > 0);
    }

    // ---- the box

    private static void Move(NextRecording recording, float x)
    {
        SDL.SDL_Event e = default;
        e.type = (uint)SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION;
        e.motion.x = x;
        recording.Heard(in e);
    }

    internal static void Frame(short opcode, EnbPacketTestFrame body)
    {
        EnbPacket.Delete(body.Make(opcode));
        EnbFrameTexts.Finish();
    }

    /// <summary>What went in comes out of the file, in its order and byte for byte, also what was still on its way; and the file can be made again.</summary>
    [Fact]
    public void AFileHasWhatWentIn()
    {
        string folder = Path.Combine(Path.GetTempPath(), "enb-blackbox-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var box = new NextBlackBox(static text => throw new InvalidOperationException(text));
            Assert.Null(box.Save(folder));
            Assert.Empty(Directory.GetFiles(folder));
            ((IEnbHostFeature)box.Recording).Session(null!);
            for (int i = 0; i < 30_000; i++)
            {
                Move(box.Recording, i * i * .37f);
                if (i % 100 == 0) Frame(0x07, new EnbPacketTestFrame().Int(i));
                if (i % 5000 == 4999) Thread.Sleep(400); // the thread that packs takes it by quarters of a second
            }

            Thread.Sleep(1300);
            var first = box.Save(folder)!.Value;
            var second = box.Save(folder)!.Value;
            Assert.NotEqual(first.Path, second.Path);
            Assert.Equal(2, Directory.GetFiles(folder).Length);
            foreach (var saved in new[] { first, second })
            {
                byte[] file = File.ReadAllBytes(saved.Path);
                Assert.Equal((file.LongLength, true), (saved.Size, saved.CanBePlayed));
                Assert.Equal((1, 64, 1), (BitConverter.ToInt32(file, 8), BitConverter.ToInt32(file, 12), BitConverter.ToInt32(file, 16)));
                Assert.Equal((0x1F, 0x8B), (file[64], file[65]));
                Assert.InRange(BitConverter.ToInt32(file, 20), 1000, 120_000);
                Assert.InRange(new DateTime(BitConverter.ToInt64(file, 24)), DateTime.UtcNow.AddMinutes(-2), DateTime.UtcNow);
                var all = Read(file);
                Assert.Equal(Enumerable.Range(0, 30_000).Select(static i => i * i * .37f), all.Where(static x => x.Kind == NextRecording.Kind.Event).Select(static x => BitConverter.ToSingle(x.What, 4)));
                Assert.Equal(Enumerable.Range(0, 300).Select(static i => i * 100), all.Where(static x => x.Kind == NextRecording.Kind.Frame).Select(static x => BitConverter.ToInt32(x.What, 4)));
                Assert.True(all.Zip(all.Skip(1)).All(static x => x.First.When <= x.Second.When));
            }
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    /// <summary>What is too old goes. The messages stay from the last entry into a sector on that lies before it, so that a playing has its beginning; those before go.</summary>
    [Fact]
    public void WhatIsTooOldGoes()
    {
        using var box = new NextBlackBox(static _ => { }) { Keeps = TimeSpan.FromSeconds(2) };
        ((IEnbHostFeature)box.Recording).Session(null!);
        var handoff = new EnbPacketTestFrame().Byte(new byte[0x40]).Shared("a").Shared("b").Shared("c").Shared("d");
        Move(box.Recording, 1);
        Frame(0x07, new EnbPacketTestFrame().Int(1));
        Thread.Sleep(1500);
        Frame(0x3A, handoff);
        Frame(0x07, new EnbPacketTestFrame().Int(2));
        for (int i = 0; i < 5; i++)
        {
            Thread.Sleep(1100);
            Move(box.Recording, 100 + i);
        }

        Thread.Sleep(600);
        using var file = new MemoryStream();
        Assert.True(box.Write(file)!.Value.Plays);
        var all = Read(file.ToArray());
        var moves = all.Where(static x => x.Kind == NextRecording.Kind.Event).Select(static x => BitConverter.ToSingle(x.What, 4)).ToArray();
        Assert.Equal(104, moves[^1]);
        Assert.InRange(moves.Length, 1, 4);
        Assert.Equal([0x3A, 0x07], all.Where(static x => x.Kind == NextRecording.Kind.Frame).Select(static x => (int)x.What[2]));
        Assert.Equal(2, BitConverter.ToInt32(all.Last(static x => x.Kind == NextRecording.Kind.Frame).What, 4));
    }

    /// <summary>More messages than there is room for: the oldest go, the box does not grow, and the file says that it cannot be played.</summary>
    [Fact]
    public void ItDoesNotGrow()
    {
        using var box = new NextBlackBox(static _ => { });
        ((IEnbHostFeature)box.Recording).Session(null!);
        var random = new Random(1);
        byte[] noise = new byte[8000];
        for (int i = 0; i < 1500; i++)
        {
            random.NextBytes(noise);
            var map = new EnbPacketTestFrame().Int(i, noise.Length).Byte(noise).Make(0x97);
            EnbFrameTexts.BeginTree(); // as its handler does
            EnbFrameTexts.EndTree(true, noise.Length);
            EnbPacket.Delete(map);
            EnbFrameTexts.Finish();
            if (i % 100 == 99) Thread.Sleep(300);
        }

        Thread.Sleep(600);
        Assert.InRange(box.Bytes, 7 << 20, 12 << 20);
        using var file = new MemoryStream();
        Assert.False(box.Write(file)!.Value.Plays);
        Assert.Equal(0, BitConverter.ToInt32(file.ToArray(), 16));
        int[] left = [.. Read(file.ToArray()).Where(static x => x.Kind == NextRecording.Kind.Frame).Select(static x => BitConverter.ToInt32(x.What, 4))];
        Assert.Equal(Enumerable.Range(1500 - left.Length, left.Length), left);
        Assert.InRange(left.Length, 700, 1100);
    }

    /// <summary>All pieces of a file, in the order of their time.</summary>
    internal static List<(NextRecording.Kind Kind, long When, byte[] What)> Read(byte[] file)
    {
        Assert.Equal("ENBBOX1\n"u8.ToArray(), file[..8]);
        using var whole = new MemoryStream();
        using (var from = new GZipStream(new MemoryStream(file, BitConverter.ToInt32(file, 12), file.Length - BitConverter.ToInt32(file, 12)), CompressionMode.Decompress)) from.CopyTo(whole);
        byte[] plain = whole.ToArray();
        Assert.Equal(BitConverter.ToInt64(file, 32), plain.LongLength);
        Assert.Equal("ENBREC2\n"u8.ToArray(), plain[..8]);
        List<(NextRecording.Kind Kind, long When, byte[] What)> all = [];
        for (int at = 24; at < plain.Length;)
        {
            int kind = plain[at], length = BitConverter.ToInt32(plain, at + 1);
            var what = plain.AsSpan(at + 13, length);
            if (kind < NextBlackBox.Columns) all.Add(((NextRecording.Kind)kind, BitConverter.ToInt64(plain, at + 5), what.ToArray()));
            else
            {
                int count = BitConverter.ToInt32(what), body = BitConverter.ToInt32(what[4..]), row = 8 + (body + 3 & ~3);
                what = what[8..];
                byte[] rows = new byte[count * row];
                for (int w = 0; w < row / 4; w++)
                    for (int i = 0, last = 0; i < count; i++)
                    {
                        uint one = 0;
                        for (int k = 0; k < 4; k++) one |= (uint)what[(w * 4 + k) * count + i] << 8 * k;
                        BinaryPrimitives.WriteInt32LittleEndian(rows.AsSpan(i * row + w * 4), last += (int)(one >> 1) ^ -(int)(one & 1));
                    }

                for (int i = 0; i < count; i++) all.Add(((NextRecording.Kind)(kind & 0x7F), BitConverter.ToInt64(rows, i * row), rows[(i * row + 8)..(i * row + 8 + body)]));
            }

            at += 13 + length;
        }

        return [.. all.OrderBy(static x => x.When)];
    }

    /// <summary>What a whole session left, with the frames the server sent: no name of an avatar, no line of the chat and no ticket, and every message there or told of. Nothing of a name is ever printed.</summary>
    internal static void Holds(NextBlackBox box, byte[][] frames, byte[][] tickets, ITestOutputHelper output)
    {
        using var file = new MemoryStream();
        var made = box.Write(file)!.Value;
        Assert.True(made.Plays);
        var all = Read(file.ToArray());
        output.WriteLine($"black box: {made.Size} bytes, {made.Length.TotalSeconds:0.0} s, {box.Bytes >> 10} KB in memory; " + string.Join(", ", all.GroupBy(static x => x.Kind).Select(static g => $"{g.Key} {g.Count()}")));
        byte[][] kept = [.. all.Where(static x => x.Kind == NextRecording.Kind.Frame).Select(static x => x.What)];
        Assert.True(kept.Length >= frames.Length, $"{kept.Length} of {frames.Length}");
        output.WriteLine("left out: " + string.Join(" ", kept.Where(static f => f.Length == 4 && BitConverter.ToUInt16(f) > 4).GroupBy(static f => BitConverter.ToUInt16(f, 2)).OrderBy(static g => g.Key).Select(static g => $"{g.Key:X2} x{g.Count()}")));
        HashSet<string> words = [];
        foreach (byte[] frame in frames)
        {
            int opcode = BitConverter.ToUInt16(frame, 2);
            if (opcode == 0x61) foreach (int at in new[] { 8, 8 + 0x14 }) Words(frame.AsSpan(at, 0x14));
            else if (opcode == 0xB2) Words(frame.AsSpan(8, 0x20));
            else if (opcode is 0x1D or 0x5F && frame.Length > 24) words.Add(Encoding.Latin1.GetString(frame, 8, frame.Length - 9)); // a line of the chat, whole
        }

        // Somebody can be called as a sector is; that word is the game's, and stays where a sector is meant.
        words.RemoveWhere(w => frames.Any(f => BitConverter.ToUInt16(f, 2) == 0x97 && Has(f, w)));
        byte[] whole = [.. all.SelectMany(static x => x.What)];
        int found = words.Count(w => whole.AsSpan().IndexOf(Encoding.Latin1.GetBytes(w)) >= 0);
        output.WriteLine($"{words.Count} names and lines, {found} of them in the file");
        Assert.True(words.Count > 0);
        Assert.Equal(0, found);
        foreach (byte[] ticket in tickets) if (ticket.Distinct().Count() > 2) Assert.Equal(-1, whole.AsSpan().IndexOf(ticket));

        void Words(ReadOnlySpan<byte> name)
        {
            int end = name.IndexOf((byte)0);
            foreach (string word in Encoding.Latin1.GetString(end < 0 ? name : name[..end]).Split(' ')) if (word.Length >= 5) words.Add(word);
        }
    }
}
