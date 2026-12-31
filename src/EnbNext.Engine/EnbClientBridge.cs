using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the bridge reads of the sclient that has it.</summary>
public interface IEnbBridgeClient
{
    /// <summary>+0x1338: the reflections for its avatar.</summary>
    EnbEnvironmentMap? EnvironmentMap1338 { get; }
    /// <summary>+0x10BC: the time of the frame.</summary>
    uint Time10BC { get; }
}

/// <summary>The bridge object on the sclient's +0x128C: 0xC4 bytes, made by 00741180 with 00408F58(sclient)
/// (00741433..00741463; its constructor 0053B040). +4 the sclient, +8 its interface mesh (<see
/// cref="EnbBridgeInterfaceMesh"/>), +0xC the bridge name (a string pointer), +0x10 its avatar object, +0x14 the held
/// object (reference counted), +0x18 / +0x1C the camera indices, +0x20 a byte, +0x24 the camera bone index, +0x28 a 3x4
/// transform (identity), +0x58..+0x74 0, +0x78 / +0x79 bytes, +0x7C (0x60000), +0x80 the station ambient player (0x44).
/// Vtable 00AEEA7C (over the observer base 00AEEA88): vt+0 0053B500 (the mesh notification), vt+4 0053B310 (the detach);
/// the bridge observes its mesh's +4 list.</summary>
public sealed partial class EnbClientBridge : IEnbBridgeMeshObserver, IEnbMainViewBoundTarget
{
    /// <summary>The bridge source file string 00B78DF0 the asserts pass.</summary>
    private const uint BridgeFile = 0x00B78DF0;

    /// <summary>The camera name pointers at 00B78CD4: cam_main 00B78DC8, cam_left 00B78DBC, cam_right 00B78DB0, cam_front
    /// 00B78DA4, then three null pointers (00B78CE4..00B78CEC).</summary>
    private static readonly string?[] CameraNames = ["cam_main", "cam_left", "cam_right", "cam_front", null, null, null];

    /// <summary>0053B040(sclient) (thunk 00408F58), the 0xC4 object 00741180 allocates: the base vtable 00AEEA88; +4 =
    /// the sclient; +8..+0x24 0; +0x28 the 3x4 identity (+0x28 / +0x3C / +0x50 1.0f); +0x58..+0x74 0; +0x78 / +0x79 0;
    /// +0x7C = 0x60000; 00436A60 on +0x80; the vtable 00AEEA7C; a 0x74 mesh 005B8120(0, 0) into +8; this pushed onto the
    /// mesh's +4 observers (full: an own array or none with a growth step above 0 grows through vt+8 Resize(step + size,
    /// 0), else or when that fails nothing pushed); then the chair transform 00BE5AA8 rewritten (<see
    /// cref="ComputeChairTransform"/>).</summary>
    public EnbClientBridge(IEnbBridgeClient owner, IEnbMainViewOptions options, IEnbFileFactory files)
    {
        Owner4 = owner;
        Options = options;
        Mesh8 = null;
        Name0C = null;
        Avatar10 = null;
        Held14 = null;
        CameraIndex18 = 0;
        CameraIndex1C = 0;
        Byte20 = 0;
        CameraBone24 = 0;
        Transform28 = EnbMatrix3D.Identity;
        Byte78 = 0;
        Byte79 = 0;
        Field7C = 0x60000;
        Ambient80 = new EnbStationAmbientPlayer(files);
        var mesh = new EnbBridgeInterfaceMesh(null, 0);
        Mesh8 = mesh;
        mesh.Observers04.Add(this);
        ComputeChairTransform();
    }

    /// <summary>+4: the sclient that made it.</summary>
    public IEnbBridgeClient Owner4;
    /// <summary>+8: the interface mesh (005B8120 in the constructor; 0 after the destructor).</summary>
    public EnbBridgeInterfaceMesh? Mesh8;
    /// <summary>+0x28: a 3x4 transform (the identity from the constructor).</summary>
    public EnbMatrix3D Transform28;
    /// <summary>+0x70 / +0x74: how far the head is turned up and to the side (the centre gadget 0050ABC0).</summary>
    public float Tilt70, Heading74;
    /// <summary>+0x78: one of the two was set.</summary>
    public byte Byte78;

    /// <summary>0053CA00(angle) (thunk 00406749, RET 4): within -0.25..0.25, a NaN is -0.25; only while the camera is the first and stays it (+0x18
    /// and +0x1C 0).</summary>
    public void SetHeading(float angle)
    {
        if (CameraIndex18 != CameraIndex1C || CameraIndex18 != 0) return;
        Byte78 = 1;
        Heading74 = !(angle >= -0.25f) ? -0.25f : angle > 0.25f ? 0.25f : angle;
    }

