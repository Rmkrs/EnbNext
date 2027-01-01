namespace EnbNext.Setup;

/// <summary>What the PC of the stand-in is like.</summary>
public enum StandInStory { NothingThere, AllThere, GameOfAnotherInstaller, BrokenFiles, NewerNext, NoAnswer, NoSpace, OtherDemo, WrongPassword, NoGameAccount, GameAccountLater, Offline }

/// <summary>An installer that only acts as if: for the window, its pictures and its tests. It touches nothing and asks nobody.</summary>
/// <param name="pace">How long a step takes.</param>
public sealed class SetupStandIn(StandInStory story, TimeSpan pace) : ISetup
{
    private const long Demo = 1_130_270_149, Files = 682_000_000, Next = 250_000_000;
    private readonly Lock _gate = new();
    private readonly Dictionary<SetupStep, StepView> _steps = Begin(story);
    private SetupProgress? _progress;
    private CancellationTokenSource? _stop;
    private bool _failed, _signedIn, _skips;
    private int _asked;
    private GameAccountView[] _accounts = story == StandInStory.AllThere ? s_accounts : [];
    private bool? _isModern = story is StandInStory.AllThere or StandInStory.BrokenFiles or StandInStory.NewerNext ? true : null;
    private static readonly GameAccountView[] s_accounts = [new("StarTrader7", ["Mira Sol", "Old Bolt", "Tessaly"]), new("explorer1", ["Far Away"])];

    public event Action? Changed;
    /// <summary>Where the game goes by itself, as on a real PC.</summary>
    public static string GameFolder { get; } = Path.Combine(Path.GetPathRoot(Environment.SystemDirectory) is { Length: > 0 } root ? root : "/", "Games", "Earth & Beyond");
    public string DefaultGameFolder => GameFolder;
    public string LogFile => @"C:\made_up\setup.log";

    public SetupView Now
    {
        get { lock (_gate) return new([.. _steps.Values.OrderBy(static s => s.Step)], _progress, _steps[SetupStep.Next].State is StepState.Ready or StepState.Old or StepState.Unchecked && _steps[SetupStep.GameFiles].State is StepState.Ready or StepState.Unchecked, _accounts, _isModern, SkipsAccount: _skips); }
    }

    private static Dictionary<SetupStep, StepView> Begin(StandInStory story)
    {
        bool has = story is not (StandInStory.NothingThere or StandInStory.GameOfAnotherInstaller or StandInStory.NoAnswer or StandInStory.NoSpace or StandInStory.OtherDemo or StandInStory.Offline);
        string game = GameFolder;
        return new()
        {
            [SetupStep.Game] = new(SetupStep.Game, has ? StepState.Ready : StepState.Missing, game, Bytes: has || story == StandInStory.GameOfAnotherInstaller ? 0 : Demo, IsOurs: has, From: story == StandInStory.GameOfAnotherInstaller ? @"C:\Program Files (x86)\EA GAMES\Earth & Beyond" : null),
            [SetupStep.GameFiles] = new(SetupStep.GameFiles, !has ? StepState.Waits : story == StandInStory.BrokenFiles ? StepState.Broken : StepState.Unchecked, game, has ? "320" : null, Bytes: story == StandInStory.BrokenFiles ? 48_000_000 : has ? 0 : Files, Files: story == StandInStory.BrokenFiles ? 3 : 0),
            [SetupStep.Next] = new(SetupStep.Next, !has ? StepState.Missing : story == StandInStory.NewerNext ? StepState.Old : StepState.Ready, @"C:\made_up\EnbNext", has ? "0.2.0" : null, story == StandInStory.NewerNext ? "0.3.0" : null, has ? 0 : Next),
            [SetupStep.Account] = new(SetupStep.Account, story == StandInStory.AllThere ? StepState.Ready : StepState.Missing),
        };
    }

    public Task LookAsync() => Task.CompletedTask;

    public Task<FolderView> LookAtFolderAsync(string folder) => Task.FromResult(new FolderView(
        folder.Contains("Program Files", StringComparison.OrdinalIgnoreCase) ? FolderAnswer.Rights : folder.Length < 4 ? FolderAnswer.NotAPlace : story == StandInStory.NoSpace ? FolderAnswer.Space : FolderAnswer.Fine, 3_758_096_384, story == StandInStory.NoSpace ? 1_000_000_000 : 400_000_000_000));

    public async Task<SetupFault> DoAsync(SetupStep step, SetupChoice choice)
    {
        (SetupWork Work, long Bytes, int Files)[] works = step switch
        {
            SetupStep.Game => [(SetupWork.Downloading, Demo, 0), (SetupWork.Checking, Demo, 0), (SetupWork.Unpacking, 1_445_000_000, 1163)],
            SetupStep.GameFiles => [(SetupWork.Checking, 1_697_000_000, 1513), (SetupWork.Downloading, Files, 551), (SetupWork.Placing, 0, 0)],
            _ => [(SetupWork.Downloading, Next, 0), (SetupWork.Unpacking, 592_000_000, 474), (SetupWork.Placing, 0, 0)],
        };
        // The first try of a story that fails; the second one goes well, so that the window is seen with both.
        var fault = _failed ? SetupFault.None : (story, step) switch
        {
            (StandInStory.NoAnswer, _) => SetupFault.Line,
            (StandInStory.Offline, _) => SetupFault.Offline,
            (StandInStory.NoSpace, SetupStep.Game) => SetupFault.Space,
            (StandInStory.OtherDemo, SetupStep.Game) => SetupFault.OtherFile,
            _ => SetupFault.None,
        };
        fault = await Act(step, works, fault);
        if (fault == SetupFault.Runs) return fault;
        lock (_gate)
        {
            _steps[step] = _steps[step] with { State = fault == SetupFault.None ? StepState.Ready : _steps[step].State, Fault = fault, Bytes = fault == SetupFault.None ? 0 : _steps[step].Bytes, Files = fault == SetupFault.None ? 0 : _steps[step].Files, Version = fault != SetupFault.None ? _steps[step].Version : step == SetupStep.Next ? _steps[step].Offers ?? "0.2.0" : step == SetupStep.GameFiles ? "320" : null, IsOurs = step == SetupStep.Game && fault == SetupFault.None };
            if (step == SetupStep.Game && fault == SetupFault.None) _steps[SetupStep.GameFiles] = _steps[SetupStep.GameFiles] with { State = StepState.Missing };
            if (step == SetupStep.Next && fault == SetupFault.None) _isModern ??= choice.IsModern;
            _failed = fault != SetupFault.None;
        }

        Changed?.Invoke();
        return fault;
    }

