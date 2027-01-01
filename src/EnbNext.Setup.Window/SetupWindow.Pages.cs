using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace EnbNext.Setup;

// What each page has in it.
internal sealed partial class SetupWindow
{
    // The look EnbNext has; null: not known.
    private bool? IsModern => _setup.Now.IsModern ?? (_installed && !_setup.Now.HasLook ? _isModern : null);

    private Button First(string text, Action pressed, double size = 16)
    {
        var button = Look.First(text, pressed, size);
        _first = button;
        return button;
    }

    private static DockPanel Body(Control? low, params Control[] all)
    {
        var body = new DockPanel { LastChildFill = true };
        if (low is not null)
        {
            DockPanel.SetDock(low, Dock.Bottom);
            body.Children.Add(low);
        }

        var top = Look.Column(9, all);
        top.VerticalAlignment = VerticalAlignment.Top;
        body.Children.Add(top);
        return body;
    }

    private static Control Spread(Control left, Control right)
    {
        right.Margin = new(12, 0, 0, 0);
        return Look.Ends(left, right);
    }

    private Control Body(Page page, SetupView view)
    {
        (_first, _enter) = (null, null);
        return page switch
        {
            Page.Looking => new Panel(),
            Page.Game => GamePage(view[SetupStep.Game]),
            Page.Agree => AgreePage(),
            Page.Files => FilesPage(view[SetupStep.GameFiles]),
            Page.Next => NextPage(),
            Page.Update => UpdatePage(view[SetupStep.Next]),
            Page.Ask => AskPage(view.Progress is not null),
            Page.Found => FoundPage(),
            Page.Refused => RefusedPage(),
            Page.Forum => ForumPage(),
            Page.NewGame => NewGamePage(),
            Page.Made => MadePage(),
            Page.Silent => SilentPage(),
            Page.Play => PlayPage(),
            Page.Working => WorkingPage(view.Progress!),
            Page.Fault => FaultPage(view),
            Page.Remove => RemovePage(),
            Page.Licences => LicencesPage(),
            Page.Address => AddressPage(_unopened!),
            _ => Body(Look.Row(12, First(Words.Close, Close)), [Look.Say(Words.RemovedMore), .. _removal!.Stays is { Count: > 0 } stays ? [Look.Say(Words.RemovedStays), Look.Boxed(Look.Column(2, [.. stays.Select(static f => Look.Raw(f, 15, Look.Plain))]))] : Array.Empty<Control>()]),
        };
    }

    // ---- the game

    private DockPanel GamePage(StepView step)
    {
        var place = _place?.Answer ?? FolderAnswer.Fine;
        var (full, lacks) = FullOf(_place?.FullDrive, _place?.Lacks ?? 0);
        var folder = Look.Row(0, Look.Say(Words.GoesHere, 16, Look.Words), Look.Raw(_folder ?? "", 16, Look.Plain));
        Control below = place switch
        {
            FolderAnswer.Fine => Look.Small(Words.Space(_place?.Needs ?? 0, _place?.Free ?? 0)),
            FolderAnswer.Space => full == Drive ? Look.Fault(Words.Full, Words.FullMore(full, lacks)) : Look.Column(9, Look.Fault(Words.Full, Words.FullMore(full, lacks)), Look.Say(Words.FullThen)),
            FolderAnswer.HasGame => Look.Notice(Look.Say(Words.HasGame), false),
            FolderAnswer.NotEmpty => Look.Fault(Words.NotEmpty, Words.NotEmptyMore),
            FolderAnswer.NotAPlace => Look.Fault(Words.NoPlace, Words.NoRightsMore(Example)),
            _ => Look.Fault(Words.NoRights, Words.NoRightsMore(Example)),
        };
        Button button = place switch
        {
            FolderAnswer.HasGame => First(Words.UseGame, () => Do(SetupStep.Game)),
            FolderAnswer.Fine when step.From is not null => First(Words.CopyGame, () => Do(SetupStep.Game)),
            FolderAnswer.Fine => First(Words.InstallGame, () => { _agrees = true; Show(); }),
            // Another folder is of no help when the room is lacking where the downloads go.
            FolderAnswer.Space when full != Drive => First(Words.TryAgain, LookAtPlace),
            _ => First(Words.OtherPlace, ChangePlace),
        };
        return Body(Look.Row(12, button), step.From is { } from ? Look.Column(4, Look.Raw(Words.From(from)), Look.Say(Words.FromMore)) : Look.Say(Words.GameIntro), Look.Boxed(Spread(folder, Look.Link(Words.Change, ChangePlace))), below);
    }

