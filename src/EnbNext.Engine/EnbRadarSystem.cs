using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The star map as the radar system fills it, once a frame (star_map_radar_view; +0xA8 of the player's windows, 007C8DB0).</summary>
public interface IEnbRadarStarMap
{
    /// <summary>00693020: the mouse is in it.</summary>
    bool IsUnderMouse();
    /// <summary>007C0440(under the mouse, mouse) (RET 8), before the objects of a frame; <paramref name="mouse"/> only while the mouse is in it.</summary>
    void Begin(EnbClientGameObject? underMouse, EnbStarMapHoverResolver? mouse);
    /// <summary>StarMapRadarViewUpdateObjectPresentation 007C0620(cache) (RET 4).</summary>
    void Show(in EnbRadarSystemDataCache cache);
    /// <summary>StarMapRadarViewFinalizeObjectRefresh 007C0910(target, the way shown, the way of the warp) (RET 0xC).</summary>
    void End(EnbClientGameObject? target, EnbNavigationRoute shown, EnbNavigationRoute warp);
}

/// <summary>The radar system (radar_system.cpp 00B9F270, 0x50 bytes; +0x80 of the main view, made and freed by it): once a frame it goes through all objects and says which of them the gutter and the
/// star map show; it knows the target and what is under the mouse, and the way to the target. 007BD4A0, 007BD4C0, 007BD5D0, 007BDBF0 and 007BDD50 are reached by nothing. What net7proxy.exe writes over
/// the running client is nowhere in this file, nor in the ways and the cache. <para>Not as in retail: its reports of an object without radar data (lines 0xD3, 0x174, 0x1A9, 0x209) are left out, for
/// the data is always made.</para></summary>
public sealed unsafe class EnbRadarSystem : IEnbMainViewRadar
{
    private const uint File = 0x00B9F270;

    /// <summary>+4 and +0x20 (0x1C bytes each, vtable 00B06858): the object, and in its list as long as it is there. vt+4 007BDDF0: it goes, so it is no target and not under the mouse any more.</summary>
    private sealed class Listener(EnbRadarSystem owner) : EnbObjectUpdateListener
    {
        /// <summary>+4.</summary>
        public EnbClientGameObject? Shown;

        /// <summary>vt+8, 0057DBF0.</summary>
        public void Take(EnbClientGameObject? obj)
        {
            Shown = obj;
            Listen(obj);
        }

        protected override void ObjectRemoved(EnbClientGameObject obj)
        {
            var gone = Shown;
            if (owner._target20.Shown == gone) owner.SetTarget(null);
            if (owner._mouse04.Shown == gone) owner.SetUnderMouse(null);
        }
    }

    // 00BE876C: whose names were written last; only told apart, never read.
    private static uint s_lastNamed;

    /// <summary>+0: the client.</summary>
    private readonly EnbSClient _client00;
    private readonly Listener _mouse04, _target20;
    // On the stack in retail; a class here.
    private readonly EnbStarMapHoverResolver _resolver = new();

    // Not in the original client: the map of the Modern UI has all players on it.
    private bool _allPlayers;

    /// <summary>+8.</summary>
    public EnbClientGameObject? UnderMouse => _mouse04.Shown;

    /// <summary>+0x24.</summary>
    public EnbClientGameObject? Target => _target20.Shown;

    /// <summary>+0x3C: the way that the star map shows. +0x40 (007BD960): the way of the warp.</summary>
    public readonly EnbNavigationRoute Shown3C, Warp40;

    /// <summary>+0x44: "ScanRange" (00B9115C) of the player's object. A ship's tree has no such name, only "BaseStats.ScanRange" and "CurrentStats.ScanRange", so in retail it is always 0 and the search for a
    /// way always begins with that.</summary>
    public float ScanRange44 { get; private set; }

    /// <summary>+0x48: how many objects the gutter shows.</summary>
    public int Count48 { get; private set; }

    /// <summary>+0x4C: the mouse is in the star map, so what is under it is looked for there and not in the gutter.</summary>
    public bool IsMouseInStarMap4C { get; private set; }

    /// <summary>+0x4D: the names of what is under the mouse are written to the chat, and the mouse finds what can be no target too. "/art_name" (0074ABC0) turns it on and off, for a player whose name
    /// has "[DEV]" in it.</summary>
    public bool ShowsNames4D { get; set; }

    /// <summary>g_OptionsManager (00BE8B38): "Show_Self_Name" and "Starmap_Label"; none: as when neither is set.</summary>
    public EnbOptionsManager? Options;

    /// <summary>RadarCtor 007BC770(client) (RET 4; raw). Its assertion of a client (00B80D74, line 0x40) is left out: there is one.</summary>
    public EnbRadarSystem(EnbSClient client)
    {
        _client00 = client;
        _mouse04 = new Listener(this);
        _target20 = new Listener(this);
        Shown3C = new EnbNavigationRoute(client);
        Warp40 = new EnbNavigationRoute(client);
    }

    /// <summary>007BC930.</summary>
    public void Destroy()
    {
        Shown3C.Destroy();
        Warp40.Destroy();
        _target20.Take(null);
        _mouse04.Take(null);
    }

    /// <summary>007BCA40: both ways begin anew.</summary>
    public void Refresh()
    {
        Shown3C.Clear();
        Warp40.Clear();
    }

    /// <summary>RadarSystemRefreshObjectPresentations 007BCA70(gutter, star map, scene) (RET 0xC; raw), once a frame. Navigation points are in the scene only while they are in range. An object at no
    /// place is passed over, as it was before. No player is reported (00B7FAD4, line 0x66), an entry without an object too (00B7EAFC, lines 0x90 and 0xAA).</summary>
    public void Refresh(EnbGutterRadar? gutter, IEnbRadarStarMap? starMap, IEnbSceneClass scene)
    {
        Count48 = 0;
        if (gutter == null && starMap == null) return;
        _allPlayers = starMap is EnbStarMapPip { Own: not null };
        if (_client00.GetPlayerObject() is not { } player)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7FAD4, File, 0x66);
            return;
        }
        ScanRange44 = 0f;
        if (player.AuxDataTree != null)
        {
            EnbAuxDataName name = default;
            name.Construct(EnbAuxDataNames.ScanRange);
            var range = EnbAuxDataTrees.FindValidValue<int>(player.AuxDataTree, &name);
            if (range != null) ScanRange44 = range->Value;
        }
        // 007BDFC0(player, 0): the range of the scanner is not given over, so a navigation point is in range within its own signature.
        var cache = new EnbRadarSystemDataCache { Player = player, Place = player.GetPosition(), Radius = player.GetDistanceRadius(), ScannerRange = 0f };
        _resolver.Reset(Target);
        bool inStarMap = starMap != null && starMap.IsUnderMouse();
        if (IsMouseInStarMap4C != inStarMap)
        {
            IsMouseInStarMap4C = inStarMap;
            SetUnderMouse(null);
        }
        gutter?.Begin(Target, UnderMouse, inStarMap ? null : _resolver);
        starMap?.Begin(UnderMouse, inStarMap ? _resolver : null);
        if (ShowsNames4D && gutter != null && !inStarMap)
        {
            for (var node = _client00.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
            {
                if (node.NodeObject is not { } obj)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, File, 0x90);
                    continue;
                }
                cache.SetObject(obj);
                if (cache.CanBeTargeted()) continue;
                gutter.Show(in cache);
                cache.GetGutterData(false)?.RemoveFromScene();
            }
        }
        for (var node = _client00.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            if (node.NodeObject is not { } obj)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, File, 0xAA);
                continue;
            }
            cache.SetObject(obj);
            if (obj.IsLeftOut)
            {
                // Not in retail: nobody knows where it is.
                cache.GetGutterData(false)?.RemoveFromScene();
                cache.GetStarMapData(false)?.RemoveFromScene();
                continue;
            }

            // Next's own, a wreck or an asteroid that the player does not want to see.
            bool hides = _client00.OwnLabels?.Hides(obj) == true;
            if (hides || obj.IsHiddenByNext) obj.HideByNext(hides);
            if (hides) gutter?.Hide(obj);

            bool canBeTargeted = cache.CanBeTargeted();
            var place = obj.GetPosition();
            if (!float.IsFinite(place.X) || !float.IsFinite(place.Y) || !float.IsFinite(place.Z) || !canBeTargeted) continue;
            if (cache.FindNavigationData() != null && obj.RenderObject is { } model)
            {
                if (cache.IsInRange())
                {
                    if (model.PeekScene() is null) model.AddToScene(scene);
                }
                else if (model.PeekScene() is not null) model.RemoveFromScene();
            }
            bool inGutter = gutter != null && !hides && ShouldBeInGutter(ref cache);
            var gutterData = cache.GetGutterData(inGutter);
            bool wantsStarMap = ShouldBeInStarMap(ref cache), onStarMap = starMap != null && wantsStarMap;
            var starMapData = cache.GetStarMapData(wantsStarMap);
            if (inGutter || onStarMap) cache.GetRadarData(true)!.Refresh();
            if (inGutter)
            {
                gutter!.Show(in cache);
                Count48++;
            }
            else gutterData?.RemoveFromScene();
            if (onStarMap) starMap!.Show(in cache);
            else starMapData?.RemoveFromScene();
        }
        if (_allPlayers) ((EnbStarMapPip)starMap!).LookAtNames(Target);
        var found = _resolver.Best;
        SetUnderMouse(found != null && found.ObjectId == player.ObjectId ? null : found);
        gutter?.End();
        starMap?.End(Target, Shown3C, Warp40);
        if (!ShowsNames4D || found == null || found.Address == s_lastNamed) return;
        s_lastNamed = found.Address;
        TellNames(found);
    }

    // Inline in 007BCA70 (007BDBF0): the target always, what is under the mouse in the star map too; the player only with "Show_Self_Name"; anything else that is in range.
    private bool ShouldBeInGutter(ref EnbRadarSystemDataCache cache)
    {
        if (IsMouseInStarMap4C && UnderMouse == cache.Object || cache.Object == Target) return true;
        return (!cache.IsPlayer || Options != null && Options.GetBoolean("Show_Self_Name"u8)) && cache.IsInRange();
    }

    /// <summary>RadarObjectContextShouldCreateStarMapPresentation 007BDC70(cache) (RET 4; raw): the player, all that has navigation data, and of the other players all with "Starmap_Label" 2 or more,
    /// the group's with 1, none with 0. No object: reported (line 0x1FA), and none.</summary>
    internal bool ShouldBeInStarMap(ref EnbRadarSystemDataCache cache)
    {
        if (cache.Object is not { } obj)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, File, 0x1FA);
            return false;
        }
        if (cache.IsPlayer || cache.FindNavigationData() != null) return true;
        if (obj.ObjectType != 1) return false;
        if (_allPlayers) return true;
        var data = cache.GetRadarData(true)!;
        return (Options?.GetInteger("Starmap_Label"u8) ?? 0) switch { 0 => false, 1 => data.IsInGroup, _ => true };
    }

    // The end of 007BCA70: "name: RenderObjName: model", as a line of kind 0x17.
    private void TellNames(EnbClientGameObject obj)
    {
        EnbHeapString text = default;
        text.Construct();
        obj.GetDisplayName(ref text);
        Append(ref text, ": RenderObjName: \0"u8);
        if (obj.RenderObject is not { } model) Append(ref text, "No Render Object\0"u8);
        else if ((model.GetName() ?? model.GetBaseModelName()) is { } name) Append(ref text, System.Text.Encoding.Latin1.GetBytes(name + "\0"));
        else Append(ref text, "No Name\0"u8);
        _client00.AddChatMessage(0x17, text.CStr(), false);
        text.Destruct();
    }

    private static void Append(ref EnbHeapString text, ReadOnlySpan<byte> more)
    {
        fixed (byte* bytes = more) text.Append(bytes);
    }

    /// <summary>007BD6E0(object) (RET 4; raw): the target that the server names (00512400). Its arrows in the gutter are off, and the way to it is shown, unless the warp goes over it: on land both ends,
    /// else over the navigation points; "starmap_path_statement_1.wav" when there is none. What is under the mouse is not when it is the target.</summary>
    public void SetTarget(EnbClientGameObject? obj)
    {
        if (obj == Target) return;
        Shown3C.Clear();
        if (Target is { } before) EnbRadarData.FindOrCreate(before, false)?.Choose(EnbRadarChoice.None);
        _target20.Take(obj);
        if (obj == null) return;
        var data = EnbRadarData.FindOrCreate(obj, true)!;
        if (obj == UnderMouse) SetUnderMouse(null);
        data.Choose(EnbRadarChoice.Target);
        EnbGutterData.FindOrCreate(obj, false)?.ShowArrows(false, null);
        if (Warp40.List.Contains(obj.ObjectId, true)) return;
        if (_client00.OwnWarpRoute?.Has(obj.ObjectId) == true) return; // Not in the original client: the map shows the player's own way
        var player = _client00.GetPlayerObject();
        if (!(_client00.Mode == 1 ? Shown3C.SetEnds(player, obj) : Build(Shown3C, player, obj, false)))
            EnbRslSoundSystem.LoadAudioResource("starmap_path_statement_1.wav"u8, 2);
    }

    /// <summary>Not in the original client: the player's own way has ended, and <see cref="SetTarget"/> showed none to a target that was on it.</summary>
    internal void ShowWayToTarget()
    {
        if (Target is { } target && Shown3C.List.Ids.Count == 0 && !Warp40.List.Contains(target.ObjectId, true)) Build(Shown3C, _client00.GetPlayerObject(), target, false);
    }

    /// <summary>Not in the original client: the player has chosen another kind of way, or has marked a nav to avoid.</summary>
    internal void ShowWayAnew()
    {
        if (Target is not { } target || _client00.Mode != 0 || _client00.OwnWarpRoute?.Has(target.ObjectId) == true) return;
        Warp40.Clear();
        Shown3C.Clear();
        Build(Shown3C, _client00.GetPlayerObject(), target, false);
    }

    // Not in the original client: by the player's choice; without one as it always was.
    private bool Build(EnbNavigationRoute way, EnbClientGameObject? from, EnbClientGameObject? to, bool isSent)
        => _client00.OwnWarpPlan?.Make(way, ScanRange44, from, to, isSent) == true || way.Build(ScanRange44, from, to);

    /// <summary>Not in the original client: what is under the mouse on the map, the target too, which <see cref="UnderMouse"/> never is; of the two the nearer one.</summary>
    internal EnbClientGameObject? FindOnMap()
    {
        if (!IsMouseInStarMap4C || Target is not { } target || _resolver.Current != target || _resolver.CurrentKind == 0) return UnderMouse;
        if (UnderMouse is not { } other || _resolver.CurrentKind > _resolver.BestKind) return target;
        return _resolver.CurrentKind == _resolver.BestKind && Distance(target) < Distance(other) ? target : other;

        float Distance(EnbClientGameObject obj) => EnbStarMapObjectPresentation.FindOrCreate(obj, false) is { } at ? Math.Abs(at.MapPositionX - _resolver.X) + Math.Abs(at.MapPositionY - _resolver.Y) : float.MaxValue;
    }

    /// <summary>RadarSystemSetSelectedObject 007BD860(object) (RET 4; raw): what is under the mouse.</summary>
    public void SetUnderMouse(EnbClientGameObject? obj)
    {
        if (obj == UnderMouse) return;
        if (UnderMouse is { } before) EnbRadarData.FindOrCreate(before, false)?.Choose(EnbRadarChoice.None);
        _mouse04.Take(obj);
        if (obj != null) EnbRadarData.FindOrCreate(obj, true)!.Choose(EnbRadarChoice.UnderMouse);
    }

    /// <summary>007BD920(index) (RET 4; raw), for the packet 0x9C (0073A7F0): the warp has passed a point, with a sound, and goes to that one now. No such one: the way is over.</summary>
    public void PassWarpPoint(uint index)
    {
        _client00.OwnWarpRoute?.Passed(index);
        _client00.OwnWarpPlan?.Passed(index);
        (_client00.OwnPilot as EnbNextAutopilot)?.Passed(index);
        EnbRslSoundSystem.LoadAudioResource("starmap_pass_buoy_1.wav"u8, 2);
        if (!Warp40.List.SetCurrent(index)) Warp40.Clear();
    }

    /// <summary>Not in the original client: that way in place of the one <see cref="PrepareWarp"/> has made.</summary>
    internal void TakeWay(IReadOnlyList<uint> way)
    {
        Warp40.Clear();
        foreach (uint id in way) Warp40.List.Ids.Append(id);
        _client00.OwnWarpPlan?.Drop(Warp40);
        Shown3C.Assign(Warp40);
    }

    /// <summary>IsWarpPathReady 007BD980 (raw), before the warp: its way to the target anew, which is the way shown too. False while the server has not named the target that was asked for. No targeting is
    /// asserted (00B765E4, line 0x1D0). That there is no way is not told.</summary>
    public bool PrepareWarp(bool byButton = false)
    {
        if (_client00.Targeting12A4 is not { } targeting) EnbRetailReport.ReportAssertionFailure(0x00B765E4, File, 0x1D0);
        else if (targeting.IsPending10) return false;
        // Not in the original client: the way the player put together, when it is he who presses the button. The map shows that one by itself.
        if (_client00.OwnWarpRoute?.GiveTo(Warp40, Target, byButton) == true)
        {
            _client00.OwnWarpPlan?.Drop(Warp40);
            Shown3C.Clear();
            return true;
        }

        Build(Warp40, _client00.GetPlayerObject(), Target, true);
        Shown3C.Assign(Warp40);
        return true;
    }
}
