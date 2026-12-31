using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Buffers;

namespace EnbNext.Net7.Retail;

/// <summary>Next's own, for the black box: each frame of the server as the client reads it, without what people are called and what they say. Nothing is searched for: the few functions that read a text out of a frame tell where it lay (<see cref="Text"/>, <see cref="Fixed"/>, <see cref="Property"/>), and there it is written over in a copy, before anybody keeps it. Only opcodes of a list are kept, each looked at by
/// itself; of any other its size alone. What the client did not read is 0 in the copy, and a frame that breaks off before what the client wants of it is left out (<see cref="Short"/>): a part of a text could be in it that nobody told of. <para>Each word becomes another one of its length, the same as long as one and the same listener hears it. Which one hangs on a key that chance makes for each listener and that is
/// told nowhere, so nobody can try names and see what comes out. Monsters and stations have their names in the same places as players, so theirs go too; every number that says what a thing is stays.</para> <para>But the number of a player is his for good: it stands in each of his sessions, and would lead from one file to the next. Those of players have something in their highest byte, those of all other things have
/// not. Once such a one was where a frame names an object, or whose a datagram is (<see cref="Learn"/>), another number stands for it wherever it is, in both orders of its bytes; also that one hangs on the key.</para> <para>Off, a text that is read costs one look at a field. The client's thread alone.</para></summary>
public static unsafe class EnbFrameTexts
{
    /// <summary>What becomes of a frame.</summary>
    internal enum Rule : byte { LeftOut, Numbers, Told, OfTheGame, Handoff, AuxData, NameDecal, Sound, Map }

    /// <summary>A frame: what it had (its size with the 4 bytes of its head, 2 bytes; its opcode, 2), then its body, or nothing when it is left out.</summary>
    public delegate void Reader(ReadOnlySpan<byte> frame);

    private static readonly Rule[] s_rules = MakeRules();
    private static readonly byte[] s_key = new byte[32];
    private static byte[] s_frame = [];
    private static Reader? s_to;
    // The packet or its tree is being read now; the frame waits for its end; all that was read of it is known.
    private static bool s_reads, s_waits, s_known, s_broken;
    private static int s_length, s_read, s_from;
    private static Rule s_rule;
    // The players' numbers and what stands for each; open addressing, 0 is free. The thread of the network looks at it too, so an entry is there when its number is. Null as long as nobody hears.
    private const int Places = 0x4000;
    public sealed class Known
    {
        internal readonly uint[] Players = new uint[Places], Others = new uint[Places];
        internal int Count;
    }

    private static volatile Known? s_players;

    private static Rule[] MakeRules()
    {
        var rules = new Rule[0x100];
        // Numbers alone: none of their fields is a text.
        foreach (byte opcode in (ReadOnlySpan<byte>)[0x04, 0x05, 0x07, 0x08, 0x09, 0x0A, 0x0F, 0x10, 0x11, 0x19, 0x1F, 0x26, 0x2A, 0x2B, 0x2F, 0x30, 0x31, 0x32, 0x34, 0x37, 0x3C, 0x3E, 0x3F, 0x40, 0x41, 0x42, 0x46, 0x47, 0x4A, 0x4C, 0x4F, 0x50,
            0x56, 0x59, 0x5B, 0x5C, 0x60, 0x64, 0x66, 0x69, 0x6B, 0x7F, 0x89, 0x8A, 0x8B, 0x8C, 0x92, 0x99, 0x9A, 0x9C, 0x9E, 0xA0, 0xA2, 0xBA]) rules[opcode] = Rule.Numbers;
        // The looks of an avatar and those in the lounge: numbers, and texts that are told, each of which is replaced.
        rules[0x61] = rules[0x52] = Rule.Told;
        // Bones, parts of a model, sectors, kinds of items, gadgets: the game's own words.
        foreach (byte opcode in (ReadOnlySpan<byte>)[0x0B, 0x0C, 0x0D, 0x0E, 0x25, 0x67, 0xB4]) rules[opcode] = Rule.OfTheGame;
        rules[0x97] = Rule.Map; // systems, sectors, gates: a block that is read when it is carried out
        rules[0x3A] = Rule.Handoff;
        rules[0x1B] = rules[0x1C] = Rule.AuxData;
        rules[0xB2] = Rule.NameDecal;
        rules[0x6A] = Rule.Sound;
        return rules;
    }

