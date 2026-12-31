using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A marker the hover resolver 007B7880 considers (source "app/client/mouse..."): vt+0 its object, +8 / +0xC its
/// screen point, vt+0x14(out) its render object with a reference added (null: none).</summary>
public interface IEnbHoverMarker
{
    /// <summary>vt+0: the object of the client it stands for.</summary>
    EnbClientGameObject? GetObject();
    /// <summary>+8</summary>
    float ScreenX { get; }
    /// <summary>+0xC</summary>
    float ScreenY { get; }
    /// <summary>vt+0x14(out): the render object, its reference count raised (the caller releases it).</summary>
    EnbRenderObjClass? GetRenderObject();
    /// <summary>Not in the original client: its icon is seen, and can be pointed at.</summary>
    bool HasIcon => true;
}

/// <summary>The star map hover resolver 007B7880 works on: +0 the object under the pointer in the last frame, +4 the best one of this frame, +8 the layer
/// (its +0x20 camera, here <see cref="LayerCamera"/>), +0x2C / +0x30 the pointer, +0x34 / +0x38 the marker half extents,
/// +0x3C the best kind, +0x40 the best score, +0x44 the kind of the object under the pointer. In retail 0x48 bytes on the stack of the
/// radar system's frame (007BCA70), which hands it to the gutter and to the star map.</summary>
public sealed class EnbStarMapHoverResolver
{
    /// <summary>+0</summary>
    public EnbClientGameObject? Current;
    /// <summary>+4</summary>
    public EnbClientGameObject? Best;
    /// <summary>+8 +0x20: the layer's camera.</summary>
    public EnbCameraClass? LayerCamera;
    /// <summary>+0x2C</summary>
    public float X;
    /// <summary>+0x30</summary>
    public float Y;
    /// <summary>+0x34</summary>
    public float HalfWidth;
    /// <summary>+0x38</summary>
    public float HalfHeight;
    /// <summary>+0x3C</summary>
    public int BestKind;
    /// <summary>+0x40</summary>
    public float BestScore;
    /// <summary>+0x44</summary>
    public int CurrentKind;

    /// <summary>007B77C0(object) (RET 4; raw): what was under the pointer; nothing found yet.</summary>
    public void Reset(EnbClientGameObject? current)
    {
        (Current, Best, LayerCamera) = (current, null, null);
        (X, Y, HalfWidth, HalfHeight) = (0f, 0f, 0f, 0f);
        (BestKind, CurrentKind, BestScore) = (0, 0, float.MaxValue);
    }

    /// <summary>007B7810(x, y, width, height, layer) (RET 0x14; raw): where the pointer is in the picture that is looked at now, and how large an icon is there. What was found in another stays, but any
    /// other is better now.</summary>
    public void Begin(Vector2 place, float width, float height, EnbCameraClass? layerCamera)
    {
        (X, Y) = (place.X, place.Y);
        (HalfWidth, HalfHeight) = (width * 0.5f, height * 0.5f);
        LayerCamera = layerCamera;
        (BestKind, BestScore) = (0, float.MaxValue);
    }

    /// <summary>ReportFailIfTriggered 00402C3E(message, file, line).</summary>
    public static Action<uint, uint, int>? ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;

    /// <summary>StarMapHoverResolverConsiderMarker 007B7880(marker, p, r3, r4) (thiscall, RET 0x10; thunk 00408CD8). No marker:
    /// ReportFailIfTriggered(00B9EE08, 00B9EE10, 0x42) and nothing else. id = vt+0; adx = |+8 - X|, ady = |+0xC - Y| (FABS,
    /// stored); score 0, kind 0. adx not above HalfWidth and ady not above HalfHeight (unordered counts as not above): score =
    /// ady + adx, kind 3. Else with p.z below 0 (or unordered): d2 = dx*dx + dy*dy of p - (X, Y); r4*r4 not below d2 (ordered)
    /// -> score d2, kind 1; the render object (vt+0x14); with one and r3*r3 not below d2 (ordered): a 0x24 intersection on the
    /// stack (vtable 00AEA8A0, its vectors the statics C07498 / C07478 and the normal C07488, byte +0x19 clear) and 009671B0(X,
    /// Y, the layer, the object, a stack result) not null -> score -p.z, kind 2; the object released (+4 - 1, vt+0 at 0). Then
    /// its object equal to +0: +0x44 = kind. Else a kind not 0 above +0x3C (signed), or equal to it with score below +0x40
    /// (FCOMP, TEST AH,0x1: unordered too): +4 = object, +0x40 = score, +0x3C = kind.</summary>
    public void ConsiderMarker(IEnbHoverMarker? marker, Vector3 p, float r3, float r4)
    {
        if (marker is null)
        {
            ReportFailIfTriggered?.Invoke(0x00B9EE08, 0x00B9EE10, 0x42);
            return;
        }
        var obj04 = marker.GetObject();
        float ady = MathF.Abs(marker.ScreenY - Y);
        float adx = MathF.Abs(marker.ScreenX - X);
        int kind = 0;
        float score = 0f;
        if (marker.HasIcon && !(adx > HalfWidth) && !(ady > HalfHeight))
        {
            score = ady + adx;
            kind = 3;
        }
        else if (!(p.Z >= 0f))
        {
            float dy = p.Y - Y;
            float dx = p.X - X;
            float d2 = dx * dx + dy * dy;
            if (r4 * r4 >= d2)
            {
                score = d2;
                kind = 1;
            }
            var obj = marker.GetRenderObject();
            if (obj is not null)
            {
                if (r3 * r3 >= d2)
                {
                    var camera = LayerCamera!;
                    // Both on 007B7880's stack: value-type locals.
                    var test = new EnbIntersectionClass { IntersectionNormal = Vector3.Zero };
                    var hit = new EnbIntersectionResultClass();
                    if (test.IntersectScreenPointHierarchy(X, Y, camera, obj, ref hit) is not null)
                    {
                        score = -p.Z;
                        kind = 2;
                    }
                }
                obj.ReleaseRef();
            }
        }
        if (obj04 == Current)
        {
            CurrentKind = kind;
            return;
        }
        if (kind == 0) return;
        bool above = kind > BestKind;
        bool closer = kind == BestKind && !(score >= BestScore);
        if (above || closer)
        {
            Best = obj04;
            BestScore = score;
            BestKind = kind;
        }
    }
}