    private string Example => System.IO.Path.GetDirectoryName(_setup.DefaultGameFolder) ?? _setup.DefaultGameFolder;
    private string Drive => System.IO.Path.GetPathRoot(_folder)?.TrimEnd('\\', ':') ?? "C";
    private (string Drive, long Lacks) FullOf(string? drive, long lacks) => (drive?.TrimEnd('\\', ':') ?? Drive, lacks);

    private DockPanel AgreePage()
    {
        var text = new ScrollViewer { Content = Look.Column(4, Look.Say(Words.AgreeTitle, 15, null, FontWeight.SemiBold), Look.Say(Words.Agreement, 15, Look.Of(0xFFD6DEF3))), Focusable = true };
        AutomationProperties.SetName(text, Words.AgreeTitle);
        var intro = Look.Say(Words.AgreeIntro);
        intro.Margin = new(0, 0, 0, 9);
        DockPanel.SetDock(intro, Dock.Top);
        var low = Look.Row(12, First(Words.Agree, () => Do(SetupStep.Game)), Look.Second(Words.Back, () => { _agrees = false; Show(); }), Look.Small(Words.AgreeStarts));
        low.Margin = new(0, 9, 0, 0);
        DockPanel.SetDock(low, Dock.Bottom);
        return new DockPanel { Children = { intro, low, Look.Boxed(text) } };
    }

    // ---- what is being done

    private DockPanel WorkingPage(SetupProgress now)
    {
        string what = now switch
        {
            { Work: SetupWork.Removing } => Words.Removing,
            { Step: SetupStep.Game, Work: SetupWork.Downloading } => Words.GameComes,
            { Step: SetupStep.GameFiles, Work: SetupWork.Downloading } => Words.FilesCome,
            { Step: SetupStep.Next, Work: SetupWork.Downloading or SetupWork.Asking } => Words.NextComes,
            { Work: SetupWork.Checking } => Words.FilesChecked,
            { Step: SetupStep.Next } => Words.NextPlaced,
            _ => Words.GamePlaced,
        };
        _bar = new Bar();
        AutomationProperties.SetName(_bar, what);
        (_amount, _left) = (Look.Raw(""), Look.Raw(""));
        return Body(now.CanStop ? Look.Row(12, _first = Look.Second(Words.Cancel, _setup.Stop)) : null, [Look.Say(what), _bar, Look.Ends(_amount, _left), .. now.Keeps ? [Look.Small(Words.StopFine)] : Array.Empty<Control>()]);
    }

