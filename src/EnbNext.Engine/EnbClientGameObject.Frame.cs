using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the frame of a game object calls of the client beside <see cref="IEnbGameObjectClient"/>. Retail's client +0x7C is always the
/// sclient</summary>
public interface IEnbGameObjectFrameClient : IEnbGameObjectClient
{
    /// <summary>+0x113C less 1, stored and given: the id of an effect the client makes itself.</summary>
    uint TakeOwnEffectId();
    /// <summary>AddChatMessage 0074D990(kind, text, without its head) of the sclient (vt+0x18).</summary>
    void AddChatMessage(int kind, ReadOnlySpan<byte> text, bool plain);
    /// <summary>CameraControllerQueueEvent 0079B2B0 of the camera +0x12A8.</summary>
    void QueueCameraEvent(int cameraEvent);
    /// <summary>vt+0x48(effect, scene): the effect goes into the main view's scene: +0x1354 vt+0x64 of its vt+0x7C.</summary>
    void AddEffect(EnbEffectBase effect);
    /// <summary>+0x136C of the sclient (vt+0x18): 0 in space, 1 and 5 on land.</summary>
    int Mode { get; }
    /// <summary>0079B690 of the camera +0x12A8: the answer of its controller (vt+0x14): the engine of the player's ship is to be seen and heard.</summary>
    bool CameraRunsEngine { get; }
    /// <summary>0079B670 of the camera +0x12A8: it is behind the player's ship.</summary>
    bool CameraFollows { get; }
    /// <summary>+0x133C of the sclient: the kinds of damage a ship can show.</summary>
    EnbProjectedDecalManager? DecalManager { get; }
}

/// <summary>The frame of a game object (co.cpp).</summary>
public unsafe partial class EnbClientGameObject
{
    private const uint CoFile = 0x00B93B80;
    private const float WarpLoopVolume = 2.5f;

    /// <summary>+0x128 (006FC950; 006F2820: 0): the ship's warp shows nothing.</summary>
    public bool HidesWarp;
    /// <summary>+0x148: the state of what can be mined that is shown, -1 before the first.</summary>
    public int ShownFillState { get; private set; } = -1;
    /// <summary>+0x14C: the id of the warp's effect, 0 for none.</summary>
    public uint WarpEffectId { get; private set; }
    /// <summary>+0x174: seconds left, counted down by the frame; +0x178 the place that goes with them (00700820).</summary>
    public float TimeLeft174 { get; private set; }
    /// <summary>+0x178</summary>
    public Vector3 Place178 { get; private set; }
    /// <summary>+0x184 (006F2820: 1): the ship's wings are as in normal flight; false while they are folded for the warp.</summary>
    public bool IsUnfolded { get; private set; } = true;

    /// <summary>00700820(place): two seconds from now on.</summary>
    public void StartTime174(Vector3 place)
    {
        TimeLeft174 = 2f;
        Place178 = place;
    }

    /// <summary>007009A0(unfolded, always): the ship's animation 2 (out) or 1 (in), when it is not so already.</summary>
    public void SetUnfolded(bool unfolded, bool always)
    {
        if (!always && unfolded == IsUnfolded) return;
        EnbShipUtils.PlayAnimation(RenderObject, unfolded ? 2 : 1, 0f);
        IsUnfolded = unfolded;
    }

