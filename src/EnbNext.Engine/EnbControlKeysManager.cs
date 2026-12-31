using System.Globalization;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A key with what is held down with it, the first 4 bytes of an <see cref="EnbInputEvent"/>.</summary>
public struct EnbKeyChord
{
    /// <summary>+0: 0 is no key.</summary>
    public ushort Key;
    /// <summary>+2: 0x100 shift, 0x200 control, 0x400 alt.</summary>
    public ushort Flags;

    /// <summary>Both in one number, the key of the map of a client's keys.</summary>
    public readonly uint Value => Key | (uint)Flags << 16;

    internal readonly EnbInputEvent ToEvent(ushort flags) => new() { Key = Key, Flags = (ushort)(Flags | flags) };
}

/// <summary>What a key can do: a section of control_keys.ini (0x38 bytes; destructor 0071E100). One for the program, on the retail heap.</summary>
public unsafe struct EnbKeyDefinition
{
    /// <summary>+0: the section's name, by which windows and keymap.ini name it.</summary>
    public EnbHeapString Name;
    /// <summary>+0x10: "Text", what the options show.</summary>
    public EnbHeapString Text;
    /// <summary>+0x20: "KEY": the text of a key that cannot be changed; empty for the others.</summary>
    public EnbHeapString FixedKey;
    /// <summary>+0x30: "Context", the group in the options (<see cref="EnbControlKeysManager.ContextOf"/>).</summary>
    public int Context;
    /// <summary>+0x34: its place in every list of keys.</summary>
    public uint Index;
}

/// <summary>What a definition's keys are now: 0xC bytes, two keys.</summary>
public unsafe struct EnbKeyMapping
{
    /// <summary>+0</summary>
    public EnbKeyDefinition* Definition;
    /// <summary>+4</summary>
    public EnbKeyChord First;
    /// <summary>+8</summary>
    public EnbKeyChord Second;

    /// <summary>The first (0) or the second (1).</summary>
    [System.Diagnostics.CodeAnalysis.UnscopedRef]
    public ref EnbKeyChord this[int set] => ref set == 0 ? ref First : ref Second;

    /// <summary>0071CC20: "Text"; reported without a definition (line 0x28B), and the empty text.</summary>
    public readonly byte* GetText()
    {
        if (Definition != null) return Definition->Text.CStr();
        EnbRetailReport.ReportFailIfTriggered(EnbControlKeysManager.NoDefPtr, EnbControlKeysManager.File, 0x28B);
        return EnbInternedText.Empty;
    }

    /// <summary>0071CCA0: the text of a key that cannot be changed (line 0x297).</summary>
    public readonly byte* GetFixedKey()
    {
        if (Definition != null) return Definition->FixedKey.CStr();
        EnbRetailReport.ReportFailIfTriggered(EnbControlKeysManager.NoDefPtr, EnbControlKeysManager.File, 0x297);
        return EnbInternedText.Empty;
    }

    /// <summary>0071CAB0(set, text): how the options write the key (0042B7E0); a set there is not is reported (line 0x282), and the text empty. Retail lets a third
    /// one pass.</summary>
    public void DescribeKey(uint set, ref EnbHeapString text)
    {
        if (set >= 2)
        {
            EnbRetailReport.ReportFailIfTriggered(EnbControlKeysManager.BadSet, EnbControlKeysManager.File, 0x282);
            text.Erase(0, EnbHeapString.Npos);
            return;
        }
        var e = this[(int)set].ToEvent(0);
        EnbKeyPressGadget.DescribeKey(in e, ref text);
    }
}

/// <summary>The keys of the player of one client (ControlKeysManager, 0x54 bytes, the value of 00BE7BE0; control_keys_manager.cpp).</summary>
public sealed unsafe class EnbClientKeys : IEnbClientKeys
{
    /// <summary>The next client's.</summary>
    internal EnbClientKeys? Next;

