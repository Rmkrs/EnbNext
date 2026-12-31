using System.Numerics;
using System.Runtime.CompilerServices;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What the damage packet does, and the text that hangs on an object.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbEffectPacketTests : EnbEffectPacketTestBase, IDisposable, IEnbDamageFeedback
{
    private const int Player = 1, Enemy = 5, Other = 6;
    private readonly EnbInterfaceTextTestSetup _texts = new();
    private readonly EnbClientGameObject _enemy;
    private (string Text, string? Header, int Inflicted, bool Emp)? _taken;
    private EnbInterfaceTextElementRenderObj?[] _kept = [];

    private sealed class Ball : EnbRenderObjClass
    {
        public override int GetClassId() => 0x17;
        public override EnbRenderObjClass Clone() => new Ball();
    }

    private sealed class Scene : IEnbSceneClass
    {
        public readonly List<EnbRenderObjClass> Objects = [];
        public int References = 1;
        public void AddRef() => References++;
        public void ReleaseRef() => References--;
        public void AddRenderObject(EnbRenderObjClass obj) { if (!Objects.Contains(obj)) Objects.Add(obj); }
        public void RemoveRenderObject(EnbRenderObjClass obj) => Objects.Remove(obj);
        public void Register(object obj, int type) { }
        public void Unregister(object obj, int type) { }
        public float ComputePointVisibility(ref EnbRenderInfoClass rinfo, Vector3 point) => 1f;
    }

    public EnbEffectPacketTests()
    {
        Add(Player, new Ball());
        _enemy = Add(Enemy, new Ball());
        _enemy.SetRadius(4);
        Add(Other, new Ball());
        Client.MainView1354 = (EnbMainView)RuntimeHelpers.GetUninitializedObject(typeof(EnbMainView));
        Client.DamageFeedback = this;
    }

    void IDisposable.Dispose()
    {
        Dispose();
        _texts.Manager.ClearStyles();
        _texts.Dispose();
    }

    void IEnbDamageFeedback.QueueIncomingDamage(EnbInterfaceTextElementRenderObj text, EnbInterfaceTextElementRenderObj? header, int inflicted, bool emp)
    {
        _taken = (Text(text), header is null ? null : Text(header), inflicted, emp);
        Assert.True(text.RefCount == 1 && header is null or { RefCount: 1 });
        _kept = [text, header];
    }

    private static string Text(EnbInterfaceTextElementRenderObj text) => System.Text.Encoding.ASCII.GetString(text.Text.Text);

    private static string Style(EnbInterfaceTextElementRenderObj text) => System.Text.Encoding.ASCII.GetString(text.Style.Name.Text);

    // The name of a style is its own first field, so an element tells which it got.
    private void Styles()
    {
        foreach (string name in new[] { "VictimDamageNormal", "VictimDamageCritical", "VictimDamagePlasma", "VictimDamageEMP", "VictimDamageChemical", "VictimCriticalDamageHeader", "VictimEMPHeader" })
        {
            var style = new EnbTextStyle();
            style.Name.AssignCString(EnbInterfaceTextTestSetup.Z(name));
            _texts.Manager.Styles.Set(name, style);
        }
    }

    private static EnbPacketTestFrame Damage(float damage, float modifier, int type, int inflicted, int source, int victim)
        => new EnbPacketTestFrame().Float(damage, modifier).Int(type, inflicted, source, victim);

    [Theory]
    [InlineData(12.4f, 0f, "12")]
    [InlineData(12.5f, 0.9f, "13")]
    [InlineData(100f, 7.9f, "100 (+7)")]
    [InlineData(100f, -7.9f, "100 (-7)")]
    [InlineData(-3f, 1f, "-2 (+1)")]
    [InlineData(float.NaN, 0f, "0")]
    [InlineData(1e30f, -2e9f, "0 (-2000000000)")]
    public void TheNumberIsRoundedAndTheModifierCut(float damage, float modifier, string text)
    {
        Run(0x64, Damage(damage, modifier, 0, 0, Enemy, Player));
        Assert.Equal((text, null, 0, false), _taken);
        Assert.Empty(Client.Effects);
        Assert.Empty(Lines);
    }

    [Theory]
    [InlineData(0, 3, "Critical!", false)]
    [InlineData(4, 0, "EMP", true)]
    [InlineData(4, 3, "Critical!", true)]
    [InlineData(4, 2, "EMP", true)]
    [InlineData(2, 1, null, false)]
    [InlineData(0, 4, null, false)]                  // critical is 3 and nothing else
    [InlineData(4, 4, "EMP", true)]
    public void WhatHitsThePlayerGoesToTheCockpit(int type, int inflicted, string? header, bool emp)
    {
        Run(0x64, Damage(5, 0, type, inflicted, Player, Player));
        Assert.Equal(("5", header, inflicted, emp), _taken);
        Assert.All(_kept, static text => Assert.True(text is null or { RefCount: 1 }));       // the cockpit has them now
        foreach (var text in _kept) text?.ReleaseRef();
        Assert.Empty(Client.Effects);
    }

    [Theory]
    [InlineData(0, 0, "VictimDamageNormal", null)]
    [InlineData(0, 3, "VictimDamageCritical", "VictimCriticalDamageHeader")]
    [InlineData(1, 3, "VictimDamageCritical", "VictimCriticalDamageHeader")]
    [InlineData(3, 3, "VictimDamageCritical", "VictimCriticalDamageHeader")]
    [InlineData(3, 2, "VictimDamageNormal", null)]
    [InlineData(3, 4, "VictimDamageNormal", null)]
    [InlineData(2, 3, "VictimDamagePlasma", "VictimCriticalDamageHeader")]
    [InlineData(4, 0, "VictimDamageEMP", "VictimEMPHeader")]
    [InlineData(5, 0, "VictimDamageChemical", null)]
    [InlineData(6, 3, "VictimDamageNormal", "VictimCriticalDamageHeader")]
    [InlineData(-1, 0, "VictimDamageNormal", null)]
    public void EachKindHasItsStyle(int type, int inflicted, string style, string? header)
    {
        Styles();
        Run(0x64, Damage(5, 0, type, inflicted, Player, Enemy));
        Assert.Equal(header is null ? [style] : new[] { style, header }, Client.Effects.Select(e => Style((EnbInterfaceTextElementRenderObj)((EnbRObjEffect)e).RenderObject!)));
    }

    [Fact]
    public void WhatThePlayerHitsHangsOnTheVictim()
    {
        Run(0x64, Damage(5, 0, 0, 3, Player, Enemy));
        Assert.Null(_taken);
        Assert.Equal(2, Client.Effects.Count);
        foreach (var (effect, up, text) in new[] { ((EnbAttachedTextEffect)Client.Effects[0], 0.1f, "5"), ((EnbAttachedTextEffect)Client.Effects[1], 0.2f, "Critical!") })
        {
            Assert.Equal((1000u, 2000u, 0u, new Vector2(0, up), Vector3.Zero, 0x80u), (effect.StartTime, effect.Duration, effect.CycleTime, effect.ScreenShift, effect.RadiusShift, effect.Flags));
            Assert.Same(_enemy, effect.Source);
            var shown = (EnbInterfaceTextElementRenderObj)effect.RenderObject!;
            Assert.Equal((text, 1, 320f, 240f), (Text(shown), shown.RefCount, shown.Field4DC, shown.Field4E0));
        }
        Assert.Equal((1u, 2u), (Client.Effects[0].Id, Client.Effects[1].Id));
    }

    [Fact]
    public void DamageAmongOthersOrWithoutACockpitLeavesNothing()
    {
        int counted = _texts.Font.RefCount;
        Run(0x64, Damage(5, 0, 4, 3, Enemy, Other));
        Client.DamageFeedback = null;
        Run(0x64, Damage(5, 0, 4, 3, Enemy, Player));
        Assert.Empty(Client.Effects);
        Assert.Null(_taken);
        Assert.Empty(Lines);
        Assert.Equal(counted, _texts.Font.RefCount);         // each text counts its font
    }

    [Fact]
    public void WithoutAPlayerOrAMainViewItIsReported()
    {
        Client.MainView1354 = null;
        Run(0x64, Damage(5, 0, 0, 0, Player, Enemy));
        Assert.Equal([0x6BF], Lines);
        Lines.Clear();
        Client.PlayerObjectId = 77;
        Run(0x64, Damage(5, 0, 0, 0, Player, Enemy));
        Assert.Equal([0x6B4], Lines);
        Assert.Empty(Client.Effects);
    }

    private sealed class Marker(EnbAttachedTextEffect effect) : EnbRenderObjClass
    {
        public override int GetClassId() => 0x17;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override void SetTransform(in EnbMatrix3D m) => effect.Flags |= 0x1E00;
    }

    /// <summary>006EF51B: AND AH,F1. The base constructor starts with 0, so only what sets the flags between the two shows it: here the object that gets its place there.</summary>
    [Fact]
    public void TheTextIsNotScaledNorInFrontNorTurned()
    {
        var effect = (EnbAttachedTextEffect)RuntimeHelpers.GetUninitializedObject(typeof(EnbAttachedTextEffect));
        var marker = new Marker(effect);
        typeof(EnbAttachedTextEffect).GetConstructors().Single().Invoke(effect, [Client, 9u, 1000u, 2000u, 0u, marker, Vector2.Zero, Vector3.Zero]);
        Assert.Same(marker, effect.RenderObject);
        Assert.Equal(0x1080u, effect.Flags);
    }

    /// <summary>It goes into the scene twice (006EF660) and out once: what was made for it is gone with it. In the installed letters: <see cref="EnbAttachedTextEffectTests"/>.</summary>
    [Fact]
    public unsafe void AHitThatWasShownLeavesNothing()
    {
        var scene = new EnbSimpleSceneClass();
        var camera = new EnbCameraClass();
        var heap = EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator();
        Place(Enemy, 0, 0, -100);
        List<(long Blocks, int Handles)> left = [];
        for (int i = 0; i < 15; i++)
        {
            var before = (heap->GetUsedBlocks(), EnbNext.RetailMath.EnbManagedHandles.Live);
            Run(0x64, Damage(5, 0, 0, 3, Player, Enemy));
            var shown = Client.Effects.Select(e => (EnbAttachedTextEffect)e).ToArray();
            Assert.Equal(2, shown.Length);
            var texts = shown.Select(e => e.RenderObject!).ToArray();
            foreach (var effect in shown)
            {
                effect.SetScene(scene);
                effect.SetCamera(camera);
                effect.Activate();
                effect.Update();
                Assert.Equal(2, effect.RenderObject!.RefCount); // the effect and the scene
            }
            Assert.False(scene.RenderList.IsEmpty);
            foreach (var effect in shown)
            {
                effect.Deactivate();
                effect.Delete();
            }
            Client.Effects.Clear();
            Assert.True(scene.RenderList.IsEmpty);
            Assert.All(texts, text => Assert.True(text.Freed));
            left.Add(((long)heap->GetUsedBlocks() - before.Item1, EnbNext.RetailMath.EnbManagedHandles.Live - before.Item2));
        }
        // Other tests use the heap at the same time, so the middle one of many rounds counts.
        Assert.Equal((0L, 0), (left.Select(l => l.Blocks).Order().ElementAt(7), left.Select(l => l.Handles).Order().ElementAt(7)));
        scene.ReleaseRef();
    }

    /// <summary>In the client itself: the number and the word lie over the interface, with the camera of space (00738E5F to 00738E78 and 00738F38 to 00738F51); in the scene of space nobody would see them.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void TheTextsLieOverTheInterface() => EnbInstalledInterfaceRig.With(rig =>
    {
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        try
        {
            client.IsLoading = false;
            client.SetMode(0);
            client.PlayerObjectId = client.ShipObjectId = 9;
            client.LocalPlayer.Initialize(9);
            client.AddGameObject(new EnbTargetReticleTests.Placed(client, 1, 9, Vector3.Zero, 5));
            client.AddGameObject(new EnbTargetReticleTests.Placed(client, 0, 40, new Vector3(20, 0, -100), 5));
            var packet = new EnbPacketTestFrame().Float(57f, 0f).Int(0, 3, 9, 40).Make(0x64);
            Assert.True(packet->Vt->ProcessPacket(packet, client));
            EnbNext.Net7.Retail.EnbPacket.Delete(packet);
            EnbSClientSequenceTests.Run(client, rig, 2);
            client.ProcessEffects();
            var shown = Enumerable.Range(1, 200).Select(i => client.FindLiveEffectById((uint)i)).OfType<EnbAttachedTextEffect>().ToArray();
            Assert.Equal(2, shown.Length);
            var view = client.MainView1354!;
            Assert.NotNull(view.Scene24);
            Assert.All(shown, e => Assert.True(ReferenceEquals(e.RenderObject!.PeekScene(), view.Scene24) && ReferenceEquals(e.Camera, view.GetCamera())));
        }
        finally { EnbSClientSequenceTests.End(client); }
    });

    private void Place(int id, float x, float y, float z) => Run(0x40, new EnbPacketTestFrame().Int(id).Float(x, y, z, 0, 0, 0.70710677f, 0.70710677f));        // turned: the text is not

    [Fact]
    public void TheTextStandsWhereTheObjectIsSeen()
    {
        var text = _texts.Element("7");
        var effect = new EnbAttachedTextEffect(Client, 9, 1000, 2000, 0, text, new Vector2(0.25f, 0.5f), new Vector3(1, 0.5f, -2));
        var scene = new Scene();
        var camera = new EnbCameraClass();
        effect.SetScene(scene);
        effect.SetCamera(camera);
        Place(Enemy, 3, 2, -92);
        effect.SetSourceObjectId(Enemy);
        effect.Activate();
        Assert.Equal([text], scene.Objects);
        Assert.Equal(new Vector3(7, 4, -100), effect.GetPosition());             // radius 4
        for (int i = 0; i < 2; i++)
        {
            effect.Update();
            Assert.Equal(new Vector3(7, 4, -100), effect.GetPosition());         // read again, not added up
        }
        Assert.Equal(0, camera.ProjectWorld(out var seen, new Vector3(7, 4, -100)));
        text.ValidateTransform();
        Assert.Equal(new Vector3(seen.X + 0.25f, seen.Y + 0.5f, 0), new Vector3(text.Transform.M14, text.Transform.M24, text.Transform.M34));
        Assert.Equal((1f, 1f, 1f), (text.Transform.M11, text.Transform.M22, text.Transform.M33));
        Assert.False(text.IsHidden());

        Place(Enemy, 0, 0, 100);         // behind the camera
        effect.Update();
        Assert.True(text.IsHidden());
        Place(Enemy, 0, 0, -100);
        effect.Update();
        Assert.False(text.IsHidden());

        effect.Flags &= ~0x80u;                         // it stays where it was
        Place(Enemy, 50, 0, -100);
        var before = effect.GetPosition();
        effect.Update();
        Assert.Equal(before, effect.GetPosition());

        effect.Deactivate();
        Assert.Empty(scene.Objects);
        effect.SetCamera(null);
        Lines.Clear();
        effect.Update();
        Assert.Equal([0x5E, 0xA1], Lines);
        effect.Delete();
        Assert.Equal((1, 1), (scene.References, text.RefCount));
        text.ReleaseRef();
    }
}
