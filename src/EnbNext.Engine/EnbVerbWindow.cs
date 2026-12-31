using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The button of a verb (0x6C bytes, vtable 00AF954C on 00AFB934; ui_verb.cpp): on while the verb can be done; the one for the loot flashes the first time it can. Type: base
/// +0x64, +0x6C.</summary>
public sealed class EnbVerbButton : EnbUiButtonGadget
{
    /// <summary>+0x64: the verb with what stands in its way.</summary>
    public uint Verb64 { get; private set; }
    /// <summary>+0x68: it has flashed.</summary>
    private bool _flashed68;

    /// <summary>00659980(verb, object, layer) (RET 0xC; inline in 00659240).</summary>
    public EnbVerbButton(uint verb, EnbRenderObjClass? robj, in EnbRenderLayer layer) : base(robj, in layer, 0x55, 3) => SetVerb(verb);

    /// <summary>00659AC0(verb) (RET 4) with 00659B50.</summary>
    public void SetVerb(uint verb)
    {
        Verb64 = verb;
        if ((verb & ~EnbVerbs.KindMask) != 0)
        {
            SetEnabled(false);
            StopFlash();
            return;
        }
        SetEnabled(true);
        if (verb != EnbVerbs.Loot || _flashed68) return;
        StartFlash(false, null);
        _flashed68 = true;
    }
}

/// <summary>What can be done with the player's target, as buttons on the scanner's model (0xE0 bytes, vtable 00AF94A4; ui_verb.cpp). The scanner makes it, tells it the target and frees it. It
/// asks the server for the target's verbs; the answer makes the buttons, at most five, and another target frees them. Type: base +0x84, +0xE0.</summary>
public sealed unsafe class EnbVerbWindow : EnbInterfaceWindow
{
    /// <summary>00B8C43C: ui_verb.cpp.</summary>
    private const uint File = 0x00B8C43C;
    /// <summary>So many places for a button the scanner's model has.</summary>
    private const int MostButtons = 5;

    private sealed class Listener(EnbVerbWindow owner) : EnbObjectUpdateListener
    {
        // vt+4 0057DC20 (vt+0xC 00658220, then no object).
        protected override void ObjectRemoved(EnbClientGameObject obj)
        {
            owner.SetTarget(null);
            Listen(null);
        }
    }

    /// <summary>+0x84, +0x8C: in the list of the target at +0x88.</summary>
    private readonly Listener _listener84;
    /// <summary>+0x9C: the scanner's model, not its own.</summary>
    private readonly EnbBridgeInterfaceMesh _mesh9C;
    /// <summary>+0xA4.</summary>
    private EnbRenderLayer _layerA4 = new();
    /// <summary>+0xC8: the client's +0x1294.</summary>
    private readonly EnbVerbManager? _verbsC8;
    /// <summary>+0xCC: how many buttons it has made for this target.</summary>
    private int _madeCC;
    /// <summary>+0xD0: the buttons.</summary>
    private readonly EnbStdVector<EnbVerbButton> _buttonsD0 = new();

    /// <summary>+0x88: whose verbs they are, not counted.</summary>
    public EnbClientGameObject? Target88 { get; private set; }
    /// <summary>+0xD0.</summary>
    public ReadOnlySpan<EnbVerbButton> Buttons => _buttonsD0.AsSpan();

    /// <summary>SelectedTargetVerbControllerCtor 006580B0(view, layer, mesh, 0) (thunk 00410942, RET 0x10; raw): no manager is asserted ("VerbMangerPtr" 00B8C42C, line 0x6B).</summary>
    public EnbVerbWindow(EnbUiView view, in EnbRenderLayer layer, EnbBridgeInterfaceMesh mesh) : base(view, layer.Scene1C, 0xE0)
    {
        _listener84 = new Listener(this);
        _mesh9C = mesh;
        _layerA4.Assign(in layer);
        _verbsC8 = Client40?.GetSClient()?.Verbs1294;
        if (_verbsC8 is null) EnbRetailReport.ReportAssertionFailure(0x00B8C42C, File, 0x6B);
    }

    /// <summary>vt+0 00658250 -&gt; 00658280 (raw): no target any more, and with it out of the manager's lists; the buttons' list, the layer, the base's.</summary>
    protected override void Destruct()
    {
        SetTarget(null);
        _buttonsD0.Tidy();
        _layerA4.Release();
        base.Destruct();
    }

    /// <summary>vt+0x58 006583D0.</summary>
    public override void Open()
    {
        if (!Open7C) OpenBase();
    }

    /// <summary>vt+0x5C 006583F0.</summary>
    public override void Close()
    {
        if (Open7C) CloseBase();
    }

    /// <summary>vt+0x88 SetSelectedTargetObject 00658C90(object) (thunk 00402667, RET 4; raw): the same one: nothing. The old one's buttons go, and the manager is told; then the new
    /// one's verbs are asked for, and it opens, empty until they come.</summary>
    public void SetTarget(EnbClientGameObject? target)
    {
        if (target == Target88) return;
        if (Target88 is { } before)
        {
            Close();
            ClearButtons();
            _verbsC8?.Detach(before.ObjectId, this);
        }
        Target88 = target;
        _listener84.Listen(target);
        if (target is null) return;
        if (_buttonsD0.Count != 0) EnbRetailReport.ReportAssertionFailure(0x00B8C50C, File, 0x124);
        ClearButtons();
        _verbsC8?.Attach(target.ObjectId, this);
        Open();
    }

