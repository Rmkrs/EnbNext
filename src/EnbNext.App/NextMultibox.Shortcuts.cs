using System.Text.Json;
using EnbNext.Engine;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>The shortcuts of his other clients in the leader's: a client whose leader is one of the player's own tells it what lies in its twelve places and how that is now, and presses one of them when that client asks. Nothing of its inventory goes
/// out but the names, the tooltips and the pictures (<see cref="EnbRemoteShortcut"/>).</summary>
internal sealed partial class NextMultibox
{
    /// <summary>How often it looks, milliseconds.</summary>
    public const uint ShortcutsEvery = 50;

    private readonly int[] _kinds = new int[EnbNextShortcuts.Count];
    private readonly List<EnbRemoteShortcut> _shortcutsNow = [];
    private EnbRemoteShortcut[] _shortcuts = [];
    private uint _shortcutsAt;
    private Task _tellsShortcuts = Task.CompletedTask;

    private void StepShortcuts(MultiboxPeer bus)
    {
        if (!_tellsShortcuts.IsCompleted || client.FrameTime - _shortcutsAt < ShortcutsEvery || !IsLedByOwn()) return;
        _shortcutsAt = client.FrameTime;
        _tellsShortcuts = bus.PublishShortcutsAsync(LookAtShortcuts());
    }

    private bool IsLedByOwn()
    {
        foreach (var peer in _own)
            if (peer.Leader && Array.IndexOf(peer.GroupMembers, client.PlayerObjectId) >= 0) return true;
        return false;
    }

    // The same array while nothing of it is another, and the same record for each that is as it was.
    private EnbRemoteShortcut[] LookAtShortcuts()
    {
        _shortcutsNow.Clear();
        bool same = true;
        if (Context != null)
        {
            for (int i = 0; i < EnbNextShortcuts.Count; i++)
            {
                if (!client.LookAtShortcut(i, out int kind, out var state)) continue;
                EnbRemoteShortcut? before = null;
                if (_kinds[i] == kind)
                    foreach (var last in _shortcuts)
                        if (last.Slot == i) before = last;
                var now = before;
                if (now == null)
                {
                    var thing = client.DescribeShortcut(i);
                    now = new(i, thing.Name, thing.Tooltip, thing.Icon, thing.Colour.X, thing.Colour.Y, thing.Colour.Z, state.CanPress, state.Cooling, state.Active) { RangeFrame = state.Ring };
                    _kinds[i] = kind;
                }
                else if (now.Usable != state.CanPress || now.Cooling != state.Cooling || now.Active != state.Active || now.RangeFrame != state.Ring)
                    now = now with { Usable = state.CanPress, Cooling = state.Cooling, Active = state.Active, RangeFrame = state.Ring };
                int at = _shortcutsNow.Count;
                same &= at < _shortcuts.Length && ReferenceEquals(_shortcuts[at], now);
                _shortcutsNow.Add(now);
            }
        }
        return same && _shortcutsNow.Count == _shortcuts.Length ? _shortcuts : _shortcuts = [.. _shortcutsNow];
    }

    /// <summary>That client of his presses the shortcut in this place (0 to 11). False: it is not in his group, or not in the same sector.</summary>
    public bool AskForShortcut(Guid pilot, int place)
    {
        if ((uint)place >= EnbNextShortcuts.Count || !Options.Enabled || Bus == null || !client.IsGroupLeader() || Context is not { } context || _telling.Count >= MostWaiting) return false;
        foreach (var peer in _own)
        {
            if (peer.Instance != pilot) continue;
            if (peer.Context?.Sector != context.Sector) return false;
            _telling.Enqueue((new(Guid.NewGuid(), "shortcut", (uint)place, context), peer));
            return true;
        }
        return false;
    }
}

/// <summary>Both together for the windows of the group: what the others have, the circles, and the press.</summary>
internal sealed class NextCircles(NextMultibox box, NextRemoteShortcuts shortcuts) : IEnbNextCircles
{
    public int Count => box.Options.Enabled ? Math.Clamp(box.Options.ShortcutButtons, 0, EnbNextShortcuts.Count) : 0;
    public EnbRemoteShortcutMember[] Members => shortcuts.Members;
    public void Bind(string key, int circle, int place) => shortcuts.Bind(key, circle, place);

    public void Ask(uint avatar, int place)
    {
        foreach (var peer in box.Own)
        {
            if (peer.Avatar != avatar) continue;
            box.AskForShortcut(peer.Instance, place);
            return;
        }
    }

    /// <summary>In each frame, behind <see cref="NextMultibox.Step"/>.</summary>
    public void Step() => shortcuts.Refresh(box.Own, box.Members(), box.Context?.Sector);
}

/// <summary>Which of the shortcuts of his other characters the player has put beside their names, for each character twelve circles with the place of a shortcut or -1. A character that has been there stays in the list as long as it is in the group.</summary>
internal sealed class NextRemoteShortcuts
{
    private sealed record Binding(string Key, int[] Slots);
    private static readonly int[] s_none = [-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1];

