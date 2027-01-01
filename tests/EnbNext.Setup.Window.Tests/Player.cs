using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace EnbNext.Setup.Tests;

/// <summary>Avalonia without a screen: everything is laid out and drawn as in the program, and nothing is seen.</summary>
public static class Headless
{
    private static readonly HeadlessUnitTestSession s_session = HeadlessUnitTestSession.StartNew(typeof(Headless));
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<SetupApp>().UseSkia().UseHarfBuzz().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    public static Task Run(Func<Task> test) => s_session.Dispatch(async () => { await test(); return 0; }, CancellationToken.None);
}

/// <summary>A player before the window, with a mouse and keys.</summary>
internal sealed class Player : IDisposable
{
    public readonly SetupWindow Window;
    public readonly Spy Setup;
    public readonly List<Uri> Opened = [];
    public string? Picks;

    public Player(ISetup setup, bool removes = false, double width = 1920, double height = 1032, double scale = 1, string? package = null)
    {
        Setup = new(setup);
        Window = new(Setup, removes, package: package) { Opens = Opened.Add, Picks = () => Task.FromResult(Picks) };
        Window.Show();
        Window.SetRenderScaling(scale);
        Window.Fit(new(width, height));
    }

    public static Player Of(StandInStory story, int milliseconds = 60) => new(new SetupStandIn(story, TimeSpan.FromMilliseconds(milliseconds)));
    public void Dispose() => Window.Close();

    public async Task<Player> Until(Func<bool> there, string what)
    {
        for (int i = 0; i < 500; i++)
        {
            if (there()) return this;
            await Task.Delay(5);
        }

        throw new Xunit.Sdk.XunitException($"{what} did not come; the page is {Window.Now}: {string.Join(" / ", Texts)}");
    }

    public Task<Player> On(Page page) => Until(() => Window.Now == page && IsDrawn, page.ToString());
    /// <summary>That step is being done, or was already.</summary>
    public Task<Player> Works(SetupStep step) => Until(() => Setup.Worked.Contains(step), "work on " + step);
    private bool IsDrawn { get { Window.UpdateLayout(); return true; } }

    private IEnumerable<T> All<T>() where T : Visual => Window.GetVisualDescendants().OfType<T>().Where(static v => v.IsEffectivelyVisible);
    public IEnumerable<string> Texts => All<TextBlock>().Select(static t => t.Inlines is { Count: > 0 } runs ? string.Concat(runs.OfType<Avalonia.Controls.Documents.Run>().Select(static r => r.Text)) : t.Text ?? "").Where(static t => t.Length > 0);
    public IEnumerable<string> Buttons => All<Button>().Where(static b => b.IsEffectivelyEnabled).Select(static b => AutomationProperties.GetName(b) ?? "");
    public Button Find(string name) => All<Button>().Where(b => AutomationProperties.GetName(b) is { } said && (said == name || said.StartsWith(name + ". ", StringComparison.Ordinal))).OrderBy(b => AutomationProperties.GetName(b)!.Length).First();
    public TextBox Box(string name) => All<TextBox>().First(b => AutomationProperties.GetName(b) == name);
    public IEnumerable<string> StepNames => All<TextBlock>().Select(static t => AutomationProperties.GetName(t) ?? "").Where(static n => n.StartsWith("Step ", StringComparison.Ordinal));

