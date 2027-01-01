using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace EnbNext.Setup;

/// <summary>What the open step shows.</summary>
internal enum Page { Looking, Game, Agree, Files, Next, Update, Ask, Found, Refused, Forum, NewGame, Made, Silent, Play, Working, Fault, Remove, Removed, Licences, Address }

/// <summary>The window of the installer: five steps below each other, one of them open. What is done, and how far it is, is known by <see cref="ISetup"/> alone; here are the pages, which of them is shown, and what the player has chosen. <para>A page is built when it is another one than
/// before; while something is done only the amounts change, so the keys and a screen reader stay where they are.</para></summary>
internal sealed partial class SetupWindow : Window
{
    private const double Wide = 920, High = 650, SmallWide = 900, SmallHigh = 456;
    public static readonly Uri Register = new("https://forum.enb-emulator.com/index.php?/register/"), Net7 = new("https://www.net-7.org/"), Release = new("https://github.com/Rmkrs/EnbNext/releases/latest");

    private readonly ISetup _setup;
    private readonly TimeProvider _time;
    private readonly Grid _all = new();
    private readonly TextBox _name = Look.Line(Words.ForumName, false), _password = Look.Line(Words.ForumPassword, true);
    private bool _small, _looked, _posted, _hadGame, _installed, _agrees, _notNow, _skipped, _accountDone, _works, _noneYet, _again, _removes, _keys, _closes, _passed, _wasFine, _linked, _licences, _starts;
    private readonly CancellationTokenSource _gone = new();
    private string? _folder;
    private FolderView? _place;
    private bool _isModern = true, _shortcut = true;
    private Page _account = Page.Ask, _asked = Page.Ask;
    private AccountView? _accounts;
    private SetupProgress? _last;
    private RemovalView? _removal;
    private SetupFault _removeFault, _accountFault;
    private Uri? _unopened;
    private readonly string? _package;
    private bool _removesGame, _keeps = true, _removed;
    private object? _shown;
    private (SetupWork Work, long Bytes, long At)? _begun;
    private Bar? _bar;
    private TextBlock? _amount, _left;

