namespace EnbNext.Setup;

/// <summary>The steps from an empty PC to a game that can be played, in their order.</summary>
public enum SetupStep
{
    /// <summary>The original game, out of the demo.</summary>
    Game,
    /// <summary>The files of the game as Net-7 has them today.</summary>
    GameFiles,
    /// <summary>EnbNext itself.</summary>
    Next,
    /// <summary>The player's account at Net-7. Nothing waits for it.</summary>
    Account,
}

public enum StepState
{
    /// <summary>It is being looked at.</summary>
    Looking,
    /// <summary>Not there.</summary>
    Missing,
    /// <summary>There, and something of it is missing or wrong: the same button puts it right.</summary>
    Broken,
    /// <summary>There, and a newer one can be had.</summary>
    Old,
    /// <summary>There, as far as the PC alone can say; the server was not asked. It can be played with.</summary>
    Unchecked,
    Ready,
    /// <summary>It waits for a step before it.</summary>
    Waits,
}

/// <summary>What is done at the moment.</summary>
public enum SetupWork { None, Looking, Downloading, Checking, Unpacking, Placing, Asking, Removing }

/// <summary>Why something did not come to its end. The window has the words for each.</summary>
public enum SetupFault
{
    None,
    /// <summary>The player stopped it.</summary>
    Stopped,
    /// <summary>This PC is in no network.</summary>
    Offline,
    /// <summary>The server does not answer, or the line broke off.</summary>
    Line,
    /// <summary>Net-7 has a file that is not as its own list says (<see cref="StepView.WrongFile"/>). Nothing was changed.</summary>
    WrongFile,
    /// <summary>What came is not whole, also at the second time.</summary>
    Damaged,
    /// <summary>The server has another file than the one this installer knows. It was not used.</summary>
    OtherFile,
    Space,
    /// <summary>There is something else in the folder for the game.</summary>
    NotEmpty,
    /// <summary>The demo is not downloaded without <see cref="SetupChoice.Agreed"/>.</summary>
    NotAgreed,
    /// <summary>Windows does not let the player write there.</summary>
    Rights,
    /// <summary>Another program has one of the files open.</summary>
    Held,
    /// <summary>The game or EnbNext runs.</summary>
    Runs,
    /// <summary>Another window of this installer is open, or this one is still at something else.</summary>
    Another,
    /// <summary>Net-7 has files that need a newer EnbNext.</summary>
    TooNew,
    /// <summary>Name or password is not right.</summary>
    Refused,
    /// <summary>A fault of ours; the log has more.</summary>
    Other,
}

/// <summary>One step as it is now.</summary>
/// <param name="Folder">Where it is, or where it will be put.</param>
/// <param name="Version">Of EnbNext, or the number of Net-7's files; null: not known.</param>
/// <param name="Offers">The version that can be had, when it is another one.</param>
/// <param name="Bytes">What there is to download, as far as it is known; 0: nothing, or not known.</param>
/// <param name="Files">The files that are missing or wrong, for <see cref="StepState.Broken"/>.</param>
/// <param name="Fault">Why the last try failed; it goes when the step is tried again.</param>
/// <param name="IsOurs">The game was put there by this installer, which may therefore remove it.</param>
/// <param name="From">There is a game where the player may not write, so that it could not be kept up to date. It stays as it is; the new one takes from it what is right, and the player's options, keys and shortcuts.</param>
/// <param name="FullDrive">With <see cref="SetupFault.Space"/>: the drive that is full ("C:"). It can be another one than that of the game: what is downloaded, and EnbNext, go to the player's own files.</param>
/// <param name="Lacks">How many bytes are missing there, about.</param>
/// <param name="WrongFile">With <see cref="SetupFault.WrongFile"/>: its name.</param>
public sealed record StepView(SetupStep Step, StepState State, string? Folder = null, string? Version = null, string? Offers = null, long Bytes = 0, int Files = 0, SetupFault Fault = SetupFault.None, bool IsOurs = false, string? From = null, string? FullDrive = null, long Lacks = 0, string? WrongFile = null);

/// <summary>How far the work is. <paramref name="Of"/> is 0 when nobody knows how much it is.</summary>
/// <param name="Files">Done so far, of <paramref name="OfFiles"/>; both 0 when it is one file.</param>
/// <param name="CanStop">False while files are put in place: that takes a moment and is not left half done.</param>
/// <param name="Keeps">What has come so far is not lost when it is stopped: the server lets it go on from there. Known with its first answer.</param>
public sealed record SetupProgress(SetupStep Step, SetupWork Work, long Bytes = 0, long Of = 0, int Files = 0, int OfFiles = 0, bool CanStop = true, bool Keeps = false);

/// <summary>All the window shows, at one moment. It never changes; a new one comes.</summary>
/// <param name="Progress">Null: nothing is being done.</param>
/// <param name="CanPlay">EnbNext can be started.</param>
/// <param name="Accounts">The game accounts that EnbNext's login screen knows already.</param>
/// <param name="IsModern">How EnbNext looks or will look at its next start; null: not known, or it is not there.</param>
/// <param name="HasLook">There are settings of EnbNext from before, and its look with them: <see cref="SetupChoice.IsModern"/> changes nothing then.</param>
/// <param name="SkipsAccount">The player has said before that the game account is known.</param>
public sealed record SetupView(IReadOnlyList<StepView> Steps, SetupProgress? Progress, bool CanPlay, IReadOnlyList<GameAccountView> Accounts, bool? IsModern, bool HasLook = false, bool SkipsAccount = false)
{
    public StepView this[SetupStep step] => Steps.First(s => s.Step == step);
}