    /// <summary>0053C980(angle) (thunk 004088B4, RET 4): the same for +0x70, within -0.2..0.4.</summary>
    public void SetTilt(float angle)
    {
        if (CameraIndex18 != CameraIndex1C || CameraIndex18 != 0) return;
        Byte78 = 1;
        Tilt70 = !(angle >= -0.2f) ? -0.2f : angle > 0.4f ? 0.4f : angle;
    }
    /// <summary>+0x79</summary>
    public byte Byte79;
    /// <summary>+0x7C: 0x60000 from the constructor.</summary>
    public int Field7C;
    /// <summary>+0x80: the station ambient audio player (00436A60 / 00436AF0).</summary>
    public EnbStationAmbientPlayer Ambient80;

    /// <summary>0053B380 (fastcall), the destructor (00741BB0 runs it on +0x128C, then frees it): the vtable 00AEEA7C;
    /// 0053BBC0(this, &amp;local 0) and the local released when set; this deleted from the mesh's +4 observers (the
    /// mesh read without a check); a mesh: 005B8640 and freed; +8 = 0; +0x10 released, 0; 00436AF0 on +0x80; +0x14
    /// released when set, 0; +0x10 again likewise.</summary>
    public void Destroy()
    {
        EnbSimpleSceneClass? local = null;
        SwitchHeld(local);
        Mesh8!.Observers04.DeleteValue(this);
        var mesh = Mesh8;
        if (mesh is not null) mesh.Destroy();
        Mesh8 = null;
        Avatar10?.ReleaseRef();
        Avatar10 = null;
        Ambient80.Destroy();
        if (Held14 is not null)
        {
            Held14.ReleaseRef();
            Held14 = null;
        }
        if (Avatar10 is not null)
        {
            Avatar10.ReleaseRef();
            Avatar10 = null;
        }
    }