    /// <summary>For tests: who chooses a folder, and who opens a page in the browser.</summary>
    internal Func<Task<string?>> Picks;
    internal Action<Uri> Opens = static page => Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true })?.Dispose();

    /// <param name="package">In a trial: what is installed in place of the release. It is said at the top.</param>
    public SetupWindow(ISetup setup, bool removes = false, TimeProvider? time = null, string? package = null)
    {
        _package = package;
        (_setup, _removes, _time) = (setup, removes, time ?? TimeProvider.System);
        (Title, Width, Height, CanResize, WindowDecorations, FontFamily, WindowStartupLocation, Background) = (Words.Title, Wide, High, false, WindowDecorations.BorderOnly, Look.Font, WindowStartupLocation.CenterScreen, Look.Of(0xFF0B1126));
        using (var sign = typeof(SetupWindow).Assembly.GetManifestResourceStream("Setup.ico")!) Icon = new(sign);
        Picks = PickAsync;
        // The line around what has the keys is there only for somebody who uses them.
        AddHandler(KeyDownEvent, (_, _) => _keys = true, RoutingStrategies.Tunnel, true);
        AddHandler(PointerPressedEvent, (_, _) => _keys = false, RoutingStrategies.Tunnel, true);
        Content = new Panel { Children = { new Sky(), _all } };
        Opened += (_, _) =>
        {
            if (Screens.ScreenFromWindow(this) is { } screen) Fit(new(screen.WorkingArea.Width / screen.Scaling, screen.WorkingArea.Height / screen.Scaling));
            Run(BeginAsync);
        };
        ScalingChanged += (_, _) => { if (Screens.ScreenFromWindow(this) is { } screen) Fit(new(screen.WorkingArea.Width / screen.Scaling, screen.WorkingArea.Height / screen.Scaling)); };
        _setup.Changed += Post;
        Closing += (_, e) =>
        {
            // What is being put in place takes a moment and is not left half done; then the window goes by itself.
            if (_setup.Now.Progress is not { CanStop: false }) return;
            (_closes, e.Cancel) = (true, true);
            Hide();
        };
        Closed += (_, _) =>
        {
            _gone.Cancel();
            _setup.Changed -= Post;
            _password.Text = "";
            _setup.Stop();
        };
        Show(true);
    }

    /// <summary>So much room the screen has: on a small one the steps stand in a row at the top.</summary>
    internal void Fit(Size room)
    {
        bool small = _removes || room.Width < Wide || room.Height < High;
        if (small == _small) return;
        _small = small;
        (Width, Height) = small ? (SmallWide, SmallHigh) : (Wide, High);
        Show(true);
    }

    // ---- what happens

    private async Task BeginAsync()
    {
        _own = false;
        await _setup.LookAsync();
        if (_removes) _removal = await _setup.LookAtRemovalAsync();
        var view = _setup.Now;
        _hadGame = view[SetupStep.Game].State is StepState.Ready or StepState.Unchecked or StepState.Broken or StepState.Old;
        (_accountDone, _skipped) = (view.Accounts.Count > 0, _skipped || view.SkipsAccount);
        _folder = view[SetupStep.Game].Folder ?? _setup.DefaultGameFolder;
        _place = await _setup.LookAtFolderAsync(_folder);
        _folder = _place.Folder ?? _folder;
        _looked = true;
        Show();
    }

    private async void Run(Func<Task> work)
    {
        try { await work(); }
        catch (Exception fault) when (fault is not OutOfMemoryException)
        {
            Trace.TraceError(fault.ToString());
            _own = true;
        }

        Show();
    }

    // A fault of the window itself.
    private bool _own;

    // From any thread, and several times before the window comes to it.
    private void Post()
    {
        if (Interlocked.Exchange(ref _posted, true)) return;
        Dispatcher.UIThread.Post(() =>
        {
            _posted = false;
            Show();
        });
    }

    private bool HasNext => _setup.Now[SetupStep.Next].State is StepState.Ready or StepState.Unchecked or StepState.Old;
    // An update leaves the desktop as the player has it.
    private SetupChoice Choice => new(_agrees, _folder, _isModern, _shortcut && !HasNext);

    private void Do(SetupStep step) => Run(async () =>
    {
        _own = false;
        if (step == SetupStep.GameFiles) _passed = false;
        var choice = Choice;
        var fault = await _setup.DoAsync(step, choice);
        _again = false;
        if (fault == SetupFault.None) (_installed, _linked) = (true, _linked || step == SetupStep.Next && choice.DesktopShortcut);
        else if (fault == SetupFault.Stopped) _agrees = false;
        if (fault == SetupFault.Space) _place = await _setup.LookAtFolderAsync(_folder!);
    });

    private void CheckAll() => Run(async () =>
    {
        (_own, _passed) = (false, false);
        await _setup.CheckAsync();
        _again = false;
    });

    private void ChangePlace() => Run(async () =>
    {
        if (await Picks() is not { } folder) return;
        _place = await _setup.LookAtFolderAsync(folder);
        _folder = _place.Folder ?? folder;
        (_again, _agrees) = (true, false); // what went wrong in the other place is no matter any more
    });

    private void LookAtPlace() => Run(async () =>
    {
        _place = await _setup.LookAtFolderAsync(_folder!);
        _folder = _place.Folder ?? _folder;
    });

    // Leaves a fault behind. What could be played with before can be played with now: a check that did not come to its end changes nothing.
    private void PassBy(SetupStep step)
    {
        (_own, _again, _agrees) = (false, true, false);
        if (step == SetupStep.GameFiles && IsThere(_setup.Now[step].State)) _passed = true;
        Show();
    }

    private void Pass(bool passes)
    {
        _passed = passes;
        Show();
    }

    private async Task<string?> PickAsync() => await StorageProvider.OpenFolderPickerAsync(new() { AllowMultiple = false }) is [var folder] ? folder.TryGetLocalPath() : null;

    // From the page where a game account is made the login of before is enough.
    private void Ask(Page from, bool again = false) => Run(async () =>
    {
        string name = _name.Text?.Trim() ?? "", password = _password.Text ?? "";
        if (!again && (name.Length == 0 || password.Length == 0))
        {
            (_account, _noneYet) = (from == Page.NewGame ? Page.Refused : from, false);
            Show();
            (name.Length == 0 ? _name : _password).Focus();
            return;
        }

        _asked = from;
        var view = again ? await _setup.AskAccountsAgainAsync() : await _setup.AskAccountsAsync(name, password);
        if (view.Fault is SetupFault.None or SetupFault.Refused) _password.Text = "";
        switch (view.Fault)
        {
            case SetupFault.None when view.Accounts.Count > 0:
                (_accounts, _account) = (view, from == Page.NewGame ? Page.Made : Page.Found);
                if (from == Page.NewGame) _installed = true;
                break;
            case SetupFault.None:
                (_account, _works, _noneYet) = (Page.NewGame, from != Page.NewGame, from == Page.NewGame);
                break;
            case SetupFault.Refused:
                _account = Page.Refused;
                break;
            case SetupFault.Stopped: break;
            default:
                (_account, _accountFault) = (Page.Silent, view.Fault);
                break;
        }
    });

    private void Go(Page account)
    {
        (_account, _works, _noneYet) = (account, false, false);
        Show();
    }

    private void Skip()
    {
        (_skipped, _password.Text) = (true, "");
        Show();
    }

    // Only this is kept for the next start. Who puts it off is asked again then.
    private void Know()
    {
        _setup.SkipAccount();
        Skip();
    }

    private void Open(Uri page)
    {
        try { Opens(page); }
        catch (Exception fault) when (fault is not OutOfMemoryException)
        {
            // There is no browser, or Windows does not know which one.
            Trace.TraceError(fault.ToString());
            _unopened = page;
            Show();
        }
    }

    // The window stays until that of EnbNext stands, which can take a while the first time. Who closes it before leaves EnbNext alone.
    private void Play() => Run(async () =>
    {
        (_own, _starts) = (false, true);
        Show();
        SetupFault fault;
        try { fault = await _setup.PlayAsync(_gone.Token); }
        finally { _starts = false; }
        if (fault == SetupFault.None) Close();
        else (_own, _begins) = (true, true); // the button had the keys, and was off meanwhile
    });

    private void Remove() => Run(async () =>
    {
        _removeFault = await _setup.RemoveAsync(new(_removesGame, !_keeps, !_keeps));
        if (_removeFault != SetupFault.None) return;
        _removal = await _setup.LookAtRemovalAsync();
        _removed = true;
    });

    // ---- which page

    private static bool IsThere(StepState state) => state is StepState.Ready or StepState.Unchecked;

    /// <summary>The first step that is not done.</summary>
    internal int OpenStep(SetupView view)
    {
        if (view.Progress is { } now) return (int)now.Step;
        if (!IsThere(view[SetupStep.Game].State) && view[SetupStep.Game].State != StepState.Old) return 0;
        if (!_passed && (!IsThere(view[SetupStep.GameFiles].State) || view[SetupStep.GameFiles].Fault is not (SetupFault.None or SetupFault.Stopped))) return 1;
        if (view[SetupStep.Next].State is var next && !IsThere(next) && !(next == StepState.Old && _notNow)) return 2;
        return _accountDone || _skipped ? 4 : 3;
    }

    internal Page PageOf(SetupView view)
    {
        if (_licences) return Page.Licences;
        if (_unopened is not null && view.Progress is null) return Page.Address;
        if (_own && view.Progress is null && !(_removes && _removal is not null)) return Page.Fault;
        if (_removes) return _removed ? Page.Removed : view.Progress is not null ? Page.Working : _removal is null ? Page.Looking : Page.Remove;
        if (!_looked || view.Progress is { Work: SetupWork.Looking }) return Page.Looking;
        int open = OpenStep(view);
        if (view.Progress is { } now) return now.Step == SetupStep.Account ? Page.Ask : Page.Working;
        if (open < 3 && !_again && view[(SetupStep)open].Fault is not (SetupFault.None or SetupFault.Stopped)) return Page.Fault;
        return open switch { 0 => _agrees ? Page.Agree : Page.Game, 1 => Page.Files, 2 => view[SetupStep.Next].State == StepState.Old ? Page.Update : Page.Next, 3 => _account, _ => Page.Play };
    }

    internal bool IsSmall => _small;
    /// <summary>The page that is shown.</summary>
    internal Page Now { get; private set; }

    // ---- the window around it

    private void Show(bool anew = false)
    {
        if (_gone.IsCancellationRequested) return;
        var view = _setup.Now;
        if (_closes)
        {
            if (view.Progress is not { CanStop: false }) Close();
            return;
        }

        if (view.Progress is not null) (_last, _again) = (view.Progress, false);
        else _wasFine |= _looked && IsThere(view[SetupStep.GameFiles].State) && HasNext;
        var page = PageOf(view);
        int open = OpenStep(view);
        // All that decides what is built. The amounts are not in it.
        object key = (page, open, _small, _starts, _folder, _place, (_account, _accountFault, _works, _noneYet, _accounts), (_removal, _removeFault, _own, _passed, _wasFine, _notNow, _unopened), view.Progress?.Work, view.Progress?.CanStop, view.Progress?.Keeps, string.Join('|', view.Steps));
        if (anew || !key.Equals(_shown))
        {
            bool hadKeys = IsKeyboardFocusWithin;
            (_shown, Now) = (key, page);
            (_bar, _amount, _left) = (null, null, null);
            Leave(_name);
            Leave(_password);
            var body = Body(page, view);
            _all.Children.Clear();
            _all.Children.Add(page == Page.Licences ? Framed(Words.Licences, Words.LicencesMore, body) : _removes ? Framed(Words.Remove, _removed ? Words.Removed : Words.RemoveIntro, body) : Frame(view, open, page, body));
            if (hadKeys || _begins) Dispatcher.UIThread.Post(FocusFirst, DispatcherPriority.Loaded);
            _begins = false;
        }

        Amounts(view);
    }

    private bool _begins = true;

    private static void Leave(Control box)
    {
        if (box.Parent is Panel panel) panel.Children.Remove(box);
    }

    // The keys go to what is done next: the first box that is empty, or the button of the page.
    private void FocusFirst()
    {
        if (_name.IsEffectivelyVisible && _name.Parent is not null && _name.IsEffectivelyEnabled) ((_name.Text ?? "").Length == 0 ? _name : _password).Focus();
        else _first?.Focus(_keys ? NavigationMethod.Tab : NavigationMethod.Unspecified);
    }

    private Control? _first;

    private DockPanel TitleBar()
    {
        var words = _package is null ? Look.Say(Words.Title, 14, Look.State) : Look.Raw(Words.Trial(_package), 14, Look.Gold);
        (words.Margin, words.TextWrapping, words.TextTrimming) = (new(16, 0, 0, 0), TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
        var right = Look.Row(2);
        if (_small && !_licences)
        {
            var link = LicencesLink();
            link.Margin = new(0, 0, 14, 0);
            right.Children.Add(link);
        }

        right.Children.AddRange([Look.OfBar("–", Words.Minimize, () => WindowState = WindowState.Minimized), Look.OfBar("✕", Words.Close, Close)]);
        var bar = Look.Ends(words, right);
        (bar.Height, bar.Background, bar.Margin) = (36, Brushes.Transparent, new(0, 0, 6, 0));
        bar.PointerPressed += (_, e) => { if (e.GetCurrentPoint(bar).Properties.IsLeftButtonPressed) BeginMoveDrag(e); };
        return bar;
    }

    private Button LicencesLink() => Look.Link(Words.Licences, () => { _licences = true; Show(); }, 13.5);

    private static StackPanel Headline(string title, string more)
    {
        var head = Look.Say(title, 24, Look.Gold, FontWeight.SemiBold);
        AutomationProperties.SetHeadingLevel(head, 1);
        var all = Look.Column(0, head, Look.Say(more, 16, Look.Words));
        all.Margin = new(24, 2, 24, 12);
        return all;
    }

    private DockPanel Frame(SetupView view, int open, Page page, Control body)
    {
        var all = new DockPanel();
        void Put(Control part, Dock at)
        {
            DockPanel.SetDock(part, at);
            all.Children.Add(part);
        }

        Put(TitleBar(), Dock.Top);
        if (!_small)
        {
            var (title, more) = page == Page.Looking ? (Words.Welcome, Words.Looking) : open == 1 && view[SetupStep.GameFiles].State == StepState.Broken ? (Words.Repairs, Words.RepairsMore) : page == Page.Update ? (Words.Back_, Words.UpdateMore) : open < 4 && !(open == 1 && _wasFine) ? (Words.Welcome, Words.WelcomeMore) : _installed ? (Words.AllDone, Words.AllDoneMore) : (Words.Back_, Words.BackMore);
            Put(Headline(title, more), Dock.Top);
            var fans = Look.Say(Words.Fans, 13.5, Look.Of(0xFF8E9CC4));
            var last = Look.Ends(fans, LicencesLink());
            (last.Margin, last.Height) = (new(24, 5, 24, 6), 19);
            Put(last, Dock.Bottom);
        }

        if (page == Page.Looking) return all;
        if (_small)
        {
            var strip = new Grid { ColumnDefinitions = new("*,*,*,*,*"), Margin = new(17, 2, 17, 8) };
            for (int i = 0; i < 5; i++)
            {
                var (sign, state, _) = StateOf(view, i, open, page);
                var name = Look.Say(Words.Steps[i], 14, i == open ? Brushes.White : Look.Quiet);
                name.TextWrapping = TextWrapping.NoWrap;
                AutomationProperties.SetName(name, Words.Step(i + 1, Words.Steps[i], state));
                var number = Look.Say((i + 1).ToString(), 14, i == open ? Brushes.White : Look.Quiet, FontWeight.Bold);
                AutomationProperties.SetAccessibilityView(number, AccessibilityView.Raw);
                var tile = new Border { Height = 32, CornerRadius = new(6), Margin = new(3, 0), Padding = new(9, 0), BorderThickness = new(1), BorderBrush = i == open ? Look.Gold : Look.Of(0xFF2C3966), Background = Look.Of(0xFF141D3E), Child = Look.Row(7, sign == Sign.None ? number : new Mark(sign, 18), name) };
                Grid.SetColumn(tile, i);
                strip.Children.Add(tile);
            }

            Put(strip, Dock.Top);
            var only = Step(view, open, open, page, body);
            only.Margin = new(20, 0, 20, 12);
            all.Children.Add(only);
            return all;
        }

        var steps = new Grid { Margin = new(20, 0) };
        for (int i = 0; i < 5; i++)
        {
            steps.RowDefinitions.Add(new(i == open ? GridLength.Star : GridLength.Auto));
            var step = Step(view, i, open, page, i == open ? body : null);
            step.Margin = new(0, 0, 0, i < 4 ? 6 : 0);
            Grid.SetRow(step, i);
            steps.Children.Add(step);
        }

        all.Children.Add(steps);
        return all;
    }

    private Border Step(SetupView view, int index, int open, Page page, Control? body)
    {
        bool isOpen = index == open;
        var number = new TextBlock { Text = (index + 1).ToString(), FontSize = 14, FontWeight = FontWeight.SemiBold, FontFamily = Look.Font, Foreground = isOpen ? Look.Dark : Look.Of(0xFFC3CFF2), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetAccessibilityView(number, AccessibilityView.Raw);
        var circle = new Border { Width = 26, Height = 26, CornerRadius = new(13), BorderThickness = new(1.5), BorderBrush = isOpen ? Look.Gold : Look.Of(0xFF6C7FB8), Background = isOpen ? Look.Gold : null, Margin = new(0, 0, 13, 0), Child = number };
        var (sign, state, link) = StateOf(view, index, open, page);
        // One line for a screen reader: the number, the name and the state of the step.
        var name = Look.Say(Words.Steps[index], 17, isOpen ? Brushes.White : Look.Of(0xFFDBE4FF), FontWeight.SemiBold);
        AutomationProperties.SetName(name, Words.Step(index + 1, Words.Steps[index], state));
        AutomationProperties.SetHeadingLevel(name, 2);
        var words = Look.Raw(link is null || state.Length == 0 ? state : state + " ·", 15, Look.State);
        AutomationProperties.SetAccessibilityView(words, AccessibilityView.Raw);
        var right = Look.Row(9, words);
        if (link is not null) right.Children.Add(link);
        right.Children.Add(new Mark(sign));
        var line = Look.Ends(Look.Row(0, circle, name), right);
        (line.Height, line.Margin) = (42, new(16, 0));
        DockPanel.SetDock(line, Dock.Top);
        var inside = new DockPanel { Children = { line } };
        if (body is not null)
        {
            body.Margin = new(55, 2, 20, 16);
            inside.Children.Add(body);
        }

        return new Border { Child = inside, CornerRadius = new(7), BorderThickness = new(1), BorderBrush = Look.Of(isOpen ? 0xFF5770BB : 0xFF2C3966), Background = isOpen ? s_open : s_closed, BoxShadow = isOpen ? BoxShadows.Parse("0 4 22 0 #77000000") : default };
    }

    private static readonly IBrush s_open = Look.Down(0xF51C2A55, 0xF5121B3C), s_closed = Look.Down(0x99182245, 0x99101836);

    // A page may have a button with the same words, so this one says what it checks.
    private Button FilesAgain()
    {
        var link = Look.Link(Words.CheckAgain, CheckAll, 15);
        AutomationProperties.SetName(link, Words.CheckAgain + ". " + Words.Steps[1]);
        return link;
    }

    // What stands at the right of a step.
    private (Sign Sign, string State, Button? Link) StateOf(SetupView view, int index, int open, Page page)
    {
        if (index == 4) return (Sign.None, "", null);
        var step = view[(SetupStep)index];
        bool busy = view.Progress is not null || _starts;
        if (view.Progress is { } now && (int)now.Step == index) return (Sign.None, index == 3 ? Words.Checking : now.Work == SetupWork.Downloading ? Words.Downloading : Words.Busy, null);
        if (index == 3)
            return page switch
            {
                _ when _accountDone || index == open && page is Page.Found or Page.Made => (Sign.Done, view.Accounts.Count > 0 ? Words.AccountsFound(view.Accounts.Count) : Words.Ready, null),
                _ when _skipped => (Sign.Skipped, Words.Skipped, busy ? null : Look.Link(Words.CheckNow, () => { _skipped = false; Go(Page.Ask); }, 15)),
                Page.Refused => (Sign.Wrong, Words.NotAccepted, null),
                Page.Silent => (Sign.Wrong, _accountFault is SetupFault.Line or SetupFault.Offline ? Words.NoAnswer : Words.Stopped, null),
                Page.Forum => (Sign.None, Words.PartOne, Look.Link(Words.Back, () => Go(Page.Ask), 15)),
                Page.NewGame => (Sign.None, Words.PartTwo, Look.Link(Words.Back, () => Go(Page.Ask), 15)),
                _ => (Sign.Missing, Words.NotDone, null),
            };
        if (step.Fault is not (SetupFault.None or SetupFault.Stopped) && !_again && !(index == 1 && _passed) && !(index == 2 && _notNow)) return (Sign.Wrong, Words.Stopped, null);
        return step.State switch
        {
            StepState.Broken => (Sign.Wrong, Words.NeedsRepair, _passed && !busy ? Look.Link(Words.Repair, () => Pass(false), 15) : null),
            StepState.Old when index == 2 && _notNow && !busy => (Sign.Newer, "", Look.Link(Words.UpdateThere, () => { _notNow = false; Show(); }, 15)),
            StepState.Old when index == 2 => (Sign.Newer, Words.UpdateThere, null),
            StepState.Ready or StepState.Unchecked or StepState.Old when index == 0 => (Sign.Done, _hadGame && open == 4 && step.Folder is { } folder ? Words.FoundIn(folder) : Words.Ready, null),
            StepState.Ready or StepState.Unchecked when index == 1 => (Sign.Done, step.State == StepState.Ready ? Words.UpToDate : Words.Ready, busy ? null : FilesAgain()),
            StepState.Ready or StepState.Unchecked => (Sign.Done, open == 4 && IsModern == true ? Words.ReadyModern : Words.Ready, null),
            _ => (Sign.Missing, Words.NotHere, null),
        };
    }

    // ---- how far it is

    private Remaining _remains = new();

    private void Amounts(SetupView view)
    {
        if (view.Progress is not { } now)
        {
            _begun = null;
            return;
        }

        long at = _time.GetTimestamp();
        bool isNew = _begun?.Work != now.Work;
        if (isNew) _begun = (now.Work, now.Bytes, at);
        var begun = _begun!.Value;
        if (_bar is null) return;
        _bar.IsIndeterminate = now.Of <= 0;
        _bar.Value = now.Of > 0 ? 100.0 * now.Bytes / now.Of : 0;
        if (now.Work != SetupWork.Downloading || now.Of <= 0) return;
        Write(_amount!, Words.Of(now.Bytes, now.Of));
        if (isNew) _remains = new();
        Write(_left!, _remains.After(_time.GetElapsedTime(begun.At, at).TotalSeconds, now) is { } left ? Words.Left(left) : "");
    }

    private static void Write(TextBlock to, string text)
    {
        if (to.Text != text) to.Text = text;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e is { Key: Key.Enter, Handled: false } && e.Source is TextBox && _enter is { } enter)
        {
            e.Handled = true;
            enter();
        }
    }

    private Action? _enter;
}

/// <summary>How far something is. It is a real progress bar for a screen reader.</summary>
internal sealed class Bar : ProgressBar
{
    private static readonly IBrush s_full = Look.Down(0xFF8AB4FF, 0xFF4F7FE0), s_empty = Look.Of(0xFF060A1A);
    private static readonly IPen s_edge = new Pen(Look.BoxEdge, 1).ToImmutable();
    protected override Type StyleKeyOverride => typeof(Bar);

    public Bar()
    {
        (Height, Minimum, Maximum) = (16, 0, 100);
        AffectsRender<Bar>(ValueProperty, IsIndeterminateProperty);
    }

    public override void Render(DrawingContext to)
    {
        var all = new Rect(Bounds.Size).Deflate(.5);
        to.DrawRectangle(s_empty, s_edge, new RoundedRect(all, 8));
        // Nobody knows how much it is: an even, pale bar.
        if (IsIndeterminate) using (to.PushOpacity(.35)) to.DrawRectangle(s_full, null, new RoundedRect(all.Deflate(1), 7));
        else if (Value > 0) to.DrawRectangle(s_full, null, new RoundedRect(new(1.5, 1.5, Math.Max(13, (all.Width - 2) * Value / 100), all.Height - 2), 7));
    }
}
