using EnbNext.RetailRender;

namespace EnbNext.Engine;

public unsafe partial interface IEnbStationView
{
}

// The camera of a station, its people at their places, and its animations (0069DB50..0069F850).
public unsafe partial class EnbStationView
{
    /// <summary>How many animations the view has at +0xF8.</summary>
    public const int Animations = 6;

    /// <summary>+0x84: where the camera is, or where its way began; +0xB4: where it goes.</summary>
    public EnbMatrix3D Rest84 { get; internal set; } = EnbMatrix3D.Identity;
    public EnbMatrix3D GoalB4 { get; internal set; } = EnbMatrix3D.Identity;

    /// <summary>+0xE4: how many seconds the way takes, 0 for none; +0xE8: how many are over; +0x1C4: the pictures it waits before it begins.</summary>
    public float SecondsE4 { get; internal set; }
    public float OverE8 { get; internal set; }
    public int Waits1C4 { get; internal set; }

    /// <summary>An animation of a part of the room (0x14 bytes).</summary>
    private struct Movement
    {
        /// <summary>+0, +4, counted.</summary>
        public EnbHAnimClass? Animation;
        public EnbRenderObjClass? Model;

        /// <summary>+8: how the model is to play it when it begins (2, or 1 when it goes on for ever); 0 once it runs.</summary>
        public int Mode;

        /// <summary>+0xC: the frame.</summary>
        public float Frame;

        /// <summary>+0x10: from the end to the start.</summary>
        public bool Backwards;
    }

    private readonly Movement[] _movementsF8 = new Movement[Animations];

    /// <summary>The frame of an animation.</summary>
    public float GetFrame(int which) => _movementsF8[which].Frame;

    // ---- the models ----

    public void SetModel(int which, EnbRenderObjClass? model)
    {
        model?.AddRef();
        _modelsEC[which]?.ReleaseRef();
        _modelsEC[which] = model;
    }

    public void ClearModel(int which)
    {
        _modelsEC[which]?.ReleaseRef();
        _modelsEC[which] = null;
    }

    // ---- the people ----

    /// <inheritdoc/>
    public void PlaceAtBone(EnbClientAvatarObject? person, string bone, bool relative)
    {
        if (_modelsEC[1] is not { } room || person is null) return;
        PlaceAt(person, room.GetBoneTransform(bone), relative);
    }

    /// <inheritdoc/>
    public void PlaceAt(EnbClientAvatarObject? person, in EnbMatrix3D place, bool relative)
    {
        if (person is null) return;
        var m = place;
        if (relative)
        {
            person.ValidateTransform();
            m = person.Transform;
            (m.M14, m.M24, m.M34) = (place.M14 + Offset1E0.X, place.M24 + Offset1E0.Y, place.M34 + Offset1E0.Z);
        }

        person.SetTransform(m);
        // +0x330: where he is, as his own steps have it.
        float[] at = person.F330;
        (at[0], at[1], at[2], at[3]) = (m.M11, m.M12, m.M13, m.M14);
        (at[4], at[5], at[6], at[7]) = (m.M21, m.M22, m.M23, m.M24);
        (at[8], at[9], at[10], at[11]) = (m.M31, m.M32, m.M33, m.M34);
    }

    // ---- the camera ----

    // The double 00AEEA70, its sine and its cosine; retail keeps some of them as floats.
    private const double Quarter = -1.5707963705062866;
    private static readonly double s_sin = Math.Sin(Quarter), s_cos = Math.Cos(Quarter);

    // The axes of a bone as those of a camera: turned by Quarter about the second axis, then about the last one. Each place in the raw has its sines and cosines rounded or not: the first turn with s1, the second with c2 and s2.
    private static EnbMatrix3D AsCamera(EnbMatrix3D m, double s1, double c2, double s2)
    {
        Turn(ref m.M11, ref m.M12, ref m.M13, s1, c2, s2);
        Turn(ref m.M21, ref m.M22, ref m.M23, s1, c2, s2);
        Turn(ref m.M31, ref m.M32, ref m.M33, s1, c2, s2);
        return m;

        static void Turn(ref float x, ref float y, ref float z, double s1, double c2, double s2)
        {
            float a = EnbX87.MulToFloat(x, s_cos) - EnbX87.MulToFloat(z, s1);
            z = EnbX87.MulToFloat(z, s_cos) + EnbX87.MulToFloat(x, s1);
            x = EnbX87.MulToFloat(y, s2) + EnbX87.MulToFloat(a, c2);
            y = EnbX87.MulToFloat(y, c2) - EnbX87.MulToFloat(a, s2);
        }
    }

    /// <inheritdoc/>
    public void PutCameraAtBone(string bone)
    {
        if (_modelsEC[1] is not { } room) return;
        Rest84 = AsCamera(room.GetBoneTransform(bone), (float)s_sin, (float)s_cos, s_sin);
        Camera6C!.SetTransform(Rest84);
    }

