using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;

namespace EnbNext.Setup.Tests;

/// <summary>The window of the installer, with an installer that only acts as if.</summary>
public sealed class SetupWindowTests
{
    private static readonly string Game = SetupStandIn.GameFolder;

    // ---- the way through

    [Fact]
    public Task FromAnEmptyPcToTheGame() => Headless.Run(async () =>
    {
        using var player = Player.Of(StandInStory.NothingThere);
        await player.On(Page.Game);
        player.Press(Words.InstallGame);
        await player.On(Page.Agree);
        Assert.Empty(player.Setup.Asked); // not before he agrees
        player.Press(Words.Back);
        await player.On(Page.Game);
        player.Press(Words.InstallGame);
        player.Press(Words.Agree);
        await player.Works(SetupStep.Game);
        await player.On(Page.Files);
        player.Press(Words.GetFiles);
        await player.On(Page.Next);
        player.Press(Words.Original);
        player.Press(Words.Shortcut);
        player.Press(Words.InstallNext);
        await player.On(Page.Ask);
        player.LogsIn();
        player.Press(Words.Check);
        await player.On(Page.Found);
        Assert.Contains("Mira Sol, Old Bolt, Tessaly", player.Texts);
        player.Press(Words.Continue);
        await player.On(Page.Play);
        Assert.Contains(Words.AllDone, player.Texts);
        Assert.Contains("2 game accounts found", player.Texts);
        Assert.DoesNotContain(Words.ReadyModern, player.Texts);
        Assert.DoesNotContain(Words.NextTime, player.Texts); // he wanted no shortcut
        bool closed = false;
        player.Window.Closed += (_, _) => closed = true;
        player.Press(Words.Play);
        Assert.False(closed);
        await player.Until(() => closed, "the end of the window");
        Assert.Equal([$"do Game agreed True in {Game} modern True shortcut True", $"do GameFiles agreed True in {Game} modern True shortcut True", $"do Next agreed True in {Game} modern False shortcut False", "accounts of captain_mira with 14 letters", "play", "stop"], player.Setup.Asked);
    });

    [Fact]
    public Task WhatIsThereAlreadyNeedsNothing() => Headless.Run(async () =>
    {
        using var player = Player.Of(StandInStory.AllThere);
        await player.On(Page.Play);
        Assert.Contains(Words.Back_, player.Texts);
        Assert.Contains(Words.FoundIn(Game), player.Texts);
        Assert.Contains(Words.ReadyModern, player.Texts);
        Assert.Contains("2 game accounts found", player.Texts);
        Assert.Empty(player.Setup.Asked); // no server is asked by itself
        player.Press(Words.CheckAll);
        await player.On(Page.Working);
        Assert.Contains(Words.Back_, player.Texts);
        Assert.Contains(Words.FilesChecked, player.Texts);
        await player.On(Page.Play);
        Assert.Contains(Words.UpToDate + " ·", player.Texts);
        player.Press(Words.CheckAgain);
        await player.On(Page.Working);
        await player.On(Page.Play);
        Assert.Equal(["check", "check"], player.Setup.Asked);
    });

    [Fact]
    public Task WhatIsBrokenIsRepaired() => Headless.Run(async () =>
    {
        using var player = Player.Of(StandInStory.BrokenFiles);
        await player.On(Page.Files);
        Assert.Contains(Words.Repairs, player.Texts);
        Assert.Contains("3 files of the game are damaged or missing.", player.Texts);
        Assert.Contains(player.Texts, static t => t.StartsWith("We get them again", StringComparison.Ordinal));
        Assert.StartsWith("We get it again", Words.RepairMore(1, 0));
        player.Press(Words.Repair);
        await player.Works(SetupStep.GameFiles);
        await player.On(Page.Ask);
    });

    [Fact]
    public Task ANewVersionIsOfferedAndCanWait() => Headless.Run(async () =>
    {
        using var player = Player.Of(StandInStory.NewerNext);
        await player.On(Page.Update);
        player.Press(Words.NotNow);
        await player.On(Page.Ask);
        using var other = Player.Of(StandInStory.NewerNext);
        await other.On(Page.Update);
        other.Press(Words.UpdateDo);
        await other.Works(SetupStep.Next);
        await other.On(Page.Ask);
        Assert.EndsWith("shortcut False", Assert.Single(other.Setup.Asked)); // the desktop stays as the player has it
        // What was put off can be done all the same.
        player.Press(Words.UpdateThere);
        await player.On(Page.Update);
    });

    /// <summary>A game where the player may not write is not touched, and nothing has to be agreed to, for nothing is downloaded.</summary>
    [Fact]
    public Task AGameInABadPlaceIsCopied() => Headless.Run(async () =>
    {
        using var player = Player.Of(StandInStory.GameOfAnotherInstaller);
        await player.On(Page.Game);
        Assert.Contains(player.Texts, static t => t.Contains(@"C:\Program Files (x86)\EA GAMES\Earth & Beyond", StringComparison.Ordinal));
        player.Press(Words.CopyGame);
        await player.On(Page.Files);
        Assert.StartsWith("do Game agreed False", Assert.Single(player.Setup.Asked));
    });

    // ---- another place

    [Theory]
    [InlineData(FolderAnswer.Space, Words.Full, Words.OtherPlace)]
    [InlineData(FolderAnswer.Rights, Words.NoRights, Words.OtherPlace)]
    [InlineData(FolderAnswer.HasGameWithoutRights, Words.NoRights, Words.OtherPlace)]
    [InlineData(FolderAnswer.NotEmpty, Words.NotEmpty, Words.OtherPlace)]
    [InlineData(FolderAnswer.NotAPlace, Words.NoPlace, Words.OtherPlace)]
    [InlineData(FolderAnswer.HasGame, Words.HasGame, Words.UseGame)]
    internal Task APlaceIsLookedAt(FolderAnswer answer, string says, string button) => Headless.Run(async () =>
    {
        var pc = new SetPc();
        using var player = new Player(pc) { Picks = null };
        await player.On(Page.Game);
        player.Press(Words.Change); // and chooses none
        Assert.Contains(Game, player.Texts);
        (player.Picks, pc.Place) = (@"D:\my_games\E_B", new(answer, 4_000_000_000, 1_000_000_000));
        player.Press(Words.Change);
        await player.Until(() => player.Texts.Contains(says), says);
        Assert.Contains(@"D:\my_games\E_B", player.Texts); // as it is, with all its signs
        player.Fits(says);
        player.Picture("place-" + answer);
        (player.Picks, pc.Place) = (@"E:\other", new(FolderAnswer.Fine, 1, 2));
        if (button == Words.UseGame) pc.Steps[SetupStep.GameFiles] = pc.Steps[SetupStep.GameFiles] with { State = StepState.Missing };
        player.Press(button);
        await player.On(button == Words.UseGame ? Page.Files : Page.Game);
        if (button != Words.UseGame) Assert.Contains(@"E:\other", player.Texts);
    });

