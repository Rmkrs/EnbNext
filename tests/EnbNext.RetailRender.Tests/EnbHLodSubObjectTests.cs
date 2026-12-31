namespace EnbNext.RetailRender.Tests;

public sealed class EnbHLodSubObjectTests
{
    private static EnbHLodClass Hlod(out RecordingHLodMember extra)
    {
        var assets = new EnbW3DAssetManager();
        foreach (var name in new[] { "SHIP.HULL", "SHIP.WING", "SHIP.GUN" })
            assets.AddPrototype(new TestPrototypeClass(name, () => new RecordingHLodMember(name)));
        var def = new EnbHLodDefinition
        {
            Name = "SHIP", HTreeName = "", LodCount = 2,
            Levels =
            [
                new EnbHLodDefinitionLevel { SubObjectCount = 1, SubObjectNames = ["SHIP.HULL"], SubObjectPivots = [0] },
                new EnbHLodDefinitionLevel { SubObjectCount = 2, SubObjectNames = ["SHIP.WING", "SHIP.GUN"], SubObjectPivots = [0, 0] },
            ],
        };
        var hlod = new EnbHLodClass(def, assets);
        extra = new RecordingHLodMember("SHIP.LIGHT");
        hlod.AdditionalModels.SubObjects.Add(new EnbHLodSubObject { RenderObj = extra, Pivot = 0 });
        return hlod;
    }

    [Fact]
    public void CountAndWalkCoverTheLevelsThenTheAdditionalModels()
    {
        var hlod = Hlod(out var extra);
        Assert.Equal(4, hlod.GetNumSubObjects());
        Assert.Equal(["SHIP.HULL", "SHIP.WING", "SHIP.GUN", "SHIP.LIGHT"], Enumerable.Range(0, 4).Select(i => hlod.GetSubObject(i)!.GetName()));
        Assert.Same(extra, hlod.GetSubObject(3));
        Assert.Null(hlod.GetSubObject(4));
    }

    [Fact]
    public void SceneFieldReachesOnlyTheCurrentLevelAndTheAdditionalModels()
    {
        var hlod = Hlod(out var extra);
        var scene = new RecordingSceneClass();
        hlod.SetSceneField(scene);
        Assert.Same(scene, hlod.Scene);
        Assert.Same(scene, hlod.Levels[0].SubObjects[0].RenderObj.Scene);
        Assert.All(hlod.Levels[1].SubObjects.Items(), s => Assert.Null(s.RenderObj.Scene));
        Assert.Same(scene, extra.Scene);
        hlod.ClearSceneField(scene);
        Assert.Null(hlod.Scene);
        Assert.Null(hlod.Levels[0].SubObjects[0].RenderObj.Scene);
        Assert.Null(extra.Scene);
        Assert.Contains("ClearSceneField", extra.Calls);
    }

    private sealed class Leaver(Func<IEnbSceneClass?> hostScene) : EnbRenderObjClass
    {
        public readonly List<(IEnbSceneClass? Argument, IEnbSceneClass? Host)> Left = [];
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Clone() => new Leaver(hostScene);
        public override void ClearSceneField(IEnbSceneClass? scene)
        {
            Left.Add((scene, hostScene()));
            base.ClearSceneField(scene);
        }
    }

    [Fact]
    public void AMemberLeavesTheSceneItIsToldBeforeTheHostForgetsIt()
    {
        var hlod = Hlod(out _);
        var member = new Leaver(() => hlod.Scene);
        hlod.AdditionalModels.SubObjects.Add(new EnbHLodSubObject { RenderObj = member, Pivot = 0 });
        // An RSL object takes itself out of the scene of the argument, its own field may be empty (00461650).
        var rsl = new EnbRslRenderObjClass(0);
        hlod.AdditionalModels.SubObjects.Add(new EnbHLodSubObject { RenderObj = rsl, Pivot = 0 });
        var scene = new RecordingSceneClass();
        hlod.SetSceneField(scene);
        rsl.Scene = null;
        hlod.ClearSceneField(scene);
        Assert.Equal([(scene, scene)], member.Left);
        Assert.Equal(["Register 0", "Unregister 0"], scene.Calls);
    }