    /// <summary>With the mouse, where the button is.</summary>
    public void Press(string name)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
        var button = Find(name);
        Assert.True(button.IsEffectivelyEnabled, name);
        var at = button.TranslatePoint(new(button.Bounds.Width / 2, button.Bounds.Height / 2), Window)!.Value;
        Window.MouseMove(at);
        Window.MouseDown(at, MouseButton.Left);
        Window.MouseUp(at, MouseButton.Left);
    }

    public void Type(string box, string text)
    {
        Box(box).Focus();
        Window.KeyTextInput(text);
    }

    public void Key(PhysicalKey key) { Window.KeyPressQwerty(key, RawInputModifiers.None); Window.KeyReleaseQwerty(key, RawInputModifiers.None); }
    public string Focused => Window.FocusManager?.GetFocusedElement() is Control at ? AutomationProperties.GetName(at) ?? "" : "";

    public void LogsIn() { Type(Words.ForumName, "captain_mira"); Type(Words.ForumPassword, "not a real one"); }

    /// <summary>Nothing is cut off, and nothing reaches out of the window or of its step.</summary>
    public void Fits(string what)
    {
        Window.UpdateLayout();
        var room = new Rect(Window.ClientSize);
        foreach (var control in All<Control>())
        {
            if (control is not (TextBlock or Button or TextBox or Bar or Mark) || control.FindAncestorOfType<ScrollViewer>() is not null) continue;
            var place = new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(Window)!.Value);
            string name = $"{what}: {control.GetType().Name} \"{(control as TextBlock)?.Text ?? AutomationProperties.GetName(control)}\" {place}";
            Assert.True(room.Inflate(.5).Contains(place), name + " is out of the window");
            Assert.True(control.DesiredSize.Height <= control.Bounds.Height + control.Margin.Top + control.Margin.Bottom + .6, name + " is too low for what is in it");
            if (control.FindAncestorOfType<Button>() is { } on) Assert.True(new Rect(on.Bounds.Size).TransformToAABB(on.TransformToVisual(Window)!.Value).Inflate(.6).Contains(place), name + " is cut off by its button");
            for (var around = control.GetVisualParent(); around is not null; around = around.GetVisualParent())
                if (around is Border { CornerRadius.TopLeft: >= 6 } border && control is not Button) Assert.True(new Rect(border.Bounds.Size).TransformToAABB(border.TransformToVisual(Window)!.Value).Inflate(.6).Contains(place), name + " is out of its frame");
        }

        // What is at the top of a page and what is at its bottom do not lie over each other.
        var buttons = All<Button>().Where(static b => b.FindAncestorOfType<ScrollViewer>() is null).Select(b => (b, new Rect(b.Bounds.Size).TransformToAABB(b.TransformToVisual(Window)!.Value))).ToList();
        foreach (var text in All<TextBlock>().Where(static t => t.FindAncestorOfType<Button>() is null && t.FindAncestorOfType<ScrollViewer>() is null && (t.Text is { Length: > 0 } || t.Inlines is { Count: > 0 })))
        {
            var place = new Rect(text.Bounds.Size).TransformToAABB(text.TransformToVisual(Window)!.Value).Deflate(new Thickness(0, 3));
            foreach (var (button, at) in buttons) Assert.False(at.Intersects(place), $"{what}: \"{text.Text}\" lies under the button {AutomationProperties.GetName(button)}");
        }
    }

    public unsafe Avalonia.Media.Color Colour(Point at)
    {
        Window.UpdateLayout();
        using var frame = Window.CaptureRenderedFrame()!;
        using var held = frame.Lock();
        uint pixel = *(uint*)(held.Address + (int)at.Y * held.RowBytes + (int)at.X * 4);
        return held.Format == Avalonia.Platform.PixelFormat.Rgba8888 ? new((byte)(pixel >> 24), (byte)pixel, (byte)(pixel >> 8), (byte)(pixel >> 16)) : Avalonia.Media.Color.FromUInt32(pixel);
    }

    public void Picture(string name)
    {
        Window.UpdateLayout();
        var frame = Window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("SETUP_PICTURES") is { Length: > 0 } folder) frame.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
    }
}

/// <summary>Passes everything on and remembers what was asked.</summary>
internal sealed class Spy(ISetup real) : ISetup
{
    public readonly List<string> Asked = [];
    public readonly System.Collections.Concurrent.ConcurrentBag<SetupStep> Worked = [];
    public SetupView Now => real.Now;
    public event Action? Changed { add { real.Changed += Hear; real.Changed += value; } remove { real.Changed -= value; real.Changed -= Hear; } }
    private void Hear() { if (real.Now.Progress is { } now) Worked.Add(now.Step); }
    public string DefaultGameFolder => real.DefaultGameFolder;
    public string LogFile => real.LogFile;
    private T Says<T>(string what, T answer) { Asked.Add(what); return answer; }
    public Task LookAsync() => real.LookAsync();
    public Task<FolderView> LookAtFolderAsync(string folder) => real.LookAtFolderAsync(folder);
    public Task<SetupFault> DoAsync(SetupStep step, SetupChoice choice) => Says($"do {step} agreed {choice.Agreed} in {choice.GameFolder} modern {choice.IsModern} shortcut {choice.DesktopShortcut}", real.DoAsync(step, choice));
    public Task<SetupFault> CheckAsync() => Says("check", real.CheckAsync());
    public void Stop() { Asked.Add("stop"); real.Stop(); }
    public Task<AccountView> AskAccountsAsync(string name, string password) => Says($"accounts of {name} with {password.Length} letters", real.AskAccountsAsync(name, password));
    public Task<AccountView> AskAccountsAgainAsync() => Says("accounts again", real.AskAccountsAgainAsync());
    public void SkipAccount() => real.SkipAccount();
    public Task<SetupFault> PlayAsync(CancellationToken stop) => Says("play", real.PlayAsync(stop));
    public Task<RemovalView> LookAtRemovalAsync() => real.LookAtRemovalAsync();
    public Task<SetupFault> RemoveAsync(RemovalChoice choice) => Says($"remove {choice}", real.RemoveAsync(choice));
    public ValueTask DisposeAsync() => real.DisposeAsync();
}

