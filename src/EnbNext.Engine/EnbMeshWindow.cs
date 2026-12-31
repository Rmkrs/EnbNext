using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A window whose look is one model with animations (0xAC bytes, vtable 00AF3390; the end of ui_mesh.cpp, 005BB250..005BB680): the base of about twenty-five windows (the
/// cockpit, the chat's, the maps', the stations'). Its model goes into the scene with the window and steps with it. Its gadgets are buttons on parts of the model (<see
/// cref="AddMeshGadget"/>); an item of the model's rows can switch them off while an animation runs. Type: base +0x84, +0xAC.</summary>
public abstract class EnbMeshWindow : EnbInterfaceWindow
{
    /// <summary>+0x84: the model with its rows; the window's own, destroyed with it.</summary>
    public EnbBridgeInterfaceMesh Mesh84;
    /// <summary>+0x88: the layer it is drawn in, which its buttons get.</summary>
    public EnbRenderLayer Layer88 = new();

    /// <summary>005BB320(mesh, client) (thunk 00407806, RET 8): in no view yet. <paramref name="size"/>: retail's size of the derived class.</summary>
    protected EnbMeshWindow(EnbBridgeInterfaceMesh mesh, IEnbInterfaceClient? client, uint size) : base(client, size) => Mesh84 = mesh;

    /// <summary>005BB250(mesh, view, layer) (thunk 0041835E, RET 0xC): in this view, in the layer's scene.</summary>
    protected EnbMeshWindow(EnbBridgeInterfaceMesh mesh, EnbUiView? view, in EnbRenderLayer layer, uint size) : base(view, layer.Scene1C, size)
    {
        Mesh84 = mesh;
        Layer88.Assign(in layer);
    }

    /// <summary>vt+0 005BB2F0 -&gt; 005BB3B0: the mesh, the layer, the base's.</summary>
    protected override void Destruct()
    {
        Mesh84?.Destroy();
        Mesh84 = null!;
        Layer88.Release();
        base.Destruct();
    }

    /// <summary>vt+0x7C 005BB470(view, open) (thunk 00411013, RET 8): the layer becomes the view's scene and camera (vt+0x50, vt+0x54), or none.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        Layer88.SetScene(view?.GetScene());
        Layer88.SetCamera(view?.GetUiCamera());
        SetViewBase(view, open);
    }

    /// <summary>005BB4F0(gadget) (thunk 0040D058, RET 4): one that <see cref="EnbBridgeInterfaceMesh.QueueChainShow"/> can switch on and off by its number; not counted.</summary>
    public void AddMeshGadget(EnbGadget gadget) => Mesh84.Chain20.AddHead(gadget);

    /// <summary>vt+0x58 005BB550: the model into the scene, on the window's own layer, then opened.</summary>
    public override void Open() => OpenMesh();

    /// <summary>005BB550.</summary>
    protected void OpenMesh()
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            if (Layer88.Scene1C is { } scene && !IsUnseen) Mesh84.AddModelToScene(scene);
            OpenBase();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 005BB5E0.</summary>
    public override void Close() => CloseMesh();

    /// <summary>005BB5E0: the model out of the scene, then closed.</summary>
    protected void CloseMesh()
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            Mesh84.RemoveModelFromScene();
            CloseBase();
        }
        finally { sort.Close(); }
    }

    /// <summary>Not in the original client: its model is in no scene: it works on, with its keys, and nobody sees it, nor hits the buttons on it.</summary>
    internal bool IsUnseen { get; private set; }

    internal virtual void SetUnseen(bool on)
    {
        if (on == IsUnseen) return;
        IsUnseen = on;
        if (!Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            if (on) Mesh84.RemoveModelFromScene();
            else if (Layer88.Scene1C is { } scene) Mesh84.AddModelToScene(scene);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x60 005BB660: <see cref="EnbBridgeInterfaceMesh.Step"/>.</summary>
    public override void Step() => Mesh84.Step();
}
