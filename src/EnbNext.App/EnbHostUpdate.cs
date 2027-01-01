using System.Globalization;
using EnbNext.Assets;
using EnbNext.Engine;

namespace EnbNext.App;

/// <summary>The update of the game's files (<see cref="EnbGameUpdate"/>) at the login of the ported client: who wants to log in waits for it, the screen says what is done, and what came of it is taken: new files of the game make the program start anew, the launcher's two are read
/// again. <para>A check that finds nothing is not seen. One that takes longer than a second is, but only by who waits for it.</para></summary>
internal sealed class EnbHostUpdate(EnbGameUpdate update, Action<Action> readAgain, Func<uint> clock) : IEnbHostFeature, IEnbNextUpdate
{
    /// <summary>How long a wait may be before it is explained. Nothing else here goes by the clock: what is over stands until he has pressed "OK".</summary>
    internal const uint Patience = 1000;

    private enum Says { Nothing, Checks, Waits, Fetches, Places, StartsAnew, Failed, Cut, TooNew, NoAnswer, Examines, AllRight, Repaired }

    private Says _says;
    private (int Files, long Size, int Percent) _shown = (-1, -1, -1);
    private EnbUpdateResult? _seen, _closed;
    private uint? _asked;
    private int _turns;
    private bool _may, _refused;
    // He has pressed "Repair Game", and it has not begun yet; it runs, or what it came to is said.
    private bool _wants, _repairs;
    private Task? _reads;
    private bool _read;

    public string Title { get; private set; } = "";
    public string Text { get; private set; } = "";
    public bool IsOver => _says is Says.StartsAnew or Says.Failed or Says.TooNew or Says.NoAnswer or Says.AllRight or Says.Repaired;
    public bool HoldsNobody => _says == Says.NoAnswer;
    /// <summary>A repair can be left until it fetches.</summary>
    public bool CanStop => _repairs && _says is Says.Checks or Says.Waits or Says.Examines;
    public bool CanTryAgain => _says == Says.Cut;
    public bool EndsProgram => _says == Says.StartsAnew;

    /// <summary>What the login screen shows; null: nothing.</summary>
    public IEnbNextUpdate? Shown => _says == Says.Nothing ? null : this;

    /// <summary>The files this program has read are old, and he has read so: it ends, and starts anew.</summary>
    public bool StartsAnew { get; private set; }

    /// <summary>Somebody wants to log in. Once he may, everybody may, for as long as this client is there.</summary>
    public bool MayLogIn()
    {
        if (_may) return true;
        _asked ??= clock();
        _refused = !update.MayLogIn();
        if (StartsAnew || _refused || !HasRead()) return false;
        // Whoever waits for it, he or a login by the arguments or of a group, goes on when he has read what came of it.
        Look();
        if (HoldsNobody) Set(Says.Nothing); // what becomes of the login he sees at once
        if (IsOver) return false;
        _repairs = false;
        return _may = true;
    }

    // The launcher's two, on a thread of its own; who logs in waits for that too.
    private bool HasRead()
    {
        if (update.Result is not { ReadAgain: true }) return true;
        _reads ??= Task.Run(() => readAgain(() => _read = true)); // and that in a turn of the client
        return _read || _reads.IsFaulted;
    }

    public bool CanRepair => !_wants && !StartsAnew && _says == Says.Nothing && update.CanRepair;

    public void Repair()
    {
        _wants = CanRepair;
        BeginRepair();
    }

    // A thread of before may still be at its end: then in the next turn.
    private void BeginRepair()
    {
        if (!_wants) return;
        if (!update.Repair())
        {
            _wants = update.Result is not { StartAnew: true };
            return;
        }

        (_wants, _repairs, _may, _read, _reads, _seen, _asked) = (false, true, false, false, null, null, null);
        Look();
    }

    public void Stop() => update.CancelRepair();

    public void TryAgain()
    {
        if (_repairs && update.CanRepair)
        {
            _wants = true;
            BeginRepair();
            return;
        }

        _repairs = false;
        _seen = null;
        update.Start();
        Look();
    }

    public void Close()
    {
        if (_says == Says.StartsAnew)
        {
            StartsAnew = true;
            return;
        }

        if (_says == Says.TooNew) update.Told();
        _repairs = false; // what comes now is an update again
        _closed = update.Result;
        _seen = _closed;
        Set(Says.Nothing);
    }

    public void Before(EnbKernel kernel)
    {
        // The login screen is there, and has been drawn: what a start reads is read.
        if (_turns < 2 && (_may || kernel?.Front04 is EnbLoginTask { View10.Screen1B4: not null }) && ++_turns == 2) update.Loaded();
        BeginRepair();
        if (update.Result is not null) HasRead();
        Look();
    }

