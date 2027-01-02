using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A view that takes the keys nobody else has: the film of a script (+0x1364, mv3dview.cpp).</summary>
public interface IEnbKeyView : IEnbPresentedView
{
    /// <summary>00802960(event)</summary>
    void TakeKey(in EnbInputEvent e);
}

/// <summary>Who can make a picture of the screen into a file (the host, for it needs the window): FUN_009182C0(name, gamma, format): the number behind the name goes up until there is no such file; 0 a TGA, 1 a BMP, 2 a JPEG.</summary>
public interface IEnbScreenshots
{
    /// <inheritdoc cref="IEnbScreenshots"/>
    void Take(string name, float gamma, int format);
}

// The mouse and the keys (sclient.cpp).
public unsafe partial class EnbSClient
{
    private const int LineKind = 0x17;      // a line of the client's own
    private const int EventsInAFrame = 21;

    private enum ClientKey { None = -1, Screenshot, AutoLevel, RestoreCamera, FirstPerson, SaveCamera, NextCamera, PreviousCamera }

    // 00B98084 and 00BE8198
    private static bool s_keysUnset = true;
    private static EnbHeapString s_module;

    /// <summary>For the tests, with <see cref="EnbControlKeysManager.Forget"/>.</summary>
    internal static void ForgetKeys() => s_keysUnset = true;

    /// <summary>Who makes the picture for the key "Screenshot"; the start of the client gives it, and without it there is only the line.</summary>
    public static IEnbScreenshots? Screenshots { get; set; }

    /// <summary>00742DC0..00742F1C: what the mouse and the keys did: through the gadgets of the view, one event in a frame, but up to 21 while a gadget takes a key or the left button (00BE5F34 and 0x1100), so that nobody types faster than the picture; without gadgets one. Each goes to
    /// the sclient's own keys, then to the view that is shown; what neither takes to a film of a script, else to the sclient. (0042EDB0, which brings the mouse back into the window, is left out: there is no mouse lock.)</summary>
    protected virtual void ProcessInput()
    {
        if (InputList is EnbGadgetListManager gadgets)
        {
            for (int i = 0; i < EventsInAFrame; i++)
            {
                var e = EnbGadget.RunInput(gadgets);
                LetGo();
                HandleEvent(ref e);
                if ((EnbGadget.EventFlags & 0x1100) == 0) return;
            }

            return;
        }

        if (EnbInputHandlers.PeekEvent(out var one)) EnbInputHandlers.GetEvent(out one);
        HandleEvent(ref one);
    }

    // Not in the original client: what was held down with each key when its press came here, and one more; 0: it is not held.
    private readonly ushort[] _heldKeys = new ushort[0x100];

    // Who walks or flies with a key and lets it go in a line he types in stops, as anywhere else.
    private void LetGo()
    {
        for (int i = 0; i < EnbGadget.LetGoElsewhere.Count; i++)
        {
            var e = EnbGadget.LetGoElsewhere[i];
            if (_heldKeys[e.Key] == 0) continue;
            e.Flags = (ushort)(_heldKeys[e.Key] - 1 | 0x1000);
            HandleEvent(ref e);
        }
    }

    /// <summary>00743380(event), and in 00742B60.</summary>
    public void HandleEvent(ref EnbInputEvent e)
    {
        if (e.Key is > 4 and < 0x100) _heldKeys[e.Key] = (ushort)((e.Flags & 0x1000) != 0 ? 0 : (e.Flags & 0x700) + 1);
        if (OwnWalk?.Take(in e) == true) return;
        if (Keys1270?.Dispatch(ref e) == true || (ActiveView1350 as EnbView)?.Dispatcher04.Dispatch(ref e) == true) return;
        if (ScriptedFilmView is { } film) (film as IEnbKeyView)?.TakeKey(in e);
        else HandleKey(ref e);
    }

    // The seven keys, the first time one comes.
    private static void NameKeys()
    {
        s_keysUnset = false;
        if (s_module.Length == 0) Name(ref s_module, "sclient"u8);
        SetKeyId("Screenshot"u8, ClientKey.Screenshot);
        SetKeyId("Toggle Auto Level"u8, ClientKey.AutoLevel);
        SetKeyId("Restore Camera"u8, ClientKey.RestoreCamera);
        SetKeyId("First Person"u8, ClientKey.FirstPerson);
        SetKeyId("Save Camera"u8, ClientKey.SaveCamera);
        SetKeyId("Next Camera"u8, ClientKey.NextCamera);
        SetKeyId("Prev Camera"u8, ClientKey.PreviousCamera);

        static void Name(ref EnbHeapString to, ReadOnlySpan<byte> text)
        {
            to.Construct();
            fixed (byte* start = text) to.Assign(start, (uint)text.Length);
        }

        static void SetKeyId(ReadOnlySpan<byte> name, ClientKey id)
        {
            EnbHeapString key = default;
            Name(ref key, name);
            EnbControlKeysManager.Instance.SetKeyId(in s_module, in key, (int)id);
            key.Destruct();
        }
    }

