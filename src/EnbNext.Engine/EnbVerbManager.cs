using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a player can do with a target, a verb: the kind in the upper half of the number, in the lower half why it cannot be done now (0: it can).</summary>
public static class EnbVerbs
{
    public const uint Scan = 0x10000, Land = 0x20000, Loot = 0x30000, Group = 0x40000, Message = 0x50000, Trade = 0x60000, Tractor = 0x70000, Dock = 0x80000,
        Prospect = 0x90000, Gate = 0xA0000, Register = 0xB0000, Jumpstart = 0xC0000, Follow = 0xD0000;
    /// <summary>The two halves; the reason of a verb the server has withdrawn.</summary>
    public const uint KindMask = 0xFFFF0000, Unavailable = 0xFFFF;

    /// <summary>The room of a text of <see cref="Format"/> in every caller.</summary>
    public const int TextSize = 0x80;

    /// <summary>00BB1218: the names, without the texts of the reasons "\0". An unknown kind is "unknown" (00B73B08).</summary>
    private static ReadOnlySpan<byte> NameOf(uint kind) => kind switch
    {
        0 => "NA"u8, Scan => "Scan"u8, Land => "Land"u8, Group => "Group"u8, Message => "Message"u8, Trade => "Trade"u8, Tractor => "Tractor"u8, Dock => "Dock"u8, Loot => "Loot"u8,
        Prospect => "Prospect"u8, Gate => "Gate"u8, Register => "Register"u8, Jumpstart => "Jumpstart"u8, Follow => "Follow"u8, _ => default
    };

    /// <summary>FormatVerbStatusMessage 0084C470(buffer, size, verb) (cdecl): the name, and behind it the reason (00BB1288) when there is one that has a text. An unknown kind has
    /// only "unknown". The answer is the text with its 0.</summary>
    public static ReadOnlySpan<byte> Format(Span<byte> buffer, uint verb)
    {
        var name = NameOf(verb & KindMask);
        ReadOnlySpan<byte> why = name.IsEmpty ? default : (verb & 0xFFFF) switch
        {
            1 => ": Player already in a group"u8, 2 => ": Too Far"u8, Unavailable => ": Unavailable"u8, _ => default
        };
        if (name.IsEmpty) name = "unknown"u8;
        name.CopyTo(buffer);
        why.CopyTo(buffer[name.Length..]);
        int length = name.Length + why.Length;
        buffer[length] = 0;
        return buffer[..(length + 1)];
    }
}

/// <summary>Who waits for an object's verbs: one entry of the list (0xC bytes in retail).</summary>
public unsafe struct EnbVerbListener
{
    /// <summary>+0, +4: in a ring with the list's own node.</summary>
    public EnbVerbListener* Next, Previous;
    /// <summary>+8: the window, not counted; it takes itself out before it goes.</summary>
    public EnbManagedPointer Window;
}

/// <summary>The list of one object (std::list, 0xC bytes in retail).</summary>
public unsafe struct EnbVerbListeners
{
    /// <summary>+4: the ring's own node; +8.</summary>
    public EnbVerbListener* Head;
    public int Count;
}

/// <summary>The verbs of the objects the player has as a target (verbmanager.cpp; 0x14 bytes, the sclient's +0x1294, one for each client): the window of the verbs asks for
/// those of an object, and what the server answers (packets 0x5B and 0x5C) comes to the windows that asked. Its lists are on the retail heap. An object once asked for keeps
/// its empty list, as in retail.</summary>
public sealed unsafe class EnbVerbManager(IEnbInterfaceClient client)
{
    /// <summary>00BA8268: verbmanager.cpp.</summary>
    private const uint File = 0x00BA8268;
    /// <summary>What a request (0x5A) asks for: 1 the verbs, and what changes in them; 2 no more of it. (0, the verbs once, is 0081F560, which nothing calls.)</summary>
    public const int Watch = 1, Leave = 2;

    /// <summary>+0.</summary>
    private readonly IEnbInterfaceClient _client00 = client;
    /// <summary>+4.</summary>
    private EnbHeapIntMap<nint> _objects04 = NewMap();

    private static EnbHeapIntMap<nint> NewMap()
    {
        var map = default(EnbHeapIntMap<nint>);
        map.Construct();
        return map;
    }

