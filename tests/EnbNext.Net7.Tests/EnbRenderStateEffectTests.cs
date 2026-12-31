using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Class 11 RenderStateEffect (006EC7D0 / 006F0200, vtable 00B002D0: vt+8 006F0380, vt+0x18 006F03C0) and the RSL
/// render object's state actions 00460810, 00460780, 004605A0, 004605E0, 00460850 with 0045A720.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRenderStateEffectTests
{
    private sealed class Client : IEnbGameObjectClient
    {
        public EnbClientGameObject? FindObject(uint id) => null;
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public uint Time10BC { get; init; } = 1234;
        public float ZMin10D4 { get; init; } = -1000f;
        public float ZMax10D8 { get; init; } = 1000f;
        public float XMin10DC { get; init; } = -1000f;
        public float YMin10E0 { get; init; } = -1000f;
        public float XMax10E4 { get; init; } = 1000f;
        public float YMax10E8 { get; init; } = 1000f;
    }

    /// <summary>A state that writes each slot the actions reach into a shared log; vt+0x14 / vt+0x18 set / clear
    /// RS_ENABLED.</summary>
    private sealed class LogState(int id, uint flags, List<string> log) : EnbRenderStateClass(null, id, -1, flags)
    {
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { Flags |= RsEnabled; log.Add("A" + Id); }
        public override void Deactivate(EnbRslRenderObjClass host) { Flags &= ~RsEnabled; log.Add("D" + Id); }
        public override void FadeOut(float time) => log.Add("out " + time);
        public override void FadeIn(float time) => log.Add("in " + time);
        public override void TriggerNext() => log.Add("next" + Id);
    }

    private static EnbIniClass Load(string text)
    {
        var ini = new EnbIniClass();
        ini.LoadFile(new EnbIniTestDocs.TextFiles(text), "effect.ini");
        return ini;
    }

    private static EnbRenderStateEffect Create(string text) =>
        EnbRenderStateEffect.CreateFromDefinition(Load(text), "EFFECT-70\0"u8, 5, 10, 1000, 0, null);

    /// <summary>A source whose render object is an RSL host with one state of id 6.</summary>
    private static (EnbClientGameObject Source, EnbRslRenderObjClass Host, LogState State) Rsl(uint stateFlags, List<string> log)
    {
        var host = new EnbRslRenderObjClass(0);
        var state = new LogState(6, stateFlags, log) { Owner = host.States };
        host.States.StateHead = state;
        var go = new EnbClientGameObject { Client = new Client() };
        using (EnbTestJets.Make()) go.SetRenderObj(host, 7, 1f);
        return (go, host, state);
    }

    private static List<string> Run(string ini, uint stateFlags, out EnbRslRenderObjClass host)
    {
        var log = new List<string>();
        var (go, h, _) = Rsl(stateFlags, log);
        host = h;
        int refs = h.RefCount;
        var e = Create(ini);
        e.Source = go;
        e.Activate();
        Assert.Equal(refs, h.RefCount);
        return log;
    }

    [Fact]
    public void TheFactoryReadsItsFourEntries()
    {
        var e = Create("[EFFECT-70]\nEffectClass=RenderStateEffect\nRenderStateID=6\nActionType=Ramp\nActionTime=0.25\nForceReactivate=1\n");
        Assert.Equal((6, 3, 250f), (e.RenderStateId, e.ActionType, e.ActionTime));
        Assert.Equal(0x200u, e.Flags & 0x200u);
        Assert.Equal((5u, 10u, 1000u), (e.Id, e.StartTime, e.Duration));

        e = Create("[EFFECT-70]\nEffectClass=RenderStateEffect\n");
        Assert.Equal((-1, -1, 1000f), (e.RenderStateId, e.ActionType, e.ActionTime));
        Assert.Equal(0u, e.Flags & 0x200u);

        // 0.0015f * 1000.0f rounds to 1.5f; __ftol truncates to 1.
        e = Create("[EFFECT-70]\nActionTime=0.0015\nActionType=ActivateNextStateOnce\n");
        Assert.Equal((4, 1f), (e.ActionType, e.ActionTime));
    }

    [Fact]
    public void ActivateReactivatesAnEnabledStateOnlyWhenForced()
    {
        Assert.Equal(["D6", "A6"], Run("[EFFECT-70]\nRenderStateID=6\nActionType=Activate\nForceReactivate=1\n", 0x10, out var host));
        Assert.True(host.StateShown);
        Assert.Empty(Run("[EFFECT-70]\nRenderStateID=6\nActionType=Activate\n", 0x10, out _));
        Assert.Equal(["A6"], Run("[EFFECT-70]\nRenderStateID=6\nActionType=Activate\n", 0, out _));
    }

    [Fact]
    public void TheOtherActionsReachTheirStateSlots()
    {
        Assert.Equal(["D6"], Run("[EFFECT-70]\nRenderStateID=6\nActionType=Deactivate\n", 0x10, out var host));
        Assert.True(host.StateShown);
        Assert.Equal(["out 500"], Run("[EFFECT-70]\nRenderStateID=6\nActionType=Linger\nActionTime=0.5\n", 0x10, out _));
        // Ramp: a disabled state that is not current is switched on (00460440), then faded in.
        Assert.Equal(["A6", "in 500"], Run("[EFFECT-70]\nRenderStateID=6\nActionType=Ramp\nActionTime=0.5\n", 0, out _));
        Assert.Equal(["D6", "A6", "in 1000"], Run("[EFFECT-70]\nRenderStateID=6\nActionType=Ramp\nForceReactivate=1\n", 0x10, out _));
        Assert.Equal(["next6"], Run("[EFFECT-70]\nRenderStateID=6\nActionType=ActivateNextStateOnce\n", 0, out _));
    }

    [Fact]
    public void NothingHappensWithoutAnIdAKnownActionOrAnRslObject()
    {
        Assert.Empty(Run("[EFFECT-70]\nActionType=Deactivate\n", 0x10, out _));
        Assert.Empty(Run("[EFFECT-70]\nRenderStateID=6\n", 0x10, out _));
        Assert.Empty(Run("[EFFECT-70]\nRenderStateID=9\nActionType=Linger\n", 0x10, out _));

        var go = new EnbClientGameObject { Client = new Client() };
        using (EnbTestJets.Make()) go.SetRenderObj(new EnbNullRenderObjClass("NULL"), 7, 1f);
        var e = Create("[EFFECT-70]\nRenderStateID=6\nActionType=Deactivate\n");
        e.Source = go;
        e.Activate();
    }

    [Fact]
    public void ThePositionIsTheSourceTranslation()
    {
        var e = Create("[EFFECT-70]\n");
        e.SetSourceTransform(new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 4f, M24 = 5f, M34 = 6f });
        Assert.Equal(new System.Numerics.Vector3(4f, 5f, 6f), e.GetPosition());
    }
}
