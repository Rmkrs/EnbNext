using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The render objects of a window (+0x58, 0xC bytes, vtable 00AFC89C; intrlist.cpp): they are in the scene while the window is open. The list
/// is one of the node pool's (<see cref="EnbSList{T}"/>), the last one added first. Managed: the objects are counted render objects. Type:
/// +0xC.</summary>
public sealed class EnbWindowObjects
{
    /// <summary>00B8FD5C: intrlist.cpp.</summary>
    internal const uint File = 0x00B8FD5C;

    /// <summary>An entry (8 bytes): +0 the object and +4 its scene, both counted.</summary>
    private sealed class Entry
    {
        public EnbRenderObjClass? Object;
        public IEnbSceneClass? Scene;
    }

    private readonly EnbSList<Entry> _list = new();

    /// <summary>How many there are.</summary>
    public int Count
    {
        get
        {
            int count = 0;
            for (var node = _list.Head; node is not null; node = node.Next0) count++;
            return count;
        }
    }

    /// <summary>00686CC0(object, scene) (thunk of RET 8; 00686DA0 for a counted pointer): both counted.</summary>
    public void Add(EnbRenderObjClass? robj, IEnbSceneClass? scene)
    {
        robj?.AddRef();
        scene?.AddRef();
        _list.AddHead(new Entry { Object = robj, Scene = scene });
    }

    private static void Free(Entry entry)
    {
        if (entry.Object is null) EnbRetailReport.ReportAssertionFailure(0x00B821B8, File, 0x27);
        entry.Object?.ReleaseRef();
        entry.Object = null;
        entry.Scene?.ReleaseRef();
        entry.Scene = null;
    }

    /// <summary>00686DD0(object) (RET 4; raw): the object goes. Retail then frees EVERY entry it comes by, those of the other objects too, and leaves
    /// them in the list; nobody is meant to read them again. Here only the object's own goes, which is the same for a list of one.</summary>
    public void Remove(EnbRenderObjClass? robj)
    {
        for (var node = _list.Head; node is not null;)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            node = node.Next0;
            if (entry.Object != robj) continue;
            _list.Remove(entry);
            Free(entry);
        }
    }

    /// <summary>00686E90: each object into its scene; one without a scene is reported ("!Scene" 00B8FD8C, line 0x2E).</summary>
    public void AddToScene()
    {
        for (var node = _list.Head; node is not null; node = node.Next0)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            if (entry.Scene is null) EnbRetailReport.ReportFailIfTriggered(0x00B8FD8C, File, 0x2E);
            else entry.Object?.AddToScene(entry.Scene);
        }
    }

    /// <summary>00686EE0: each object out of its scene.</summary>
    public void RemoveFromScene()
    {
        for (var node = _list.Head; node is not null; node = node.Next0) EnbSList<Entry>.DataOf(node).Object?.RemoveFromScene();
    }

    /// <summary>00686F10(scene) (RET 4): another scene for all. An object that is in one is reported ("RObj->Peek_Scene()" 00B8FD94, line 0x3A) and
    /// taken out.</summary>
    public void SetScene(IEnbSceneClass? scene)
    {
        for (var node = _list.Head; node is not null; node = node.Next0)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            if (entry.Object?.PeekScene() is not null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B8FD94, File, 0x3A);
                entry.Object.RemoveFromScene();
            }
            scene?.AddRef();
            entry.Scene?.ReleaseRef();
            entry.Scene = scene;
        }
    }

    /// <summary>00686B80, the destructor: every object and scene released. An entry without an object is asserted ("RObj" 00B821B8, line 0x27).</summary>
    public void Destroy()
    {
        for (var node = _list.Head; node is not null;)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            node = node.Next0;
            _list.Remove(entry);
            Free(entry);
        }
        _list.RemoveAll();
    }
}

