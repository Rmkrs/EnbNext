using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What is on the screen while a sector is loaded (0x6C bytes, vtable 00AFCF7C; loadingview.cpp): the map map_load00 with the system one leaves and the one one enters, a line
/// between them, and three texts. It is no window: a view of its own, sclient +0x1368, drawn while the client waits (<see cref="EnbSClient.RenderStalledView"/>). Type: base +0x50, +0x6C.
/// (+0x50 and +0x54 are set to 0 and never used.)</summary>
public sealed unsafe class EnbLoadingView : EnbClientView, IEnbSClientLoadingView
{
    /// <summary>00B90838: loadingview.cpp.</summary>
    private const uint File = 0x00B90838;
    private const string Model = "map_load00";
    private static ReadOnlySpan<byte> LayoutFile => "fc_map_load00.ini\0"u8;
    private static ReadOnlySpan<byte> SourceText => "Source_Text_map_load00\0"u8;
    private static ReadOnlySpan<byte> DestinationText => "Dest_Text_map_load00\0"u8;
    private static ReadOnlySpan<byte> LoadingText => "Loading_Text_map_load00\0"u8;

    /// <summary>Miles' preference 42: how many pieces of sound are mixed ahead (8 of them last 64 ms). Twice as many while nothing else runs.</summary>
    private const uint MixedAhead = 0x2A;

    /// <summary>00BE65D0: when the points behind "Loading" changed last.</summary>
    private static uint s_changed;
    /// <summary>00B90830: how many there are; 5 in the image.</summary>
    private static int s_points = 5;

    public override bool IsWaiting => true;

    /// <summary>+0x58: the map.</summary>
    public EnbRenderObjClass? Map58;
    /// <summary>+0x5C: the mark on the system one goes to.</summary>
    public EnbRenderObjClass? Destination5C;
    /// <summary>+0x60: the mark on the system one comes from.</summary>
    public EnbRenderObjClass? Source60;
    /// <summary>+0x64: the line between them.</summary>
    public EnbGalaxyLineRenderObj? Line64;
    /// <summary>+0x68: it is up.</summary>
    public bool Byte68 { get; private set; }
    /// <summary>+0x69: up without any name.</summary>
    public bool WithoutNames69;

    /// <summary>00691570(client) (RET 4): none is asserted ("ctask" 00B762C8, line 0x34).</summary>
    public EnbLoadingView(IEnbInterfaceClient? client)
    {
        Client4C = client;
        if (client is null) EnbRetailReport.ReportAssertionFailure(0x00B762C8, File, 0x34);
    }

    /// <summary>vt+0 00691650 -> 00691680.</summary>
    public override void Destroy()
    {
        Let(ref Line64);
        Let(ref Source60);
        Let(ref Destination5C);
        Let(ref Map58);
        base.Destroy();
    }

    /// <summary>vt+4 00691770: the view's scenes, without fog.</summary>
    public void Initialize()
    {
        InitializeClientViewRenderResources();
        View1C!.Scene.SetFogEnable(false);
        Scene24!.SetFogEnable(false);
    }

    /// <summary>vt+0x10 006917A0. (Retail leaves the texts of a map that is still up in their table; here it is taken down first, before its scene goes.)</summary>
    public override void ReleaseClientViewRenderResources()
    {
        TakeDown();
        base.ReleaseClientViewRenderResources();
        Let(ref Map58);
        Let(ref Destination5C);
        Let(ref Source60);
        Let(ref Line64);
    }

    /// <summary>00691830(from sector, from system, to sector, to system) (RET 0x10; raw): the map with the names of the two places, each empty where there is none. All four empty: the map
    /// without its texts. The marks sit on the bones with the systems' names (a blank is a _ there), one mark where both are the same, and the line goes from one to the other when
    /// there are two. More sound is mixed ahead, and only music plays.</summary>
    public void Begin(ReadOnlySpan<byte> fromSector, ReadOnlySpan<byte> fromSystem, ReadOnlySpan<byte> toSector, ReadOnlySpan<byte> toSystem)
    {
        TakeDown();
        MixAhead(8);
        if (EnbWWAudio.Engine != null) EnbWWAudio.Engine->IsRenderGateSet = true;
        MixAhead(0x10);
        var sort = new EnbLocalInterfaceSort(GetScene() as EnbClientUiView, false);
        try { Make(fromSector, fromSystem, toSector, toSystem); }
        finally { sort.Close(); }
    }

    private void Make(ReadOnlySpan<byte> fromSector, ReadOnlySpan<byte> fromSystem, ReadOnlySpan<byte> toSector, ReadOnlySpan<byte> toSystem)
    {
        WithoutNames69 = fromSector.IsEmpty && fromSystem.IsEmpty && toSector.IsEmpty && toSystem.IsEmpty;
        Let(ref Map58);
        Let(ref Destination5C);
        Let(ref Source60);
        Let(ref Line64);
        var assets = EnbW3DAssetManager.Instance!;
        assets.AutoLoad = true;
        EnbMeshModelClass.PriGradientFix = false;
        Map58 = assets.CreateRenderObj(Model);
        if (Map58 is not { } map)
        {
            // Not as in retail, which goes on without the model and ends: there is no map to show.
            EnbRetailReport.ReportFailIfTriggered(0x00B90968, File, 0);
            return;
        }
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        EnbAttachedTexts.Instance!.Add(map);
        if (WithoutNames69)
        {
            Hide(map, "text00");
            Hide(map, "text01");
        }
        else Fill(map, assets, fromSector, fromSystem, toSector, toSystem);
        map.AddToScene(GetScene()!);
        Byte68 = true;
    }