    internal static Rule RuleOf(int opcode) => (uint)opcode < 0x100 ? s_rules[opcode] : Rule.LeftOut;

    /// <summary>Who gets them from now on, with a key of their own; null: nobody, and nothing is copied.</summary>
    public static void Tell(Reader? to)
    {
        s_to = to;
        s_frame = to is null ? [] : GC.AllocateUninitializedArray<byte>(0x10000);
        s_reads = s_waits = false;
        RandomNumberGenerator.Fill(s_key);
        if (to is not null) s_players = new(); // behind the end of a session it is there for who still saves it
    }

    /// <summary>The numbers of the players of this session, or of the one that has just ended.</summary>
    public static Known? Numbers => s_players;

    /// <summary>Nobody saves it any more.</summary>
    public static void Forget()
    {
        if (s_to is null) s_players = null;
    }

    /// <summary>A frame, before its packet is made of it.</summary>
    public static void Begin(byte* frame)
    {
        if (s_to is null) return;
        Finish();
        int size = *(ushort*)frame;
        if (size < 4) return;
        new ReadOnlySpan<byte>(frame, size).CopyTo(s_frame);
        (s_length, s_read, s_from, s_rule, s_known) = (size - 4, 0, 0, RuleOf(*(ushort*)(frame + 2)), false);
        s_broken = false;
        s_reads = s_waits = true;
        if (!LearnIn(false, *(ushort*)(frame + 2), new(frame + 4, s_length))) s_rule = Rule.LeftOut;
    }

    /// <summary>The numbers of objects in a message, at the places where its reader has them, of the server and of what the client sends; so nobody has to be there before he is spoken of, and none was when the box is turned on in the middle.
    /// The target of 0x0C and 0x0E lies behind texts, and their readers tell it. False: there is no room for one.</summary>
    public static bool LearnIn(bool sent, int opcode, ReadOnlySpan<byte> body)
    {
        // Two places, 1 higher than they are, 0 for none; then whether they are in the order of the network.
        (int First, int Second, bool Network) at = (sent, opcode) switch
        {
            (false, 0x04 or 0x07 or 0x08 or 0x10 or 0x11 or 0x1B or 0x1F or 0x26 or 0x2F or 0x30 or 0x31 or 0x32 or 0x37 or 0x3F or 0x40 or 0x47 or 0x59 or 0x61 or 0x99 or 0x9A or 0x9E or 0xA0 or 0xB2) => (1, 0, false),
            (false, 0x19 or 0x41) => (1, 5, false),
            (false, 0x46) => (1, 57, false), // behind the place and two numbers: what tows it
            (false, 0x09 or 0x69) => (2, 0, false), // behind a byte of flags
            (false, 0x3E) => (3, 0, false), // behind two
            (false, 0x0B) => (3, 7, false),
            (false, 0x0C or 0x0D or 0x0E) => (9, 0, false),
            (false, 0x64) => (17, 21, false),
            (false, 0x5B or 0x5C or 0x89 or 0x8C or 0xA2 or 0xB4) => (1, 0, true),
            (false, 0x4A) => (1, 5, true),
            (false, 0x92) => (5, 0, true),
            (true, 0x12 or 0x13 or 0x14 or 0x2E or 0x4E or 0x5D or 0x9D or 0x9F or 0xB9) => (1, 0, false),
            (true, 0x17 or 0x18 or 0x51) => (1, 5, false),
            (true, 0x1A) => (1, 5, false),
            (true, 0x2C) => (1, 9, false),
            (true, 0x5A) => (1, 5, true),
            (true, 0xA1) => (1, 0, true),
            _ => default,
        };
        if (at.First != 0 && !One(body, at.First - 1, at.Network) || at.Second != 0 && !One(body, at.Second - 1, at.Network)) return false;
        // Two that have a list: each with its reaction, and the ids alone.
        if (!sent && opcode is 0x8A or 0x8B)
            for (int i = opcode == 0x8A ? 4 : 5; i + 4 <= body.Length; i += opcode == 0x8A ? 8 : 4)
                if (!One(body, i, true)) return false;
        return true;

        static bool One(ReadOnlySpan<byte> body, int at, bool network) => at + 4 > body.Length || Learn(network ? BinaryPrimitives.ReadUInt32BigEndian(body[at..]) : BinaryPrimitives.ReadUInt32LittleEndian(body[at..]));
    }

