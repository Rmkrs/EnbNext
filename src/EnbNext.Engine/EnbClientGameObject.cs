using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The object at a game object's +0xB4 (the Lego / attachment controller ConstructClientObjectLegoAttachmentControllerRef
/// makes in 006F2820) as 006F33F0 calls it.</summary>
public interface IEnbGameObjectAttachmentController
{
    /// <summary>vt+0x20(baseId, render object): the render object is retained for the call (00404C8C) and released after.</summary>
    void RenderObjectChanged(int baseId, EnbRenderObjClass? renderObject);
    /// <summary>00732690 (00409408 calls it before the release).</summary>
    void DestroyChildren();
    /// <summary>The counted release (00409408).</summary>
    void Release();
    /// <summary>vt+0x2C(out, chain): the transform of the bone the name chain leads to (the Lego controller: 0072B000;
    /// 006FED80 asks it).</summary>
    EnbMatrix3D GetChainTransform(EnbBoneChainView chain);
    /// <summary>vt+0x1C: the controller's update (the Lego controller: 00732650), which UpdateSpaceObjectRuntime 006F3C60
    /// calls on +0xB4 (006F3CCE).</summary>
    void Update();
}

/// <summary>The bone-name chain 006FED80 and the controllers' vt+0x2C read: a chain (retail's own name vector: the effect's
/// +0xC4 / +0xCC, a Lego node's +0x3C, the attachment controller's +0xAC entries; or a span) read in place, followed by at
/// most one appended name. Retail's 006E7AA0 / 006E8F80 build a stack vector copy of the chain (00843B50) and push
/// "EMITTER" (00844680) onto it; that copy is read once by 006FED80 and freed, with no observable effect, so the port reads
/// the chain where it is and the appended name after it: no copy, no allocation. The view takes retail's container
/// (EnbStdVector) or a span only.</summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(EnbBoneChainView), nameof(Create))]
public readonly ref struct EnbBoneChainView
{
    private readonly ReadOnlySpan<string> _chain;
    private readonly string? _appended;

    /// <summary>The chain with nothing appended.</summary>
    public EnbBoneChainView(ReadOnlySpan<string> chain) => _chain = chain;

    /// <summary>The chain followed by one name (00844680's push).</summary>
    public EnbBoneChainView(ReadOnlySpan<string> chain, string appended)
    {
        _chain = chain;
        _appended = appended;
    }

    /// <summary>Retail's name vector read in place, nothing appended.</summary>
    public EnbBoneChainView(EnbStdVector<string> chain) => _chain = chain.AsSpan();

    /// <summary>Retail's name vector read in place, followed by one name (00844680's push).</summary>
    public EnbBoneChainView(EnbStdVector<string> chain, string appended) : this(chain.AsSpan(), appended) { }

    private EnbBoneChainView(ReadOnlySpan<string> chain, string? appended, bool _)
    {
        _chain = chain;
        _appended = appended;
    }

    /// <summary>A name vector passed where a chain is read.</summary>
    public static implicit operator EnbBoneChainView(EnbStdVector<string> chain) => new(chain);

    /// <summary>A literal chain (collection expressions).</summary>
    public static EnbBoneChainView Create(ReadOnlySpan<string> names) => new(names);

    /// <summary>The names from <paramref name="start"/> on (00844ED0's +0x2C: the names past the head).</summary>
    public EnbBoneChainView Slice(int start) => start <= _chain.Length ? new(_chain[start..], _appended, false) : default;

    /// <summary>The names: the chain's, plus one when a name is appended.</summary>
    public int Count => _chain.Length + (_appended is null ? 0 : 1);

    /// <summary>The chain's names first, then the appended one.</summary>
    public string this[int index] => _appended is not null && index == _chain.Length ? _appended : _chain[index];

    /// <summary>The names in order, chain first.</summary>
    public Enumerator GetEnumerator() => new(this);

    /// <summary>The walk over the names.</summary>
    public ref struct Enumerator
    {
        private readonly EnbBoneChainView _view;
        private int _index;

        internal Enumerator(EnbBoneChainView view)
        {
            _view = view;
            _index = -1;
        }

        public bool MoveNext() => ++_index < _view.Count;

        public readonly string Current => _view[_index];
    }
}