    /// <summary>+0: the sclient.</summary>
    internal readonly IEnbInterfaceClient Client;
    // +4: the definition of each key that has one.
    private EnbUInt32PointerMap _byKey;
    // +0x1C: the keys. The options change them; windows get them after Save.
    private EnbHeapVector<EnbKeyMapping> _keys;
    // +0x2C: the keys as they are in the windows.
    private EnbHeapVector<EnbKeyMapping> _saved;
    // +0x3C: the player's section of keymap.ini, 0x18 bytes.
    private readonly byte[] _section = new byte[0x18];

    /// <summary>Its address, the key of its signal: a block as large as the entry of the table.</summary>
    public nuint SignalKey { get; private set; }

    /// <summary>0071A3F0: the player's keys of keymap.ini, else those of the player who saved last, else control_keys.ini's.</summary>
    internal EnbClientKeys(IEnbInterfaceClient client, IEnbFileFactory files)
    {
        Client = client;
        SignalKey = EnbSignalMap.NewKey(0x5C);
        fixed (EnbUInt32PointerMap* map = &_byKey) EnbUInt32PointerMap.Construct(map);
        System.Buffers.Text.Utf8Formatter.TryFormat(client.AvatarId12E8, _section.AsSpan(0, 0x17), out _);
        EnbControlKeysManager.Read(files, ref _keys, _section);
        MapKeys();
        EnbControlKeysManager.Copy(ref _saved, ref _keys);
    }

    /// <summary>The destructor.</summary>
    internal void Destroy()
    {
        if (SignalKey == 0) return;
        _byKey.Destruct();
        _keys.Destruct();
        _saved.Destruct();
        EnbSignalMap.FreeKey(SignalKey);
        SignalKey = 0;
    }

    /// <summary>The keys as the options have them, by the index of the definition.</summary>
    public Span<EnbKeyMapping> Keys => _keys.Entries;

    // 0071AEF0: the map anew from the keys. A key that two have is asserted (line 0x163) and belongs to the last one.
    private void MapKeys()
    {
        _byKey.Clear();
        foreach (ref var mapping in _keys.Entries)
        {
            for (int set = 0; set < 2; set++)
            {
                uint key = mapping[set].Value;
                if (key == 0) continue;
                if (_byKey.Find(key) != null) EnbRetailReport.ReportAssertionFailure(0x00B94B78, EnbControlKeysManager.File, 0x163);
                _byKey.Insert(key, null)->Value = mapping.Definition;
            }
        }
    }

    /// <summary>The definition that has the key (with exactly these held down), or null.</summary>
    internal EnbKeyDefinition* FindDefinition(EnbKeyChord key)
    {
        var node = _byKey.Find(key.Value);
        if (node == null) return null;
        if (node->Value == null) EnbRetailReport.ReportFailIfTriggered(0x00B94A24, EnbControlKeysManager.File, 0x14F);
        return (EnbKeyDefinition*)node->Value;
    }

    /// <summary>0071A960(list, name, id, flags): the keys of the definition go into a window's list, with the flags beside their own. How many; -1 and a report without
    /// a definition of the name.</summary>
    public int AddKeys(EnbWindowKeys list, ReadOnlySpan<byte> name, int id, ushort flags = 0)
    {
        if (!FindMapping(ref _keys, name, 0xF2, 0x00B94AE0, 0xF7, out var mapping)) return -1;
        int added = 0;
        for (int set = 0; set < 2; set++)
        {
            var e = mapping[set].ToEvent(flags);
            if (e.Key == 0) continue;
            list.Add(in e, id);
            added++;
        }
        return added;
    }

    /// <summary>0071AB40(list, name, flags): the way back, with the keys as the windows took them.</summary>
    public int RemoveKeys(EnbWindowKeys list, ReadOnlySpan<byte> name, ushort flags = 0)
    {
        if (!FindMapping(ref _saved, name, 0x10D, 0x00B94B48, 0x114, out var mapping)) return -1;
        int removed = 0;
        for (int set = 0; set < 2; set++)
        {
            var e = mapping[set].ToEvent(flags);
            if (e.Key == 0) continue;
            list.Remove(in e);
            removed++;
        }
        return removed;
    }

