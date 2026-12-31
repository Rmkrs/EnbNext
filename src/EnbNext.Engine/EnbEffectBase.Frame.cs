using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The frame of an effect.
public partial class EnbEffectBase
{
    private const uint SourceFile = 0x00B92F90, NoCamera = 0x00B92E20;

    // Not in the original client: what an effect shows is not seen as long as its source is a thing the player does not want to see (a wreck, EnbNextLabels). Its time goes on, and what is left of it is seen again with the thing.
    private bool _hiddenWithSource;

    /// <summary>What it shows, and whose effect it is.</summary>
    protected virtual EnbRenderObjClass? Shown => null;
    protected virtual EnbClientGameObject? Whose => null;

    private void HideWithSource()
    {
        bool hides = Whose is { IsHiddenByNext: true };
        if (!hides && !_hiddenWithSource) return;
        _hiddenWithSource = hides;
        if (Shown is { } shown && shown.IsHidden() != hides) shown.SetHidden(hides);
    }

    // Not in retail: how many effects made each other without any time between them, and how many may.
    private const int MostAtOnce = 64;
    private int _madeAtOnce;

    /// <summary>006E6AD0, once a frame: one whose time has come starts (<see cref="Activate"/>) with its sound and the effect that goes with it (+0x54); while it runs it is
    /// updated; at its end the effect after it (+0x58) begins. It lives (true) until it is over and both of these are. Without a camera it is reported (line 0x9A) and lives.
    /// <para>Not as in retail: effects that call each other in a ring without any time in between end after 64, where retail runs out of stack; and an effect that only waits
    /// for the one after it steps aside for it, so that a ring that goes on for ever does not grow.</para></summary>
    public bool RunFrame()
    {
        if (Camera == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoCamera, SourceFile, 0x9A);
            return true;
        }
        var client = Client!;
        uint state = Flags & 3;
        if (state == 0 && unchecked(client.Time10BC - StartTime) < 0x80000000u)
        {
            StartTime = client.Time10BC;
            Flags = Flags & ~2u | 1;
            if ((Flags >> 3 & 1) == 0) PlaySound();
            Activate();
            MakeStartLink(client);
            state = 1;
        }
        bool over = state == 2;
        if (state == 1)
        {
            uint now = client.Time10BC;
            if (Duration != 0xFFFFFFFFu && unchecked(now - StartTime - Duration) < 0x80000000u)
            {
                over = true;
                Flags = Flags & ~1u | 2;
                Deactivate();
                if (Int58 >= 0)
                {
                    NextSibling = Make(Int58, 0, now, client, now == StartTime);
                    Link(true);
                }
                ReleaseSound();
            }
            else
            {
                Update();
                HideWithSource();
                TriggerSound(client);
                MoveSound();
            }
        }
        if (over)
        {
            while (NextSibling is { StartChild: null } done && (done.Flags & 3) == 2)
            {
                NextSibling = done.NextSibling;
                done.NextSibling = null;
                End(done);
            }
            if (NextSibling is { } next && !next.RunFrame())
            {
                End(next);
                NextSibling = null;
            }
        }
        if (StartChild is { } child && !child.RunFrame())
        {
            End(child);
            StartChild = null;
        }
        return !over || StartChild != null || NextSibling != null;
    }

    // 006E6FE0: the effect +0x54, +0x64 ms after this one, with this one's duration (+0x7C bit 0x20), less the delay without bit 0x40.
    private void MakeStartLink(IEnbGameObjectClient client)
    {
        if (Int54 < 0) return;
        uint duration = 0;
        if ((Flags >> 5 & 1) != 0)
        {
            duration = Duration;
            if ((Flags >> 6 & 1) == 0) duration = Word64 < duration ? duration - Word64 : 0;
        }
        StartChild = Make(Int54, duration, unchecked(client.Time10BC + Word64), client, Word64 == 0);
        Link(false);
    }

    private EnbEffectBase? Make(int definition, uint duration, uint start, IEnbGameObjectClient client, bool atOnce)
    {
        if (atOnce && _madeAtOnce >= MostAtOnce)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6E944, SourceFile, 0);
            return null;
        }
        ReadOnlySpan<float> offset = [Float6C, Float70, Float74];
        var effect = EnbEffectFactory.CreateEffectFromDefinition(definition, 0, duration, start, client, Float68, offset, Float78, -1, false);
        if (effect != null) effect._madeAtOnce = atOnce ? _madeAtOnce + 1 : 0;
        return effect;
    }

    // vt+0x24: of an effect at one object 006E78A0, of one between two 006E8B60; the base's own does nothing.
    private void Link(bool next)
    {
        if (this is EnbEffectSourceObjectBase one) one.LinkUnary(next);
        else if (this is EnbEffectObjectBase two) two.LinkTo(next);
    }

    // The sound that comes again and again (+0x7C bit 8) while the camera is near enough.
    private void TriggerSound(IEnbGameObjectClient client)
    {
        if ((Flags >> 3 & 1) == 0 || Camera is not EnbRenderObjClass camera) return;
        camera.ValidateTransform();
        ref readonly EnbMatrix3D at = ref camera.Transform;
        var place = new Vector3(at.M14, at.M24, at.M34);
        var way = PlaceFor(place) - place;
        if (way.Z * way.Z + way.Y * way.Y + way.X * way.X > SfxRadiusSquared || unchecked(client.Time10BC - SfxTime) >= 0x80000000u) return;
        PlaySound();
        SfxTime = unchecked(client.Time10BC + (uint)EnbGameRandom.Bdbb84.Pick((int)SfxMinElapsed, (int)SfxMaxElapsed));
    }
}