    /// <summary>What the client sends: other numbers for the players in it. Who sends it is said first, and that can be the number of 0x05, which has nothing in its highest byte and is his for good all the same.</summary>
    public static void Sent(int opcode, Span<byte> body)
    {
        LearnIn(true, opcode, body);
        Players(body);
        if (body.Length < 4 || opcode is not (0x06 or 0x12 or 0x13 or 0x14 or 0x17 or 0x18 or 0x1A or 0x2C or 0x2E or 0x4E or 0x51 or 0x5A or 0x5D or 0x9D or 0x9F or 0xA1 or 0xB9)) return;
        bool network = opcode is 0x5A or 0xA1;
        if (network) body[..4].Reverse();
        if (body[3] == 0 && body[..3].IndexOfAnyExcept((byte)0) >= 0) Start(body[..4]);
        if (network) body[..4].Reverse();
    }

    /// <summary>The number of an object that a reader has found behind a text.</summary>
    public static void Object(uint number)
    {
        if (s_reads && !Learn(number)) s_rule = Rule.LeftOut;
    }

    /// <summary>The client wanted more of the frame than there is, or refused what it says: it is left out.</summary>
    public static void Short() => s_broken |= s_reads;

    /// <summary>Its packet is made, of so many bytes. When a fault keeps this from being called, the frame is left out.</summary>
    public static void Made(int read)
    {
        if (!s_reads) return;
        s_reads = false;
        s_read = Math.Clamp(read, 0, s_length);
        // Those of the trees and of the map are read when they are carried out, and what no tree takes is never read. One of numbers alone can be short: the server sends the colours of a hull (0x11) shorter than the client wants them.
        s_known = (!s_broken || s_rule == Rule.Numbers) && s_rule is not (Rule.AuxData or Rule.Map);
    }

    /// <summary>The tree of a frame of AuxData is read now, or the block of the galaxy map; its bytes begin behind the number and the size. The server says more bytes than it sends for some trees (<c>EnbAuxDataPacket</c>), so only what is missed from here on counts.</summary>
    public static void BeginTree()
    {
        if (s_waits && s_rule is Rule.AuxData or Rule.Map) (s_reads, s_broken, s_from) = (true, false, s_rule == Rule.Map ? 8 : 6);
    }

    /// <summary>And was read as far as this, <paramref name="whole"/> or not. When a fault keeps this from being called, the frame is left out.</summary>
    public static void EndTree(bool whole, int read)
    {
        if (!s_reads || s_from == 0) return;
        (s_reads, s_known, s_read) = (false, whole && !s_broken, Math.Clamp(s_from + read, 0, s_length));
    }

    /// <summary>A text was read at this place.</summary>
    public static void Text(int position, int length)
    {
        if (s_reads && s_rule is not (Rule.OfTheGame or Rule.Handoff or Rule.Map)) Replace(Part(position, length));
    }

    /// <summary>A name in a field of a fixed size: up to a 0; what lies behind that can be the rest of a longer one.</summary>
    public static void Fixed(int position, int size)
    {
        if (s_reads) FixedPart(position, size);
    }

    private static void FixedPart(int position, int size)
    {
        var all = Part(position, size);
        int length = all.IndexOf((byte)0);
        if (length < 0) length = all.Length;
        all[length..].Clear();
        Replace(all[..length]);
    }

    /// <summary>A text of a tree, by the property it belongs to.</summary>
    public static void Property(EnbAuxDataProperty* property, int position, int length)
    {
        if (s_reads && !IsOfTheGame(property)) Replace(Part(position, length));
    }