    private DockPanel FaultPage(SetupView view)
    {
        var step = (SetupStep)Math.Min(OpenStep(view), 2);
        var fault = _own ? SetupFault.Other : view[step].Fault;
        bool updates = fault == SetupFault.TooNew && view[SetupStep.Next].State == StepState.Old;
        var again = updates ? First(Words.UpdateDo, () => Do(SetupStep.Next)) : First(Words.TryAgain, () => Again(step, fault));
        var all = new List<Control>();
        Control? other = null;
        switch (fault)
        {
            case SetupFault.Offline or SetupFault.Line:
                all.Add(fault == SetupFault.Offline ? Look.Fault(Words.NoLine, Words.NoLineMore) : step == SetupStep.Next ? Look.Fault(Words.GitHubSilent, Words.GitHubSilentMore) : Look.Fault(Words.Net7Silent, Words.Net7SilentMore));
                if (_last is { Work: SetupWork.Downloading, Of: > 0 } last && last.Step == step) all.AddRange([new Bar { Value = 100.0 * last.Bytes / last.Of }, Look.Ends(Look.Say(Words.Of(last.Bytes, last.Of)), Look.Say(Words.Waiting))]);
                if (_last is { Keeps: true }) all.Add(Look.Small(Words.Kept));
                break;
            case SetupFault.Space:
                var (full, lacks) = FullOf(view[step].FullDrive, view[step].Lacks);
                bool moves = step == SetupStep.Game && full == Drive;
                all.AddRange([Look.Fault(Words.Full, Words.FullMore(full, lacks)), Look.Say(Words.FullThen + (moves ? Words.FullElse : ""))]);
                if (_last is { Keeps: true }) all.Add(Look.Small(Words.Kept));
                if (moves) other = Look.Second(Words.OtherPlace, ChangePlace);
                break;
            case SetupFault.NotEmpty:
                all.Add(Look.Fault(Words.NotEmpty, Words.NotEmptyMore));
                if (step == SetupStep.Game) other = Look.Second(Words.OtherPlace, ChangePlace);
                break;
            case SetupFault.Rights:
                all.Add(Look.Fault(Words.NoRights, Words.NoRightsMore(Example)));
                if (step == SetupStep.Game) other = Look.Second(Words.OtherPlace, ChangePlace);
                break;
            case SetupFault.WrongFile: all.Add(Look.Fault(Words.WrongFile(view[step].WrongFile ?? "?"), Words.WrongFileMore)); break;
            case SetupFault.Damaged: all.Add(Look.Fault(Words.Damaged, Words.DamagedMore)); break;
            case SetupFault.OtherFile: all.Add(step == SetupStep.Next ? Look.Fault(Words.OtherNext, Words.OtherNextMore) : Look.Fault(Words.OtherFile, Words.OtherFileMore)); break;
            case SetupFault.TooNew: all.Add(Look.Fault(Words.TooNew, updates ? Words.TooNewUpdate : Words.TooNewMore)); break;
            default: all.AddRange(Other(fault)); break;
        }

        // Nobody is held here by something that does not work.
        if (_looked) other ??= Look.Second(Words.Cancel, () => PassBy(step));
        if (fault == SetupFault.TooNew && !updates || fault == SetupFault.OtherFile && step != SetupStep.Next)
        {
            var retry = Look.Second(Words.TryAgain, () => Again(step, fault));
            again = First(Words.GetSetup, () => Open(Release));
            other = Look.Row(12, retry, other!);
        }

        if (_wasFine && step == SetupStep.GameFiles) all.Add(Look.Small(Words.StillPlay));
        return Body(other is null ? Look.Row(12, again) : Look.Row(12, again, other), [.. all]);
    }

    // What can go wrong everywhere.
    private Control[] Other(SetupFault fault) => fault switch
    {
        SetupFault.Another => [Look.Fault(Words.Another, Words.AnotherMore)],
        SetupFault.Runs => [Look.Fault(Words.Runs, Words.RunsMore)],
        SetupFault.Held => [Look.Fault(Words.Held, Words.HeldMore)],
        _ => [Look.Fault(Words.OwnFault, Words.OwnFaultMore), Look.Boxed(Look.Raw(_setup.LogFile, 15, Look.Plain))],
    };

    private void Again(SetupStep step, SetupFault fault)
    {
        (_own, _again) = (false, true);
        if (!_looked)
        {
            Run(BeginAsync);
            return;
        }

        // The check of files that are there is done once more, and not their repair.
        if (step == SetupStep.GameFiles && IsThere(_setup.Now[step].State)) CheckAll();
        else if (_setup.Now[step].Fault == SetupFault.None) Show();
        else Do(step);
    }

    // ---- its files, and EnbNext