    private static bool FindMapping(ref EnbHeapVector<EnbKeyMapping> keys, ReadOnlySpan<byte> name, int nameLine, uint indexText, int indexLine, out EnbKeyMapping mapping)
    {
        mapping = default;
        var definition = EnbControlKeysManager.FindDefinition(name);
        if (definition == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B94B14, EnbControlKeysManager.File, nameLine);
            return false;
        }
        if (definition->Index >= (uint)keys.Count)
        {
            EnbRetailReport.ReportFailIfTriggered(indexText, EnbControlKeysManager.File, indexLine);
            return false;
        }
        mapping = keys[(int)definition->Index];
        return true;
    }

    /// <summary>0071A5B0(vector, context): the keys of a group in the order of control_keys.ini, for the options: pointers into <see cref="Keys"/>, good until the client's keys go.
    /// One without a definition is reported (line 0x29E) and has the group -1.</summary>
    public void GetKeysOf(int context, EnbHeapVector<nint>* list)
    {
        list->Clear();
        // Next's own stand behind the last one of the group that can be changed.
        EnbKeyMapping* behind = null, own = _keys.First + EnbControlKeysManager.RetailCount;
        for (var mapping = _keys.First; mapping < own; mapping++)
            if (mapping->Definition != null && mapping->Definition->Context == context && mapping->Definition->FixedKey.Length == 0) behind = mapping;
        void AddOwn()
        {
            for (var mapping = own; mapping < _keys.Last; mapping++)
                if (mapping->Definition->Context == context && EnbControlKeysManager.IsShown(mapping->Definition)) list->Append((nint)mapping);
        }
        for (var mapping = _keys.First; mapping < own; mapping++)
        {
            int of = -1;
            if (mapping->Definition != null) of = mapping->Definition->Context;
            else EnbRetailReport.ReportFailIfTriggered(EnbControlKeysManager.NoDefPtr, EnbControlKeysManager.File, 0x29E);
            if (of == context && EnbControlKeysManager.IsShown(mapping->Definition)) list->Append((nint)mapping);
            if (mapping == behind) AddOwn();
        }
        if (behind == null) AddOwn();
    }

    /// <summary>Not in the original client: something of the client has this key (F11, which switches the window when nothing has it).</summary>
    public bool Has(EnbKeyChord key)
    {
        for (var mapping = _keys.First; mapping < _keys.Last; mapping++)
            if ((*mapping)[0].Value == key.Value || (*mapping)[1].Value == key.Value) return true;
        return false;
    }

    /// <summary>0071A860(mapping, set, key, force): the key of a mapping of <see cref="Keys"/>. No key: it has none. When another one has the key: that one is the answer and
    /// nothing is set, or with <paramref name="force"/> it loses it. Else null. A set there is not is reported (line 0xC7); retail lets a third one pass, which writes into the
    /// next mapping.</summary>
    public EnbKeyMapping* SetKey(EnbKeyMapping* mapping, uint set, EnbKeyChord key, bool force)
    {
        if (set >= 2)
        {
            EnbRetailReport.ReportFailIfTriggered(EnbControlKeysManager.BadSet, EnbControlKeysManager.File, 0xC7);
            return null;
        }
        if (key.Key == 0)
        {
            (*mapping)[(int)set] = default;
            return null;
        }
        for (var other = _keys.First; other < _keys.Last; other++)
        {
            for (int i = 0; i < 2; i++)
            {
                if ((*other)[i].Value != key.Value) continue;
                if (!force && other != mapping) return other;
                (*other)[i] = default;
            }
        }
        (*mapping)[(int)set] = key;
        return null;
    }

    /// <summary>0071AD20: the keys are written into keymap.ini and hold from now on: the open windows let the old ones go and take the new ones.</summary>
    public void Save(IEnbFileFactory files, IEnbFileFactory writingFiles)
    {
        EnbControlKeysManager.Write(files, writingFiles, ref _keys, _section);
        MapKeys();
        EnbKeysChangedEvent e = default;
        EnbInterfaceWindow.KeySignals.Emit(SignalKey, this, ref e);
        EnbControlKeysManager.Copy(ref _saved, ref _keys);
    }

    /// <summary>0071ADC0: what was not saved is taken back.</summary>
    public void Restore() => EnbControlKeysManager.Copy(ref _keys, ref _saved);

    /// <summary>0071ADF0 and 0071AE20: the keys control_keys.ini has for the point-and-click way ("PSW") or for the one of a flight simulator ("SIM").</summary>
    public void SetToDefaults(bool simulator)
    {
        EnbControlKeysManager.CopyDefaults(ref _keys, simulator);
        MapKeys();
    }
}

