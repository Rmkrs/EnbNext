using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the screens tell an avatar to do (to): a line it speaks and acts, hidden or shown, beamed in or out, its shadow; its slots as a render object, all of which go
/// to its body; and its destructor.</summary>
public partial class EnbClientAvatarObject
{
    /// <summary>00B9CE74: avatar.cpp.</summary>
    private const uint AvatarFile = 0x00B9CE74;

    /// <summary>The four beams of 00788F90 by their kind less 1: the model, its animation, +0x378 (when the avatar comes or goes) and +0x37C (how long).</summary>
    private static readonly (string Model, string Animation, bool HidesFirst, float SwitchAt, float Length)[] s_beams =
    [
        ("av_tele01", "av_tele01a.Av_tele01a-1", false, 0.7f, 3.2f),
        ("av_tele03", "av_tele03a.Av_tele03a-1", true, 0.5f, 1f),
        ("av_tele02", "av_tele02a.Av_tele02a-1", false, 0.5f, 1f),
        ("av_tele04", "av_tele04a.Av_tele04a-1", true, 0f, 0.5f),
    ];

    /// <summary>00784A50(text, now, skip the blend) (RET 0xC; raw): the text parsed for its moods and gestures (/walk_on, /walk_off) and what they make of it done from the next step on.
    /// Nothing while it walks (+0x2F8, or a speed at +0x308). <paramref name="now"/>: the animation that plays is broken off. No parser: asserted (line 0xA73) and told.</summary>
    public void Say(byte[] text, bool now, bool skipBlend)
    {
        if (F2F8 != 0 || !X87Equal(F308, 0f)) return;
        if (Nlp is not { } nlp)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B9D42C, AvatarFile, 0xA73);
            EnbRetailReport.LogErrorMessage(0x00B9D364, 0x00BDA908, AvatarFile, 0xA74, 0x00B9D414, 0);
            return;
        }
        FE8.Clear();
        ref int mood = ref MemoryMarshal.Cast<byte, int>(AvatarData.Bytes.AsSpan(0x114 - 0xF8, 4))[0];
        nlp.ParseText(text, EnbNlpCrt.StrLen(text), ref mood, FE8);
        FE8.End();
        WalkCommands();
        F214 = now ? (byte)1 : (byte)0;
        if (now) F24C = -1;
        F220 = 0;
        F215 = skipBlend ? (byte)1 : (byte)0;
    }

    /// <summary>00784E00 (raw): the speech stops, the tutorial has no step, and it goes back to standing.</summary>
    public void StopTalking()
    {
        if (F2E8 is { } sound)
        {
            sound.SlotA0(1);
            sound.Release();
            F2E8 = null;
        }
        if (EnbTutorialManager.Current is { } tutorial) // 006AD080
        {
            tutorial.Step = null;
            tutorial.LineIndex = 0;
        }
        F208 = 0;
        F214 = 1;
        F2EC = null;
    }

    /// <summary>PlayUiNarrationCue 00784C90(step, again) (RET 8): the avatar says the lines of a tutorial step, and says them again each minute (<see cref="F2F0"/>) until it is told something
    /// else. Without <paramref name="again"/> only when the step was never said, and it is noted down. No parser: asserted (line 0xAA8) and told. (Without a tutorial manager retail reads
    /// through the null; here nothing is said.)</summary>
    public void Narrate(ReadOnlySpan<byte> step, bool again)
    {
        if (Nlp is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B9D42C, AvatarFile, 0xAA8);
            EnbRetailReport.LogErrorMessage(0x00B9D364, 0x00BDA908, AvatarFile, 0xAA9, 0x00B9D414, 0);
            return;
        }
        if (EnbTutorialManager.Current is not { } tutorial) return;
        if (!again)
        {
            if (tutorial.HasBeenPlayed(step)) return;
            tutorial.MarkPlayed(step);
        }
        StopTalking();
        tutorial.StartStep(step);
        F2F0 = 60f;
        int end = step.IndexOf((byte)0);
        F2EC = System.Text.Encoding.Latin1.GetString(end < 0 ? step : step[..end]);
    }

    /// <summary>00786370(hidden) (RET 4; raw): body and head.</summary>
    public void SetBodyHidden(bool hidden)
    {
        F2BC?.SetHidden(hidden);
        F2B8?.SetHidden(hidden);
    }

    /// <summary>007863E0 (raw).</summary>
    public bool IsBodyHidden() => F2BC is { } body && body.IsHidden();

    /// <summary>007896B0(kind) (RET 4; raw): beamed: 0 none, 1 out, 2 in, 3 out and 4 in the short way; the effect begins (00788F90) and shows. One that has no animation goes at once.</summary>
    public void Beam(int kind)
    {
        StartBeam(kind);
        if (F370 is EnbRenderObjClass effect && F374 is EnbHAnimClass animation)
        {
            EnbRenderObjectInstanceLocal.RefreshMaterialsRecursive(effect, false);
            effect.SetAnimation(animation, 0f, 2);
            effect.SetHidden(false);
            effect.SetAnimationHidden(false);
            return;
        }
        EndBeam();
    }

    /// <summary>00788EF0 (raw): the effect goes; the avatar stays hidden or shown as it is.</summary>
    public void EndBeam()
    {
        if (F370 is not null) DropSwapObject();
        F374?.ReleaseRef();
        F374 = null;
        F380 = 0;
        F37C = 0f;
        F378 = -100f;
    }

    /// <summary>00788F90(kind) (RET 4; raw): nothing without a body or for the kind that is on already. The one before goes; the model, whose animation and materials are its own, lies in the body's
    /// scene where the avatar stands (+0x330 while it walks by itself), hidden until <see cref="Beam"/>. (Not as in retail: a kind above 4, a model that is not there and a body
    /// in no scene give no effect; it reads through null there. The files' missing model tells itself.)</summary>
    private void StartBeam(int kind)
    {
        if (F2BC is not { } body || F380 == kind) return;
        if (F370 is not null) DropSwapObject();
        F374?.ReleaseRef();
        F374 = null;
        F378 = -100f;
        F37C = 0f;
        F380 = kind;
        if (kind == 0 || (uint)(kind - 1) >= (uint)s_beams.Length) return;
        var beam = s_beams[kind - 1];
        var assets = EnbW3DAssetManager.Instance!;
        var effect = assets.CreateRenderObj(beam.Model);
        F370 = effect;
        F374 = assets.GetHAnim(beam.Animation);
        if (beam.HidesFirst) SetBodyHidden(true);
        F378 = beam.SwitchAt;
        F37C = beam.Length;
        if (effect is null) return;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(effect, true);
        (body.PeekScene() as EnbSimpleSceneClass)?.AddRenderObject(effect);
        if (F36C == 0)
        {
            ValidateTransform();
            effect.SetTransform(Transform);
        }
        else effect.SetTransform(F330Matrix());
        effect.SetHidden(true);
        effect.SetAnimationHidden(true);
    }

    /// <summary>00785F20(on) (RET 4; raw): the shadow under it, avatar_shadow on skel_reference.</summary>
    public void SetShadow(bool on)
    {
        if (F2C4 is { } old)
        {
            F2BC?.RemoveSubObject(old);
            old.RemoveFromScene();
            old.ReleaseRef();
            F2C4 = null;
        }
        if (!on) return;
        F2C4 = EnbW3DAssetManager.Instance!.CreateRenderObj("avatar_shadow");
        if (F2C4 is not { } made) return;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(made, true);
        F2BC?.AddSubObjectToBone(made, "skel_reference");
    }

    // ---- the render object: one part, the body +0x2BC ----

    /// <summary>vt+0x60 0077C030: 1, in retail also without a body, which its vt+0x64 then reads through.</summary>
    public override int GetNumSubObjects() => F2BC is null ? 0 : 1;

    /// <summary>vt+0x64 0077D460(index) (RET 4): the body, counted.</summary>
    public override EnbRenderObjClass? GetSubObject(int index)
    {
        if (index != 0) return null;
        F2BC?.AddRef();
        return F2BC;
    }

    /// <summary>vt+0x24 0077D420(rinfo) (RET 4): the body where +0x330 says.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (F2BC is null) return;
        SetTransform(F330Matrix());
        F2BC.Render(ref rinfo);
    }

    /// <summary>vt+0x50 0077D1E0(matrix) (RET 4): nothing without a body; +0x330 takes it too, unless it walks by itself.</summary>
    public override void SetTransform(in EnbMatrix3D m)
    {
        if (F2BC is null) return;
        F2BC.SetTransform(m);
        base.SetTransform(m);
        if (F36C == 0) MemoryMarshal.Cast<EnbMatrix3D, float>(new ReadOnlySpan<EnbMatrix3D>(in m)).CopyTo(F330);
    }

    /// <summary>vt+0x54 0077D2B0(position) (RET 4): +0x330 stays as it is, so the next <see cref="Render"/> puts the body back there.</summary>
    public override void SetPosition(Vector3 p)
    {
        if (F2BC is null) return;
        F2BC.SetPosition(p);
        base.SetPosition(p);
    }

    /// <summary>vt+0x104 0077D3E0(camera) (RET 4).</summary>
    public override void PrepareLod(EnbCameraClass camera)
    {
        if (IsNotHiddenAtAll()) F2BC?.PrepareLod(camera);
    }

    /// <summary>vt+0x120 0077D2F0(level) (RET 4): body and head, each no finer than it has.</summary>
    public override void SetLodLevel(int level)
    {
        if (level < 0) return;
        F2BC?.SetLodLevel(Math.Min(level, F2BC.GetLodCount() - 1));
        F2B8?.SetLodLevel(Math.Min(level, F2B8.GetLodCount() - 1));
    }

    /// <summary>vt+0x124 0077D380.</summary>
    public override int GetLodLevel() => F2BC?.GetLodLevel() ?? 0;

    /// <summary>vt+0x128 0077D3B0.</summary>
    public override int GetLodCount() => F2BC?.GetLodCount() ?? 1;

    /// <summary>vt+4 0077C050 -> 0077C080 (but for the end after +0x2B4): the lines that wait, the parser (here its last user's end), the ways, the beam, the parts' prototypes (0077D4A0), the morphs, the animations, then each part off the body
    /// and let go (the weapons +0x2DC, +0x2D8, +0x2E0, the collision +0x2C0, the shadow, the head and its mask), the body with its head bone given back, the sound and the stream. (Retail frees the morph's tables by 00987180 before it lets the
    /// morph go; here its destructor does it.)</summary>
    protected override void Destruct()
    {
        F2A4.Tidy();
        Nlp = null;
        ClearWay(false);
        ClearWay(true);
        EndBeam();
        ReleaseParts();
        FBC?.ReleaseRef();
        FBC = null;
        for (int i = 0; i < 2; i++)
        {
            FC0[i]?.ReleaseRef();
            FC0[i] = null;
            FC8[i] = 0;
            FCC[i] = 0f;
            FD4[i] = 0f;
            FDC[i] = -1;
        }
        TakeOff(ref F2DC);
        TakeOff(ref F2D8);
        TakeOff(ref F2E0);
        TakeOff(ref F2C0);
        SetShadow(false);
        TakeOff(ref F2B8);
        TakeOff(ref F2E4);
        if (F2BC is { } body)
        {
            body.ReleaseBone(body.GetBoneIndex("K_Head"));
            body.RemoveFromScene();
            body.ReleaseRef();
            F2BC = null;
        }
        F2EC = null;
        F2E8?.Release();
        F2E8 = null;
        DestructWays();
        FE8.Clear();
        base.Destruct();
    }

    private void TakeOff(ref EnbRenderObjClass? part)
    {
        if (part is not { } held) return;
        F2BC?.RemoveSubObject(held);
        held.ReleaseRef();
        part = null;
    }
}