    private readonly string _path;
    private Binding[] _bindings = [];
    private readonly List<EnbRemoteShortcutMember> _now = [];

    public NextRemoteShortcuts(string path)
    {
        _path = path;
        try
        {
            _bindings = Read();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // as if there were none, until one is changed
    }

    // One that is damaged is as none; whoever writes keeps a copy of it.
    private Binding[] Read()
    {
        try { return [.. (JsonSerializer.Deserialize<Binding?[]>(EnbNext.Installation.EnbWholeFile.Read(_path) ?? "[]") ?? []).Where(static b => b is { Key: not null, Slots: not null }).Select(static b => b! with { Slots = Twelve(b.Slots) })]; }
        catch (JsonException) { return []; }
    }

    private static int[] Twelve(int[] slots)
    {
        int[] all = [.. s_none];
        for (int i = 0; i < Math.Min(slots.Length, all.Length); i++) all[i] = slots[i] is >= 0 and < 12 ? slots[i] : -1;
        return all;
    }

    /// <summary>The same array as long as nothing of it is another.</summary>
    public EnbRemoteShortcutMember[] Members { get; private set; } = [];

    public static string KeyOf(MultiboxState peer) => peer.Account.ToString("N") + "/" + peer.Character;

    /// <summary>After each look at the others: <paramref name="own"/> are those of the group, <paramref name="members"/> all numbers in it, <paramref name="sector"/> where the player is.</summary>
    public void Refresh(IReadOnlyList<MultiboxState> own, uint[] members, uint? sector)
    {
        _now.Clear();
        bool same = true;
        foreach (var known in Members)
        {
            if (Array.IndexOf(members, known.Avatar) < 0) continue;
            MultiboxState? peer = null;
            for (int i = 0; i < own.Count; i++)
                if (own[i].Avatar == known.Avatar) peer = own[i];
            Add(peer != null ? MemberOf(peer, sector, known) : known.Online ? known with { Here = false, Online = false } : known, ref same);
        }
        int kept = _now.Count;
        for (int i = 0; i < own.Count; i++)
        {
            bool there = false;
            for (int k = 0; k < kept; k++) there |= _now[k].Avatar == own[i].Avatar;
            if (!there) Add(MemberOf(own[i], sector, null), ref same);
        }
        if (!same || _now.Count != Members.Length) Members = [.. _now];
    }

    private void Add(EnbRemoteShortcutMember member, ref bool same)
    {
        same &= _now.Count < Members.Length && ReferenceEquals(Members[_now.Count], member);
        _now.Add(member);
    }

    private EnbRemoteShortcutMember MemberOf(MultiboxState peer, uint? sector, EnbRemoteShortcutMember? known)
    {
        bool here = peer.Context is { } context && context.Sector == sector;
        if (known != null && Shows(known.Slots, peer.Shortcuts) && known.Name == peer.Name) return known.Here == here && known.Online ? known : known with { Here = here, Online = true };
        string key = KeyOf(peer);
        return new(peer.Avatar, key, peer.Name, here, Sound(peer.Shortcuts), SlotsOf(key));
    }

    // Another client can send anything: each of the twelve places counts once, with what was said of it first; what is none is left out.
    private static bool Counts(EnbRemoteShortcut? told, ref int seen)
    {
        if (told is not { Slot: >= 0 and < 12 } || (seen & 1 << told.Slot) != 0) return false;
        seen |= 1 << told.Slot;
        return true;
    }

    private static bool Shows(EnbRemoteShortcut[] shown, EnbRemoteShortcut[] told)
    {
        int at = 0, seen = 0;
        foreach (var one in told)
            if (Counts(one, ref seen) && (at >= shown.Length || !shown[at++].Equals(one))) return false;
        return at == shown.Length;
    }

    private static EnbRemoteShortcut[] Sound(EnbRemoteShortcut[] told)
    {
        int seen = 0;
        return [.. told.Where(one => Counts(one, ref seen))];
    }

    // Apart, so that a member who is as before makes nothing.
    private int[] SlotsOf(string key) => Array.Find(_bindings, b => b.Key == key)?.Slots ?? s_none;

    /// <summary>That place of that character comes into the circle, -1 takes it out; written at once. False: there is no such circle, or it could not be written.</summary>
    public bool Bind(string key, int circle, int place)
    {
        if (circle is < 0 or >= 12 || place is < -1 or >= 12 || !Array.Exists(Members, m => m.Key == key)) return false;
        int[] slots;
        try
        {
            // What his other clients have changed since is there too.
            using var alone = EnbNext.Installation.EnbWholeFile.Alone(_path);
            var there = Read();
            slots = [.. Array.Find(there, b => b.Key == key)?.Slots ?? s_none];
            slots[circle] = place;
            Binding[] all = [.. there.Where(b => b.Key != key), new(key, slots)];
            EnbNext.Installation.EnbWholeFile.Write(_path, JsonSerializer.Serialize(all));
            _bindings = all;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        Members = [.. Members.Select(m => m.Key == key ? m with { Bindings = slots } : m)];
        return true;
    }
}
