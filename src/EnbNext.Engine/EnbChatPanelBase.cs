using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A window whose look is one model without rows (0xA0 bytes, vtable 00AF00B4; ui_chat_panel_base.cpp 0056D280..0056E170): the base of the chat's windows, of the friends, the group and of most pages of the
/// options. It loads the model with its layout file and its texts, and makes the gadgets on its parts. vt+0x90 does nothing and nobody has another. Type: +0xA0.</summary>
public abstract unsafe class EnbChatPanelBase : EnbInterfaceWindow
{
    /// <summary>00B7D504: ui_chat_panel_base.cpp.</summary>
    private const uint BaseFile = 0x00B7D504;
    private static readonly EnbSignalHandler<EnbBackMovedEvent> s_onMoved = static (object target, ref EnbBackMovedEvent _, nuint _, object? _) => ((EnbChatPanelBase)target).OnMoved();

    /// <summary>+0x84: the model, counted.</summary>
    public EnbRenderObjClass? Model84;
    /// <summary>+0x88: the name of its layout file, with a 0; empty without one.</summary>
    private byte[] _file88 = [];
    /// <summary>+0x98: 0 each time it opens.</summary>
    protected internal int Value98;
    /// <summary>+0x9C: the background the window is moved by.</summary>
    private EnbMovableBackGadget? _back9C;

    /// <summary>0056D280(client) (RET 4). <paramref name="size"/>: retail's size of the class.</summary>
    protected EnbChatPanelBase(IEnbInterfaceClient? client, uint size) : base(client, size) { }

