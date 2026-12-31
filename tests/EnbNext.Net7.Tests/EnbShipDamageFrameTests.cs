using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the frame shows of a ship's damage, 006FE1E0, 008117D0, 00812210, 00812080, 009D0000.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbShipDamageFrameTests : IDisposable
{
    private const string Blood = "[3]\nBloodType=7\n[Blood7]\nScale=2\nSound=splat\nLoopingSound=drip\nLevel0=mobdam_a\nLevel1=mobdam_b\n[Blood0]\nLevel0=mobdam_c\n[Blood1]\nHue=0\n";
    private readonly IDisposable _jets;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files, _savedEffectFiles = EnbEffectFactory.FileFactory;
    private readonly EnbReadFiles _read = new();
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbIniClass _savedBlood = EnbShipUtils.BloodIni;
    private readonly Func<ReadOnlySpan<byte>, EnbMatrix3D, int, float, IEnbRslSound?> _savedCreate = EnbRslSoundSystem.Create;
    private readonly (Action<uint, uint, int>?, Action<uint, uint, int>?) _savedReports = (EnbClientGameObject.ReportFailIfTriggered, EnbClientGameObject.ReportAssertionFailure);
    private readonly List<(uint Text, int Line)> _reports = [];
    private readonly List<string> _log = [];
    private readonly World _client;

    public EnbShipDamageFrameTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) => _reports.Add((text.Address, line));
        EnbClientGameObject.ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;
        EnbClientGameObject.ReportAssertionFailure = EnbRetailReport.ReportAssertionFailure;
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        _jets = EnbTestJets.Make();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Blood);
        EnbShipUtils.BloodIni = default;
        var assets = new EnbGameAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
        foreach (string name in new[] { "mobdam_a", "mobdam_b", "mobdam_c", "mobdamred1", "d4m02_01", "d4m03_01", "d4m_elec01", "d4m_elec02", "d4m_fire01", "d4m_fire02", "d4m_smoke01" })
            assets.AddPrototype(new Proto(name, () => new Leaf(name)));
        EnbW3DAssetManager.Instance = assets;
        EnbRslSoundSystem.Create = (name, at, mode, volume) =>
        {
            _log.Add($"make {Encoding.Latin1.GetString(name)} {mode} {volume:0.0} at {at.M14}");
            return null;
        };
        _client = new World(_log) { FrameTime = 1000, PlayerObjectId = 9 };
    }

    public void Dispose()
    {
        _client.Destroy();
        (EnbClientGameObject.ReportFailIfTriggered, EnbClientGameObject.ReportAssertionFailure) = _savedReports;
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        _jets.Dispose();
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
        EnbEffectFactory.FileFactory = _savedEffectFiles;
        EnbShipUtils.BloodIni = _savedBlood;
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRslSoundSystem.Create = _savedCreate;
    }

    private sealed class World(List<string> log) : EnbClientBase, IEnbGameObjectFrameClient
    {
        public bool CameraRunsEngine => false;
        public bool CameraFollows => false;
        public EnbProjectedDecalManager? DecalManager { get; } = new(EnbRetailIniDocument.Parse(""), EnbW3DAssetManager.Instance!);
        public readonly Dictionary<uint, EnbEffectBase> Effects = [];
        private uint _nextEffect;
        public int Mode { get; set; }
        public uint TakeOwnEffectId() => --_nextEffect;
        public void AddChatMessage(int kind, ReadOnlySpan<byte> text, bool plain) { }
        public void QueueCameraEvent(int cameraEvent) { }
        public void AddEffect(EnbEffectBase effect)
        {
            Effects.Add(effect.Id, effect);
            log.Add($"effect {(int)effect.Id} {Encoding.Latin1.GetString(effect.Sfx.Span)} on {(effect as EnbEffectSourceObjectBase)?.Source?.ObjectId}");
        }
        public override EnbEffectBase? FindLiveEffectById(uint id) => Effects.GetValueOrDefault(id);
    }

    private sealed class Proto(string name, Func<EnbRenderObjClass> create) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Create() => create();
        public override void Destroy() { }
    }

    // Of no class the variants know, so that only its scale changes.
    private sealed class Leaf(string name, float scale = 1f, params EnbRenderObjClass[] parts) : EnbRenderObjClass
    {
        public float Size = scale;
        public override string? GetName() => name;
        public override int GetClassId() => 0x7777;
        public override EnbRenderObjClass Clone() => new Leaf(name, Size, parts);
        public override void Scale(float by) => Size *= by;
        public override int GetNumSubObjects() => parts.Length;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            parts[index].AddRef();
            return parts[index];
        }
    }

    private sealed class Model(float radius, params string[] bones) : EnbRenderObjClass
    {
        private EnbSphereClass _sphere = new() { Radius = radius };
        public readonly List<(EnbRenderObjClass Obj, int Bone)> OnBones = [];
        public Action? Validated;
        public override void ValidateTransform() => Validated?.Invoke();
        public override int GetClassId() => 0x7778;
        public override EnbRenderObjClass Clone() => new Model(_sphere.Radius, bones);
        public override ref readonly EnbSphereClass GetBoundingSphere() => ref _sphere;
        public override int GetNumBones() => bones.Length;
        public override string? GetBoneName(int index) => bones[index];
        public override int GetNumSubObjectsOnBone(int bone) => OnBones.Count(e => e.Bone == bone);
        public override EnbRenderObjClass? GetSubObjectOnBone(int index, int bone)
        {
            var obj = OnBones.Where(e => e.Bone == bone).Select(e => e.Obj).ElementAtOrDefault(index);
            obj?.AddRef();
            return obj;
        }
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone)
        {
            obj.AddRef();
            OnBones.Add((obj, bone));
            return true;
        }
        public override int RemoveSubObject(EnbRenderObjClass obj)
        {
            int i = OnBones.FindIndex(e => ReferenceEquals(e.Obj, obj));
            if (i < 0) return 0;
            OnBones.RemoveAt(i);
            obj.ReleaseRef();
            return 1;
        }
        public string Shown => string.Join(' ', OnBones.Select(e => $"{e.Obj.GetName()}@{e.Bone}"));
    }

    private static Model NewModel(float radius = 0.5f) => new(radius, "b0", "b1", "b2", "b3", "b4", "b5");

    private EnbClientGameObject Add(uint id, byte type, EnbRenderObjClass robj)
    {
        var obj = EnbClientGameObject.Create(_client, type, id);
        obj.SetRenderObj(robj, 3, 1f);
        robj.ReleaseRef();
        _client.AddGameObject(obj);
        return obj;
    }

    private static void Set<T>(EnbAuxDataValue<T>* value, T to) where T : unmanaged
    {
        value->Value = to;
        value->Property.State = 1;
    }

    private static void Hull(EnbClientGameObject obj, float points, float most = 100f)
    {
        var ship = (EnbShipAuxData*)obj.AuxDataTree;
        Set(&ship->HullPoints, points);
        Set(&ship->MaxHullPoints, most);
    }

    private static void Quadrants(EnbClientGameObject obj, params float[] left)
    {
        var array = &((EnbShipAuxData*)obj.AuxDataTree)->VisibleQuadrantDamagePercent;
        array->Property.State = 1;
        for (int i = 0; i < left.Length; i++) ((EnbAuxDataValue<float>*)array->Begin[i])->Value = left[i];
    }

    private static int[] Levels(EnbClientGameObject obj) => [obj.DamageLevels[0], obj.DamageLevels[1], obj.DamageLevels[2], obj.DamageLevels[3], obj.TractorLevel];

    [Theory]
    [InlineData(100f, 100f, 1)]
    [InlineData(150f, 100f, 1)]
    [InlineData(99.99f, 100f, 2)]
    [InlineData(75.1f, 100f, 2)]
    [InlineData(75f, 100f, 3)]
    [InlineData(50.1f, 100f, 3)]
    [InlineData(50f, 100f, 4)]
    [InlineData(0f, 100f, 4)]
    [InlineData(-5f, 100f, 4)]
    [InlineData(float.NaN, 100f, 4)]
    [InlineData(5f, 0f, 1)]
    [InlineData(0f, 0f, 1)]
    [InlineData(5f, float.NaN, 1)]
    public void TheHullGivesTheLevelOfTheWhole(float points, float most, int level)
    {
        var obj = Add(9, 1, NewModel());
        Hull(obj, points, most);
        obj.Process();
        Assert.Equal([1, 1, 1, 1, level], Levels(obj));
        // A number that is not known counts as no damage.
        ((EnbShipAuxData*)obj.AuxDataTree)->HullPoints.Property.State = 0;
        obj.Process();
        Assert.Equal(1, obj.TractorLevel);
    }

    [Fact]
    public void TheQuadrantsOfAPlayersShipShowOnItsParts()
    {
        var model = new Model(1f, "part0q0", "part0q1", "part0q2", "part0q3", "tractor");
        var obj = Add(9, 1, model);
        Quadrants(obj, 1f, 0.9f, 0.6f, 0.1f);
        Hull(obj, 90f);
        obj.Process();
        Assert.Equal([1, 2, 3, 4, 2], Levels(obj));
        Assert.Equal("d4m03_01@1 d4m_elec02@2 d4m_fire01@3 d4m_smoke01@4", model.Shown);
        // No change: nothing is made anew.
        var before = model.OnBones.ToArray();
        obj.Process();
        Assert.Equal(before, model.OnBones);
        // One part only.
        Quadrants(obj, 1f, 1f, 0.6f, float.NaN);
        obj.Process();
        Assert.Equal([1, 1, 3, 4, 2], Levels(obj));
        Assert.Equal("d4m_elec02@2 d4m_fire01@3 d4m_smoke01@4", model.Shown);
        // Quadrants that are not known count as whole.
        ((EnbShipAuxData*)obj.AuxDataTree)->VisibleQuadrantDamagePercent.Property.State = 0;
        obj.Process();
        Assert.Equal([1, 1, 1, 1, 2], Levels(obj));
        Assert.Empty(_reports);
    }

    [Fact]
    public void OnlyShipsShowDamage()
    {
        foreach (byte type in new byte[] { 0, 1, 2, 5, 0x18, 0x19 })
        {
            var obj = Add(20u + type, type, NewModel());
            obj.TractorLevel = 3;
            obj.Process();
            Assert.Equal(type is 0 or 1 or 0x19 ? 1 : 3, obj.TractorLevel);
        }
    }

    [Fact]
    public void ADamagedPlayersShipMakesASoundNowAndThen()
    {
        var obj = Add(9, 1, NewModel());
        Quadrants(obj, 0.9f, 1f, 1f, 1f);
        void At(uint time, string log, uint next)
        {
            _client.FrameTime = time;
            _log.Clear();
            obj.Process();
            Assert.Equal((log, next), (string.Join('|', _log), obj.NextDamageSound));
        }
        // By the levels shown before this frame.
        At(1000, "", 0);
        At(1010, "make Level_1_Ship_Damage 2 1.0 at 0", 7010);
        Quadrants(obj, 0.9f, 0.6f, 1f, 1f);
        At(7010, "", 7010);
        At(7011, "make Level_2_Ship_Damage 2 1.0 at 0", 12011);
        Hull(obj, 0f);
        At(12000, "", 12011);
        At(12012, "make Level_3_Ship_Damage 2 1.0 at 0", 16012);
        // Only a player's.
        var npc = Add(10, 0x19, NewModel());
        npc.TractorLevel = 4;
        _log.Clear();
        npc.Process();
        Assert.Empty(_log);
    }

    [Fact]
    public void AnOrganicOneShowsWhatItsShieldHasLost()
    {
        var obj = Add(9, 1, NewModel());
        var ship = (EnbShipAuxData*)obj.AuxDataTree;
        Hull(obj, 0f);
        Set(&ship->IsOrganic, (byte)1);
        obj.Process();
        Assert.Equal(1, obj.TractorLevel);
        // A shield that goes down by a ten-thousandth a tick and is gone at 11000.
        ship->ShieldPercent.Object.Property.State = 1;
        ship->ShieldPercent.StartValue.Value = 1f;
        ship->ShieldPercent.ChangePerTick.Value = -0.0001f;
        ship->ShieldPercent.EndTime.Value = 11000;
        _client.FrameTime = 2000;
        obj.Process();
        Assert.Equal((2, 2000L), (obj.TractorLevel, ship->ShieldPercent.LastTime));
        // The same time again takes what is kept.
        ship->ShieldPercent.LastValue = 0.6f;
        obj.Process();
        Assert.Equal(3, obj.TractorLevel);
        Assert.Empty(_reports);
        // An earlier one is reported and worked out all the same.
        _client.FrameTime = 1500;
        obj.Process();
        Assert.Equal([(0x00B731C4u, 0x36)], _reports);
        Assert.Equal(2, obj.TractorLevel);
        _client.FrameTime = 11000;
        obj.Process();
        Assert.Equal((4, true), (obj.TractorLevel, ship->ShieldPercent.Ended));
        // From its end on the value stays.
        ship->ShieldPercent.LastValue = 1f;
        _client.FrameTime = 12000;
        obj.Process();
        Assert.Equal(1, obj.TractorLevel);
        // Not organic: the hull.
        Set(&ship->IsOrganic, (byte)0);
        obj.Process();
        Assert.Equal(4, obj.TractorLevel);
    }

    [Fact]
    public void AnyOtherBleeds()
    {
        var model = NewModel();
        var old = new Leaf("D4M_old");
        var kept = new Leaf("plate");
        // Only the whole "mobdam" and "d4m" count.
        var near = new Leaf("mobdak");
        model.AddSubObjectToBone(old, 1);
        model.AddSubObjectToBone(kept, 1);
        model.AddSubObjectToBone(near, 1);
        model.AddSubObjectToBone(new Leaf("d4_m"), 1);
        var obj = Add(5, 0, model);
        Hull(obj, 60f);
        obj.Process();
        // The section of the base asset names Blood7; its scale 2 times the radius a half is 1.
        Assert.Equal("plate@1 mobdak@1 d4_m@1 mobdam_b@0 mobdam_b@5", model.Shown);
        Assert.Equal(1, old.RefCount);
        Assert.Equal(["make splat 2 1.0 at 0", "effect -1 drip on 5"], _log);
        Assert.Equal((-1, 3), (obj.DamageEffectId, obj.TractorLevel));
        var effect = _client.Effects[uint.MaxValue];
        Assert.Equal((uint.MaxValue, 0u, 1000u, 0x180u), (effect.Duration, effect.CycleTime, effect.StartTime, effect.Flags & 0x198));
        Assert.Equal(0u, effect.Flags & 4);
        // Healed: all of it goes, the plate stays.
        _log.Clear();
        Hull(obj, 100f);
        obj.Process();
        Assert.Equal("plate@1 mobdak@1 d4_m@1", model.Shown);
        Assert.Equal((0, 1, 4u), (obj.DamageEffectId, obj.TractorLevel, effect.Flags & 4));
        Assert.Empty(_log);
        Assert.Empty(_reports);
    }

    [Theory]
    [InlineData(4, false, 1f, 0, "mobdam_c")]
    [InlineData(4, true, 1f, 0, "mobdamred1")]
    [InlineData(3, false, 0.5f, -1, "mobdam_a")]
    public void TheSectionOfTheBlood(int baseId, bool organic, float radius, int effect, string first)
    {
        var model = NewModel(radius);
        Assert.Equal(effect, EnbShipUtils.ApplyDamageVisualEffects(model, 2, baseId, 5, organic, false, _client, 0));
        Assert.NotEmpty(model.OnBones);
        Assert.All(model.OnBones, e => Assert.Equal((first, 1), (e.Obj.GetName(), e.Obj.RefCount)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AHundredChangesOfTheDamageLeaveNoReference(byte type)
    {
        var model = new Model(0.5f, "part0q0", "part0q1", "part0q2", "part0q3", "tractor");
        var plates = Enumerable.Range(0, 5).Select(i => new Leaf("plate" + i)).ToArray();
        for (int i = 0; i < 5; i++) model.AddSubObjectToBone(plates[i], i);
        var obj = Add(9, type, model);
        model.AddRef();
        var seen = new HashSet<EnbRenderObjClass>();
        for (int i = 0; i < 100; i++)
        {
            float left = i % 4 * 0.3f;
            Hull(obj, left * 100f);
            Quadrants(obj, left, left, left, left);
            obj.Process();
            foreach (var on in model.OnBones) seen.Add(on.Obj);
        }
        Hull(obj, 100f);
        Quadrants(obj, 1f, 1f, 1f, 1f);
        obj.Process();
        Assert.Equal("plate0@0 plate1@1 plate2@2 plate3@3 plate4@4", model.Shown);
        // Each has its own and the bone's; what showed the damage has none.
        Assert.All(plates, p => Assert.Equal(2, p.RefCount));
        Assert.True(seen.Count > 100);
        Assert.All(seen.Except(plates), s => Assert.Equal(0, s.RefCount));
        _client.RemoveGameObject(9)!.Destroy();
        Assert.Equal(1, model.RefCount);
    }

    [Fact]
    public void TheBloodIsHeardWhereTheObjectIsNow()
    {
        var model = NewModel();
        // As a part of another does, it works out its place when it is asked.
        model.Validated = () => model.Transform.M14 = 42f;
        EnbShipUtils.ApplyDamageVisualEffects(model, 2, 3, 5, false, false, null, 0);
        Assert.Equal(["make splat 2 1.0 at 42"], _log);
    }

    [Fact]
    public void TheBloodIsAsLargeAsTheObject()
    {
        var model = NewModel(3f);
        EnbShipUtils.ApplyDamageVisualEffects(model, 2, 3, 5, false, false, null, 0);
        Assert.NotEmpty(model.OnBones);
        Assert.All(model.OnBones, e => Assert.Equal(6f, ((Leaf)e.Obj).Size));
        model = NewModel(float.NaN);
        EnbShipUtils.ApplyDamageVisualEffects(model, 2, 3, 5, false, false, null, 0);
        Assert.NotEmpty(model.OnBones);
        Assert.All(model.OnBones, e => Assert.Equal(2f * 1e-4f, ((Leaf)e.Obj).Size));
    }

    [Fact]
    public void WhatCannotBleedKeepsItsEffect()
    {
        var gone = new EnbSoundEffect(_client, 7, 0, uint.MaxValue, 0);
        _client.Effects[7] = gone;
        Assert.Equal(7, EnbShipUtils.ApplyDamageVisualEffects(null, 2, 3, 5, false, false, _client, 7));
        Assert.Equal([(0x00B7200Cu, 0x316)], _reports);
        Assert.Equal(7, EnbShipUtils.ApplyDamageVisualEffects(NewModel(), 0, 3, 5, false, false, _client, 7));
        Assert.Equal(7, EnbShipUtils.ApplyDamageVisualEffects(new Model(1f), 2, 3, 5, false, false, _client, 7));
        Assert.Equal(0u, gone.Flags & 4);
        // A looping sound without a client is none.
        Assert.Equal(0, EnbShipUtils.ApplyDamageVisualEffects(NewModel(), 2, 3, 5, false, false, null, 7));
        _reports.Clear();
        var model = NewModel();
        Assert.Equal(0, EnbShipUtils.ApplyDamageVisualEffects(model, 5, 4, 5, false, false, _client, 7));
        Assert.Equal(4u, gone.Flags & 4);
        Assert.Equal([(0x00B6E944u, 0x343)], _reports);
        Assert.Empty(model.OnBones);
        // No section at all.
        _reports.Clear();
        EnbShipUtils.BloodIni = EnbIniTestDocs.Load("[Other]\nA=1\n");
        Assert.Equal(0, EnbShipUtils.ApplyDamageVisualEffects(model, 2, 3, 5, true, false, _client, 0));
        Assert.Equal([(0x00BA783Cu, 0x35B)], _reports);
        Assert.Empty(model.OnBones);
    }

    [Theory]
    [InlineData(0, false, 0)]
    [InlineData(1, true, 0)]
    [InlineData(5, true, 0)]
    [InlineData(3, false, 1)]
    public void BloodFallsOnLandOnly(int mode, bool falls, int reports)
    {
        static EnbParticleProperty<float> F(float v) => new() { Start = v };
        var emitters = new List<EnbParticleEmitterClass>();
        EnbW3DAssetManager.Instance!.AddPrototype(new Proto("mobdam_drops", () =>
        {
            var emitter = new EnbParticleEmitterClass(4f, 1, null, Vector3.Zero, new EnbSolidSphereRandomizer(1f), 0f, 0f, new EnbParticleProperty<Vector3> { Start = Vector3.One },
                F(1f), F(1f), F(0f), 0f, F(0f), F(0f), new Vector3(0, 0, -9), 2f, 0f, null, 0, 0, 0, false, 0, 0, null, false);
            emitters.Add(emitter);
            // One by itself, one as a part.
            return emitters.Count == 1 ? emitter : new Leaf("mobdam_drops", 1f, emitter);
        }));
        EnbShipUtils.BloodIni = EnbIniTestDocs.Load("[Blood0]\nLevel0=mobdam_drops\n");
        _client.Mode = mode;
        var obj = Add(5, 0, NewModel(1f));
        Hull(obj, 90f);
        obj.Process();
        Assert.Equal(2, emitters.Count);
        Assert.All(emitters, e => Assert.Equal((falls, falls), (e.Buffer!.HasAccel, e.Buffer.Accel != Vector3.Zero)));
        Assert.Equal(Enumerable.Repeat((0x00B6E944u, 0x894), reports), _reports);
    }

    [Fact]
    public void TheRandomNumbersOfASeed()
    {
        var random = new EnbRandomClass(5);
        Assert.Equal([5, 5, 0, 5, 0, 2, 4, 2, 5, 3, 2, 5], Enumerable.Range(0, 12).Select(_ => random.Pick(0, 5)));
        Assert.Equal(1113191541u, random.Seed);
        Assert.Equal([-189, -148, -166, -221, -240, -143], Enumerable.Range(0, 6).Select(_ => random.Pick(3, -300)));
        uint seed = random.Seed;
        Assert.Equal((4, seed), (random.Pick(4, 4), random.Seed));
    }
}
