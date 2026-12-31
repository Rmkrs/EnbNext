using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>00783B50's first two calls: the waypoint follow 00788900 and the timed swap 007897D0.</summary>
public partial class EnbClientAvatarObject
{
    /// <summary>00784F20 (fastcall; thunk 0040671C): +0x20C not 2 -&gt; +0x208 = 0, +0x20C = 2, +0x214 =
    /// 1.</summary>
    public void RequestStand()
    {
        if (F20C != 2)
        {
            F208 = 0;
            F20C = 2;
            F214 = 1;
        }
    }

    /// <summary>00788900 (fastcall), in the asm order. While +0x320 (the +0x318 list's size) is set: p = the front
    /// node's matrix (twelve floats); d = p's translation (+0xC / +0x1C / +0x2C) - +0x33C / +0x34C / +0x35C; dist =
    /// FSQRT((dz*dz + dy*dy) + dx*dx stored) stored. dist not below 3f (00AE7960; unordered is below) -&gt; <see
    /// cref="SteerToWaypoint"/> and return. Size above 1 -&gt; the front popped and on while any is left. Else (the last
    /// one reached): 00784F20 (<see cref="RequestStand"/>); +0x2F8 &amp;= 0xFFFC; dot = (+0x350 * p[9] + +0x340 * p[5])
    /// + +0x330 * p[1] stored; |dot| below the double 0.0436193011701107 (00B04758; unordered too) -&gt; +0x2F8 &amp;=
    /// 0xFFF3, the front popped while the list is not empty, return; dot below 0 (or unordered) -&gt; +0x2F8 = (+0x2F8
    /// &amp; 0xFFF3) | 4, else | 8; +0x2FC = |dot|.</summary>
    public unsafe void FollowWaypoints()
    {
        while (Way318.Count != 0)
        {
            float* p = Way318.First->Value.At;
            float dx = p[3] - F330[3];
            float dy = p[7] - F330[7];
            float dz = p[11] - F330[11];
            float sq = dz * dz + dy * dy + dx * dx;
            float dist = (float)Math.Sqrt(sq);
            if (!(dist < 3f) && !float.IsNaN(dist))
            {
                SteerToWaypoint(p, dx, dy, dz, dist);
                return;
            }
            if ((uint)Way318.Count <= 1)
            {
                RequestStand();
                uint f = (uint)F2F8 & 0xFFFC;
                F2F8 = (int)f;
                float dot = F330[8] * p[9] + F330[4] * p[5] + F330[0] * p[1];
                float ad = Math.Abs(dot);
                if (!((double)ad >= 0.0436193011701107))
                {
                    F2F8 = (int)(f & 0xFFF3);
                    if (Way318.Count == 0) return;
                    PopWaypoint();
                    return;
                }
                F2F8 = (int)((f & 0xFFF3) | (dot >= 0f ? 8u : 4u));
                F2FC = ad;
                return;
            }
            PopWaypoint();
        }
    }