    private static void Hide(EnbRenderObjClass map, string part)
    {
        if (map.GetSubObjectByName(part) is not { } found) return; // retail does not ask
        found.SetHidden(true);
        found.ReleaseRef();
    }

    private void Fill(EnbRenderObjClass map, EnbW3DAssetManager assets, ReadOnlySpan<byte> fromSector, ReadOnlySpan<byte> fromSystem, ReadOnlySpan<byte> toSector, ReadOnlySpan<byte> toSystem)
    {
        Destination5C = assets.CreateRenderObj("map_select");
        Source60 = assets.CreateRenderObj("map_from");
        int to = BoneOf(map, toSystem);
        if (to != 0 && Destination5C is not null) map.AddSubObjectToBone(Destination5C, to);
        int from = BoneOf(map, fromSystem);
        if (from != 0 && from != to && Source60 is not null) map.AddSubObjectToBone(Source60, from);

        var texts = EnbAttachedTexts.Instance!;
        Span<byte> text = stackalloc byte[0x400];
        var into = new Text(text);
        if (!fromSector.IsEmpty || !fromSystem.IsEmpty)
        {
            into.Add("Now leaving "u8);
            into.Add(fromSector);
        }
        texts.Get(SourceText, map).SetTextWidgetText(into.Whole, 0);
        into = new Text(text);
        if (!toSystem.IsEmpty)
        {
            into.Add("Entering "u8);
            into.Add(toSector);
            into.Add(" ("u8);
            into.Add(toSystem);
            into.Add(")"u8);
        }
        else if (!toSector.IsEmpty)
        {
            into.Add("Docking with "u8);
            into.Add(toSector);
        }
        texts.Get(DestinationText, map).SetTextWidgetText(into.Whole, 0);
        texts.Get(LoadingText, map).SetStaticSortLevel(1);

        if (from == to || from == 0 || to == 0) return;
        Line64 = new EnbGalaxyLineRenderObj();
        var ini = EnbRenderStateListStore.ReadIni(EnbGameFiles.Factory, "galaxy_map_c.ini") ?? EnbNext.Assets.EnbRetailIniDocument.Parse("");
        Line64.Initialize(ini, "SectorLoadLine", new Vector3(1f, 0f, 0f), Source60, Destination5C);
        Line64.AddToScene(GetScene()!);
    }

    /// <summary>The bone of a system's name (vt+0xB0), 0 for none. (Retail has room for 255 characters and does not ask.)</summary>
    private static int BoneOf(EnbRenderObjClass map, ReadOnlySpan<byte> system)
    {
        if (system.IsEmpty) return 0;
        Span<char> name = stackalloc char[Math.Min(system.Length, 0xFF)];
        for (int i = 0; i < name.Length; i++) name[i] = system[i] == (byte)' ' ? '_' : (char)system[i];
        return map.GetBoneIndex(name);
    }

    /// <summary>A text of 0x400 bytes with its 0; what does not fit is left out (00A26513).</summary>
    private ref struct Text(Span<byte> room)
    {
        private readonly Span<byte> _room = room;
        private int _length;

        public void Add(ReadOnlySpan<byte> part)
        {
            part = part[..Math.Min(part.Length, _room.Length - 1 - _length)];
            part.CopyTo(_room[_length..]);
            _length += part.Length;
        }

        public readonly ReadOnlySpan<byte> Whole
        {
            get
            {
                _room[_length] = 0;
                return _room[..(_length + 1)];
            }
        }
    }

    /// <summary>00692160: the map without a name.</summary>
    public void BeginWithoutNames() => Begin(default, default, default, default);

    /// <summary>00692330 (from 00692420, where it stands again): the map goes and the sound is as before.</summary>
    public void End() => EndMap();

    void IEnbSClientLoadingView.ResetLoadedMap() => EndMap();

    private void EndMap()
    {
        TakeDown();
        MixAhead(8);
    }

    private void TakeDown()
    {
        if (!Byte68) return;
        Line64?.RemoveFromScene();
        Map58!.RemoveFromScene();
        EnbAttachedTexts.Instance!.Remove(Map58);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        Let(ref Map58);
        Let(ref Destination5C);
        Let(ref Source60);
        Let(ref Line64);
        Byte68 = false;
    }

    /// <summary>vt+0xC 00692420(clear the screen) (RET 4; raw): the time of the frame (00918200) from the clock itself, for no frame of the client runs; each second another point behind
    /// "Loading", one to five; the picture; the debug text empty again. When the player's ship lies disabled the map goes.</summary>
    public override int Render(bool flag)
    {
        uint now = EnbTimerOrigin.GetMilliseconds();
        EnbW3DAssetManager.Instance!.Dx8!.SetSyncTime(now);
        if (now - s_changed > 1000)
        {
            var element = EnbAttachedTexts.Instance!.Get(LoadingText, Map58);
            if (++s_points > 5) s_points = 1;
            Span<byte> room = stackalloc byte[0x34];
            var text = new Text(room);
            text.Add("Loading"u8);
            for (int i = s_points; i > 0; i--) text.Add("."u8);
            element.SetTextWidgetText(text.Whole, 0);
            s_changed = now;
        }
        (Client4C?.GetSClient() as EnbSClient)?.Faults.Watch(this);
        int result = base.Render(flag);
        if (Client4C?.GetSClient() is not { } sclient) return result;
        sclient.ResetDebugText13C4();
        if (sclient.IsPlayerIncapacitated()) End();
        return result;
    }

    private static void MixAhead(int pieces)
    {
        if (EnbMiles.Device is not { } miles) return; // no sound was made
        miles.AIL_set_preference(MixedAhead, pieces);
        miles.AIL_serve();
    }

    private static void Let<T>(ref T? field) where T : EnbRenderObjClass
    {
        field?.ReleaseRef();
        field = null;
    }
}