/// <summary>Whether the game can be put into a folder.</summary>
public enum FolderAnswer
{
    Fine,
    /// <summary>A game is there already: it is taken as it is, and not put there once more.</summary>
    HasGame,
    /// <summary>A game is there, in a place where the player may not write: it could not be brought up to date.</summary>
    HasGameWithoutRights,
    /// <summary>There is something else in it.</summary>
    NotEmpty,
    Rights,
    Space,
    /// <summary>No folder of this PC, or one that Windows keeps for itself.</summary>
    NotAPlace,
}

/// <param name="Needs">The bytes that must be free on the drive of the folder until all is done.</param>
/// <param name="Folder">Where the game would be: a folder of its own, "Earth &amp; Beyond" in the one that was asked about unless that is such a one.</param>
/// <param name="FullDrive">With <see cref="FolderAnswer.Space"/>, as in <see cref="StepView"/>.</param>
public sealed record FolderView(FolderAnswer Answer, long Needs, long Free, string? Folder = null, string? FullDrive = null, long Lacks = 0);

/// <summary>What the player has chosen. What a step does not need is not looked at.</summary>
/// <param name="Agreed">He has read Net-7's download agreement and agrees. Without it the demo is not downloaded.</param>
/// <param name="GameFolder">As for <see cref="ISetup.LookAtFolderAsync"/>. Null: <see cref="ISetup.DefaultGameFolder"/>.</param>
/// <param name="IsModern">EnbNext begins with its modern look; only for one who has no settings of it yet.</param>
public sealed record SetupChoice(bool Agreed = false, string? GameFolder = null, bool IsModern = true, bool DesktopShortcut = true);

/// <param name="Characters">Their names, in the order of their places.</param>
public sealed record GameAccountView(string Name, IReadOnlyList<string> Characters);

/// <param name="Accounts">None, and no fault: the player has no game account yet.</param>
public sealed record AccountView(SetupFault Fault, IReadOnlyList<GameAccountView> Accounts);

/// <summary>What can be removed, and what the player has made himself.</summary>
/// <param name="GameFolder">The game this installer has put there; null: there is none, and another one is never touched.</param>
/// <param name="GameBytes">What it takes.</param>
/// <param name="HasOwnFiles">There are options, keys, shortcuts or screenshots of the player in the game's folder.</param>
/// <param name="Stays">Folders that no choice removes, as far as they are there: EnbNext's texture packs and recordings. After a removal also those of the game and of EnbNext, when something lies in them that this installer does not know.</param>
public sealed record RemovalView(string? NextFolder, string? GameFolder, long GameBytes, bool HasOwnFiles, bool HasSettings, IReadOnlyList<string> Stays);

/// <param name="OwnFiles">With the game also what the player made in its folder; otherwise that stays there.</param>
/// <param name="Settings">EnbNext's settings, layouts and keys, its saved accounts and passwords, and what its chat window remembers. Texture packs and recordings stay.</param>
public sealed record RemovalChoice(bool Game = false, bool OwnFiles = false, bool Settings = false);

/// <summary>What the installer does, for its window. One thing at a time: while one runs, another one answers <see cref="SetupFault.Another"/>. No call throws for what can happen on a PC; the answer says it, and the step has it too. All may be called from the thread of the window and none holds
/// it up.</summary>
public interface ISetup : IAsyncDisposable
{
    SetupView Now { get; }

    /// <summary><see cref="Now"/> is another one. From any thread, at most some times a second.</summary>
    event Action? Changed;

    string DefaultGameFolder { get; }

    /// <summary>The log, for one who asks for help. No names and no passwords are in it.</summary>
    string LogFile { get; }

    /// <summary>Looks at the PC. No server is asked.</summary>
    Task LookAsync();

    Task<FolderView> LookAtFolderAsync(string folder);

    /// <summary>The button of a step: does what is missing, or repairs it. Not for the account.</summary>
    Task<SetupFault> DoAsync(SetupStep step, SetupChoice choice);

    /// <summary>Asks the servers whether there is anything newer, and holds every file of the game against Net-7's list. Changes nothing. When the game was looked at and only the releases of EnbNext do not answer, that is no fault.</summary>
    Task<SetupFault> CheckAsync();

    /// <summary>Stops what runs, where <see cref="SetupProgress.CanStop"/> says so. What was downloaded stays for the next time.</summary>
    void Stop();

    /// <summary>Asks Net-7 for the game accounts of this player, and keeps their names for EnbNext's login screen. Name and password are used for this once and kept nowhere.</summary>
    Task<AccountView> AskAccountsAsync(string name, string password);

    /// <summary>The same once more with the login of before, which is in memory alone and goes with this object. Refused: there is none, or the site does not take it any more.</summary>
    Task<AccountView> AskAccountsAgainAsync();

    /// <summary>The player knows the game account, and is not asked for it at the next start either.</summary>
    void SkipAccount();

    /// <summary>Starts EnbNext and waits for its window, which then gets the front if this installer has it. None: the window stands, or EnbNext runs and takes longer than anybody waits. Other: it did not start, or ended without a window. Stopped: nobody waits any more; EnbNext is left alone.</summary>
    Task<SetupFault> PlayAsync(CancellationToken stop);

    Task<RemovalView> LookAtRemovalAsync();

    Task<SetupFault> RemoveAsync(RemovalChoice choice);
}
