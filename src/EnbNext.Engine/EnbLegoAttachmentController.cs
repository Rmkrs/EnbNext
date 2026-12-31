using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The game object's Lego attachment controller (+0xB4): ConstructClientObjectLegoAttachmentController 00401AFA
/// (vtable 00B030A0, parent interface 00B03094) over the Lego node 00729FC0 (an empty path, 1): +0xA0 the game object,
/// +0xA4 its Legos AuxData property, +0xA8 an allocator byte, +0xAC..+0xB4 a vector of bone name chains (0x14 each), one
/// per element of that property (+0x1AC..+0x1B0). Its own slots: vt+4 007324C0, vt+0x1C 00732650 (the Legos AuxData
/// handler), vt+0x48 00732750. Functions: 00401AFA, 00732690, 00732750, 007324C0, 007324F0, 00732650, 00732790, 00732880</summary>
public sealed unsafe class EnbLegoAttachmentController : EnbLegoNode, IEnbGameObjectAttachmentController
{
    /// <summary>+0xA0</summary>
    public readonly EnbClientGameObject GameObject;

    /// <summary>+0xA4: the Legos AuxData property (null: none found).</summary>
    public EnbLegosAuxData* Legos { get; private set; }

    /// <summary>+0xAC..+0xB4</summary>
    public readonly EnbStdVector<EnbStdVector<string>> LegoChains = new();

    /// <summary>00401AFA(game object): 00729FC0(empty chain, 1); +0xA0 = the object, +0xA4 = 0, the vector empty. No
    /// AuxData (+0x88) -> ReportAssertionFailure(\"client_object->AuxData\" 00B95210, 00B9522C, 0x27); with one, the
    /// \"Legos\" (00B93E0C) property (GetOrCreateAuxDataLookup / FindAuxDataByName; another type: ReportAssertionFailure
    /// 0x9B and none) into +0xA4; found: the vector resized to its element count with empty chains (the vector starts
    /// empty, so only the grow path runs).</summary>
    public EnbLegoAttachmentController(EnbClientGameObject gameObject) : base(default, 1)
    {
        GameObject = gameObject;
        if (gameObject.AuxDataTree != null)
        {
            EnbAuxDataName name = default;
            name.Construct(EnbAuxDataNames.Legos);
            Legos = (EnbLegosAuxData*)EnbAuxDataTrees.FindObject(gameObject.AuxDataTree, &name);
        }
        else ReportAssertionFailure?.Invoke(0x00B95210, 0x00B9522C, 0x27);
        if (Legos == null) return;
        for (int i = Legos->Attachments.Count; i > 0; i--) LegoChains.PushBack(new EnbStdVector<string>());
    }

    /// <summary>vt+0x20 0072A7C0 (the node's).</summary>
    public void RenderObjectChanged(int baseId, EnbRenderObjClass? renderObject) => SetRenderObject(baseId, renderObject);

    /// <summary>vt+0x1C 00732650 (fastcall): +0xA4 set and its +0x70 above 1 (unsigned) -> 00732790; then the node's
    /// 0072A700 (each child's vt+0x1C).</summary>
    public override void Update()
    {
        if (Legos != null && Legos->Object.Property.State > 1) ApplyAuxData();
        base.Update();
    }

    /// <summary>00732790 (fastcall): no +0xA4 -> ReportFailIfTriggered(\"!AuxData\" 00B95284, 00B9522C, 0x4F); its +0x70
    /// 0 -> (\"!AuxData->Is_Valid\" 00B95268, 0x50). The scale state +0x10C above 1 -> this vt+0x10(+0x120). The
    /// Attachments state +0x194 above 1: n = the element count (read once), each element i &lt; n (re-read through
    /// +0xA4) whose +0x70 is above 1 -> 00732880(i); then InitializeShipVisualEffects 006FCB70(+0xA0). The states are
    /// compared unsigned (JBE).</summary>
    public void ApplyAuxData()
    {
        if (Legos == null)
        {
            ReportFailIfTriggered?.Invoke(0x00B95284, 0x00B9522C, 0x4F);
            return;
        }
        if (Legos->Object.Property.State == 0)
        {
            ReportFailIfTriggered?.Invoke(0x00B95268, 0x00B9522C, 0x50);
            return;
        }
        if (Legos->Scale.Property.State > 1) SetScale(Legos->Scale.Value);
        if (Legos->Attachments.Property.State <= 1) return;
        int n = Legos->Attachments.Count;
        for (int i = 0; i < n; i++)
            if (Legos->Attachments.Begin[i]->State > 1) ApplyAttachment(i);
        GameObject.InitializeShipVisuals();
    }

