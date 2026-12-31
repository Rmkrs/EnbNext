using EnbNext.RetailRender;

namespace EnbNext.Engine;

public static partial class EnbShipUtils
{
    /// <summary>00BE8D40: blood.ini, read at the first use.</summary>
    public static EnbIniClass BloodIni;

    private const int BloodText = 0x100;

    /// <summary>ApplyShipDamageVisualEffects 008117D0 (cdecl). Level 0 changes nothing. Else the old looping effect is taken out, and every "d4m"
    /// and "mobdam" object off every bone. Above 1 the section of blood.ini is "Blood" and the BloodType of the section named by the base asset,
    /// or Blood1 for an organic one and Blood0 for any other; it gives the sound, the looping sound, the colour, the scale (times the radius of
    /// the object) and an object per level. Each level up to the given one puts two of its objects on bones picked with the object's id as the
    /// seed, so the same object always bleeds at the same places; a bone picked twice keeps the last. In space nothing falls: the particles lose
    /// their acceleration. Returns the id of the looping effect, 0 for none, or the given one when nothing was done.</summary>
    public static int ApplyDamageVisualEffects(EnbRenderObjClass? robj, int level, int baseId, uint objectId, bool organic, bool onLand,
        IEnbGameObjectFrameClient? client, int effectId)
    {
        if (BloodIni.IsNull) BloodIni = new EnbIniClass();
        var ini = BloodIni;
        if (!ini.IsLoaded) ini.LoadFile(EnbEffectFactory.FileFactory ?? EnbGameFiles.Factory, "blood.ini");
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00BA7530, 0x316);
            return effectId;
        }
        if (level == 0) return effectId;
        int bones = robj.GetNumBones();
        if (bones == 0) return effectId;
        if (client is not null && effectId != 0)
        {
            client.FindLiveEffectById(unchecked((uint)effectId))?.MarkTreeForRemoval();
            effectId = 0;
        }
        for (int bone = 0; bone < bones; bone++) RemoveDamageObjects(robj, bone);
        if (level == 1) return effectId;
        int tiers = level is 2 or 3 or 4 ? level - 1 : 0;
        if (tiers == 0) EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B6E944, 0x00BA7530, 0x343);

        Span<byte> buffer = stackalloc byte[BloodText], text = stackalloc byte[BloodText], key = stackalloc byte[BloodText];
        ReadOnlySpan<byte> section = EnbClientGameObject.SoundName(buffer, default, baseId);
        if (ini.FindSection(section) is not null)
            section = EnbClientGameObject.SoundName(buffer, "Blood"u8, ini.GetInt(section, "BloodType"u8, 0));
        if (ini.FindSection(section) is null) section = organic ? "Blood1"u8 : "Blood0"u8;
        if (ini.FindSection(section) is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00BA783C, 0x00BA7530, 0x35B);
            return effectId;
        }

        float radius = robj.GetBoundingSphere().Radius;
        if (!(radius >= 1e-4f)) radius = 1e-4f;
        ReadOnlySpan<float> hsv = [ini.GetFloat(section, "Hue"u8, 0f), ini.GetFloat(section, "Sat"u8, 0f), ini.GetFloat(section, "Val"u8, 0f)];
        float scale = ini.GetFloat(section, "Scale"u8, 1f);
        var sound = Text(ini, section, "Sound"u8, "NONE\0"u8, text);
        if (!sound.SequenceEqual("NONE"u8))
        {
            robj.ValidateTransform();
            EnbRslSoundSystem.Create(sound, robj.Transform, 2, 1f);
        }
        sound = Text(ini, section, "LoopingSound"u8, "NONE\0"u8, text);
        if (!sound.SequenceEqual("NONE"u8)) effectId = StartLoopingSound(sound, client, objectId);

        var random = new EnbRandomClass(objectId);
        Span<char> asset = stackalloc char[BloodText];
        for (int tier = 0; tier < tiers; tier++)
            for (int copy = 0; copy < 2; copy++)
            {
                int bone = random.Pick(0, bones - 1);
                RemoveDamageObjects(robj, bone);
                var name = Text(ini, section, EnbClientGameObject.SoundName(key, "Level"u8, tier), "mobdamred1\0"u8, text);
                int length = System.Text.Encoding.Latin1.GetChars(name, asset);
                // Retail hands a missing one to the bone all the same; no class takes it.
                if (((EnbGameAssetManager)Assets()).CreateRenderObj(asset[..length], scale * radius, hsv) is not { } made) continue;
                if (!onLand) StopFalling(made);
                robj.AddSubObjectToBone(made, bone);
                made.ReleaseRef();
            }
        return effectId;
    }

    // IniGetString 009CAEA0
    private static ReadOnlySpan<byte> Text(EnbIniClass ini, ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, ReadOnlySpan<byte> fallback, Span<byte> buffer)
        => buffer[..ini.GetString(section, key, fallback, buffer)];

    /// <summary>00812210(name, client, object id) (cdecl): a sound effect without an end that goes with the object, under an id the client makes
    /// itself; its sound is heard at any distance. 0 without a client. That the client is no sclient (0x399) cannot be here.</summary>
    private static int StartLoopingSound(ReadOnlySpan<byte> name, IEnbGameObjectFrameClient? client, uint objectId)
    {
        if (client is null) return 0;
        uint id = client.TakeOwnEffectId();
        var effect = new EnbSoundEffect(client, id, client.Time10BC, uint.MaxValue, 0);
        effect.SetSourceObjectId(objectId);
        effect.Flags |= 0x100;
        effect.ReleaseSound();
        effect.Sfx.Assign(name);
        effect.Flags &= ~0x18u;
        client.AddEffect(effect);
        return unchecked((int)id);
    }

    /// <summary>00812080(object) (cdecl), inline in 008117D0 for the first: a particle emitter's buffer, if it has one, gets no
    /// acceleration; any other object asks its sub-objects.</summary>
    private static void StopFalling(EnbRenderObjClass? robj)
    {
        if (robj is null) return;
        if (robj.GetClassId() == 0xF)
        {
            if (((EnbParticleEmitterClass)robj).Buffer is not { } buffer) return;
            buffer.Accel = default;
            buffer.HasAccel = false;
            return;
        }
        int count = robj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var sub = robj.GetSubObject(i);
            StopFalling(sub);
            sub?.ReleaseRef();
        }
    }
}
