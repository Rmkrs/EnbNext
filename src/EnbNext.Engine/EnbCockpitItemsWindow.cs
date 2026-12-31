using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Who is told of the button of a <see cref="EnbCockpitItemsWindow"/>: the cockpit (+0xD0 of the window, 00581CE0).</summary>
public interface IEnbCockpitItemsOwner
{
    /// <summary>HandleCockpitTargetControlCallback 00581CE0(window) (thunk 0040C90A, RET 4).</summary>
    void OnItemsButton(EnbCockpitItemsWindow window);
}

/// <summary>What the player has found, in the cockpit: a wreck's hold or what he can mine, eight slots at a time with a scroll bar and the button that ends it (0xE4 bytes, vtable 00AF0E80, constructor 005850E0; ui_cpit_inv.cpp). It folds out when it opens;
/// when it closes it is gone at once, and only begins to fold. A press on a slot takes what is in it (<see cref="EnbInventoryWindow"/>). <para>The rest of ui_cpit_inv.cpp up to the question window is dead: 00585840 (the same folding), 00585A80..00586310
/// without what the looks of a character use (<see cref="EnbLooksControls"/>), and with the constructor 00586240 the window of the ship's lights from 005863D0 on (vtable 00AF1020), up to 00587570, which is the question window's. So is the window of the
/// mounts, 005C7470..005C88C0 (ui_mount.cpp, vtable 00AF3EC8): it is made by 0058B680 only, which nothing calls.</para> Type: base +0xD0, +0xE4.</summary>
public sealed unsafe partial class EnbCockpitItemsWindow : EnbInventoryWindow
{
    /// <summary>00B7EB18: ui_cpit_inv.cpp.</summary>
    private const uint File = 0x00B7EB18;

    /// <summary>The numbers of its gadgets: the button, the scroll bar; the slots have 1 to 8.</summary>
    public const int ButtonNumber = 9, SliderNumber = 10, SlotCount = 8;

    /// <summary>+0xD0: the cockpit, not counted.</summary>
    private readonly IEnbCockpitItemsOwner? _ownerD0;
    /// <summary>+0xD4: its model; there after <see cref="Load"/>.</summary>
    public EnbBridgeInterfaceMesh? MeshD4 { get; private set; }
    /// <summary>+0xD8: the button; +0xDC: the scroll bar.</summary>
    public EnbUiButtonGadget? ButtonD8 { get; private set; }
    public EnbInventorySliderGadget? SliderDC { get; private set; }
    /// <summary>+0xE0: it is folded out, or on its way there; +0xE1: it moves.</summary>
    public bool UnfoldedE0 { get; private set; }
    public bool FoldsE1 { get; private set; }

    /// <summary>005850E0(cockpit, client, kind) (thunk 0040F704, RET 0xC): the kinds are 2, a wreck's hold, and 4, what is mined (0057DD20).</summary>
    public EnbCockpitItemsWindow(IEnbCockpitItemsOwner? owner, IEnbInterfaceClient? client, EnbInventoryWindowKind kind) : base(client, kind, 0xE4) => _ownerD0 = owner;

    /// <summary>vt+0x54 00585500 (raw): the model PSI09A, eight slots, the button "X_SPECIALS", the scroll bar for two columns of four, and the background. Without the model nothing more (reported, "!robj" 00B7200C, line 0x66).</summary>
    public override void Load()
    {
        base.Load();
        MeshD4 = new EnbBridgeInterfaceMesh("PSI09A", 1);
        if (MeshD4.Model1C is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, File, 0x66);
            return;
        }
        model.AddRef();
        AddSlots(model, "PSI09A.s%02d", SlotCount);
        ButtonD8 = new EnbUiButtonGadget(MeshD4, "X_SPECIALS", 0x55, 3);
        ButtonD8.SetLocalizedTooltip("UI_CPIT\0"u8, "X_SPECIALS\0"u8);
        Gadgets64.Add(ButtonD8, ButtonNumber, View48, true, false);
        SliderDC = new EnbInventorySliderGadget(this);
        SliderDC.Attach(model, true, 0);
        SliderDC.SetSlots(4, 2);
        Gadgets64.Add(SliderDC, SliderNumber, View48, true, false);
        AddBackground(model, 0xFFF);
        model.ReleaseRef();
    }

    /// <summary>vt+0 005851E0 -&gt; 00585210 (decompile).</summary>
    protected override void Destruct()
    {
        MeshD4?.Destroy();
        MeshD4 = null;
        ButtonD8 = null;
        SliderDC = null;
        base.Destruct();
    }

    /// <summary>vt+0x58 005852D0 (raw): it folds out, before every other window. In no view: reported ("!_View" 00B793DC, line 0x4C), and nothing is shown.</summary>
    public override void Open()
    {
        ReadyLootAll();
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            base.Open();
            if (View48 is null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B793DC, File, 0x4C);
                return;
            }
            MeshD4!.AddModelToScene(View48.GetScene()!);
            if (!UnfoldedE0) Fold();
            ButtonD8!.SetEnabled(true);
            Client40!.GetSClient()!.Gadgets1278!.BringToFront(Key);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 00585440 (raw).</summary>
    public override void Close()
    {
        _all.Stop();
        ButtonD8!.SetEnabled(false);
        if (UnfoldedE0) Fold();
        MeshD4!.RemoveModelFromScene();
        base.Close();
    }

    // In 005852D0 and 00585440: the other way than it is.
    private void Fold()
    {
        MeshD4!.DeleteItems(-1);
        MeshD4.ClearOwnItems();
        UnfoldedE0 = !UnfoldedE0;
        byte back = UnfoldedE0 ? (byte)0 : (byte)1;
        MeshD4.QueueAnimation(0, back, "PSI09A.PSI09A-1", 0, 0, back, 0, -1);
        FoldsE1 = true;
    }

    /// <summary>vt+0x60 005857C0 (raw): when it has folded out, the scroll bar gets its place.</summary>
    public override void Step()
    {
        MeshD4!.Step();
        if (FoldsE1 && MeshD4.IsAnimationOver(0, !UnfoldedE0))
        {
            SliderDC!.Layout(false);
            FoldsE1 = false;
            _allPlaced = false;
        }
        base.Step();
        StepLootAll();
    }

    /// <summary>vt+0x68 00585780(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        if (id == LootAllNumber) PressLootAll();
        else if (id == ButtonNumber) _ownerD0?.OnItemsButton(this);
        else if (id != SliderNumber) return base.OnAction(id);
        return true;
    }
}
