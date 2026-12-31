using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A picture in a dynamic window (0x54 bytes, vtable 00AED4FC on 00AED85C; dynamic_window_icon.cpp). Type: base +0x4C, +0x54.</summary>
public sealed class EnbDynamicIcon : EnbDynamicObject
{
    /// <summary>00B76BA0: dynamic_window_icon.cpp.</summary>
    private const uint File = 0x00B76BA0;

    /// <summary>+0x4C: how large its pictures are.</summary>
    private readonly Vector2 _size4C;

    private EnbDynamicIcon(EnbRenderObjClass robj, Vector2 size, uint flags) : base(flags)
    {
        _size4C = size;
        SetObject(robj);
    }

    /// <summary>00519A20(out, texture's name, size, flags) (cdecl; raw): no name ("texture_name.empty()" 00B76B84, line 0x1C), no size ("size.X &lt;= 0 || size.Y &lt;= 0" 00B76B64, line 0x1D) and
    /// no picture (line 0x20) are reported, none.</summary>
    public static EnbDynamicIcon? Make(string texture, Vector2 size, uint flags)
    {
        if (texture.Length == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76B84, File, 0x1C);
            return null;
        }
        if (!(size.X > 0f && size.Y > 0f))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76B64, File, 0x1D);
            return null;
        }
        // 0051A080
        if (Picture(texture, size, false) is not { } robj)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76B50, File, 0x20);
            return null;
        }
        var made = new EnbDynamicIcon(robj, size, flags);
        robj.ReleaseRef();
        return made;
    }

    /// <summary>0051A080(out, name, size) (raw) and 0051E2C0, the same in the switches' file: a rectangle with that texture; none without the texture.</summary>
    internal static EnbRenderObjClass? Picture(string name, Vector2 size, bool toggle)
    {
        if (EnbW3DAssetManager.Instance!.GetTexture(name, 0, 0, true) is not { } texture) return null;
        var robj = toggle ? EnbTexturedQuadFactory.Create0051E3D0(texture, in size) : EnbTexturedQuadFactory.Create0051A190(texture, in size);
        texture.ReleaseRef();
        return robj;
    }

    /// <summary>00519FE0(texture) (RET 4): another one, as large as the first and where it is.</summary>
    public void SetTexture(EnbTextureClass? texture)
    {
        var robj = EnbTexturedQuadFactory.Create0051A190(texture, in _size4C);
        ReplaceObject(robj);
        robj?.ReleaseRef();
    }
}

/// <summary>A window that owns gadgets which its parts bring along (vtable 00AF12AC of 6 slots, at +0x84 of the windows that have it).</summary>
public interface IEnbGadgetCollection
{
    /// <summary>Its address in retail: the sender of <see cref="EnbCollectionGadgetEvent"/> on <see cref="EnbSignalMap.Game"/> (00401802).</summary>
    nuint CollectionKey { get; }
    /// <summary>vt+4: the gadget behind all the others.</summary>
    EnbGadget? BackGadget { get; }
    /// <summary>vt+8(gadget, id, sort) (RET 0xC): only while the window is closed; the sort counts from the back gadget's.</summary>
    void AddGadget(EnbGadget? gadget, int id, int sort);
    /// <summary>vt+0xC(gadget) (RET 4): not destroyed.</summary>
    void RemoveGadget(EnbGadget? gadget);
    /// <summary>vt+0x10: an id nobody has.</summary>
    int NewId();
}

/// <summary>GadgetEvent (type descriptor 00B76F18): a gadget of a <see cref="IEnbGadgetCollection"/> was used. Type: +0x4.</summary>
public struct EnbCollectionGadgetEvent
{
    /// <summary>+0.</summary>
    public int Id00;
}

/// <summary>StateChanged of ToggleButtonDynamicWindow (type descriptor 00B76EA8), sent with <see cref="EnbDynamicToggle.Key"/>. Type: +0x4.</summary>
public struct EnbToggleEvent
{
    /// <summary>+0: the state it is in now.</summary>
    public int State00;
}

/// <summary>A switch in a dynamic window (ToggleButtonDynamicWindow, 0x74 bytes, vtable 00AEDAE4 on 00AED85C; dynamic_window_toggle.cpp): a picture for each state; a click on it goes to the next
/// one. Type: base +0x4C, +0x74.</summary>
public sealed class EnbDynamicToggle : EnbDynamicObject
{
    /// <summary>00B76E1C: dynamic_window_toggle.cpp.</summary>
    private const uint File = 0x00B76E1C;

    private static readonly EnbSignalHandler<EnbCollectionGadgetEvent> OnGadget =
        static (object target, ref EnbCollectionGadgetEvent e, nuint key, object? sender) => ((EnbDynamicToggle)target).OnUsed(e.Id00);