    // ---- what goes wrong

    public static TheoryData<int, int> Faults
    {
        get
        {
            var all = new TheoryData<int, int>();
            foreach (var step in (SetupStep[])[SetupStep.Game, SetupStep.GameFiles, SetupStep.Next])
                foreach (var fault in Enum.GetValues<SetupFault>()) if (fault is not (SetupFault.None or SetupFault.Stopped or SetupFault.Refused)) all.Add((int)step, (int)fault);
            return all;
        }
    }

    /// <summary>650 MB in 549 files, most of them small, at 5 MB a second and a tenth of a second for each: nothing is said at once, and what is said is near the truth all the time and never leaps.</summary>
    [Fact]
    public void TheTimeThatIsLeftDoesNotJump()
    {
        long[] files = [.. Enumerable.Range(0, 549).Select(static i => i < 20 ? 30L << 20 : i < 120 ? 400L << 10 : 3000L)];
        long of = files.Sum();
        double all = of / 5e6 + files.Length * .1, at = 0, said = double.NaN;
        var remains = new Remaining();
        int file = 0;
        long done = 0, within = 0;
        for (double seconds = 0; seconds < all - 2; seconds += .15)
        {
            while (file < files.Length && at + .1 + files[file] / 5e6 <= seconds)
            {
                at += .1 + files[file] / 5e6;
                done += files[file++];
            }

            within = file < files.Length ? Math.Clamp((long)((seconds - at - .1) * 5e6), 0, files[file]) : 0;
            var left = remains.After(seconds, new(SetupStep.GameFiles, SetupWork.Downloading, done + within, of, file, files.Length));
            if (seconds < 4.9) Assert.Null(left);
            if (left is not { TotalSeconds: var now }) continue;
            Assert.InRange(now, (all - seconds) * .6 - 15, (all - seconds) * 1.5 + 15);
            if (!double.IsNaN(said)) Assert.InRange(now - said, -15, 8);
            said = now;
        }

        Assert.False(double.IsNaN(said));
    }

    private static readonly Dictionary<SetupFault, string> s_says = new()
    {
        [SetupFault.Offline] = Words.NoLine, [SetupFault.Line] = Words.Net7Silent, [SetupFault.Damaged] = Words.Damaged, [SetupFault.OtherFile] = Words.OtherFile, [SetupFault.Space] = Words.Full, [SetupFault.Rights] = Words.NoRights, [SetupFault.Held] = Words.Held, [SetupFault.Runs] = Words.Runs,
        [SetupFault.Another] = Words.Another, [SetupFault.WrongFile] = Words.WrongFile("?"), [SetupFault.NotEmpty] = Words.NotEmpty, [SetupFault.NotAgreed] = Words.OwnFault, [SetupFault.TooNew] = Words.TooNew, [SetupFault.Other] = Words.OwnFault,
    };

    [Theory]
    [MemberData(nameof(Faults))]
    public Task EachFaultIsSaidAndTriedAgain(int which, int kind) => Headless.Run(async () =>
    {
        var (step, fault) = ((SetupStep)which, (SetupFault)kind);
        var pc = new SetPc { Fault = fault, Place = new(FolderAnswer.Fine, 4_000_000_000, 1_500_000_000) };
        for (var before = SetupStep.Game; before < step; before++) pc.Steps[before] = pc.Steps[before] with { State = StepState.Ready };
        if (step == SetupStep.GameFiles) pc.Steps[step] = pc.Steps[step] with { State = StepState.Missing };
        using var player = new Player(pc);
        await player.On(step switch { SetupStep.Game => Page.Game, SetupStep.GameFiles => Page.Files, _ => Page.Next });
        player.Press(step switch { SetupStep.Game => Words.InstallGame, SetupStep.GameFiles => Words.GetFiles, _ => Words.InstallNext });
        if (step == SetupStep.Game) player.Press(Words.Agree);
        await player.On(Page.Fault);
        // EnbNext does not come from Net-7.
        Assert.Contains((step, fault) switch { (SetupStep.Next, SetupFault.Line) => Words.GitHubSilent, (SetupStep.Next, SetupFault.OtherFile) => Words.OtherNext, _ => s_says[fault] }, player.Texts);
        Assert.Contains($"Step {which + 1} of 5, {Words.Steps[which]}: {Words.Stopped}", player.StepNames);
        player.Fits($"{step} {fault}");
        if (step == SetupStep.Game) player.Picture("fault-" + fault);
        int asked = player.Setup.Asked.Count;
        pc.Fault = SetupFault.None;
        if (step < SetupStep.Next) pc.Steps[step + 1] = pc.Steps[step + 1] with { State = StepState.Missing };
        player.Press(Words.TryAgain);
        await player.Until(() => player.Window.Now != Page.Fault, "the next page");
        Assert.Equal(asked + 1, player.Setup.Asked.Count);
        Assert.StartsWith("do " + step, player.Setup.Asked[^1]);
    });

    [Theory]
    [InlineData(StandInStory.NothingThere)]
    public Task EachStepCanBeCancelled(StandInStory story) => Headless.Run(async () =>
    {
        using var player = Player.Of(story, 400);
        await player.On(Page.Game);
        foreach (var (press, page) in ((string[], Page)[])[([Words.InstallGame, Words.Agree], Page.Game), ([Words.GetFiles], Page.Files), ([Words.InstallNext], Page.Next)])
        {
            foreach (string button in press) player.Press(button);
            await player.On(Page.Working);
            player.Press(Words.Cancel);
            await player.On(page); // where he was, without a word about a fault
            Assert.DoesNotContain(player.StepNames, static n => n.Contains(Words.Stopped, StringComparison.Ordinal));
            foreach (string button in press) player.Press(button);
            await player.Until(() => player.Window.Now is not (Page.Working or Page.Agree), "the next step");
        }

        player.LogsIn();
        player.Press(Words.Check);
        await player.Until(() => player.Buttons.Contains(Words.Cancel), "asking");
        Assert.Contains(Words.AskingNet7, player.Texts);
        Assert.False(player.Box(Words.ForumName).IsEffectivelyEnabled);
        player.Press(Words.Cancel);
        await player.Until(() => player.Buttons.Contains(Words.Check), "the boxes again");
        Assert.Equal("captain_mira", player.Box(Words.ForumName).Text);
    });

