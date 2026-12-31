using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The row of the player's buffs (0xEC bytes, vtable 00AEFDD0 on 00AF3390; ui_buff.cpp 005608D0..00561DB0): 15 places on the model TSI02A, each with the picture of one (<see
/// cref="EnbBuffGadget"/>) while the server says it is there. The main view has it at +0x1D4. Type: base +0xAC, +0xEC.</summary>
public sealed unsafe class EnbBuffWindow : EnbMeshWindow
{
    /// <summary>00B7C18C: ui_buff.cpp.</summary>
    private const uint File = 0x00B7C18C;
    private const int Places = 15, MostSources = 5;

    /// <summary>+0xAC: its model is in the scene.</summary>
    private bool _openAC;
    /// <summary>+0xB0: what is on each place.</summary>
    private readonly EnbBuffGadget?[] _buffsB0 = new EnbBuffGadget?[Places];

    /// <summary>+0xB0.</summary>
    public ReadOnlySpan<EnbBuffGadget?> Buffs => _buffsB0;

    /// <summary>005608D0(view, layer) (RET 8): on the view's lowest layer. The installed client has no "fc_buff.ini" (the style of the numbers, BuffCount, is in "fa_buff.ini", which nothing names), so
    /// the numbers have no style of their own, as in retail.</summary>
    public EnbBuffWindow(EnbUiView view, in EnbRenderLayer layer) : base(new EnbBridgeInterfaceMesh("TSI02A", 1), view, in layer, 0xEC)
    {
        Layer74 = 2;
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, "fc_buff.ini\0"u8);
    }

    /// <summary>vt+0 005609E0 -&gt; 00560A10.</summary>
    protected override void Destruct()
    {
        if (_openAC)
        {
            CloseMesh();
            _openAC = false;
        }
        for (int i = 0; i < Places; i++) Remove(i);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, "fc_buff.ini\0"u8);
        base.Destruct();
    }

    /// <summary>vt+0x58 00560B30.</summary>
    public override void Open()
    {
        if (_openAC) return;
        OpenMesh();
        _openAC = true;
    }

    /// <summary>vt+0x5C 00560B60.</summary>
    public override void Close()
    {
        if (!_openAC) return;
        CloseMesh();
        _openAC = false;
    }

    /// <summary>vt+0x60 00560B90.</summary>
    public override void Step()
    {
        Update();
        base.Step();
    }

    /// <summary>00561030 (raw): what came with the last update: an empty kind takes the picture away, the same kind gets the new state, another one a picture of its own. Then each picture: gone when
    /// it has ended; a click gives it the long text, at once, until the mouse leaves it. The frame is shown while there is any, or was until now. No player's object or none with data:
    /// nothing.</summary>
    private void Update()
    {
        if (Client40?.GetPlayerObject() is not { } player || player.AuxDataTree == null) return;
        EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
        EnbAuxDataName key = default;
        key.Construct(EnbAuxDataNames.BuffArray);
        var list = EnbAuxDataTrees.FindArray<EnbBuffAuxData>(player.AuxDataTree, &key);
        if (list != null && list->Property.State > 1)
        {
            for (int i = 0; i < Places; i++)
            {
                var buff = (EnbBuffAuxData*)list->Begin[i];
                if (buff->Object.Property.State <= 1) continue;
                if (*buff->BuffType.Value == 0)
                {
                    Remove(i);
                    continue;
                }
                EnbBuffState state = default;
                state.Construct();
                Read(ref state, buff);
                if (_buffsB0[i] is { } there && there.Info80 != null && EnbGadget.TextOf(there.Info80->Key00).SequenceEqual(EnbGadget.TextOf(buff->BuffType.Value))) Change(in state, i);
                else
                {
                    Remove(i);
                    Add(buff->BuffType.Value, in state, i);
                }
                state.Destruct();
            }
        }
        bool any = false;
        for (int i = 0; i < Places; i++)
        {
            if (_buffsB0[i] is not { } buff) continue;
            any = true;
            if (buff.IsOver())
            {
                Remove(i);
                continue;
            }
            if (buff.LongText84)
            {
                if (!buff.HitTest(x, y)) buff.ShowLongText(false);
            }
            else if (buff.Pressed64)
            {
                View48!.Tooltip30!.ShowNow();
                buff.ShowLongText(true);
            }
            buff.Step();
            buff.Forget();
        }
        if (Mesh84.Model1C!.GetSubObjectByName("frame") is not { } frame) return;
        frame.SetHidden(!any);
        frame.ReleaseRef();
    }

    /// <summary>005615C0(state, data) (cdecl; raw): what the server says of it. Other than 5 parts are asserted (00B7C230, line 0xC5), and a part with an amount but nothing that gives it, or the
    /// other way round (00B7C1FC, line 0xCD). Parts that nothing gives are left out; the others are put in order.</summary>
    private static void Read(ref EnbBuffState state, EnbBuffAuxData* buff)
    {
        state.Name00.Assign(buff->ScrubTypeName.Value);
        state.Permanent10 = buff->IsPermanent.Value != 0;
        state.Until18 = buff->BuffRemovalTime.Value;
        int count = (int)(buff->Elements.End - buff->Elements.Begin);
        if (count != MostSources) EnbRetailReport.ReportAssertionFailure(0x00B7C230, File, 0xC5);
        for (int i = 0; i < count; i++)
        {
            var part = (EnbBuffElementAuxData*)buff->Elements.Begin[i];
            int amount = part->Magnitude.Value;
            bool none = *part->SourceObject.Value == 0;
            if (none != (amount == 0)) EnbRetailReport.ReportAssertionFailure(0x00B7C1FC, File, 0xCD);
            if (none) continue;
            EnbHeapString who = default, what = default;
            who.Construct(part->SourceEntity.Value);
            what.Construct(part->SourceObject.Value);
            EnbBuffSource source = default;
            source.Construct(in who, in what, amount, part->ExpirationTime.Value, part->IsActive.Value != 0);
            state.Add(in source);
            EnbBuffSource.Free(&source);
            what.Destruct();
            who.Destruct();
        }
        state.Sort();
    }

    /// <summary>00560BC0(state, place) (RET 8; raw): it flashes and sounds when there is more of it. No client is reported (line 0x5B).</summary>
    private void Change(ref readonly EnbBuffState state, int place)
    {
        var buff = _buffsB0[place]!;
        if (Client40 is not { } client) EnbRetailReport.ReportFailIfTriggered(0x00B7C16C, File, 0x5B);
        else if (buff.Update(in state, client.FrameTime10BC)) Announce(buff);
    }

    // The end of 00560BC0 and of 00560D20.
    private static void Announce(EnbBuffGadget buff)
    {
        buff.Flash();
        EnbBridgeInterfaceMesh.PlaySound(buff.Info80->Good10 ? "click1c.wav\0"u8 : "cost.wav\0"u8);
    }

    /// <summary>00560D20(name, state, place) (RET 0xC; raw): its model on the bone "buff00" to "buff14", with the gadget. One that has ended is not made. No client, a name buffdef.ini does not
    /// have and a model that is not there are reported (lines 0x74, 0x85, 0x8B).</summary>
    private void Add(byte* name, ref readonly EnbBuffState state, int place)
    {
        if (Client40 is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7C16C, File, 0x74);
            return;
        }
        if (!state.Permanent10 && state.Until18 < client.FrameTime10BC) return;
        var info = EnbBuffDatabase.Find(name);
        if (info == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7C150, File, 0x85);
            return;
        }
        CloseBase();
        var model = EnbGadget.TextOf(info->Model04);
        Span<char> name16 = stackalloc char[model.Length];
        System.Text.Encoding.Latin1.GetChars(model, name16);
        if (EnbW3DAssetManager.Instance!.CreateRenderObj(name16) is not { } robj) EnbRetailReport.ReportFailIfTriggered(0x00B7C1C8, File, 0x8B);
        else
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, false);
            Span<char> bone = stackalloc char[6];
            "buff".CopyTo(bone);
            (bone[4], bone[5]) = ((char)('0' + place / 10), (char)('0' + place % 10));
            Mesh84.Model1C!.AddSubObjectToBone(robj, bone);
            var buff = new EnbBuffGadget(client, info, in state, robj, null, in Layer88);
            _buffsB0[place] = buff;
            Gadgets64.Add(buff, place, View48, true, true);
            AddMeshGadget(buff);
            robj.ReleaseRef();
            Announce(buff);
        }
        OpenBase();
    }

    /// <summary>00560FA0(place) (in line in 00561030, three times, and in 00560A10). Retail leaves the gadget in the model's list of those it can switch, which nothing here asks; it goes out of
    /// that too.</summary>
    private void Remove(int place)
    {
        if (_buffsB0[place] is not { } buff) return;
        CloseBase();
        Mesh84.Model1C!.RemoveSubObject(buff.Object30!);
        Gadgets64.Remove(buff);
        Mesh84.Chain20.Remove(buff);
        EnbGadget.Destroy(buff);
        _buffsB0[place] = null;
        OpenBase();
    }
}