    /// <summary>Its address in retail: the sender of <see cref="EnbToggleEvent"/>.</summary>
    public nuint Key { get; private set; } = EnbSignalMap.NewKey(0x74);
    /// <summary>+0x54: the window, not counted: it lives longer.</summary>
    private readonly IEnbGadgetCollection _collection54;
    /// <summary>+0x58.</summary>
    public int State58 { get; private set; }
    /// <summary>+0x60: a picture for each state, counted.</summary>
    private readonly EnbStdVector<EnbRenderObjClass?> _states60 = new();
    /// <summary>+0x6C: its gadget.</summary>
    private EnbDynamicAreaGadget? _gadget6C;
    /// <summary>+0x70: the gadget's id.</summary>
    private int _id70 = -1;

    /// <summary>+0x6C.</summary>
    public EnbDynamicAreaGadget? Gadget6C => _gadget6C;

    /// <summary>0051DEB0(pictures, size, collection, flags) (RET 0x10; raw). None is reported ("StateRenderObjects.empty()" 00B76E5C, line 0x53).</summary>
    private EnbDynamicToggle(EnbStdVector<EnbRenderObjClass?> states, IEnbGadgetCollection collection, uint flags) : base(flags)
    {
        _collection54 = collection;
        for (int i = 0; i < states.Count; i++)
        {
            states[i]!.AddRef();
            _states60.PushBack(states[i]);
        }
        if (_states60.Count == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76E5C, File, 0x53);
            return;
        }
        SetObject(_states60[0]);
        _id70 = collection.NewId();
        _gadget6C = new EnbDynamicAreaGadget(this);
        collection.AddGadget(_gadget6C, _id70, -2);
        EnbSignalMap.Game.Connect(collection.CollectionKey, this, OnGadget);
    }

    /// <summary>0051D790(out, textures' names, size, collection, flags) (cdecl; raw): no size (line 0x22), a name that is empty (line 0x28), a texture that is not there (line 0x2B) and no name at all
    /// ("render_objects.empty()" 00B76E00, line 0x30) are reported, none.</summary>
    public static EnbDynamicToggle? Make(ReadOnlySpan<string> textures, Vector2 size, IEnbGadgetCollection collection, uint flags)
    {
        if (!(size.X > 0f && size.Y > 0f))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76B64, File, 0x22);
            return null;
        }
        var states = new EnbStdVector<EnbRenderObjClass?>();
        try
        {
            foreach (string texture in textures)
            {
                if (texture.Length == 0)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B76B84, File, 0x28);
                    return null;
                }
                if (EnbDynamicIcon.Picture(texture, size, true) is not { } robj)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B76B50, File, 0x2B);
                    return null;
                }
                states.PushBack(robj);
            }
            if (states.Count != 0) return new EnbDynamicToggle(states, collection, flags);
            EnbRetailReport.ReportFailIfTriggered(0x00B76E00, File, 0x30);
            return null;
        }
        finally
        {
            Free(states);
        }
    }

    private static void Free(EnbStdVector<EnbRenderObjClass?> states)
    {
        foreach (ref var state in states.AsWritableSpan())
        {
            state?.ReleaseRef();
            state = null;
        }
        states.Tidy();
    }

    /// <summary>vt+4 0051E0C0 -&gt; 0051E0F0 (raw). A window that is freed with the switch still in it has destroyed the gadget already; retail does that a second time, here it is left.</summary>
    protected override void Destruct()
    {
        if (_gadget6C is { } gadget)
        {
            _collection54.RemoveGadget(gadget);
            if ((gadget.Flags2C & 0x200) == 0) EnbGadget.Destroy(gadget);
            _gadget6C = null;
        }
        EnbSignalMap.Game.Disconnect(_collection54.CollectionKey, this, OnGadget);
        Free(_states60);
        EnbSignalMap.FreeKey(Key);
        Key = 0;
        base.Destruct();
    }

    /// <summary>0051E250(state) (RET 4; raw): that one, nobody hears of it. One it does not have is reported ("state &gt;= StateRenderObjects.size()" 00B76E7C, line 0x69).</summary>
    public void SetState(int state)
    {
        if ((uint)state >= (uint)_states60.Count)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76E7C, File, 0x69);
            return;
        }
        ReplaceObject(_states60[state]);
        State58 = state;
    }

    /// <summary>0051E730(event, collection) (RET 8; raw): its gadget was used: the next state, behind the last the first, and <see cref="EnbToggleEvent"/> is sent.</summary>
    private void OnUsed(int id)
    {
        if (id != _id70) return;
        if (++State58 == _states60.Count) State58 = 0;
        ReplaceObject(_states60[State58]);
        var e = new EnbToggleEvent { State00 = State58 };
        EnbSignalMap.Game.Emit(Key, this, ref e);
    }
}
