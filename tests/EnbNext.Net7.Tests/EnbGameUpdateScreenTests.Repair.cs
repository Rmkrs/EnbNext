using EnbNext.App;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

// "Repair Game" on the login screen.
public sealed unsafe partial class EnbGameUpdateScreenTests
{
    // A repair looks at the launcher's two as well.
    private void ServeAll()
    {
        Serve("Client", "320", s_first);
        Put(Path.Combine(Launcher, "bin", "cdata.dat"), B("data"));
        Serve("Net7", "9", ("bin/cdata.dat", "data"));
    }

    private static bool AsksRepair(EnbHostClient client) => Question(client)?.Nexts?.Name == EnbNextLoginInterface.RepairName;

    /// <summary>He says no, then yes: a damaged file is fetched, he reads how many there were, and then the program starts anew.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ADamagedFileIsRepairedAndToldBeforeTheProgramStartsAnew() => EnbHostLoopTests.Alone(server =>
    {
        Install("320", s_first);
        ServeAll();
        string damaged = Path.Combine(Game, "Data/client/ini/a.ini");
        Put(damaged, B("fIrst a"));
        var program = Make(server);
        Func<EnbHostClient, bool> asks = client => Screen(client) is { ComesCA: false, WaitsC9: false } screen && screen.Repair!.IsEnabled() && screen.OnAction(EnbNextLoginInterface.ActionRepair) && AsksRepair(client);
        Play(program,
            asks,
            Now(client => Assert.True(Question(client)!.OnAction(2))),
            client => !Question(client)!.Open7C,
            For(5),
            Now(_ => Assert.Equal("fIrst a", File.ReadAllText(damaged))),
            asks,
            Now(client => Assert.True(Question(client)!.OnAction(1))),
            client => Says(client).Title == "1 file was repaired.",
            Now(client =>
            {
                Assert.Equal("OK", Says(client).Answers);
                Assert.Empty(program.Again);
                ReadsIt(client);
            }),
            static _ => false);
        Assert.Equal(0, Run(program));
        Assert.Single(program.Again);
        Assert.Equal("first a", File.ReadAllText(damaged));
    });

    /// <summary>A repair that was cut off is begun again as one by "Try again"; and an update that another client brings behind a repair is no repair.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARepairThatWasCutOffIsOneAgainAndAnUpdateBehindItIsNone(bool cut)
    {
        Install("320", s_first);
        ServeAll();
        uint now = 1000;
        List<string> log = [];
        EnbGameUpdate update = Update(log.Add), other = Update(static _ => { });
        var says = new EnbHostUpdate(update, static done => done(), () => now);
        bool Turns(Func<bool> until) => SpinWait.SpinUntil(() => { says.Before(null!); return until(); }, TimeSpan.FromSeconds(60));
        try
        {
            other.Loaded();
            update.Start();
            update.Loaded();
            Assert.True(Turns(() => says.CanRepair));
            if (cut)
            {
                Put(Path.Combine(Game, "Data/client/ini/a.ini"), B("damaged"));
                Put(Path.Combine(Own, "placing.txt"), B("""{"Own":"1","Net7":null,"OfGame":false,"OfLauncher":false,"Targets":[],"New":[]}"""));
                using (new FileStream(Path.Combine(Own, "playing.lock"), FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read))
                {
                    says.Repair();
                    Assert.True(Turns(() => says.CanTryAgain));
                    Assert.Equal("The repair was not finished.", says.Title);
                }

                says.TryAgain();
                Assert.True(Turns(() => says.IsOver), says.Title + says.Text + string.Join(" / ", log));
                Assert.Equal("1 file was repaired.", says.Title);
                return;
            }

            says.Repair();
            Assert.True(Turns(() => says.IsOver));
            says.Close();
            Serve("Client", "321", s_second);
            other.Start();
            Assert.True(SpinWait.SpinUntil(() => other.Result is not null, TimeSpan.FromSeconds(60)));
            Assert.True(Turns(() =>
            {
                now += 100;
                return !says.MayLogIn() && says.IsOver;
            }));
            Assert.Equal("The game has been updated.", says.Title);
        }
        finally
        {
            says.End(TimeSpan.FromSeconds(10));
            other.End(TimeSpan.FromSeconds(10));
            other.Dispose();
        }
    }

    /// <summary>The other ends, each with its words; behind each he can log in.</summary>
    [Theory]
    [InlineData("order", "All game files are in order.", "")]
    [InlineData("plays", "The game could not be repaired.", "Another copy of the game is open.\nClose it, then press Repair Game again.")]
    [InlineData("server", "The game could not be repaired.", "The update server did not answer.\nPlease try again later.")]
    [InlineData("disk", "The game could not be repaired.", "There is not enough free space on the disk.\nFree some space, then press Repair Game again.")]
    [InlineData("stop", "", "")]
    public void WhatARepairComesToIsSaid(string how, string title, string text)
    {
        Install("320", s_first);
        ServeAll();
        uint now = 1000;
        var update = Update(static _ => { });
        var says = new EnbHostUpdate(update, static done => done(), () => now);
        using var gate = new ManualResetEventSlim();
        FileStream? plays = null;
        bool Turns(Func<bool> until) => SpinWait.SpinUntil(() => { says.Before(null!); return until(); }, TimeSpan.FromSeconds(60));
        try
        {
            update.Start();
            update.Loaded();
            Assert.True(Turns(() => says.CanRepair));
            Assert.True(says.MayLogIn());
            if (how == "plays") plays = new FileStream(Path.Combine(Own, "playing.lock"), FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read);
            if (how == "server") _web.Pages.Clear();
            if (how == "disk") { _room = static _ => 10; Put(Path.Combine(Game, "release/readme.txt"), B("damaged")); }
            if (how == "stop") _web.Asking = _ => gate.Wait(TimeSpan.FromSeconds(60));
            says.Repair();
            Assert.False(says.MayLogIn() || says.CanRepair);
            if (how == "stop")
            {
                Assert.True(Turns(() => says.Shown is { CanStop: true }));
                Assert.Equal("Checking the game files.", says.Title);
                says.Stop();
                gate.Set();
                Assert.True(Turns(() => says.Shown is null));
            }
            else
            {
                Assert.True(Turns(() => says.IsOver));
                Assert.Equal((title, text, false), (says.Title, says.Text, says.CanStop));
                says.Close();
                says.Before(null!);
                Assert.Null(says.Shown);
            }

            Assert.True(says.MayLogIn() && says.CanRepair);
            Assert.False(says.StartsAnew);
        }
        finally
        {
            gate.Set();
            plays?.Dispose();
            says.End(TimeSpan.FromSeconds(10));
        }
    }
}