    public async Task<SetupFault> CheckAsync()
    {
        var fault = await Act(SetupStep.GameFiles, [(SetupWork.Checking, 1_697_000_000, 1513)], story == StandInStory.NoAnswer ? SetupFault.Line : SetupFault.None);
        lock (_gate) if (fault == SetupFault.None && story != StandInStory.BrokenFiles) _steps[SetupStep.GameFiles] = _steps[SetupStep.GameFiles] with { State = StepState.Ready };
        Changed?.Invoke();
        return fault;
    }

    private async Task<SetupFault> Act(SetupStep step, (SetupWork Work, long Bytes, int Files)[] works, SetupFault fault)
    {
        CancellationTokenSource stop;
        lock (_gate)
        {
            if (_stop is not null) return SetupFault.Runs;
            _stop = stop = new();
            _steps[step] = _steps[step] with { Fault = SetupFault.None };
        }

        try
        {
            const int parts = 40;
            foreach (var (work, bytes, files) in works)
            {
                bool canStop = work != SetupWork.Placing;
                for (int i = 0; i <= parts; i++)
                {
                    lock (_gate) _progress = new(step, work, bytes / parts * i, bytes, files * i / parts, files, canStop, work == SetupWork.Downloading && step == SetupStep.Game);
                    Changed?.Invoke();
                    if (fault != SetupFault.None && i == parts / 2) return fault;
                    await Task.Delay(pace / works.Length / parts, canStop ? stop.Token : default).ConfigureAwait(false);
                }
            }

            return SetupFault.None;
        }
        catch (OperationCanceledException) { return SetupFault.Stopped; }
        finally
        {
            lock (_gate) (_progress, _stop) = (null, null);
            stop.Dispose();
        }
    }

    public void Stop()
    {
        lock (_gate) if (_progress is { CanStop: true }) _ = _stop?.CancelAsync();
    }

    public Task<AccountView> AskAccountsAsync(string name, string password) => AskAsync(false);

    public Task<AccountView> AskAccountsAgainAsync() => AskAsync(true);

    private async Task<AccountView> AskAsync(bool again)
    {
        if (again && !_signedIn) return new(SetupFault.Refused, []);
        bool first = _asked++ == 0;
        var fault = await Act(SetupStep.Account, [(SetupWork.Asking, 0, 0)], story switch { StandInStory.NoAnswer when first => SetupFault.Line, StandInStory.Offline when first => SetupFault.Offline, StandInStory.WrongPassword when first => SetupFault.Refused, _ => SetupFault.None });
        if (fault == SetupFault.None) _signedIn = true;
        var view = new AccountView(fault, fault != SetupFault.None || story == StandInStory.NoGameAccount || story == StandInStory.GameAccountLater && first ? [] : s_accounts);
        if (view.Accounts.Count > 0) lock (_gate) _accounts = s_accounts;
        lock (_gate) _steps[SetupStep.Account] = _steps[SetupStep.Account] with { State = view.Accounts.Count > 0 ? StepState.Ready : StepState.Missing, Fault = fault };
        Changed?.Invoke();
        return view;
    }

    public void SkipAccount() => _skips = true;

    public async Task<SetupFault> PlayAsync(CancellationToken stop)
    {
        if (!Now.CanPlay) return SetupFault.Other;
        try { await Task.Delay(pace, stop).ConfigureAwait(false); }
        catch (OperationCanceledException) { return SetupFault.Stopped; }
        return SetupFault.None;
    }

    public Task<RemovalView> LookAtRemovalAsync()
    {
        var (game, next) = (Now[SetupStep.Game], Now[SetupStep.Next]);
        return Task.FromResult(new RemovalView(next.State == StepState.Missing ? null : next.Folder, game.IsOurs ? game.Folder : null, game.IsOurs ? 1_720_000_000 : 0, game.IsOurs, true, []));
    }

    public async Task<SetupFault> RemoveAsync(RemovalChoice choice)
    {
        var fault = await Act(SetupStep.Next, [(SetupWork.Removing, 0, 0)], SetupFault.None);
        if (fault != SetupFault.None) return fault;
        lock (_gate)
        {
            _steps[SetupStep.Next] = _steps[SetupStep.Next] with { State = StepState.Missing, Version = null, Bytes = Next };
            _isModern = null;
            if (choice.Game && _steps[SetupStep.Game].IsOurs)
            {
                _steps[SetupStep.Game] = _steps[SetupStep.Game] with { State = StepState.Missing, IsOurs = false, Bytes = Demo };
                _steps[SetupStep.GameFiles] = _steps[SetupStep.GameFiles] with { State = StepState.Waits, Version = null, Bytes = Files };
            }
        }

        Changed?.Invoke();
        return SetupFault.None;
    }

    public ValueTask DisposeAsync()
    {
        lock (_gate) _stop?.Cancel();
        return default;
    }
}
