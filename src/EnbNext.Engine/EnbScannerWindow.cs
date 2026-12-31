using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The scanner of the cockpit (0x1B0 bytes, vtable 00AF724C on the display's 00AF3758; ui_scan.cpp 0060D800..00610570): the display of the target (<see cref="EnbTargetDisplay"/>)
/// on the model TSI08A, with what can be done with the target (<see cref="EnbVerbWindow"/>), how dangerous it is, whose it is (its faction in the colour of what the player is to it, or its
/// tech level), two buttons for the next and the last target, and the gauges of a skill it prepares that can be interrupted (<see cref="EnbInterruptGauges"/>). The cockpit makes it
/// (0057DD20), calls <see cref="Load"/> and gives it to the view; the main view tells it the target (<see cref="SetTarget(EnbClientGameObject, in EnbHeapString, in EnbHeapString, int)"/>,
/// 00512400). Type: +0x1B0.</summary>
public sealed unsafe class EnbScannerWindow : EnbTargetDisplay
{
    /// <summary>00B8899C: ui_scan.cpp.</summary>
    private const uint File = 0x00B8899C;
    /// <summary>00BE5E10, set by 0060D7D0: so long the end of a skill is told.</summary>
    private const long ToldFor = 2000;
    private static readonly Vector3 Grey = new(0.7f), Green = new(0.1f, 1f, 0.1f), Yellow = new(1f, 1f, 0.1f), Red = new(1f, 0.1f, 0.1f);

    private static readonly EnbSignalHandler<EnbRelationshipChangeEvent> OnRelationship =
        static (object target, ref EnbRelationshipChangeEvent e, nuint key, object? sender) => ((EnbScannerWindow)target).OnRelationshipChange(sender);

    /// <summary>+0x188: the scanner's model with its rows, its own.</summary>
    public EnbBridgeInterfaceMesh? Mesh188 { get; private set; }
    /// <summary>+0x190, +0x194: the last target, the next one.</summary>
    public EnbUiButtonGadget? Previous190 { get; private set; }
    public EnbUiButtonGadget? Next194 { get; private set; }
    /// <summary>+0x19C, counted.</summary>
    public EnbVerbWindow? Verbs19C { get; private set; }
    /// <summary>+0x1A8, +0x1AC: how dangerous it is, whose it is.</summary>
    public EnbInterfaceTextElementRenderObj? Danger1A8 { get; private set; }
    public EnbInterfaceTextElementRenderObj? Faction1AC { get; private set; }

    // +0x1A0, a block of its own (0x38 bytes, 0060FBA0): the skill that can be interrupted. +0 is this window.
    /// <summary>+4: what it is called.</summary>
    private EnbHeapString _skillName04;
    /// <summary>+0x14: the same on the screen, and how it ended.</summary>
    public EnbInterfaceTextElementRenderObj? SkillText14 { get; private set; }
    /// <summary>+0x18: it has ended, at the time +0x20.</summary>
    private bool _ended18;
    private long _endedAt20;
    /// <summary>+0x28: the state it is in: 0 none, 1 prepared, 2 interrupted, 3 not to be interrupted any more, 4 done, 5 given up.</summary>
    public int SkillState28 { get; private set; }
    /// <summary>+0x2C.</summary>
    public EnbInterruptGauges? Gauges2C { get; private set; }
    /// <summary>+0x30: the model of the gauges.</summary>
    public EnbRenderObjClass? SkillModel30 { get; private set; }

    /// <summary>ScannerHudControllerCtor 0060D800(view, layer) (thunk of 0057DD20, RET 8).</summary>
    public EnbScannerWindow(EnbUiView view, in EnbRenderLayer layer) : base(view, null, in layer, 0x1B0) => _skillName04.Construct();

    /// <summary>vt+0 0060D8A0 -&gt; ScannerHudControllerDtor 0060DF90: it hears no more of the target; the verbs; the skill; the model, the texts, the base's. Retail leaves the verbs in their
    /// view, without the model they stand on, until that goes; here they leave it too.</summary>
    protected override void Destruct()
    {
        if (Target88 is { } target) EnbSignalMap.Game.Disconnect(target.Address, this, OnRelationship);
        if (Verbs19C is { } verbs)
        {
            verbs.SetView(null, false);
            verbs.Release();
            Verbs19C = null;
        }
        RestartSkill(); // 0060FC60
        SkillText14?.ReleaseRef();
        SkillText14 = null;
        _skillName04.Destruct();
        Mesh188?.Destroy();
        Mesh188 = null;
        Faction1AC?.ReleaseRef();
        Faction1AC = null;
        Danger1A8?.ReleaseRef();
        Danger1A8 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 InitializeScannerHudController 0060D8D0: the model (0060DEA0; a second time is asserted, line 0x10E) at its place, the two buttons, the verbs, the two texts one level
    /// before the frame of the target, then the display's. A part for a button that the model lacks is asserted (line 0xB9), and that button left out.</summary>
    public override void Load()
    {
        if (Mesh188 is not null) EnbRetailReport.ReportAssertionFailure(0x00B88990, File, 0x10E);
        Mesh188 = new EnbBridgeInterfaceMesh("TSI08A", 5);
        if (Mesh188.Model1C is { } robj)
        {
            robj.SetPosition(new Vector3(248f, -162f, 0f));
            SetModel(robj);
        }
        if (ModelA0 is not { } model)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B78C78, File, 0xE0);
            return;
        }
        Previous190 = MakeButton(model, 6, "PREV_TARGET", "PREV_TARGET\0"u8);
        Next194 = MakeButton(model, 7, "NEXT_TARGET", "NEXT_TARGET\0"u8);
        Verbs19C = new EnbVerbWindow(View48!, in LayerA4, Mesh188);
        Verbs19C.Load();
        View48!.Attach(Verbs19C);
        Danger1A8 = new EnbInterfaceTextElementRenderObj("MFD_CON\0"u8, model, null);
        Faction1AC = new EnbInterfaceTextElementRenderObj("MFD_FACTION\0"u8, model, null);
        int level = model.GetStaticSortLevel();
        if (level == 0 && model.GetSubObjectByName("FRAME_SELECT") is { } frame)
        {
            level = frame.GetStaticSortLevel();
            frame.ReleaseRef();
        }
        level = level > 1 ? level - 1 : 8;
        Danger1A8.SetStaticSortLevel(level);
        Faction1AC.SetStaticSortLevel(level);
        base.Load();
    }

    private EnbUiButtonGadget? MakeButton(EnbRenderObjClass model, int id, string part, ReadOnlySpan<byte> key)
    {
        if (model.GetSubObjectByName(part) is not { } robj)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B78C78, File, 0xB9);
            return null;
        }
        var button = new EnbUiButtonGadget(robj, in LayerA4, 0x55, 3);
        button.SetLocalizedTooltip("UI_SCAN\0"u8, key);
        robj.ReleaseRef();
        Gadgets64.Add(button, id, View48);
        return button;
    }

    /// <summary>vt+0x58 0060E1E0 (raw): the model into the scene, then the display's. (It asks for the places of the bones "RIGHT_BUTTON" and "verb_menu" too, and uses neither.)</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            if (ModelA0!.PeekScene() is null && LayerA4.Scene1C is { } scene && !IsUnseen) ModelA0.AddToScene(scene);
            base.Open();
        }
        finally { sort.Close(); }
    }

    /// <summary>Not in the original client: its model is in no scene, and the target is not drawn on its glass.</summary>
    internal void SetUnseen(bool on)
    {
        if (on == IsUnseen) return;
        IsUnseen = on;
        if (!Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            if (on) ModelA0!.RemoveFromScene();
            else if (LayerA4.Scene1C is { } scene) ModelA0!.AddToScene(scene);
        }
        finally { sort.Close(); }
        ShowFirstPage();
    }

    /// <summary>vt+0x5C 0060E2C0.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        if (ModelA0!.PeekScene() is not null) ModelA0.RemoveFromScene();
        base.Close();
    }

    /// <summary>vt+0x60 0060E480 (raw): under the mouse a button tells how many objects the radar has; the texts and the gauges; the model; the display's.</summary>
    public override void Step()
    {
        if (Client40?.GetSClient()?.RadarCount1354 is { } count)
        {
            if (IsUnderMouse(Next194)) Next194!.SetLocalizedTooltip("UI_SCAN\0"u8, "NEXT_TARGET\0"u8, count);
            else if (IsUnderMouse(Previous190)) Previous190!.SetLocalizedTooltip("UI_SCAN\0"u8, "PREV_TARGET\0"u8, count);
        }
        Refresh(false);
        Mesh188!.Step();
        base.Step();
    }

    private static bool IsUnderMouse(EnbGadget? gadget) => gadget is not null && (gadget.Flags2C >> 8 & 1) != 0;

    /// <summary>vt+0x68 0060E300(id) (RET 4; raw): 6 the last target, 7 the next one, of the kind that was chosen last; with the right button of all. The wheel (0x101 up, 0x102 down) does the
    /// same on any other of the display's gadgets, with its event 0x800 of all. The rest is the display's. No client, no sclient and no targeting are reported (lines 0x2DD, 0x2E0, 0x2E3) and
    /// asserted (line 0x1D4).</summary>
    public override bool OnAction(int id)
    {
        bool next, ofKind = (EnbGadget.EventFlags & 0x70) == 0;
        if (id == 6) next = false;
        else if (id == 7) next = true;
        else if (EnbGadget.LastEvent.Key is 0x101 or 0x102)
        {
            next = EnbGadget.LastEvent.Key == 0x101;
            ofKind = (EnbGadget.EventFlags >> 11 & 1) == 0;
        }
        else return base.OnAction(id);
        if (Client40 is not { } client) EnbRetailReport.ReportFailIfTriggered(0x00B7C16C, File, 0x2DD);
        else if (client.GetSClient() is not { } sclient) EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x2E0);
        else if (!sclient.SelectTarget12A4(next, ofKind)) EnbRetailReport.ReportFailIfTriggered(0x00B889D8, File, 0x2E3);
        else
        {
            EnbBridgeInterfaceMesh.PlaySound("ButtonClick02.wav\0"u8);
            return true;
        }
        EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x1D4);
        return false;
    }

    /// <summary>0060E540(object, danger, sound, level) (RET 0x10), from the main view (00512400): the target, with what the server says of it.</summary>
    public void SetTarget(EnbClientGameObject? target, in EnbHeapString danger, in EnbHeapString sound, int level)
    {
        SetTarget(target);
        ShowDanger(target, in danger, in sound, level);
    }

    /// <summary>vt+0x88 0060E580(object) (RET 4; raw): the same one: nothing. The window is covered meanwhile, so one that is not open is reported (0x141, 0x14C).</summary>
    public override void SetTarget(EnbClientGameObject? target)
    {
        if (target == Target88) return;
        Cover();
        if (Target88 is { } before)
        {
            EnbSignalMap.Game.Disconnect(before.Address, this, OnRelationship);
            ResetSkill();
        }
        base.SetTarget(target);
        if (target is not null) EnbSignalMap.Game.Connect(target.Address, this, OnRelationship);
        TakeColour(target);
        Verbs19C!.SetTarget(Target88);
        Refresh(true);
        Uncover();
    }

    /// <summary>0060ED10(event, object) (RET 8): what the target is to the player. Of another object: reported (00B88A68, line 0x295).</summary>
    private void OnRelationshipChange(object? sender)
    {
        if (sender != Target88) EnbRetailReport.ReportFailIfTriggered(0x00B88A68, File, 0x295);
        else TakeColour(Target88);
    }

    /// <summary>0060EFE0(object) (RET 4; raw): the danger in the colour the target has on the radar; without one it goes. No client: reported (lines 0x2D0, 0x2D3).</summary>
    private void TakeColour(EnbClientGameObject? target)
    {
        if (target is null)
        {
            Danger1A8!.SetHidden(true);
            Danger1A8.RestartText(1);
        }
        else if (Client40 is not { } client) EnbRetailReport.ReportFailIfTriggered(0x00B76408, File, 0x2D0);
        else if (client.GetSClient() is not EnbClientBase sclient) EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x2D3);
        else SetColour(Danger1A8!, EnbPlayerRelationship.GetGutterColours(sclient, target).Target.First);
    }

    // In line, at each place: +0x494 without its fourth, then +0x4A4 from it.
    private static void SetColour(EnbInterfaceTextElementRenderObj text, Vector3 colour)
    {
        text.Colour494 = new Vector4(colour, text.Colour494.W);
        text.Colour4A4 = text.Colour494;
    }

    /// <summary>0060ED60(object, danger, sound, level) (RET 0x10; raw): none for no object, for one whose tree is called "Earth" (no tree of this client is) and when the server says nothing; else that, or
    /// with a level from 0 on "Combat Level %d" in its place; and the sound.</summary>
    private void ShowDanger(EnbClientGameObject? target, in EnbHeapString danger, in EnbHeapString sound, int level)
    {
        if (target is null || target.AuxDataTree != null && EnbGadget.TextOf(target.AuxDataTree->Property.FullName.Text).SequenceEqual("Earth"u8))
        {
            Danger1A8!.SetHidden(true);
            return;
        }
        if (danger.Length == 0)
        {
            Danger1A8!.SetHidden(true);
            Danger1A8.RestartText(1);
            return;
        }
        Danger1A8!.RestartText(2);
        Danger1A8.SetHidden(false);
        if (level >= 0) SetNumber(Danger1A8, "Combat Level "u8, level);
        else Danger1A8.SetTextWidgetText(new ReadOnlySpan<byte>(danger.CStr(), (int)danger.Length + 1), 0);
        if (sound.Length != 0) EnbBridgeInterfaceMesh.PlaySound(new ReadOnlySpan<byte>(sound.CStr(), (int)sound.Length + 1));
    }

    private static void SetNumber(EnbInterfaceTextElementRenderObj text, ReadOnlySpan<byte> before, int number)
    {
        Span<byte> room = stackalloc byte[0x40];
        room.Clear();
        before.CopyTo(room);
        System.Buffers.Text.Utf8Formatter.TryFormat(number, room[before.Length..], out int count);
        text.SetTextWidgetText(room[..(before.Length + count + 1)], 0);
    }

    // The value of a name in the target's tree, null without a valid one.
    private static EnbAuxDataValue<T>* Find<T>(EnbAuxDataObject* tree, byte* name) where T : unmanaged
    {
        EnbAuxDataName key = default;
        key.Construct(name);
        return EnbAuxDataTrees.FindValidValue<T>(tree, &key);
    }

    private static EnbAuxDataString* FindText(EnbAuxDataObject* tree, byte* name)
    {
        EnbAuxDataName key = default;
        key.Construct(name);
        var text = EnbAuxDataTrees.FindString(tree, &key);
        return text != null && text->Property.State != 0 ? text : null;
    }

    /// <summary>RefreshSelectedSkillState 0060F1A0(anew) (RET 4; raw), once a frame, and with true for another target: the skill the target prepares. While its gauges are there, nothing
    /// else; 2 seconds after its end they go, and what comes below is told as for another target. The faction: its name, green from 2000 on, red below -2000, else yellow, grey when the player's
    /// data does not know it. Then the tech level, grey, in the same place. Both only when something came with the last update.</summary>
    private void Refresh(bool anew)
    {
        if (anew) Faction1AC!.SetHidden(true);
        if (Target88 is not { } target || target.AuxDataTree is var tree && tree == null) return;
        bool restarted = false;
        var state = Find<EnbInterruptState>(tree, EnbAuxDataNames.InterruptState);
        if (state != null)
        {
            switch ((uint)state->Value)
            {
                case 0: break; // nothing is prepared: 0060F984 has the end of the table for it, and the server says it of every ship that has had one
                case 1:
                    if (SkillState28 == 1) break;
                    SkillState28 = 1;
                    StartSkill(target);
                    break;
                case 2: EndSkill(2, "Interrupted!\0"u8); break;
                case 3: EndSkill(3, "Interruption Failed!\0"u8); break;
                case 4: EndSkill(4, "Skill Activated!\0"u8); break;
                case 5: EndSkill(5, "Skill Deactivated\0"u8); break;
                default: EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x327); break;
            }
        }
        if (Gauges2C is not null)
        {
            if (_ended18 && Client40!.FrameTime10BC - _endedAt20 >= ToldFor)
            {
                _ended18 = false;
                RestartSkill();
                restarted = true;
            }
            if (Gauges2C is { } gauges)
            {
                var progress = Find<float>(tree, EnbAuxDataNames.InterruptProgress);
                gauges.Progress40 = progress == null ? 0f : progress->Value;
                gauges.State38 = SkillState28;
                gauges.Step();
                return;
            }
        }
        anew |= restarted;
        var faction = FindText(tree, EnbAuxDataNames.FactionIdentifier);
        if (faction != null)
        {
            if (Client40 is not { } client)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B7DB1C, File, 0x341);
                return;
            }
            if (client.GetSClient() is not { } sclient)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x343);
                return;
            }
            if (sclient.PlayerTree12C0 == null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B78154, File, 0x346);
                return;
            }
            ShowFaction(sclient.PlayerTree12C0, faction->Value, anew);
        }
        var level = Find<int>(tree, EnbAuxDataNames.TechLevel);
        if (level == null || level->Property.State <= (anew ? 0u : 1u) || level->Value == 0) return;
        SetNumber(Faction1AC!, "Tech Level: "u8, level->Value);
        SetColour(Faction1AC!, Grey);
        Faction1AC!.SetHidden(false);
    }

    // The middle of 0060F1A0.
    private void ShowFaction(EnbAuxDataObject* player, byte* faction, bool anew)
    {
        EnbAuxDataName key = default;
        key.Construct(EnbAuxDataNames.Reputation);
        var reputation = (EnbReputationAuxData*)EnbAuxDataTrees.FindObject(player, &key);
        if (reputation == null || reputation->Object.Property.State <= (anew ? 0u : 1u)) return;
        var text = Faction1AC!;
        text.SetHidden(false);
        text.SetTextWidgetText("\0"u8, 0);
        EnbHeapString name = default;
        name.Construct(faction);
        var shown = EnbFactionNames.FindName(&name);
        name.Destruct();
        SetColour(text, Grey);
        for (var at = reputation->Faction.Begin; at < reputation->Faction.End; at++)
        {
            var one = (EnbFactionAuxData*)*at;
            if (one->Name.Value == null || !EnbGadget.TextOf(one->Name.Value).SequenceEqual(EnbGadget.TextOf(faction))) continue;
            int reaction = (int)EnbX87.Ftol(one->Reaction.Value);
            SetColour(text, reaction >= 2000 ? Green : reaction < -2000 ? Red : Yellow);
            break;
        }
        text.SetTextWidgetText(new ReadOnlySpan<byte>(shown->CStr(), (int)shown->Length + 1), 0);
    }

    // The cases 2 to 5 of 0060F1A0: only of one that is prepared. Without the gauges' model there is no text either (retail reads through the null then).
    private void EndSkill(int state, ReadOnlySpan<byte> text)
    {
        if (SkillState28 != 1) return;
        SkillState28 = state;
        SkillText14?.SetTextWidgetText(text, 0);
        _ended18 = true;
        _endedAt20 = Client40!.FrameTime10BC;
    }

    /// <summary>0060E6A0(object) (RET 4; raw): the gauges' model "tsi08c" on the bone "BONE_INTER", the gauges, the skill's name in the place of the faction. When the model is new, the state
    /// goes back to 0, and so the next frame does it all once more, as in retail. Covered meanwhile: during <see cref="SetTarget(EnbClientGameObject)"/>, which covers it too, that is reported
    /// (0x140, 0x14C).</summary>
    private void StartSkill(EnbClientGameObject obj)
    {
        Cover();
        try { ShowSkill(obj); }
        finally { Uncover(); }
    }

    private void ShowSkill(EnbClientGameObject obj)
    {
        _ended18 = false;
        if (SkillModel30 is null && EnbW3DAssetManager.Instance!.CreateRenderObj("tsi08c") is { } made)
        {
            // Not as in retail, which has the model at +0x30 first: a part that cannot be made leaves nothing, as when there is no model, and the next skill begins anew.
            try
            {
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(made, false);
                Mesh188!.Model1C!.AddSubObjectToBone(made, "BONE_INTER");
                ForgetSkill();
                Gauges2C = new EnbInterruptGauges(made, in LayerA4, this, obj, -1);
                EnbRenderObjFunctions.SetSortLevel(made, 8, true);
            }
            catch
            {
                ForgetSkill();
                SkillState28 = 1;
                Mesh188!.Model1C!.RemoveSubObject(made);
                made.ReleaseRef();
                throw;
            }

            SkillModel30 = made;
        }
        if (SkillModel30 is not null)
        {
            Gauges2C!.Reset();
            Gauges2C.Start28 = Client40!.FrameTime10BC;
            EnbAuxDataName key = default;
            key.Construct(EnbAuxDataNames.InterruptibleActivationTime);
            var time = EnbAuxDataTrees.FindTime(obj.AuxDataTree, &key);
            if (time != null && time->Property.State != 0) Gauges2C.End30 = time->Value;
            var name = FindText(obj.AuxDataTree, EnbAuxDataNames.InterruptibleAbilityName);
            if (name != null) _skillName04.Assign(name->Value);
            else fixed (byte* unknown = "Unknown Skill\0"u8) _skillName04.Assign(unknown);
            if (SkillText14 is null)
            {
                SkillText14 = new EnbInterfaceTextElementRenderObj("MFD_INTERRUPT\0"u8, ModelA0!, null);
                SkillText14.SetStaticSortLevel(8);
            }
            SkillText14.SetTextWidgetText(new ReadOnlySpan<byte>(_skillName04.CStr(), (int)_skillName04.Length + 1), 0);
            SkillText14.SetHidden(false);
            Faction1AC!.SetHidden(true);
        }
    }

    // 0060FDC0, in line in 0060E6A0 and 0060FEE0: no gauges, no name, no state.
    private void ForgetSkill()
    {
        if (Gauges2C is { } gauges)
        {
            gauges.LeaveWindow();
            gauges.Destroy();
            Gauges2C = null;
        }
        SkillState28 = 0;
        fixed (byte* none = "\0"u8) _skillName04.Assign(none);
        _ended18 = false;
    }

    /// <summary>0060FEE0 (raw): the skill is over. In a window that is open and not covered it is asserted (00B7F6FC, line 0x41F).</summary>
    private void ResetSkill()
    {
        if (Cover80 is null && Open7C) EnbRetailReport.ReportAssertionFailure(0x00B7F6FC, File, 0x41F);
        ForgetSkill();
        SkillText14?.SetTextWidgetText("\0"u8, 0);
        SkillText14?.SetHidden(true);
        if (SkillModel30 is null) return;
        SkillModel30.RemoveFromScene();
        SkillModel30.ReleaseRef();
        SkillModel30 = null;
    }

    // In line in 0060F1A0, 0060DF90 and 0060FC60: closed for it and opened again, so the display begins with the target's picture again.
    private void RestartSkill()
    {
        bool open = Open7C;
        if (open) Close();
        ResetSkill();
        if (open) Open();
    }
}
