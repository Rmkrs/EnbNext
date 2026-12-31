using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What shakes the interface of the main view (its +0x48, 0x28 bytes, constructor 006E2BD0, vtable 00AFFDDC over a list 00AFFE20 with its functions 006E3F90..006E46F0; cameraeffects.cpp 00B92D5C, 006E2BA0..006E3F90): the effects that run add up to an
/// offset, by which the camera of the interface is moved for one frame; the bridge gets the same. The scripted movies have one of their own (008000C0). An effect is made while the server's last word on the ship has a new force or a new damage, and lives on
/// the retail heap until it is over; one block here is the effect and its place in the list (retail: 0x24, 0x1C, 0x1C or 0x10 bytes, and a node out of a pool). Type: +0x28.</summary>
public sealed unsafe class EnbCameraEffects
{
    /// <summary>00B92D5C: cameraeffects.cpp.</summary>
    private const uint File = 0x00B92D5C;
    /// <summary>The kinds of 006E32E0; a force (vtable 00AFFE64) is only made here.</summary>
    public const int Damage = 1, Warp = 2, Timed = 3;
    private const int Force = 0;
    private const float Most = 12f;                                                     // 00AFFE68, and 00AFFE60 below 0

    /// <summary>00BE67E8: the generator of the shakes, begun with the first rand() of the client (006E2BA0, before anything seeds it: 41).</summary>
    public static EnbRandom2Class Random = new(41);

    private static readonly byte* s_forceX = EnbInternedText.Intern("Shake.ForceX"u8), s_forceY = EnbInternedText.Intern("Shake.ForceY"u8), s_forceZ = EnbInternedText.Intern("Shake.ForceZ"u8), s_damage = EnbInternedText.Intern("Shake.Damage"u8);

    private struct Effect
    {
        public Effect* Next;
        public int Kind;
        /// <summary>The force, or in X how strong it is.</summary>
        public Vector3 Strength;
        public EnbAccelerator Runs;
        /// <summary>The end of a timed one.</summary>
        public uint Ends;
    }

    private Effect* _first04, _last08;
    /// <summary>+0xC: the view whose camera it is.</summary>
    private readonly EnbUiView _view0C;
    /// <summary>+0x14: the camera stands away from its place.</summary>
    internal bool Moved14 { get; private set; }
    /// <summary>+0x18: the sum of the effects in this frame; +0x24: there was one.</summary>
    internal Vector3 Offset18;
    private bool _any24;

    /// <summary>How many run.</summary>
    internal int Count
    {
        get
        {
            int count = 0;
            for (var effect = _first04; effect != null; effect = effect->Next) count++;
            return count;
        }
    }

    /// <summary>006E2BD0(view, client) (RET 8). The client (+0x10) is asked of the view. (+0x15 is 1 here and 0 after a timed effect; nothing reads it.)</summary>
    public EnbCameraEffects(EnbUiView view) => _view0C = view;

    /// <summary>vt+0 006E2C10 -&gt; 006E2C40, the end: retail empties the list and lets the effects lie.</summary>
    public void Destroy()
    {
        for (var effect = _first04; effect != null;)
        {
            var next = effect->Next;
            EnbRetailHeap.FreeMemory(effect);
            effect = next;
        }
        _first04 = _last08 = null;
    }

    private Effect* Make(int kind)
    {
        var effect = (Effect*)EnbRetailHeap.AllocateMemory((uint)sizeof(Effect));
        *effect = default;
        effect->Kind = kind;
        if (_first04 == null) _first04 = effect;
        else _last08->Next = effect;
        return _last08 = effect;
    }

