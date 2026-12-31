namespace EnbNext.App;

/// <summary>The player saves the last minutes ("/blackbox", Ctrl+F12, the menu Help): a file of the <see cref="NextBlackBox"/>, written beside the game, and the chat says where it is, in one short line. Nothing is saved that he did not ask for, and none is ever taken away. All but the writing
/// is on the client's thread.</summary> <param name="box">Null: with --record the whole session is written down, and there is no box.</param> <param name="wanted">The option: it is on.</param> <param name="say">A line in the chat; with an action it can be clicked where lines can.</param>
/// <param name="show">Shows him the folder.</param>
internal sealed class NextBlackBoxSaver(NextBlackBox? box, string folder, Func<bool> wanted, Action<string, Action?> say, Action<string> show, Action<string> log)
{
    private Task<(NextBlackBox.Saved? Saved, string? Fault)>? _saving;

    public void Save()
    {
        if (box is null) say("This session is already being recorded.", null);
        else if (!wanted()) say(IsOff, null);
        else if (_saving is not null) say("The black box is already being saved.", null);
        else _saving = Task.Run(() => Write(box, folder));
    }

    // Beside the game, and behind it: a thread of the pool that is given back as it was.
    private static (NextBlackBox.Saved? Saved, string? Fault) Write(NextBlackBox box, string folder)
    {
        var before = Thread.CurrentThread.Priority;
        Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
        try { return (box.Save(folder), null); }
        catch (Exception fault) { return (null, fault.ToString()); }
        finally { Thread.CurrentThread.Priority = before; }
    }

    /// <summary>On the client's turns, while there is a chat.</summary>
    public void Turn()
    {
        if (_saving is not { IsCompleted: true } saving) return;
        _saving = null;
        Say(saving.Result.Saved, saving.Result.Fault);
    }

    private void Say(NextBlackBox.Saved? made, string? fault)
    {
        if (fault is not null)
        {
            log("BLACK BOX: " + fault);
            say("The black box could not be saved.", null);
        }
        else if (made is not { } saved) say("There is nothing to save yet.", null);
        else say("Black box saved: " + saved.Path, Show);
    }

    private void Show()
    {
        try { show(folder); }
        catch (Exception fault)
        {
            log("BLACK BOX: its folder: " + fault);
            say("The folder could not be opened.", null);
        }
    }

    /// <summary>For who asks for it while it is off, and once with a lag report.</summary>
    internal const string IsOff = "The black box is off. You can turn it on in the options, under Quality of Life.";

    /// <summary>What is in it, where one is offered to be sent: it leaves the PC then.</summary>
    internal const string Holds = "The black box has no player names and no chat, but it names five busy programs on this PC.";
}
