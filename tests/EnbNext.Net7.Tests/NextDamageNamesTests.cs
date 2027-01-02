using System.Numerics;
using System.Runtime.CompilerServices;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Placed = EnbNext.Net7.Tests.EnbTargetReticleTests.Placed;

namespace EnbNext.Net7.Tests;

/// <summary>In the Modern UI the damage the player takes rises at his own ship, with the name of who hit him under the first number (EnbWorldRenderer.DamageText).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextDamageNamesTests : EnbEffectPacketTestBase, IDisposable, IEnbDamageFeedback
{
    private const int Player = 1, Enemy = 5, Other = 6;
    private readonly EnbInterfaceTextTestSetup _texts = new();
    private readonly EnbNextLabels _labels = new() { IsModern = true, AttackerNames = true };
    private int _cockpit;

    private sealed class Ball : EnbRenderObjClass
    {
        public override int GetClassId() => 0x17;
        public override EnbRenderObjClass Clone() => new Ball();
    }

    public NextDamageNamesTests()
    {
        foreach (uint id in (uint[])[Player, Enemy, Other]) Add(id, new Ball());
        Client.MainView1354 = (EnbMainView)RuntimeHelpers.GetUninitializedObject(typeof(EnbMainView));
        Client.DamageFeedback = this;
        Client.OwnLabels = _labels;
        foreach (string name in new[] { "VictimDamageNormal", "VictimDamageCritical", "VictimDamagePlasma", "VictimDamageEMP", "VictimDamageChemical", "PlayerCriticalDamageHeader", "PlayerEMPHeader" })
        {
            var style = new EnbTextStyle();
            style.Name.AssignCString(EnbInterfaceTextTestSetup.Z(name));
            _texts.Manager.Styles.Set(name, style);
        }
    }

    void IDisposable.Dispose()
    {
        Dispose();
        _texts.Manager.ClearStyles();
        _texts.Dispose();
    }

    void IEnbDamageFeedback.QueueIncomingDamage(EnbInterfaceTextElementRenderObj text, EnbInterfaceTextElementRenderObj? header, int inflicted, bool emp)
    {
        _cockpit++;
        text.ReleaseRef();
        header?.ReleaseRef();
    }

    private void Hit(int source, int type = 0, int inflicted = 0, float damage = 57f, int victim = Player) => Run(0x64, new EnbPacketTestFrame().Float(damage, 0f).Int(type, inflicted, source, victim));

    private static EnbInterfaceTextElementRenderObj Shown(EnbEffectBase effect) => (EnbInterfaceTextElementRenderObj)((EnbRObjEffect)effect).RenderObject!;

    // What was made since the last time: the text, its style, where it hangs, how large it is.
    private (string Text, string Style, Vector2 At, float Size)[] Made()
    {
        var made = Client.Effects.Cast<EnbAttachedTextEffect>().Select(e =>
        {
            var shown = Shown(e);
            Assert.Equal((Client.FrameTime, 2000u, 0u, Vector3.Zero, Player), (e.StartTime, e.Duration, e.CycleTime, e.RadiusShift, (int)e.Source!.ObjectId));
            Assert.Equal((1, 320f, 240f), (shown.RefCount, shown.Field4DC, shown.Field4E0));
            return (System.Text.Encoding.Latin1.GetString(shown.Text.Text), System.Text.Encoding.ASCII.GetString(shown.Style.Name.Text), e.ScreenShift, shown.FontScale);
        }).ToArray();
        Client.Effects.Clear();
        return made;
    }

    private void Name(int id, string? name, byte type = 0)
    {
        var obj = Client.FindClientObjectByObjectId((uint)id)!;
        Assert.Equal(type, obj.ObjectType);
        if (name is not null) NextOwnWorld.Name(obj, name);
    }

    /// <summary>The shield's on the left, the reactor's on the right, the word above the number, in the colours of each kind; the cockpit gets nothing.</summary>
    [Fact]
    public void WhatHitsThePlayerRisesAtHisShip()
    {
        _labels.AttackerNames = false;
        foreach (var (type, inflicted, style, header, side) in new (int, int, string, string?, float)[]
        {
            (0, 0, "VictimDamageNormal", null, -.06f), (0, 3, "VictimDamageCritical", "PlayerCriticalDamageHeader", -.06f), (2, 0, "VictimDamagePlasma", null, -.06f), (5, 0, "VictimDamageChemical", null, -.06f),
            (4, 0, "VictimDamageEMP", "PlayerEMPHeader", .06f), (4, 3, "VictimDamageEMP", "PlayerCriticalDamageHeader", .06f),
        })
        {
            Hit(Enemy, type, inflicted);
            var made = Made();
            Assert.Equal(("57", style, new Vector2(side, .1f), 1f), made[0]);
            if (header is null) Assert.Single(made);
            else Assert.Equal((inflicted == 3 ? "Critical!" : "EMP", header, new Vector2(side, .2f), 1f), Assert.Single(made[1..]));
        }

        Assert.Equal(0, _cockpit);
        Assert.Empty(Lines);
        // His own hits are as ever.
        Run(0x64, new EnbPacketTestFrame().Float(5f, 0f).Int(0, 0, Player, Enemy));
        var hit = (EnbAttachedTextEffect)Assert.Single(Client.Effects);
        Assert.Equal((new Vector2(0, .1f), Enemy), (hit.ScreenShift, (int)hit.Source!.ObjectId));
    }

    /// <summary>Without the Modern UI, or without what the player changed, the cockpit has them as in retail.</summary>
    [Fact]
    public void InTheClassicInterfaceTheyRiseFromTheBars()
    {
        Name(Enemy, "Drone");
        _labels.IsModern = false;
        Hit(Enemy, 4, 3);
        Client.OwnLabels = null;
        Hit(Enemy);
        Assert.Equal(2, _cockpit);
        Assert.Empty(Client.Effects);
    }

    /// <summary>The name stands under the first number, smaller, in its colours; again only when none of his numbers is there any more.</summary>
    [Fact]
    public void TheNameOfWhoHitStandsUnderTheFirstNumber()
    {
        Name(Enemy, "Voltoi Scout");
        Name(Other, "Drone");
        Hit(Enemy, 4);
        var made = Made();
        Assert.Equal(["57", "EMP", "Voltoi Scout"], made.Select(m => m.Text));
        float high = _texts.Element("57").GetCharacterSize().Y;
        Assert.True(high is > 1 and < 100, high.ToString());
        var name = made[2];
        Assert.Equal(("VictimDamageEMP", .06f, .75f), (name.Style, name.At.X, name.Size));
        Assert.Equal(.1f - (high + .75f * high) / 2 / 240, name.At.Y, 1e-5f);

        // Two of them at the same time; each has his name once.
        Hit(Other);
        Assert.Equal(["57", "Drone"], Made().Select(m => m.Text));
        for (int i = 0; i < 5; i++)
        {
            Client.FrameTime += 1500;
            Hit(Enemy);
            Assert.Equal(["57"], Made().Select(m => m.Text));
        }

        // The other one's went long ago; his own last one is there until its two seconds are over.
        Hit(Other);
        Assert.Equal(["57", "Drone"], Made().Select(m => m.Text));
        Client.FrameTime += 1999;
        Hit(Enemy);
        Assert.Single(Made());
        Client.FrameTime += 2000;
        Hit(Enemy);
        Assert.Equal(["57", "Voltoi Scout"], Made().Select(m => m.Text));
    }

    [Fact]
    public void WhoHasNoNameHasHisNumberAlone()
    {
        Hit(Enemy);          // the server has told none
        Hit(77);             // not in the sector
        Name(Other, "  ");
        Hit(Other);
        Name(Player, "Me");
        Hit(Player);         // himself
        Assert.Equal(["57", "57", "57", "57"], Made().Select(m => m.Text));
        // The option off: none, but it is known who hit; on again it does not come in between.
        Name(Enemy, "Drone");
        Client.FrameTime += 5000;
        _labels.AttackerNames = false;
        Hit(Enemy);
        _labels.AttackerNames = true;
        Hit(Enemy);
        Assert.Equal(["57", "57"], Made().Select(m => m.Text));
        Client.FrameTime += 2000;
        Hit(Enemy);
        Assert.Equal(["57", "Drone"], Made().Select(m => m.Text));
    }

    [Fact]
    public void TheClockThatGoesOverIsNoMatter()
    {
        Name(Enemy, "Drone");
        Client.FrameTime = uint.MaxValue - 500;
        Hit(Enemy);
        Client.FrameTime += 300; // the end of the first one lies behind the turn of the clock
        Hit(Enemy);
        Client.FrameTime += 700;
        Hit(Enemy);
        Client.FrameTime += 2001;
        Hit(Enemy);
        int[] texts = [2, 1, 1, 2];
        Assert.Equal(texts.Sum(), Client.Effects.Count);
    }

    /// <summary>In the client itself: they stand at the ship, go with it, and leave nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void InTheClientTheyGoWithTheShip() => EnbInstalledInterfaceRig.With(rig =>
    {
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        try
        {
            client.IsLoading = false;
            client.SetMode(0);
            client.PlayerObjectId = client.ShipObjectId = 9;
            client.LocalPlayer.Initialize(9);
            var ship = new Placed(client, 1, 9, new Vector3(0, 0, -100), 5);
            client.AddGameObject(ship);
            var drone = new Placed(client, 0, 40, new Vector3(20, 0, -100), 5);
            client.AddGameObject(drone);
            NextOwnWorld.Name(drone, "Drone");
            client.OwnLabels = new() { IsModern = true, AttackerNames = true };
            // Each kind with its own style of the installation, the whole two seconds: the name stays smaller, right under its number, and goes with it.
            int seen = 0;
            foreach (int type in (int[])[0, 2, 4, 5])
            {
                var packet = new EnbPacketTestFrame().Float(57f, 0f).Int(type, 0, 40, 9).Make(0x64);
                Assert.True(packet->Vt->ProcessPacket(packet, client));
                EnbPacket.Delete(packet);
                for (int step = 0; step < 18; step++)
                {
                    EnbSClientSequenceTests.Run(client, rig, 100 / 16);
                    client.ProcessEffects();
                    var shown = Enumerable.Range(1, 200).Select(i => client.FindLiveEffectById((uint)i)).OfType<EnbAttachedTextEffect>().Where(e => e.RenderObject is not null).Select(Shown).ToArray();
                    Assert.Equal(type == 4 ? 3 : 2, shown.Length);
                    var number = shown.Single(s => s.Text.Text.SequenceEqual("57"u8));
                    var name = shown.Single(s => s.Text.Text.SequenceEqual("Drone"u8));
                    string at = $"type {type}, step {step}: {number.Field2F4} {number.Position47C} {number.Transform.M24} {number.GetCharacterSize()} / {name.Field2F4} {name.Position47C} {name.Transform.M24} {name.GetCharacterSize()}";
                    Assert.False(number.IsHidden() || name.IsHidden(), at);
                    Assert.True(ReferenceEquals(number.PeekScene(), client.MainView1354!.NumbersUnderWindows) && ReferenceEquals(name.PeekScene(), client.MainView1354.NumbersUnderWindows), at);
                    Assert.True(name.Field2F4 == number.Field2F4 && MathF.Abs(name.FontScale - number.FontScale * .75f) < 1e-3f, at);
                    Assert.True(MathF.Abs(name.Position47C.Y - number.Position47C.Y) < 1e-3f, at);
                    // Each stands in the picture; the word .1 of its half over the number, and as much more as its style says.
                    Assert.All(shown, s => Assert.True(MathF.Abs(s.Transform.M24 + s.Position47C.Y) < 1, at));
                    if (type == 4)
                    {
                        var word = shown.Single(s => s.Text.Text.SequenceEqual("EMP"u8));
                        Assert.True(word.Style.F38 > 0 && MathF.Abs(word.Transform.M24 - number.Transform.M24 - .1f) < 1e-3f && word.Position47C.Y - word.Style.F38 is > 0 and < .2f, at); // it rises more slowly
                    }

                    seen++;
                }

                EnbSClientSequenceTests.Run(client, rig, 60);
                client.ProcessEffects();
            }

            Assert.Equal(72, seen);

            // The own hit lies there too. Another look while a number is there: that one stays, and the next goes where the look has it.
            var view = client.MainView1354!;
            Assert.NotSame(view.Scene24, view.NumbersUnderWindows);
            Assert.True(view.NumbersUnderWindows.RenderList.IsEmpty);
            List<IEnbSceneClass?> Scenes() => [.. Enumerable.Range(1, 400).Select(i => client.FindLiveEffectById((uint)i)).OfType<EnbAttachedTextEffect>().Select(e => e.RenderObject?.PeekScene())];
            void Hit()
            {
                var packet = new EnbPacketTestFrame().Float(57f, 0f).Int(0, 0, 9, 40).Make(0x64);
                Assert.True(packet->Vt->ProcessPacket(packet, client));
                EnbPacket.Delete(packet);
                EnbSClientSequenceTests.Run(client, rig, 2);
                client.ProcessEffects();
            }

            Hit();
            Assert.Equal([view.NumbersUnderWindows], Scenes());
            client.OwnLabels.IsModern = false;
            Hit();
            Assert.Equal(new HashSet<IEnbSceneClass?> { view.NumbersUnderWindows, view.Scene24 }, [.. Scenes()]);
            client.OwnLabels.IsModern = true;
            EnbSClientSequenceTests.Run(client, rig, 2300 / 16);
            client.ProcessEffects();
            Assert.Empty(Scenes());
            Assert.True(view.NumbersUnderWindows.RenderList.IsEmpty);
            EnbNext.RetailRender.Tests.EnbAllocations.None(50, view.DrawUnderWindows);
            int handles = 0;
            for (int round = 0; round < 6; round++)
            {
                var packet = new EnbPacketTestFrame().Float(57f, 0f).Int(0, 3, 40, 9).Make(0x64);
                Assert.True(packet->Vt->ProcessPacket(packet, client));
                EnbPacket.Delete(packet);
                client.ProcessEffects();
                Assert.True(EnbManagedHandles.Live > handles);
                EnbSClientSequenceTests.Run(client, rig, 2300 / 16);
                client.ProcessEffects();
                if (round == 2) handles = EnbManagedHandles.Live;
                else if (round > 2) Assert.Equal((round, handles), (round, EnbManagedHandles.Live));
                else handles = 0;
            }
        }
        finally { EnbSClientSequenceTests.End(client); }
    });
}