    /// <summary>00732880(i) (thiscall RET 4). No +0xA4 -> ReportFailIfTriggered(\"!AuxData\" 00B95284, 00B9522C, 0x69); i not below the element
    /// count -> (00B95290, 0x6A). e = element i, c = the chain +0xAC[i], n = none, make = 0. e's bone name state above 1: a copy of c, not empty
    /// -> this vt+0x34(copy) (the removed node released); c = 00843970(e's bone name text) (00843E80 copies it in); make = 1. Else the type state
    /// below 2: the asset state below 2 -> nothing; else n = this vt+0x28(c); none -> make = 1; found: the game object's client (+0x7C) none ->
    /// ReportFailIfTriggered(\"!client\" 00B76408, 0x94), n released, done; else 00729770(client, e's asset, this vt+0xC); no render object or an
    /// id below 0 -> this vt+0x34(c) (released), the render object and n released, done; else n vt+0x20(id, it), the render object released. Else
    /// (type state above 1): c not empty -> this vt+0x34(c) (released); make = 1. Then named = e's data state above 1. make 0: n = this vt+0x28(c)
    /// (the old n released after). make 1: no client -> ReportAssertionFailure(\"client\" 00B82004, 0xAE); else n = 007294D0(c, e's type, e's
    /// asset, client, this vt+0xC), none -> done; this vt+0x30(n), named = 1. Last, with n: named -> n vt+0x3C(e's data text); n
    /// released.</summary>
    public void ApplyAttachment(int index)
    {
        if (Legos == null)
        {
            ReportFailIfTriggered?.Invoke(0x00B95284, 0x00B9522C, 0x69);
            return;
        }
        if ((uint)index >= (uint)Legos->Attachments.Count)
        {
            ReportFailIfTriggered?.Invoke(0x00B95290, 0x00B9522C, 0x6A);
            return;
        }
        var e = (EnbAttachmentAuxData*)Legos->Attachments.Begin[index];
        var chain = LegoChains[index];
        EnbLegoNode? n = null;
        bool make = false;
        if (e->BoneName.Property.State > 1)
        {
            // 00843B50's stack copy of c, read once by vt+0x34 and freed: read in place.
            if (chain.Count != 0) RemoveChild(chain)?.Release();
            EnbLegoFactory.ParseChain(chain, e->BoneName.Value);
            make = true;
        }
        else if (e->Type.Property.State < 2)
        {
            if (e->Assets.Property.State >= 2)
            {
                n = FindChild(chain);
                if (n is not null)
                {
                    if (GameObject.Client is not { } client)
                    {
                        ReportFailIfTriggered?.Invoke(0x00B76408, 0x00B9522C, 0x94);
                        n.Release();
                        return;
                    }
                    var (id, robj) = EnbLegoFactory.CreateAssetRenderObject(client, e->Assets.Value, GetScale());
                    if (robj is null || id < 0)
                    {
                        RemoveChild(chain)?.Release();
                        robj?.ReleaseRef();
                        n.Release();
                        return;
                    }
                    n.SetRenderObject(id, robj);
                    robj.ReleaseRef();
                }
                else make = true;
            }
        }
        else
        {
            if (chain.Count != 0) RemoveChild(chain)?.Release();
            make = true;
        }
        bool named = e->Data.Property.State > 1;
        if (!make)
        {
            var found = FindChild(chain);
            n?.Release();
            n = found;
        }
        else if (GameObject.Client is not { } client)
        {
            ReportAssertionFailure?.Invoke(0x00B82004, 0x00B9522C, 0xAE);
        }
        else
        {
            n = EnbLegoFactory.CreateLego(chain, e->Type.Value, e->Assets.Value, client, GetScale());
            if (n is null) return;
            AddChild(n);
            named = true;
        }
        if (n is null) return;
        if (named) n.SetName(e->Data.Value);
        n.Release();
    }

    /// <summary>vt+0x48 00732750: the game object's (+0xA0) vt+0x34 with this vt+0x14 (FSTP float); once 0072A340 put the
    /// node's vtable back, the node's 0072CB90.</summary>
    protected override void OnRadiusChanged()
    {
        if (BaseVtable) base.OnRadiusChanged();
        else GameObject.SetRadius(GetRadius());
    }

    /// <summary>00732690 (thunk 00409408's call): 0072C8B0 into a local vector, then each node in it released.</summary>
    public void DestroyChildren()
    {
        var collected = new List<EnbLegoNode>();
        Collect(collected);
        foreach (var node in collected) node.Release();
    }

    /// <summary>vt+4 007324C0 -> 007324F0: 0072C8B0 into a local vector, each node released; +0xA4 = 0; each chain of
    /// +0xAC..+0xB0 destroyed (vt+0(0)) and the vector freed; then the node's 0072A340.</summary>
    protected override void Destruct()
    {
        var collected = new List<EnbLegoNode>();
        Collect(collected);
        foreach (var node in collected) node.Release();
        Legos = null;
        LegoChains.Erase(0, LegoChains.Count);
        base.Destruct();
    }
}
