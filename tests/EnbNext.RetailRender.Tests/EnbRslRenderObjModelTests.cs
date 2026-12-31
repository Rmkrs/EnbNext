using System.Numerics;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbRslRenderObjModelTests
{
    private sealed class Model : EnbRenderObjClass
    {
        public readonly Dictionary<string, int> Bones = new(StringComparer.OrdinalIgnoreCase);
        public Model? Child;
        public readonly List<(EnbRenderObjClass Obj, int Bone)> Added = [];
        public readonly List<EnbRenderObjClass> Removed = [];
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
        public override int GetBoneIndex(ReadOnlySpan<char> name) => Bones.GetValueOrDefault(name.ToString());
        public override EnbRenderObjClass? GetSubObjectOnBone(int index, int bone)
        {
            if (Child is not null) Child.RefCount++;
            return Child;
        }
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone)
        {
            Added.Add((obj, bone));
            obj.SetContainer(this);
            return true;
        }
        public override int AddSubObject(EnbRenderObjClass obj)
        {
            AddSubObjectToBone(obj, -7);
            return 0;
        }
        public override int RemoveSubObject(EnbRenderObjClass obj)
        {
            Removed.Add(obj);
            obj.SetContainer(null);
            return 1;
        }
        public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere = new EnbSphereClass { Center = new Vector3(1, 2, 3), Radius = 9 };
    }

    private sealed class ModelState(EnbRenderObjClass? obj) : EnbRenderStateClass(null, 99, -1, 0)
    {
        public int Deactivations, Slot1CCalls;
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override void Deactivate(EnbRslRenderObjClass host) => Deactivations++;
        public override void Slot1C(EnbRslRenderObjClass host) => Slot1CCalls++;
        public override EnbRenderObjClass? GetRenderObj() => obj;
    }

    private static EnbRenderStateListClass Build(string ini) =>
        new(EnbRetailIniDocument.Parse(ini), "7", new EnbRenderStateFactory());

    [Fact]
    public void TheConstructorSwitchesTheStartingStatesOnThroughTheirLinks()
    {
        var definition = Build(
            "[7]\nRST_HINT_STATIONARY=1\n[7\\STATE0]\nTYPE=message\nMESSAGE=1\nLINK=1\nRS_STARTS_ENABLED=1\n" +
            "[7\\STATE1]\nTYPE=message\nMESSAGE=2\n[7\\STATE2]\nTYPE=link\nLINK=0\n");
        var host = new EnbRslRenderObjClass(definition);
        Assert.Equal((0x10, true, true), (host.SceneFlags, host.StateShown, host.ModelChanged));
        Assert.Same(definition, host.States.Definition);
        // The message states (0045D9B0) only post their message (vt+0x1D8, empty here): they never set RS_ENABLED.
        var states = host.States.States.All().ToDictionary(s => s.Id);
        Assert.Equal([0, 1], states.Keys.Order());
        Assert.Same(states[1], states[0].Linked);
        Assert.All(states.Values, s => Assert.Same(host.States, s.Owner));

        host.DeactivateState(states[0], 0x32);
        host.ShowState(-1);
        host.SetStateLink(2, 5);
        Assert.Contains(host.States.States.All(), s => s.Id == 2);

        var clone = Assert.IsType<EnbRslRenderObjClass>(host.Clone());
        Assert.Same(definition, clone.States.Definition);
    }

    [Fact]
    public void TheModelStateHandsTheModelOver()
    {
        var host = new EnbRslRenderObjClass(0) { UserData = "u" };
        var model = new Model();
        var first = new ModelState(model);
        host.SetStateObject(first, model);
        Assert.Same(first, host.CurrentState);
        Assert.Equal((host as EnbRenderObjClass, (object?)"u", 2), (model.GetContainer(), model.UserData, model.RefCount));
        Assert.Equal((new Vector3(1, 2, 3), 9f), (host.ObjectSphere.Center, host.ObjectSphere.Radius));

        var second = new ModelState(null);
        host.States.StateHead = second;
        second.Flags = 0x10;
        host.SetStateObject(second, null);
        Assert.Equal((1, 1), (first.Deactivations, second.Slot1CCalls));
        Assert.Equal(((EnbRenderObjClass?)null, 1), (model.GetContainer(), model.RefCount));
        Assert.Equal(0f, host.ObjectSphere.Radius);
    }

    [Fact]
    public void BoneAttachmentsWalkTheBonePath()
    {
        var child = new Model();
        child.Bones["b"] = 4;
        var model = new Model { Child = child };
        model.Bones["a"] = 3;
        var host = new EnbRslRenderObjClass(0) { UserData = "u", CurrentState = new ModelState(model) };
        var state = new ModelState(null);

        var obj = new Model();
        Assert.True(host.AttachStateToBone(state, "a\\b", obj, 0));
        Assert.Equal((obj as EnbRenderObjClass, 4), Assert.Single(child.Added));
        Assert.Equal("u", obj.UserData);
        Assert.Equal(1, child.RefCount);
        Assert.False(host.AttachStateToBone(state, "a\\b", obj, 0)); // already contained
        // strtok skips every separator, also in front and at the end.
        Assert.Equal(1, host.DetachFromBone(obj, "\\a\\\\b\\"));
        Assert.Same(obj, Assert.Single(child.Removed));
        Assert.Equal(0, host.DetachFromBone(obj, "\\"));

        Assert.False(host.AttachStateToBone(state, "zz", new Model(), 0));
        var plain = new Model();
        Assert.True(host.AttachStateToBone(state, "", plain, 0));
        Assert.Equal((plain as EnbRenderObjClass, -7), Assert.Single(model.Added));
        Assert.Equal(0, host.DetachFromBone(plain, null));
        Assert.Same(plain, Assert.Single(model.Removed));
        Assert.Equal(0, host.DetachFromBone(new Model(), "a"));
    }

    [InstalledRetailFact]
    public void TheInstalledBaseAssetDefinitionsBuild()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var files = new EnbRetailFileFactory(resolver);
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager
        {
            FileFactory = files, AutoLoad = true, Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() },
        };
        var savedFactory = EnbRenderStateFactory.Global;
        EnbRenderStateFactory.Global = new EnbRenderStateFactory();
        try
        {
            var store = new EnbRenderStateListStore();
            store.LoadRenderSettingsIni(files, "rs.ini");
            var basset = EnbRenderStateListStore.ReadIni(files, "basset.ini")!;
            int built = 0, models = 0;
            var pending = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (string section in basset.SectionNames.Where(k => k.StartsWith("BASE-", StringComparison.Ordinal)))
            {
                int rsl = EnbRetailIni.GetInt(basset, section, "RSLID", -1);
                if (rsl == -1 || store.Get(rsl) is not { } definition) continue;
                try
                {
                    var obj = new EnbRslRenderObjClass(definition);
                    obj.ShowState(EnbRetailIni.GetInt(basset, section, "RSID", -1));
                    built++;
                    if (obj.CurrentState is not null) models++;
                }
                catch (NotSupportedException e)
                {
                    string key = e.Message.Length > 80 ? e.Message[..80] : e.Message;
                    pending[key] = pending.GetValueOrDefault(key) + 1;
                }
            }
            Assert.True(built > 0, string.Join("; ", pending.Select(p => $"{p.Value} x {p.Key}")));
            Assert.True(models > 0);
        }
        finally
        {
            EnbW3DAssetManager.Instance = saved;
            EnbRenderStateFactory.Global = savedFactory;
        }
    }
}