    /// <summary>vt+0 0056D300 -&gt; 0056D330: the background is no longer listened to, the texts and the layout file, the model out of what it hangs on.</summary>
    protected override void Destruct()
    {
        if (_back9C is not null) EnbSignalMap.Interface.Disconnect(_back9C.SignalKey, this, s_onMoved);
        _back9C = null;
        if (Model84 is { } model)
        {
            if (_file88.Length != 0)
            {
                EnbAttachedTexts.Instance!.Remove(model);
                EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, _file88);
            }
            if (model.GetContainer() is not null) model.RemoveFromScene();
            Model84 = null;
            base.Destruct();
            model.ReleaseRef();
        }
        else base.Destruct();
    }

    /// <summary>vt+0x58 0056D4F0.</summary>
    public override void Open() => OpenPanel();

    /// <summary>0056D4F0.</summary>
    protected void OpenPanel()
    {
        Value98 = 0;
        OpenBase();
    }

    /// <summary>vt+0x98 0056DB20(name, layout file) (RET 8; raw): the model of that name, one of the window's objects when it hangs on nothing, and with a layout file the texts that stand in it for the model. No
    /// model: reported ("!InterfaceMesh" 00B7A284, line 0xA2), false.</summary>
    protected virtual bool LoadModel(ReadOnlySpan<byte> name, ReadOnlySpan<byte> file) => LoadPanelModel(name, file);

    /// <summary>0056DB20.</summary>
    protected bool LoadPanelModel(ReadOnlySpan<byte> name, ReadOnlySpan<byte> file)
    {
        var model = EnbW3DAssetManager.Instance!.CreateRenderObj(System.Text.Encoding.Latin1.GetString(name[..EnbStringClass.StrLen(name)]));
        Model84?.ReleaseRef();
        Model84 = model;
        if (model is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7A284, BaseFile, 0xA2);
            return false;
        }
        if (model.GetContainer() is null && model.PeekScene() is null) Objects58.Add(model, null);
        if (file.IsEmpty) return true;
        _file88 = file.ToArray();
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, _file88);
        EnbAttachedTexts.Instance!.Add(model);
        return true;
    }

    /// <summary>A part of the model, counted; none: reported ("!robj" 00B7200C).</summary>
    protected EnbRenderObjClass? FindPart(string name, int line)
    {
        var part = Model84!.GetSubObjectByName(name);
        if (part is null) EnbRetailReport.ReportFailIfTriggered(0x00B7200C, BaseFile, line);
        return part;
    }

    /// <summary>0056D510(name, id, text) (RET 0xC; raw): a button on the part of that name, with the text of the other name on it (none: null). A name that is none is reported (00B7D4E4, line 0x5E), a part that is not
    /// there too (0x61): no button.</summary>
    protected EnbUiButtonGadget? AddButton(string name, int id, ReadOnlySpan<byte> text)
    {
        if (string.IsNullOrEmpty(name))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D4E4, BaseFile, 0x5E);
            return null;
        }
        if (FindPart(name, 0x61) is not { } part) return null;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
        var button = new EnbUiButtonGadget(part, 0x55, 3);
        Gadgets64.Add(button, id, View48);
        if (!text.IsEmpty) button.SetTextElement(EnbAttachedTexts.Instance!.Get(text, Model84));
        part.ReleaseRef();
        return button;
    }

    /// <summary>0056D6F0(name, id, text) (RET 0xC; raw): the same for a switch with a tick, off (lines 0x71 and 0x74).</summary>
    protected EnbCheckGadget? AddCheck(string name, int id, ReadOnlySpan<byte> text)
    {
        if (string.IsNullOrEmpty(name))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D4E4, BaseFile, 0x71);
            return null;
        }
        if (FindPart(name, 0x74) is not { } part) return null;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
        var check = new EnbCheckGadget(part, 0x55);
        Gadgets64.Add(check, id, View48);
        check.SetSort(-1);
        if (!text.IsEmpty) check.SetTextElement(EnbAttachedTexts.Instance!.Get(text, Model84));
        part.ReleaseRef();
        return check;
    }

    /// <summary>0056D8D0(id, past the end) (RET 8; raw): a slider, not yet on a part.</summary>
    protected EnbSliderGadget AddSlider(int id, bool pastEnd)
    {
        var slider = new EnbSliderGadget(pastEnd);
        Gadgets64.Add(slider, id, View48);
        return slider;
    }

    /// <summary>0056D970(it can be moved, its middle) (RET 8; raw): the background, behind all others. When it can be moved the window hears of it (<see cref="OnMoved"/>); a second one is reported (00B7D540, line
    /// 0x8D).</summary>
    protected EnbWindowBackGadget? AddBack(bool moves, Vector3 middle)
    {
        if (_back9C is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D540, BaseFile, 0x8D);
            return null;
        }
        EnbWindowBackGadget back;
        if (moves)
        {
            back = _back9C = new EnbMovableBackGadget(Model84, middle);
            EnbSignalMap.Interface.Connect(back.SignalKey, this, s_onMoved);
        }
        else back = new EnbWindowBackGadget(Model84);
        Gadgets64.Add(back, 0, View48);
        back.SetSort(1000);
        return back;
    }

    /// <summary>vt+0x94 005623D0: the window it lies on wants it to go; nothing. (<see cref="EnbPetitionWindow"/> has another.)</summary>
    public virtual void AskToLeave() { }

    /// <summary>vt+0x9C 005623F0, from 0056DEE0: the player moved the window.</summary>
    protected virtual void OnMoved() { }

    /// <summary>vt+0x88 0056DD80(object, bone) (RET 8; raw): the model hangs on a bone of another one, and no longer in the scene by itself.</summary>
    public virtual void AttachTo(EnbRenderObjClass? robj, string bone)
    {
        if (robj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, BaseFile, 0xB3);
            return;
        }
        if (string.IsNullOrEmpty(bone))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D564, BaseFile, 0xB4);
            return;
        }
        Objects58.Remove(Model84);
        Model84!.RemoveFromScene();
        if (!robj.AddSubObjectToBone(Model84, robj.GetBoneIndex(bone))) EnbRetailReport.ReportAssertionFailure(0x00B7D558, BaseFile, 0xBE);
    }

    /// <summary>vt+0x8C 0056DE60(object) (RET 4): off it again; another one than it hangs on is reported (00B7D584, line 0xC3).</summary>
    public virtual void DetachFrom(EnbRenderObjClass? robj)
    {
        if (robj != Model84!.GetContainer())
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D584, BaseFile, 0xC3);
            return;
        }
        Model84.RemoveFromScene();
        Objects58.Add(Model84, null);
    }
}
