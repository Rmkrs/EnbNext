using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Installation;
using EnbNext.RetailRender;

namespace EnbNext.App;

/// <summary>Not in the original client: retail's options of the character who plays (player%d_options.ini: camera, interface, how the chat looks), where the player has said that they are the same for all his characters ("Game options" of settings-scopes.json).
/// Then those of all go into his before the client looks at them, what is changed here goes to all, and what another client changed comes from there within a second. The picture, the sound, the channels and the page of the captain's log stay each character's own.
/// The character's file is retail's, so it is read and written through <see cref="EnbPlayerFolder"/> alone; the one for all is Next's (all-characters/game-options.ini).</summary>
internal sealed class NextGameOptions(string folder, Action<string> log) : IDisposable
{
    private readonly NextSharedText _text = new(folder, "game-options.ini", "The game options", static s => s.GameOptions, static (s, all) => s with { GameOptions = all }, log);
    private EnbOptionsManager? _options;
    private bool _late;

    public bool IsForAll => _text.IsForAll;

    /// <summary>All his characters have from now on what this one has, but for what stays each one's own; or each has his own again.</summary>
    public bool SetForAll(bool all) => _text.SetForAll(all);

    /// <summary>These were read just now, and nobody has asked them yet.</summary>
    public void Begin(EnbOptionsManager options, EnbPlayerFolder player)
    {
        bool newer = Leave();
        _late = false;
        string name = options.FileName, own = Path.Combine(player.Directory, name);
        _options = options;
        _text.Saves ??= () =>
        {
            if (IsHis) EnbClientStart.SaveOptions(_options!);
        };
        newer |= _text.Begin(own, new(Encoding.Latin1, static (shared, his) => his is null ? shared : EnbRetailCinematicOptionsWriter.ShareOptions(shared, his),
            (own, () => Read(player, name), text => player.Write(name, Encoding.Latin1.GetBytes(text))), EnbRetailCinematicOptionsWriter.JoinOptions, EnbWholeFile.Alone));
        if (newer || _late) options.ReadAgain(EnbGameFiles.Factory);
        _late = false;
    }

    // His file, held while he comes, is not "no file yet": then he would get the picture, the sound and the channels of another one for good.
    private string? Read(EnbPlayerFolder player, string name)
    {
        byte[]? bytes = player.OwnOrHeld(name, out bool late);
        _late |= late;
        return bytes is null ? null : Encoding.Latin1.GetString(bytes);
    }

    /// <summary>Once a frame. True: they are others than before, by another client or because his file could not be read until now.</summary>
    public bool Step() => Taken(_text.Step());

    private bool Taken(bool other)
    {
        other |= _late;
        _late = false;
        if (other && IsHis) _options!.ReadAgain(EnbGameFiles.Factory);
        return other;
    }

    // They are still those the client has: with the end of the session they are saved and gone.
    private bool IsHis => _options is { } its && ReferenceEquals(EnbClientStart.Options, its);

    /// <summary>His session is over and his options are saved: what was changed last goes to all. True: another client has changed them.</summary>
    public bool Leave()
    {
        bool other = _options is not null && Taken(_text.Look());
        _text.Leave();
        _options = null;
        return other;
    }

    public void Dispose() => _text.Dispose();
}

/// <summary>Not in the original client: the choice of an old Next, "Same settings for all characters", which named one character whose settings all had (shared-character-settings.json). It is taken over: each section is one set for all, and begins as that character has it.</summary>
internal static class NextOldSettings
{
    // The names are those of the old file.
    private sealed record Choice(string? Server, string? Login, ulong Account, ulong Avatar, uint Session);

    private static readonly TimeSpan s_others = TimeSpan.FromSeconds(1);

    /// <summary>Before any setting of a character is read. What cannot be done now is done with the next character: until then the old file stays.</summary>
    /// <param name="folder">Where startup.json is.</param>
    /// <param name="player">Where retail keeps the player's files.</param>
    public static void Take(string folder, string player, Action<string> log)
    {
        string old = Path.Combine(folder, "shared-character-settings.json");
        if (!File.Exists(old)) return;
        try
        {
            using var one = new Mutex(false, "EnbNext-own-" + EnbPlayerFolder.Hash(Path.GetFullPath(old)));
            try
            {
                if (!one.WaitOne(s_others)) return;
            }
            catch (AbandonedMutexException) { } // a client ended in the middle: the old file is still there, and all is done again
            try
            {
                // Another client was faster: what the player changed since stays.
                if (File.Exists(old) && Put(folder, player, old, log)) File.Delete(old);
            }
            finally { one.ReleaseMutex(); }
        }
        catch (Exception fault) when (EnbPlayerFolder.IsOfTheDisk(fault) || fault is JsonException) { log("The settings of an old Next for all characters: " + fault.Message); }
    }

    private static bool Put(string folder, string player, string old, Action<string> log)
    {
        if (JsonSerializer.Deserialize<Choice>(File.ReadAllText(old)) is not { } his) return true;
        // Retail's number of the character, with the bytes turned (007F84F0).
        string options = $"player{BinaryPrimitives.ReverseEndianness(his.Session) % 1000000000}_options.ini";
        (string From, string To)[] all =
        [
            (Path.Combine(player, options), "game-options.ini"),
            (EnbCharacterInterfaceSettings.PathFor(his.Account, his.Avatar, Path.Combine(folder, "characters")), "navigation.json"),
            (NextMultiboxFile.PathFor(folder, his.Server ?? "", his.Login ?? "", his.Session), "multibox.json"),
            (NextMultiboxFile.PathFor(folder, his.Server ?? "", his.Login ?? "", his.Session, "modern-chat"), "chat-tabs.json"),
        ];
        var files = new EnbSettingsMirror(Encoding.Latin1, static (shared, _) => shared); // byte for byte
        foreach (var (from, to) in all)
            if (files.Read(from) is { } text) files.Write(Path.Combine(folder, "all-characters", to), text);
        return new EnbOwnFile<SettingsScopes>(Path.Combine(folder, "settings-scopes.json"), static () => new(), log).Write(new(true, true, true, true));
    }
}
