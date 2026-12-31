using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>GadgetSliderEvent (type descriptor 00B8D5E8): a slider's whole number changed; sent on the interface's signal map with the
/// slider as the key. Type: +0x4.</summary>
public struct EnbGadgetSliderEvent
{
    /// <summary>+0: the number.</summary>
    public int Notch;
}

/// <summary>GadgetSlider (0x128 bytes, vtable 00AFAF78, 42 slots; gd_slider.cpp): the scroll bar of the lists. Two arrows and a thumb between two bones
/// of a window's object; the bones say where it is and whether it lies or stands. The values are the port's floats, the lengths are of the 640 x 480
/// screen. Managed like every gadget. Type: +0x128.</summary>
public class EnbSliderGadget : EnbRenderObjectGadget
{
    /// <summary>00B8D56C: gd_slider.cpp.</summary>
    private const uint File = 0x00B8D56C;
    /// <summary>00B8D430 / 00B8D434: the first step of a held button is followed by the next after this time, and that by the next.</summary>
    private const uint FirstRepeat = 500, NextRepeat = 100;
    /// <summary>00B8D438: the thumb's shortest length and the frame 0 of its animation; 00B8D43C and 00B8D440: 2; 00B8D448: how far beside the
    /// slider the mouse may go with the thumb.</summary>
    private const int ShortestThumb = 16, ThumbSpare = 2, ArrowSpare = 2, DragRoom = 32;
    /// <summary>00B8D444: how long another gadget with <see cref="EnbGadget.Slot10"/> has to be held over the slider.</summary>
    private const uint HoverTime = 1000;
    /// <summary>00AE7840.</summary>
    private const float Least = 1.0E-4f;

    /// <summary>+0x60: the window's object with the two bones.</summary>
    public EnbRenderObjClass? Slider60;
    /// <summary>+0x64 / +0x68: the arrows to the lower and to the higher values.</summary>
    public EnbRenderObjClass? MinArrow64, MaxArrow68;
    /// <summary>+0x6C: the thumb, which is also the gadget's own object (+0x30).</summary>
    public EnbRenderObjClass? Thumb6C;
    /// <summary>+0x70: the object in whose box the wheel works.</summary>
    public EnbRenderObjClass? WheelRegion70;
    /// <summary>+0x74: its frame is the thumb's length.</summary>
    public EnbHAnimClass? ThumbAnim74;
    /// <summary>+0x78 / +0x7C: the bones; -1 before the first <see cref="Attach"/>.</summary>
    public int MinBone78 = -1, MaxBone7C = -1;
    /// <summary>+0x80: an arrow's length.</summary>
    public float ArrowLength80;
    /// <summary>+0x84: it lies.</summary>
    public bool Horizontal84;
    /// <summary>+0x88..+0x90 and +0x94..+0x9C: the bones' places.</summary>
    public Vector3 MinPlace88, MaxPlace94;
    /// <summary>+0xA0: the place across it.</summary>
    public float Across_A0;
    /// <summary>+0xA4..+0xB0: the rectangle it takes: the smallest x and y, the largest x and y.</summary>
    public float Left_A4, Bottom_A8, Right_AC, Top_B0;
    /// <summary>+0xB4 / +0xB8: where the way of the thumb begins and ends, and +0xBC its length.</summary>
    public float WayStart_B4, WayEnd_B8, WayLength_BC;
    /// <summary>+0xC0: how many there are, +0xC4 the largest value, +0xC8 how many are seen at once.</summary>
    public float Count_C0, Largest_C4, Seen_C8;
    /// <summary>+0xCC: the thumb's length; +0xD0 the way that is left for it.</summary>
    public float ThumbLength_CC, Room_D0;
    /// <summary>+0xD4: the value, +0xD8 the number of the last event, +0xDC the thumb's place.</summary>
    public float Value_D4;
    public int Notch_D8;
    public float ThumbPlace_DC;
    /// <summary>+0xE0: what the mouse is on: 0 nothing, 1 the lower arrow, 2 before the thumb, 3 the thumb, 4 behind it, 5 the higher arrow, 6 the wheel's
    /// region. +0xE4: the same when the button went down. +0xE8: the part that flashes when the mouse is on none.</summary>
    public int Part_E0, PressedPart_E4, FlashPart_E8;
    /// <summary>+0xEC / +0xF0: the mouse, on the 640 x 480 screen.</summary>
    public float MouseX_EC, MouseY_F0;
    /// <summary>+0xF4 / +0xF8: the value and the mouse's distance from the thumb when the button went down.</summary>
    public float PressedValue_F4, PressedOffset_F8;
    /// <summary>+0xFC: the time of the next step of a held button.</summary>
    public uint NextStep_FC;
    /// <summary>+0x100: the last time the mouse was not on the slider.</summary>
    public uint OutsideTime100;
    /// <summary>+0x104: the arrow that is dimmed while it is held.</summary>
    public EnbRenderObjClass? Pressed104;
    /// <summary>+0x108: it is shown, so the mouse can hit it.</summary>
    public bool Works108;
    /// <summary>+0x109 / +0x10C: a box for the wheel in place of the region's.</summary>
    public bool HasWheelBox109;
    public EnbAABoxClass WheelBox10C;
    /// <summary>+0x124: the last value is the count + 1, not the count less what is seen.</summary>
    public readonly bool PastEnd124;