/// <summary>A game object's effect slot (+0x118..+0x124) as 006F33F0 calls it.</summary>
public interface IEnbGameObjectEffectSlot
{
    /// <summary>vt+0x5C(render object, -1).</summary>
    void Attach(EnbRenderObjClass? renderObject, int index);
    /// <summary>vt+0x74: whether the effect runs (006F4610 asks the +0x124 slot).</summary>
    bool IsActive();
    /// <summary>vt+0x6C(1): start it (006F4610).</summary>
    void Activate(int value);
    /// <summary>vt+0xA0(1): the call before vt+0x70 in 006F4610 and 00409408.</summary>
    void SetEnding(int value);
    /// <summary>vt+0x70: stop it (006F4610, 00409408).</summary>
    void Deactivate();
    /// <summary>The release 00409408 does after vt+0x70: the ref-counted part at +0x10, its count +0x14 - 1; at 0 that
    /// part's vt+0 (its destructor).</summary>
    void ReleaseRef();
}

/// <summary>The four effect slots inside a game object, +0x118..+0x124.</summary>
[System.Runtime.CompilerServices.InlineArray(Count)]
public struct EnbGameObjectEffectSlots
{
    public const int Count = 4;
    private IEnbGameObjectEffectSlot? _first;
}

/// <summary>A 0x10 node of the render hook's list: +0 next, +4 previous, +8 the material pass (a reference held), +0xC
/// the hide-base byte (the pair 006BBA90 copies and 006BB9F0 releases).</summary>
public sealed class EnbRenderHookPassNode
{
    /// <summary>+0: the next node (the head node after the last).</summary>
    public EnbRenderHookPassNode Next;
    /// <summary>+4: the previous node.</summary>
    public EnbRenderHookPassNode Prev;
    /// <summary>+8: the pass.</summary>
    public EnbMaterialPassClass? Pass;
    /// <summary>+0xC: hide the base mesh.</summary>
    public bool HideBase;

    /// <summary>A node linked to itself (the head node the hook's constructor makes).</summary>
    public EnbRenderHookPassNode()
    {
        Next = this;
        Prev = this;
    }

    // Retail's heap has the room of a node that was freed for the next one; here the node itself waits, for it holds an object: effects begin and end in every fight.
    [ThreadStatic]
    private static EnbRenderHookPassNode? s_free;

    internal static EnbRenderHookPassNode Take()
    {
        if (s_free is not { } node) return new();
        s_free = ReferenceEquals(node.Next, node) ? null : node.Next;
        return node;
    }

    /// <summary>One that is in no list any more and has let go of its pass.</summary>
    internal void Free()
    {
        Next = s_free ?? this;
        Prev = this;
        s_free = this;
    }
}

/// <summary>The render hook 006F33F0 gives each render object it sets (0x10; vtable 00B007A4 over the base 00B007B4): +4 an
/// allocator byte, +8 the head node of its pass list (0x10, linked to itself), +0xC its count 0. vt+0 006F3740 (the
/// destructor 006F3770, then the free), vt+4 006BB7E0, vt+8 006BB8B0 (table decompiles); the PassEffect adds (006BB8E0) and
/// removes (006BBA20) its pass.</summary>
public sealed class EnbGameObjectRenderHook : IEnbRenderHook
{
    /// <summary>+8: the head node.</summary>
    public EnbRenderHookPassNode Head = new();

    /// <summary>+0xC: the list's count.</summary>
    public int Count { get; private set; }

    /// <summary>006BB8E0(&amp;pass, hide) (thiscall, RET 8): a stack pair (the pass referenced, the byte); a new 0x10
    /// node linked before the head (after the last: next = head, previous = the old last); its pair copied (006BBA90:
    /// the pass referenced); count + 1; the stack pair released.</summary>
    public void AddPass(EnbMaterialPassClass? pass, bool hide)
    {
        var pairPass = pass;
        pairPass?.AddRef();
        var head = Head;
        var last = head.Prev;
        var node = EnbRenderHookPassNode.Take();
        node.Next = head;
        node.Prev = last;
        head.Prev = node;
        node.Prev.Next = node;
        node.Pass = pairPass;
        pairPass?.AddRef();
        node.HideBase = hide;
        Count++;
        pairPass?.ReleaseRef();
    }

