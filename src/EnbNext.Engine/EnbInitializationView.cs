using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The view of the mode 2, in which the client is before a sector tells it where it is (the sclient's +0x1358; 0x50 bytes, vtable 00AED114, 00514CC0..00514E70): an interface with
/// one window, <see cref="EnbStartMenu"/>. It is no view of the client, so its window has none.</summary>
public sealed class EnbInitializationView : EnbUiView
{
    public override bool IsWaiting => true;

    /// <summary>+0x4C: its window.</summary>
    public EnbStartMenu? Menu4C;

    /// <summary>00514CC0(task) (RET 4): cameras of the kind 1.</summary>
    public EnbInitializationView() => ViewType18 = 1;

    /// <summary>vt+0 00514DB0 -> 00514DE0: the window let go, then the base's.</summary>
    public override void Destroy()
    {
        Menu4C?.Release();
        Menu4C = null;
        base.Destroy();
    }

    /// <summary>vt+4 0065A820, then vt+8 00514E70: the window made in the layer of the interface, loaded, and put into the view.</summary>
    public void Initialize()
    {
        InitializeClientViewRenderResources();
        var layer = new EnbRenderLayer();
        layer.SetScene(GetScene());
        layer.SetCamera(GetUiCamera());
        Menu4C = new EnbStartMenu(this, in layer);
        layer.Release();
        Menu4C.Load();
        Attach(Menu4C);
    }
}

/// <summary>A menu of five choices that only move (0xAC bytes, vtable 00AF30A8, 005B7AB0..005B7FC0): what is left in client.exe of a menu from before the front end. Its model "mu01" says what
/// is seen of it; without the model it is empty, where retail reads through a null pointer.</summary>
public sealed class EnbStartMenu : EnbMeshWindow
{
    /// <summary>005B7AB0(view, layer) (RET 8).</summary>
    public EnbStartMenu(EnbUiView view, in EnbRenderLayer layer) : base(new EnbBridgeInterfaceMesh("mu01", 2), view, in layer, 0xAC) { }

    /// <summary>vt+0x54 005B7C40: the buttons "MU01A.OPTION1" to "MU01A.OPTION5" (00B81F38..00B81EF8), which do 1 to 5.</summary>
    public override void Load()
    {
        if (Mesh84.Model1C is null) return;
        for (int i = 1; i <= 5; i++)
        {
            var button = new EnbUiButtonGadget(Mesh84, "MU01A.OPTION" + (char)('0' + i), in Layer88, 5, 3);
            Gadgets64.Add(button, i, View48, true, false);
            AddMeshGadget(button);
        }
    }

    /// <summary>vt+0x58 005B7EE0: opened; it moves by itself, and first it comes in.</summary>
    public override void Open()
    {
        if (Mesh84.Model1C is null) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenMesh();
            Mesh84.QueueOwnAnimation(0, "mu01a.mu01-idl", 1, 0, 0, 0, -1);
            Mesh84.QueueAnimation(0, 1, "mu01a.mu01-on", 0, 1, 0, 0, -1);
        }
        finally { sort.Close(); }
    }

    /// <inheritdoc/>
    public override void Close()
    {
        if (Mesh84.Model1C is not null) CloseMesh();
    }

    /// <summary>vt+0x68 005B7FC0(id) (RET 4): the choice moves, then it comes in again; false in any case.</summary>
    public override bool OnAction(int id)
    {
        if (id is < 1 or > 5) return false;
        Mesh84.QueueAnimation(0, 2, "mu01a.mu01-o" + (char)('0' + id), 0, 1, 0, 0, -1);
        Mesh84.QueueAnimation(0, 1, "mu01a.mu01-on", 0, 1, 0, 0, -1);
        return false;
    }
}