    private sealed class NamedScene(string name, List<string> log) : EnbRefCountClass, IEnbSceneClass
    {
        public void AddRenderObject(EnbRenderObjClass obj) { }
        public void RemoveRenderObject(EnbRenderObjClass obj) { }
        public void Register(object obj, int type) { }
        public void Unregister(object obj, int type) => log.Add($"{name} {obj.GetType().Name} {type}");
        public float ComputePointVisibility(ref EnbRenderInfoClass rinfo, System.Numerics.Vector3 point) => 1f;
    }

    /// <summary>Each class takes itself out of the scene of the argument; its own field names another one here (00461650, 0097DE40, 0095E9F0, 00986310).</summary>
    [Fact]
    public void WhatLeavesTakesTheSceneOfTheArgument()
    {
        var log = new List<string>();
        var argument = new NamedScene("argument", log);
        var own = new NamedScene("own", log);
        var emitter = EnbParticleEmitterCoreTests.Make();
        foreach (var obj in new EnbRenderObjClass[] { new EnbLightClass(0), emitter, emitter.Buffer! })
        {
            log.Clear();
            obj.Scene = own;
            obj.ClearSceneField(argument);
            Assert.Equal([$"argument {obj.GetType().Name} {(obj is EnbLightClass ? 1 : 0)}"], log);
            Assert.Null(obj.Scene);
        }
        // The members of a composite get the argument, not the composite's field.
        var composite = new Composite(new Leaver(() => null), new Leaver(() => null)) { Scene = own };
        composite.ClearSceneField(argument);
        Assert.All(composite.Parts, p => Assert.Same(argument, Assert.Single(p.Left).Argument));
        Assert.Null(composite.Scene);
    }

    private sealed class ShownState(EnbRenderObjClass model) : EnbRenderStateClass(null, 99, -1, 0)
    {
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override EnbRenderObjClass? GetRenderObj() => model;
    }

    /// <summary>00461650: the current model first, then the object itself, both with the argument.</summary>
    [Fact]
    public void AnRslObjectSendsItsModelOutFirst()
    {
        var log = new List<string>();
        var argument = new NamedScene("argument", log);
        var model = new Leaver(() => { log.Add("model"); return null; });
        var rsl = new EnbRslRenderObjClass(0) { CurrentState = new ShownState(model), Scene = argument };
        rsl.ClearSceneField(argument);
        Assert.Equal(["model", "argument EnbRslRenderObjClass 0"], log);
        Assert.Same(argument, Assert.Single(model.Left).Argument);
    }

    private sealed class Composite(params Leaver[] parts) : EnbCompositeRenderObjClass
    {
        public Leaver[] Parts => parts;
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Clone() => new Composite(parts);
        public override int GetNumSubObjects() => parts.Length;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            parts[index].AddRef();
            return parts[index];
        }
    }

    [Fact]
    public void ASceneNamesItselfToWhatLeavesIt()
    {
        var scene = new EnbSimpleSceneClass();
        Leaver removed = new(() => null), all = new(() => null), last = new(() => null);
        foreach (var obj in new[] { removed, all, last })
        {
            scene.AddRenderObject(obj);
            obj.Scene = null;
            if (obj == removed) scene.RemoveRenderObject(obj);
            else if (obj == all) scene.RemoveAllRenderObjects();
            else scene.ReleaseRef();
            Assert.Same(scene, Assert.Single(obj.Left).Argument);
        }
    }

    [Fact]
    public void GetSubObjectByNameFindsAMember()
    {
        var hlod = Hlod(out _);
        Assert.Same(hlod.Levels[1].SubObjects[1].RenderObj, hlod.GetSubObjectByName("gun"));
        Assert.Same(hlod.Levels[0].SubObjects[0].RenderObj, hlod.GetSubObjectByName("ship.hull"));
    }
}