    /// <summary>vt+0x20: UpdateSpaceObjectRuntime 006F3C60, once a frame for each object of the client (00744260). In its order: the emote data of the
    /// object (0079DC90), where one of the player's ship that is next tells the camera, which has to be behind it; the Lego controller; the transform, with
    /// the ship's bank moved on; a light's numbers; for a type 0x29 the end; the render object to its place, the decals of the damage and the engine;
    /// what else shows the damage; the warp of a ship; what can be mined; the time +0x174. The player's place, which retail hands to a
    /// debug device here (009DE740, DeviceIoControl), is left out: no such device is there.</summary>
    public virtual void Process()
    {
        var emotes = EnbEmoteData.FindOrCreate(this, false);
        if (emotes != null)
        {
            var client = (IEnbGameObjectFrameClient)Client!;
            if (_objectId == client.Id112C && emotes->IsNext() && client.CameraFollows)
            {
                client.QueueCameraEvent(20);
                emotes->Allow();
            }

            emotes->Update(this);
        }

        AttachmentController?.Update();
        var m = GetTransform28(true);
        if (_objectType == 8) UpdateLight();
        else if (_objectType == 0x29) return;
        if (RenderObject is not null)
        {
            if (!m.IsBasisOrthonormal()) m.RepairBasis();
            RenderObject.SetTransform(m);
            UpdateDecals();
            UpdateEngine();
            UpdateDamage();
            // A render object gone in vt+0x50 would be reported (0x6F3).
            if (RenderObject is null) ReportFailIfTriggered?.Invoke(0x00B76D58, CoFile, 0x6F3);
        }
        if (_objectType is 0 or 1) UpdateWarp();
        if (_objectType == 0x26) UpdateFill();
        if (!(TimeLeft174 > 0f)) return;
        var dx8 = EnbW3DAssetManager.Instance?.Dx8;
        uint elapsed = (dx8?.TextureClock ?? 0) - (dx8?.PreviousTextureClock ?? 0);
        float left = TimeLeft174 - EnbX87.MulU32(elapsed, 0.001f);
        TimeLeft174 = left >= 0f ? left : 0f;
    }

    // The property of the name when the last update changed it (+0x70 above 1).
    private EnbAuxDataValue<T>* FindChanged<T>(byte* text) where T : unmanaged
    {
        EnbAuxDataName name = default;
        name.Construct(text);
        var value = EnbAuxDataTrees.FindValue<T>(AuxDataTree, &name);
        return value != null && value->Property.State > 1 ? value : null;
    }

    /// <summary>006FC9A0, type 8 (raw): each number of the tree that the last update changed goes into the light, read without a look-up and without a
    /// test for the tree or the light. The distances go in when the kind of attenuation or its factors changed: kind 0 a million for
    /// both, 1 and 3 the first two factors, 2 the first for both, any other nothing.</summary>
    private void UpdateLight()
    {
        var tree = (EnbLightAuxData*)AuxDataTree;
        var light = (EnbLightClass)RenderObject!;
        if (tree->Intensity.Property.State > 1) light.Intensity = tree->Intensity.Value;
        if (tree->DiffuseRGB.Property.State > 1) light.Diffuse = Colour(tree->DiffuseRGB.Value);
        if (tree->SpecularRGB.Property.State > 1) light.Specular = Colour(tree->SpecularRGB.Value);
        if (tree->AmbientRGB.Property.State > 1) light.Ambient = Colour(tree->AmbientRGB.Value);
        if (tree->Attenuation.Property.State <= 1 && tree->AttenuationFactors.Property.State <= 1) return;
        var factors = tree->AttenuationFactors.Value;
        switch ((int)tree->Attenuation.Value)
        {
            case 0:
                light.AttenuationStart = light.AttenuationEnd = 1000000f;
                break;
            case 1:
            case 3:
                light.AttenuationStart = factors.X;
                light.AttenuationEnd = factors.Y;
                break;
            case 2:
                light.AttenuationStart = light.AttenuationEnd = factors.X;
                break;
        }

        static Vector3 Colour(EnbAuxColour c) => new(c.X, c.Y, c.Z);
    }

    /// <summary>006FF1D0, type 0x26 (raw): an RSL object shows the state of how full it is, when "PercentFull" (00B9400C) changed: 3 below 1e-4, 2
    /// below 0.3, 1 below 0.75, else 0. A value that is no number counts as below.</summary>
    private void UpdateFill()
    {
        if (RenderObject is not { } obj || obj.GetClassId() != 0x10001 || AuxDataTree == null) return;
        var full = FindChanged<float>(EnbAuxDataNames.PercentFull);
        if (full == null) return;
        float v = full->Value;
        int state = !(v >= 1e-4f) ? 3 : !(v >= 0.3f) ? 2 : !(v >= 0.75f) ? 1 : 0;
        if (ShownFillState == state) return;
        ShownFillState = state;
        ((EnbRslRenderObjClass)obj).ShowState(state);
    }