/// <summary>A PC that is as a test says: each step fails in the way that was set, until it is set to another one.</summary>
internal sealed class SetPc : ISetup
{
    public readonly Dictionary<SetupStep, StepView> Steps = new()
    {
        [SetupStep.Game] = new(SetupStep.Game, StepState.Missing, SetupStandIn.GameFolder), [SetupStep.GameFiles] = new(SetupStep.GameFiles, StepState.Waits), [SetupStep.Next] = new(SetupStep.Next, StepState.Missing), [SetupStep.Account] = new(SetupStep.Account, StepState.Missing),
    };
    public SetupProgress? Progress;
    public SetupFault Fault, Starts;
    public string[] Stays = [];
    public FolderView Place = new(FolderAnswer.Fine, 3_758_096_384, 400_000_000_000);
    public TaskCompletionSource? Goes;
    public bool HasLook, LooksInVain;
    /// <summary>What a check finds.</summary>
    public StepState? Finds;
    public SetupView Now => new([.. Steps.Values], Progress, false, [], null, HasLook);
    public static SetPc AllReady()
    {
        var pc = new SetPc();
        foreach (var step in Enum.GetValues<SetupStep>()) pc.Steps[step] = pc.Steps[step] with { State = StepState.Ready };
        return pc;
    }
    public event Action? Changed;
    public void Tell() => Changed?.Invoke();
    public string DefaultGameFolder => SetupStandIn.GameFolder;
    public string LogFile => @"C:\made_up\setup.log";
    public Task LookAsync() => LooksInVain ? Task.FromException(new IOException("made up")) : Task.CompletedTask;
    public Task<FolderView> LookAtFolderAsync(string folder) => Task.FromResult(Place);
    public async Task<SetupFault> DoAsync(SetupStep step, SetupChoice choice)
    {
        if (Goes is { } goes) await goes.Task;
        Progress = null;
        Steps[step] = Steps[step] with { Fault = Fault, State = Fault == SetupFault.None ? StepState.Ready : Steps[step].State };
        foreach (var other in Steps.Keys.ToArray()) if (other != step) Steps[other] = Steps[other] with { Fault = SetupFault.None }; // all of them are looked at anew
        Tell();
        return Fault;
    }
    public async Task<SetupFault> CheckAsync()
    {
        var fault = await DoAsync(SetupStep.GameFiles, new());
        if (Finds is { } found) Steps[SetupStep.GameFiles] = Steps[SetupStep.GameFiles] with { State = found, Files = 2 };
        return fault;
    }
    public void Stop() { }
    public Task<AccountView> AskAccountsAsync(string name, string password) => Task.FromResult(new AccountView(Fault, []));
    public Task<AccountView> AskAccountsAgainAsync() => Task.FromResult(new AccountView(Fault, []));
    public void SkipAccount() { }
    /// <summary>EnbNext is starting until this has an answer; null: it has one at once.</summary>
    public TaskCompletionSource<SetupFault>? Begins;
    public CancellationToken Waits;
    public Task<SetupFault> PlayAsync(CancellationToken stop)
    {
        Waits = stop;
        return Begins?.Task ?? Task.FromResult(Starts);
    }
    public Task<RemovalView> LookAtRemovalAsync() => Task.FromResult(new RemovalView(@"C:\made_up", null, 0, false, false, Stays));
    public async Task<SetupFault> RemoveAsync(RemovalChoice choice)
    {
        if (Goes is { } goes) await goes.Task;
        Progress = null;
        Tell();
        return Fault;
    }
    public ValueTask DisposeAsync() => default;
}