    private void Look()
    {
        bool isRefused = _refused; // since the last look
        _refused = false;
        bool isLong = _asked is { } asked && unchecked(clock() - asked) >= Patience;
        if (update.Result is { } result)
        {
            if (_may && _says is Says.Cut or Says.Waits) Set(Says.Nothing); // it was put right without the player
            if (ReferenceEquals(result, _seen))
            {
                // He was let in, and then another client began to exchange files, or was ended while it did.
                if (isRefused && isLong && result.LetsIn && _says is Says.Nothing or Says.NoAnswer or Says.Waits) Set(update.IsBroken && !update.IsExchanged ? Says.Cut : Says.Waits);
                else if (!isRefused && _says == Says.Waits) Set(Says.Nothing); // nobody waits any more
                return;
            }

            _seen = result;
            if (result.End == EnbUpdateEnd.Cancelled) _repairs = false;
            // Looked at once: a file of Next's says that an exchange did not come to its end.
            Set(result switch
            {
                { StartAnew: true } => Says.StartsAnew,
                { End: EnbUpdateEnd.Placed } when _repairs => Says.Repaired,
                { End: EnbUpdateEnd.Nothing } when _repairs => Says.AllRight,
                { End: EnbUpdateEnd.Failed or EnbUpdateEnd.Held } when update.IsBroken => Says.Cut,
                { End: EnbUpdateEnd.Failed or EnbUpdateEnd.Held } => Says.Failed,
                { End: EnbUpdateEnd.TooNew, Tell: true } => Says.TooNew,
                { End: EnbUpdateEnd.Unreachable } when _repairs => Says.Failed,
                { End: EnbUpdateEnd.Unreachable, Why: not null } when _asked is null => Says.NoAnswer, // who waits for his login goes on at once
                _ => Says.Nothing,
            });
            return;
        }

        var doing = update.Doing;
        if (doing == EnbGameUpdate.Work.Fetches)
        {
            var (files, bytes) = (update.Files, update.Bytes);
            Set(Says.Fetches);
            int percent = bytes.Of > 0 ? (int)(bytes.Done * 100 / bytes.Of) : 0;
            var now = (files.Done, bytes.Done / 104858, percent);
            if (now == _shown) return;
            _shown = now;
            Text = string.Create(CultureInfo.InvariantCulture, $"{files.Done} of {files.Of} files, {bytes.Done / 1048576.0:0.0} of {bytes.Of / 1048576.0:0.0} MB\n{percent}%");
        }
        else if (doing == EnbGameUpdate.Work.Places) Set(Says.Places);
        else if (doing == EnbGameUpdate.Work.Examines)
        {
            var (files, bytes) = (update.Files, update.Bytes);
            Set(Says.Examines);
            int percent = bytes.Of > 0 ? (int)(bytes.Done * 100 / bytes.Of) : 0;
            var now = (files.Done, 0L, percent);
            if (files.Of == 0 || now == _shown) return;
            _shown = now;
            Text = string.Create(CultureInfo.InvariantCulture, $"{files.Done} of {files.Of} files\n{percent}%");
        }
        else Set(!isLong && !_repairs ? Says.Nothing : doing == EnbGameUpdate.Work.Waits ? Says.Waits : Says.Checks);
    }

    private void Set(Says says)
    {
        if (_says == says) return;
        _says = says;
        _shown = (-1, -1, -1);
        (Title, Text) = says switch
        {
            Says.Checks => (_repairs ? Checking : "Looking for updates.", "One moment, please."),
            Says.Examines => (Checking, "One moment, please."),
            Says.AllRight => ("All game files are in order.", ""),
            Says.Repaired => (Repaired(_seen!), ""),
            Says.Waits => (_repairs ? Checking : Updating, _repairs ? "Another EnbNext is updating the game. One moment, please." : "Another EnbNext is doing it. One moment, please."),
            Says.Fetches => (_repairs ? Repairing : Updating, ""),
            Says.Places => (_repairs ? Repairing : Updating, "Almost done."),
            Says.StartsAnew => (_repairs ? Repaired(_seen!) : "The game has been updated.", ""),
            Says.Failed when _repairs => ("The game could not be repaired.", WhyNotRepaired(_seen!)),
            Says.Failed => ("The game could not be updated.", WhyFailed(_seen!)),
            Says.Cut => (_repairs ? "The repair was not finished." : "The update was not finished.", WhyCut(_seen)),
            Says.TooNew => ("This update needs a newer EnbNext.", _repairs ? "Nothing was repaired. You can go on playing." : "You can go on playing."),
            Says.NoAnswer => (_seen!.Why == EnbGameUpdate.NoAnswer ? "The update server did not answer." : _seen.Why!, ""),
            _ => ("", ""),
        };
    }

