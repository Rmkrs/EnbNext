using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The engine of a player's ship looks and sounds as its hull upgrade asks for, with the installed models and what the server really sends.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextShipEnginesTests
{
    // The levels of hull, profession's part and wing at each step of the upgrade, as all recorded sessions have them. The server's engine is the wing's.
    private static readonly (int Hull, int Part, int Wing)[] s_steps = [(1, 1, 1), (2, 1, 1), (2, 1, 2), (2, 2, 2), (3, 2, 2), (3, 2, 3), (3, 3, 3)];

    private sealed class Sound(string name, List<string> log) : IEnbRslSound, IEnbGameObjectEffectSlot
    {
        private bool _on;
        public void SetTransform(in EnbMatrix3D transform) { }
        public void Slot6C(int value) { }
        public void Slot70() { }
        public void SlotA0(int value) { }
        public void SlotA4(int value) { }
        public void SlotAC(int value) { }
        public bool IsPlaying() => false;
        public void SlotE4(uint once) { }
        public void Release() { }
        public void AddRef() { }
        public void Attach(EnbRenderObjClass? renderObject, int index) { }
        public bool IsActive() => _on;
        public void Activate(int value) { _on = true; log.Add(name + " on"); }
        public void SetEnding(int value) { }
        public void Deactivate() { if (_on) log.Add(name + " off"); _on = false; }
        public void ReleaseRef() { }
    }

    private sealed class Space(Rig rig, EnbSClient client, List<string> log)
    {
        private uint _last = 500;
        public readonly List<string> Log = log;
        private readonly List<EnbClientGameObject> _ships = [];

        public EnbClientGameObject Make(int hull, int type = 1)
        {
            EnbStationTestWorld.Packet(client, 0x04, new EnbPacketTestFrame().Int((int)++_last).Float(1f).Short((short)hull).Byte((byte)type).Float(0f, 0f, 0f));
            _ships.Add(client.FindClientObjectByObjectId(_last)!);
            return _ships[^1];
        }

        public void Parts(EnbClientGameObject ship, params (string Bone, int Asset)[] parts)
        {
            var frame = new EnbPacketTestFrame().Net((int)ship.ObjectId, parts.Length);
            foreach (var (bone, asset) in parts) frame.Text(bone).Net(asset);
            EnbStationTestWorld.Packet(client, 0xB4, frame);
        }

        public void Tell(EnbClientGameObject ship, params (int, object)[] values)
        {
            byte[] data = EnbAuxDataTestData.Of(values);
            EnbStationTestWorld.Packet(client, 0x1B, new EnbPacketTestFrame().Int((int)ship.ObjectId).Short((short)data.Length).Byte(data));
        }

        public void Hull(EnbClientGameObject ship, int hull) => EnbStationTestWorld.Packet(client, 0x26, new EnbPacketTestFrame().Int((int)ship.ObjectId, hull).Float(1f, 0f, 0f, 0f));

        public string Frames(int frames = 2)
        {
            Log.Clear();
            for (int i = 0; i < frames; i++)
            {
                rig.Pass(16);
                client.FrameTime += 16;
                client.ProcessObjects();
                foreach (var ship in _ships) ship.NormalizeAuxData();
            }

            return string.Join('|', Log);
        }

        public void Quiet()
        {
            Frames(200);
            EnbAllocations.None(200, () =>
            {
                client.FrameTime += 16;
                client.ProcessObjects();
            });
        }
    }

    private static void InSpace(Action<Space> body) => EnbSClientSequenceTests.With(rig =>
    {
        var before = EnbRslSoundSystem.Create;
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        try
        {
            client.IsLoading = false;
            client.SetMode(0);
            List<string> log = [];
            EnbRslSoundSystem.Create = (name, _, _, _) => new Sound(Encoding.Latin1.GetString(name), log);
            body(new Space(rig, client, log));
        }
        finally
        {
            EnbSClientSequenceTests.End(client);
            EnbRslSoundSystem.Create = before;
        }
    });

    private static void Warp(EnbClientGameObject ship, int state)
    {
        var value = &((EnbShipAuxData*)ship.AuxDataTree)->GlobalWarpState;
        (value->Value, value->Property.State, ship.AuxDataTree->Property.State) = (state, 2, 2);
    }

    private const int Trail = EnbAuxDataTestData.EngineThrustState + 1, Thrust = EnbAuxDataTestData.EngineThrustState;

    // basset.ini has them in this order: 27 hulls from 1600, as many parts of the professions, as many wings, nine engines.
    private static int Hull(int race, int style, int level) => 1600 + race * 9 + style * 3 + level - 1;
    private static int Part(int race, int style, int level) => 27 + Hull(race, style, level);
    private static int Wing(int race, int style, int level) => 54 + Hull(race, style, level);
    private static int Engine(int race, int level) => 1681 + race * 3 + level - 1;

    private static (string, int)[] Sent(int race, int style, int step)
    {
        var (_, part, wing) = s_steps[step];
        string on = race == 1 ? "~01" : "~02";
        (string, int)[] engines = [(on + "/~03_01", Engine(race, wing)), (on + "/~03_02", Engine(race, wing))];
        return race == 1 ? [("~01", Part(race, style, part)), .. engines, ("~02", Wing(race, style, wing))] : [("~01", Part(race, style, part)), ("~02", Wing(race, style, wing)), .. engines];
    }

    // Every engine that is in the model, wherever it hangs, with the number of its exhausts that have something: "SPE07 2".
    private static string Engines(EnbRenderObjClass? obj)
    {
        List<string> all = [];
        void Look(EnbRenderObjClass on)
        {
            string name = on.GetName()?.ToUpperInvariant() ?? "";
            if (name.Length == 5 && name[0] == 'S' && name[2..4] == "E0")
            {
                int lit = 0;
                for (int bone = 0; bone < on.GetNumBones(); bone++) if (on.GetBoneName(bone)!.StartsWith("EXHAUST", StringComparison.OrdinalIgnoreCase) && on.GetNumSubObjectsOnBone(bone) > 0) lit++;
                all.Add($"{name} {lit}");
                return;
            }

            for (int i = 0; i < on.GetNumSubObjects(); i++)
            {
                var part = on.GetSubObject(i)!;
                Look(part);
                part.ReleaseRef();
            }
        }

        Look(((EnbRslRenderObjClass)obj!).CurrentState!.GetRenderObj()!);
        return string.Join(' ', all);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void EachStepHasItsEngineAndItsSounds() => InSpace(space =>
    {
        for (int race = 0; race < 3; race++)
            for (int style = 0; style < 3; style++)
                for (int step = 0; step < 7; step++)
                {
                    var ship = space.Make(Hull(race, style, s_steps[step].Hull));
                    var sent = Sent(race, style, step);
                    space.Parts(ship, sent);
                    string engine = $"S{"TJP"[race]}E0{step + 1} {(race == 2 && step > 2 ? 2 : 1)}";
                    Assert.Equal((step, engine + " " + engine), (ship.UpgradeStep, Engines(ship.RenderObject)));
                    Assert.Equal(sent.Select(p => p.Item2), ship.SentParts);       // what the server said is still there

                    int number = race == 1 && step < 3 ? 10 : race * 7 + step;       // the 10 that everybody is sent is a sound of the Jenquai: for them it is the higher one
                    space.Tell(ship, (Trail, 10), (Thrust, 1));
                    Assert.Equal($"engine_loop_{number + 1} on", space.Frames());
                    Assert.Equal(10, ((EnbShipAuxData*)ship.AuxDataTree)->EngineTrailType.Value);
                    Warp(ship, 1);
                    space.Frames();
                    Warp(ship, 2);
                    Assert.Contains($"engine_loop_{number + 22} on", space.Frames());
                }

        space.Quiet();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheHigherOneIsTakenAndWhatIsNotKnownStays() => InSpace(space =>
    {
        // The server's is higher than the step's.
        var ship = space.Make(Hull(2, 1, 1));
        space.Parts(ship, ("~01", Part(2, 1, 1)), ("~02", Wing(2, 1, 1)), ("~02/~03_01", 1848), ("~02/~03_02", Engine(2, 1)));
        Assert.Equal("SPE06 2 SPE01 1", Engines(ship.RenderObject));
        space.Tell(ship, (Trail, 19), (Thrust, 1));
        Assert.Equal("engine_loop_20 on", space.Frames());

        // No wing, a wing of another race, a ship of nobody.
        ship = space.Make(Hull(0, 1, 3));
        space.Parts(ship, ("~01", Part(0, 1, 3)));
        Assert.Equal(-1, ship.UpgradeStep);
        space.Tell(ship, (Trail, 10), (Thrust, 1));
        Assert.Equal("engine_loop_11 on", space.Frames());
        space.Parts(ship, ("~01", Part(0, 1, 3)), ("~02", Wing(2, 1, 3)), ("~02/~03_01", Engine(0, 3)));
        Assert.Equal((-1, "STE03 1"), (ship.UpgradeStep, Engines(ship.RenderObject)));
        var nobody = space.Make(Hull(0, 1, 3), 0);
        space.Parts(nobody, Sent(0, 1, 6));
        Assert.Equal((-1, "STE03 1 STE03 1"), (nobody.UpgradeStep, Engines(nobody.RenderObject)));

        // An engine of another race on a ship that is known.
        ship = space.Make(Hull(0, 1, 3));
        space.Parts(ship, ("~01", Part(0, 1, 3)), ("~02", Wing(0, 1, 3)), ("~02/~03_01", Engine(2, 3)), ("~02/~03_02", Engine(0, 3)));
        Assert.Equal((6, "SPE03 1 STE07 1"), (ship.UpgradeStep, Engines(ship.RenderObject)));
    });

    /// <summary>An upgrade: the parts anew, or the hull alone, while the engine burns.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnUpgradeIsShownAndHeardAtOnce() => InSpace(space =>
    {
        var ship = space.Make(Hull(2, 2, 1));
        space.Tell(ship, (Trail, 10), (Thrust, 1));
        Assert.Equal("engine_loop_11 on", space.Frames());      // no parts yet: as it was sent
        space.Parts(ship, Sent(2, 2, 0));
        Assert.Equal((0, "SPE01 1 SPE01 1"), (ship.UpgradeStep, Engines(ship.RenderObject)));
        Assert.Equal("engine_loop_11 off|engine_loop_15 on", space.Frames());

        space.Hull(ship, Hull(2, 2, 2));
        Assert.Equal((1, "SPE02 1 SPE02 1"), (ship.UpgradeStep, Engines(ship.RenderObject)));
        Assert.Equal("engine_loop_15 off|engine_loop_16 on", space.Frames());
        Assert.Equal(Sent(2, 2, 0).Select(p => p.Item2), ship.SentParts);

        space.Parts(ship, Sent(2, 2, 2));
        Assert.Equal((2, "SPE03 1 SPE03 1"), (ship.UpgradeStep, Engines(ship.RenderObject)));
        Assert.Equal("engine_loop_16 off|engine_loop_17 on", space.Frames());
        space.Quiet();
    });

    /// <summary>Without any budget: the engines of a player's ship, their plumes and flames stay at their best step and are not among what shares it; the ship itself and the engines of another ship are.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheEnginesTakeNothingOfTheBudget() => InSpace(space =>
    {
        var camera = new EnbCameraClass();
        for (int race = 0; race < 3; race++)
            foreach (int type in (int[])[1, 0])
            {
                var ship = space.Make(Hull(race, 0, 3), type);
                space.Parts(ship, Sent(race, 0, 6));
                if (type == 1) space.Tell(ship, (Trail, 10), (Thrust, 1));
                space.Frames();
                List<EnbRenderObjClass> engines = [], others = [];
                Steps(ship.RenderObject!, false, engines, others);
                Assert.True(engines.Count > (type == 1 ? 6 : 1) && others.Count > 2, $"{engines.Count} {others.Count}");
                EnbPredictiveLodOptimizer.Clear();
                try
                {
                    ship.RenderObject!.PrepareLod(camera);
                    foreach (var flame in engines.Concat(others).OfType<EnbParticleBufferClass>()) flame.PrepareLod(camera);
                    var listed = EnbPredictiveLodOptimizer.Listed.ToArray();
                    Assert.Equal(type == 0, engines.Any(listed.Contains));
                    Assert.All(others, one => Assert.Contains(one, listed));
                    EnbPredictiveLodOptimizer.Optimize(0f);
                    Assert.All(others, static one => Assert.Equal(0, one.GetLodLevel()));
                    Assert.All(engines, one => Assert.Equal(type == 1 ? one.GetLodCount() - 1 : 0, one.GetLodLevel()));
                }
                finally { EnbPredictiveLodOptimizer.Clear(); }
            }

        camera.ReleaseRef();
    });

    // What has more than one step, on an engine and beside it.
    private static void Steps(EnbRenderObjClass on, bool engine, List<EnbRenderObjClass> engines, List<EnbRenderObjClass> others)
    {
        if (on is EnbRslRenderObjClass states) on = states.CurrentState!.GetRenderObj()!;
        string name = on.GetName()?.ToUpperInvariant() ?? "";
        engine |= name.Length == 5 && name[0] == 'S' && name[2..4] == "E0";
        if (on is EnbParticleEmitterClass { Buffer: { } flames }) (engine ? engines : others).Add(flames);
        if (on is not EnbHLodClass hlod) return;
        if (hlod.LodCount > 1) (engine ? engines : others).Add(hlod);
        foreach (var entry in hlod.AdditionalModels.SubObjects) Steps(entry.RenderObj, engine, engines, others);
        if (hlod.LodCount == 1) foreach (var entry in hlod.Levels[0].SubObjects) Steps(entry.RenderObj, engine, engines, others);
    }

    /// <summary>The server sends four engines for each trader of the highest step; two of the three wings have two places, and the client hangs an engine without a place nowhere.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnEngineWithoutAPlaceIsNotThere() => InSpace(space =>
    {
        for (int style = 0; style < 3; style++)
        {
            var ship = space.Make(Hull(0, style, 3));
            space.Parts(ship, [("~01", Part(0, 0, 3)), ("~02", Wing(0, style, 3)), .. Enumerable.Range(1, 4).Select(i => ($"~02/~03_0{i}", Engine(0, 3)))]);
            Assert.Equal(string.Join(' ', Enumerable.Repeat("STE07 1", style == 0 ? 4 : 2)), Engines(ship.RenderObject));
        }
    });
}
