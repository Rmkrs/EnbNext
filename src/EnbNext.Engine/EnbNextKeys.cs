using System.Text;
using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: who keeps the keys of Next's own actions (<see cref="EnbNextControls"/>) for each section of keymap.ini, and which interface the player has. The files of retail never hear of them.</summary>
internal interface IEnbNextKeyKeeper
{
    /// <summary>The two keys of each action, as keymap.ini writes keys; null: nothing was saved for that section.</summary>
    Dictionary<string, string[]>? Load(string section);
    /// <summary>What the client has for that section without a file; what is saved later goes by it when the file was there and could not be read.</summary>
    void Began(string section, Dictionary<string, string[]> keys);
    void Save(string section, Dictionary<string, string[]> keys);
    bool IsModern { get; }
}

public sealed unsafe partial class EnbControlKeysManager
{
    /// <summary>Not in the original client: with it the keys of Next's actions stand behind those of control_keys.ini. Given before the first client is made; null: only retail's.</summary>
    internal static IEnbNextKeyKeeper? Own;

    // How many of the definitions are control_keys.ini's; Next's come behind them.
    private static uint s_retail;
    // Whose keys the default ones are; null: nobody's.
    private static byte[]? s_defaultOf;

    internal static int RetailCount => (int)s_retail;

    private static string TextOf(ReadOnlySpan<byte> name) => Encoding.Latin1.GetString(NameOf(name));

    // Behind control_keys.ini, with its defaults; one whose key something of retail's has goes without.
    private static void AddOwn()
    {
        s_retail = s_count;
        if (Own is null) return;
        foreach (var own in EnbNextControls.Definitions)
        {
            var name = Encoding.Latin1.GetBytes(own.Action);
            if (FindDefinition(name) != null) continue;
            var definition = EnbRetailHeap.AllocateMemory<EnbKeyDefinition>();
            fixed (byte* bytes = name, text = Encoding.Latin1.GetBytes(own.Text + "\0"), none = "\0"u8)
            {
                definition->Name.Construct();
                definition->Name.Assign(bytes, (uint)name.Length);
                definition->Text.Construct(text);
                definition->FixedKey.Construct(none);
            }
            definition->Context = ContextOf(Encoding.Latin1.GetBytes(own.Context));
            definition->Index = s_count;
            *s_definitions->FindOrAdd(&definition->Name) = (nint)definition;
            s_point.Append(new EnbKeyMapping { Definition = definition, First = Free(ref s_point, own.PswPrimary), Second = Free(ref s_point, own.PswAlternate) });
            s_simulator.Append(new EnbKeyMapping { Definition = definition, First = Free(ref s_simulator, own.FpsPrimary), Second = Free(ref s_simulator, own.FpsAlternate) });
            s_count++;
        }
    }

    // That key, when nothing has it yet.
    private static EnbKeyChord Free(ref EnbHeapVector<EnbKeyMapping> keys, string text)
    {
        var chord = ChordOf(text);
        if (chord.Key == 0) return default;
        foreach (ref readonly var other in keys.Entries)
            if (other.First.Value == chord.Value || other.Second.Value == chord.Value) return default;
        return chord;
    }

    /// <summary>As <see cref="ReadKey"/>, without a file.</summary>
    internal static EnbKeyChord ChordOf(string text)
    {
        if (text == "~") text = "`";
        ushort flags = 0;
        for (int i = 0; i < text.Length; i++)
        {
            ushort flag = text[i] switch { '$' => 0x100, '@' => 0x400, '^' => 0x200, _ => 0 };
            if (flag == 0) return new() { Key = EnbRetailKeyIdentity.Code(text[i..].Trim()), Flags = flags };
            flags |= flag;
        }

        return default;
    }

    internal static string TextOf(EnbKeyChord key)
        => key.Key == 0 ? "" : ((key.Flags & 0x400) != 0 ? "@" : "") + ((key.Flags & 0x200) != 0 ? "^" : "") + ((key.Flags & 0x100) != 0 ? "$" : "") + EnbRetailKeyIdentity.Name(key.Key);