    /// <summary>HandleClientHotkey 007436A0(event) (RET 0x10): the keys nobody else has, when they are pressed: Escape brings the menu of the options, the others are the picture of the screen, the levelling, and the camera. True:
    /// it was one of them and did something.</summary>
    public bool HandleKey(ref EnbInputEvent e)
    {
        if ((e.Flags & 0x1000) != 0 || e.Key == 0) return false;
        if (e.Key == 0x1B)
        {
            if (OwnEscape?.Invoke() == true) return true;
            (ChatPanel as EnbChatPanel)?.SetNextOptionsPage(2);
            return true;
        }

        if (s_keysUnset) NameKeys();
        switch ((ClientKey)EnbControlKeysManager.Instance.FindKeyId(this, in s_module, ref e))
        {
            case ClientKey.Screenshot:
                AddChatMessage(LineKind, "Taking Screenshot..."u8, false);
                Screenshots?.Take("ScreenShot", 1.3f, 2);
                AddChatMessage(LineKind, "*SNAP* Done!"u8, false);
                return true;
            case ClientKey.AutoLevel:
                ((IEnbInterfaceClient)this).SendMove(0xD);
                return true;
            case ClientKey.RestoreCamera:
                RestoreCamera00744D80();
                return true;
            case ClientKey.FirstPerson:
                if (!IsInAvatarPresentation) ToggleFirstPerson();
                return true;
            case ClientKey.SaveCamera:
                return SaveCamera();
            case ClientKey.NextCamera:
                return ChangeCamera(true);
            case ClientKey.PreviousCamera:
                return ChangeCamera(false);
            default:
                return false;
        }
    }

    // 00743B6D
    private void ToggleFirstPerson()
    {
        var option = Options != null ? Options.FindBoolean("Bridge_Mode"u8) : null;
        bool on = ViewMode117C != 0;
        if (on)
        {
            CameraModes.Set(0);
            AddChatMessage(LineKind, "Camera set to 1st person mode."u8, false);
        }
        else
        {
            CameraModes.Restore();
            SayMode("Camera set to 3rd person mode %i,"u8);
        }

        if (option != null) option->Value = on ? (byte)1 : (byte)0;
        RestoreCamera00744D80();
    }

    // 00743D80: from the ship the bridge comes or goes, else the next mode or the one before.
    private bool ChangeCamera(bool next)
    {
        if (IsInAvatarPresentation) return false;
        if (ViewMode117C == 0)
        {
            ShowsBridge1178 = !ShowsBridge1178;
            AddChatMessage(LineKind, ShowsBridge1178 ? "Camera set to 1st person mode with bridge."u8 : "Camera set to 1st person mode without bridge."u8, false);
            RestoreCamera00744D80();
            return true;
        }

        if (next) CameraModes.Next();
        else CameraModes.Previous();
        RestoreCamera00744D80();
        SayMode("Camera set to 3rd person mode %i"u8);
        return true;
    }

    // 00743C76: the camera as it is becomes the mode, and goes into the player's file.
    private bool SaveCamera()
    {
        if (IsInAvatarPresentation)
        {
            AddChatMessage(LineKind, "Cannot save camera in starbase."u8, false);
            return false;
        }

        if (ViewMode117C == 0)
        {
            AddChatMessage(LineKind, "Cannot save camera in first person mode."u8, false);
            return false;
        }

        if (Camera is not EnbCameraManager camera || CameraModes.Count <= CameraModes.Current) return false;      // retail reads through the null
        ref var mode = ref CameraModes[CameraModes.Current];
        camera.Give(ref mode);
        if (!CameraModes.Save(EnbGameFiles.Factory, AvatarId))
        {
            SayMode("Failed to save Camera Slot %i!"u8);
            return true;
        }

        Span<byte> text = stackalloc byte[0x200];
        var line = new EnbCrtSnprintf(text, "Camera Slot %i Saved: H%.2f, T:%.2f, D:%.2f FOV:%.2f EO:%.2f"u8);
        line.Int(ViewMode117C);
        line.Float(mode.Heading);
        line.Float(mode.Tilt);
        line.Float(mode.Distance);
        line.Float(mode.FieldOfView);
        line.Float(mode.ElevationOffset);
        AddChatMessage(LineKind, text[..line.End()], false);
        return true;
    }

    private void SayMode(ReadOnlySpan<byte> format)
    {
        Span<byte> text = stackalloc byte[0x40];
        var line = new EnbCrtSnprintf(text, format);
        line.Int(ViewMode117C);
        AddChatMessage(LineKind, text[..line.End()], false);
    }

    /// <summary>00744D80, with the key "Restore Camera" and with a click on the own ship: the camera as the mode that is on has it.</summary>
    public void RestoreCamera00744D80()
    {
        CameraTurnedTime = FrameTime;
        CameraTurned12B4 = 0;
        TakeCameraMode();
        BindBridge();
    }

    /// <summary>InteractWithCurrentTargetOrOpenTell 00744E70(answer): a word with the target. The player types to a player's ship; to any other object the server hears of it (the action 2). In a station, and for an
    /// <paramref name="reply"/>, the line of the chat opens without a target.</summary>
    public void OpenTell00744E70(bool reply)
    {
        bool toTarget = false;
        if (!IsInAvatarPresentation && !reply)
        {
            if (GetMainViewTarget() is not { } target)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B98A00, SourceFile, 0x83E);
                return;
            }

            if (!target.IsActivePlayerType())
            {
                ((IEnbInterfaceClient)this).SendPlayerAction(2, target.ObjectId, 0);
                return;
            }

            toTarget = true;
        }

        (ChatPanel as EnbChatPanel)?.Window138?.OpenInput(toTarget);
    }
}