    /// <summary>006BBA20(&amp;pass) (thiscall, RET 4): from the first node, the first whose pass is the same; none -&gt;
    /// nothing. Unlinked, its pass released and cleared (006BB9F0), freed, count - 1.</summary>
    public void RemovePass(EnbMaterialPassClass? pass)
    {
        var head = Head;
        var node = head.Next;
        if (ReferenceEquals(node, head)) return;
        while (!ReferenceEquals(node.Pass, pass))
        {
            node = node.Next;
            if (ReferenceEquals(node, head)) return;
        }
        node.Prev.Next = node.Next;
        node.Next.Prev = node.Prev;
        if (node.Pass is { } p)
        {
            p.ReleaseRef();
            node.Pass = null;
        }
        node.Free();
        Count--;
    }

    /// <summary>vt+4 006BB7E0(obj, rinfo): with a count, the first node's pass pushed (00930FD0) and the override flags
    /// pushed (00931070) as the current ones (009310A0) | 4 when its hide byte is set; then, the count still set, a first
    /// node with the hide byte whose pass shader has blend bits (+0x28 &amp; 0xE0) while static-sort admission (00BFAE50) is
    /// on: 00919000(obj, 0093CE90(shader)) and 0 (the object is not rendered now). Else 1.</summary>
    public bool PreRender(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo)
    {
        if (Count != 0)
        {
            var first = Head.Next;
            rinfo.PushPass(first.Pass);
            bool hide = first.HideBase;
            uint flags = rinfo.CurrentOverrideFlags();
            rinfo.PushOverrideFlags(flags | (hide ? 4u : 0u));
            if (Count != 0)
            {
                var node = Head.Next;
                if (node.HideBase && (node.Pass!.Shader & 0xE0) != 0 && EnbWW3D.StaticSortAdmissionEnabled)
                {
                    EnbWW3D.StaticSortList!.Add(obj, (uint)EnbSphereRenderObjClass.StaticSortLevel(node.Pass.Shader));
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>vt+8 006BB8B0(obj, rinfo): with a count, the override flags popped (00931090), then the pass (00931010).</summary>
    public void PostRender(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo)
    {
        if (Count != 0)
        {
            rinfo.PopOverrideFlags();
            rinfo.PopPass();
        }
    }

    /// <summary>vt+0(1) 006F3740 over 006F3770: each node erased from the first (00701240: unlinked, its pass released,
    /// count - 1), the head node freed, +8 and +0xC = 0; then the object freed.</summary>
    public void Delete()
    {
        var head = Head;
        var node = head.Next;
        while (!ReferenceEquals(node, head))
        {
            var next = node.Next;
            node.Prev.Next = node.Next;
            node.Next.Prev = node.Prev;
            if (node.Pass is { } p)
            {
                p.ReleaseRef();
                node.Pass = null;
            }
            node.Free();
            Count--;
            node = next;
        }
        Count = 0;
    }
}

/// <summary>The client game object (ConstructClientGameObject 006F2820, vtable 00B0070C) as its render object slot uses it: +0x94 the type byte,
/// +0x9C the radius, +0xA0 the radius adjust, +0xA4 the scale (1.0), +0xA8 the base asset id (-1), +0xAC the render object, +0xB4 the attachment
/// controller, +0x118..+0x124 the effect slots. <para>It is one managed object, as it holds counted references to the render objects
/// (managed-exceptions.md). Its position state and its AuxData tree are on the retail heap, made with it and freed with it. A packet's handler
/// makes one with <see cref="Create"/>, hands it to the client's AddGameObject, finds it by its id, and ends it with RemoveGameObject,
/// DestroyMounts and <see cref="Destroy"/> (007362F0).</para></summary>
public partial class EnbClientGameObject : EnbClientRegistryNode<EnbClientGameObject>, IEnbMainViewGameObject
{
    /// <summary>+0x90: the object id 006F2820 is given (the create packet's +0xC), the key of
    /// ClientAddGameObject / ClientRemoveGameObject and FindClientObjectByObjectId; -1 once the object is destroyed.</summary>
    public uint ObjectId { get => _objectId; init => _objectId = value; }
    private uint _objectId;
    /// <summary>Stands for the object's address where retail keeps the bare pointer as a key or a number and the holder is
    /// on the retail heap (the shared-data registry 00BE86E0): one number per object ever made, never 0. The object id does not do:
    /// two objects can have one id (ClientAddGameObject 007274D0).</summary>
    public readonly uint Address = Interlocked.Increment(ref s_lastAddress);
    private static uint s_lastAddress;
    /// <summary>+0x9C</summary>
    public float Radius;
    /// <summary>+0xA0</summary>
    public float RadiusAdjust;
    /// <summary>The head of the update-listener list (006F5090; RebindObjectUpdateListener 0073FDB0 links into it).</summary>
    public EnbObjectUpdateListener? FirstListener;
    /// <summary>+0xA4 (006F2820: 1.0f)</summary>
    public float Scale = 1f;
    /// <summary>+0xA8 (006F2820: -1)</summary>
    public int BaseId = -1;
    /// <summary>+0xAC</summary>
    public EnbRenderObjClass? RenderObject { get; private set; }
    /// <summary>+0xB4</summary>
    public IEnbGameObjectAttachmentController? AttachmentController;

    /// <summary>006FED80(out, chain) (thiscall RET 8): with +0xB4 its vt+0x2C(out, chain); else the
    /// render object +0xAC: Validate_Transform (vt+0x4C) and its +0x1C..+0x48; neither: ReportAssertionFailure
    /// ("RenderObject" 00B94314, 00B93B80, 0x8D3) and the identity DAT_00BF9330.</summary>
    public EnbMatrix3D GetBoneChainTransform(EnbBoneChainView chain)
    {
        if (AttachmentController is { } controller)
            return controller.GetChainTransform(chain);
        if (RenderObject is { } robj)
        {
            robj.ValidateTransform();
            return robj.Transform;
        }
        ReportAssertionFailure?.Invoke(0x00B94314, 0x00B93B80, 0x8D3);
        return EnbMatrix3D.Identity;
    }
    /// <summary>+0x118, +0x11C, +0x120, +0x124 (the ship effect slots InitializeShipVisualEffects 006FCB70 fills).</summary>
    public EnbGameObjectEffectSlots EffectSlots;

    /// <summary>ReportFailIfTriggered 00402C3E(message, file, line).</summary>
    public static Action<uint, uint, int>? ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;

    /// <summary>ReportAssertionFailure 0040AA51(expression, file, line).</summary>
    public static Action<uint, uint, int>? ReportAssertionFailure = EnbRetailReport.ReportAssertionFailure;

    /// <summary>The static ini document BE6CF0 006F39F0 loads once from \"cbasset.ini\" (00B93BCC).</summary>
    public static EnbRetailIniDocument? CBassetIni;

    /// <summary>The files 006F39F0's first use loads cbasset.ini through.</summary>
    public static IEnbFileFactory? Files;

    /// <summary>GameObject::Set_Render_Obj 006F33F0(obj, baseId, scale) (thiscall, RET 0xC; thunk 0040370B). An old render
    /// object (+0xAC): its scene (vt+0x3C), Remove (vt+0x38), released, +0xAC = 0, each effect slot vt+0x5C(0, -1). Then
    /// +0xA4 = scale, +0xAC = obj, +0xA8 = baseId; with +0xB4: vt+0x20(baseId, obj retained for the call). No render
    /// object: this vt+0x34(0). Else: obj +4 + 1; with the old scene obj vt+0x34(scene) (Add); a new hook (vtable
    /// 00B007A4, an empty list) replaces obj +0x88 (the old one vt+0(1)); this vt+0x38; each effect slot vt+0x5C(obj, -1).
    /// Then the old scene's reference from vt+0x3C (00941BF0 adds it) released (006F3604, on both paths) and
    /// InitializeShipVisualEffects 006FCB70.</summary>
    public void SetRenderObj(EnbRenderObjClass? obj, int baseId, float scale)
    {
        EnbObjectFaults.Wake(this);
        IEnbSceneClass? scene = null;
        if (RenderObject is { } old)
        {
            scene = old.GetScene();
            old.RemoveFromScene();
            old.ReleaseRef();
            RenderObject = null;
            for (int i = 0; i < EnbGameObjectEffectSlots.Count; i++) EffectSlots[i]?.Attach(null, -1);
        }
        Scale = scale;
        RenderObject = obj;
        BaseId = baseId;
        if (AttachmentController is { } controller)
        {
            obj?.AddRef();
            controller.RenderObjectChanged(baseId, obj);
            obj?.ReleaseRef();
        }
        if (RenderObject is not { } current)
        {
            SetRadius(0f);
        }
        else
        {
            current.AddRef();
            if (scene is not null) current.AddToScene(scene);
            var hook = new EnbGameObjectRenderHook();
            current.Hook?.Delete();
            current.Hook = hook;
            UpdateRadius();
            for (int i = 0; i < EnbGameObjectEffectSlots.Count; i++) EffectSlots[i]?.Attach(RenderObject, -1);
        }
        scene?.ReleaseRef();
        RenewEngines();
        InitializeShipVisuals();
    }

    /// <summary>The destructor 006F2FE0 (through vt+0 006F2F30), in its order: the data bound to the object (0079D390); each effect slot vt+0xA0(1), vt+0x70,
    /// released, cleared; the listeners told and the list gone (0073FB20); the Lego controller's children (00732690) and its reference; the render object out
    /// of its scene and released; the position state; the AuxData tree; the id -1; the six thrust jets. Then its own parts: the text +0xD8, the vector +0xC8,
    /// the vector +0xB8 (managed here, <see cref="PartChains0B8"/>), the registry's node (out of a list it is still in), the decal system +0x4C and the base
    /// 007250F0, which frees the mounts. The object's own block is the managed object.</summary>
    public virtual unsafe void Destroy()
    {
        EnbSharedDataRegistry.DeleteAllOf(this);
        for (int i = 0; i < EnbGameObjectEffectSlots.Count; i++)
        {
            if (EffectSlots[i] is not { } slot) continue;
            slot.SetEnding(1);
            slot.Deactivate();
            slot.ReleaseRef();
            EffectSlots[i] = null;
        }
        EnbObjectUpdateListener.TellRemoved(this);
        if (AttachmentController is { } controller)
        {
            controller.DestroyChildren();
            controller.Release();
            AttachmentController = null;
        }
        if (RenderObject is { } obj)
        {
            obj.RemoveFromScene();
            obj.ReleaseRef();
            RenderObject = null;
        }
        DropPositionStates();
        EnbAuxDataTrees.Delete(AuxDataTree);
        AuxDataTree = null;
        _objectId = uint.MaxValue;
        for (int i = 0; i < EnbThrustJetSlots.Count; i++)
        {
            ThrustJets[i]?.ReleaseRef();
            ThrustJets[i] = null;
        }
        Text0D8.Destruct();
        RegionMaterialDefs.Destruct();
        Unlink(this);
        Decals?.Destroy();
    }

    /// <summary>What went wrong with it; null as long as nothing did. Not in retail.</summary>
    public EnbObjectFault? Fault { get; internal set; }

    /// <summary>Its last step threw: where it is, is not known.</summary>
    public bool IsLeftOut => Fault is { StepFailed: true };

    /// <summary>The position state goes, and what stands behind it (<see cref="EnbPositionState.DeleteAll"/>).</summary>
    public unsafe void DropPositionStates()
    {
        EnbPositionState.DeleteAll(PositionState);
        PositionState = null;
    }

    /// <summary>006F3BF0(hidden): it is seen, or not. No render object: reported.</summary>
    public void SetHidden(bool hidden)
    {
        if (RenderObject == null) ReportAssertionFailure?.Invoke(0x00B93BDC, 0x00B93B80, 0x169);
        RenderObject?.SetHidden(hidden);
    }

    /// <summary>vt+0x34 = 006F3BA0(radius): +0x9C = radius.</summary>
    public virtual void SetRadius(float radius) => Radius = radius;

    /// <summary>vt+0x38 = 006F39F0 (fastcall): with a render object (+0xAC): cbasset.ini (BE6CF0, loaded on first use);
    /// \"BASE-%d\" (00B93BC0) of +0xA8; Radius (00B93BB8, 0.0) FSTP float into a local, RadiusAdjust (00B93BA8, 0.0) FSTP
    /// into +0xA0; +0xA4 not above 0.0 (FCOMP 00AE7244, TEST AH,0x41: equal and unordered too) ->
    /// ReportFailIfTriggered(\"Scale <= 0.0f\" 00B93B70, 00B93B80, 0x14B), +0xA4 = 1.0f; r = (Radius + +0xA0) * +0xA4 (FST
    /// float); below 0.0 (TEST AH,1: unordered too) -> ReportFailIfTriggered(\"radius < 0.0f\" 00B93B60, 00B93B80, 0x150),
    /// r = 0; vt+0x34(r).</summary>
    public virtual void UpdateRadius()
    {
        if (RenderObject is null) return;
        var ini = CBassetIni ??= (Files is { } files ? EnbRenderStateListStore.ReadIni(files, "cbasset.ini") : null)
            ?? EnbRetailIniDocument.Parse("");
        string? section = ini.NumberedSection("BASE-", BaseId);
        float radius = section is null ? 0f : EnbRetailIni.GetFloat(ini, section, "Radius", 0f);
        RadiusAdjust = section is null ? 0f : EnbRetailIni.GetFloat(ini, section, "RadiusAdjust", 0f);
        if (!(Scale > 0f))
        {
            ReportFailIfTriggered?.Invoke(0x00B93B70, 0x00B93B80, 0x14B);
            Scale = 1f;
        }
        float r = (radius + RadiusAdjust) * Scale;
        if (!(r >= 0f))
        {
            ReportFailIfTriggered?.Invoke(0x00B93B60, 0x00B93B80, 0x150);
            r = 0f;
        }
        SetRadius(r);
    }
}

/// <summary>The type 0x18 client object (0070E2E0, 0x224 bytes: 0070DBC0 = ConstructClientGameObject 006F2820, the dynamic object +0x188
/// (0044AC70, vtable 00B021B0) and the arrays +0x1AC, vtable 00B02294). Its render part is the client game object's. <para>The dynamic object is
/// the shared code's door to its collision engine (dynamic_obj.cpp, px*.cpp), and client.exe does not use that engine. The dynamic object makes a
/// proximity object (004560B0, 0x2C bytes), which makes a collision object (004557F0, 0x14), a box (0044B7D0, 0x20), a box with a callback
/// (00452780, 0x50) and a box that keeps a list (0044DB50, 0x30), each box with two ends of 0x2C. The only function that puts them in a list,
/// 00456660, has no call and no address anywhere in the file, nor has 0044B090, which moves them; the pair collisions 00453A40 and 00454730 hang
/// on 004575E0 and 0044AFB0, which has none either. So nothing ever asks the dynamic object's 42 slots or the last two transforms in +0x1AC
/// (0070E150), and none of it is here. Making it (0044AC70, 004560B0, 00456350) and freeing it (0044AE70, 00456500) write nothing outside those 11
/// blocks but the dynamic object's own +4 and +0x20. What the port does not have is therefore only the order of those blocks on the heap; nothing
/// may rest on it.</para></summary>
public sealed class EnbClientGameObjectType18 : EnbClientGameObject
{
    /// <summary>An object of the live view or a test, without a client.</summary>
    public EnbClientGameObjectType18() { }

    // vt+0x20 = 0070E4E0 is 0070E150 and one field more. 0070E150 keeps the transform at +0x1AC, for the collision engine that nothing reaches
    // (inventory, "Not reached"), and calls 006F3C60. The field, +0x20C, is the height above the land (sclient +0x1144, 00464600); no reader was
    // found: what else reads a +0x20C are avatars, windows and render objects. So its frame is the base's Process.

    /// <summary>0070E2E0 over 0070DBC0.</summary>
    public EnbClientGameObjectType18(IEnbGameObjectClient client, byte type, uint objectId) : base(client, type, objectId) { }

    /// <summary>+0x18C (the dynamic object's +4).</summary>
    public float ProximityRadius;

    /// <summary>vt+0x34 = 0070DCF0 (thunk 00404683): +0x18C = radius, then 006F3BA0.</summary>
    public override void SetRadius(float radius)
    {
        ProximityRadius = radius;
        base.SetRadius(radius);
    }
}
