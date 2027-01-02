using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using EnbNext.Installation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a line of the chat is about, as the Modern UI's tabs sort it (the kinds of the player's kept tabs, by their names).</summary>
internal enum EnbModernChatKind : byte { Say, OutOfCharacter, Local, Broadcast, Private, Group, Guild, Combat, Loot, Notices, Tips, Errors, Warnings, Echo }

/// <summary>A line of the store (its texts are UTF-16 in one block of the retail heap: the text as it came, how it is shown, who said it, the channel).</summary>
internal unsafe struct EnbModernChatLine
{
    private char* _texts;
    private int _length, _shownStart, _shownLength, _senderLength, _channelLength;
    /// <summary>When it came, and when the session began in which it came.</summary>
    public DateTime Time, Session;
    /// <summary>One more for each line; those of an earlier session are below 0.</summary>
    public long Id;
    public byte Type;
    public EnbModernChatKind Kind;
    /// <summary>It is not shown (<see cref="EnbModernChatStore.QuietTargetCanceled"/>).</summary>
    public bool Quiet;

    private const int None = -1;

    public readonly ReadOnlySpan<char> Text => new(_texts, _length);
    /// <summary>The text without what has no letter in the font, and without room before it.</summary>
    public readonly ReadOnlySpan<char> Shown => new(_texts + _shownStart, _shownLength);
    public readonly bool HasSender => _senderLength != None;
    public readonly bool HasChannel => _channelLength != None;
    public readonly ReadOnlySpan<char> Sender => HasSender ? new(End(0), _senderLength) : default;
    public readonly ReadOnlySpan<char> Channel => HasChannel ? new(End(Math.Max(_senderLength, 0)), _channelLength) : default;

    // Behind the text, and what is shown when that is another one.
    private readonly char* End(int further) => _texts + Math.Max(_length, _shownStart + _shownLength) + further;

    /// <summary>Takes a copy of the texts; no sender and no channel are null, which is not the same as an empty one.</summary>
    public void SetTexts(ReadOnlySpan<char> text, ReadOnlySpan<char> sender, bool hasSender, ReadOnlySpan<char> channel, bool hasChannel)
    {
        // Line ends that some of the server's messages have would be boxes in the font.
        int controls = 0;
        foreach (char letter in text) if (char.IsControl(letter)) controls++;
        int most = text.Length * (controls != 0 ? 2 : 1) + sender.Length + channel.Length;
        _texts = (char*)EnbRetailHeap.AllocateMemory((uint)Math.Max(most, 1) * sizeof(char));
        text.CopyTo(new Span<char>(_texts, text.Length));
        _length = text.Length;
        if (controls == 0)
        {
            _shownStart = text.Length - text.TrimStart().Length;
            _shownLength = text.Length - _shownStart;
        }
        else
        {
            char* to = _texts + text.Length;
            int length = 0;
            foreach (char letter in text)
                if (letter is '\n' or '\t') to[length++] = ' ';
                else if (!char.IsControl(letter)) to[length++] = letter;
            var shown = new ReadOnlySpan<char>(to, length);
            int before = length - shown.TrimStart().Length;
            _shownStart = text.Length + before;
            _shownLength = shown.Trim().Length;
        }
        _senderLength = hasSender ? sender.Length : None;
        _channelLength = hasChannel ? channel.Length : None;
        sender.CopyTo(new Span<char>(End(0), sender.Length));
        channel.CopyTo(new Span<char>(End(sender.Length), channel.Length));
    }

    public void Free()
    {
        EnbRetailHeap.FreeMemory(_texts);
        _texts = null;
    }
}

/// <summary>What a tab shows: a filter over the store. A change of it, by the player, is told with <see cref="Changed"/>.</summary>
internal sealed class EnbModernChatFilter
{
    /// <summary>A bit for each <see cref="EnbModernChatKind"/>.</summary>
    public uint Kinds;
    /// <summary>Every channel, or those whose names are in <see cref="Channels"/>.</summary>
    public bool AllChannels;
    public readonly List<string> Channels = [];
    /// <summary>The last line that was seen in it.</summary>
    public long Seen;
    /// <summary>So many rows from the newest one back.</summary>
    public int Scroll;
    internal int Version { get; private set; }
    public void Changed() => Version++;