    /// <summary>vt+0 = 0053B500(subject, event): the subject not the mesh's +4 (none without a mesh) -&gt; nothing. Event +4
    /// == 1: +0x20 = 1; == 3: +0x20 = 0, +0x1C = +0x18; any other: the mesh's +0x70 &amp;= ~1 and return. Then the camera
    /// bone: no model -&gt; ReportFailIfTriggered("!bridge" 00B78DE4, 00B78DF0, 0x1CE); Camera_Bridge off or +0x20 set -&gt;
    /// vt+0xB0("cam_main"), else vt+0xB0(00B78CD4[+0x18]); +0x24 = it.</summary>
    public void Notify(EnbDynamicVectorClass<IEnbBridgeMeshObserver?>? subject, int eventType, int eventValue)
    {
        var mesh = Mesh8;
        var observers = mesh?.Observers04;
        if (subject != observers) return;
        if (eventType == 1)
        {
            Byte20 = 1;
        }
        else
        {
            if (eventType != 3)
            {
                mesh!.Field70 &= ~1;
                return;
            }
            Byte20 = 0;
            CameraIndex1C = CameraIndex18;
        }
        var model = mesh!.Model1C;
        if (model is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B78DE4, BridgeFile, 0x1CE);
            return;
        }
        if (!Options.GetBoolean("Camera_Bridge") || Byte20 != 0)
            CameraBone24 = model.GetBoneIndex("cam_main");
        else
            CameraBone24 = model.GetBoneIndex(CameraNames[CameraIndex18]!);
    }

    /// <summary>vt+4 = 0053B310(subject) (thiscall RET 4): this deleted from the subject's list (its vt+0x10 ID, then
    /// the slots after it moved down).</summary>
    public void Detach(EnbDynamicVectorClass<IEnbBridgeMeshObserver?> subject) => subject.DeleteValue(this);

    /// <summary>The tail of 0053B040 (0053B15C..0053B275; x87 at 24-bit precision): s1 / c1 = FSIN / FCOS of the double
    /// 00AEEA70 (-pi/2 in float precision), s2 / c2 of 00AEEA60 (+pi/2); +0x0C / +0x1C / +0x2C (00BE5AB4 / 00BE5AC4 /
    /// 00BE5AD4) = 0; +0x04 = 0 + 0, +0x08 = 0 - 0, +0x14 = c1 + 0 (c1 kept as a float), +0x18 = 0 - s1, s1 rounded by +
    /// 0, +0x28 = c1f - 0; then +0x00 = +0x04 * s2 + c2, +0x04 = +0x04 * c2 - s2, +0x10 = +0x14 * s2 + 0.0f (00AE7244),
    /// +0x14 = +0x14 * c2 - 0, +0x20 = s1 * s2 + 0.0f, +0x24 = s1 * c2 - 0. Each operation rounds to a float (24-bit
    /// precision); the transcendental results are the x87's.</summary>
    public static void ComputeChairTransform()
    {
        double a1 = BitConverter.UInt64BitsToDouble(0xBFF921FB60000000), a2 = BitConverter.UInt64BitsToDouble(0x3FF921FB60000000);
        double s1 = Math.Sin(a1), c1 = Math.Cos(a1);
        ref var m = ref ChairTransform;
        m.M14 = 0f;
        m.M24 = 0f;
        m.M34 = 0f;
        float zero = 0f;
        m.M12 = zero + zero;
        m.M13 = zero - zero;
        float c1f = (float)c1;
        m.M22 = (float)(c1 + zero);
        m.M23 = (float)(zero - s1);
        float s1r = (float)(s1 + zero);
        m.M33 = c1f - zero;
        double c2 = Math.Cos(a2), s2 = Math.Sin(a2);
        float k0 = 0.0f;
        m.M11 = (float)((float)(m.M12 * s2) + c2);
        m.M12 = (float)((float)(m.M12 * c2) - s2);
        m.M21 = (float)(m.M22 * s2) + k0;
        m.M22 = (float)(m.M22 * c2) - zero;
        m.M31 = (float)(s1r * s2) + k0;
        m.M32 = (float)(s1r * c2) - zero;
    }
    /// <summary>+0xC: the bridge name (t_i_bridge 00B78E44 / j_i_bridge 00B78E24 / p_i_bridge 00B78E34).</summary>
    public string? Name0C;
    /// <summary>+0x10: the bridge's avatar object (a reference held).</summary>
    public EnbClientAvatarObject? Avatar10;
    /// <summary>+0x14: the held scene (a reference held; 0053BBC0 switches it and adds the bridge model to it through
    /// vt+0x34).</summary>
    public EnbSimpleSceneClass? Held14;

    // As the main view draws it (0050D520).
    object? IEnbMainViewBoundTarget.Model14 => Held14;
    EnbMatrix3D IEnbMainViewBoundTarget.Transform28 => Transform28;
    /// <summary>+0x18: the camera index into 00B78CD4.</summary>
    public int CameraIndex18;
    /// <summary>+0x1C: 0053BBC0 copies +0x18 into it.</summary>
    public int CameraIndex1C;
    /// <summary>+0x20: with it set, the "Camera Bridge" pick takes cam_main.</summary>
    public byte Byte20;
    /// <summary>+0x24: the camera bone index the model's vt+0xB0 gives.</summary>
    public int CameraBone24;
    /// <summary>g_OptionsManager (DAT_00BE8B38), as OptionsManagerGetBoolean 00414FB0 reads it.</summary>
    public IEnbMainViewOptions Options;

    // 0053B7A0's stack AvatarData copy (0x10C at ESP+0x18): one frame slot per nesting depth, reused as the stack
    // memory is; bytes the copy constructor leaves unwritten keep what the previous pass left.
    private static EnbClientAvatarData?[] _copyFrames = new EnbClientAvatarData?[1];
    private static int _copyDepth;

    /// <summary>0053B7A0(avatarData) (thiscall RET 4), in the asm order. The held object +0x14 is kept (+1) for the call;
    /// with one, 0053BBC0(this, null). The race (+0x10): 0 Terran, 1 Jenquai, 2 Progen; any other
    /// ReportAssertionFailure("false" 00B6F5E0, 00B78DF0, 0xDD) and Terran; +0xC the name. 005B8850(+8, name, 1). The
    /// mesh without a model (+0x1C): ReportAssertionFailure(00B6F5E0, 00B78DF0, 0xFA), +0x10 released and 0. Else the
    /// AvatarData copied (AvatarData_CopyCtor 004BED80, on the stack) with its +0x20 = (+0x18 != 0) + 8, the 900-byte
    /// 0077B870(copy, 0, 0, 0), stored by 0053CF50 (a plain store) and its count + 1, the old +0x10 released, +0x10 = it,
    /// the stored reference released; 0077E610; 00780810(+0x10, vt+0x18 (the sclient) +0x1338); 0077E3D0(1); +0x215 = 1;
    /// vt+0x1C4; the copy's name reset (SharedStringReset 0042A820). Then the held object back through 0053BBC0. The
    /// camera: no model -> ReportFailIfTriggered("!bridge" 00B78DE4, 00B78DF0, 0x1CE); else
    /// OptionsManagerGetBoolean("Camera_Bridge" 00B78DD4) off, or +0x20 set -> model vt+0xB0("cam_main" 00B78DC8), else
    /// vt+0xB0(00B78CD4[+0x18]); +0x24 = it. Last the kept reference released.</summary>
    public void SetAvatar(EnbClientAvatarData data)
    {
        var held = Held14;
        held?.AddRef();
        if (Held14 is not null)
            // The stack pointer local_124 = 0 is passed; 0053BBC0 only reads it, so its release after finds 0.
            SwitchHeld(null);

        switch (data.ReadInt32(0x10))
        {
            case 0:
                Name0C = "t_i_bridge";
                break;
            case 1:
                Name0C = "j_i_bridge";
                break;
            case 2:
                Name0C = "p_i_bridge";
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, BridgeFile, 0xDD);
                Name0C = "t_i_bridge";
                break;
        }

        Mesh8!.Load(Name0C, 1);
        if (Mesh8!.Model1C is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, BridgeFile, 0xFA);
            Avatar10?.ReleaseRef();
            Avatar10 = null;
        }
        else
        {
            int depth = _copyDepth++;
            if (depth == _copyFrames.Length) Array.Resize(ref _copyFrames, depth + 1);
            var copy = _copyFrames[depth] ??= new EnbClientAvatarData();
            try
            {
                EnbClientAvatarData.CopyInto(data, copy);
                copy.Bytes[0x20] = (byte)((copy.ReadInt32(0x18) != 0 ? 1 : 0) + 8);
                var made = new EnbClientAvatarObject(copy, 0, 0, null);
                // 0053CF50: the local = the new object, no reference; then the local's object + 1.
                EnbClientAvatarObject? local = made;
                local.AddRef();
                Avatar10?.ReleaseRef();
                Avatar10 = local;
                local.ReleaseRef();
                local = null;
                var avatar = Avatar10;
                avatar.Initialize();
                avatar.ApplyShipColours(Owner4.EnvironmentMap1338);
                avatar.SetF204(1);
                avatar.F215 = 1;
                avatar.AnimateFrame();
            }
            finally
            {
                copy.Release();
                _copyDepth--;
            }
        }

        if (held is not null) SwitchHeld(held);

        var model = Mesh8!.Model1C;
        if (model is null)
            EnbRetailReport.ReportFailIfTriggered(0x00B78DE4, BridgeFile, 0x1CE);
        else if (!Options.GetBoolean("Camera_Bridge") || Byte20 != 0)
            CameraBone24 = model.GetBoneIndex("cam_main");
        else
            CameraBone24 = model.GetBoneIndex(CameraNames[CameraIndex18]!);

        held?.ReleaseRef();
    }

    /// <summary>00BE5AA8: the 3x4 matrix 0053BBC0 gives the bridge model (vt+0x50). Its static initialiser 0053AFA0 makes
    /// it the identity; the bridge constructor 0053B040 (thunk 00408F58) rewrites it from FSIN / FCOS of 00AEEA70 /
    /// 00AEEA60 (<see cref="ComputeChairTransform"/>).</summary>
    public static EnbMatrix3D ChairTransform = EnbMatrix3D.Identity;

    /// <summary>0053BBC0(this, &amp;obj) (thiscall RET 4), in the asm order. Nothing when +0x14 is already obj. The mesh's model
    /// (+8 +0x1C) read first. An old +0x14: the avatar's vt+0x38 (RemoveFromScene), with a model 005B92B0 (the mesh's +0x1C
    /// vt+0x38, read again), then 0053CFB0(GetGlobalSignalMap 00BE5EE8, 0, this, 0053CCD0 through 00402937): the SignalMap
    /// disconnect 004F98D0. obj + 1; the old +0x14 released; +0x14 = obj. obj and a model: 005B9290(obj) (the model's vt+0x34
    /// AddToScene), the model's vt+0x50 (00BE5AA8), with an avatar its vt+0x80(avatar, "main_chair" 00B78E54), then 0053D030
    /// (the SignalMap connect 004063BB of a new 0xC functor, vtable 00AEEAA8). Then 005B9930(+8, -1), +0x1C = +0x18, +0x20 = 0;
    /// no +0x14 -> 00437070 on +0x80 (the station ambient audio player's stop with its fade-out), else with an avatar and a
    /// sclient 00436BA0(+0x80, the avatar's +0x108, the sclient's +0x10BC).</summary>
    public void SwitchHeld(EnbSimpleSceneClass? obj)
    {
        if (Held14 == obj) return;
        var model = Mesh8!.Model1C;
        if (Held14 is not null)
        {
            Avatar10?.RemoveFromScene();
            if (model is not null) Mesh8!.RemoveModelFromScene();
            EnbSignalMap.Interface.Disconnect(0, this, s_onGadgetFlash);
        }

        obj?.AddRef();
        Held14?.ReleaseRef();
        Held14 = obj;
        if (obj is not null && model is not null)
        {
            Mesh8!.AddModelToScene(obj);
            model.SetTransform(ChairTransform);
            if (Avatar10 is not null) model.AddSubObjectToBone(Avatar10, "main_chair");
            EnbSignalMap.Interface.Connect(0, this, s_onGadgetFlash);
        }

        Mesh8!.DeleteItems(-1);
        CameraIndex1C = CameraIndex18;
        Byte20 = 0;
        if (Held14 is null)
            Ambient80.StopWithFadeOut();
        else if (Avatar10 is not null && Owner4 is not null)
            Ambient80.Start(Avatar10.AvatarData.ReadInt32(0x108 - 0xF8), (int)Owner4.Time10BC);
    }

    /// <summary>The method 00402937 -&gt; 0053CCD0 as the signal map calls it.</summary>
    private static readonly EnbSignalHandler<EnbFlashingGadgetEvent> s_onGadgetFlash =
        static (object target, ref EnbFlashingGadgetEvent e, nuint key, object? sender) => ((EnbClientBridge)target).OnGadgetFlash(ref e);

    /// <summary>0053CCD0(event, sender) (RET 8): nothing without a held object (+0x14). A null event would be
    /// reported ("!event" 00B7895C, line 0x209; no sender passes one, and it cannot be null here); no gadget in it -&gt;
    /// ReportFailIfTriggered("!gadget" 00B76BEC, 00B78DF0, 0x20D). A gadget that flashes (+0x20) and is shown (+0x2C bit
    /// 2) -&gt; 0053CD60(0x50000, 1.0f, 0, -1).</summary>
    private void OnGadgetFlash(ref EnbFlashingGadgetEvent e)
    {
        if (Held14 is null) return;
        if (e.Gadget is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, BridgeFile, 0x20D);
            return;
        }
        if (gadget.Flash20.Present && (gadget.Flags2C >> 2 & 1) != 0) PlayGesture(0x50000, 1f, 0, -1);
    }

    /// <summary>0053CD60(gesture, frame, flags, number) (thunk 0041728D, RET 0x10): nothing without an avatar (+0x10),
    /// for the gesture that runs (+0x7C) or one whose high word is above its (signed): a lower one is more urgent. The
    /// tag: 0x10000 lose_control, 0x20000 stop_hard, 0x20001 start_warp, 0x40000 left_turn_small, 0x40001
    /// right_turn_small; 0x30000 get_hit and 0x50000 use_controls with "%s%d" (00B71D28) of the number, outside 1..4 a
    /// random one (009D0000(00BDBB84, 1, 4)); then the avatar's 007899F0. 0x60000: 00789C10(-1.0f, 0) only. Any other
    /// passes a null tag, which faults in the avatar as in retail. Last +0x7C = the gesture.</summary>
    public void PlayGesture(int gesture, float frame, int flags, int number)
    {
        if (Avatar10 is not { } avatar) return;
        if (gesture == Field7C || (gesture & unchecked((int)0xFFFF0000)) > (Field7C & unchecked((int)0xFFFF0000))) return;
        scoped ReadOnlySpan<byte> tag = default;
        switch (gesture)
        {
            case 0x10000: tag = "lose_control\0"u8; break;
            case 0x20000: tag = "stop_hard\0"u8; break;
            case 0x20001: tag = "start_warp\0"u8; break;
            case 0x40000: tag = "left_turn_small\0"u8; break;
            case 0x40001: tag = "right_turn_small\0"u8; break;
            case 0x30000: tag = "get_hit"u8; break;
            case 0x50000: tag = "use_controls"u8; break;
            case 0x60000:
                avatar.SetAnimationFrame(-1f, 0);
                Field7C = gesture;
                return;
        }
        Span<byte> numbered = stackalloc byte[0x40];
        if (gesture is 0x30000 or 0x50000)
        {
            if (number is < 1 or > 4) number = EnbGameRandom.Bdbb84.Pick(1, 4);
            tag.CopyTo(numbered);
            numbered[tag.Length] = (byte)('0' + number);
            numbered[tag.Length + 1] = 0;
            tag = numbered[..(tag.Length + 2)];
        }
        avatar.PlayAnimation(tag, frame, flags);
        Field7C = gesture;
    }
}
