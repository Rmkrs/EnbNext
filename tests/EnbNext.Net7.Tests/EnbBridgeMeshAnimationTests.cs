using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The bridge interface mesh's 0x30 animation requests: the writers 005B8DF0 / 005B8EE0 / 005B8FF0,
/// ConstructUiMeshAnimationRequest 00413A66, 005DCF00, 005DD030 and the vtable 00AF5D94 (005DCED0, the base 005B9790,
/// 005DD3C0, 005DD720, 005DCEB0).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbBridgeMeshAnimationTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbKeyboardHandler? _savedKeyboard = EnbInputHandlers.Keyboard;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly bool _savedPending = EnbBridgeMeshAnimationItem.FastAnimCheckPending;
    private readonly bool _savedFast = EnbBridgeMeshAnimationItem.FastAnim;
    private readonly byte[]?[] _savedArguments = EnbCommandLineIterator.Arguments;
    private readonly int _savedCount = EnbCommandLineIterator.ArgumentCount;
    private readonly List<int> _lines = [];

    public EnbBridgeMeshAnimationTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbBridgeMeshAnimationItem.FastAnimCheckPending = false;
        EnbBridgeMeshAnimationItem.FastAnim = false;
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbInputHandlers.Keyboard = _savedKeyboard;
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbBridgeMeshAnimationItem.FastAnimCheckPending = _savedPending;
        EnbBridgeMeshAnimationItem.FastAnim = _savedFast;
        EnbCommandLineIterator.Arguments = _savedArguments;
        EnbCommandLineIterator.ArgumentCount = _savedCount;
    }

    private sealed class Anim(string name, int frames, float rate) : EnbHAnimClass
    {
        public override string GetName() => name;
        public override int Load(EnbChunkLoadClass loader) => 0;
        public override int GetNumFrames() => frames;
        public override float GetFrameRate() => rate;
        public override System.Numerics.Vector3 GetTranslation(int pivot, float frame) => default;
        public override System.Numerics.Quaternion GetOrientation(int pivot, float frame) => default;
        public override EnbMatrix3D GetTransform(int pivot, float frame) => new();
        public override bool GetVisibility(int pivot, float frame) => true;
        public override int GetNumPivots() => 2;
        public override bool IsNodeMotionPresent(int pivot) => pivot == 0;
    }

    private sealed class Assets(EnbHAnimClass? anim) : EnbW3DAssetManager
    {
        public readonly List<string> Asked = [];
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            Asked.Add(name);
            return anim;
        }
    }

    /// <summary>The animation is there after its file is loaded.</summary>
    private sealed class LateAssets(Anim anim) : EnbW3DAssetManager
    {
        private bool _loaded;
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> name)
        {
            if (!_loaded) { _loaded = true; return null; }
            anim.AddRef();
            return anim;
        }
    }

    private sealed class Keys(bool down) : EnbKeyboardHandler
    {
        public readonly List<int> Asked = [];
        public override bool Query(int a, int b)
        {
            Asked.Add(a);
            return down;
        }
    }

    private sealed class Observer : IEnbBridgeMeshObserver
    {
        public readonly List<(int, int)> Events = [];
        public void Notify(EnbDynamicVectorClass<IEnbBridgeMeshObserver?>? subject, int eventType, int eventValue)
            => Events.Add((eventType, eventValue));
        public void Detach(EnbDynamicVectorClass<IEnbBridgeMeshObserver?> subject) { }
    }

    private static EnbBridgeInterfaceMesh Mesh(int count, Observer? observer = null)
    {
        var mesh = new EnbBridgeInterfaceMesh(null, 0) { Count6C = count, HAnimCombo2C = new EnbHAnimComboClass() };
        mesh.Entries4C.Resize(count, null);
        mesh.Flags5C.Resize(count, null);
        for (int i = 0; i < count; i++) mesh.Entries4C.Vector![i] = new EnbBridgeMeshList();
        if (observer is not null) mesh.Observers04.Add(observer);
        return mesh;
    }

    [Fact]
    public void TheNamedRequestTakesTheAnimationAndClampsItsFrames()
    {
        var anim = new Anim("panel.open", 10, 30f);
        var assets = new Assets(anim);
        EnbW3DAssetManager.Instance = assets;
        var mesh = Mesh(2);
        var item = mesh.QueueAnimation(1, 7, "panel.open", 0, 1, 0, -3, -1);
        Assert.Equal(["panel.open"], assets.Asked);
        Assert.Equal((1, 7), (item.Entry18, item.Key1C));
        Assert.Same(item.Node04, mesh.Entries4C.Vector![1]!.Head.Next);
        Assert.Same(anim, item.Combo20!.Anim);
        Assert.True(item.Combo20.Shared);
        Assert.Equal((1f, 0f), (item.Combo20.PivotMap.Weights[0], item.Combo20.PivotMap.Weights[1]));
        Assert.Equal((0, 9), (item.StartFrame28, item.EndFrame2C));
        Assert.Equal(0f, item.Combo20.Frame);
        var reverse = mesh.QueueAnimation(0, 7, "panel.open", 0, 0, 1, 2, 50);
        Assert.Equal((2, 9, 9f), (reverse.StartFrame28, reverse.EndFrame2C, reverse.Combo20!.Frame));
        Assert.Empty(_lines);
    }

    /// <summary>00413A66 asks again after the load and drops what it gets.</summary>
    [Fact]
    public void AnAnimationThatComesWithTheLoadIsGivenBack()
    {
        var anim = new Anim("late.late", 10, 30f);
        EnbW3DAssetManager.Instance = new LateAssets(anim);
        Assert.Null(EnbBridgeMeshAnimationItem.Construct(Mesh(1), "late.late", 0, 0, 0, 0, 0).Combo20);
        Assert.Equal(1, anim.RefCount);
    }
}
