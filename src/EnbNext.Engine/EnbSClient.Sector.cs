using System.Globalization;
using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The view that is shown, the mode, and the way out of a sector.
public unsafe partial class EnbSClient
{
    /// <summary>+0x1358, +0x1360, +0x1364: the views of the modes 2, 3 (a film) and 6 (a film of a script).</summary>
    public IEnbPresentedView? View1358, FilmView, ScriptedFilmView;

    /// <summary>+0x1278: what the view that is shown gives the input (the +0x2C of its window list).</summary>
    public object? InputList { get; private set; }

    /// <summary>+0x14F0: another view is shown, and the server has not heard of it yet.</summary>
    public bool IsViewNew { get; protected set; }

    /// <summary>The sclient's own windows and its mouse as this and the frame use them: itself (EnbSClient.Sequences.cs).</summary>
    public IEnbSClientInterface Windows;

    /// <summary>+0x1344: the colours of colors.ini.</summary>
    public Vector3[] Colours { get; private set; } = [];

    /// <summary>SClientActivatePresentation 00742530: another view, or none; whether there is one. The main view and that of a station have the sclient's windows, the others
    /// do not; and with either of the two the question about the lost connection is over.</summary>
    public bool ShowView(IEnbPresentedView? view)
    {
        ActiveView1350?.SetPresented(false);
        ActiveView1350 = view;
        Windows.ClearViewPanels();
        IEnbClientViewBase? list = null;
        if (view == null) Windows.PresentationCleared();
        else
        {
            list = view.GetClientViewBase();
            InputList = list?.Object2C;
            Windows.BindSceneObject(view.GetBoundSceneObject());
            view.SetPresented(true);
            if (ReferenceEquals(view, MainView1354) || ReferenceEquals(view, CockpitView135C))
            {
                Windows.ShowViewPanels(list);
                IsConnectionLost = false;
                Windows.AfterViewPanelsShown();
            }
            else Windows.HideViewPanels();
            Windows.Present1290(view.GetClientViewBase());
        }
        Windows.Present1280(list);
        IsViewNew = true;
        return view != null;
    }

    /// <summary>SClientSetMode 00745F30: the mode with its view; the main view hears of it in any case. The next three pictures are without sound.</summary>
    public void SetMode(int mode)
    {
        int before = Mode;
        Mode = mode;
        switch (mode)
        {
            case 0:
            case 1:
            case 5:
                ShowView(MainView1354);
                break;
            case 2:
                ShowView(View1358);
                break;
            case 3:
                ShowView(FilmView);
                break;
            case 4:
                ShowView(CockpitView135C);
                break;
            case 6:
                ShowView(ScriptedFilmView);
                break;
        }
        MainView1354?.HandleClientModeChanged(before, mode);
        Countdown = 3;
    }

    /// <summary>00745750, from the packet of a handoff (0x3A): what was in the sector goes: the camera hears of it (event 1), the objects, the effects, the influence
    /// objects, the avatars; the player's own data are as at the start, and not valid. What hangs on an object goes with it at once, where retail comes to it in its
    /// turn.</summary>
    public void LeaveSector()
    {
        EnbWW3D.MeshRenderer?.Invalidate();
        EnbObjectFaults.WakeAll();
        QueueCameraEvent(1);
        DeleteGameObjects();
        DeleteEffects();
        while (InfluenceObjects.List.First is { } node)
        {
            InfluenceObjects.Remove(node.Value);
            node.Value.Owner.Destroy();
        }
        if (LocalPlayer.Player != null) LocalPlayer.Rebuild(PlayerObjectId);
        Avatars.ReleaseAll();
    }

    /// <summary>SClientInitializeObjectRegistry 007451D0, a step of 00741180: "RGB" of the sections "Color00", "Color01", ... of colors.ini to the first that is missing; white
    /// for one that says nothing.</summary>
    public void LoadColours(IEnbFileFactory files)
    {
        List<Vector3> colours = [];
        if (EnbRenderStateListStore.ReadIni(files, "colors.ini") is { } ini)
        {
            for (int i = 0; ; i++)
            {
                string section = "Color" + i.ToString("D2", CultureInfo.InvariantCulture);
                if (!ini.TryGetSection(section, out _)) break;
                colours.Add(EnbRetailIni.GetVector3(ini, section, "RGB", Vector3.One));
            }
        }
        Colours = [.. colours];
    }
}