    /// <summary>The frame goes to who asked for them: when the next one comes, and at the end of each turn.</summary>
    public static void Finish()
    {
        if (!s_waits) return;
        s_waits = s_reads = false;
        if (s_to is not { } to) return;
        if (s_rule == Rule.LeftOut || !s_known)
        {
            to(s_frame.AsSpan(0, 4));
            return;
        }

        s_from = 0;
        if (s_rule == Rule.NameDecal) FixedPart(4, 0x20);
        if (s_rule == Rule.Sound && !IsSoundFile())
        {
            to(s_frame.AsSpan(0, 4));
            return;
        }

        if (s_rule == Rule.Handoff)
        {
            // EnbSectorJoinData, 0x40 bytes: the character's number, the ticket, and five numbers of which nobody knows what they are. Only the sector at 0x14 stays.
            Part(0, 0x14).Clear();
            Part(0x18, 0x28).Clear();
        }

        s_frame.AsSpan(4 + s_read, s_length - s_read).Clear();
        // The number the server's sector gave the player, which is his for good too: 0x05 brings it, and the place on the map.
        int opcode = BinaryPrimitives.ReadUInt16LittleEndian(s_frame.AsSpan(2));
        if (opcode == 0x05) Start(Part(0, 4));
        else if (opcode == 0x97 && s_length >= 12 && s_frame[4] == 4) Start(Part(8, 4));
        Players(s_frame.AsSpan(4, s_length));
        to(s_frame.AsSpan(0, 4 + s_length));
    }

    /// <summary>A number of a player, or of any other thing, which is nothing here (nor is one below 0, for -1 stands for none in many places). False: there is no room for it.</summary>
    public static bool Learn(uint number)
    {
        if (s_to is null || s_players is not { } all || number >> 24 is 0 or 0xFF || (number & 0xFFFFFF) == 0 || Find(all, number) >= 0) return true;
        lock (all)
        {
            int at = Find(all, number);
            if (at >= 0) return true;
            if (all.Count >= Places * 3 / 4) return false;
            all.Count++;
            Span<byte> hash = stackalloc byte[32];
            Hash(number, hash);
            uint other = BinaryPrimitives.ReadUInt32LittleEndian(hash) & 0xFFFFFF;
            all.Others[~at] = number & 0xFF000000 | (other == 0 ? 1 : other);
            Volatile.Write(ref all.Players[~at], number);
        }

        return true;
    }

    // Where it is, or ~ the free place where it would be.
    private static int Find(Known all, uint number)
    {
        for (uint at = number * 0x9E3779B1 >> 18; ; at = at + 1 & Places - 1)
        {
            uint there = Volatile.Read(ref all.Players[at]);
            if (there == number) return (int)at;
            if (there == 0) return ~(int)at;
        }
    }

    /// <summary>Other numbers for those of players, wherever they are.</summary>
    public static void Players(Span<byte> bytes) => Players(bytes, s_players);

    /// <summary>The same with those of a certain session. A message can speak of a player before one that says whose number it is, so who saves them goes over all of them once more.</summary>
    public static void Players(Span<byte> bytes, Known? of)
    {
        if (of is not { Count: > 0 } all) return;
        for (int i = 0; i + 4 <= bytes.Length;)
        {
            var here = bytes[i..];
            uint little = BinaryPrimitives.ReadUInt32LittleEndian(here), big = BinaryPrimitives.ReverseEndianness(little);
            int at;
            if (little >> 24 != 0 && (at = Find(all, little)) >= 0) BinaryPrimitives.WriteUInt32LittleEndian(here, all.Others[at]);
            else if (big >> 24 != 0 && (at = Find(all, big)) >= 0) BinaryPrimitives.WriteUInt32BigEndian(here, all.Others[at]);
            else
            {
                i++;
                continue;
            }

            i += 4;
        }
    }

    /// <summary>Another number for that of 0x05, which the client answers with (0x06).</summary>
    public static void Start(Span<byte> number)
    {
        if (number.Length < 4) return;
        Span<byte> hash = stackalloc byte[32];
        Hash(BinaryPrimitives.ReadUInt32LittleEndian(number), hash);
        hash[3] = 0;
        hash[0] |= 1;
        hash[..4].CopyTo(number);
    }