/// <summary>Who has a key by its name: 0x14 bytes, +0 the id, +4 the module.</summary>
internal struct EnbKeyOwner
{
    public int Id;
    public EnbHeapString Module;
}

/// <summary>What the keys can do and whose they are (control_keys_manager.cpp, the class's statics): control_keys.ini, read once for the program, and the keys of
/// each client.</summary>
public sealed unsafe partial class EnbControlKeysManager : IEnbControlKeys
{
    internal const uint File = 0x00B9493C, NoDefPtr = 0x00B94A9C, BadSet = 0x00B94AB4;
    private const uint NoDef = 0x00B94B0C, NoKeyEntry = 0x00B94CFC;

    /// <summary>The one there is; <see cref="EnbChatGadget.Keys"/> is where the gadgets and windows look for it.</summary>
    public static readonly EnbControlKeysManager Instance = new();

    // 00BE7BC8: the definitions by name.
    private static readonly EnbHeapStringMap<nint>* s_definitions = EnbHeapStringMap<nint>.NewStatic(typeof(EnbControlKeysManager));
    // 00BE7B98: whose a key is.
    private static readonly EnbHeapStringMap<EnbKeyOwner>* s_owners = EnbHeapStringMap<EnbKeyOwner>.NewStatic(typeof(EnbControlKeysManager));
    // 00BE7C44: how many definitions; 0 until control_keys.ini was read.
    private static uint s_count;
    // 00BE7BB8: the keys of control_keys.ini, "PSW_1" and "PSW_2".
    private static EnbHeapVector<EnbKeyMapping> s_point;
    // 00BE7C30: "SIM_1" and "SIM_2".
    private static EnbHeapVector<EnbKeyMapping> s_simulator;
    // 00BE7BF8: the keys of a player without any: of who saved last.
    private static EnbHeapVector<EnbKeyMapping> s_default;
    // 00BE7BE0: retail has a hash map by the sclient's address, for the one or few there are.
    private static EnbClientKeys? s_clients;

    private EnbControlKeysManager() { }

    /// <summary>For the tests: as at the start of the program. Every client's keys must have gone.</summary>
    internal static void Forget()
    {
        while (s_clients is { } keys) Remove(keys.Client);
        static void Delete(nint* definition)
        {
            var d = (EnbKeyDefinition*)*definition;
            d->FixedKey.Destruct();
            d->Text.Destruct();
            d->Name.Destruct();
            EnbRetailHeap.FreeMemory(d);
        }
        static void DeleteOwner(EnbKeyOwner* owner) => owner->Module.Destruct();
        s_definitions->Clear(&Delete);
        s_owners->Clear(&DeleteOwner);
        s_point.Destruct();
        s_simulator.Destruct();
        s_default.Destruct();
        s_count = s_retail = 0;
        s_defaultOf = null;
        EnbSClient.ForgetKeys();
        EnbChatGadget.ForgetKeys();
    }

    /// <summary>How many things a key can do.</summary>
    public static int Count => (int)s_count;