    internal bool Shows(ref readonly EnbModernChatLine line, uint hiddenTypes)
    {
        if (line.Quiet || line.Type != 13 && line.Type < 32 && (hiddenTypes >> line.Type & 1) != 0) return false;
        if (!line.HasChannel) return (Kinds >> (int)line.Kind & 1) != 0;
        if (AllChannels) return true;
        foreach (string channel in Channels)
            if (line.Channel.Equals(channel, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}

/// <summary>Next's own (no counterpart in retail): the store under the Modern UI's chat, one for all its tabs and windows: the last 2,000 lines, the history of each character between two sessions, and the file with all that was said. It hears each
/// line where the ported client takes it (<see cref="EnbSClient.AddChatMessage"/>, 0074D990), so both styles of the interface have the same ones. A ring on the retail heap: a line that comes makes one block, and the oldest one goes with its block. A
/// tab is a <see cref="EnbModernChatFilter"/>, a window an <see cref="EnbModernChatView"/>; neither has a copy of a line. The files are written by <see cref="EnbFileWriteQueue"/> from a buffer that is used again. While the player has retail's
/// interface there is no store, and with both options off no file and no thread.</summary>
internal sealed unsafe class EnbModernChatStore : IEnbChatListener, IDisposable
{
    public const int Capacity = 2000;
    // The file of the history grows while the game runs; one with more lines than this is cut when it is read.
    private const int LongestHistory = Capacity + 500;
    private const long WriteAll = long.MinValue;

    private static readonly string[] s_kindNames = ["Say", "OOC", "Local", "Broadcast", "Private", "Group", "Guild", "Combat", "Loot", "Notice", "Tip", "Error", "Warning", "Echo"];
    private static readonly string[] s_lootWords = ["looted", "loot", "credits", "experience", "picked up", "you have gained", "you receive", "awarded", "reward"];
    private static readonly string[] s_combatWords =
        ["activated", "resist", "attempt to", "failed using", "ability", "damage", " hit", "missed", "destroyed", "killed", "interrupt", "out of range", "hacking", "hacked", "attacking", "attacks"];

    /// <summary>The ring; a line has the place of its number modulo <see cref="Capacity"/>.</summary>
    private EnbModernChatLine* _lines;
    /// <summary>The number of the first line that is there, and the one behind the last.</summary>
    internal long First { get; private set; }
    internal long End { get; private set; }
    /// <summary>One more when the lines are others than before, not only more (a history was read, a session began).</summary>
    internal int Generation { get; private set; }
    public int Count => (int)(End - First);
    /// <summary>The id of the newest line there ever was.</summary>
    public long LastId { get; private set; }

    /// <summary>A bit for each type of a line that the player does not want to see (but 13).</summary>
    public uint HiddenTypes { get => _hiddenTypes; set { if (_hiddenTypes != value) { _hiddenTypes = value; HiddenVersion++; } } }
    private uint _hiddenTypes;
    internal int HiddenVersion { get; private set; }

    /// <summary>How many logins there were.</summary>
    internal int Sessions { get; private set; }

    /// <summary>What time it is; the tests have their own.</summary>
    internal Func<DateTime> Clock = static () => DateTime.Now;
    internal Func<long> Ticks = static () => Environment.TickCount64;
    // So many milliseconds after the last write a file is closed, so that others can have it.
    private const int Rest = 1000;
    private DateTime _session;
    private bool _hasSession;
    private uint? _character;
    private string? _name;
    private bool _historyRead, _historyAsked, _keepHistory;
    private long _historySaved = WriteAll;
    private long _logged;
    private bool _logFailed;
    private readonly Output _history, _log;
    private Utf8JsonWriter? _json;
    private long _quietAfter = long.MaxValue, _quietUntil;

    /// <summary>Where the history of a character is kept; none: nowhere.</summary>
    public Func<uint, string?>? HistoryPath { get; init; }
    /// <summary>The folder for the files with what was said, one for each session.</summary>
    public string? LogDirectory { get; set; }
    public bool SaveLog { get; set; }

    /// <summary>The history of each character is kept between two sessions; when that is switched off, the kept one of this character goes.</summary>
    public bool KeepHistory
    {
        get => _keepHistory;
        set
        {
            bool goes = !value && (_keepHistory || !_historyAsked);
            (_historyAsked, _keepHistory) = (true, value);
            if (goes && _character is { } character) DeleteHistory(character);
        }
    }

    public EnbModernChatStore()
    {
        _lines = (EnbModernChatLine*)EnbRetailHeap.AllocateMemory(Capacity * (uint)sizeof(EnbModernChatLine));
        new Span<EnbModernChatLine>(_lines, Capacity).Clear();
        _history = new Output("Could not save the chat history: ");
        _log = new Output("Could not save the chat log: ");
    }

    /// <summary>What is not written yet is written, and all of it goes.</summary>
    public void Dispose()
    {
        if (_lines == null) return;
        Update();
        WriteUnread();
        _history.Leave();
        _log.Leave();
        Clear();
        EnbRetailHeap.FreeMemory(_lines);
        _lines = null;
        _json?.Dispose();
    }

    public ref readonly EnbModernChatLine this[long number] => ref _lines[number % Capacity];

    /// <summary>What went wrong with a file since the last question, for the player; null: nothing.</summary>
    public string? TakeError()
    {
        string? error = _readError ?? _history.TakeError() ?? _log.TakeError();
        _readError = null;
        return error;
    }

    private string? _readError;

    // ---- who plays ----

    /// <summary>The character who plays, or none. Another one begins with his own history.</summary>
    public void SetCharacter(uint? character, string? name)
    {
        if (character == _character || _character is null) _name = name; // what was heard before anybody played is his
        if (character == _character) return;
        Update();
        WriteUnread();
        (_name, _character) = (name, character); // not before the lines of the one who leaves are on their way
        Clear();
        (_historyRead, _historySaved, _logFailed) = (false, WriteAll, false);
        _history.Leave();
        _log.Leave();
    }

    /// <summary>What the lines do that can be clicked, by how they end: here, and not with the windows, which go when the player takes the original interface for a while.</summary>
    internal readonly Dictionary<string, Action> Links = new(StringComparer.Ordinal);

    /// <summary>A new login. Without a kept history the chat begins empty, as retail's does.</summary>
    public void StartSession()
    {
        if (_hasSession)
        {
            Update();
            if (!_keepHistory) RemoveNew();
        }
        _hasSession = true;
        Links.Clear();
        Sessions++;
        _session = Clock();
        _logged = 0;
        _log.Leave();
    }

    private void Clear()
    {
        for (long i = First; i < End; i++) _lines[i % Capacity].Free();
        (First, End) = (0, 0);
        Generation++;
    }

    // The lines of this program's own sessions; those that were read stay.
    private void RemoveNew()
    {
        while (End > First && this[End - 1].Id > 0) _lines[--End % Capacity].Free();
        Generation++;
    }

    // ---- the lines ----

    /// <summary>A line of the ported client, with its head. Who said it and in which channel stands in it: "[channel] name: ", "name (private): ".</summary>
    public void Add(int kind, ref readonly EnbHeapString line)
    {
        var text = line.Span;
        ReadOnlySpan<byte> sender = default, channel = default;
        bool hasSender = false, hasChannel = false;
        if (kind == 3)
        {
            int end = text.IndexOf(" (private): "u8);
            if (hasSender = end > 0) sender = text[..end];
        }
        else if (kind is 4 or 8 or >= 9 and <= 15 && !text.IsEmpty && text[0] == '[')
        {
            int end = text.IndexOf("] "u8), colon = end < 0 ? -1 : text[end..].IndexOf(": "u8);
            if (hasSender = colon > 0)
            {
                sender = text[(end + 2)..(end + colon)];
                if (hasChannel = kind >= 9) channel = text[1..end];
            }
        }
        Span<char> letters = stackalloc char[0x400];
        char[]? rented = text.Length + sender.Length + channel.Length <= letters.Length ? null : ArrayPool<char>.Shared.Rent(text.Length + sender.Length + channel.Length);
        if (rented is not null) letters = rented;
        Span<char> first = letters[..text.Length], second = letters.Slice(text.Length, sender.Length), third = letters.Slice(text.Length + sender.Length, channel.Length);
        Encoding.Latin1.GetChars(text, first);
        Encoding.Latin1.GetChars(sender, second);
        Encoding.Latin1.GetChars(channel, third);
        Add((byte)kind, first, second, hasSender, third, hasChannel);
        if (rented is not null) ArrayPool<char>.Shared.Return(rented);
    }

    /// <summary>A line of this session.</summary>
    public void Add(byte type, ReadOnlySpan<char> text, ReadOnlySpan<char> sender, bool hasSender, ReadOnlySpan<char> channel, bool hasChannel)
    {
        if (!_hasSession) StartSession();
        ref var line = ref Append(type, text, sender, hasSender, channel, hasChannel);
        (line.Time, line.Session, line.Id) = (Clock(), _session, ++LastId);
        if (line.Id <= _quietAfter || Ticks() > _quietUntil || !text.SequenceEqual("Current target canceled.")) return;
        line.Quiet = true;
        _quietAfter = long.MaxValue;
    }

    private ref EnbModernChatLine Append(byte type, ReadOnlySpan<char> text, ReadOnlySpan<char> sender, bool hasSender, ReadOnlySpan<char> channel, bool hasChannel)
    {
        // The files have what is about to go.
        if (Count == Capacity)
        {
            WriteUnread();
            Write(First + 1);
            _lines[First++ % Capacity].Free();
        }
        ref var line = ref _lines[End++ % Capacity];
        line = default;
        line.SetTexts(text, sender, hasSender, channel, hasChannel);
        line.Type = type;
        line.Kind = Classify(type, text, !hasSender && !hasChannel);
        return ref line;
    }

    /// <summary>The server's "Current target canceled." that answers a target the player has just let go is not shown.</summary>
    public void QuietTargetCanceled() => (_quietAfter, _quietUntil) = (LastId, Ticks() + 5000);

    /// <summary>Lines of players are sorted by their type, the server's notices (without a name) by their words too: first combat and what one gets.</summary>
    internal static EnbModernChatKind Classify(byte type, ReadOnlySpan<char> text, bool notice)
    {
        if (notice && type is 0 or 3 or 4 or 5 or 6 or 20)
        {
            if (HasWord(text, s_lootWords)) return EnbModernChatKind.Loot;
            if (type == 20 || HasWord(text, s_combatWords)) return EnbModernChatKind.Combat;
            if (type is 0 or 5) return EnbModernChatKind.Notices;
        }
        return type switch
        {
            0 => EnbModernChatKind.Say, 1 => EnbModernChatKind.OutOfCharacter, 2 => EnbModernChatKind.Broadcast, 3 => EnbModernChatKind.Private, 4 => EnbModernChatKind.Group, 6 => EnbModernChatKind.Tips, 7 => EnbModernChatKind.Local,
            8 => EnbModernChatKind.Guild, 20 => EnbModernChatKind.Combat, 17 or 18 or 19 => EnbModernChatKind.Errors, 21 or 22 => EnbModernChatKind.Warnings, 16 or 23 => EnbModernChatKind.Echo, _ => EnbModernChatKind.Notices,
        };
    }

    private static bool HasWord(ReadOnlySpan<char> text, string[] words)
    {
        foreach (string word in words) if (text.Contains(word, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>Something came that the tab shows and nobody has seen in it.</summary>
    public bool HasUnread(EnbModernChatFilter filter)
    {
        for (long i = End - 1; i >= First && this[i].Id > filter.Seen; i--)
            if (filter.Shows(in this[i], _hiddenTypes)) return true;
        return false;
    }

    // ---- the files ----

    /// <summary>Once in a frame: the history of a new character is read, and what is new goes to the files.</summary>
    public void Update()
    {
        // What an earlier session of his has written may still be on its way: then it is read when the disk has answered.
        if (!_historyRead && _historyAsked && _character is { } character && (!_keepHistory || EnbFileWriteQueue.Flush(TimeSpan.Zero)))
        {
            _historyRead = true;
            ReadHistory(character);
        }
        Write(End);
        long now = Ticks();
        _history.Flush(now);
        _log.Flush(now);
    }

    // The disk has not let his history be read until now: what was said goes behind it, unread.
    private void WriteUnread()
    {
        if (_historyRead || !_keepHistory || _character is null || Count == 0) return;
        (_historyRead, _historySaved) = (true, 0);
        WriteHistory(End);
    }

    // The new lines before that number into the buffers of the files.
    private void Write(long end)
    {
        if (_keepHistory && _historyRead) WriteHistory(end);
        if (SaveLog) WriteLog(end);
    }

    private void WriteHistory(long end)
    {
        if (end <= First || this[end - 1].Id <= _historySaved) return;
        if (!_history.IsOpen)
        {
            if (_character is not { } character || HistoryPath?.Invoke(character) is not { } path) return;
            _history.Open(path, null);
        }
        long from = end;
        while (from > First && this[from - 1].Id > _historySaved) from--;
        if (_historySaved == WriteAll) _history.Restart();
        for (; from < end; from++) WriteRow(in this[from]);
        _historySaved = this[end - 1].Id;
    }

    // As JsonSerializer writes a record of these six (T, S, Y, X, P, C), one in each line of the file.
    private void WriteRow(ref readonly EnbModernChatLine line)
    {
        var to = _history.Buffer;
        if (_json is null) _json = new Utf8JsonWriter(to);
        else _json.Reset(to);
        _json.WriteStartObject();
        _json.WriteString("T"u8, line.Time);
        _json.WriteString("S"u8, line.Session);
        _json.WriteNumber("Y"u8, line.Type);
        _json.WriteString("X"u8, line.Text);
        if (line.HasSender) _json.WriteString("P"u8, line.Sender);
        else _json.WriteNull("P"u8);
        if (line.HasChannel) _json.WriteString("C"u8, line.Channel);
        else _json.WriteNull("C"u8);
        _json.WriteEndObject();
        _json.Flush();
        to.Write("\n"u8);
    }

    private void ReadHistory(uint character)
    {
        if (HistoryPath?.Invoke(character) is not { } path) return;
        if (!_keepHistory)
        {
            DeleteHistory(character);
            return;
        }
        _historySaved = 0;
        int read = 0;
        try
        {
            if (!EnbPathCase.FileExists(path)) return;
            // The lines that came before it stand behind it.
            int there = Count;
            var kept = (EnbModernChatLine*)EnbRetailHeap.AllocateMemory((uint)Math.Max(there, 1) * (uint)sizeof(EnbModernChatLine));
            for (int i = 0; i < there; i++) kept[i] = this[First + i];
            (First, End) = (0, 0);
            Generation++;
            try
            {
                using var file = new StreamReader(new FileStream(EnbPathCase.Resolve(path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                while (file.ReadLine() is { } row) if (ReadRow(row)) read++;
            }
            finally
            {
                long id = -(long)Count;
                for (long i = First; i < End; i++) _lines[i % Capacity].Id = id++;
                for (int i = 0; i < there; i++)
                {
                    if (Count == Capacity) _lines[First++ % Capacity].Free();
                    _lines[End++ % Capacity] = kept[i];
                }
                EnbRetailHeap.FreeMemory(kept);
            }
            if (read <= LongestHistory) return;
            _history.Open(path, null);
            _history.Restart();
            for (long i = First; i < End && this[i].Id < 0; i++) WriteRow(in this[i]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _readError = "Could not read the chat history: " + ex.Message; }
    }

    // A line that was cut short (the game was closed while it was written) is left out.
    private bool ReadRow(string text)
    {
        if (text.Length == 0) return false;
        try
        {
            if (JsonSerializer.Deserialize<Row>(text) is not { X: { } said } row) return false;
            // No file is written from here: the lines that go are the file's own.
            if (Count == Capacity) _lines[First++ % Capacity].Free();
            ref var line = ref Append(row.Y, said, row.P, row.P is not null, row.C, row.C is not null);
            (line.Time, line.Session) = (row.T, row.S);
            return true;
        }
        catch (JsonException) { return false; }
    }

    /// <summary>A line of the file, as it is read, once in a session.</summary>
    private sealed record Row(DateTime T, DateTime S, byte Y, string X, string? P, string? C);

    private void DeleteHistory(uint character)
    {
        _historySaved = WriteAll;
        if (HistoryPath?.Invoke(character) is { } path) _history.Delete(path);
    }

    // "[14:05:59] [Say] what was said", each line of the session, also those from before the player switched it on.
    private void WriteLog(long end)
    {
        if (_logFailed || LogDirectory is not { } directory || _name is not { Length: > 0 } name || end <= First || this[end - 1].Id <= _logged) return;
        long from = end;
        while (from > First && this[from - 1].Id > _logged && this[from - 1].Session == _session) from--;
        if (from == end) return;
        if (!_log.IsOpen)
        {
            var file = new StringBuilder(_session.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture)).Append(' ');
            foreach (char letter in name) file.Append(Path.GetInvalidFileNameChars().Contains(letter) ? '_' : letter);
            _log.Open(Path.Combine(directory, file.Append(".txt").ToString()), string.Create(CultureInfo.InvariantCulture, $"Earth & Beyond chat log: {name}, {_session:yyyy-MM-dd HH:mm:ss}\n\n"));
        }
        Span<char> time = stackalloc char[8];
        var to = _log.Buffer;
        for (; from < end; from++)
        {
            ref readonly var line = ref this[from];
            line.Time.TryFormat(time, out _, "HH:mm:ss", CultureInfo.InvariantCulture);
            to.Write("["u8);
            Encoding.UTF8.GetBytes(time, to);
            to.Write("] ["u8);
            Encoding.UTF8.GetBytes(line.HasChannel ? line.Channel : s_kindNames[(int)line.Kind], to);
            to.Write("] "u8);
            Encoding.UTF8.GetBytes(line.Shown, to);
            to.Write("\n"u8);
        }
        _logged = this[end - 1].Id;
        _logFailed = _log.Failed;
    }

    /// <summary>A file that grows: what is new is gathered in one buffer while the writer's thread has the other one, and both are used again. Each buffer goes into the file it was gathered for, however late the disk answers: when
    /// another file begins before that, there is a further buffer until then. Nobody waits here.</summary>
    private sealed class Output
    {
        private sealed class Target(string path, string? heading)
        {
            public readonly string Path = path;
            public readonly string? Heading = heading;
            public volatile bool Failed;
        }

        private sealed class Batch
        {
            public readonly ArrayBufferWriter<byte> Bytes = new();
            public readonly Action Write;
            /// <summary>The file, and whether it begins anew with this.</summary>
            public Target? Target;
            public bool All;
            /// <summary>The writer's thread has it.</summary>
            public volatile bool Busy;

            public Batch(Output of) => Write = () => of.Write(this);
        }

        private const int Room = 0x10000;
        private readonly string _failure;
        private readonly Action _leave;
        private readonly List<Batch> _batches = [];
        private Batch _now;
        private Target? _target;
        private bool _restarts;
        private long _writtenAt;
        private bool _mayBeOpen;
        // For the writer's thread alone.
        private Microsoft.Win32.SafeHandles.SafeFileHandle? _file;
        private Target? _open;
        private string? _error;

        /// <summary>For the client.</summary>
        public ArrayBufferWriter<byte> Buffer => _now.Bytes;
        public bool IsOpen => _target is not null;
        public bool Failed => _target is { Failed: true };

        public Output(string failure)
        {
            _failure = failure;
            _leave = CloseFile;
            _batches.Add(_now = new Batch(this));
            _batches.Add(new Batch(this));
        }

        /// <summary>What comes now belongs into that file; a new one begins with the heading.</summary>
        public void Open(string path, string? heading)
        {
            _target = new Target(path, heading);
            // Room for some seconds in which the disk does not answer.
            foreach (var batch in _batches)
                if (!batch.Busy) batch.Bytes.GetSpan(Room);
        }

        /// <summary>The file begins anew with what comes now.</summary>
        public void Restart()
        {
            Buffer.ResetWrittenCount();
            _restarts = true;
        }

        /// <summary>What there is goes to the writer's thread, when that has written what it had.</summary>
        public void Flush(long now)
        {
            if (_target is null) return;
            foreach (var batch in _batches)
                if (batch.Busy) return;
            for (int i = _batches.Count - 1; _batches.Count > 2; i--)
                if (_batches[i] != _now) _batches.RemoveAt(i);
            if (Buffer.WrittenCount == 0 && !_restarts)
            {
                if (!_mayBeOpen || now - _writtenAt < Rest) return;
                _mayBeOpen = false;
                EnbFileWriteQueue.Post(_leave);
                return;
            }
            (_mayBeOpen, _writtenAt) = (true, now);
            Hand();
        }

        // To the writer's thread, which takes them in their order.
        private void Hand()
        {
            var full = _now;
            (full.Target, full.All, full.Busy) = (_target, _restarts, true);
            _restarts = false;
            Batch? free = null;
            foreach (var batch in _batches)
                if (!batch.Busy) free = batch;
            if (free is null) _batches.Add(free = new Batch(this));
            free.Bytes.ResetWrittenCount();
            _now = free;
            EnbFileWriteQueue.Post(full.Write);
        }

        /// <summary>No more into this file.</summary>
        public void Leave()
        {
            if (_target is null) return;
            if (Buffer.WrittenCount != 0 || _restarts) Hand();
            EnbFileWriteQueue.Post(_leave);
            _mayBeOpen = false;
            _target = null;
        }

        public void Delete(string path)
        {
            Buffer.ResetWrittenCount();
            _restarts = false;
            Leave();
            EnbFileWriteQueue.Post(() =>
            {
                try
                {
                    if (EnbPathCase.FileExists(path)) File.Delete(EnbPathCase.Resolve(path));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Volatile.Write(ref _error, "Could not remove the chat history: " + ex.Message); }
            });
        }

        public string? TakeError() => Volatile.Read(ref _error) is null ? null : Interlocked.Exchange(ref _error, null);

        private void Write(Batch batch)
        {
            var target = batch.Target!;
            try
            {
                if (target.Failed && target.Heading is not null) return; // a log that could not be written once is not tried again
                if (batch.All || _open != target) CloseFile();
                // One that begins is there with its first lines or not at all.
                if (batch.All || _file is null && !EnbPathCase.FileExists(target.Path))
                {
                    EnbWholeFile.Replace(target.Path, [.. Encoding.UTF8.GetBytes(target.Heading ?? ""), .. batch.Bytes.WrittenSpan]);
                    return;
                }
                if (_file is null)
                {
                    _file = File.OpenHandle(EnbPathCase.Resolve(target.Path), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
                    _open = target;
                    long length = RandomAccess.GetLength(_file);
                    // A line that was cut short (the PC went off while it was written) stands alone, so that it takes no other one with it.
                    Span<byte> last = [(byte)'\n'];
                    if (length != 0) RandomAccess.Read(_file, last, length - 1);
                    if (last[0] != (byte)'\n') RandomAccess.Write(_file, "\n"u8, length);
                }
                RandomAccess.Write(_file, batch.Bytes.WrittenSpan, RandomAccess.GetLength(_file));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                target.Failed = true;
                Volatile.Write(ref _error, _failure + ex.Message);
                CloseFile(); // a part of it may stand there: the next one looks at the end of the file first
            }
            finally { batch.Busy = false; }
        }

        private void CloseFile()
        {
            _file?.Dispose();
            _file = null;
        }
    }
}
