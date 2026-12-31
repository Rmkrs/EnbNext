using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Not in the original client: the size and place of the window of one character, or of one member of a group, in Next's file (characters/ACCOUNT-CHARACTER.json, or the member's), between that file and the window (<see cref="EnbHostWindow"/>).</summary> <param
/// name="startup">startup.json; the others lie beside it.</param>
internal sealed class NextDisplayFile(EnbHostWindow window, string startup, Action<string> log)
{
    private NextFileWriter<EnbCharacterDisplayPreferences>? _file;
    private EnbCharacterDisplayPreferences? _kept;

    /// <summary>This character plays now, by the numbers the server has for him and his account.</summary>
    public void Begin(ulong account, ulong character) => Begin(EnbCharacterDisplayPreferences.PathFor(startup, account, character), false);

    /// <summary>The program was started for this member of a group: he always has his own.</summary>
    public void BeginMember(Guid group, Guid member) => Begin(SavedGroupStore.DisplayPath(startup, group, member), true);

    private void Begin(string path, bool always)
    {
        Leave();
        _file = new(new(path, static () => new(), log), Take);
        Take(_file.Read());

        // While somebody holds his file the window is that of all, and nothing is written into his.
        void Take(EnbCharacterDisplayPreferences read)
        {
            bool isHeld = _file!.IsHeld;
            var his = !isHeld && File.Exists(path) ? read : null;
            window.TakeOwn(his, always && !isHeld);
            _kept = his;
        }
    }

    /// <summary>Once a frame: what has changed is written, and not what is shown on trial.</summary>
    public void Step()
    {
        if (_file is not { } file || file.IsHeld && window.OnTrial) return;
        if (!window.OnTrial) Keep(file);
        file.Step();
    }

    private void Keep(NextFileWriter<EnbCharacterDisplayPreferences> file)
    {
        if (file.IsHeld || window.Own is not { } own || own == _kept) return;
        _kept = own;
        file.Keep(own);
    }

    /// <summary>The character goes, and the client goes on: the window is as it is for all.</summary>
    public void Leave()
    {
        if (_file is not { } file) return;
        window.Cancel();
        window.Capture();
        Keep(file);
        file.Finish(TimeSpan.FromSeconds(1));
        window.LeaveOwn();
        (_file, _kept) = (null, null);
    }

    /// <summary>The program ends; the window has its last place already and is not moved any more.</summary>
    public void Finish(TimeSpan limit)
    {
        if (_file is not { } file) return;
        Keep(file);
        file.Finish(limit);
    }
}