    /// <inheritdoc/>
    public void PutCamera(in EnbMatrix3D place)
    {
        if (_modelsEC[1] is null) return;
        Rest84 = AsCamera(place, s_sin, (float)s_cos, s_sin);
        Camera6C!.SetTransform(Rest84);
        OverE8 = 0f;
    }

    /// <inheritdoc/>
    public void MoveCameraToBone(string bone, int seconds, bool keeps, float lift)
    {
        if (_modelsEC[1] is not { } room) return;
        var at = room.GetBoneTransform(bone);
        var goal = AsCamera(at, (float)s_sin, (float)s_cos, (float)s_sin);
        if (keeps)
        {
            goal = Rest84;
            (goal.M14, goal.M24, goal.M34) = (at.M14, at.M24, at.M34);
        }

        if (lift != 0f) goal.M34 = lift + goal.M34;
        GoalB4 = goal;
        OverE8 = 0f;
        Waits1C4 = 3;
        SecondsE4 = seconds;
    }

    /// <inheritdoc/>
    public void MoveCamera(in EnbMatrix3D to, int seconds, bool anew)
    {
        if (_modelsEC[1] is null) return;
        GoalB4 = AsCamera(to, s_sin, (float)s_cos, s_sin);
        SecondsE4 = seconds;
        if (!anew) return;
        OverE8 = 0f;
        Waits1C4 = 3;
    }

    /// <summary>Not in retail: the camera is where it goes to. (While it goes with somebody it has a way of a second still before it, to a place of long ago, which it would begin when nobody puts it any more.)</summary>
    internal void HoldCamera()
    {
        GoalB4 = Rest84;
        Camera6C!.SetTransform(Rest84);
        (SecondsE4, OverE8, Waits1C4) = (0f, 0f, 0);
    }

    // The seconds since the picture before (00BFAE3C less 00BFAE40, times 00AEDC40).
    private static float FrameSeconds()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        return EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
    }

    /// <summary>0069ED80 (raw), from the picture (0069C5E0) once it has waited: the camera on its way, slow at both ends; it arrives in the picture after its time is over, and that is its place at rest then.</summary>
    private void StepCamera()
    {
        if (Waits1C4 > 0) Waits1C4--;
        if (Waits1C4 != 0 || SecondsE4 == 0f) return;
        OverE8 = FrameSeconds() + OverE8;
        if (OverE8 > SecondsE4)
        {
            Rest84 = GoalB4;
            SecondsE4 = 0f;
            Camera6C!.SetTransform(Rest84);
            return;
        }

        Camera6C!.SetTransform(EnbMatrix3D.Interpolate(Rest84, GoalB4, EnbClassInterface.Ease(OverE8 / SecondsE4)));
    }

    // ---- the animations ----

    /// <inheritdoc/>
    public void Animate(EnbRenderObjClass? model, string animation, int which, bool goesOn, bool backwards)
    {
        if (model is null) return;
        StopAnimation(which);
        ref var it = ref _movementsF8[which];
        it.Animation = EnbW3DAssetManager.Instance!.GetHAnim(animation);
        if (it.Animation is not { } found) return;
        model.AddRef();
        it.Model = model;
        it.Mode = goesOn ? 1 : 2;
        it.Backwards = backwards;
        if (backwards) model.SetAnimation(found, found.GetNumFrames() - 1f, it.Mode);
    }

    /// <inheritdoc/>
    public void StopAnimation(int which)
    {
        ref var it = ref _movementsF8[which];
        if (it.Animation is not null) it.Model?.SetAnimation(it.Animation, 0f, 0);
        it.Model?.ReleaseRef();
        it.Model = null;
        it.Animation?.ReleaseRef();
        it.Animation = null;
        it.Mode = 0;
        it.Frame = 0f;
    }

    /// <inheritdoc/>
    public bool AnimationIsOver(int which)
    {
        ref var it = ref _movementsF8[which];
        if (it.Animation is null) return true;
        return it.Backwards ? !(it.Frame > 0f) : !(it.Animation.GetNumFrames() > it.Frame);
    }

    /// <summary>0069F710 (raw), from the picture (0069C5E0): each of them begins with its first frame (backwards: with its last one), as its model plays it; from then on the view counts the frames, and backwards it shows them too.</summary>
    private void StepAnimations()
    {
        float time = FrameSeconds();
        foreach (ref var it in _movementsF8.AsSpan())
        {
            if (it.Animation is not { } animation) continue;
            if (it.Mode != 0 && it.Model is { } model)
            {
                float frames = animation.GetNumFrames();
                model.SetAnimation(animation, it.Backwards ? frames - 1f : 0f, it.Mode);
                it.Frame = it.Backwards ? frames : 0f;
                it.Mode = 0;
                continue;
            }

            float step = animation.GetFrameRate() * time;
            it.Frame = it.Backwards ? it.Frame - step : step + it.Frame;
            if (it.Backwards) it.Model!.SetAnimation(animation, it.Frame, it.Mode);
        }
    }
}
