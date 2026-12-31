using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The frame of the sclient.
public unsafe partial class EnbSClient
{
    /// <summary>What the frame ends the client with (+0x12D4), for whoever calls <see cref="RunFrame"/>: <see cref="EnbGameTask"/>.</summary>
    public enum FrameResult
    {
        GoOn = 0,
        /// <summary>1: the client ends.</summary>
        End = 1,
        /// <summary>2 (00743290)</summary>
        End2 = 2,
        /// <summary>3 (00743290)</summary>
        End3 = 3,
        /// <summary>4: the server has sent the client to another one (00737CB0).</summary>
        NextSector = 4,
    }

    /// <summary>+0x12D4</summary>
    public FrameResult Result { get; protected set; }

    /// <summary>Not in retail: the objects whose step or drawing throws.</summary>
    public EnbObjectFaults Faults => _faults ??= new EnbObjectFaults(this);
    private EnbObjectFaults? _faults;

    /// <summary>+0x12B8: what hears instead of the camera of the view, or null.</summary>
    public EnbRenderObjClass? Listener;

    /// <summary>SClientRunFrame 00742B60 (vt+0x14) in its order, without its picture (<see cref="UpdatePicture"/>). The time is that of its own clock (004A3B40), once a frame.
    /// The window has the player's attention or not (<paramref name="hasInput"/>).</summary>
    public FrameResult RunFrame(uint time, bool hasInput)
    {
        EnbTurnParts.To(EnbTurnParts.Part.Input);
        if (!CheckConnection()) return FrameResult.End;
        if (!IsLoading)
        {
            if (LocalPlayer.Player != null) LocalPlayer.Player->Property.Vt->NormalizeUpdatedState(&LocalPlayer.Player->Property);
            for (var node = GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node)) Faults.Run(node.NodeObject!, EnbObjectFaults.Data);
        }
        Result = FrameResult.GoOn;
        FrameTime = time;
        if (hasInput)
        {
            EnbWW3D.MeshRenderer?.Dx8.SetSyncTime(time);
            if (LoadingView is not { Byte68: true }) ProcessInput();
        }
        EnbTurnParts.To(EnbTurnParts.Part.Packets);
        EnbSClientPackets.ProcessPackets(this);
        EnbTurnParts.To(EnbTurnParts.Part.Simulation);
        ProcessTalk();
        if (!IsLoading)
        {
            ProcessObjects();
            EnbTurnParts.To(EnbTurnParts.Part.View);
            ActiveView1350?.UpdateView();
            UpdateStation();
            ProcessDialogs();
        }
        ProcessFilms();
        AnswerLostConnection();
        WriteNow();
        EnbTurnParts.To(EnbTurnParts.Part.Host);
        return Result;
    }

    // 00742B60..00742D22. False: it was lost while the client loads.
    private bool CheckConnection()
    {
        var connection = &Connection1124->Base.Base;
        if (connection->Vt->IsLost(connection))
        {
            if (IsLoading) return false;
            AskAboutLostConnection();
            IsConnectionLost = true;
            AddChatMessage(0x13, "Lost connection to server."u8, false);
            EnbConnection.Delete(connection);
            Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
            return true;
        }
        float sent, received;
        int c, d, e, f, waiting = 0;
        connection->Vt->GetStatistics(connection, &sent, &received, &c, &d, &e, &f, &waiting);
        ShowTrouble(waiting > 0xF);
        return true;
    }

    /// <summary>00742BA5..00742BFE: the voice "Lost_Connection" and the question of the view that is shown.</summary>
    protected virtual void AskAboutLostConnection()
    {
        EnbBridgeInterfaceMesh.PlaySound("Lost_Connection\0"u8);
        ShownQuestion?.Ask("OK"u8, false, "Lost connection to server."u8, 0x140, false, false);
    }

    /// <summary>0056BA80 / 0056BA40 of the chat window (+0x127C): its lamp, while more than 15 packets wait.</summary>
    protected virtual void ShowTrouble(bool on)
    {
        if (ChatPanel is EnbChatPanel panel && panel.IsTrouble25C != on) panel.SetTrouble(on);
    }

    /// <summary>00742F53..00742FB1: the bridge, while it is shown (0053BD40 with the camera of the main view); the radar (00512A00), while the main view is the one that is shown; with the star map while its window shows it (007C8DB0(1) of
    /// +0xA8 of the player's windows: <see cref="IEnbPlayerWindows"/>). (Then what +0x12BC waits for: nothing, for only 0 is ever written there.)</summary>
    protected virtual void UpdateStation()
    {
        if (Bridge128C is { Held14: not null } bridge) bridge.Step(MainView1354?.GetCamera());
        if (MainView1354 is { } view && ActiveView1350 == view) view.RefreshRadar((Player1284 as IEnbPlayerWindows)?.StarMapA8?.GetStarMap(true));
    }

    /// <summary>00742FCF..00743097: a film that is over. The scripted films are not ported (the installed client has none).</summary>
    protected virtual void ProcessFilms() { }

    /// <summary>SClientProcessAI 00744260: every object, the camera, the effects, what the main view shows of the player, the influence objects.
    /// An object that throws goes alone (<see cref="EnbObjectFaults"/>), not as in retail.</summary>
    public void ProcessObjects()
    {
        EnbTurnParts.To(EnbTurnParts.Part.Objects);
        for (var node = GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node)) Faults.Run(node.NodeObject!, EnbObjectFaults.Step);
        EnbTurnParts.To(EnbTurnParts.Part.Camera);
        if (!IsInAvatarPresentation) Camera?.Process();
        EnbTurnParts.To(EnbTurnParts.Part.Effects);
        ProcessEffects();
        EnbTurnParts.To(EnbTurnParts.Part.Simulation);
        if (MainView1354 is not { } view) return;
        view.SelectInterfaceView(Value10F4);
        view.ApplyInterfaceValue(1f);
        view.SetInterface1DCObject(null);
        view.Byte130 = true;
        if (view.GetWorldScene() is { } scene)
        {
            scene.SetFogEnable(false);
            Faults.Watch(scene);
        }

        if (view.GetCamera() is not { } camera) return;
        camera.ValidateTransform();
        var place = new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34);
        for (var link = InfluenceObjects.List.First; link != null;)
        {
            var next = link.Next;
            var owner = link.Value.Owner;
            if (!owner.Update(place))
            {
                InfluenceObjects.Remove(link.Value);
                owner.Destroy();
            }
            link = next;
        }
    }

    /// <summary>007442E6..007443DE: every effect; one that is over leaves the hash and is deleted.</summary>
    public void ProcessEffects()
    {
        for (var node = Effects.Head.Next; node is { Record: { } effect };)
        {
            var next = node.Next;
            if (!effect.RunFrame())
            {
                Effects.Take(node);
                EnbEffectBase.End(effect);
            }
            node = next;
        }
    }

    /// <summary>SClientUpdateScenePresentation 00744690 (vt+0x64): the picture of the frame. While the client is held back the loading map; while it loads nothing. For three
    /// pictures after a new mode nothing sounds, and the textures that wait are loaded. The server hears of a new view. Then what the player hears from where.</summary>
    public void UpdatePicture()
    {
        EnbTurnParts.To(EnbTurnParts.Part.World);
        if (IsStateCurrent() && LoadingView is { Byte68: true } map)
        {
            LeaveChatWindow();
            map.Render(true);
            UpdateSound(null);
            return;
        }
        if (IsViewNew)
        {
            SendViewNew();
            IsViewNew = false;
        }
        if (IsLoading && !IsConnectionLost) return;
        Windows.UpdateBoundObject();
        Faults.Watch(ActiveView1350 as EnbUiView);
        bool sounds = Countdown == 0;
        if (sounds) ActiveView1350?.Render(true);
        else
        {
            // 00BB9C40 and 00BBB5D0: nothing of these pictures is drawn, they only bring in what they need.
            var dx8 = EnbWW3D.MeshRenderer?.Dx8;
            var sorting = EnbWW3D.SortingRenderer;
            bool device = dx8 is { DevicePresent: true }, batches = sorting is { BatchDevicePresent: true };
            AudioCache.MuteForPresentation();
            if (dx8 != null) (dx8.DevicePresent, dx8.HoldsPicture) = (false, true);
            if (sorting != null) sorting.BatchDevicePresent = false;
            try { ActiveView1350?.Render(false); }
            finally
            {
                if (dx8 != null) (dx8.DevicePresent, dx8.HoldsPicture) = (device, false);
                if (sorting != null) sorting.BatchDevicePresent = batches;
                AudioCache.RestoreAfterPresentation();
            }
            Countdown--;
            EnbTextureLoader.FlushPendingLoadTasks();
            if (Countdown == 0) AudioCache.ResumeBankSounds();
        }
        if ((Listener ?? (IsInAvatarPresentation ? (CockpitView135C as EnbStationView)?.Camera6C : MainView1354?.GetCamera())) is not { } from) return;
        from.ValidateTransform();
        EnbTurnParts.To(EnbTurnParts.Part.Sound);
        UpdateSound(from);
    }

    /// <summary>005685C0 and 00568690 of the chat (+0x127C): what it has open beside it goes.</summary>
    protected virtual void LeaveChatWindow()
    {
        if (ChatPanel is not EnbChatPanel panel) return;
        panel.ClosePage();
        panel.CloseOptionsPage();
    }

    /// <summary>00744905..00744A0D (raw): the axes of a camera (Class_ID 8) as those of an ear: turned by the double 00AEEA70 (-pi/2) round x, then by 00AEEA60 (pi/2)
    /// round z.</summary>
    public static EnbMatrix3D ListenerOf(EnbRenderObjClass from)
    {
        var m = from.Transform;
        if (from.GetClassId() != 8) return m;
        (float s1, float c1) = ((float)Math.Sin(-1.5707963705062866), (float)Math.Cos(-1.5707963705062866));
        (float s2, float c2) = ((float)Math.Sin(1.5707963705062866), (float)Math.Cos(1.5707963705062866));
        static void Turn(ref float x, ref float y, ref float z, float s1, float c1, float s2, float c2)
        {
            float a = y * c1 + z * s1;
            z = z * c1 - y * s1;
            float b = x;
            x = a * s2 + c2 * b;
            y = a * c2 - b * s2;
        }
        Turn(ref m.M11, ref m.M12, ref m.M13, s1, c1, s2, c2);
        Turn(ref m.M21, ref m.M22, ref m.M23, s1, c1, s2, c2);
        Turn(ref m.M31, ref m.M32, ref m.M33, s1, c1, s2, c2);
        return m;
    }
}