    private DockPanel FilesPage(StepView step) => step.State == StepState.Broken
        ? Body(_wasFine ? Look.Row(12, First(Words.Repair, () => Do(SetupStep.GameFiles)), Look.Second(Words.NotNow, () => Pass(true))) : Look.Row(12, First(Words.Repair, () => Do(SetupStep.GameFiles))), Look.Fault(Words.Broken(Math.Max(1, step.Files))), Look.Say(Words.RepairMore(Math.Max(1, step.Files), step.Bytes)))
        : Body(Look.Row(12, First(Words.GetFiles, () => Do(SetupStep.GameFiles))), Look.Say(Words.FilesIntro), Look.Small(Words.FilesLater));

    private DockPanel NextPage()
    {
        // Who has settings of EnbNext keeps its look with them.
        if (_setup.Now.HasLook) return Body(Look.Row(12, First(Words.InstallNext, () => Do(SetupStep.Next)), Ticked(Words.Shortcut, _shortcut, on => _shortcut = on)), Look.Say(Words.NextIntro), Look.Say(Words.LookStays));
        ToggleTile? modern = null, original = null;
        Control Tile(bool isModern, bool on)
        {
            var dot = new Border { Width = 16, Height = 16, CornerRadius = new(8), BorderThickness = new(on ? 5 : 2), BorderBrush = on ? Look.Gold : Look.Of(0xFF7F92CC) };
            return new Border { Width = 238, Height = 168, CornerRadius = new(8), BorderThickness = new(2), BorderBrush = on ? Look.Gold : Look.Of(0xFF33416F), Background = Look.Of(on ? 0xFF1A244A : 0xFF0B1230), Padding = new(9, 7), Child = Look.Column(4, new LookPicture(isModern), Look.Row(8, dot, Look.Say(isModern ? Words.Modern : Words.Original, 16, null, FontWeight.SemiBold)), Look.Say(isModern ? Words.ModernMore : Words.OriginalMore, 15, Look.Words)) };
        }

        modern = new(Words.Modern + ". " + Words.ModernMore, on => Tile(true, on), _isModern, on => { if (on) { _isModern = true; original!.IsChecked = false; } });
        original = new(Words.Original + ". " + Words.OriginalMore, on => Tile(false, on), !_isModern, on => { if (on) { _isModern = false; modern.IsChecked = false; } });
        foreach (var tile in (ToggleTile[])[modern, original]) AutomationProperties.SetControlTypeOverride(tile, Avalonia.Automation.Peers.AutomationControlType.RadioButton);
        modern.Other = () => original.IsChecked == true;
        original.Other = () => modern.IsChecked == true;
        var low = Spread(Look.Row(12, First(Words.InstallNext, () => Do(SetupStep.Next)), Ticked(Words.Shortcut, _shortcut, on => _shortcut = on)), Look.Small(Words.LookLater));
        return Body(low, Look.Say(Words.NextIntro + " " + Words.NextLook), Look.Row(16, modern, original));
    }

    private static ToggleTile Ticked(string text, bool on, Action<bool> turned, string? more = null)
    {
        var tile = new ToggleTile(text + (more is null ? "" : ". " + more), isOn =>
        {
            var box = new Border { Width = 20, Height = 20, CornerRadius = new(4), BorderThickness = new(2), BorderBrush = isOn ? Look.Gold : Look.Of(0xFF7F92CC), Background = isOn ? Look.Gold : null, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 2, 0, 0), Child = isOn ? new TextBlock { Text = "✓", FontSize = 14, FontWeight = FontWeight.Bold, Foreground = Look.Dark, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, LineHeight = 16 } : null };
            box.Margin = new(0, 2, 12, 0);
            DockPanel.SetDock(box, Dock.Left);
            return new DockPanel { Children = { box, more is null ? Look.Say(text) : Look.Column(1, Look.Say(text), Look.Small(more)) } };
        }, on, turned) { VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetControlTypeOverride(tile, Avalonia.Automation.Peers.AutomationControlType.CheckBox);
        return tile;
    }