    /// <summary>How many windows wait for this object's verbs.</summary>
    public int ListenersOf(uint obj) => Find(obj) is var list && list != null ? list->Count : 0;

    /// <summary>0081F430 (inline in the end of the client 00741BB0). Retail lets the lists lie; here they are freed.</summary>
    public void Destroy()
    {
        for (var at = _objects04.First; at != _objects04.Head; at = EnbHeapIntMap<nint>.Next(at))
        {
            var list = (EnbVerbListeners*)at->Value;
            while (list->Head->Next != list->Head) Erase(list, list->Head->Next);
            EnbRetailHeap.FreeMemory(list->Head);
            EnbRetailHeap.FreeMemory(list);
        }
        _objects04.Destruct();
    }

    // 0081FD50
    private EnbVerbListeners* Find(uint obj)
    {
        var node = _objects04.Find((int)obj);
        return node == _objects04.Head ? null : (EnbVerbListeners*)node->Value;
    }

    // EraseTargetVerbListenerNode 0081FAD0
    private static void Erase(EnbVerbListeners* list, EnbVerbListener* node)
    {
        node->Previous->Next = node->Next;
        node->Next->Previous = node->Previous;
        node->Window.Clear();
        EnbRetailHeap.FreeMemory(node);
        list->Count--;
    }

    /// <summary>RegisterTargetVerbListener 0081F890(object, window) (RET 8; raw): at the end of the object's list, which is made when there is none. In it already: asserted (line
    /// 0x8F), false.</summary>
    private bool Register(uint obj, EnbVerbWindow window)
    {
        var list = Find(obj);
        if (list == null)
        {
            list = EnbRetailHeap.AllocateMemory<EnbVerbListeners>();
            var ring = EnbRetailHeap.AllocateMemory<EnbVerbListener>();
            ring->Next = ring;
            ring->Previous = ring;
            ring->Window.Construct();
            list->Head = ring;
            list->Count = 0;
            _objects04.Insert((int)obj, (nint)list);
        }
        var head = list->Head;
        for (var at = head->Next; at != head; at = at->Next)
        {
            if (at->Window.Get<EnbVerbWindow>() != window) continue;
            EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x8F);
            return false;
        }
        var node = EnbRetailHeap.AllocateMemory<EnbVerbListener>();
        node->Next = head;
        node->Previous = head->Previous;
        head->Previous = node;
        node->Previous->Next = node;
        node->Window.Construct();
        node->Window.Set(window);
        list->Count++;
        return true;
    }

    /// <summary>AttachTargetVerbListenerAndSendRequest 0081F610(object, window) (thunk 004148B7, RET 8).</summary>
    public void Attach(uint obj, EnbVerbWindow window)
    {
        Register(obj, window);
        _client00.SendVerbRequest(obj, Watch);
    }

    /// <summary>DetachTargetVerbListenerAndSendRequest 0081F6A0(object, window) (RET 8): out of the list, if it is still in it.</summary>
    public void Detach(uint obj, EnbVerbWindow window)
    {
        var list = Find(obj);
        if (list != null)
        {
            var node = list->Head->Next;
            while (node != list->Head && node->Window.Get<EnbVerbWindow>() != window) node = node->Next;
            if (node != list->Head) Erase(list, node);
        }
        _client00.SendVerbRequest(obj, Leave);
    }

    /// <summary>0081F780(object, verbs) (thunk of 007387F0, the packet 0x5B; RET 8; raw): each window that waits gets them, and is out of the list then: a change (0x5C) of an
    /// object whose verbs came this way reaches nobody any more.</summary>
    public void OnVerbs(uint obj, EnbHeapIntSet* verbs)
    {
        var list = Find(obj);
        if (list == null) return;
        for (var node = list->Head->Next; node != list->Head;)
        {
            node->Window.Get<EnbVerbWindow>()!.OnVerbs(verbs);
            var next = node->Next;
            Erase(list, node);
            node = next;
        }
    }

    /// <summary>0081F810(object, new ones, those that go) (007388B0, the packet 0x5C; RET 0xC; raw).</summary>
    public void OnChange(uint obj, EnbHeapIntSet* added, EnbHeapIntSet* gone)
    {
        var list = Find(obj);
        if (list == null) return;
        for (var node = list->Head->Next; node != list->Head; node = node->Next) node->Window.Get<EnbVerbWindow>()!.OnChange(added, gone);
    }
}