    private static void Hash(uint number, Span<byte> hash)
    {
        Span<byte> four = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(four, number);
        HMACSHA256.HashData(s_key, four, hash);
    }

    private static Span<byte> Part(int position, int length)
    {
        int from = Math.Clamp(s_from + position, 0, s_length), to = Math.Clamp(s_from + position + length, from, s_length);
        return s_frame.AsSpan(4 + from, to - from);
    }

    private static readonly SearchValues<byte> s_ofAFile = SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_."u8);

    // 0x6A names a sound of the game's own: a file, or words with _ between them, which no name of a player has. What does not look like that is left out.
    private static bool IsSoundFile()
    {
        int size = s_length < 4 ? 0 : BinaryPrimitives.ReadInt32LittleEndian(s_frame.AsSpan(4));
        if (size <= 0) return true;
        var name = Part(4, size);
        int end = name.IndexOf((byte)0);
        if (end >= 0)
        {
            name[end..].Clear();
            name = name[..end];
        }

        return name.Length == 0 || name.IndexOfAnyExcept(s_ofAFile) < 0 && (name.IndexOf((byte)'_') >= 0 || name.Length > 4 && Ascii.EqualsIgnoreCase(name[^4..], ".wav"u8));
    }

    /// <summary>A number of a tree: those that say who somebody is have "ID" at the end of their name.</summary>
    public static void Property(EnbAuxDataProperty* property, uint number)
    {
        if (s_reads && !LearnIn(property, number)) s_broken = true;
    }

    /// <summary>The same for a tree that is there already.</summary>
    public static bool LearnIn(EnbAuxDataProperty* property, uint number)
    {
        if (number >> 24 is 0 or 0xFF) return true;
        byte* name = property->Name.Text;
        int length = 0;
        while (name[length] != 0) length++;
        return length < 2 || name[length - 2] != 'I' || name[length - 1] != 'D' || Learn(number);
    }

    // The names of bones and models, of sectors, of kinds of buffs: what the client looks up, or the game's own words. Any other is somebody's or could be.
    private static bool IsOfTheGame(EnbAuxDataProperty* property)
    {
        byte* name = property->Name.Text;
        return name == EnbAuxDataNames.BoneName || name == EnbAuxDataNames.EquipMountModel || name == EnbAuxDataNames.BuffType || name == EnbAuxDataNames.ScrubTypeName || name == EnbAuxDataNames.SectorName || name == EnbAuxDataNames.RegistrationStarbase
            || name == EnbAuxDataNames.RegistrationStarbaseSector || name == EnbAuxDataNames.TargetThreatSound || name == EnbAuxDataNames.FactionIdentifier || name == EnbAuxDataNames.InterruptibleAbilityName;
    }

    /// <summary>Each word by another one, of its length; what is no letter and no digit stays.</summary>
    internal static void Replace(Span<byte> text)
    {
        for (int at = 0; at < text.Length;)
        {
            if (!IsOfWord(text[at]))
            {
                at++;
                continue;
            }

            int end = at;
            while (end < text.Length && IsOfWord(text[end])) end++;
            Word(text[at..end]);
            at = end;
        }
    }

    private static bool IsOfWord(byte c) => c >= 0x80 || char.IsAsciiLetterOrDigit((char)c);

    private static void Word(Span<byte> word)
    {
        Span<byte> hash = stackalloc byte[32], low = stackalloc byte[Math.Min(word.Length, 64)];
        for (int i = 0; i < low.Length; i++) low[i] = char.IsAsciiLetterUpper((char)word[i]) ? (byte)(word[i] | 0x20) : word[i];
        HMACSHA256.HashData(s_key, low, hash);
        for (int i = 0; i < word.Length; i++)
        {
            byte old = word[i], one = hash[i % 31];
            if (char.IsAsciiDigit((char)old)) word[i] = (byte)('0' + one % 10);
            else
            {
                byte made = (i + hash[31] & 1) == 0 ? "bcdfghjklmnprstvwz"u8[one % 18] : "aeiou"u8[one % 5];
                word[i] = char.IsAsciiLetterUpper((char)old) ? (byte)(made & 0xDF) : made;
            }
        }
    }
}
