using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The engine of a ship in its frame: the two loops and the glow (co.cpp).</summary>
public unsafe partial class EnbClientGameObject
{
    private static readonly string[] PlanetExhaustNames = ["plnt_eng_p1", "plnt_eng_p2", "ste01p1", "ste01p2"];

    /// <summary>006FDBD0 (raw), types 0, 1 and 0x19 that are not organic. A changed "EngineTrailType" makes the two loops anew: +0x120 the engine's, +0x124 that of the
    /// thrust, which 006F4610 starts and stops; a player's ship hears those of its engine (type + 1), any other one of six by its model, and on land the
    /// player's gets other exhausts. Then, with a valid "EngineThrustState", the engine is on (+0xFC) when that is 1, in the warp, while the emote of the ship
    /// wants it (007E7A70), and for the player's own ship while the camera wants it. When that changes, the loop
    /// starts or ends and the glow comes or goes; in the warp and while it charges, the warp's sounds are heard instead.
    /// While <see cref="GlowHiddenFrames"/> counts the glow stays hidden all the same.</summary>
    private void UpdateEngine()
    {
        if (!UpdateEngineState() || !Byte0FC) return;
        // 006FE044
        if (GlowHiddenFrames > 0)
        {
            GlowHiddenFrames--;
            EnbShipUtils.SetEngineGlow(RenderObject, false);
        }
        else if (GlowHiddenFrames == 0)
        {
            GlowHiddenFrames = -1;
            EnbShipUtils.SetEngineGlow(RenderObject, true);
        }
    }

    /// <summary>+0x100: for so many pictures the glow is hidden, then it is shown again; -1 for nothing of it. The camera of the dock writes 3.</summary>
    public int GlowHiddenFrames = -1;

    /// <summary>006FC970: a ship in the warp.</summary>
    public bool IsInWarp() => _objectType is 0 or 1 && StateF8 == 2;

    // False: it has no engine, or its data does not say so.
    private bool UpdateEngineState()
    {
        if (!IsInorganicShipType()) return false;
        var client = (IEnbGameObjectFrameClient)Client!;
        var trail = FindChanged<int>(EnbAuxDataNames.EngineTrailType);
        if (trail != null)
        {
            if (_objectType == 1 && client.Mode == 1) PutPlanetExhausts(RenderObject);
            bool player = _objectType == 1;
            int number = player ? unchecked(TrailFor(trail->Value) + 1) : unchecked((int)BaseId) % 6;
            MakeLoop(2, player ? "engine_loop_"u8 : "npc_engine_loop_"u8, number, "engine_loop_1"u8);
            MakeLoop(3, player ? "thrust_loop_"u8 : "npc_thrust_loop_"u8, number, "imploop1.wav"u8);
            _loopsAnew = false;
        }
        else if (_loopsAnew) RenewLoops();

        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.EngineThrustState);
        var thrust = EnbAuxDataTrees.FindValidValue<int>(AuxDataTree, &name);
        if (thrust == null) return false;
        bool byCamera = _objectId == client.Id112C && client.CameraRunsEngine;
        var emotes = EnbEmoteData.FindOrCreate(this, false);
        bool byEmote = emotes != null && emotes->RunsEngine();
        bool inWarp = IsInWarp();
        bool on = thrust->Value == 1 || inWarp || byEmote || byCamera;
        if (Byte0FC == on) return true;
        if (EffectSlots[2] is { } engine)
        {
            if (on && StateF8 != 1)
            {
                if (!inWarp) engine.Activate(1);
                if (EffectSlots[3] is { } loop)
                {
                    loop.SetEnding(1);
                    loop.Deactivate();
                }
            }
            else
            {
                engine.SetEnding(1);
                engine.Deactivate();
            }
        }
        EnbShipUtils.SetEngineGlow(RenderObject, on);
        Byte0FC = on;
        return true;
    }

    // Not in the original client: other parts, and the number was told before.
    private void RenewLoops()
    {
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.EngineTrailType);
        var told = EnbAuxDataTrees.FindValidValue<int>(AuxDataTree, &name);
        if (told == null) return;
        _loopsAnew = false;
        int number = unchecked(TrailFor(told->Value) + 1);
        MakeLoop(2, "engine_loop_"u8, number, "engine_loop_1"u8);
        MakeLoop(3, "thrust_loop_"u8, number, "imploop1.wav"u8);
    }

    private void MakeLoop(int slot, ReadOnlySpan<byte> head, int number, ReadOnlySpan<byte> other)
    {
        if (EffectSlots[slot] is { } old)
        {
            old.SetEnding(1);
            old.Deactivate();
            old.ReleaseRef();
            EffectSlots[slot] = null;
        }
        Span<byte> text = stackalloc byte[SoundNameLength];
        var sound = MakeSound(SoundName(text, head, number), 0, 1f, false) ?? MakeSound(other, 0, 1f, false);
        EffectSlots[slot] = sound;
        sound?.Attach(RenderObject, -1);
    }

    /// <summary>006FD7A0(render object) (raw): every bone "exhaust..." of it and of what is in it loses what it has and gets the four exhausts of a planet, hidden.</summary>
    private static void PutPlanetExhausts(EnbRenderObjClass? robj)
    {
        if (robj is null)
        {
            ReportFailIfTriggered?.Invoke(0x00B7200C, CoFile, 0x765);
            return;
        }
        int bones = robj.GetNumBones();
        for (int i = 0; i < bones; i++)
        {
            if (robj.GetBoneName(i) is not { } bone || EnbAttachEffectObject.StrNICmp(bone, "exhaust", 7) != 0) continue;
            robj.RemoveSubObjectsFromBone(i);
            foreach (string exhaust in PlanetExhaustNames)
            {
                if (EnbW3DAssetManager.Instance!.CreateRenderObj(exhaust) is not { } made) continue;
                robj.AddSubObjectToBone(made, i);
                made.SetHidden(true);
                made.ReleaseRef();
            }
        }
        int count = robj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var part = robj.GetSubObject(i);
            PutPlanetExhausts(part);
            part?.ReleaseRef();
        }
    }
}