    private const string Checking = "Checking the game files.", Repairing = "The game is being repaired.", Updating = "The game is being updated.", NoRights = "EnbNext may not write to the game's folder.", InUse = "Another program is using a file of the game.";

    // Why, and what he can do about it, a line each. The log has the rest (EnbUpdateResult.Why).
    private static string WhyFailed(EnbUpdateResult result) => result switch
    {
        { End: EnbUpdateEnd.Held } => InUse + "\nYou can play. Close that program before the next start.",
        { Fault: EnbUpdateFault.Line } => "The new files could not be downloaded.\nYou can play. The next start tries again.",
        { Fault: EnbUpdateFault.Wrong } => NotRight(result) + "\nYou can play. The next start tries again.",
        { Fault: EnbUpdateFault.Space } => "There is not enough free space on the disk.\nYou can play. Free some space before the next start.",
        { Fault: EnbUpdateFault.Rights } => NoRights + "\nYou can play. Allow it before the next start.",
        _ => "A file of the game could not be replaced.\nYou can play. The next start tries again.",
    };

    private static string NotRight(EnbUpdateResult result) => $"Net-7 has a file that is not right: {result.File}.";

    private static string Repaired(EnbUpdateResult result) => result.Repaired == 0 ? "The game has been repaired." : result.Repaired == 1 ? "1 file was repaired." : result.Repaired.ToString(CultureInfo.InvariantCulture) + " files were repaired.";

    private static string WhyNotRepaired(EnbUpdateResult result) => result switch
    {
        { Fault: EnbUpdateFault.Plays } => "Another copy of the game is open.\nClose it, then press Repair Game again.",
        { End: EnbUpdateEnd.Held } => InUse + "\nClose that program, then press Repair Game again.",
        { End: EnbUpdateEnd.Unreachable } => "The update server did not answer.\nPlease try again later.",
        { Fault: EnbUpdateFault.Line } => "The files could not be downloaded.\nPlease try again later.",
        { Fault: EnbUpdateFault.Wrong } => NotRight(result) + "\nNothing was changed. Please try again later.",
        { Fault: EnbUpdateFault.Space } => "There is not enough free space on the disk.\nFree some space, then press Repair Game again.",
        { Fault: EnbUpdateFault.Rights } => NoRights + "\nAllow it, then press Repair Game again.",
        _ => "A file of the game could not be replaced.\nPlease press Repair Game again.",
    };

    private string WhyCut(EnbUpdateResult? result) => result switch
    {
        _ when !update.AsksTheServer => "Updates are off for this start.\nStart EnbNext without " + Without + ".",
        { End: EnbUpdateEnd.Held } => InUse + "\nClose that program, then press Try again.",
        { Fault: EnbUpdateFault.Line } => "The update server did not answer.\nPress Try again in a moment.",
        { Fault: EnbUpdateFault.Wrong } => NotRight(result) + "\nPress Try again later.",
        { Fault: EnbUpdateFault.Space } => "There is not enough free space on the disk.\nFree some space, then press Try again.",
        { Fault: EnbUpdateFault.Rights } => NoRights + "\nAllow it, then press Try again.",
        _ => "Another copy of the game may still be open.\nClose it, then press Try again.",
    };

    public void End(TimeSpan limit)
    {
        update.End(limit);
        update.Dispose();
    }

    /// <summary>The argument with which no server is asked for an update, for a start that shall change nothing in the folder of the game; it is in no options and nothing keeps it.</summary>
    internal const string Without = "--no-update";

    /// <summary>Takes it from the arguments; the rest go on to the login.</summary>
    /// <returns>The server is asked.</returns>
    internal static bool Take(ref string[] args, Action<string> log)
    {
        string[] rest = [.. args.Where(static a => !a.Equals(Without, StringComparison.OrdinalIgnoreCase))];
        if (rest.Length == args.Length) return true;
        args = rest;
        log("Updates: no server is asked (" + Without + ").");
        return false;
    }

    /// <summary>The update of the program itself: it asks the server of the launcher. Only <see cref="EnbHostProgram.Run"/> without places of its own takes it, so no test asks a real server. Null: Next has no folder of its own for this installation, and nothing is updated.</summary>
    internal static EnbGameUpdate? Real(EnbInstalledAssetPaths game, string launcher, string? own, Action<string> log)
    {
        if (own is null)
        {
            log("Updates: there is no folder for what Next keeps of them.");
            return null;
        }

        return new EnbGameUpdate(new EnbUpdatePlaces
        {
            Game = game.RootDirectory,
            Launcher = launcher,
            Own = own,
            Server = () => new EnbUpdateServer(EnbUpdateServer.Addresses, EnbUpdateServer.Handler(), static () => TimeSpan.FromSeconds(8), log),
            RetailRuns = () => EnbUpdatePlaces.IsRetailRunning(game.RootDirectory),
        }, log);
    }
}