    private DockPanel UpdatePage(StepView step) => Body(Look.Row(12, First(Words.UpdateDo, () => Do(SetupStep.Next)), Look.Second(Words.NotNow, () => { _notNow = true; Show(); })), Look.Say(Words.UpdateIntro), Look.Say(Words.UpdateVersions(step.Version ?? "", step.Offers ?? "", step.Bytes), 16, Look.Words));

    // ---- the account

    private static Control Labelled(string text, TextBox box, double width, bool below)
    {
        box.Width = width;
        var label = Look.Say(text, 15, Look.Words);
        AutomationProperties.SetAccessibilityView(label, AccessibilityView.Raw);
        if (!below)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
            row.Children.Add(label);
            row.Children.Add(box);
            return row;
        }

        DockPanel.SetDock(box, Dock.Right);
        return new DockPanel { Children = { box, label } };
    }

    private DockPanel AskPage(bool busy)
    {
        var check = Look.First(Words.Check, () => Ask(Page.Ask));
        _enter = () => Ask(Page.Ask);
        (_name.IsEnabled, _password.IsEnabled) = (!busy, !busy);
        Control buttons;
        if (busy)
        {
            var asking = Look.Say(Words.AskingNet7);
            AutomationProperties.SetLiveSetting(asking, AutomationLiveSetting.Polite);
            buttons = Look.Row(12, _first = Look.Second(Words.Cancel, _setup.Stop), asking);
        }
        else buttons = Spread(Look.Row(0, _first = check), Look.Link(Words.KnowMine, Know));

        var left = Look.Column(8, Look.Head(Words.HaveForum), Look.Say(Words.HaveForumMore), Labelled(Words.ForumName, _name, 250, true), Labelled(Words.ForumPassword, _password, 250, true), buttons);
        var help = Look.Row(0, Look.Second(Words.HelpMe, () => Go(Page.Forum)));
        var right = Look.Boxed(Look.Column(8, Look.Head(Words.NewHere), Look.Say(Words.NewHereMore), help));
        (right.IsEnabled, right.Opacity) = (!busy, busy ? .45 : 1);
        var two = new Grid { ColumnDefinitions = new("1.25*,20,*") };
        Grid.SetColumn(right, 2);
        two.Children.AddRange([left, right]);
        return Body(Look.Small(Words.Password), two);
    }

    private static Border List(params (string Name, string More)[] all)
    {
        var list = new StackPanel { Spacing = 7 };
        foreach (var (name, more) in all)
        {
            var who = Look.Raw(name, 16, null, FontWeight.Bold);
            who.Width = 130;
            who.TextTrimming = TextTrimming.CharacterEllipsis;
            who.TextWrapping = TextWrapping.NoWrap;
            var row = Look.Row(11, new Mark(Sign.Done), who);
            DockPanel.SetDock(row, Dock.Left);
            var text = Look.Raw(more, 16, Look.Words);
            (text.Margin, text.TextWrapping, text.TextTrimming) = (new(11, 0, 0, 0), TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
            list.Children.Add(new DockPanel { Children = { row, text } });
        }

        return Look.Boxed(new ScrollViewer { Content = list, MaxHeight = 80 });
    }

    private static string Characters(IReadOnlyList<string> names) => names.Count == 0 ? Words.NoCharacters : string.Join(", ", names);

    private DockPanel FoundPage() => Body(Spread(Look.Row(0, First(Words.Continue, () => { _accountDone = true; Show(); })), Look.Link(Words.OtherForum, () => { _name.Text = ""; Go(Page.Ask); })),
        Look.Head(Words.Found), List([.. _accounts!.Accounts.Select(static a => (a.Name, Characters(a.Characters)))]), Look.Say(Words.FoundMore), Look.Small(Words.FoundPassword));

    private DockPanel MadePage() => Body(Look.Row(0, First(Words.Continue, () => { _accountDone = true; Show(); })),
        Look.Head(Words.WellDone), List([.. _accounts!.Accounts.Select(static a => (a.Name, a.Characters.Count == 0 ? Words.NewAccount : Characters(a.Characters)))]), Purposes());

    private static Grid Purposes()
    {
        static Border What(string head, string more) => Look.Boxed(Look.Column(0, Look.Say(head, 16, Look.Blue, FontWeight.SemiBold), Look.Say(more)));
        var two = new Grid { ColumnDefinitions = new("*,12,*") };
        var forum = What(Words.ForForum, Words.ForForumMore);
        Grid.SetColumn(forum, 2);
        two.Children.AddRange([What(Words.ForGame, Words.ForGameMore), forum]);
        return two;
    }

    private StackPanel Boxes(double space)
    {
        (_name.IsEnabled, _password.IsEnabled) = (true, true);
        return Look.Row(space, Labelled(Words.ForumName, _name, 180, false), Labelled(Words.ForumPassword, _password, 180, false));
    }

    private DockPanel RefusedPage()
    {
        _enter = () => Ask(_asked);
        static Control Point(string text) => Look.Row(9, Look.Say("•"), Look.Say(text));
        return Body(Spread(Look.Row(12, First(Words.CheckAgain, () => Ask(_asked)), Look.Second(Words.HelpAccount, () => Go(Page.Forum))), Look.Link(Words.KnowMine, Know)), Look.Fault(Words.Refused), Boxes(16), Look.Column(3, Point(Words.RefusedForum), Point(Words.RefusedNew)));
    }

    private DockPanel ForumPage()
    {
        _enter = () => Ask(Page.Forum);
        var check = Look.Second(Words.Check, () => Ask(Page.Forum));
        var end = Look.Boxed(Look.Column(5, Look.Say(Words.ForumDone), Look.Ends(Boxes(16), check)), 14, 7);
        return Body(end, Spread(Look.Say(Words.ForumIntro), First(Words.OpenForum, () => Open(Register))), Look.Points(Words.ForumPoints));
    }

    private DockPanel NewGamePage()
    {
        var all = new List<Control>();
        if (_works) all.Add(Look.Notice(Look.Row(11, new Mark(Sign.Done), Look.Say(Words.ForumWorks)), false));
        if (_noneYet) all.Add(Look.Notice(Look.Say(Words.NoneYet), true));
        all.AddRange([Spread(Look.Say(Words.GameIntro_), First(Words.OpenNet7, () => Open(Net7))), Look.Points(Words.GamePoints), Look.Say(Words.Remember, 15, Look.Quiet)]);
        return Body(Spread(Look.Row(12, Look.Second(Words.Check, () => Ask(Page.NewGame, true)), Look.Small(Words.GameDone)), Look.Link(Words.SkipThis, Skip)), [.. all]);
    }

    private DockPanel SilentPage() => Body(Look.Row(12, First(Words.TryAgain, () => Ask(_asked, _asked == Page.NewGame)), Look.Second(Words.Skip, Skip)), _accountFault switch
    {
        SetupFault.Line => [Look.Fault(Words.Silent, Words.SilentMore), Look.Say(Words.SilentThen)],
        SetupFault.Offline => [Look.Fault(Words.NoLine, Words.NoLineMore)],
        SetupFault.Space => [Look.Fault(Words.Full, Words.FullThen)],
        _ => Other(_accountFault),
    });

    // ---- play

    private DockPanel PlayPage()
    {
        var play = First(Words.Play, Play, 22);
        (play.HorizontalAlignment, play.IsEnabled) = (HorizontalAlignment.Center, !_starts);
        var with = Look.Say(Words.LogInWith);
        with.HorizontalAlignment = HorizontalAlignment.Center;
        var middle = Look.Column(14, play, with);
        if (_starts)
        {
            var starting = Look.Say(Words.Starting);
            starting.HorizontalAlignment = HorizontalAlignment.Center;
            AutomationProperties.SetLiveSetting(starting, AutomationLiveSetting.Polite);
            middle.Children.Insert(1, starting);
        }

        middle.VerticalAlignment = VerticalAlignment.Center;
        StackPanel low = _installed ? _linked ? Look.Row(0, Look.Small(Words.NextTime)) : new() : _starts ? new() : Look.Row(6, Look.Small(Words.NotWorking), Look.Link(Words.CheckAll, CheckAll, 15));
        low.HorizontalAlignment = HorizontalAlignment.Center;
        DockPanel.SetDock(low, Dock.Bottom);
        return new DockPanel { Children = { low, middle } };
    }

    // ---- removing

    private DockPanel Framed(string title, string more, Control body)
    {
        var all = new DockPanel();
        var (bar, head, panel) = (TitleBar(), Headline(title, more), new Border { Child = body, CornerRadius = new(7), BorderThickness = new(1), BorderBrush = Look.Of(0xFF5770BB), Background = s_open, Margin = new(20, 0, 20, 20), Padding = new(24, 20) });
        DockPanel.SetDock(bar, Dock.Top);
        DockPanel.SetDock(head, Dock.Top);
        all.Children.AddRange([bar, head, panel]);
        return all;
    }

    private DockPanel AddressPage(Uri page)
    {
        var address = Look.Line(Words.Address, false);
        (address.Text, address.IsReadOnly) = (page.AbsoluteUri, true);
        address.GotFocus += (_, _) => address.SelectAll();
        var body = Body(Look.Row(12, First(Words.Back, () => { _unopened = null; Show(); })), Look.Notice(Look.Say(Words.NoBrowser), true), address);
        _first = address; // marked, so that Ctrl+C is enough
        return body;
    }

    private DockPanel LicencesPage()
    {
        // In pieces: one text of some thousand lines would be laid out as a whole each time.
        var all = new StackPanel();
        foreach (string name in typeof(SetupWindow).Assembly.GetManifestResourceNames().Where(static n => n.StartsWith("licence.", StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var text = new System.IO.StreamReader(typeof(SetupWindow).Assembly.GetManifestResourceStream(name)!);
            all.Children.Add(Look.Raw(name["licence.0.".Length..], 16, Look.Gold, FontWeight.SemiBold));
            foreach (string[] lines in text.ReadToEnd().Replace("\r", "").Split('\n').Chunk(40)) all.Children.Add(Look.Raw(string.Join('\n', lines), 13, Look.Words));
        }

        var scroll = new ScrollViewer { Content = all, Focusable = true };
        AutomationProperties.SetName(scroll, Words.Licences);
        var low = Look.Row(12, First(Words.Back, () => { _licences = false; Show(); }));
        low.Margin = new(0, 9, 0, 0);
        DockPanel.SetDock(low, Dock.Bottom);
        return new DockPanel { Children = { low, Look.Boxed(scroll) } };
    }

    private DockPanel RemovePage()
    {
        var all = new List<Control>();
        bool failed = _own || _removeFault is not (SetupFault.None or SetupFault.Stopped);
        if (failed) all.AddRange(Other(_own ? SetupFault.Other : _removeFault));
        // What the tick is about and what stays depends on whether the game goes too. Only these two change then, so the keys stay where they are.
        var (keep, stays) = (new Border(), Look.Small(""));
        bool isOurs = _removal!.GameFolder is not null;
        void Say()
        {
            keep.Child = Ticked(_removesGame ? Words.RemoveKeepAll : Words.RemoveKeep, _keeps, on => _keeps = on, Words.RemoveKeepMore);
            stays.Text = Words.RemoveStays + (isOurs && !_removesGame ? Words.RemoveGameStays : "");
        }

        if (_removal.GameFolder is { } folder)
            all.Add(Ticked(Words.RemoveGame, _removesGame, on =>
            {
                _removesGame = on;
                Say();
            }, Words.RemoveGameMore(_removal.GameBytes, folder)));
        else all.Add(Look.Small(Words.RemoveGameNot));
        Say();
        all.AddRange([keep, stays]);
        return Body(Look.Row(12, First(failed ? Words.TryAgain : Words.RemoveDo, Remove), Look.Second(Words.Cancel, Close)), [.. all]);
    }
}
