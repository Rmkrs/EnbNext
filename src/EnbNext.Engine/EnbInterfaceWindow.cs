using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The player's keys of one client (the entry's +8 in the table 00BE7BE4 of control_keys_manager.cpp, 00719E80): what a window takes its keys
/// from.</summary>
public interface IEnbClientKeys
{
    /// <summary>The key it sends <see cref="EnbKeysChangedEvent"/> with on <see cref="EnbInterfaceWindow.KeySignals"/>, its address in retail.</summary>
    nuint SignalKey { get; }
    /// <summary>0071A960(list, name, id, flags), in a window's AddKeys: the player's keys for the name (a section of control_keys.ini) go into the list with the window's id
    /// for them, the flags (0x400 Alt) beside their own. How many; -1 without such a name.</summary>
    int AddKeys(EnbWindowKeys list, ReadOnlySpan<byte> name, int id, ushort flags = 0) => -1;
    /// <summary>0071AB40(list, name, flags), in a window's RemoveKeys: the way back.</summary>
    int RemoveKeys(EnbWindowKeys list, ReadOnlySpan<byte> name, ushort flags = 0) => -1;
}

/// <summary>The player's keys changed (sent on 00BE7C08 with the client's keys as the sender). Type: +0x4.</summary>
public struct EnbKeysChangedEvent;

/// <summary>A window: the base of everything on the screen that has gadgets (0x84 bytes, vtable 00AEEF98, 34 slots, 117 classes on it; intrface.cpp 00540A90..00541DC0). It lies in a
/// view as one layer; its render objects are in the view's scene and its gadgets in the view's list while it is open. <para>A derived class: the constructor makes it, not open and not
/// in the view's step; vt+0x54 <see cref="Load"/> makes its objects and gadgets (put into <see cref="Objects58"/> and <see cref="Gadgets64"/>); <see cref="EnbView.Attach"/> or <see
/// cref="SetView"/> gives it to a view, which steps it from then on; <see cref="Open"/> and <see cref="Close"/>; an event of a gadget with an id, or of a key, comes to <see
/// cref="OnAction"/>. Freed when its count goes to 0 (<see cref="Release"/>): it must have left its view before (<see cref="SetView"/>(null, false)).</para> <para>Managed with its
/// gadgets. Under it retail has GClass (004A1880, 0x38 bytes; gclass.cpp): no window class has a slot of its own there, and all it does is to let go of who aims at it, which nobody
/// does with a window; not ported.</para> Type: +0x84.</summary>
public abstract class EnbInterfaceWindow : IEnbMainViewInterface, IEnbLocalInterface, IEnbLocalInterfaceOwner, IEnbInputAction
{
    /// <summary>00B793AC: intrface.cpp.</summary>
    private const uint File = 0x00B793AC;

    /// <summary>0071B0F0: 00BE7C08, the map the player's keys send on.</summary>
    public static readonly EnbSignalMap KeySignals = new();

    private static readonly EnbSignalHandler<EnbGadgetGroupToFrontEvent> OnGroup =
        static (object target, ref EnbGadgetGroupToFrontEvent e, nuint key, object? sender) => ((EnbInterfaceWindow)target).OnGroupToFront(key);
    private static readonly EnbSignalHandler<EnbKeysChangedEvent> OnKeys =
        static (object target, ref EnbKeysChangedEvent e, nuint key, object? sender) => ((EnbInterfaceWindow)target).OnKeysChanged(sender as IEnbClientKeys);

    /// <summary>Its address in retail: the group of its gadgets and its key on the signal map; 0 once it is freed.</summary>
    public nuint Key { get; private set; }

    /// <summary>+0x3C: the count, 1 for the maker.</summary>
    public int Count3C { get; set; } = 1;
    /// <summary>+0x40: the client.</summary>
    public IEnbInterfaceClient? Client40;
    /// <summary>+0x44: the scene of its view, counted.</summary>
    public IEnbSceneClass? Scene44;
    /// <summary>+0x48: its view, not counted.</summary>
    public EnbUiView? View48;
    /// <summary>+0x4C: the keys it takes.</summary>
    public readonly EnbWindowKeys Keys4C = new();
    /// <summary>+0x58: its render objects.</summary>
    public readonly EnbWindowObjects Objects58 = new();
    /// <summary>+0x64: its gadgets.</summary>
    public readonly EnbWindowGadgets Gadgets64 = new();
    /// <summary>+0x74: its layer: 0 one of its own, 1 the view's top layer, 2 the bottom one.</summary>
    public int Layer74;
    /// <summary>+0x78: the window whose layer and group of gadgets it is in; itself unless <see cref="JoinWindow"/> names another.</summary>
    public EnbInterfaceWindow Local78;
    /// <summary>+0x7C: it is open.</summary>
    public bool Open7C;
    /// <summary>+0x80: while it is covered: a gadget nobody can hit, which keeps its place among the groups.</summary>
    public EnbRectGadget? Cover80;

