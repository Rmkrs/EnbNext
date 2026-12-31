using System.Reflection;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Station = EnbNext.Net7.Tests.EnbAnalyzeWindowTests.Station;

namespace EnbNext.Net7.Tests;

/// <summary>The talks of the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernConversation).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernTalkTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public NextModernTalkTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, _) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        _globals.Dispose();
    }

    private static void With(Action<Rig, EnbItemsTestWorld, Station> body) => EnbAnalyzeWindowTests.With((rig, world, station, windows) =>
    {
        world.AddPlayer();
        EnbItemsTestWorld.Set(&((EnbLocalPlayerAuxData*)world.Tree)->PIPAvatarID, 7);
        using var files = new EnbReadFiles();
        EnbReadFiles.Looks = null;
        var (personalities, tutorial) = (EnbPersonalityManager.Current, EnbTutorialManager.Current);
        EnbTutorialManager.SetCurrent(new EnbTutorialManager(rig.Files));
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(rig.Files));
        rig.Said.Clear();
        s_sounds.Clear();
        try { body(rig, world, station); }
        finally
        {
            EnbPersonalityManager.SetCurrent(personalities);
            EnbTutorialManager.SetCurrent(tutorial);
        }
    });

    /// <summary>A talk, and the question about a ship that is out of order, in both clients.</summary>
    /// <summary>The people the world knows are the test's.</summary>
    private static void Gone(EnbItemsTestWorld world)
    {
        foreach (var person in world.People.Values) person.ReleaseRef();
        world.People.Clear();
    }

    private sealed class Both : IDisposable
    {
        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private readonly Rig _rig;
        public readonly EnbItemsTestWorld World;
        public readonly Station View;
        private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
        private readonly NextModernChatTests.Mouse _at = new();
        private readonly bool _inStation;
        public readonly EnbTalkWindow Window;
        public readonly EnbAvatarDialog Dialog;
        public readonly EnbOwnDesk Desk;
        public readonly EnbOwnTalks Talks;
        public int Compared;

        public Both(Rig rig, EnbItemsTestWorld world, Station station, bool inStation, double scale = 1)
        {
            (_rig, World, View, _inStation) = (rig, world, station, inStation);
            EnbInputHandlers.Mouse = _at;
            Window = inStation ? new EnbTalkWindow(world, true) : new EnbSpaceTalkWindow(world);
            Window.Load();
            Window.SetView(station, false);
            Dialog = new EnbAvatarDialog(world);
            Dialog.Load();
            Dialog.SetView(station, false);
            Desk = new(rig.Assets.Dx8!) { Scale = scale, Sound = s_sounds.Add };
            Talks = new(Desk, () => Window, () => Dialog);
            Desk.Followers.Add(Talks.Talk);
            Desk.Followers.Add(Talks.Rescue);
        }

        public void Dispose()
        {
            Desk.Followers.Clear();
            Talks.Leave();
            Desk.Dispose();
            Gone(World);
            if (Dialog.Open7C) Dialog.Close();
            foreach (var window in new EnbInterfaceWindow[] { Window, Dialog })
            {
                window.SetView(null, false);
                window.Release();
            }
            EnbInputHandlers.Mouse = _mouse;
        }

        public void Frame()
        {
            _rig.Pass(20);
            foreach (var person in World.People.Values) person.FE4++; // as if the frame before had been drawn
            if (Dialog.PersonE4 is { } asks) asks.FE4++;
            View.UpdateView();
            Desk.Step();
            EnbOwnInterface.Draw(View);
            NextModernChatTests.NoFault();
        }

        public void Frames()
        {
            Frame();
            Frame();
        }

        // ---- what the server says

        public void Say(string text, params (int Action, string Text)[] answers)
        {
            var body = new EnbPacketTestFrame().Text(text).Text("").Byte((byte)answers.Length);
            foreach (var (action, answer) in answers) body.Int(action).Text(answer);
            var packet = body.Make(0x54);
            Window.Show((EnbTalkTreePacket*)packet);
            EnbPacket.Delete(packet);
            if (_inStation) Window.SetName("Loki\0"u8);
            Frames();
        }

        public void Do(int action)
        {
            Window.Do(action);
            Frames();
        }

        /// <summary>Who speaks comes in.</summary>
        public void Come()
        {
            World.People[7] = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 1, 1, null);
            Frame();
            Frame();
        }

        public void Ask(string first, string last, string text, string[] answers, string[] words)
        {
            var packet = EnbAvatarDialogTests.Question(first, last, text, answers, words);
            Dialog.Show((EnbIncapacitanceDetailsPacket*)packet);
            EnbPacket.Delete(packet);
            Frames();
        }

        // ---- both beside each other

        public EnbOwnDialogue Shown => Talks.Rescue.IsOpen ? Talks.Rescue : Talks.Talk;

        public string? IdOf(EnbOwnWindow window, int part, int index)
        {
            bool rescue = window == Talks.Rescue;
            return part switch
            {
                EnbOwnWindow.Body => rescue ? "recoveryFrame/modern" : "talkFrame/modern",
                EnbOwnWindow.CloseButton => rescue ? "recoveryClose" : "talkClose",
                EnbOwnDialogue.Reply => (rescue ? "recoveryChoice/" : "talkReply/") + index,
                EnbOwnDialogue.Press => index switch { EnbTalkWindow.TradeId => "talkTrade", EnbTalkWindow.SkillId => "talkSkill", _ => Window.NextLineF4 < Window.Said118.LineCount ? "talkMore" : "talkDone" },
                _ => $"?{part}/{index}",
            };
        }

        public void Compare(string what) => Compared += NextModernSame.Compare(Desk, [.. new EnbOwnWindow[] { Talks.Talk, Talks.Rescue }.Where(w => w.IsOpen)], what);

        public void Point(EnbUiPoint at)
        {
            (_at.X, _at.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));
            Frame();
            Frame();
        }

        public void Point(int part, int index = 0)
        {
            Point(new EnbUiPoint(1, 1)); // after a press the light comes back when the mouse moves
            var hit = Shown.Hits.Last(h => (h.Part, h.Index) == (part, index));
            Point(new EnbUiPoint(hit.Bounds.X + Math.Min(3, hit.Bounds.Width / 2), hit.Bounds.Y + Math.Min(3, hit.Bounds.Height / 2)));
        }

        public bool Put(ushort key, ushort flags = 0)
        {
            bool taken = EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = _at.X, Y = _at.Y });
            NextModernChatTests.NoFault();
            return taken;
        }

        /// <summary>A click there on both.</summary>
        public void Click(int part, int index = 0, bool right = false)
        {
            Point(part, index);
            string id = IdOf(Shown, part, index)!;
            ushort key = (ushort)(right ? 2 : 1);
            Assert.True(Put(key) && Put(key, 0x1000));
            Frames();
        }

        /// <summary>What both have sent, and what was heard.</summary>
        public void SameDeeds(string what)
        {
            NextFixed.Is(what, World.TalkActions.ToArray(), s_sounds.ToArray());
            World.TalkActions.Clear();
            s_sounds.Clear();
        }
    }

    private static readonly string s_long = "/wave " + string.Join(' ', Enumerable.Range(0, 110).Select(i => i % 13 == 0 ? "what?." : $"word{i:000}")) + " Good.";
    private static readonly string[] s_texts =
    [
        "Hello, pilot.", "Is it you?. /nod Yes it is.", s_long, "One line.\nAnother one.\n\nA paragraph of its own that goes on and on, until it needs more than one line of the window, whatever the letters are.", "A",
    ];
    private static readonly string[] s_answers =
        ["Who are you?", "Bye", "A long answer that does not fit into one line of the client's own window, and is shown here in full whatever comes, so that the player knows what he says before he says it.", "", "No."];

    /// <summary>A darker block lay over the right end of the button under the mouse. Here whatever touches a button covers the whole of it, or is its word in the middle.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, 1)]
    [InlineData(true, 1.5)]
    public void NothingLiesOverAPartOfAButton(bool inStation, double scale) => With((rig, world, station) =>
    {
        using var both = new Both(rig, world, station, inStation, scale);
        foreach (string text in new[] { s_long, s_texts[0] })
        {
            both.Say(text);
            var button = both.Shown.Hits.Last(static h => h.Part == EnbOwnDialogue.Press).Bounds;
            foreach (double part in new[] { .05, .5, .95 })
            {
                both.Point(new EnbUiPoint(button.X + button.Width * part, button.Center.Y));
                Assert.Equal(EnbOwnDialogue.Press, both.Shown.Hover.Part);
                int frames = 0, words = 0;
                foreach (object one in both.Shown.Elements)
                {
                    var bounds = one switch { EnbNext.Rendering.EnbInterfaceTextElement t => t.Bounds, EnbOwnFrame f => f.Bounds, EnbOwnModel m => m.Bounds, EnbOwnIcon i => i.Bounds, EnbOwnView v => v.Bounds, _ => throw new InvalidOperationException(one.ToString()) };
                    if (bounds.Right <= button.X || bounds.X >= button.Right || bounds.Bottom <= button.Y || bounds.Y >= button.Bottom) continue;
                    if (one is EnbNext.Rendering.EnbInterfaceTextElement && Math.Abs(bounds.Center.X - button.Center.X) < 1.5 && bounds.X > button.X && bounds.Right < button.Right) words++;
                    else
                    {
                        Assert.True(bounds.X <= button.X + .01 && bounds.Right >= button.Right - .01 && bounds.Y <= button.Y + .01 && bounds.Bottom >= button.Bottom - .01, $"{part}: {one} {bounds} over {button}");
                        frames++;
                    }
                }

                Assert.True(frames >= 2 && words == 1, $"{frames} {words}");
            }

            both.Point(new EnbUiPoint(1, 1));
        }
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 1.25)]
    [InlineData(true, 1.5)]
    public void TheTalkLooksAsTodays(bool inStation, double scale) => With((rig, world, station) =>
    {
        using var both = new Both(rig, world, station, inStation, scale);
        for (int size = 0; size < 4; size++)
        {
            both.Talks.TextSize = new[] { 1, 1.15, 1.3, 1.5 }[size];
            // The pages are the client's own, which breaks its lines by its own letters; at another scale the earlier client's breaks them otherwise.
            foreach (string text in s_texts.Where(t => scale == 1 || t != s_long))
                for (int count = 0; count <= s_answers.Length; count += count == 0 ? 1 : 2)
                {
                    both.Say(text, [.. s_answers.Take(count).Select((a, i) => (i + 3, a))]);
                    if (size == 1 && count == 1) both.Come();
                    both.Compare($"{size} {count} {text}");
                    foreach (var hit in both.Talks.Talk.Hits.ToArray())
                    {
                        both.Point(hit.Part, hit.Index);
                        both.Compare($"{size} {count} {text}, mouse on {hit.Part}/{hit.Index}");
                    }
                }
        }
        both.Say(s_texts[0]);
        both.Compare("Continue");
        foreach (int action in new[] { 1, 3, 6, 2, 1, 4 })
        {
            both.Do(action);
            both.Compare("done " + action);
        }
        Assert.True(both.Compared > 500, both.Compared.ToString());
        Assert.Empty(rig.Said);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSameClicksInATalkDoTheSame(bool inStation) => With((rig, world, station) =>
    {
        using var both = new Both(rig, world, station, inStation);
        var random = new Random(3);
        int sent = 0, turned = 0;
        for (int step = 0; step < 150; step++)
        {
            string what = "step " + step;
            both.Say(s_texts[random.Next(s_texts.Length)], [.. s_answers.Take(random.Next(6)).Select((a, i) => (i + 3 + step % 20, a))]);
            both.SameDeeds(what + " said");
            both.Compare(what);
            // On to the end of what he says, and then an answer.
            for (int page = 0; page < 9; page++)
            {
                var hits = both.Talks.Talk.Hits.Where(h => h.Part is EnbOwnDialogue.Reply or EnbOwnDialogue.Press).ToArray();
                if (hits.Length == 0) break;
                var hit = hits[random.Next(hits.Length)];
                both.Click(hit.Part, hit.Index);
                sent += world.TalkActions.Count;
                turned++;
                both.SameDeeds($"{what}, {hit.Part}/{hit.Index}");
                both.Compare($"{what}, after {hit.Part}/{hit.Index}");
            }
        }
        Assert.True(sent > 100 && turned > 150, $"{sent} {turned}");
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheServerClosesTheTalk() => With((rig, world, station) =>
    {
        using var both = new Both(rig, world, station, false);
        both.Say("Hello.", (4, "Yes"));
        both.SameDeeds("said");
        // The cross and Escape ask, and the server answers. The window does not go for a moment meanwhile.
        both.Point(EnbOwnWindow.CloseButton);
        Assert.True(both.Put(1) && both.Put(1, 0x1000) && both.Talks.Talk.IsOpen);
        both.Frame();
        Assert.Equal([-26], world.TalkActions);
        world.TalkActions.Clear();
        s_sounds.Clear();
        both.Click(EnbOwnWindow.CloseButton);
        both.SameDeeds("the cross");
        // As in retail the answers stay until the server has closed it; in the earlier client they are gone at once.
        Assert.Contains(both.Talks.Talk.Hits, h => h.Part == EnbOwnDialogue.Reply);
        Assert.True(both.Talks.Talk.IsOpen && both.Window.Open7C);
        both.Do(-7);
        both.SameDeeds("closed");
        Assert.False(both.Talks.Talk.IsOpen || both.Window.Open7C);
        both.Say("Hello.", (4, "Yes"));
        Assert.True(both.Talks.Talk.IsOpen);
        s_sounds.Clear();
        world.TalkActions.Clear();
        Assert.True(both.Put(0x1B) && both.Talks.Talk.IsOpen);
        both.Frame();
        Assert.Equal([-26], world.TalkActions);
        Assert.Equal(["Roll_Select02b.wav"], s_sounds);
        Assert.True(both.Talks.Talk.IsOpen);
        // The skills are the eighth answer; without one the button does nothing, and nothing is reported.
        both.Do(1);
        world.TalkActions.Clear();
        both.Click(EnbOwnDialogue.Press, EnbTalkWindow.SkillId);
        both.Say("Skills?", [.. Enumerable.Range(20, 8).Select(i => (i, "Answer " + i))]);
        Assert.Empty(world.TalkActions);
        both.Click(EnbOwnDialogue.Press, EnbTalkWindow.SkillId);
        Assert.Equal([27], world.TalkActions);
        Assert.Empty(rig.Said);
        // An answer to something else that came while the button was held is not given.
        both.Say("Hello.", (4, "Yes"));
        both.Point(EnbOwnDialogue.Reply);
        world.TalkActions.Clear();
        both.Put(1);
        both.Say("Pay me?", (9, "Yes"));
        both.Put(1, 0x1000);
        both.Frame();
        Assert.Empty(world.TalkActions);
        // His name can come later than his words.
        int layouts = both.Talks.Talk.Layouts;
        both.Window.SetName("Loki\0"u8);
        both.Frame();
        Assert.Equal(layouts + 1, both.Talks.Talk.Layouts);
        // The Modern UI goes: the client's own window is seen again, and the talk goes on.
        both.Desk.Followers.Clear();
        both.Talks.Leave();
        both.Frame();
        Assert.True(both.Window.Open7C && !both.Talks.Talk.IsOpen);
        Assert.Empty(world.TalkActions);
    });

    /// <summary>The picture was a dark shape without a face, as seen from behind or without a head, and the same person had white eyes. Here one of each people and profession: the head is there with its two eyes, in the colour of the eyes he has, near the middle
    /// of the picture, and looks out of it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoSpeaksShowsHisFace() => With((rig, world, station) =>
    {
        for (int kind = 0; kind < 9; kind++)
        {
            using var both = new Both(rig, world, station, false);
            both.Say("Hello.", (4, "Yes"));
            var looks = EnbClientAvatarData.CreateDefault(kind / 3, kind % 3, (kind / 3 + kind % 3) & 1);
            var person = world.People[7] = new EnbClientAvatarObject(looks, 1, 1, null);
            for (int i = 0; i < 6; i++) both.Frame();
            var view = both.Talks.Talk.Elements.OfType<EnbOwnView>().Single();
            Assert.Same(person, ((EnbSpaceTalkWindow)both.Window).Picture180!.Person2C);
            var head = person.F2B8!;
            // On his body, which is what is drawn.
            bool on = false;
            for (int i = 0; i < person.F2BC!.GetNumSubObjects(); i++)
            {
                var part = person.F2BC.GetSubObject(i);
                on |= ReferenceEquals(part, head);
                part?.ReleaseRef();
            }

            Assert.True(on && head.IsNotHiddenAtAll() && head.GetNumPolys() > 50, $"{kind}: {head.GetNumPolys()} polygons, {head.IsNotHiddenAtAll()}");
            var colour = new System.Numerics.Vector3(BitConverter.ToSingle(looks.Bytes, 0x14C - 0xF8), BitConverter.ToSingle(looks.Bytes, 0x150 - 0xF8), BitConverter.ToSingle(looks.Bytes, 0x154 - 0xF8));
            var middle = System.Numerics.Vector3.Zero;
            int eyes = 0;
            foreach (string side in new[] { "LEYE01", "REYE01" })
                for (int i = 0; i < 5; i++)
                {
                    if (head.GetSubObjectByName(side + i) is not { } eye) continue;
                    var info = eye.GetMaterialInfo();
                    if (!info.IsNull && info.VertexMaterials[1] is { } material)
                    {
                        Assert.Equal(colour, material.GetDiffuse());
                        Assert.Equal(colour, material.GetAmbient());
                    }
                    if (!info.IsNull) info.ReleaseRef();
                    middle += eye.GetBoundingSphere().Center;
                    eyes++;
                    eye.ReleaseRef();
                }

            Assert.True(eyes >= 2 && colour != System.Numerics.Vector3.One, $"{kind}: {eyes} eyes, {colour}");
            middle /= eyes;
            var camera = view.Camera!.Transform;
            var to = middle - new System.Numerics.Vector3(camera.M14, camera.M24, camera.M34);
            // Along the camera's own axes: it looks down its z.
            var ahead = new System.Numerics.Vector3(camera.M13, camera.M23, camera.M33);
            float deep = -System.Numerics.Vector3.Dot(to, ahead), beside = System.Numerics.Vector3.Dot(to, new(camera.M11, camera.M21, camera.M31)), over = System.Numerics.Vector3.Dot(to, new(camera.M12, camera.M22, camera.M32));
            Assert.True(deep > 1f && Math.Abs(beside) < deep * .25f && Math.Abs(over) < deep * .4f, $"{kind}: {deep} deep, {beside} beside, {over} over");
            // The eyes are nearer than the middle of the head: it is seen from before.
            var at = person.F2BC!.GetBoneTransform("K_HEAD");
            float bone = -System.Numerics.Vector3.Dot(new System.Numerics.Vector3(at.M14, at.M24, at.M34) - new System.Numerics.Vector3(camera.M14, camera.M24, camera.M34), ahead);
            Assert.True(bone > deep + .02f, $"{kind}: the eyes {deep}, the head {bone}");
            Gone(world);
        }

        rig.Said.Clear();
    });

    /// <summary>Who speaks is drawn with all he has. No other window asks for that: the small faces and the target are held to retail's number by NextModernFramesTests, the maps by theirs.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoSpeaksHasHisFullDetail() => With((rig, world, station) =>
    {
        for (int kind = 0; kind < 9; kind++)
        {
            using var both = new Both(rig, world, station, false);
            both.Say("Hello.", (4, "Yes"));
            var person = world.People[7] = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(kind / 3, kind % 3, kind & 1), 1, 1, null);
            for (int i = 0; i < 6; i++) both.Frame();
            var view = both.Talks.Talk.Elements.OfType<EnbOwnView>().Single();
            int Drawn(float polygons)
            {
                EnbWW3D.BeginRender(true, true, System.Numerics.Vector3.Zero, null);
                EnbUiPipScene.Render(view.Scene!, view.Camera!, polygons);
                EnbWW3D.EndRender(false);
                return person.F2BC!.GetNumPolys();
            }

            int retail = Drawn(1200f), all = Drawn(1e7f);
            Assert.True(retail > 0 && all > retail && all < EnbOwnView.FullDetail, $"{kind}: {retail} {all}");
            Drawn(1200f);
            EnbWW3D.BeginRender(true, true, System.Numerics.Vector3.Zero, null);
            EnbOwnInterface.Draw(null!);
            EnbWW3D.EndRender(false);
            Assert.Equal(all, person.F2BC!.GetNumPolys());
            Gone(world);
        }

        rig.Said.Clear();
    });

    /// <summary>In a station too, when the server names somebody and he is known: as in the earlier client's window. The client's own window has no picture there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoIsNamedInAStationShowsHisFaceThere() => With((rig, world, station) =>
    {
        var id = &((EnbLocalPlayerAuxData*)world.Tree)->PIPAvatarID;
        static EnbClientAvatarObject Make(int people) => new(EnbClientAvatarData.CreateDefault(people, 0, 0), 1, 1, null);
        using var both = new Both(rig, world, station, true);
        EnbOwnView? View() => both.Talks.Talk.Elements.OfType<EnbOwnView>().SingleOrDefault();
        // Named, and nobody knows how he looks: no face, and nothing is reported.
        both.Say("Hello.", (4, "Yes"));
        Assert.Null(View());
        var (first, second) = (world.People[7] = Make(0), world.People[8] = Make(1));
        var (before, beforeToo) = (first.RefCount, second.RefCount);
        both.Frames();
        var view = View()!;
        Assert.Equal(EnbOwnView.FullDetail, view.Polygons);
        Assert.Equal(view.Bounds.Width / view.Bounds.Height, (view.Camera!.ViewPlaneMax.X - view.Camera.ViewPlaneMin.X) / (view.Camera.ViewPlaneMax.Y - view.Camera.ViewPlaneMin.Y), 4);
        Assert.True(first.RefCount > before);
        // His eyes are before the camera.
        var head = first.F2BC!.GetBoneTransform("K_HEAD");
        var camera = view.Camera.Transform;
        var to = new System.Numerics.Vector3(head.M14 - camera.M14, head.M24 - camera.M24, head.M34 - camera.M34);
        Assert.InRange(-System.Numerics.Vector3.Dot(to, new(camera.M13, camera.M23, camera.M33)), 1f, 5f);
        // What is said in the room he says here, once.
        Assert.Equal(0, first.FE8.Size);
        Assert.NotNull(both.Window.TakeHisWords());
        both.Frame();
        Assert.True(first.FE8.Size > 0);
        Assert.Null(both.Window.Spoken);
        // Another one is named, then nobody the client knows, then the first again.
        EnbItemsTestWorld.Set(id, 8);
        both.Frames();
        Assert.True(View() is not null && first.RefCount == before && second.RefCount > beforeToo);
        EnbItemsTestWorld.Set(id, 9);
        both.Frames();
        Assert.True(View() is null && second.RefCount == beforeToo);
        EnbItemsTestWorld.Set(id, 7);
        both.Frames();
        Assert.True(View() is not null && first.RefCount > before);
        // The name stays the one the server gives in a station.
        Assert.Equal("Loki", Encoding.Latin1.GetString(both.Window.NameNow).Trim());
        // With the talk he is let go; and when the Modern UI goes.
        both.Do(-7);
        Assert.False(both.Talks.Talk.IsOpen);
        Assert.Equal(before, first.RefCount);
        both.Say("Hello.", (4, "Yes"));
        both.Frames();
        Assert.True(View() is not null && first.RefCount > before);
        both.Desk.Followers.Clear();
        both.Talks.Leave();
        Assert.Equal(before, first.RefCount);
        Assert.Empty(rig.Said);
        Gone(world);
    });

    /// <summary>In five of the seven recorded talks in space with a person the server names him (PIPAvatarID) up to 50 ms after the first text, and tells how he looks (0x61) last: until then there is no picture, then he is there with the next frame and without another word.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void HeCanBeNamedAfterHisFirstWords(bool inStation) => With((rig, world, station) =>
    {
        var id = &((EnbLocalPlayerAuxData*)world.Tree)->PIPAvatarID;
        EnbItemsTestWorld.Set(id, -1);
        using var both = new Both(rig, world, station, inStation);
        both.Say("Hello.", (4, "Yes"));
        both.Frames();
        Assert.True(both.Talks.Talk.IsOpen);
        Assert.Empty(both.Talks.Talk.Elements.OfType<EnbOwnView>());
        double before = both.Talks.Talk.Hits.Last(static h => h.Part == EnbOwnDialogue.Reply).Bounds.X;
        EnbItemsTestWorld.Set(id, 7);
        for (int i = 0; i < 10; i++)
        {
            both.Frame();
            Assert.Empty(both.Talks.Talk.Elements.OfType<EnbOwnView>()); // named, and nobody knows how he looks: no shape without a face
        }

        world.People[7] = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 1, 1, null);
        both.Frame();
        var view = both.Talks.Talk.Elements.OfType<EnbOwnView>().Single();
        Assert.True(view.Bounds.Width > 0 && both.Talks.Talk.Hits.Last(static h => h.Part == EnbOwnDialogue.Reply).Bounds.X > before + view.Bounds.Width);
        Assert.Empty(world.TalkActions);
        Assert.Empty(rig.Said);
        Gone(world);
    });

    /// <summary>The name over the talk is the one the server gives with the words; without one that of the person who is shown; and none when neither has one.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void HisNameStandsOverTheTalk(bool inStation) => With((rig, world, station) =>
    {
        foreach (string own in new[] { "Mira", "" })
        {
            var data = EnbClientAvatarData.CreateDefault(1, 1, 1);
            data.Bytes.AsSpan(0xD4, 2 * EnbClientAvatarData.NameSize).Clear();
            Encoding.ASCII.GetBytes(own).CopyTo(data.Bytes, 0xD4);
            using var both = new Both(rig, world, station, inStation);
            both.Say("Hello.", (4, "Yes"));
            both.Window.SetName(" \0"u8);
            both.Frames();
            Assert.Equal("", both.Talks.Talk.Named); // nobody yet
            world.People[7] = new EnbClientAvatarObject(data, 1, 1, null);
            both.Frames();
            Assert.Single(both.Talks.Talk.Elements.OfType<EnbOwnView>());
            both.Window.SetName(" \0"u8);
            both.Frames();
            Assert.Equal(own, both.Talks.Talk.Named);
            both.Window.SetName("Loki\0"u8);
            both.Frames();
            Assert.Equal("Loki", both.Talks.Talk.Named);
            Gone(world);
        }

        rig.Said.Clear();
    });

    /// <summary>A body on its bones: the longest edge of a triangle of all parts that are drawn and hang on bones, and how far each bone is from the feet and from the head. Each vertex is where its bone has it, worked out here once more.</summary>
    private static (float Edge, float Head, (float Foot, float Head)[] Bones) Body(EnbClientAvatarObject person)
    {
        float longest = 0;
        int parts = 0;
        void Look(EnbRenderObjClass o)
        {
            for (int i = 0; i < o.GetNumSubObjects(); i++)
            {
                if (o.GetSubObject(i) is not { } part) continue;
                Look(part);
                part.ReleaseRef();
            }

            if (o is not EnbMeshClass { Model: { } model } mesh || model.VertexInfluences.IsNull || !mesh.IsNotHiddenAtAll()) return;
            var at = new System.Numerics.Vector3[model.VertexCount];
            mesh.DeformUsingParentHierarchy(at, new System.Numerics.Vector3[model.VertexCount]);
            Span<ushort> corners = model.PolygonIndices, bones = model.VertexInfluences;
            Span<System.Numerics.Vector3> own = model.Positions;
            for (int i = 0; i < at.Length; i++)
            {
                ref readonly var m = ref mesh.Container!.GetHTree()!.Pivots[bones[i]].Transform;
                var p = own[i];
                Assert.True(System.Numerics.Vector3.Distance(at[i], new(m.M11 * p.X + m.M12 * p.Y + m.M13 * p.Z + m.M14, m.M21 * p.X + m.M22 * p.Y + m.M23 * p.Z + m.M24, m.M31 * p.X + m.M32 * p.Y + m.M33 * p.Z + m.M34)) < .01f, $"{o.GetName()} {i}");
            }

            parts++;
            for (int i = 0; i < model.PolygonCount * 3; i += 3)
                for (int k = 0; k < 3; k++) longest = Math.Max(longest, System.Numerics.Vector3.Distance(at[corners[i + k]], at[corners[i + (k + 1) % 3]]));
        }

        Look(person.F2BC!);
        Assert.True(parts > 5, parts.ToString());
        var (head, foot) = (person.F2BC!.GetBoneTransform("K_HEAD"), person.F2BC.GetBoneTransform("skel_reference"));
        System.Numerics.Vector3 up = new(head.M14, head.M24, head.M34), down = new(foot.M14, foot.M24, foot.M34);
        var tree = person.F2BC.GetHTree()!;
        var places = new (float, float)[tree.PivotCount];
        for (int i = 0; i < places.Length; i++)
        {
            ref readonly var m = ref tree.Pivots[i].Transform;
            var p = new System.Numerics.Vector3(m.M14, m.M24, m.M34);
            places[i] = (System.Numerics.Vector3.Distance(p, down), System.Numerics.Vector3.Distance(p, up));
        }

        return (longest, System.Numerics.Vector3.Distance(up, down), places);
    }

    /// <summary>The bones of a body are where the pose has them. Here each people, profession and sex with other hair, ears, goggles, beards and forms, the thinnest and the tallest: in each of the first ten frames, in the talk and in the frames of the units (nearer), each vertex is
    /// where its bone has it, no triangle is longer than in the same person who has stood by himself for a while, the head is as high, and each bone is where it is in him.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void HisBodyHangsOnItsBonesFromTheFirstFrame(bool inStation) => With((rig, world, station) =>
    {
        int seen = 0;
        float farthest = 0;
        for (int kind = 0; kind < 18; kind++)
            for (int looks = 0; looks < 7; looks++)
            {
                EnbClientAvatarObject Make()
                {
                    var data = EnbClientAvatarData.CreateDefault(kind / 3 % 3, kind % 3, kind / 9);
                    (data.Bytes[0x25], data.Bytes[0x26], data.Bytes[0x27], data.Bytes[0x28]) = ((byte)looks, (byte)(looks % 5), (byte)(looks % 6), (byte)(kind < 9 ? looks % 5 : 0));
                    for (int i = 0; i < 5; i++)
                    {
                        System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(data.Bytes.AsSpan(0xAC + i * 4), i == looks % 5 ? 1f : 0f);
                        System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(data.Bytes.AsSpan(0xC0 + i * 4), i == (looks + kind) % 5 ? 1f : 0f);
                    }

                    return new EnbClientAvatarObject(data, 1, 1, null);
                }

                // By himself, as in a room.
                var alone = Make();
                alone.SetF204(1); // as a room does it: else he has no pose
                for (int i = 0; i < 40; i++)
                {
                    rig.Pass(20);
                    alone.FE4++;
                    alone.AnimateFrame();
                }

                var (edge, head, bones) = Body(alone);
                alone.ReleaseRef();
                void Same(EnbClientAvatarObject person, string where)
                {
                    var now = Body(person);
                    Assert.True(now.Edge < edge * 1.1f && Math.Abs(now.Head - head) < head * .05f, $"kind {kind}, looks {looks}, {where}: the longest edge {now.Edge}, alone {edge}; the head {now.Head}, alone {head}");
                    float far = 0;
                    for (int i = 1; i < bones.Length; i++) far = Math.Max(far, Math.Max(Math.Abs(now.Bones[i].Foot - bones[i].Foot), Math.Abs(now.Bones[i].Head - bones[i].Head)));
                    farthest = Math.Max(farthest, far / head);
                    Assert.True(bones.Length > 20 && far < head * .1f, $"kind {kind}, looks {looks}, {where}: a bone is {far} from where it is in him alone, his head is {head} high");
                    seen++;
                }

                using (var both = new Both(rig, world, station, inStation))
                {
                    both.Say("Hello.", (4, "Yes"));
                    var person = world.People[7] = Make();
                    for (int i = 0, shown = 0; shown < 10; i++)
                    {
                        Assert.True(i < 20);
                        both.Frame();
                        if (!both.Talks.Talk.Elements.OfType<EnbOwnView>().Any()) continue;
                        Same(person, "frame " + ++shown + " of the talk");
                    }

                    Gone(world);
                }

                if (inStation) continue;
                var unit = Make();
                var picture = new EnbAvatarPip();
                picture.InitAlone(world, true);
                for (int i = 1; i <= 10; i++)
                {
                    rig.Pass(20);
                    unit.FE4++;
                    picture.Show(null, 0, unit);
                    Same(unit, "frame " + i + " of a unit");
                }

                picture.Release();
                unit.ReleaseRef();
            }

        Assert.Equal(18 * 7 * (inStation ? 10 : 20), seen);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheFaceIsInNextsWindowAlone() => With((rig, world, station) =>
    {
        using var both = new Both(rig, world, station, false);
        both.Say("Hello.", (4, "Yes"));
        both.Come();
        var picture = ((EnbSpaceTalkWindow)both.Window).Picture180!;
        var view = both.Talks.Talk.Elements.OfType<EnbOwnView>().Single();
        Assert.True(picture.IsAlone && picture.View04 is null);
        Assert.Same(world.People[7], picture.Person2C);
        Assert.Equal((picture.Scene0C, picture.Camera08), (view.Scene, view.Camera));
        Assert.Equal(view.Bounds.Width / view.Bounds.Height, (picture.Camera08!.ViewPlaneMax.X - picture.Camera08.ViewPlaneMin.X) / (picture.Camera08.ViewPlaneMax.Y - picture.Camera08.ViewPlaneMin.Y), 4);
        // Without the Modern UI it is where the client has it.
        both.Desk.Followers.Clear();
        both.Talks.Leave();
        both.Frame();
        both.Frame();
        Assert.False(picture.IsAlone);
        Assert.Same(world.People[7], picture.Person2C);
        Assert.Same(both.View, picture.View04);
        both.Desk.Followers.Add(both.Talks.Talk);
        both.Frame();
        both.Frame();
        Assert.True(picture.IsAlone && both.Talks.Talk.Elements.OfType<EnbOwnView>().Any());
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void TheRescueIsAsTodays(double scale) => With((rig, world, station) =>
    {
        using var both = new Both(rig, world, station, false, scale);
        string[][] answers = [["Tow me", "Wait for help", "Nothing"], ["", s_answers[2], "Yes"]], words = [["Hold on.", "We tell the others.", ""], ["", s_long, "Good."]];
        for (int round = 0; round < 2; round++)
            foreach (int answer in new[] { 0, 1, 2, -1 })
            {
                if (answer >= 0 && answers[round][answer].Length == 0) continue;
                string what = $"{round} {answer}";
                s_sounds.Clear();
                both.Ask("Hestia", round == 0 ? "" : "Jones", s_texts[round * 3], answers[round], words[round]);
                Assert.True(both.Talks.Rescue.IsOpen);
                both.Compare(what);
                foreach (var hit in both.Talks.Rescue.Hits.ToArray())
                {
                    both.Point(hit.Part, hit.Index);
                    both.Compare($"{what}, mouse on {hit.Part}/{hit.Index}");
                }
                if (answer < 0) both.Click(EnbOwnWindow.CloseButton);
                else both.Click(EnbOwnDialogue.Reply, answer);
                Assert.Equal(answer, both.Dialog.GetAnswer());
                NextFixed.Is(what, s_sounds.ToArray());
                if (answer >= 0 && words[round][answer].Length > 0)
                {
                    Assert.True(both.Talks.Rescue.IsOpen);
                    both.Compare(what + ", the last word");
                    both.Click(EnbOwnWindow.CloseButton);
                }
                Assert.False(both.Talks.Rescue.IsOpen || both.Dialog.Open7C);
            }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheRightButtonHasTheSizeOfTheText() => With((rig, world, station) =>
    {
        using var both = new Both(rig, world, station, false);
        var chosen = new List<double>();
        both.Talks.TextSizeChosen = chosen.Add;
        both.Say("Hello.", (4, "Yes"));
        foreach (var (part, entry) in new[] { (EnbOwnWindow.Body, "Larger text"), (EnbOwnDialogue.Reply, "Larger text"), (EnbOwnWindow.CloseButton, "Smaller text"), (EnbOwnWindow.Body, "Default size"), (EnbOwnWindow.Body, "Smaller text") })
        {
            world.TalkActions.Clear();
            both.Click(part, 0, true);
            Assert.True(both.Desk.Menu.IsOpen);
            var here = both.Talks.Entries();
            NextFixed.Is(here.Select(static e => (e.Label, e.Enabled)));
            Assert.Equal(here.Select(static e => e.Label), both.Desk.Menu.Entries.Select(static e => e.Label));
            both.Desk.Menu.Shut();
            here.Single(e => e.Label == entry).Run!();
            both.Frames();
            both.Compare(entry);
            NextFixed.Is(both.Talks.TextSize);
            Assert.Equal(both.Talks.TextSize, chosen[^1]);
            Assert.Empty(world.TalkActions);
        }
        Assert.Equal([1.3, 1.5, 1.3, 1.15, 1], chosen);
        // Let go on another place it is no click.
        both.Point(EnbOwnDialogue.Reply);
        both.Put(2);
        both.Point(new EnbUiPoint(both.Talks.Talk.Bounds.X + 4, both.Talks.Talk.Bounds.Bottom - 4));
        both.Put(2, 0x1000);
        Assert.False(both.Desk.Menu.IsOpen);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothingAndNothingIsLeft() => With((rig, world, station) =>
    {
        using var both = new Both(rig, world, station, false);
        both.Say(s_texts[3], (4, "Yes"), (5, "No"));
        both.Come();
        both.Point(EnbOwnDialogue.Reply, 1);
        void Quiet()
        {
            both.Desk.Step();
            EnbOwnInterface.Draw(both.View);
            EnbPredictiveLodOptimizer.Clear(); // as each scene of the client does before it is drawn
        }

        for (int i = 0; i < 300; i++) Quiet();
        int layouts = both.Talks.Talk.Layouts;
        EnbAllocations.None(300, Quiet);
        Assert.Equal(layouts, both.Talks.Talk.Layouts);
        NextModernChatTests.NoFault();
        var used = new List<uint>();
        for (int i = 0; i < 100; i++)
        {
            both.Window.Do(-7);
            both.Frame();
            both.Frame();
            Assert.False(both.Talks.Talk.IsOpen);
            var packet = new EnbPacketTestFrame().Text("Hello.").Text("").Byte(1).Int(4).Text("Yes").Make(0x54);
            both.Window.Show((EnbTalkTreePacket*)packet);
            EnbPacket.Delete(packet);
            both.Frame();
            both.Frame();
            Assert.True(both.Talks.Talk.IsOpen && both.Talks.Talk.Elements.OfType<EnbOwnView>().Any());
            used.Add(EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
        }
        // The person plays idle movements by chance, and reads each when it first comes: how often that is no test can say. What a round leaves would grow with each, and no two would be the same.
        int quiet = 0, longest = 0;
        for (int i = 6; i < used.Count; i++) longest = Math.Max(longest, quiet = used[i] == used[i - 1] ? quiet + 1 : 0);
        Assert.True(longest >= 9, string.Join(' ', used.Select(u => (int)(u - used[5]))));
    });
}