/// <summary>The gadgets of a window (+0x64, 0xC bytes, vtable 00AFC8DC; intrlist.cpp): while the window is open the shown ones are in the view's gadget
/// list, and the ones with an id take their own event (<see cref="EnbInputDispatcher"/>). The last one added first. Type: +0xC.</summary>
public sealed class EnbWindowGadgets
{
    /// <summary>An entry (0x10 bytes): +0 the gadget, +4 the id of its event (0: none), +8 the view, +0xC it is shown with the window, +0xD it is
    /// somebody else's: not destroyed with the entry.</summary>
    private sealed class Entry(EnbGadget? gadget, int id, EnbUiView? view, bool shown, bool borrowed)
    {
        public readonly EnbGadget? Gadget = gadget;
        public readonly int Id = id;
        public EnbUiView? View = view;
        public readonly bool Shown = shown;
        public readonly bool Borrowed = borrowed;
        /// <summary>Whose keys have its event, and for which window; none while it is not shown.</summary>
        public EnbInputDispatcher? Keys;
        public EnbInterfaceWindow? Window;

        // Its event out of the keys. Not as in retail for a gadget that goes while its window is open (EnbMapPip.Detach): retail leaves it there, for no other gadget ever has its number. Here one has (EnbGadget.NextNumber).
        public void Forget()
        {
            if (Keys is null) return;
            var e = new EnbInputEvent { Key = (ushort)Gadget!.GetNumber() };
            Keys.Remove(in e, Window!);
            (Keys, Window) = (null, null);
        }
    }

    private readonly EnbSList<Entry> _list = new();

    /// <summary>How many there are.</summary>
    public int Count
    {
        get
        {
            int count = 0;
            for (var node = _list.Head; node is not null; node = node.Next0) count++;
            return count;
        }
    }

    /// <summary>For the tests: the gadget with that event; the last one added first.</summary>
    internal EnbGadget? Find(int id)
    {
        for (var node = _list.Head; node is not null; node = node.Next0)
            if (EnbSList<Entry>.DataOf(node) is var entry && entry.Id == id) return entry.Gadget;
        return null;
    }

    /// <summary>UiCollectionAddWidget 006870E0(gadget, id, view, shown, borrowed) (RET 0x14).</summary>
    public void Add(EnbGadget? gadget, int id, EnbUiView? view, bool shown = true, bool borrowed = false)
        => _list.AddHead(new Entry(gadget, id, view, shown, borrowed));

    /// <summary>UiCollectionRemoveWidget 00687150(gadget) (RET 4; raw): each entry of it, and the gadget destroyed unless it is borrowed.</summary>
    public void Remove(EnbGadget? gadget)
    {
        for (var node = _list.Head; node is not null;)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            node = node.Next0;
            if (entry.Gadget != gadget) continue;
            _list.Remove(entry);
            entry.Forget();
            if (!entry.Borrowed) EnbGadget.Destroy(entry.Gadget);
        }
    }

    /// <summary>006871D0(dispatcher, action, window) (RET 0xC; raw): each shown gadget into the view's gadget list with the window as its group (vt+0x54); one with
    /// an id takes its own event for the action. Without a view: reported ("!View" 00B793DC, line 0x58).</summary>
    public void Show(EnbInputDispatcher dispatcher, IEnbInputAction action, EnbInterfaceWindow window)
    {
        for (var node = _list.Head; node is not null; node = node.Next0)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            if (entry.View is null) EnbRetailReport.ReportFailIfTriggered(0x00B793DC, EnbWindowObjects.File, 0x58);
            else if (entry.Shown && entry.Gadget is { } gadget)
            {
                gadget.AddToList(entry.View.Gadgets2C, window.Key);
                if (entry.Id == 0) continue;
                var e = new EnbInputEvent { Key = (ushort)gadget.GetNumber() };
                dispatcher.Add(in e, action, entry.Id, window);
                (entry.Keys, entry.Window) = (dispatcher, window);
            }
        }
    }

    /// <summary>006872A0(dispatcher, window) (RET 8; raw): back out of both; without a view reported (line 0x63).</summary>
    public void Hide(EnbInputDispatcher dispatcher, EnbInterfaceWindow window)
    {
        for (var node = _list.Head; node is not null; node = node.Next0)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            if (entry.View is null) EnbRetailReport.ReportFailIfTriggered(0x00B793DC, EnbWindowObjects.File, 0x63);
            else if (entry.Shown && entry.Gadget is { } gadget)
            {
                gadget.RemoveFromList(entry.View.Gadgets2C);
                if (entry.Id == 0) continue;
                var e = new EnbInputEvent { Key = (ushort)gadget.GetNumber() };
                dispatcher.Remove(in e, window);
                (entry.Keys, entry.Window) = (null, null);
            }
        }
    }

    /// <summary>00687360(view) (RET 4; raw): another view for all, each gadget told its scene and camera (vt+0x28) as a layer.</summary>
    public void SetView(EnbUiView? view)
    {
        var layer = new EnbRenderLayer();
        if (view is not null)
        {
            layer.SetScene(view.GetScene());
            layer.SetCamera(view.GetUiCamera());
        }
        for (var node = _list.Head; node is not null; node = node.Next0)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            entry.View = view;
            entry.Gadget?.SetView(in layer);
        }
        layer.Release();
    }

    /// <summary>00686FD0, the destructor: every gadget destroyed that is not borrowed.</summary>
    public void Destroy()
    {
        for (var node = _list.Head; node is not null;)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            node = node.Next0;
            _list.Remove(entry);
            entry.Forget();
            if (!entry.Borrowed) EnbGadget.Destroy(entry.Gadget);
        }
        _list.RemoveAll();
    }
}