    /// <summary>00788900's steering toward the front waypoint p (raw 00788AE2..00788DAB): sq = (dz*dz + dy*dy) +
    /// dx*dx stored; not 0 (TEST AH,0x40: equal or unordered keeps d) -&gt; r = 00447C40(sq) stored, n = (r * dx,
    /// dy * r, dz * r). side = (nz * +0x354 + ny * +0x344) + +0x334 * nx stored; fwd = (+0x350 * nz + +0x340 * ny) +
    /// +0x330 * nx. Behind (fwd not above 0, (+0x350 * p[8] + +0x340 * p[4]) + +0x330 * p[0] not below 0 and dist not
    /// above 10f (00AEA8A8)): |side| below the double 0.5 (00AE8728; unordered too) -&gt; bit 1 set: dist not below
    /// 10f -&gt; a full turn (+0x2FC = 1f), else 00784F20 inline and +0x2F8 = (+0x2F8 &amp; 0xFFFC) | 2; bit 1 clear:
    /// +0x2F8 |= 2. Then side below 0 (or unordered) -&gt; bit 4, else bit 8 (+0x2F8 &amp; 0xFFF3), +0x2FC = 1f on a
    /// full turn, else |side|. Ahead: |side| below 0.5 -&gt; bit 2 set: 00784F20 inline and +0x2F8 &amp;= 0xFFFC;
    /// +0x2F8 |= 1; then side below 0 (or unordered) -&gt; bit 8, else bit 4, +0x2FC = |side|.</summary>
    private unsafe void SteerToWaypoint(float* p, float dx, float dy, float dz, float dist)
    {
        float sq = dz * dz + dy * dy + dx * dx;
        float nx = dx, ny = dy, nz = dz;
        if (!X87Equal(sq, 0f))
        {
            float r = EnbCollisionMath.InvSqrt(sq);
            nx = r * dx;
            ny = dy * r;
            nz = dz * r;
        }
        float side = nz * F330[9] + ny * F330[5] + F330[1] * nx;
        float fwd = F330[8] * nz + F330[4] * ny + F330[0] * nx;
        bool behind = !(fwd > 0f);
        if (behind)
        {
            float q = F330[8] * p[8] + F330[4] * p[4] + F330[0] * p[0];
            behind = q >= 0f && !(dist > 10f);
        }
        float ad = Math.Abs(side);
        if (behind)
        {
            bool full = false;
            if (!((double)ad >= 0.5))
            {
                uint f = (uint)F2F8;
                if ((f & 1) != 0)
                {
                    if (!(dist < 10f)) full = true;
                    else
                    {
                        RequestStand();
                        F2F8 = (int)((f & 0xFFFC) | 2);
                    }
                }
                else F2F8 = (int)(f | 2);
            }
            uint bit = side >= 0f ? 8u : 4u;
            F2FC = full ? 1f : ad;
            F2F8 = (int)(((uint)F2F8 & 0xFFF3) | bit);
            return;
        }
        if (!((double)ad >= 0.5))
        {
            uint f = (uint)F2F8;
            if ((f & 2) != 0)
            {
                RequestStand();
                f &= 0xFFFC;
            }
            F2F8 = (int)(f | 1);
        }
        F2F8 = (int)(((uint)F2F8 & 0xFFF3) | (side >= 0f ? 4u : 8u));
        F2FC = ad;
    }

    /// <summary>007897D0 (fastcall), in the asm order: +0x380 0 -&gt; nothing. +0x370 set with +0x374 null -&gt;
    /// +0x370 vt+0xA0 (Set_Animation), vt+0x38 (Remove), released, +0x370 = 0. +0x370 and +0x374 set: +0x37C =
    /// +0x37C - FILD qword (00BFAE3C - 00BFAE40) * 0.001f (00AEDC40); +0x37C not above +0x378 -&gt; +0x378 = -100f
    /// (0xC2C80000), +0x380 2 or 4 -&gt; +0x2BC / +0x2B8 vt+0x184(0), else vt+0x184(1); +0x37C above 0 -&gt;
    /// return; else +0x370 as above. Then +0x374 released and 0; +0x380 = 0, +0x378 = -100f, +0x37C = 0.</summary>
    public void UpdateTimedSwap()
    {
        if (F380 == 0) return;
        if (F370 is not null)
        {
            if (F374 is not null)
            {
                var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
                F37C = F37C - (float)((double)(dx8.TextureClock - dx8.PreviousTextureClock) * 0.001f);
                if (!(F37C > F378))
                {
                    F378 = -100f;
                    bool hide = F380 != 2 && F380 != 4;
                    F2BC?.SetHidden(hide);
                    F2B8?.SetHidden(hide);
                }
                if (F37C > 0f) return;
            }
            DropSwapObject();
        }
        if (F374 is not null)
        {
            F374.ReleaseRef();
            F374 = null;
        }
        F380 = 0;
        F378 = -100f;
        F37C = 0f;
    }

    /// <summary>007897D0's +0x370 release: vt+0xA0, vt+0x38, the inline release, +0x370 = 0.</summary>
    private void DropSwapObject()
    {
        ((EnbRenderObjClass)F370!).SetAnimation();
        ((EnbRenderObjClass)F370!).RemoveFromScene();
        F370?.ReleaseRef();
        F370 = null;
    }
}