    IEnbGadgetView? IEnbLocalInterface.View48 => View48;
    int IEnbLocalInterface.Layer74 => Layer74;
    IEnbLocalInterface? IEnbLocalInterfaceOwner.Local78 => Local78;

    /// <summary>InterfaceScreenBaseCtor 00540A90(view, scene) (thunk 00406433, RET 8): in this view, but not in its step yet; the scene counted, the client the view's, a
    /// layer of its own on top. A view without the interface's scene or its list is asserted ("" 00B793A8, line 0x54). <paramref name="size"/>: retail's size of the
    /// derived class.</summary>
    protected EnbInterfaceWindow(EnbUiView? view, IEnbSceneClass? scene, uint size)
    {
        Local78 = this;
        Key = EnbSignalMap.NewKey(size);
        Scene44 = scene;
        View48 = view;
        scene?.AddRef();
        if (view is not null)
        {
            if (view.GetSortList() is { } list) list.PushInterface(this);
            else EnbRetailReport.ReportAssertionFailure(0x00B793A8, File, 0x54);
        }
        Client40 = view?.AsClientView()?.Client4C;
        EnbSignalMap.Interface.Connect(Key, this, OnGroup);
    }

    /// <summary>ConstructInterfaceViewBase 00540D30(client) (RET 4): in no view yet; <see cref="SetView"/> gives it one.</summary>
    protected EnbInterfaceWindow(IEnbInterfaceClient? client, uint size)
    {
        Local78 = this;
        Key = EnbSignalMap.NewKey(size);
        Client40 = client;
        EnbSignalMap.Interface.Connect(Key, this, OnGroup);
    }

    // ---- the slots ----

    /// <summary>vt+0 00540D00 -&gt; 00540E90, the destructor, when the count goes to 0: still in a view is asserted ("!View" 00B793DC, line 0x8D); closed when it is open; the
    /// scene, the signal, the gadgets, the objects and the keys. A derived class frees its own parts first.</summary>
    protected virtual void Destruct()
    {
        if (View48 is not null) EnbRetailReport.ReportAssertionFailure(0x00B793DC, File, 0x8D);
        if (Open7C) CloseBase();
        Scene44?.ReleaseRef();
        Scene44 = null;
        EnbSignalMap.Interface.Disconnect(Key, this, OnGroup);
        Gadgets64.Destroy();
        Objects58.Destroy();
        Keys4C.Destroy();
        EnbSignalMap.FreeKey(Key);
        Key = 0;
    }

    /// <summary>vt+0x54 00515690: makes what is in it; nothing here (it calls GClass's vt+0x10, which needs a node no window has).</summary>
    public virtual void Load() { }

    /// <summary>vt+0x58: opens it.</summary>
    public virtual void Open() => OpenBase();