    /// <summary>0066DFC0(past the end, layer) (thunk 004048F4, RET 8): no object, the events 0x1077, everything 0; the layer.</summary>
    public EnbSliderGadget(bool pastEnd, in EnbRenderLayer layer) : this(pastEnd) => SetView(in layer);

    /// <summary>The same without a layer (0).</summary>
    public EnbSliderGadget(bool pastEnd) : base(null, 0x1077)
    {
        PastEnd124 = pastEnd;
    }

    /// <summary>vt+0 0066E1A0 -&gt; 0066E1D0: no object (with this class's slots still), the parts, then the base's.</summary>
    protected override void Destruct()
    {
        SetObject(null);
        Release(ref Slider60);
        Release(ref MaxArrow68);
        Release(ref MinArrow64);
        Release(ref Thumb6C);
        Release(ref WheelRegion70);
        Release(ref Pressed104);
        ThumbAnim74?.ReleaseRef();
        ThumbAnim74 = null;
        base.Destruct();
    }

    private static void Release(ref EnbRenderObjClass? part)
    {
        part?.ReleaseRef();
        part = null;
    }

    /// <summary>0066E460(object, horizontal, number) (thunk 0040C199, RET 0xC): the slider of that number in the window's object: its bones "slider_%02d_min" and
    /// "..max" (one that is 0 is asserted, "MinBoneIdx" 00B8D55C and "MaxBoneIdx" 00B8D538, lines 0x95 and 0x99), the pictures, the wheel's region "slider_%02d_regio" (else the
    /// object's container, else the object). A part that is missing is reported (lines 0xB0..0xB4) and the slider stays without an object. The
    /// thumb goes one sort level in front of the window's object, the arrows beside it.</summary>
    public void Attach(EnbRenderObjClass? slider, bool horizontal, int number)
    {
        Detach();
        if (slider is null) return;
        MinBone78 = slider.GetBoneIndex($"slider_{number:00}_min");
        if (MinBone78 == 0) EnbRetailReport.ReportAssertionFailure(0x00B8D55C, File, 0x95);
        MaxBone7C = slider.GetBoneIndex($"slider_{number:00}_max");
        if (MaxBone7C == 0) EnbRetailReport.ReportAssertionFailure(0x00B8D538, File, 0x99);
        Horizontal84 = horizontal;
        var assets = EnbW3DAssetManager.Instance!;
        var anim = assets.GetHAnim(horizontal ? "slider_hor.slider_hor-1" : "slider_vert.slider_vert-1");
        ThumbAnim74?.ReleaseRef();
        ThumbAnim74 = anim;
        Thumb6C = assets.CreateRenderObj(horizontal ? "slider_hor" : "slider_vert");
        MinArrow64 = assets.CreateRenderObj(horizontal ? "slider_lt" : "slider_up");
        MaxArrow68 = assets.CreateRenderObj(horizontal ? "slider_rt" : "slider_dn");
        WheelRegion70 = slider.GetSubObjectByName($"slider_{number:00}_regio");
        if (WheelRegion70 is null)
        {
            WheelRegion70 = slider.GetContainer() ?? slider;
            WheelRegion70.AddRef();
        }
        if (ThumbAnim74 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8D484, File, 0xB0);
        else if (Thumb6C is null) EnbRetailReport.ReportFailIfTriggered(0x00B8D47C, File, 0xB1);
        else if (MaxArrow68 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8D470, File, 0xB2);
        else if (MinArrow64 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8D464, File, 0xB3);
        else if (WheelRegion70 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8D454, File, 0xB4);
        else
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(Thumb6C, true);
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(MaxArrow68, true);
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(MinArrow64, true);
            EnbRenderObjFunctions.AdjustSortLevel(Thumb6C, -1, slider);
            EnbRenderObjFunctions.AdjustSortLevel(MaxArrow68, 0, Thumb6C);
            EnbRenderObjFunctions.AdjustSortLevel(MinArrow64, 0, Thumb6C);
            var extent = MinArrow64.GetBoundingBox().Extent;
            float half = horizontal ? extent.X : extent.Y;
            ArrowLength80 = (half + half) - ArrowSpare;
            Slider60 = slider;
            slider.AddRef();
            SetObject(Thumb6C);
            Layout(true);
        }
    }

    /// <summary>0066E3A0 (thunk 0040D1F2; decompile; in line in 0066E460): no object any more, and the parts let go.</summary>
    public void Detach()
    {
        SetObject(null);
        Release(ref Slider60);
        Release(ref MaxArrow68);
        Release(ref MinArrow64);
        Release(ref Thumb6C);
        Release(ref WheelRegion70);
    }

    /// <summary>vt+0x40 0066EDE0(on): the base's (0065F640), and hidden while it is off.</summary>
    public override void SetEnabled(bool on)
    {
        base.SetEnabled(on);
        SetHidden(!on);
    }

    /// <summary>vt+0x8C 0066EE20(on) (raw): hidden as well when all is seen at once. The thumb goes when the way is shorter than 14, the arrows when there is no
    /// way at all; without the arrows the mouse does nothing.</summary>
    public override void SetHidden(bool on)
    {
        if (Same(Count_C0, Seen_C8)) on = true;
        base.SetHidden(ShortestThumb - ThumbSpare > WayLength_BC || on);
        if (!(WayLength_BC > 0f)) on = true;
        MaxArrow68?.SetHidden(on);
        MinArrow64?.SetHidden(on);
        Works108 = !on;
    }

    // FCOMP and TEST AH, 0x40: equal or unordered.
    private static bool Same(float a, float b) => !(a < b || a > b);

    /// <summary>vt+0x30 0066EF00(x, y) (RET 8; raw): which part the point is on (+0xE0). The wheel's event (00BE5EB0 is 0x101 or 0x102): in the wheel's box, 6. Any
    /// other: in the slider's rectangle; another gadget that holds the left button and answers its vt+0x10 (one that is dragged) moves the thumb once it was over the slider for
    /// a second, but not over an arrow.</summary>
    public override bool HitTest(float x, float y)
    {
        if (Thumb6C is null) return false;
        uint before = OutsideTime100;
        Part_E0 = 0;
        MouseX_EC = x * 640f - 320f;
        MouseY_F0 = y * -480f + 240f;
        uint now = EnbTimerOrigin.GetMilliseconds();
        OutsideTime100 = now;
        if (LastEvent.Key is 0x101 or 0x102)
        {
            if (WheelRegion70 is null && !HasWheelBox109) return false;
            ref readonly var box = ref HasWheelBox109 ? ref WheelBox10C : ref WheelRegion70!.GetBoundingBox();
            if (box.Center.X - box.Extent.X > MouseX_EC) return false;
            if (!(box.Extent.X + box.Center.X >= MouseX_EC)) return false;
            if (box.Center.Y - box.Extent.Y > MouseY_F0) return false;
            if (!(box.Center.Y + box.Extent.Y >= MouseY_F0)) return false;
            Part_E0 = 6;
            return true;
        }
        if (!Works108) return false;
        if (!(MouseX_EC >= Left_A4) || MouseX_EC > Right_AC || !(MouseY_F0 >= Bottom_A8) || MouseY_F0 > Top_B0) return false;
        OutsideTime100 = before;
        if (Horizontal84)
        {
            if (!(MouseX_EC >= WayStart_B4)) Part_E0 = 1;
            else if (!(MouseX_EC >= ThumbPlace_DC)) Part_E0 = 2;
            else if (ThumbLength_CC + ThumbPlace_DC > MouseX_EC && !Thumb6C.IsHidden()) Part_E0 = 3;
            else if (!(MouseX_EC >= WayEnd_B8)) Part_E0 = 4;
            else Part_E0 = 5;
        }
        else if (MouseY_F0 > WayStart_B4) Part_E0 = 1;
        else if (MouseY_F0 > ThumbPlace_DC) Part_E0 = 2;
        else if (!(ThumbPlace_DC - ThumbLength_CC >= MouseY_F0) && !Thumb6C.IsHidden()) Part_E0 = 3;
        else if (MouseY_F0 > WayEnd_B8) Part_E0 = 4;
        else Part_E0 = 5;
        if (StickyLeft != this && StickyLeft is not null && StickyLeft.Slot10() != 0 && HoverTime + OutsideTime100 < now && Part_E0 is not (1 or 5))
            MoveThumbToMouse();
        return true;
    }

    /// <summary>vt+0x2C 0066F330(event, x, y, events) (RET 0x10; raw): nothing while it is off. A press: the part under the mouse is held, an arrow
    /// dimmed; it takes a step at once, the next after 500 ms and then each 100. The release makes the arrow plain. Held: the thumb goes with the mouse, any other part steps as long
    /// as the mouse is on it. The wheel: one down or up; another key than the wheel's two is asserted ("false" 00B6F5E0, line 0x1DF).</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (!IsEnabled()) return false;
        uint now = EnbTimerOrigin.GetMilliseconds();
        uint step = NextRepeat;
        if ((events & 0x11) != 0)
        {
            base.OnEvent(ref e, x, y, events);
            Capture();
            step = FirstRepeat;
            PressedPart_E4 = Part_E0;
            NextStep_FC = now;
            PressedValue_F4 = Value_D4;
            Thumb6C!.ValidateTransform();
            PressedOffset_F8 = Horizontal84 ? MouseX_EC - Thumb6C.Transform.M14 : MouseY_F0 - Thumb6C.Transform.M24;
            if (PressedPart_E4 is 1 or 5)
            {
                var arrow = PressedPart_E4 == 1 ? MinArrow64 : MaxArrow68;
                arrow?.AddRef();
                Pressed104?.ReleaseRef();
                Pressed104 = arrow;
            }
            else if (Pressed104 is not null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B8D5B4, File, 0x1B4);
                Release(ref Pressed104);
            }
            if (Pressed104 is not null) Paint(GetDimColour());
        }
        else if (StickyLeft == this || StickyRight == this)
        {
            if ((events & 0x44) != 0)
            {
                base.OnEvent(ref e, x, y, events);
                ReleaseCapture();
                if (Pressed104 is not null)
                {
                    Paint(GetPlainColour());
                    Release(ref Pressed104);
                }
                return true;
            }
            if ((events & 0x22) != 0)
            {
                HitTest(x, y);
                base.OnEvent(ref e, x, y, events);
            }
        }
        else if ((events & 0x1000) != 0)
        {
            if (e.Key == 0x101) SetValue(Value_D4 - 1f, false);
            else if (e.Key == 0x102) SetValue(Value_D4 + 1f, false);
            else
            {
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x1DF);
                return false;
            }
            base.OnEvent(ref e, x, y, events);
            return true;
        }

        if (PressedPart_E4 == 3)
        {
            MoveThumbToMouse();
            return true;
        }
        if (PressedPart_E4 != Part_E0 || NextStep_FC > now) return true;
        NextStep_FC += step;
        switch (Part_E0)
        {
            case 1: SetValue(Value_D4 - 1f, false); break;
            case 2: SetValue(Value_D4 - Seen_C8, false); break;
            case 4: SetValue(Value_D4 + Seen_C8, false); break;
            case 5: SetValue(Value_D4 + 1f, false); break;
        }
        return true;
    }

    private void Paint(Vector3 colour) => EnbEffectMaterials.SetEmissiveRecursive(Pressed104, colour.X, colour.Y, colour.Z);

    /// <summary>vt+0x74 0066F850: the arrows and the thumb into the layer's scene.</summary>
    public override void AddToLayer()
    {
        MinArrow64?.AddToScene(Layer38.Scene1C!);
        MaxArrow68?.AddToScene(Layer38.Scene1C!);
        base.AddToLayer();
    }

    /// <summary>vt+0x78 0066F8A0: out of it, the thumb first.</summary>
    public override void RemoveFromLayer()
    {
        base.RemoveFromLayer();
        MinArrow64?.RemoveFromScene();
        MaxArrow68?.RemoveFromScene();
    }

    /// <summary>vt+0x24 0066F8E0(position, frame, with arrows) (RET 0xC; raw): the part under the mouse (an arrow or the thumb), or the one asked to flash
    /// (+0xE8, which is forgotten when the mouse is on it); one that is hidden does not flash. For the thumb the frame is its length's. A part that is asked
    /// for before the slider has it (006702D0 before 0066E460) ends the client in retail: refused, reported with the name 0066E460 has for it and without a
    /// line of retail's (0).</summary>
    public override EnbRenderObjClass? GetFlashObject(ref Vector3 position, ref float frame, bool arrows)
    {
        int part = Part_E0;
        if (FlashPart_E8 == part) FlashPart_E8 = 0;
        for (int i = 0; i < 2; i++, part = FlashPart_E8)
        {
            var robj = part switch { 1 => MinArrow64, 3 => Thumb6C, 5 => MaxArrow68, _ => null };
            if (part is not (1 or 3 or 5)) continue;
            if (robj is null)
            {
                EnbRetailReport.ReportFailIfTriggered(part switch { 1 => 0x00B8D464, 3 => 0x00B8D47C, _ => 0x00B8D470 }, File, 0);
                continue;
            }
            if (robj.IsHidden()) continue;
            if (part == 3) frame = ThumbFrame();
            robj.ValidateTransform();
            position = new Vector3(robj.Transform.M14, robj.Transform.M24, robj.Transform.M34);
            return robj;
        }
        position = default;
        return null;
    }

    // 00B8D438 taken off the length, not below 0.
    private float ThumbFrame()
    {
        float frame = ThumbLength_CC - ShortestThumb;
        return frame > 0f ? frame : 0f;
    }

    /// <summary>0066FA90(count, seen at once, always) (thunk 00405E93, RET 0xC; raw): nothing when both are the same as before. Fewer than are seen: the count is what is seen
    /// and there is one value only. The thumb is as long as its share of the way, 16 at least. The value stays, inside the new limits.</summary>
    public void SetRange(float count, float seen, bool always)
    {
        if (!always && Same(count, Count_C0) && Same(seen, Seen_C8)) return;
        float length;
        if (!(count >= Least))
        {
            Count_C0 = 0f;
            Seen_C8 = 0f;
            length = WayLength_BC > ShortestThumb ? WayLength_BC : ShortestThumb;
        }
        else if (!(seen >= Least))
        {
            Seen_C8 = 0f;
            Count_C0 = count;
            length = ShortestThumb;
        }
        else
        {
            Seen_C8 = seen;
            Count_C0 = count;
            if (PastEnd124) Largest_C4 = count + 1f;
            else if (count >= seen) Largest_C4 = count - seen;
            else
            {
                Largest_C4 = 0f;
                Count_C0 = seen;
            }
            length = seen / Count_C0;
            length *= WayLength_BC;
            if (!(length > ShortestThumb)) length = ShortestThumb;
        }
        ThumbLength_CC = length;
        float room = WayLength_BC - ThumbLength_CC;
        Room_D0 = 0f > room ? 0f : room;
        SetHidden(false);
        SetValue(Value_D4, true);
    }

    /// <summary>vt+0xA4 0066FC70(value, always) (RET 8; raw): 0 at least and the largest at most. Another whole number (rounded down): the sound "slider_bar_1.wav" and
    /// the event with this as the key. The value that it is already: nothing.</summary>
    public virtual void SetValue(float value, bool always)
    {
        if (!(value >= 0f)) value = 0f;
        else if (value > Largest_C4) value = Largest_C4;
        if (!always && Same(Value_D4, value)) return;
        int notch = (int)Math.Floor((double)value);
        if (Notch_D8 != notch)
        {
            Notch_D8 = notch;
            EnbRslSoundSystem.LoadAudioResource("slider_bar_1.wav"u8, 2);
            var e = new EnbGadgetSliderEvent { Notch = Notch_D8 };
            EnbSignalMap.Interface.Emit(SignalKey, this, ref e);
        }
        Value_D4 = value;
        PlaceThumb();
    }

    /// <summary>0066FD80(always) (thunk 0040141A, RET 4; raw): the rectangle, the way and the arrows from the two bones; false when they are where they were, or
    /// without an object ("!SliderObject" 00B8D624, reported, line 0x2DD). A way shorter than 1 becomes none (retail then puts both ends half of it
    /// beside the first, away from the second).</summary>
    public bool Layout(bool always)
    {
        if (Slider60 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8D624, File, 0x2DD);
            return false;
        }
        var bone = Slider60.GetBoneTransform(MinBone78);
        var min = new Vector3(bone.M14, bone.M24, bone.M34);
        bone = Slider60.GetBoneTransform(MaxBone7C);
        var max = new Vector3(bone.M14, bone.M24, bone.M34);
        if (!always && Same(min.X, MinPlace88.X) && Same(min.Y, MinPlace88.Y) && Same(min.Z, MinPlace88.Z)
            && Same(max.X, MaxPlace94.X) && Same(max.Y, MaxPlace94.Y) && Same(max.Z, MaxPlace94.Z)) return false;
        (MinPlace88, MaxPlace94) = (min, max);
        float arrow = ArrowLength80;
        if (Horizontal84)
        {
            Across_A0 = min.Y;
            Left_A4 = min.X >= max.X ? max.X : min.X;
            Bottom_A8 = min.Y - arrow * 0.5f;
            Right_AC = min.X > max.X ? min.X : max.X;
            Top_B0 = arrow * 0.5f + Across_A0;
            WayStart_B4 = Left_A4 + arrow;
            WayEnd_B8 = Right_AC - arrow;
            float way = WayEnd_B8 - WayStart_B4;
            WayLength_BC = way;
            if (!(way >= 1f))
            {
                WayLength_BC = 0f;
                WayStart_B4 = WayEnd_B8 = WayStart_B4 - way * 0.5f;
            }
            MinArrow64!.SetPosition(new Vector3(WayStart_B4 - arrow, Across_A0, 0f));
            MaxArrow68!.SetPosition(new Vector3(WayEnd_B8 + arrow, Across_A0, 0f));
        }
        else
        {
            Across_A0 = min.X;
            Left_A4 = min.X - arrow * 0.5f;
            Bottom_A8 = min.Y >= max.Y ? max.Y : min.Y;
            Right_AC = arrow * 0.5f + Across_A0;
            Top_B0 = min.Y > max.Y ? min.Y : max.Y;
            WayStart_B4 = Top_B0 - arrow;
            WayEnd_B8 = Bottom_A8 + arrow;
            float way = WayStart_B4 - WayEnd_B8;
            WayLength_BC = way;
            if (!(way >= 1f))
            {
                WayLength_BC = 0f;
                WayStart_B4 = WayEnd_B8 = WayStart_B4 + way * 0.5f;
            }
            MinArrow64!.SetPosition(new Vector3(Across_A0, WayStart_B4 + arrow, 0f));
            MaxArrow68!.SetPosition(new Vector3(Across_A0, WayEnd_B8 - arrow, 0f));
        }
        SetHidden(false);
        SetRange(Count_C0, Seen_C8, true);
        return true;
    }

    /// <summary>00670230(box, always) (thunk 0040D2A6, RET 8): the wheel works in this box; then <see cref="Layout"/>.</summary>
    public bool SetWheelBox(in EnbAABoxClass box, bool always)
    {
        HasWheelBox109 = true;
        WheelBox10C = box;
        return Layout(always);
    }

    /// <summary>006702D0 (thunk 004185D4): the higher arrow flashes. (Its twin 006702A0 for the lower one, 006705A0, 006705E0 and 00670600 are reached by nothing in
    /// client.exe.)</summary>
    public bool FlashMaxArrow()
    {
        FlashPart_E8 = 5;
        StartFlash(false, null);
        return true;
    }

    /// <summary>00670300 (thunk 0041749F; raw): the thumb as long and where it belongs; none is reported ("!Thumb" 00B8D47C, line 0x356).</summary>
    public void PlaceThumb()
    {
        if (Thumb6C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8D47C, File, 0x356);
            return;
        }
        Thumb6C.SetAnimation(ThumbAnim74, ThumbFrame(), 0);
        float way = 0f;
        if (!(0f >= Largest_C4))
        {
            way = Value_D4 / Largest_C4;
            way *= Room_D0;
        }
        ThumbPlace_DC = Horizontal84 ? way + WayStart_B4 : WayStart_B4 - way;
        Thumb6C.SetPosition(Horizontal84 ? new Vector3(ThumbPlace_DC, Across_A0, 0f) : new Vector3(Across_A0, ThumbPlace_DC, 0f));
    }

    /// <summary>00670440 (thunk 0040BAA0; raw): the value of the thumb's place under the mouse; without room 0. The mouse on no part and more than 32 beside
    /// the slider: the value from before.</summary>
    public void MoveThumbToMouse()
    {
        if (Room_D0 > Least)
        {
            if (Part_E0 == 0)
            {
                float room = DragRoom;
                if (Left_A4 - room > MouseX_EC || !(room + Right_AC >= MouseX_EC) || Bottom_A8 - room > MouseY_F0 || !(room + Top_B0 >= MouseY_F0))
                {
                    SetValue(PressedValue_F4, false);
                    return;
                }
            }
            float way;
            if (Horizontal84)
            {
                way = MouseX_EC - PressedOffset_F8;
                way -= WayStart_B4;
            }
            else
            {
                way = MouseY_F0 - PressedOffset_F8;
                way = WayStart_B4 - way;
            }
            if (way >= Least)
            {
                way /= Room_D0;
                SetValue(way * Largest_C4, false);
                return;
            }
        }
        SetValue(0f, false);
    }
}