    /// <summary>006E32E0(kind, how strong, seconds) (thunk 0040D468, RET 0xC; raw): a damage, the start of a warp (a second long), or one for so many seconds, which only the movies make. Another kind is reported ("false" 00B6F5E0,
    /// line 0xFA).</summary>
    public void Add(int kind, float strength, float seconds)
    {
        switch (kind)
        {
            case Damage:
                AddDamage(strength);
                break;
            case Warp:
                var warp = Make(Warp);
                warp->Strength.X = strength;
                warp->Runs.SetTarget(1f, 0.001f);                                       // 3A83126F
                break;
            case Timed:
                var timed = Make(Timed);
                timed->Strength.X = strength;
                timed->Ends = (uint)(long)(float)((double)EnbTimerOrigin.GetMilliseconds() + (float)(seconds * 1000f)); // 00AE73B4, __ftol 00A264EC
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0xFA);
                break;
        }
    }

    /// <summary>In 006E2CC0 (006E2DD9..006E2EBF): two thirds of a second, up in a third of it and down again. A force that is stronger than 12 to the right or up is made 12 long.</summary>
    private void AddForce(Vector3 force)
    {
        var effect = Make(Force);
        if (force.X > Most || force.Y > Most)
        {
            force = EnbFrustumClass.Normalize(force);
            force = new Vector3(force.X * Most, force.Y * Most, force.Z * Most);
        }
        effect->Strength = force;
        effect->Runs.SetTarget(1f, 0.0015f);                                            // 3AC49BA6
    }

    /// <summary>006E37F0(this, damage) (RET 8; raw): how much of the shield it was, from 15 % (nothing) to 80 % (all): so strong, and half a second to a whole one long. Nothing of that: it is over at once.</summary>
    private void AddDamage(float damage)
    {
        var effect = Make(Damage);
        if (!(damage > 0f) || SClient?.GetObject1130() is not { } ship || ship.AuxDataTree == null) return;
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.MaxShieldPower);
        var most = EnbAuxDataTrees.FindValidValue<float>(ship.AuxDataTree, &name);
        name = default;
        name.Construct(EnbAuxDataNames.ShieldPercent);
        var part = EnbAuxDataTrees.FindInterpolated(ship.AuxDataTree, &name);
        float shield = most != null && most->Property.State != 0 ? most->Value : damage * 4f; // 00AEA664
        float left = 1f;
        if (part != null && part->Object.Property.State != 0)
        {
            long now = SClient!.FrameTime10BC;
            if (now < part->LastTime) EnbRetailReport.ReportAssertionFailure(0x00B731C4, 0x00B82250, 0x36); // "time >= LastTime"
            left = part->Ended || now == part->LastTime ? part->LastValue : part->Evaluate(&now);
        }
        shield = left * shield;
        float low = shield * 0.15f, high = shield * 0.8f;                               // 00AFDF18, 00AF8418
        if (!(damage >= low)) damage = low;
        else if (damage > high) damage = high;
        float strength = (float)(damage - low) / (float)(high - low);
        effect->Strength.X = strength;
        if (!(strength > 0f)) return;
        effect->Runs.Reset(1f, true);
        effect->Runs.SetTarget(0f, 1f / (float)((float)((float)(strength + 1f) * 0.5f) * 1000f)); // 00AE7930, 00AE73B4
        effect->Strength.X = strength * 0.12f;                                          // 00AFFE80
    }

    private IEnbInterfaceClient? SClient => _view0C.AsClientView()?.Client4C?.GetSClient();

    // With a value that came with the last update (least 2), or a valid one.
    private static EnbAuxDataValue<float>* Find(EnbAuxDataObject* tree, byte* text, uint least)
    {
        EnbAuxDataName name = default;
        name.Construct(text);
        var value = EnbAuxDataTrees.FindValidValue<float>(tree, &name);
        return value != null && value->Property.State >= least ? value : null;
    }

    private static float ValueOf(EnbAuxDataObject* tree, byte* text)
    {
        var value = Find(tree, text, 1);
        return value != null ? value->Value : 0f;
    }

    /// <summary>vt+0x34 006E2CC0 (raw), the last of the main view's step: the camera back at its place (<see cref="EnbUiView.ConfigureCameras"/>); what the server says of the ship; one step of each effect; the camera moved by their sum, which
    /// is kept within 12 and on whole pixels, and the bridge with it.</summary>
    public void Step()
    {
        if (Moved14)
        {
            _view0C.ConfigureCameras();
            Moved14 = false;
        }
        var client = SClient;
        if (client?.GetObject1130() is { } ship && ship.AuxDataTree != null)
        {
            var tree = ship.AuxDataTree;
            var x = Find(tree, s_forceX, 2);
            if (x != null)
            {
                var force = new Vector3(x->Value, ValueOf(tree, s_forceY), ValueOf(tree, s_forceZ));
                float all = (float)(force.Z + force.Y) + force.X;
                if (all < 0f || all > 0f) AddForce(force);                              // 00AF5D88
            }
            var damage = Find(tree, s_damage, 2);
            if (damage != null) AddDamage(damage->Value);
        }
        if (_first04 == null) return;

        Offset18 = default;
        _any24 = false;
        Effect* before = null;
        for (var effect = _first04; effect != null;)
        {
            var next = effect->Next;
            if (StepEffect(effect))
            {
                _any24 = true;
                before = effect;
            }
            else
            {
                if (before == null) _first04 = next;
                else before->Next = next;
                if (next == null) _last08 = before;
                EnbRetailHeap.FreeMemory(effect);
            }
            effect = next;
        }
        var camera = _view0C.GetUiCamera()!;
        if (_any24)
        {
            Offset18 = new Vector3(Within(Offset18.X), Within(Offset18.Y), Within(Offset18.Z));
            EnbPixelGrid.Snap(ref Offset18.X, ref Offset18.Y);
            camera.ValidateTransform();
            var moved = camera.Transform;
            moved.M14 += Offset18.X;
            moved.M24 += Offset18.Y;
            camera.SetTransform(in moved);
            Moved14 = true;
        }
        if (client?.Bridge128C is not { } bridge) return;
        var offset = Offset18;
        camera.ValidateTransform();
        float far = camera.Transform.M34;
        if (far > 0.0001f)                                                              // 00AE7840
        {
            float scale = 1f / far;
            offset = new Vector3(offset.X * scale, offset.Y * scale, offset.Z * scale);
        }
        bridge.Shake(offset);
    }

    // Each 12 less or more until it is within: 12 stays. What is no number, or so far away that 12 change nothing, is 0 here; retail goes on for ever.
    private static float Within(float value)
    {
        if (!(MathF.Abs(value) < 1e6f)) return 0f;
        while (value > Most) value -= Most;
        while (value < -Most) value += Most;
        return value;
    }

    // vt+0 of an effect: false when it is over.
    private bool StepEffect(Effect* effect)
    {
        if (effect->Kind == Timed) // 006E3F00
        {
            if (EnbTimerOrigin.GetMilliseconds() >= effect->Ends) return false;
            Offset18.X = Random.Pick(-100, 100) * effect->Strength.X + Offset18.X;
            Offset18.Y = Random.Pick(-100, 100) * effect->Strength.X + Offset18.Y;
            return true;
        }
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float now = effect->Runs.Active ? effect->Runs.Update((int)(dx8.TextureClock - dx8.PreviousTextureClock)) : effect->Runs.Current; // 00BFAE3C, 00BFAE40
        if (effect->Kind == Damage) // 006E3B60
        {
            if (!(now > 0f)) return false;
            float strong = now * effect->Strength.X;
            Offset18.X = Random.Pick(0, 100) * strong + Offset18.X;
            Offset18.Y = Random.Pick(0, 100) * strong + Offset18.Y;
            Offset18.Z = Random.Pick(0, 100) * strong + Offset18.Z;
            return true;
        }
        if (now >= 1f) return false;
        float height = now > 0.33f ? 1f - (float)((float)(now - 0.33f) * 1.4925374f) : now * 3.030303f; // 00AEFBE0, 00AFFE78, 00AFFE7C
        if (effect->Kind == Warp) // 006E3D30
        {
            float strong = height * effect->Strength.X;
            Offset18.X = Random.Pick(0, 25) * strong + Offset18.X;
            Offset18.Y = Random.Pick(0, 25) * strong + Offset18.Y;
            return true;
        }
        height *= 10f; // 006E3710, 00AEA8A8
        Offset18.X = height * effect->Strength.X + Offset18.X;
        Offset18.Y = height * effect->Strength.Y + Offset18.Y;
        Offset18.Z = height * effect->Strength.Z + Offset18.Z;
        return true;
    }
}
