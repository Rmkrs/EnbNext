using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

using EnbNext.RetailMath;

namespace EnbNext.Engine;

// What others ask the sclient.
public unsafe partial class EnbSClient
{
    /// <summary>FindAvatarByObjectId 0074C840: the avatar of an object, made ready to be shown if it is not yet (0077E610), in the colours of its ship (00780810); null
    /// without one.</summary>
    public EnbClientAvatarObject? FindAvatar(uint id)
    {
        if (Avatars.Find(id)?.Avatar is not { } avatar) return null;
        avatar.Initialize();
        avatar.ApplyShipColours(EnvironmentMap);
        return avatar;
    }

    /// <summary>0074C7B0: the same with a reference for the caller (0077E3F0).</summary>
    public EnbClientAvatarObject? TakeAvatar(uint id)
    {
        var avatar = FindAvatar(id);
        avatar?.AddRef();
        return avatar;
    }

    bool IEnbInterfaceClient.HasAvatar(uint id, EnbClientAvatarObject person) => ReferenceEquals(Avatars.Find(id)?.Avatar, person);

    /// <summary>FindAvatarAppearanceByObjectId 0074C960: how the avatar looks (its +0xF8), or null.</summary>
    public EnbClientAvatarData? FindAvatarData(uint id) => Avatars.Find(id)?.Avatar?.AvatarData;

    /// <summary>ClientIsInGroup 0074D570: one of the five members of the player's "GroupInfo" has a name.</summary>
    public bool IsInGroup()
    {
        var group = FindGroup();
        if (group == null) return false;
        for (var member = group->Members.Begin; member < group->Members.End; member++)
        {
            byte* name = ((EnbGroupMemberAuxData*)*member)->Name.Value;
            if (name != null && *name != 0) return true;
        }
        return false;
    }

    /// <summary>ClientIsGroupLeader 0074D690.</summary>
    public bool IsGroupLeader()
    {
        var group = FindGroup();
        return group != null && group->IsGroupLeader.Value != 0;
    }