    /// <summary>00659870 (inline, twice, in 00658C90; raw): each button's object off the model, the button destroyed; no animation is left.</summary>
    private void ClearButtons()
    {
        if (_buttonsD0.Count == 0) return;
        foreach (var button in _buttonsD0.AsSpan())
        {
            if (button.Object30 is { } robj) _mesh9C.Model1C!.RemoveSubObject(robj);
            Gadgets64.Remove(button);
            EnbGadget.Destroy(button);
        }
        _buttonsD0.Erase(0, _buttonsD0.Count);
        _madeCC = 0;
        _mesh9C.DeleteItems(-1);
        _mesh9C.ClearOwnItems();
    }

    /// <summary>00658F40(verbs) (RET 4; raw): what the server answered, a button for each. A window that is not open is asserted ("is_active" 00B8C520, line 0x136).</summary>
    public void OnVerbs(EnbHeapIntSet* verbs)
    {
        bool open = Open7C;
        if (open) Close();
        else EnbRetailReport.ReportAssertionFailure(0x00B8C520, File, 0x136);
        for (var at = verbs->First; at != verbs->Head; at = EnbHeapIntSet.Next(at)) Put((uint)at->Key);
        if (open) Open();
    }

    /// <summary>00659010(new ones, those that go) (RET 8; raw): a verb that goes keeps its button, off, with the reason the server gives, or "Unavailable"; none for it is asserted (00B8C508,
    /// line 0x1AC). Then the new ones.</summary>
    public void OnChange(EnbHeapIntSet* added, EnbHeapIntSet* gone)
    {
        bool open = Open7C;
        if (open) Close();
        for (var at = gone->First; at != gone->Head; at = EnbHeapIntSet.Next(at))
        {
            uint verb = (uint)at->Key;
            if ((verb & ~EnbVerbs.KindMask) == 0) verb |= EnbVerbs.Unavailable;
            Change(Find(verb), verb);
        }
        for (var at = added->First; at != added->Head; at = EnbHeapIntSet.Next(at)) Put((uint)at->Key);
        if (open) Open();
    }

    /// <summary>FindVerbButtonByType 00659F80: the button of this kind.</summary>
    private EnbVerbButton? Find(uint verb)
    {
        foreach (var button in _buttonsD0.AsSpan())
            if ((button.Verb64 & EnbVerbs.KindMask) == (verb & EnbVerbs.KindMask)) return button;
        return null;
    }