/// <summary>The keys a window takes while it is open (+0x4C, 0xC bytes, vtable 00B02B8C; 00721C70..00721F80 of control_keys_manager.cpp): the window's
/// vt+0x70 fills it from the player's key table. The last one added first. Type: +0xC.</summary>
public sealed class EnbWindowKeys
{
    /// <summary>An entry (0x14 bytes): +0 the event, +0x10 the id the window gets.</summary>
    private sealed class Entry(EnbInputEvent e, int id)
    {
        public EnbInputEvent Event = e;
        public readonly int Id = id;
    }

    private readonly EnbSList<Entry> _list = new();

    /// <summary>How many there are.</summary>
    public int Count
    {
        get
        {
            int count = 0;
            for (var node = _list.Head; node is not null; node = node.Next0) count++;
            return count;
        }
    }

    /// <summary>InputBindingMapAdd 00721E60(event, id) (RET 8).</summary>
    public void Add(ref readonly EnbInputEvent e, int id) => _list.AddHead(new Entry(e, id));

    /// <summary>Not in the original client: the id of this key with just these held down, for a window that stands for this one; 0: none.</summary>
    internal int FindId(ref readonly EnbInputEvent e)
    {
        for (var node = _list.Head; node is not null; node = node.Next0)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            if (entry.Event.Key == e.Key && ((entry.Event.Flags ^ e.Flags) & 0x1700) == 0) return entry.Id;
        }
        return 0;
    }

    /// <summary>00721EF0(event) (RET 4): every entry with its key; the flags are not compared.</summary>
    public void Remove(ref readonly EnbInputEvent e)
    {
        for (var node = _list.Head; node is not null;)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            node = node.Next0;
            if (entry.Event.Key == e.Key) _list.Remove(entry);
        }
    }

    /// <summary>00721F40(dispatcher, action, window) (RET 0xC; 00721CC0).</summary>
    public void Show(EnbInputDispatcher dispatcher, IEnbInputAction action, EnbInterfaceWindow window)
    {
        for (var node = _list.Head; node is not null; node = node.Next0)
        {
            var entry = EnbSList<Entry>.DataOf(node);
            dispatcher.Add(in entry.Event, action, entry.Id, window);
        }
    }

    /// <summary>00721F80(dispatcher, window) (RET 8; 00721CF0).</summary>
    public void Hide(EnbInputDispatcher dispatcher, EnbInterfaceWindow window)
    {
        for (var node = _list.Head; node is not null; node = node.Next0) dispatcher.Remove(in EnbSList<Entry>.DataOf(node).Event, window);
    }

    /// <summary>00721D80, the destructor.</summary>
    public void Destroy() => _list.RemoveAll();
}