    // "GroupInfo" of the player's tree while it is valid. One of another class is reported.
    internal EnbGroupInfoAuxData* FindGroup()
    {
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.GroupInfo);
        var group = (EnbGroupInfoAuxData*)EnbAuxDataTrees.FindObject(LocalPlayer.Player, &name);
        return group == null || group->Object.Property.State == 0 ? null : group;
    }

    /// <summary>Not in the original client: the player's own ship, or that of a member of the group as it is now.</summary>
    internal bool IsOwnOrInGroup(uint id)
    {
        if (id == 0) return false; // that of an empty place of the group
        if (id == PlayerObjectId) return true;
        var group = FindGroup();
        if (group == null) return false;
        for (var member = group->Members.Begin; member < group->Members.End; member++)
            if ((uint)((EnbGroupMemberAuxData*)*member)->GameID.Value == id) return true;
        return false;
    }

    /// <summary>0074D730: some object attacks the player (its +0x130).</summary>
    public bool IsPlayerAttacked()
    {
        for (var node = GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
            if (node.NodeObject!.Relationship.IsAttacking != 0) return true;
        return false;
    }

    /// <summary>ClientIsInAvatarPresentationMode 00744B60: the view that is shown is that of a station.</summary>
    public bool IsInAvatarPresentation => Packets.IEnbPacketSClient.IsInAvatarPresentationMode(this);

    /// <summary>GetCurrentTargetClientObject 00744FE0, the main view's vt+0x5C (005136D0): what the display of the target shows; none without a main view or
    /// cockpit.</summary>
    public EnbClientGameObject? GetMainViewTarget() => (MainView1354?.Interface1D0 as IEnbSClientCockpit)?.ShownTarget;

    /// <summary>+0x48 of the radar system (+0x80 of the main view +0x1354): how many objects the gutter shows; null without it. The scanner asks for it by this name.</summary>
    public int? RadarCount1354 => (MainView1354?.Radar80 as EnbRadarSystem)?.Count48;

    /// <summary>TargetingClearTarget 007C61B0 of +0x12A4: the player has no target any more; false when there is no <see cref="Targeting12A4"/>. The windows ask for it by this name
    /// (IEnbInterfaceClient).</summary>
    public bool ClearTarget12A4()
    {
        if (Targeting12A4 is not { } targeting) return false;
        targeting.Clear();
        return true;
    }

    /// <summary>The buttons of the scanner: <paramref name="next"/> the next target, else the one before; with <paramref name="ofKind"/> of the kind that was chosen last (007C6250, 007C6280), else of all
    /// (007C61F0, 007C6220). False when there is no <see cref="Targeting12A4"/>. As <see cref="ClearTarget12A4"/> it is the windows' own name for it.</summary>
    public bool SelectTarget12A4(bool next, bool ofKind)
    {
        if (Targeting12A4 is not { } targeting) return false;
        if (ofKind)
        {
            if (next) targeting.SelectNextOfKind();
            else targeting.SelectPreviousOfKind();
        }
        else if (next) targeting.SelectNext();
        else targeting.SelectPrevious();
        return true;
    }

    /// <summary>IsAvatarIncapacitated 00750B60: "IsIncapacitated" of the player's object, while it is valid.</summary>
    public bool IsPlayerIncapacitated()
    {
        if (GetPlayerObject() is not { } player || player.AuxDataTree == null) return false;
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.IsIncapacitated);
        var value = EnbAuxDataTrees.FindValidValue<byte>(player.AuxDataTree, &name);
        return value != null && value->Value != 0;
    }

    /// <summary>0074B5E0 (00443020 of +0x1384): the task the client belongs to is the current one.</summary>
    public bool IsStateCurrent() => Task1384 is { } task && EnbSClientViewDispatch.HeldBack(task, task.Owner04);

    /// <summary>SClientFindLiveEffectById 00727AD0 (vt+0x50).</summary>
    public override EnbEffectBase? FindLiveEffectById(uint id) => Effects.Find(id);

    /// <summary>SClientRegisterEffect 00727780 (vt+0x48) with the scene and the camera of the main view (its vt+0x64 and vt+0x7C).</summary>
    public virtual void AddEffect(EnbEffectBase effect) => Effects.Register(effect, MainView1354?.GetWorldScene(), MainView1354?.GetCamera());

    void Packets.IEnbPacketSClient.AddEffectOverInterface(EnbEffectBase effect)
        => Effects.Register(effect, OwnLabels is { IsModern: true } ? MainView1354?.NumbersUnderWindows : MainView1354?.Scene24, MainView1354?.GetCamera());

    /// <summary>SClientAddGameObjectAndNotify 00744B90 (vt+0x40): the main view hears of it too.</summary>
    public override void AddGameObject(EnbClientGameObject obj)
    {
        ClientAddGameObject(obj);
        MainView1354?.AddGameObject(obj);
    }

    /// <summary>SClientRemoveGameObjectAndNotify 00744BD0 (vt+0x44).</summary>
    public override EnbClientGameObject? RemoveGameObject(uint id)
    {
        var obj = ClientRemoveGameObject(id);
        if (obj != null) MainView1354?.RemoveGameObject(obj);
        return obj;
    }

    /// <summary>SClientPrepareMainViewForStartPacket 00745160 (raw): it does not load any more, and the cockpit begins anew. Reported: no main view (line 0x86E), no cockpit
    /// (0x870).</summary>
    public virtual void PrepareMainViewForStart()
    {
        IsLoading = false;
        NewSectorForNext();
        if (MainView1354 is not { } view)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B98A2C, SourceFile, 0x86E);
            return;
        }
        if (view.Interface1D0 is not { } cockpit)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B98A20, SourceFile, 0x870);
            return;
        }
        (cockpit as IEnbSClientCockpit)?.ResetForStart();
    }

    /// <summary>ResetLoadedMapStateForStart 00692330 on +0x1368.</summary>
    public virtual void ResetLoadedMap() => LoadingView?.ResetLoadedMap();

    /// <summary>The render step of the packet loop 007427C0: while the client is held back the loading map is drawn before every packet.</summary>
    public virtual void RenderStalledView()
    {
        if (IsStateCurrent() && LoadingView is { Byte68: true } view) view.Render(true);
    }

    /// <summary>AddChatMessage 0074D990(kind, text, without its head) (RET 0xC; raw): a line for the chat, with what it is before it, "COMPUTER: " and so on, and a sound for an error; the one for a warning comes only when
    /// the player has the warnings switched off (retail). Without a chat: reported ("!chatpanel" 00B8C9B4, line 0x11F1). The kinds 6 and 0x15 go to the lines of text (+0x1280, 005A7A50 "MessageLine", 3000) too, and 0x16
    /// ("QuickLine", as long as its font needs) only there, all without the head.</summary>
    public virtual void AddChatMessage(int kind, byte* text, bool plain)
    {
        if (text == null || *text == 0) return;
        if (Options is { } options)
        {
            bool error = kind == 0x11 && options.GetBoolean("Chat_Errors_IC"u8) || kind == 0x13 && options.GetBoolean("Chat_Errors_System"u8); // 00B82E8C, 00B9A44C
            if (error) EnbRslSoundSystem.LoadAudioResource("Text_Error"u8, 2); // 00B9A43C
            else if (kind == 0x15 && !options.GetBoolean("Chat_Warnings"u8)) EnbRslSoundSystem.LoadAudioResource("Text_Warning"u8, 2); // 00B82EA0, 00B9A464
        }
        if (ChatPanel is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8C9B4, SourceFile, 0x11F1);
            return;
        }
        if (kind is 6 or 0x15 or 0x16 && Lines1280 is Packets.IEnbServerLines lines)
        {
            fixed (byte* font = kind == 0x16 ? "QuickLine\0"u8 : "MessageLine\0"u8) lines.Show(text, kind == 0x16 ? 0 : 3000, font, 3); // 00B9A3F4, 00B80E28
        }
        if (kind == 0x16 || ChatPanel is not EnbChatPanel panel) return;
        var head = plain ? default : kind switch
        {
            0 or 0x11 => "COMPUTER: "u8, // 00B9A3E4
            6 => "TIP: "u8, // 00B9A434
            0x15 => "WARNING: "u8, // 00B9A428
            0x13 => "SYSTEM: "u8, // 00B9A41C
            1 or 0x12 or 0x14 => "OUTDATED MESSAGE TYPE: "u8, // 00B9A400
            _ => default,
        };
        EnbHeapString line = default;
        line.Construct();
        if (!head.IsEmpty) fixed (byte* start = head) line.Assign(start, (uint)head.Length);
        line.Append(text);
        panel.AddMessage(kind, in line);
        ChatListener?.Add(kind, in line);
        line.Destruct();
    }

    /// <summary>Next's own, not retail's: whoever hears each line that comes into the chat, with its head: the store under the Modern UI's chat. Null while the player has retail's interface, and then it costs
    /// nothing.</summary>
    public IEnbChatListener? ChatListener { get; set; }

    /// <summary>The same for a text of the client's own; it may have no 0 at its end.</summary>
    public virtual void AddChatMessage(int kind, ReadOnlySpan<byte> text, bool plain)
    {
        Span<byte> line = text.Length < 0x400 ? stackalloc byte[text.Length + 1] : new byte[text.Length + 1];
        text.CopyTo(line);
        line[^1] = 0;
        fixed (byte* start = line) AddChatMessage(kind, start, plain);
    }
}