    /// <summary>00719D50(sclient), from 00741180: the client gets its keys; reported without a client (line 0x40) and when it has some (line 0x43), and false.</summary>
    public static bool Add(IEnbInterfaceClient? client, IEnbFileFactory files)
    {
        if (client is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76408, File, 0x40);
            return false;
        }
        if (Find(client) is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B94914, File, 0x43);
            return false;
        }
        if (s_count == 0) ReadDefinitions(files);
        s_clients = new EnbClientKeys(client, files) { Next = s_clients };
        return true;
    }

    /// <summary>00719E10(sclient), at its end: that it has keys, else reported (line 0x4F). Retail leaves them in the table for good; here they go.</summary>
    public static bool Remove(IEnbInterfaceClient client)
    {
        EnbClientKeys? before = null;
        for (var keys = s_clients; keys is not null; before = keys, keys = keys.Next)
        {
            if (!ReferenceEquals(keys.Client, client)) continue;
            if (before is null) s_clients = keys.Next;
            else before.Next = keys.Next;
            keys.Destroy();
            return true;
        }
        EnbRetailReport.ReportFailIfTriggered(0x00B9497C, File, 0x4F);
        return false;
    }

    /// <summary>00719E80: the client's keys, or null.</summary>
    public static EnbClientKeys? Find(IEnbInterfaceClient? client)
    {
        var keys = s_clients;
        while (keys is not null && !ReferenceEquals(keys.Client, client)) keys = keys.Next;
        return keys;
    }

    IEnbClientKeys? IEnbControlKeys.GetClientKeys(IEnbInterfaceClient? client) => Find(client);

    /// <summary>00719ED0(module, name, id): the key is this module's from now on, with the id it is told by. Reported, and false: a name that control_keys.ini does not have
    /// (line 0x65), the id -1 (0x66), one that has a module (0x6C).</summary>
    public bool SetKeyId(ref readonly EnbHeapString module, ref readonly EnbHeapString name, int id)
    {
        fixed (EnbHeapString* key = &name)
        {
            if (s_definitions->Find(key) == null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B949DC, File, 0x65);
                return false;
            }
            if (id == -1)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B949CC, File, 0x66);
                return false;
            }
            var owner = s_owners->FindOrAdd(key);
            if (owner->Module.Length != 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B949A4, File, 0x6C);
                return false;
            }
            owner->Id = id;
            owner->Module.Assign(in module);
            return true;
        }
    }

    /// <summary>0071A100 with 0071A190(client, module, event): the id of the module's key that the event is, with exactly what is held down; -1: none, or one of another module. A
    /// client without keys is reported (line 0x76).</summary>
    public int FindKeyId(IEnbInterfaceClient client, ref readonly EnbHeapString module, ref EnbInputEvent e)
    {
        if (Find(client) is not { } keys)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B94A14, File, 0x76);
            return -1;
        }
        var definition = keys.FindDefinition(new() { Key = e.Key, Flags = e.Flags });
        if (definition == null || definition->Name.Length == 0) return -1;
        var owner = s_owners->Find(&definition->Name);
        return owner != null && owner->Module.Compare(in module) == 0 ? owner->Id : -1;
    }

    /// <summary>The definition of a name, or null (0071E950).</summary>
    internal static EnbKeyDefinition* FindDefinition(ReadOnlySpan<byte> name)
    {
        var found = s_definitions->Find(name);
        return found == null ? null : (EnbKeyDefinition*)*found;
    }

    /// <summary>The groups of the options, a map of its own in 0071B1F0: the number of a "Context", -1 for any other text; the capitals count.</summary>
    public static int ContextOf(ReadOnlySpan<byte> name)
        => name.SequenceEqual("Targeting"u8) ? 0 : name.SequenceEqual("Navigation"u8) ? 1 : name.SequenceEqual("Camera"u8) ? 2
            : name.SequenceEqual("Activation"u8) ? 3 : name.SequenceEqual("Chat"u8) ? 4 : name.SequenceEqual("General"u8) ? 5 : -1;

    // 0071B1F0: every section of control_keys.ini whose name does not begin with "-" is a definition. One without a "Text" is reported (line 0x1A1) and left out; an unknown
    // "Context" is asserted (0x1AC) and is "General". One with a "KEY" has no keys of its own. Not in retail: a name for the second time is left out (retail deletes the first
    // definition, which its lists still name). Then the default keys.
    private static void ReadDefinitions(IEnbFileFactory files)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, "control_keys.ini");
        byte* text = stackalloc byte[0x100], context = stackalloc byte[0x100], fixedKey = stackalloc byte[0x100];
        for (var node = ini.FirstSection; node is { } section; node = section.Next)
        {
            var name = section.Name;
            if (name.Length != 0 && name[0] == (byte)'-') continue;
            ini.GetString(name, "Text"u8, ""u8, new Span<byte>(text, 0x100));
            if (*text == 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B94C68, File, 0x1A1);
                continue;
            }
            if (FindDefinition(name) != null) continue;
            var group = new Span<byte>(context, 0x100);
            ini.GetString(name, "Context"u8, ""u8, group);
            int number = ContextOf(NameOf(group));
            if (number < 0)
            {
                EnbRetailReport.ReportAssertionFailure(0x00B94C34, File, 0x1AC);
                number = 5;
            }
            ini.GetString(name, "KEY"u8, ""u8, new Span<byte>(fixedKey, 0x100));
            var definition = EnbRetailHeap.AllocateMemory<EnbKeyDefinition>();
            fixed (byte* bytes = name)
            {
                definition->Name.Construct();
                definition->Name.Assign(bytes, (uint)name.Length);
            }
            definition->Text.Construct(text);
            definition->FixedKey.Construct(fixedKey);
            definition->Context = number;
            definition->Index = s_count;
            *s_definitions->FindOrAdd(&definition->Name) = (nint)definition;
            EnbKeyMapping point = new() { Definition = definition }, simulator = point;
            if (*fixedKey == 0)
            {
                point.First = ReadKey(ini, name, "PSW_1"u8);
                point.Second = ReadKey(ini, name, "PSW_2"u8);
                simulator.First = ReadKey(ini, name, "SIM_1"u8);
                simulator.Second = ReadKey(ini, name, "SIM_2"u8);
            }
            s_point.Append(point);
            s_simulator.Append(simulator);
            s_count++;
        }
        AddOwn();
        Read(files, ref s_default, null);
    }

    private static ReadOnlySpan<byte> NameOf(ReadOnlySpan<byte> text) => text[..EnbIniClass.StrLen(text)];

    /// <summary>0042A1A0(ini, section, name): a key as the files have it: "^" control, "@" alt and "$" shift before its name; "~" alone is the key "`". A name that is no key's (0042B610)
    /// is 0, with what stands before it; no text is no key.</summary>
    internal static EnbKeyChord ReadKey(EnbIniClass ini, ReadOnlySpan<byte> section, ReadOnlySpan<byte> name)
    {
        Span<byte> buffer = stackalloc byte[0x31];
        ini.GetString(section, name, ""u8, buffer);
        var text = NameOf(buffer);
        if (text is [(byte)'~']) buffer[0] = (byte)'`';
        ushort flags = 0;
        for (; !text.IsEmpty; text = text[1..])
        {
            switch (text[0])
            {
                case (byte)'$': flags |= 0x100; continue;
                case (byte)'@': flags |= 0x400; continue;
                case (byte)'^': flags |= 0x200; continue;
            }
            return new() { Key = EnbRetailKeyIdentity.Code(System.Text.Encoding.Latin1.GetString(text)), Flags = flags };
        }
        return default;
    }

    // 0042A410(ini, section, name, key): the way back, "^" "$" "@" and the name; no key writes nothing.
    private static void WriteKey(EnbIniClass ini, ReadOnlySpan<byte> section, ReadOnlySpan<byte> name, EnbKeyChord key)
    {
        if (key.Key == 0) return;
        string text = ((key.Flags & 0x200) != 0 ? "^" : "") + ((key.Flags & 0x100) != 0 ? "$" : "") + ((key.Flags & 0x400) != 0 ? "@" : "") + EnbRetailKeyIdentity.Name(key.Key);
        ini.PutString(section, name, System.Text.Encoding.Latin1.GetBytes(text + "\0"));
    }

    // 0071C710: as many as there are definitions, each with its own and without a key.
    private static void Prepare(ref EnbHeapVector<EnbKeyMapping> keys)
    {
        keys.Clear();
        keys.Reserve((int)s_count);
        foreach (ref readonly var mapping in s_point.Entries) keys.Append(new EnbKeyMapping { Definition = mapping.Definition });
    }

    /// <summary>0071C4C0(to, from).</summary>
    internal static void Copy(ref EnbHeapVector<EnbKeyMapping> to, ref EnbHeapVector<EnbKeyMapping> from)
    {
        if ((uint)to.Count != s_count) Prepare(ref to);
        from.Entries.CopyTo(to.Entries);
    }

    internal static void CopyDefaults(ref EnbHeapVector<EnbKeyMapping> to, bool simulator) => Copy(ref to, ref simulator ? ref s_simulator : ref s_point);

    /// <summary>0071BD90(keys, section): the keys of a section of keymap.ini; without a section the one that [Default] names as "User". When there is no such section: the default
    /// keys, or for those themselves the ones of control_keys.ini. A line is "1_name=key" or "2_name=key": all that the section does not have is without a key. Reported and passed over: a name
    /// without "_" (0x1F3 and 0x1F8), nothing behind it (0x1FA), a number that is not 1 or 2 (0x207; retail looks for one below 1 only and writes a higher one into the mappings
    /// behind). A name that control_keys.ini does not have is passed over without a word.</summary>
    internal static void Read(IEnbFileFactory files, ref EnbHeapVector<EnbKeyMapping> keys, byte[]? section)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, "keymap.ini");
        bool isDefault = section is null;
        if (section is null)
        {
            section = new byte[0x18];
            ini.GetString("Default"u8, "User"u8, ""u8, section);
        }
        if (ini.FindSection(section) is not { } found)
        {
            Copy(ref keys, ref isDefault ? ref s_point : ref s_default);
            if (isDefault) s_defaultOf = null;
            else if (s_defaultOf is null) ReadOwn(ref keys, section);
            return;
        }
        Prepare(ref keys);
        for (var node = found.FirstEntry; node is { } line; node = line.Next)
        {
            var entry = line.Key;
            int at = entry.IndexOf((byte)'_');
            if (at < 0)
            {
                EnbRetailReport.ReportFailIfTriggered(NoKeyEntry, File, 0x1F3);
                EnbRetailReport.ReportFailIfTriggered(NoKeyEntry, File, 0x1F8);
                continue;
            }
            var name = entry[(at + 1)..];
            if (name.IsEmpty)
            {
                EnbRetailReport.ReportFailIfTriggered(NoKeyEntry, File, 0x1FA);
                continue;
            }
            var definition = FindDefinition(name);
            if (definition == null) continue;
            // atoi
            if (!System.Buffers.Text.Utf8Parser.TryParse(entry, out int set, out _) || set is < 1 or > 2)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B94CC8, File, 0x207);
                continue;
            }
            if (definition->Index < s_retail) keys[(int)definition->Index][set - 1] = ReadKey(ini, section, entry);
        }
        ReadOwn(ref keys, section);
        if (isDefault) s_defaultOf = section;
    }

    /// <summary>0071C170(keys, section): keymap.ini with the section anew, and [Default] naming it.</summary>
    internal static void Write(IEnbFileFactory files, IEnbFileFactory writingFiles, ref EnbHeapVector<EnbKeyMapping> keys, byte[] section)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, "keymap.ini");
        ini.RemoveSection(section);
        ini.PutString("Default"u8, "User"u8, section);
        foreach (ref var mapping in keys.Entries[..(int)s_retail])
        {
            for (int set = 0; set < 2; set++)
                WriteKey(ini, section, System.Text.Encoding.Latin1.GetBytes((set + 1).ToString(CultureInfo.InvariantCulture) + "_" + mapping.Definition->Name.ToString() + "\0"), mapping[set]);
        }
        ini.Save(writingFiles, "keymap.ini");
        WriteOwn(ref keys, section);
    }
}
