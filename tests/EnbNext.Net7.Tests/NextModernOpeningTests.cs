using System.Text;
using EnbNext.RetailRender;
using Pair = EnbNext.Net7.Tests.NextModernSocialTests.Pair;

namespace EnbNext.Net7.Tests;

/// <summary>What the windows of the Modern UI over those of the client have in common when they open: the client's own is never seen, not for one picture.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextModernOpeningTests : IDisposable
{
    private readonly NextModernSocialTests _globals = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-opening-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        _globals.Dispose();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static bool IsSeen(EnbInterfaceWindow window) => EnbUiLayeredSortList.Replaced is not { } replaced || !replaced(window);

    [InstalledRetailTheory]
    [InlineData("Friends List")]
    [InlineData("Guild Info")]
    [InlineData("Find / Leave")]
    [InlineData("Captain's Log")]
    public void TheClientsWindowIsNotSeenBeforeNexts(string name) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        both.Panel.Choose(Encoding.ASCII.GetBytes(name));
        var page = both.Panel.PageF8!;
        Assert.True(page.Open7C);
        // The client draws it now, before Next's windows are asked once.
        Assert.DoesNotContain(both.Windows, w => w.Replaces(page.Key));
        Assert.False(IsSeen(page));
        NextModernSocialTests.Pass(both.Stage);
        Assert.Contains(both.Windows, w => w.Replaces(page.Key));
        Assert.False(IsSeen(page));
        // Without the Modern UI it is seen, and with it again it is not.
        both.Stage.Chat.Close();
        Assert.True(page.Open7C && IsSeen(page));
        both.Stage.Chat.Open();
        NextModernSocialTests.Pass(both.Stage);
        Assert.False(IsSeen(page));
        both.Stage.Chat.Dispose();
        Assert.True(IsSeen(page));
    });

    private sealed class Broken(EnbOwnDesk desk) : EnbOwnPage(desk)
    {
        public const nuint Theirs = 0x1234;
        public bool Works;
        public override string Name => "Broken";
        public override bool Replaces(nuint window) => window == Theirs;
        protected override bool Stands => true;
        protected override void CloseTheirs() { }
        protected override void Build()
        {
            if (!Works) throw new InvalidOperationException("it does not work");
        }
    }

    [InstalledRetailFact]
    public void OneThatFailsAtEachOpeningLeavesTheClients() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        var failed = EnbOwnInterface.Failed;
        EnbOwnInterface.Failed = null;
        try
        {
            var desk = both.Stage.Desk;
            var window = new Broken(desk);
            desk.Followers.Add(window);
            Assert.False(EnbOwnInterface.Replaces(Broken.Theirs)); // nobody has asked it yet
            void Frame()
            {
                desk.Step();
                EnbOwnInterface.Draw(null!);
            }
            for (int i = 1; i < EnbOwnInterface.Openings; i++)
            {
                Frame();
                Assert.True(!window.IsOpen && !EnbOwnInterface.IsShut(window) && EnbOwnInterface.Replaces(Broken.Theirs)); // it is tried once more
            }
            for (int i = 0; i < 3; i++)
            {
                Frame();
                Assert.True(EnbOwnInterface.IsShut(window) && !EnbOwnInterface.Replaces(Broken.Theirs));
            }
            // In the next sector it goes again.
            EnbOwnInterface.NewSector();
            window.Works = true;
            Frame();
            Assert.True(window.IsOpen && EnbOwnInterface.Replaces(Broken.Theirs));
            // Also when nothing of Next's is open.
            EnbOwnInterface.CloseAll();
            Assert.True(!window.IsOpen && EnbUiLayeredSortList.Replaced is not null && EnbOwnInterface.Replaces(Broken.Theirs));
            window.Leave();
            Assert.False(EnbOwnInterface.Replaces(Broken.Theirs));
            desk.Followers.Remove(window);
        }
        finally { EnbOwnInterface.Failed = failed; }
    });

    [InstalledRetailFact]
    public void NobodyIsAskedWithoutADesk() => EnbInstalledInterfaceRig.With(rig =>
    {
        Assert.Null(EnbOwnInterface.Coming);
        var one = new EnbOwnDesk(rig.Assets.Dx8!);
        var other = new EnbOwnDesk(rig.Assets.Dx8!);
        one.Dispose();
        Assert.NotNull(EnbOwnInterface.Coming); // that of the other
        other.Dispose();
        Assert.True(EnbOwnInterface.Coming is null && EnbUiLayeredSortList.Replaced is null);
    });

    [InstalledRetailFact]
    public void TheRightButtonDoesNothingOnTheCross() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        both.Panel.Choose("Friends List"u8);
        NextModernSocialTests.Pass(both.Stage);
        var window = both.Social.Friends;
        both.Stage.Point(window.Hits.Single(static h => h.Part == EnbOwnWindow.CloseButton).Bounds.Center);
        NextModernSocialTests.Pass(both.Stage);
        foreach (ushort button in new ushort[] { 2, 1 })
        {
            Assert.True(window.IsOpen);
            both.Stage.Put(button);
            both.Stage.Put(button, 0x1000);
            NextModernSocialTests.Pass(both.Stage);
        }
        Assert.False(window.IsOpen);
    });
}