    /// <summary>The end of 00659240, also in 00659010 and 00659710: the button for this verb, its name and its tooltip.</summary>
    private static void Change(EnbVerbButton? button, uint verb)
    {
        if (button is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B8C508, File, 0x1AC);
            return;
        }
        button.SetVerb(verb);
        Span<byte> buffer = stackalloc byte[EnbVerbs.TextSize], name = stackalloc byte[EnbVerbs.TextSize + 8];
        var text = EnbVerbs.Format(buffer, verb);
        button.SetName(" "u8);
        "UI_VERB_"u8.CopyTo(name);
        text.CopyTo(name[8..]);
        button.SetName(name);
        fixed (byte* p = text) button.SetLocalizedTooltip("UI_VERB\0"u8, "STRING\0"u8, new EnbTooltipArgument(p));
    }

    /// <summary>00659240(verb) (RET 4; raw): an open window is asserted (line 0x176). Without a button of the kind one is made, on the next free place of the scanner's model: the model
    /// "vb_[name]", or "vb_def" (none either: asserted, line 0x188; no model of the scanner: reported, line 0x18D). A sixth one is not: it is told as missing, as in retail. The
    /// button is this window's (00658C90 destroys it), so the list of gadgets only borrows it.</summary>
    private void Put(uint verb)
    {
        if (Open7C) EnbRetailReport.ReportAssertionFailure(0x00B7A310, File, 0x176);
        if (Find(verb) is null && !Make(verb)) return;
        Change(Find(verb), verb);
    }

    // The first half of 00659240; false: it ends there.
    private bool Make(uint verb)
    {
        Span<byte> buffer = stackalloc byte[EnbVerbs.TextSize];
        Span<char> name = stackalloc char[EnbVerbs.TextSize];
        "vb_".CopyTo(name);
        int length = 3 + System.Text.Encoding.Latin1.GetChars(EnbVerbs.Format(buffer, verb & EnbVerbs.KindMask)[..^1], name[3..]);
        var assets = EnbW3DAssetManager.Instance!;
        if ((assets.CreateRenderObj(name[..length]) ?? assets.CreateRenderObj("vb_def")) is not { } robj)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B78C78, File, 0x188);
            return true;
        }
        if (_madeCC >= MostButtons)
        {
            robj.ReleaseRef(); // retail loses it here
            return true;
        }
        if (_mesh9C.Model1C is not { } scanner)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8C55C, File, 0x18D);
            robj.ReleaseRef();
            return false;
        }
        "button00".CopyTo(name);
        name[7] = (char)('0' + _madeCC);
        scanner.AddSubObjectToBone(robj, name[..8]);
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, false);
        var button = new EnbVerbButton(verb, robj, in _layerA4);
        _buttonsD0.PushBack(button);
        Gadgets64.Add(button, (int)(verb & EnbVerbs.KindMask), View48, true, true);
        button.Flags2C &= ~0x40u;
        robj.ReleaseRef();
        string? model = scanner.GetName();
        _mesh9C.QueueAnimation(_madeCC, _madeCC, $"{model}.{model}-{_madeCC}", 0, 0, 0, 0, -1);
        _madeCC++;
        return true;
    }

    /// <summary>vt+0x68 ExecuteSelectedObjectVerb 00658430(id) (RET 4; raw): the button of this kind was used: what it asks for goes to the server, with its sound. One that is off says why
    /// in the chat instead. No such button is asserted (line 0x96), and a kind nobody knows (line 0xFA). Without a target, which has no buttons, nothing goes out but the order to
    /// follow, as in retail (which reads through the null for the others). The ship whose warp ends is the object of
    /// the id +0x1130 (vt+0x30 00726A30), not the player's object +0x112C, whose id goes out.</summary>
    public override bool OnAction(int id)
    {
        if (Client40?.GetSClient() is not { } client || Find((uint)id) is not { } button)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B8C508, File, 0x96);
            return false;
        }
        uint verb = button.Verb64, kind = (uint)id;
        if ((verb & EnbVerbs.KindMask) != kind) EnbRetailReport.ReportAssertionFailure(0x00B8C4DC, File, 0x9C);
        if ((verb & ~EnbVerbs.KindMask) != 0)
        {
            Span<byte> buffer = stackalloc byte[EnbVerbs.TextSize];
            fixed (byte* text = EnbVerbs.Format(buffer, verb)) client.AddChatMessage(0x13, text, false);
            return false;
        }
        uint own = client.PlayerId112C, target = Target88?.ObjectId ?? 0;
        if (Target88 is null && kind is not (EnbVerbs.Scan or EnbVerbs.Loot or EnbVerbs.Message or EnbVerbs.Tractor or EnbVerbs.Follow)) return false;
        if (client is EnbSClient { PlayersDeeds: { } deeds } && deeds.Holds(target, kind))
        {
            button.StopFlash(); // Not in the original client: his other clients go first
            return true;
        }
        var sound = "SR_scifielectronic40.wav\0"u8;
        switch (kind)
        {
            case EnbVerbs.Scan: client.SendPlayerAction(0x1E, own, 0); break;
            case EnbVerbs.Tractor: client.SendPlayerAction(1, own, 0); break;
            case EnbVerbs.Group: client.SendPlayerAction(0xA, target, 0); break;
            case EnbVerbs.Prospect: client.SendPlayerAction(0x11, target, 0); break;
            case EnbVerbs.Register: client.SendPlayerAction(0x19, target, 0); break;
            case EnbVerbs.Jumpstart: client.SendPlayerAction(0x1A, target, 0); break;
            case EnbVerbs.Loot: client.LootTarget00581E60(); break;
            case EnbVerbs.Message:
                client.OpenTell00744E70(false);
                sound = "message_1.wav\0"u8;
                break;
            case EnbVerbs.Trade:
                if (own == target) Say(client, "Cannot trade with yourself.\0"u8);
                else if (!client.CanTrade)
                {
                    button.StopFlash();
                    return true;
                }
                else client.SendPlayerAction(0x14, target, 0);
                break;
            case EnbVerbs.Land:
                client.SendPlayerAction(0x1D, target, 0);
                client.QueueCameraEvent(8);
                client.SetLandingTarget13B8(target);
                EnbBridgeInterfaceMesh.PlaySound("Landing_Init\0"u8);
                if (client.GetObject1130() is { } ship)
                {
                    ship.HidesWarp = true;
                    ship.EndWarp();
                }
                button.StopFlash();
                return true;
            case EnbVerbs.Dock:
                client.SendPlayerAction(0x1C, target, 0);
                client.GetObject1130()?.EndWarp();
                button.StopFlash();
                return true;
            case EnbVerbs.Gate:
                client.SendPlayerAction(0x12, target, client.IsCameraOptionOn(3) ? 0 : 1);
                EnbBridgeInterfaceMesh.PlaySound(sound);
                client.GetObject1130()?.EndWarp();
                button.StopFlash();
                return true;
            case EnbVerbs.Follow:
                if (Target88 is not null && own == target)
                {
                    Say(client, "Cannot autofollow self.\0"u8);
                    button.StopFlash();
                    return true;
                }
                client.SendMove(0xC);
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0xFA);
                return false;
        }
        EnbBridgeInterfaceMesh.PlaySound(sound);
        button.StopFlash();
        return true;
    }

    private static void Say(IEnbInterfaceClient client, ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) client.AddChatMessage(0x11, p, false);
    }
}