    // What the player saved for that section; an action nobody has saved yet has its default, when nothing else has that key.
    private static void ReadOwn(ref EnbHeapVector<EnbKeyMapping> keys, byte[] section)
    {
        if (Own is not { } own || s_retail == s_count) return;
        var saved = own.Load(TextOf(section));
        var mine = keys.Entries[(int)s_retail..];
        foreach (ref var mapping in mine) mapping.First = mapping.Second = default;
        foreach (ref var mapping in mine)
        {
            if (saved is null || !saved.TryGetValue(mapping.Definition->Name.ToString(), out var two)) continue;
            for (int set = 0; set < Math.Min(2, two?.Length ?? 0); set++) mapping[set] = Free(ref keys, two![set]);
        }

        foreach (ref var mapping in mine)
        {
            string name = mapping.Definition->Name.ToString();
            if (saved?.ContainsKey(name) == true || EnbNextControls.Definitions.FirstOrDefault(d => d.Action == name) is not { } definition) continue;
            mapping.First = Free(ref keys, definition.PswPrimary);
            if (mapping.First.Key == 0) mapping.First = Free(ref keys, definition.FpsPrimary); // he plays with the second set
        }

        if (saved is null) own.Began(TextOf(section), OwnOf(ref keys));
    }

    private static Dictionary<string, string[]> OwnOf(ref EnbHeapVector<EnbKeyMapping> keys)
    {
        var all = new Dictionary<string, string[]>();
        foreach (ref readonly var mapping in keys.Entries[(int)s_retail..]) all[mapping.Definition->Name.ToString()] = [TextOf(mapping.First), TextOf(mapping.Second)];
        return all;
    }

    private static void WriteOwn(ref EnbHeapVector<EnbKeyMapping> keys, byte[] section)
    {
        if (Own is { } own && s_retail != s_count) own.Save(TextOf(section), OwnOf(ref keys));
    }

    /// <summary>Whether the options have this one now: what only one of the two interfaces uses is not shown in the other.</summary>
    internal static bool IsShown(EnbKeyDefinition* definition)
    {
        if (Own is not { } own || definition == null) return true;
        string name = definition->Name.ToString();
        return name == EnbNextControls.ShiftShortcuts && own.IsModern ? SwapsShortcuts?.Invoke() == true : EnbNextControls.Shown(name, own.IsModern);
    }

    /// <summary>The action bar of the Modern UI shows six slots, and the other six while Alt is held.</summary>
    internal static Func<bool>? SwapsShortcuts;

    /// <summary>Which window of the Modern UI the key opens, as a place in <see cref="EnbNextControls.Windows"/>; -1: none, or the player has retail's interface.</summary>
    internal static int WindowOf(EnbKeyDefinition* definition)
    {
        if (Own is not { IsModern: true } || definition == null) return -1;
        string name = definition->Name.ToString();
        for (int i = 0; i < EnbNextControls.Windows.Length; i++) if (EnbNextControls.Windows[i].Action == name) return i;
        return -1;
    }
}

/// <summary>Not in the original client: a chat that is seen in place of the client's own, which still has the keys for it.</summary>
internal interface IEnbOwnChatKeys
{
    /// <summary>So many lines further up, or down.</summary>
    void ScrollLines(int lines);
    void ScrollPages(int pages);
    /// <summary>Only the typed line is seen, or all again.</summary>
    void ToggleHidden();
}

public unsafe partial class EnbSClient
{
    /// <summary>Null: the client's own chat is seen.</summary>
    internal IEnbOwnChatKeys? OwnChatKeys { get; set; }
}

public unsafe partial class EnbChatPanel
{
    /// <summary>Not in the original client: the captain's log opens as from the chat's menu, or it goes as with its own "Exit", with what was written.</summary>
    internal void ToggleLog() => TogglePage(EnbChatPage.CaptainsLog);

