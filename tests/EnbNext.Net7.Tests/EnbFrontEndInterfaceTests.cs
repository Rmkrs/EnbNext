using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbLoginTaskTests;

namespace EnbNext.Net7.Tests;

/// <summary>The front end as a whole, with what Next has of its own: the login task from the start of the client on (<see cref="EnbLoginTaskTests"/> has the kernel, the server and the player).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbFrontEndInterfaceTests : IDisposable
{
    private readonly EnbLoginTaskTests _globals = new();
    public void Dispose() => _globals.Dispose();

    /// <summary>The stores behind the login screen, with made-up accounts and one group.</summary>
    private sealed class Own : IEnbNextLogin, IEnbNextAccounts, IEnbNextImport, IEnbNextGroups, IEnbNextComposer
    {
        public readonly List<string> Said = [];
        private bool _comes;

        public string Server => "sunrise.net-7.org";
        public void ChooseNextServer() => Said.Add("next server");
        EnbNextServerStatus IEnbNextLogin.Status => EnbNextServerStatus.Online;
        public string StatusText => "ONLINE";
        public void AskStatus() { }
        public bool RemembersLogin { get; set; }
        public IEnbNextAccounts? Accounts => this;
        public IEnbNextImport? Import => this;
        public IEnbNextGroups? Groups => this;

        public bool IsBusy => false;
        int IEnbNextAccounts.Count => 2;
        string IEnbNextAccounts.GetName(int index) => index == 0 ? "madeup" : "other";
        private static Guid Id(int place) => new(place + 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        Guid IEnbNextAccounts.GetId(int index) => Id(index);
        public void Choose(Guid id) => _comes = id == Id(0);
        public void Forget(Guid id) { }

        public bool TakeLogin(Span<byte> name, Span<byte> password)
        {
            if (!_comes) return false;
            _comes = false;
            "madeup\0"u8.CopyTo(name);
            "notreal1\0"u8.CopyTo(password);
            return true;
        }

        public string SiteUser => "";
        public string Status => "";
        public IReadOnlyList<string>? Found => null;
        public bool IsOver => false;
        public void Begin() => Said.Add("import");
        public void Read(ReadOnlySpan<byte> user, ReadOnlySpan<byte> password) { }
        public void Apply() { }
        public void End() => Said.Add("end");

        public bool GroupMode { get; set; }
        int IEnbNextGroups.Count => 1;
        string IEnbNextGroups.GetName(int index) => "Wing";
        Guid IEnbNextGroups.GetId(int index) => Id(index);
        public Guid Selected => Id(0);
        IReadOnlyList<string> IEnbNextGroups.Members { get; } = ["madeup: Aaa", "other: Bbb"];
        public void Refresh() { }
        public void Select(Guid id) { }
        public void Delete(Guid id) { }

        public IEnbNextComposer? Compose(Guid id)
        {
            Said.Add("compose");
            return this;
        }

        public void Start() => Said.Add("start");
        public int AccountCount => 2;
        Guid IEnbNextComposer.GetId(int account) => Id(account);
        public string GetLogin(int account) => account == 0 ? "madeup" : "other";
        public bool HasPassword(int account) => true;
        public int GetCharacterCount(int account) => 2;
        public string GetCharacter(int account, int index) => $"C{account}{index}";
        public string Name => "Wing";
        IReadOnlyList<EnbNextMember> IEnbNextComposer.Members { get; } = [new(Id(0), "C00"), new(Id(1), "C10")];
        public bool IsTaken(string name) => false;
        public void BeginAnew() { }
        public void Save(string name, ReadOnlySpan<EnbNextMember> members) { }
    }

    /// <summary>Race and profession of the nine buttons of the class screen; the ratings of the three that retail bars, which are EnbNext's and not those of the patched client.</summary>
    private static readonly (int Race, int Profession, int[]? Ratings)[] s_classes =
    [
        (0, 0, null), (0, 2, [2, 2, 3, 5, 4, 5, 2]), (0, 1, null), (2, 2, null), (2, 1, [4, 4, 4, 1, 3, 3, 2]), (2, 0, null), (1, 0, null), (1, 1, [2, 2, 5, 3, 3, 3, 4]), (1, 2, null),
    ];

    /// <summary>The player takes an account from the list, chooses each of the nine classes and makes that character: no class is barred, without a patch.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void ACharacterOfEachClassIsMade(int which)
    {
        var own = new Own();
        With(s =>
        {
            var login = Assert.IsType<EnbNextLoginInterface>(s.ComeIn());
            s.Click(login.Arrow!);
            s.Click(login.GetRow(0)!);
            s.Until(() => login.PasswordA8!.GetLength() == 8, "the account that was taken");
            s.Key(0xD);
            s.Until(() => s.World.Took().Contains("fetch madeup 8"), "the ticket");
            s.World.Send(0x70, List());
            var kind = s.Screen<EnbClassInterface>();
            s.Until(() => kind.LeftEC == 0f, "the class");
            var (race, profession, ratings) = s_classes[which];
            s.Click(kind.Buttons90[5 + which]!);
            s.Until(() => kind.Class8C == which && kind.LeftEC == 0f, "the planet");
            if (ratings is not null) Assert.Equal(ratings, kind.StatsC8.Select(m => m is null ? 0 : int.Parse(m.GetName()![^2..])));
            s.Until(() => Leave<EnbClassInterface>(s, 0xD), "the way out of the class");
            s.Screen<EnbAvatarCustomiseInterface>();
            s.Until(() => Leave<EnbAvatarCustomiseInterface>(s, 0xD), "the way out of the looks");
            s.Screen<EnbShipCreationInterface>();
            s.Until(() => Leave<EnbShipCreationInterface>(s, 0xD), "the way out of the ship");
            var name = s.Screen<EnbShardInterface>();
            s.Until(() => !name.ComesD2, "the name");
            s.Click(name.ButtonsA0[7]!);
            s.Type("newone");
            s.Key(0xD);
            s.Click(name.ButtonsA0[1]!);
            s.Key(0xD);
            Assert.StartsWith($"create 12 0 madeup Newone {race} {profession} ", s.World.Took());
            Assert.Empty(s.Told);
        }, world: new EnbLoginTaskTests.World { Own = own });
        Assert.Empty(own.Said);
    }

    /// <summary>One client goes through all of its screens again and again, with the list, the import and the group that is put together open on the login screen: from the tenth round on, when everything has been there, no block, no handle and no signal is left.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AllScreensAgainAndAgainLeaveNothing()
    {
        var own = new Own();
        With(s =>
        {
            (int, int, int, int, uint, uint, int) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count,
                EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbAttachedTexts.Instance!.Count);
            (int, int, int, int, uint, uint, int) before = default;
            uint last = 0;
            int more = 0;
            for (int round = 0; round < 40; round++)
            {
                own.Said.Clear();
                own.GroupMode = true;
                var login = Assert.IsType<EnbNextLoginInterface>(s.ComeIn());
                s.Click(login.Import!);
                Assert.True(login.ImportWindow is { Open7C: true });
                s.Key(0x1B);
                s.Click(login.GetEdit(EnbNextLoginInterface.ClosedRow)!);
                Assert.True(login.ComposeWindow!.Open7C);
                s.Key(0x1B);
                Assert.Equal(["import", "end", "compose", "end"], own.Said);
                Assert.True(login.ImportWindow is null && login.ComposeWindow is null);
                s.Click(login.Arrow!);
                s.World.Send(0x70, List((0, 11, "Aaa", 0, 0, 0), (3, 12, "Bbb", 2, 1, 1)));
                s.Task.SetMode(EnbLoginTask.ModeWaits);
                s.Until(() => s.Task.Mode24 == EnbLoginTask.ModeCharacters, "the list");
                foreach (int mode in (int[])[EnbLoginTask.ModeCharacters, EnbLoginTask.ModeClass, EnbLoginTask.ModeLooks, EnbLoginTask.ModeShip, EnbLoginTask.ModeName])
                {
                    s.Task.SetMode(mode);
                    for (int i = 0; i < 4; i++) s.Frame();
                    Assert.Equal(mode, s.Task.Mode24);
                    Assert.True(s.View.Screen1B4 switch
                    {
                        EnbAvatarInterface => mode == EnbLoginTask.ModeCharacters,
                        EnbClassInterface => mode == EnbLoginTask.ModeClass,
                        EnbAvatarCustomiseInterface => mode == EnbLoginTask.ModeLooks,
                        EnbShipCreationInterface => mode == EnbLoginTask.ModeShip,
                        EnbShardInterface => mode == EnbLoginTask.ModeName,
                        _ => false,
                    });
                }

                // Back as the player goes: from each screen to the one before it.
                foreach (int mode in (int[])[EnbLoginTask.ModeShip, EnbLoginTask.ModeLooks, EnbLoginTask.ModeClass, EnbLoginTask.ModeCharacters, EnbLoginTask.ModeLogin])
                {
                    s.Task.GoBack();
                    Assert.Equal(mode, s.Task.Mode24);
                    for (int i = 0; i < 4; i++) s.Frame();
                }

                for (int i = 0; i < 6; i++) s.Frame(400); // the sound of a frame has room for half a second
                EnbSoundDelayedRelease.ReleaseDue(); // what was said goes two seconds after its end, on a thread of its own, as in retail
                EnbWW3D.MeshRenderer!.DrainPendingDeletes();
                if (round < 9) continue;
                // The people of the screen load a movement the first time they pick it, by chance: some rounds add blocks. A window that leaves one adds it in every round.
                var now = Now();
                uint blocks = now.Item6;
                now.Item6 = 0;
                if (round > 9)
                {
                    if (blocks > last) more++;
                    Assert.Equal((round, before), (round, now));
                }

                (last, before) = (blocks, now);
            }

            Assert.True(more < 15, $"{more} of 30");
            Assert.Empty(s.Told);
        }, world: new EnbLoginTaskTests.World { Own = own });
    }
}