    /// <summary>UpdateSpaceObjectWarpAndEngineState 006FBEF0, types 0 and 1 (raw). A changed "PrivateWarpState" is kept (+0xF8) and told to the player. A
    /// changed "GlobalWarpState" is kept too and shown, unless +0x128 is set: 1 charging, 2 in the warp, 3, 7, 8, 9 and 11 out of it. The
    /// number in the sounds' names is the ship's WarpPowerLevel, 1 to 6. The player's own ship plays them at the ear and moves the camera. Retail
    /// looks "CurrentStats" up by name; in a ship's tree it is always this part.</summary>
    private void UpdateWarp()
    {
        var client = (IEnbGameObjectFrameClient)Client!;
        bool own = _objectType == 1 && _objectId == client.Id112C;
        var told = FindChanged<int>(EnbAuxDataNames.PrivateWarpState);
        if (told != null)
        {
            StateF8 = told->Value;
            switch (StateF8)
            {
                case 5:
                    client.AddChatMessage(0x11, "Engine unavailable. Please wait."u8, false);
                    EnbRslSoundSystem.LoadAudioResource("On_Fail"u8, 2);
                    break;
                case 6:
                    if (_objectType != 1) break;
                    EnbRslSoundSystem.LoadAudioResource("On_Fail"u8, 2);
                    client.AddChatMessage(0x11, "Warp failed - local gravity interference."u8, false);
                    break;
                case 7:
                    client.AddChatMessage(0x11, "Warp target lost."u8, false);
                    break;
                case 8:
                    client.AddChatMessage(0, "Warp target reached."u8, false);
                    break;
                case 9:
                    client.AddChatMessage(0x11, "Warp followers disrupted."u8, false);
                    break;
                case 11:
                    client.AddChatMessage(0x11, "Warp interrupted - out of energy."u8, false);
                    break;
            }
        }
        var shown = FindChanged<int>(EnbAuxDataNames.GlobalWarpState);
        if (shown == null || HidesWarp) return;
        StateF8 = shown->Value;
        var stats = &((EnbShipAuxData*)AuxDataTree)->CurrentStats;
        int level = stats->Object.Property.State != 0 ? Math.Clamp(stats->WarpPowerLevel.Value, 1, 6) : 1;
        switch (StateF8)
        {
            case 1:
                StartWarp(client, own, level);
                break;
            case 2:
                EnterWarp(client, own, level);
                break;
            case 3 or 7 or 8 or 9 or 11:
                Span<byte> name = stackalloc byte[SoundNameLength];
                if (own)
                {
                    client.QueueCameraEvent(4);
                    EnbRslSoundSystem.LoadAudioResource(SoundName(name, "warp_exit_"u8, level), 2);
                }
                else MakeSound(SoundName(name, "warp_exit_"u8, level), 2, 1f);
                if (_objectType == 1 && !IsUnfolded) SetUnfolded(true, true);
                EndWarp();
                break;
        }
    }

    // 006FC165
    private void StartWarp(IEnbGameObjectFrameClient client, bool own, int level)
    {
        Span<byte> name = stackalloc byte[SoundNameLength], loop = stackalloc byte[SoundNameLength];
        EnbAuxDataName trail = default;
        trail.Construct(EnbAuxDataNames.EngineTrailType);
        var type = EnbAuxDataTrees.FindValidValue<int>(AuxDataTree, &trail);
        ReadOnlySpan<byte> loopName = SoundName(loop, "engine_loop_"u8, type != null ? unchecked(TrailFor(type->Value) + 0x16) : 0x16);
        ReadOnlySpan<byte> start = SoundName(name, "warp_start_"u8, level);
        if (own) EnbRslSoundSystem.LoadAudioResource(start, 2);
        else MakeSound(start, 2, 1f);
        for (int i = 0; i < 2; i++)
        {
            if (EffectSlots[i] is not { } old) continue;
            old.SetEnding(1);
            old.Deactivate();
            old.ReleaseRef();
        }
        EffectSlots[0] = MakeSound(loopName, 0, own ? WarpLoopVolume : 1f);
        EffectSlots[1] = MakeSound("Warp_Secondary"u8, 0, 1f);
        EffectSlots[0]?.Attach(RenderObject, -1);
        EffectSlots[1]?.Attach(RenderObject, -1);
        if (own) client.QueueCameraEvent(2);
        if (_objectType == 1 && IsUnfolded) SetUnfolded(false, true);
        WarpEffectId = client.TakeOwnEffectId();
        MakeWarpEffect(client, 0x1BB, 0x62A);
    }