    /// <summary>Not in the original client: the same for the others of the chat's menus.</summary>
    internal void TogglePage(EnbChatPage page)
    {
        int exit = (page, PageF8) switch
        {
            (EnbChatPage.CaptainsLog, EnbCaptainsLogWindow) => EnbCaptainsLogWindow.ExitId,
            (EnbChatPage.Friends, EnbFriendsWindow) => EnbFriendsWindow.Exit,
            (EnbChatPage.Guild, EnbGuildWindow) => EnbGuildWindow.Exit,
            (EnbChatPage.GroupFinder, EnbGroupFinderWindow) => EnbGroupFinderWindow.Exit,
            (EnbChatPage.Commands, EnbCommandsWindow) => EnbCommandsWindow.Exit,
            _ => 0,
        };
        if (exit != 0) PageF8!.OnAction(exit);
        else OpenPage(page);
    }
}

/// <summary>Not in the original client: the keys of Next's actions while the client's own keys of the flight are taken (<see cref="EnbHotKeyWindow"/>), in the same view. A window without anything to see. What only the Modern UI uses has no key without it.</summary>
internal sealed class EnbNextKeyWindow(EnbSClient client, EnbNextKeys keys) : EnbInterfaceWindow(client, 0x84)
{
    protected override void AddKeys(IEnbClientKeys? list)
    {
        if (list is null || EnbControlKeysManager.Own is null) return;
        for (int i = 0; i < EnbNextControls.Definitions.Length; i++)
            if (keys.Has(EnbNextControls.Definitions[i].Action)) list.AddKeys(Keys4C, Encoding.Latin1.GetBytes(EnbNextControls.Definitions[i].Action), i);
    }

    protected override void RemoveKeys(IEnbClientKeys? list)
    {
        if (list is null || EnbControlKeysManager.Own is null) return;
        for (int i = 0; i < EnbNextControls.Definitions.Length; i++)
            if (keys.Has(EnbNextControls.Definitions[i].Action)) list.RemoveKeys(Keys4C, Encoding.Latin1.GetBytes(EnbNextControls.Definitions[i].Action));
    }

    public override bool OnAction(int id) => (uint)id < (uint)EnbNextControls.Definitions.Length && keys.Press(EnbNextControls.Definitions[id].Action);
}

/// <summary>Not in the original client: what the keys of Next's actions do. Whoever has such a thing (a window of the Modern UI, the interface that is hidden) gives it here by the action's name; an action nobody has given takes no key.</summary>
internal sealed class EnbNextKeys(EnbSClient client)
{
    private readonly Dictionary<string, Action> _does = [];
    private EnbNextKeyWindow? _window;
    private bool _modern;

    /// <summary>The action does this from now on; null: nothing.</summary>
    public void Give(string action, Action? does)
    {
        if (!EnbNextControls.IsNext(action)) throw new ArgumentException("No action of Next's: " + action);
        Drop();
        if (does is null) _does.Remove(action);
        else _does[action] = does;
    }

    internal bool Has(string action) => _does.ContainsKey(action) && EnbNextControls.Shown(action, _modern);

    internal bool Press(string action)
    {
        if (!Has(action)) return false;
        _does[action]();
        return true;
    }

    /// <summary>Once a frame: in the view that has the client's own keys.</summary>
    internal void Step(bool modern)
    {
        var view = client.HotKeys1290?.View48;
        if (view == _window?.View48 && modern == _modern) return;
        Drop();
        _modern = modern;
        if (view is null) return;
        _window ??= new(client, this);
        _window.SetView(view, true);
    }

    // The keys go as they were taken.
    private void Drop() => _window?.SetView(null, false);

    internal void Leave()
    {
        Drop();
        _window?.Release();
        _window = null;
        _does.Clear();
    }
}