    /// <summary>AttachAndActivateInterfaceView 00541010 (thunk 0040B9FB; raw): covered is asserted ("!PartialDeactivatedGadget" 00B793EC, line 0xB1). Not open yet and in a view with a
    /// scene: with the sort list on its layer, its layer comes to the top, the objects go into the scene, the gadgets into the list, the player's keys are
    /// asked for (vt+0x70) and taken. A view without the sort list: reported ("issl" 00B793E4, line 0xBF).</summary>
    protected void OpenBase()
    {
        if (Cover80 is not null) EnbRetailReport.ReportAssertionFailure(0x00B793EC, File, 0xB1);
        if (Open7C || View48 is not { } view || Scene44 is null) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            if (view.GetSortList() is not { } list)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B793E4, File, 0xBF);
                return;
            }
            list.RaiseInterface(this);
            Objects58.AddToScene();
            Gadgets64.Show(view.Dispatcher04, this, Local78);
            var keys = FindKeys();
            AddKeys(keys);
            if (keys is not null) KeySignals.Connect(keys.SignalKey, this, OnKeys);
            Keys4C.Show(view.Dispatcher04, this, this);
            Open7C = true;
        }
        finally { sort.Close(); }
        EnbOwnSmallMenus.WindowOpened(this);
    }

    /// <summary>00719E80(the client's vt+0x18): its keys; none without a client, or before the key manager is there.</summary>
    private IEnbClientKeys? FindKeys() => EnbChatGadget.Keys?.GetClientKeys(Client40?.GetSClient());

    /// <summary>vt+0x5C: closes it.</summary>
    public virtual void Close() => CloseBase();

    /// <summary>00541210 (raw): covered is asserted (line 0xE2); open: the way back.</summary>
    protected void CloseBase()
    {
        if (Cover80 is not null) EnbRetailReport.ReportAssertionFailure(0x00B793EC, File, 0xE2);
        if (!Open7C || View48 is not { } view) return;
        var keys = FindKeys();
        Keys4C.Hide(view.Dispatcher04, this);
        if (keys is not null) KeySignals.Disconnect(keys.SignalKey, this, OnKeys);
        RemoveKeys(keys);
        Gadgets64.Hide(view.Dispatcher04, Local78);
        Objects58.RemoveFromScene();
        Open7C = false;
    }

    /// <summary>Not in the original client: the change makes that it has other keys: the old ones go before it, the new ones come behind it.</summary>
    private protected void WithOtherKeys(Action change)
    {
        if (!Open7C || View48 is not { } view || FindKeys() is not { } keys)
        {
            change();
            return;
        }
        Keys4C.Hide(view.Dispatcher04, this);
        RemoveKeys(keys);
        change();
        AddKeys(keys);
        Keys4C.Show(view.Dispatcher04, this, this);
    }

    /// <summary>vt+0x60 00540C70: the step of a frame while it is open.</summary>
    public virtual void Step() { }

    /// <summary>vt+0x64 005156B0: the step of a frame while it is not.</summary>
    public virtual void StepClosed() { }

    /// <summary>vt+0x68 005156D0(id) (RET 4): a gadget with an id was used, or a key was pressed; true: it is used up.</summary>
    public virtual bool OnAction(int id) => false;

    /// <summary>vt+0x70 00515710(keys) (RET 4): fills <see cref="Keys4C"/>.</summary>
    protected virtual void AddKeys(IEnbClientKeys? keys) { }

    /// <summary>vt+0x74 00515730(keys) (RET 4): empties it.</summary>
    protected virtual void RemoveKeys(IEnbClientKeys? keys) { }

    /// <summary>vt+0x78 00515750(packet 0x75) (RET 4): true: the window takes what the global server has refused; only 006288C0 (the ship of a new character) has it.</summary>
    public virtual unsafe bool Slot78(Packets.EnbGlobalErrorPacket* packet) => false;

    /// <summary>vt+0x7C: another view, or none.</summary>
    public virtual void SetView(EnbUiView? view, bool open) => SetViewBase(view, open);

    /// <summary>ClientView_SetActiveInterface 005412F0(view, open) (thunk 0040E476, RET 8; raw): the view it is in: opened when that is asked. Another one: closed first; out of
    /// the old view's layers and windows; into the new one's, with its scene, its gadgets and objects changed over, a client when it has none; opened when that is asked. A
    /// view without a sort list is asserted (lines 0x11A and 0x123).</summary>
    protected void SetViewBase(EnbUiView? view, bool open)
    {
        if (view == View48)
        {
            if (view is not null && open) Open();
            return;
        }
        if (Open7C) Close();
        Count3C++;
        if (View48 is { } before)
        {
            if (before.GetSortList() is { } list) list.PopInterface(this);
            else EnbRetailReport.ReportAssertionFailure(0x00B793A8, File, 0x11A);
            before.Detach(this);
        }
        View48 = view;
        if (view is null)
        {
            Scene44?.ReleaseRef();
            Scene44 = null;
        }
        else
        {
            if (view.GetSortList() is { } list) list.PushInterface(this);
            else EnbRetailReport.ReportAssertionFailure(0x00B793A8, File, 0x123);
            Client40 ??= view.AsClientView()?.Client4C;
            var scene = view.GetScene();
            scene?.AddRef();
            Scene44?.ReleaseRef();
            Scene44 = scene;
            Gadgets64.SetView(view);
            Objects58.SetScene(scene);
            view.Attach(this);
            if (open) Open();
        }
        Release();
    }

    /// <summary>vt+0x80 00541550 (raw): it stays open, but its gadgets and objects are away, with one empty gadget in their place. Covered already: reported
    /// ("PartialDeactivatedGadget" 00B79418, line 0x140); not open: reported ("!Active" 00B7940C, line 0x141).</summary>
    public virtual void Cover()
    {
        if (Cover80 is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B79418, File, 0x140);
            return;
        }
        if (!Open7C || View48 is not { } view)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7940C, File, 0x141);
            return;
        }
        Cover80 = new EnbRectGadget(0, 0, 0, 0, 0);
        Cover80.AddToList(view.Gadgets2C, Local78.Key);
        Gadgets64.Hide(view.Dispatcher04, Local78);
        Objects58.RemoveFromScene();
    }

    /// <summary>vt+0x84 00541690 (raw): the way back, with the sort list on its layer. Not covered: reported (line 0x14C); not open: reported (line 0x14D).</summary>
    public virtual void Uncover()
    {
        if (Cover80 is not { } cover)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B793EC, File, 0x14C);
            return;
        }
        if (!Open7C || View48 is not { } view)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7940C, File, 0x14D);
            return;
        }
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            Objects58.AddToScene();
            Gadgets64.Show(view.Dispatcher04, this, Local78);
            cover.RemoveFromList(view.Gadgets2C);
            EnbGadget.Destroy(cover);
            Cover80 = null;
        }
        finally { sort.Close(); }
    }

    // ---- what is no slot ----

    /// <summary>The inline release (+0x3C - 1; at 0 +0x38 vt+0).</summary>
    public void Release()
    {
        if (--Count3C == 0) Destruct();
    }

    /// <summary>005417D0(window) (RET 4): its layer and its gadgets go with the one that window is with; none: with its own.</summary>
    public void JoinWindow(EnbInterfaceWindow? window) => Local78 = window?.Local78 ?? this;

    /// <summary>00541800: the list with the layers of its view.</summary>
    public EnbUiLayeredSortList? GetSortList() => View48?.GetSortList();

    /// <summary>00541930: its layer comes to the top; without a list reported ("" 00B79448, line 0x1BF).</summary>
    public void BringToFront()
    {
        if (GetSortList() is { } list) list.RaiseInterface(this);
        else EnbRetailReport.ReportFailIfTriggered(0x00B79448, File, 0x1BF);
    }

    /// <summary>005418C0(event, group) (thunk 00403A1C, RET 8; raw): a click brought its gadgets to the front, and so its layer (line 0x1AA).</summary>
    private void OnGroupToFront(nuint group)
    {
        if (group != Key) return;
        if (GetSortList() is { } list) list.RaiseInterface(this);
        else EnbRetailReport.ReportFailIfTriggered(0x00B79448, File, 0x1AA);
    }

    /// <summary>00541830(event, keys) (thunk 00409BD3, RET 8; raw): the keys taken anew; none: reported ("!key_manager" 00B79438, line 0x191).</summary>
    private void OnKeysChanged(IEnbClientKeys? keys)
    {
        if (keys is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B79438, File, 0x191);
            return;
        }
        if (View48 is not { } view) return;
        Keys4C.Hide(view.Dispatcher04, this);
        RemoveKeys(keys);
        AddKeys(keys);
        Keys4C.Show(view.Dispatcher04, this, this);
    }

    /// <summary>+0x70 (0xC bytes, vtable 00AEEF70) vt+8 00540C90: the window's vt+0x68.</summary>
    bool IEnbInputAction.Do(int id) => OnAction(id);

    // ---- as the views call it ----

    bool IEnbMainViewInterface.Byte7C => Open7C;
    void IEnbMainViewInterface.Vt58() => Open();
    void IEnbMainViewInterface.Vt5C() => Close();
    void IEnbMainViewInterface.Vt60() => Step();
    void IEnbMainViewInterface.Vt64() => StepClosed();
    void IEnbMainViewInterface.Vt7C() => SetView(null, false);
    void IEnbMainViewInterface.Delete38() => Destruct();
    void IEnbMainViewInterface.Vt88(EnbRenderObjClass? obj) { }
}