    // 006FC430
    private void EnterWarp(IEnbGameObjectFrameClient client, bool own, int level)
    {
        Span<byte> name = stackalloc byte[SoundNameLength];
        ReadOnlySpan<byte> enter = SoundName(name, "warp_enter_"u8, level);
        if (own)
        {
            client.QueueCameraEvent(3);
            EnbRslSoundSystem.LoadAudioResource(enter, 2);
        }
        else MakeSound(enter, 2, 1f);
        EffectSlots[0]?.Activate(1);
        EffectSlots[1]?.Activate(1);
        if (WarpEffectId == 0) return;
        client.FindLiveEffectById(WarpEffectId)?.MarkTreeForRemoval();
        WarpEffectId = client.TakeOwnEffectId();
        MakeWarpEffect(client, 0x2C6, 0x654);
    }

    // CreateEffectFromDefinition 006E9490 for this object. An effect of a class without a source is reported and goes into the scene all the same.
    private void MakeWarpEffect(IEnbGameObjectFrameClient client, int definition, int line)
    {
        ReadOnlySpan<float> offset = stackalloc float[3];
        var effect = EnbEffectFactory.CreateEffectFromDefinition(definition, WarpEffectId, uint.MaxValue, client.Time10BC, client, 1f, offset, 1f, -1, false);
        if (effect is null) return;
        if (effect.Slot10() is { } onSource) onSource.SetSourceObjectId(_objectId);
        else ReportAssertionFailure?.Invoke(0x00B6E944, CoFile, line);
        client.AddEffect(effect);
    }

    /// <summary>006FC880 (raw): the two warp sounds end, the warp's effect is taken out, and a player's ship unfolds. The sounds stay in their slots.</summary>
    public void EndWarp()
    {
        for (int i = 0; i < 2; i++)
        {
            if (EffectSlots[i] is not { } sound) continue;
            sound.SetEnding(1);
            sound.Deactivate();
        }
        if (WarpEffectId != 0)
        {
            Client!.FindLiveEffectById(WarpEffectId)?.MarkTreeForRemoval();
            WarpEffectId = 0;
        }
        if (_objectType == 1 && !IsUnfolded) SetUnfolded(true, true);
    }

    // 0043EFE0(name, vt+0x28(1), mode, volume): the transform is asked for each sound, and with it the bank moves on once more. The sound object
    // answers for both of its interfaces: EnbLibrarySound is the one class.
    private IEnbGameObjectEffectSlot? MakeSound(ReadOnlySpan<byte> name, int mode, float volume, bool bank = true)
        => (IEnbGameObjectEffectSlot?)EnbRslSoundSystem.Create(name, GetTransform28(bank), mode, volume);

    // _snprintf(buffer, 0x80, "..%d", number)
    private const int SoundNameLength = 0x80;

    internal static ReadOnlySpan<byte> SoundName(Span<byte> buffer, ReadOnlySpan<byte> head, int number)
    {
        head.CopyTo(buffer);
        number.TryFormat(buffer[head.Length..], out int written, default, System.Globalization.CultureInfo.InvariantCulture);
        return buffer[..(head.Length + written)];
    }
}

public static partial class EnbShipUtils
{
    /// <summary>00810540(object, number, part) (cdecl): an HLOD plays its animation "NAME.NAME-number" once (play mode 2), from the given part of
    /// its length on; then each sub-object the same. A null object is reported (0x20B); an animation that is not there changes nothing.</summary>
    public static void PlayAnimation(EnbRenderObjClass? robj, int number, float part)
    {
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00BA7530, 0x20B);
            return;
        }
        if (robj.GetClassId() == 0x19 && robj.GetName() is { } name)
        {
            Span<char> text = stackalloc char[0x200];
            if (text.TryWrite(System.Globalization.CultureInfo.InvariantCulture, $"{name}.{name}-{number}", out int length)
                && EnbW3DAssetManager.Instance!.GetHAnim(text[..length]) is { } animation)
            {
                robj.SetAnimation(animation, EnbX87.MulI32(animation.GetNumFrames() - 1, part), 2);
                animation.ReleaseRef();
            }
        }
        int count = robj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var sub = robj.GetSubObject(i);
            PlayAnimation(sub, number, part);
            sub?.ReleaseRef();
        }
    }
}