    /// <summary>What was downloaded is kept only when the server lets it go on, and only then it is said.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ItIsSaidThatItIsKeptOnlyWhenItIs(bool keeps) => Headless.Run(async () =>
    {
        var pc = new SetPc { Goes = new(), Fault = SetupFault.Offline };
        using var player = new Player(pc);
        await player.On(Page.Game);
        player.Press(Words.InstallGame);
        player.Press(Words.Agree);
        pc.Progress = new(SetupStep.Game, SetupWork.Downloading, 432_013_312, 1_130_270_149, Keeps: keeps);
        pc.Tell();
        await player.On(Page.Working);
        Assert.Equal(keeps, player.Texts.Contains(Words.StopFine));
        Assert.Contains("412 MB of 1.1 GB", player.Texts);
        pc.Goes.SetResult();
        await player.On(Page.Fault);
        Assert.Equal(keeps, player.Texts.Contains(Words.Kept));
        Assert.Contains(Words.Waiting, player.Texts);
        player.Fits("offline");
        player.Picture("offline-" + keeps);
    });

    [Fact]
    public Task WhatIsPutInPlaceCannotBeStopped() => Headless.Run(async () =>
    {
        var pc = new SetPc { Progress = new(SetupStep.Game, SetupWork.Placing, CanStop: false) };
        using var player = new Player(pc);
        await player.On(Page.Working);
        Assert.DoesNotContain(Words.Cancel, player.Buttons);
        bool isClosed = false;
        player.Window.Closed += (_, _) => isClosed = true;
        player.Press(Words.Close);
        Assert.False(isClosed);
        Assert.False(player.Window.IsVisible);
        pc.Progress = null;
        pc.Tell();
        await player.Until(() => isClosed, "the end of the window");
    });

    [Fact]
    public Task FilesThatNeedANewerEnbNextAreNoEndWhenThereIsOne() => Headless.Run(async () =>
    {
        var pc = new SetPc();
        pc.Steps[SetupStep.Game] = pc.Steps[SetupStep.Game] with { State = StepState.Ready };
        pc.Steps[SetupStep.GameFiles] = pc.Steps[SetupStep.GameFiles] with { State = StepState.Unchecked, Fault = SetupFault.TooNew };
        pc.Steps[SetupStep.Next] = pc.Steps[SetupStep.Next] with { State = StepState.Old, Version = "0.2.0", Offers = "0.3.0" };
        using var player = new Player(pc);
        await player.On(Page.Fault);
        Assert.DoesNotContain(Words.TryAgain, player.Buttons);
        player.Fits("a newer EnbNext");
        player.Picture("fault-TooNew-update");
        player.Press(Words.UpdateDo);
        await player.On(Page.Ask);
        Assert.StartsWith("do Next", Assert.Single(player.Setup.Asked));
    });

    [Fact]
    public Task AnotherDownloadThanTheKnownOneLeadsToTheNewestSetup() => Headless.Run(async () =>
    {
        var pc = new SetPc { Fault = SetupFault.OtherFile };
        using var player = new Player(pc);
        await player.On(Page.Game);
        player.Press(Words.InstallGame);
        player.Press(Words.Agree);
        await player.On(Page.Fault);
        player.Press(Words.GetSetup);
        Assert.Equal(SetupWindow.Release, Assert.Single(player.Opened));
        Assert.Contains(Words.TryAgain, player.Buttons);
        player.Press(Words.Cancel);
        await player.On(Page.Game);
    });

    public static TheoryData<string, string> Pages => new() { { Words.OpenForum, SetupWindow.Register.AbsoluteUri }, { Words.OpenNet7, SetupWindow.Net7.AbsoluteUri }, { Words.GetSetup, SetupWindow.Release.AbsoluteUri } };

    [Theory]
    [MemberData(nameof(Pages))]
    public Task WithoutABrowserTheAddressIsShown(string button, string address) => Headless.Run(async () =>
    {
        var pc = SetPc.AllReady();
        if (button == Words.GetSetup) pc.Steps[SetupStep.GameFiles] = pc.Steps[SetupStep.GameFiles] with { Fault = SetupFault.TooNew };
        using var player = new Player(pc);
        player.Window.Opens = static _ => throw new System.ComponentModel.Win32Exception(1155);
        await player.On(button == Words.GetSetup ? Page.Fault : Page.Ask);
        if (button == Words.OpenForum) player.Press(Words.HelpMe);
        if (button == Words.OpenNet7)
        {
            player.LogsIn();
            player.Press(Words.Check);
            await player.On(Page.NewGame);
        }

        var before = player.Window.Now;
        player.Press(button);
        await player.On(Page.Address);
        Assert.Contains(Words.NoBrowser, player.Texts);
        await player.Until(() => player.Focused == Words.Address, "the keys on the address");
        Assert.Equal((address, address), (player.Box(Words.Address).Text, player.Box(Words.Address).SelectedText));
        player.Fits("the address");
        player.Picture("address-" + before);
        player.Press(Words.Back);
        await player.On(before);
    });

    /// <summary>EnbNext is the newest there is, or is not there: then it is the installer that is too old.</summary>
    [Theory]
    [InlineData(StepState.Ready)]
    [InlineData(StepState.Missing)]
    public Task WithoutANewerEnbNextThereIsTheWayToTheNewestSetup(StepState next) => Headless.Run(async () =>
    {
        var pc = SetPc.AllReady();
        pc.Steps[SetupStep.GameFiles] = pc.Steps[SetupStep.GameFiles] with { State = StepState.Missing, Fault = SetupFault.TooNew };
        pc.Steps[SetupStep.Next] = pc.Steps[SetupStep.Next] with { State = next };
        using var player = new Player(pc);
        await player.On(Page.Fault);
        player.Fits("a newer installer");
        player.Picture("fault-TooNew-setup");
        player.Press("Get the newest Setup");
        Assert.Equal("https://github.com/Rmkrs/EnbNext/releases/latest", Assert.Single(player.Opened).AbsoluteUri);
        Assert.Equal(Page.Fault, player.Window.Now);
        player.Press(Words.Cancel);
        await player.On(Page.Files);
        player.Press(Words.GetFiles);
        await player.Until(() => player.Window.Now != Page.Files, "the next step");
        Assert.StartsWith("do GameFiles", Assert.Single(player.Setup.Asked));
    });

    [Fact]
    public Task TheFolderThatIsShownIsTheOneTheGameGets() => Headless.Run(async () =>
    {
        var pc = new SetPc();
        using var player = new Player(pc);
        await player.On(Page.Game);
        (player.Picks, pc.Place) = (@"D:\my_games", pc.Place with { Folder = @"D:\my_games\Earth & Beyond" });
        player.Press(Words.Change);
        await player.Until(() => player.Texts.Contains(@"D:\my_games\Earth & Beyond"), "the folder");
        player.Press(Words.InstallGame);
        player.Press(Words.Agree);
        await player.Until(() => player.Setup.Asked.Count > 0, "the work");
        Assert.Contains(@"in D:\my_games\Earth & Beyond modern", Assert.Single(player.Setup.Asked));
    });

    [Fact]
    public Task WhatStaysAfterRemovingIsNamed() => Headless.Run(async () =>
    {
        var pc = new SetPc { Stays = [@"C:\made_up\Local\EnbNext\TextureOverrides", @"C:\made_up\Local\EnbNext\recordings"] };
        using var player = new Player(pc, true);
        await player.On(Page.Remove);
        // Only the last look knows what was left behind.
        pc.Stays = [.. pc.Stays, @"D:\my_games\Earth & Beyond", @"C:\made_up\Local\Programs\EnbNext"];
        player.Press(Words.RemoveDo);
        await player.On(Page.Removed);
        foreach (string text in pc.Stays.Append(Words.RemovedStays)) Assert.Contains(text, player.Texts);
        player.Fits("what stays");
        player.Picture("removed-stays");
    });

    public static TheoryData<int> Kinds => [.. Enum.GetValues<SetupFault>().Where(static f => f is not (SetupFault.None or SetupFault.Stopped or SetupFault.Refused)).Select(static f => (int)f)];

    /// <summary>Who could play before the check can play after it, whatever went wrong.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public Task ACheckThatFailsHoldsNobody(int kind) => Headless.Run(async () =>
    {
        var pc = SetPc.AllReady();
        pc.Fault = (SetupFault)kind;
        using var player = new Player(pc);
        await player.On(Page.Ask);
        player.Press(Words.KnowMine);
        await player.On(Page.Play);
        player.Press(Words.CheckAll);
        await player.On(Page.Fault);
        Assert.Contains(Words.StillPlay, player.Texts);
        player.Fits("check " + pc.Fault);
        player.Press(Words.Cancel);
        await player.On(Page.Play);
        Assert.Contains($"Step 2 of 5, Latest game files: {Words.UpToDate}", player.StepNames);
        player.Press(Words.CheckAgain);
        await player.On(Page.Fault);
    });

    [Fact]
    public Task WhatACheckFindsCanWait() => Headless.Run(async () =>
    {
        var pc = SetPc.AllReady();
        pc.Finds = StepState.Broken;
        using var player = new Player(pc);
        await player.On(Page.Ask);
        player.Press(Words.KnowMine);
        await player.On(Page.Play);
        player.Press(Words.CheckAll);
        await player.On(Page.Files);
        pc.Fault = SetupFault.Line;
        player.Press(Words.Repair);
        await player.On(Page.Fault);
        player.Press(Words.Cancel);
        await player.On(Page.Files);
        player.Press(Words.NotNow);
        await player.On(Page.Play);
        player.Press(Words.Repair);
        await player.On(Page.Files);
    });

    [Fact]
    public Task WhoHasSettingsIsNotAskedForTheLook() => Headless.Run(async () =>
    {
        var pc = SetPc.AllReady();
        (pc.HasLook, pc.Steps[SetupStep.Next]) = (true, new(SetupStep.Next, StepState.Missing));
        using var player = new Player(pc);
        await player.On(Page.Next);
        Assert.Contains(Words.LookStays, player.Texts);
        Assert.DoesNotContain(player.Buttons, static b => b.StartsWith(Words.Modern, StringComparison.Ordinal) || b.StartsWith(Words.Original, StringComparison.Ordinal));
        player.Fits("the look stays");
        player.Picture("next-has-look");
        player.Press(Words.InstallNext);
        await player.On(Page.Ask);
        Assert.Contains($"Step 3 of 5, EnbNext: {Words.Ready}", player.StepNames);
    });

    [Fact]
    public Task TheDriveThatIsFullIsNamed() => Headless.Run(async () =>
    {
        var pc = new SetPc { Place = new(FolderAnswer.Space, 3_000_000_000, 400_000_000_000, @"D:\my_games\Earth & Beyond", FullDrive: "C:", Lacks: 524_288_000) };
        using var player = new Player(pc);
        await player.On(Page.Game);
        Assert.Contains(Words.FullMore("C", 524_288_000), player.Texts);
        player.Fits("another drive is full");
        player.Picture("place-other-drive");
        pc.Place = new(FolderAnswer.Fine, 3_000_000_000, 400_000_000_000, @"D:\my_games\Earth & Beyond");
        player.Press(Words.TryAgain); // another folder would not help
        await player.Until(() => player.Buttons.Contains(Words.InstallGame), "the button");
        (pc.Fault, pc.Steps[SetupStep.Game]) = (SetupFault.Space, pc.Steps[SetupStep.Game] with { FullDrive = "C:" });
        player.Press(Words.InstallGame);
        player.Press(Words.Agree);
        await player.On(Page.Fault);
        Assert.Contains(Words.FullMore("C", 0), player.Texts);
        Assert.DoesNotContain(Words.OtherPlace, player.Buttons);
    });

    [Fact]
    public Task AfterAnotherPlaceNothingIsAgreedYet() => Headless.Run(async () =>
    {
        var pc = new SetPc { Fault = SetupFault.Rights };
        using var player = new Player(pc);
        await player.On(Page.Game);
        player.Press(Words.InstallGame);
        player.Press(Words.Agree);
        await player.On(Page.Fault);
        (player.Picks, pc.Place) = (@"D:\my_games", new(FolderAnswer.NotEmpty, 1, 2, @"D:\my_games\Earth & Beyond"));
        player.Press(Words.OtherPlace);
        await player.On(Page.Game);
        Assert.Contains(Words.NotEmpty, player.Texts);
    });

    [Theory]
    [InlineData(SetupFault.Another, Words.Another)]
    [InlineData(SetupFault.Rights, Words.OwnFault)]
    [InlineData(SetupFault.Offline, Words.NoLine)]
    [InlineData(SetupFault.Space, Words.Full)]
    public Task OnlyNet7IsBlamedForNet7(SetupFault fault, string says) => Headless.Run(async () =>
    {
        var pc = SetPc.AllReady();
        pc.Fault = fault;
        using var player = new Player(pc);
        await player.On(Page.Ask);
        player.LogsIn();
        player.Press(Words.Check);
        await player.On(Page.Silent);
        Assert.Contains(says, player.Texts);
        Assert.DoesNotContain(Words.Silent, player.Texts);
        player.Fits("account " + fault);
    });

    [Theory]
    [InlineData(false, Page.Game)]
    [InlineData(true, Page.Remove)]
    internal Task ALookThatFailsIsSaid(bool removes, Page then) => Headless.Run(async () =>
    {
        var pc = new SetPc { LooksInVain = true };
        using var player = new Player(pc, removes);
        await player.On(Page.Fault);
        Assert.Contains(Words.OwnFault, player.Texts);
        player.Fits("nothing seen");
        pc.LooksInVain = false;
        player.Press(Words.TryAgain);
        await player.On(then);
    });

    [Fact]
    public Task TheLicencesAreInTheProgram() => Headless.Run(async () =>
    {
        using var player = Player.Of(StandInStory.NothingThere);
        await player.On(Page.Game);
        player.Press(Words.Licences);
        await player.On(Page.Licences);
        Assert.Contains(player.Texts, static t => t.Contains("Copyright (c) AvaloniaUI", StringComparison.Ordinal));
        player.Press(Words.Back);
        await player.On(Page.Game);
    });

    [Fact]
    public Task ATrialSaysThatItIsOne() => Headless.Run(async () =>
    {
        using var player = new Player(new SetPc(), package: @"C:\made_up\EnbNext.zip");
        await player.On(Page.Game);
        Assert.Contains(Words.Trial(@"C:\made_up\EnbNext.zip"), player.Texts);
        player.Fits("trial");
        player.Picture("trial");
    });

    [Fact]
    public Task AGameThatDoesNotStartIsSaid() => Headless.Run(async () =>
    {
        var pc = new SetPc { Starts = SetupFault.Other };
        foreach (var step in Enum.GetValues<SetupStep>()) pc.Steps[step] = pc.Steps[step] with { State = StepState.Ready };
        using var player = new Player(pc);
        await player.On(Page.Ask);
        player.Press(Words.KnowMine);
        await player.On(Page.Play);
        player.Press(Words.Play);
        await player.On(Page.Fault);
        Assert.Contains(pc.LogFile, player.Texts);
        player.Press(Words.TryAgain);
        await player.On(Page.Play);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ItStaysUntilEnbNextStands(bool isNew) => Headless.Run(async () =>
    {
        var pc = SetPc.AllReady();
        pc.Begins = new();
        if (isNew) pc.Steps[SetupStep.Next] = pc.Steps[SetupStep.Next] with { State = StepState.Missing };
        using var player = new Player(pc);
        bool closed = false;
        player.Window.Closed += (_, _) => closed = true;
        if (isNew)
        {
            await player.On(Page.Next);
            player.Press(Words.InstallNext);
        }

        await player.On(Page.Ask);
        player.Press(Words.KnowMine);
        await player.On(Page.Play);
        Assert.DoesNotContain(Words.Starting, player.Texts);
        player.Find(Words.Play).Focus();
        player.Press(Words.Play);
        await player.Until(() => player.Texts.Contains(Words.Starting), "that it starts");
        // Nothing that would be at work when the window goes, and no second start.
        Assert.Equal([Words.Close, Words.Licences, Words.Minimize], player.Buttons.Order(StringComparer.Ordinal));
        player.Key(PhysicalKey.Enter);
        player.Key(PhysicalKey.Space);
        player.Fits("starting");
        player.Picture("starting-" + isNew);
        Assert.Equal((false, 1), (closed, player.Setup.Asked.Count(static a => a == "play")));
        pc.Begins.SetResult(SetupFault.None);
        await player.Until(() => closed, "the end of the window");
    });

    [Fact]
    public Task AnEnbNextThatEndsAtOnceCanBeStartedAgain() => Headless.Run(async () =>
    {
        var pc = SetPc.AllReady();
        pc.Begins = new();
        using var player = new Player(pc);
        await player.On(Page.Ask);
        player.Press(Words.KnowMine);
        await player.On(Page.Play);
        player.Press(Words.Play);
        pc.Begins.SetResult(SetupFault.Other);
        await player.On(Page.Fault);
        Assert.Contains(pc.LogFile, player.Texts);
        await player.Until(() => player.Focused == Words.TryAgain, "the keys on the button");
        player.Press(Words.TryAgain);
        await player.On(Page.Play);
        Assert.Contains(Words.Play, player.Buttons);
        Assert.DoesNotContain(Words.Starting, player.Texts);
    });

    [Fact]
    public Task WhoClosesItMeanwhileLeavesEnbNextAlone() => Headless.Run(async () =>
    {
        var pc = SetPc.AllReady();
        pc.Begins = new();
        using var player = new Player(pc);
        await player.On(Page.Ask);
        player.Press(Words.KnowMine);
        await player.On(Page.Play);
        player.Press(Words.Play);
        Assert.False(pc.Waits.IsCancellationRequested);
        bool closed = false;
        player.Window.Closed += (_, _) => closed = true;
        player.Press(Words.Close);
        Assert.Equal((true, true), (closed, pc.Waits.IsCancellationRequested));
        pc.Begins.SetResult(SetupFault.Stopped); // nothing of the window is touched any more
        await Task.Delay(20);
        Assert.Equal(["play", "stop"], player.Setup.Asked);
    });

    // ---- the account

    [Fact]
    public Task SomebodyNewMakesBothAccounts() => Headless.Run(async () =>
    {
        using var player = new Player(new SetupStandIn(StandInStory.GameAccountLater, TimeSpan.FromMilliseconds(40)));
        await player.On(Page.Ask);
        player.Press(Words.HelpMe);
        await player.On(Page.Forum);
        player.Press(Words.Back);
        await player.On(Page.Ask);
        player.Press(Words.HelpMe);
        player.Press(Words.OpenForum);
        player.Press(Words.Check); // with empty boxes nobody is asked
        Assert.Equal(Words.ForumName, player.Focused);
        Assert.Empty(player.Setup.Asked);
        player.LogsIn();
        player.Key(PhysicalKey.Enter);
        await player.On(Page.NewGame);
        Assert.Contains(Look.Bare(Words.ForumWorks), player.Texts);
        player.Press(Words.OpenNet7);
        player.Press(Words.Check);
        await player.On(Page.Made);
        Assert.Equal([SetupWindow.Register, SetupWindow.Net7], player.Opened);
        Assert.Equal(["accounts of captain_mira with 14 letters", "accounts again"], player.Setup.Asked); // the password goes out once
        player.Press(Words.Continue);
        await player.On(Page.Play);
    });

    [Fact]
    public Task WithoutAGameAccountItSaysSo() => Headless.Run(async () =>
    {
        using var player = Player.Of(StandInStory.NoGameAccount);
        await player.On(Page.Ask);
        player.LogsIn();
        player.Press(Words.Check);
        await player.On(Page.NewGame);
        player.Press(Words.Check);
        await player.Until(() => player.Texts.Contains(Look.Bare(Words.NoneYet)), "that there is none yet");
        Assert.DoesNotContain(Look.Bare(Words.ForumWorks), player.Texts);
        player.Press(Words.SkipThis);
        await player.On(Page.Play);
        Assert.Contains($"Step 4 of 5, Your account: {Words.Skipped}", player.StepNames);
        player.Press(Words.CheckNow);
        await player.On(Page.Ask);
    });

    [Fact]
    public Task WhoKnowsTheGameAccountIsAskedOnce() => Headless.Run(async () =>
    {
        var setup = new SetupStandIn(StandInStory.NoGameAccount, TimeSpan.FromMilliseconds(20));
        using (var player = new Player(setup))
        {
            await player.On(Page.Ask);
            player.Press(Words.KnowMine);
            await player.On(Page.Play);
        }

        using var again = new Player(setup);
        await again.On(Page.Play);
        Assert.Contains(Words.Back_, again.Texts);
        Assert.Contains($"Step 4 of 5, Your account: {Words.Skipped}", again.StepNames);
        again.Press(Words.CheckNow);
        await again.On(Page.Ask);
    });

    /// <summary>A name of a file, a folder or a version from outside is shown letter for letter, whatever Windows allows in it.</summary>
    [Fact]
    public Task NamesAreShownAsTheyAre() => Headless.Run(async () =>
    {
        const string folder = @"D:\my_old_games\E_B", file = "nostrandvor_256.pld";
        foreach (string text in new[] { Words.WrongFile(file), Words.FullMore(@"\\pc\my_games_", 0), Words.NoRightsMore(folder), Words.FoundIn(folder), Words.From(folder), Words.RemoveGameMore(1, folder), Words.UpdateVersions("0_1", "0_2", 0) }) Assert.Equal(text, Look.Say(text).Text);
        var pc = new SetPc { Fault = SetupFault.WrongFile };
        pc.Steps[SetupStep.Game] = pc.Steps[SetupStep.Game] with { State = StepState.Ready };
        pc.Steps[SetupStep.GameFiles] = pc.Steps[SetupStep.GameFiles] with { State = StepState.Missing, WrongFile = file };
        using var player = new Player(pc);
        await player.On(Page.Files);
        player.Press(Words.GetFiles);
        await player.On(Page.Fault);
        Assert.Contains("Net-7 has a file that is not right: nostrandvor_256.pld.", player.Texts);
    });

    /// <summary>No mark is left in what the player reads.</summary>
    [Fact]
    public Task TheMarksAreNotShown() => Headless.Run(() =>
    {
        var block = Look.Say(Words.LogInWith);
        Assert.Equal(["Log in with your ", "game account", ", not with your forum account."], block.Inlines!.Cast<Avalonia.Controls.Documents.Run>().Select(static r => r.Text));
        Assert.Equal("Log in with your game account, not with your forum account.", Look.Bare(Words.LogInWith));
        foreach (string text in new[] { Words.FoundMore, Words.Remember, Words.ForGameMore }.Concat(Words.GamePoints)) Assert.DoesNotContain(Look.Bare(text), static c => c is '*' or '|' or '_');
        return Task.CompletedTask;
    });

    /// <summary>Who has no game account yet, or got no answer, puts it off and is asked again.</summary>
    [Theory]
    [InlineData(StandInStory.NoGameAccount, Words.SkipThis)]
    [InlineData(StandInStory.NoAnswer, Words.Skip)]
    public Task WhoPutsItOffIsAskedAgain(StandInStory story, string button) => Headless.Run(async () =>
    {
        var setup = new SetupStandIn(story, TimeSpan.FromMilliseconds(20));
        foreach (var step in (SetupStep[])[SetupStep.Game, SetupStep.GameFiles, SetupStep.Next]) while (await setup.DoAsync(step, new(true)) != SetupFault.None) { }
        using (var player = new Player(setup))
        {
            await player.On(Page.Ask);
            player.LogsIn();
            player.Press(Words.Check);
            await player.On(story == StandInStory.NoAnswer ? Page.Silent : Page.NewGame);
            player.Press(button);
            await player.On(Page.Play);
        }

        using var again = new Player(setup);
        await again.On(Page.Ask);
    });

    [Theory]
    [InlineData(StandInStory.WrongPassword, true)]
    [InlineData(StandInStory.NoAnswer, false)]
    [InlineData(StandInStory.Offline, false)]
    public Task ALoginThatDoesNotWorkIsTriedAgain(StandInStory story, bool refused) => Headless.Run(async () =>
    {
        var setup = new SetupStandIn(story, TimeSpan.FromMilliseconds(20));
        // The steps before it are done by themselves; each of them may fail once in these stories.
        foreach (var step in (SetupStep[])[SetupStep.Game, SetupStep.GameFiles, SetupStep.Next]) while (await setup.DoAsync(step, new(true)) != SetupFault.None) { }
        using var player = new Player(setup);
        await player.On(Page.Ask);
        player.LogsIn();
        player.Press(Words.Check);
        await player.On(refused ? Page.Refused : Page.Silent);
        if (refused)
        {
            Assert.Equal("", player.Box(Words.ForumPassword).Text);
            player.Type(Words.ForumPassword, "another one");
            player.Press(Words.CheckAgain + "");
        }
        else player.Press(Words.TryAgain);
        await player.On(Page.Found);
        player.Press(Words.OtherForum);
        await player.On(Page.Ask);
        Assert.Equal(("", ""), (player.Box(Words.ForumName).Text ?? "", player.Box(Words.ForumPassword).Text ?? ""));
    });

    // ---- removing

    [Theory]
    [InlineData(StandInStory.AllThere, true, false)]
    [InlineData(StandInStory.AllThere, false, true)]
    public Task WhatIsRemovedIsWhatWasChosen(StandInStory story, bool game, bool keep) => Headless.Run(async () =>
    {
        using var player = new Player(new SetupStandIn(story, TimeSpan.FromMilliseconds(40)), true);
        await player.On(Page.Remove);
        Assert.Empty(player.Setup.Asked);
        if (game) player.Press(Words.RemoveGame);
        if (!keep) player.Press(game ? Words.RemoveKeepAll : Words.RemoveKeep);
        player.Press(Words.RemoveDo);
        await player.On(Page.Removed);
        Assert.Equal($"remove {new RemovalChoice(game, !keep, !keep)}", Assert.Single(player.Setup.Asked));
        Assert.Contains(Words.Removed, player.Texts);
    });

    [Theory]
    [InlineData(SetupFault.Runs, Words.Runs)]
    [InlineData(SetupFault.Held, Words.Held)]
    [InlineData(SetupFault.Other, Words.OwnFault)]
    public Task WhatCouldNotBeRemovedIsSaid(SetupFault fault, string says) => Headless.Run(async () =>
    {
        var pc = new SetPc { Fault = fault };
        using var player = new Player(pc, true);
        await player.On(Page.Remove);
        player.Press(Words.RemoveDo);
        await player.Until(() => player.Texts.Contains(says), says);
        player.Fits("removal " + fault);
        player.Picture("removal-" + fault);
        pc.Fault = SetupFault.None;
        player.Press(Words.TryAgain);
        await player.On(Page.Removed);
    });

    [Fact]
    public Task WhatGoesAndWhatStaysIsSaid() => Headless.Run(async () =>
    {
        using var player = new Player(new SetupStandIn(StandInStory.AllThere, TimeSpan.FromMilliseconds(40)), true);
        await player.On(Page.Remove);
        Assert.Contains(Words.RemoveKeep, player.Texts);
        Assert.Contains(Words.RemoveStays + Words.RemoveGameStays, player.Texts);
        player.Fits("the game stays");
        player.Press(Words.RemoveGame);
        Assert.Contains(Words.RemoveKeepAll, player.Texts);
        Assert.Contains(Words.RemoveStays, player.Texts);
        Assert.StartsWith(Words.RemoveGame, player.Focused);
        player.Fits("the game goes");
        player.Picture("remove-with-game");
    });

    [Fact]
    public Task AGameOfSomebodyElseIsNotOffered() => Headless.Run(async () =>
    {
        using var player = new Player(new SetPc(), true);
        await player.On(Page.Remove);
        Assert.Contains(Words.RemoveGameNot, player.Texts);
        Assert.DoesNotContain(player.Buttons, static b => b.StartsWith(Words.RemoveGame, StringComparison.Ordinal));
    });

    // ---- keys and a screen reader

    [Fact]
    public Task TheKeysAloneAreEnough() => Headless.Run(async () =>
    {
        using var player = Player.Of(StandInStory.NothingThere);
        await player.On(Page.Game);
        await player.Until(() => player.Focused == Words.InstallGame, "the keys on the button");
        player.Key(PhysicalKey.Enter);
        await player.Until(() => player.Focused == Words.Agree, "the keys on the next one");
        player.Key(PhysicalKey.Space);
        await player.Until(() => player.Focused == Words.GetFiles, "the files");
        player.Key(PhysicalKey.Enter);
        await player.Until(() => player.Focused == Words.InstallNext, "EnbNext");
        var seen = new HashSet<string>();
        for (int i = 0; i < 12; i++) { player.Key(PhysicalKey.Tab); seen.Add(player.Focused); }
        Assert.Superset(new HashSet<string>([Words.Modern + ". " + Words.ModernMore, Words.Original + ". " + Words.OriginalMore, Words.Shortcut, Words.InstallNext, Words.Minimize, Words.Close, Words.CheckAgain + ". " + Words.Steps[1]]), seen);
        player.Find(Words.InstallNext).Focus();
        player.Key(PhysicalKey.Enter);
        await player.Until(() => player.Focused == Words.ForumName, "the first box");
    });

    [Fact]
    public Task WhereTheKeysAreIsSeen() => Headless.Run(async () =>
    {
        using var player = Player.Of(StandInStory.NothingThere);
        await player.On(Page.Game);
        await player.Until(() => player.Focused == Words.InstallGame, "the keys on the button");
        bool HasLine(string name) => player.Colour(Avalonia.VisualExtensions.TranslatePoint(player.Find(name), new(-2, player.Find(name).Bounds.Height / 2), player.Window)!.Value) == Avalonia.Media.Colors.White;
        Assert.False(HasLine(Words.InstallGame)); // nobody has used the keys yet
        player.Key(PhysicalKey.Tab);
        Assert.Equal(Words.Change, player.Focused);
        Assert.True(HasLine(Words.Change));
        player.Find(Words.InstallGame).Focus();
        player.Key(PhysicalKey.Enter);
        await player.On(Page.Agree);
        await player.Until(() => player.Focused == Words.Agree, "the keys on the next one");
        Assert.True(HasLine(Words.Agree));
        player.Press(Words.Back);
        await player.On(Page.Game);
        await player.Until(() => player.Focused == Words.InstallGame, "the keys on the button");
        Assert.False(HasLine(Words.InstallGame));
    });

    [Fact]
    public Task AScreenReaderHearsTheStepsAndHowFarItIs() => Headless.Run(async () =>
    {
        using var player = Player.Of(StandInStory.NothingThere, 2000);
        await player.On(Page.Game);
        Assert.Equal(["Step 1 of 5, Earth & Beyond: Not on this PC", "Step 2 of 5, Latest game files: Not on this PC", "Step 3 of 5, EnbNext: Not on this PC", "Step 4 of 5, Your account: Not done yet", "Step 5 of 5, Play"], player.StepNames);
        player.Press(Words.InstallGame);
        player.Press(Words.Agree);
        await player.On(Page.Working);
        Assert.Contains("Step 1 of 5, Earth & Beyond: " + Words.Downloading, player.StepNames);
        var bar = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(player.Window).OfType<Bar>().Single();
        var peer = ControlAutomationPeer.CreatePeerForElement(bar);
        Assert.Equal((AutomationControlType.ProgressBar, Words.GameComes), (peer.GetAutomationControlType(), peer.GetName()));
        // While only the amounts change nothing is built anew, so the keys stay on "Cancel".
        await player.Until(() => player.Focused == Words.Cancel, "the keys on Cancel");
        double first = bar.Value;
        await player.Until(() => bar.Value > first + 5, "more of it");
        Assert.Equal(Words.Cancel, player.Focused);
    });

    // ---- every page, as it looks

    public static TheoryData<double, double, double> Screens => new() { { 1, 1366, 720 }, { 1.25, 1536, 816 }, { 1.5, 1280, 672 }, { 2, 1280, 672 }, { 1, 1024, 600 }, { 1.5, 911, 464 }, { 2, 960, 492 } };

    [Theory]
    [MemberData(nameof(Screens))]
    public Task EachPageHasRoom(double scale, double width, double height) => Headless.Run(async () =>
    {
        string size = $"{scale * 100:F0}-{width}x{height}";
        async Task See(string name, ISetup setup, Func<Player, Task> way, bool removes = false)
        {
            using var player = new Player(setup, removes, width, height, scale);
            await way(player);
            await Task.Delay(30); // the keys find their place
            Assert.Equal(removes || height < 650, player.Window.IsSmall);
            player.Fits($"{name} {size}");
            player.Picture($"{name}-{size}");
        }

        static ISetup Quick(StandInStory story) => new SetupStandIn(story, TimeSpan.FromMilliseconds(8));
        static async Task Login(Player p) { await p.On(Page.Ask); p.LogsIn(); p.Press(Words.Check); }
        static SetPc At(SetupStep step, SetupProgress? progress = null)
        {
            var pc = new SetPc { Progress = progress };
            for (var before = SetupStep.Game; before < step; before++) pc.Steps[before] = pc.Steps[before] with { State = StepState.Ready };
            if (step == SetupStep.GameFiles) pc.Steps[step] = pc.Steps[step] with { State = StepState.Missing };
            return pc;
        }

        await See("01-start", Quick(StandInStory.NothingThere), static p => p.On(Page.Game));
        await See("02-agree", Quick(StandInStory.NothingThere), static async p => { await p.On(Page.Game); p.Press(Words.InstallGame); await p.On(Page.Agree); });
        await See("03-downloading", At(SetupStep.Game, new(SetupStep.Game, SetupWork.Downloading, 432_013_312, 1_130_270_149, Keeps: true)), static p => p.On(Page.Working));
        await See("04-placing", At(SetupStep.Game, new(SetupStep.Game, SetupWork.Unpacking, 700_000_000, 1_445_000_000, 500, 1163)), static p => p.On(Page.Working));
        await See("05-files", At(SetupStep.GameFiles), static p => p.On(Page.Files));
        await See("06-next", At(SetupStep.Next), static p => p.On(Page.Next));
        await See("07-account", Quick(StandInStory.NoGameAccount), static p => p.On(Page.Ask));
        await See("08-asking", new SetupStandIn(StandInStory.NoGameAccount, TimeSpan.FromSeconds(20)), static async p => { await Login(p); await p.Until(() => p.Buttons.Contains(Words.Cancel), "asking"); });
        await See("09-found", Quick(StandInStory.WrongPassword), static async p => { await Login(p); await p.On(Page.Refused); p.Type(Words.ForumPassword, "x"); p.Press(Words.CheckAgain); await p.On(Page.Found); });
        await See("10-refused", Quick(StandInStory.WrongPassword), static async p => { await Login(p); await p.On(Page.Refused); });
        await See("11-forum", Quick(StandInStory.NoGameAccount), static async p => { await p.On(Page.Ask); p.Press(Words.HelpMe); await p.On(Page.Forum); });
        await See("12-game-account", Quick(StandInStory.NoGameAccount), static async p => { await Login(p); await p.On(Page.NewGame); });
        await See("13-none-yet", Quick(StandInStory.NoGameAccount), static async p => { await Login(p); await p.On(Page.NewGame); p.Press(Words.Check); await p.Until(() => p.Texts.Contains(Look.Bare(Words.NoneYet)), "none yet"); });
        await See("14-made", Quick(StandInStory.GameAccountLater), static async p => { await Login(p); await p.On(Page.NewGame); p.Press(Words.Check); await p.On(Page.Made); });
        await See("15-silent", At(SetupStep.Account) is var silent ? silent : null!, async p => { silent.Fault = SetupFault.Line; await Login(p); await p.On(Page.Silent); });
        await See("16-play-skipped", At(SetupStep.Account), static async p => { await p.On(Page.Ask); p.Press(Words.KnowMine); await p.On(Page.Play); });
        await See("17-all-there", Quick(StandInStory.AllThere), static p => p.On(Page.Play));
        await See("25-starting", At(SetupStep.Account) is var begins ? begins : null!, async p => { begins.Begins = new(); await p.On(Page.Ask); p.Press(Words.KnowMine); await p.On(Page.Play); p.Press(Words.Play); await p.Until(() => p.Texts.Contains(Words.Starting), "starting"); });
        await See("18-repair", Quick(StandInStory.BrokenFiles), static p => p.On(Page.Files));
        await See("19-full", new SetPc { Place = new(FolderAnswer.Space, 3_758_096_384, 1_500_000_000) }, static p => p.On(Page.Game));
        await See("20-update", Quick(StandInStory.NewerNext), static p => p.On(Page.Update));
        await See("21-remove", Quick(StandInStory.AllThere), static p => p.On(Page.Remove), true);
        await See("22-removed", Quick(StandInStory.AllThere), static async p => { await p.On(Page.Remove); p.Press(Words.RemoveDo); await p.On(Page.Removed); }, true);
        await See("24-licences", new SetPc(), static async p => { await p.On(Page.Game); p.Press(Words.Licences); await p.On(Page.Licences); });
        await See("23-bad-place", Quick(StandInStory.GameOfAnotherInstaller), static p => p.On(Page.Game));
    });

    [Theory]
    [InlineData(1, "1 MB")]
    [InlineData(432_013_312, "412 MB")]
    [InlineData(1_130_270_149, "1.1 GB")]
    [InlineData(3_758_096_384, "3.5 GB")]
    [InlineData(2_147_483_648, "2 GB")]
    [InlineData(400_000_000_000, "373 GB")]
    public void SizesAreAsPeopleSayThem(long bytes, string says) => Assert.Equal(says, Words.Size(bytes));

    [Fact]
    public Task TheSignOfTheProgram() => Headless.Run(async () =>
    {
        await Task.Yield();
        if (Environment.GetEnvironmentVariable("SETUP_PICTURES") is not { Length: > 0 } folder) return;
        foreach (int size in (int[])[16, 20, 24, 32, 40, 48, 64, 128, 256])
        {
            var badge = new Badge(size);
            badge.Measure(new(size, size));
            badge.Arrange(new(0, 0, size, size));
            using var picture = new Avalonia.Media.Imaging.RenderTargetBitmap(new(size, size));
            picture.Render(badge);
            picture.Save(Path.Combine(folder, $"icon-{size}.png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        }
    });
}
