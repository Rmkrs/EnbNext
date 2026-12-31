using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the ball round what is really seen of a thing, for the picture in Next's own frame of the target. The sphere of a model takes in everything in it, also what is hardly seen: the
/// wide glow round a gate, or its light, a single triangle; the gate itself is a smudge in the middle then. What shines through is added to the picture and fades to its edges, so the ball is that of the solid triangles,
/// or most of that of the glow when that is more; a thing that has none (rings) has that of all. It stands in the thing's own space: it does not change while that turns.</summary>
internal static class EnbSeenBounds
{
    /// <summary>D3DBLEND_ZERO: nothing of what is behind it is seen.</summary>
    private const uint BehindMask = 7;
    private const int BehindShift = 5;

    /// <summary>So much of the glow has its light: a small thing in a large one (an accelerator that is open, the head of a comet) is seen in it, not blinded by it.</summary>
    private const float GlowPart = 0.75f;

    [ThreadStatic] private static List<Vector3>? t_solid, t_other;

    /// <summary>In the thing's own space. False when it has no triangle that is shown (particles, a line), and for what moves on bones: the sphere of a creature has room for all it does, and fits it.</summary>
    public static bool Measure(EnbRenderObjClass thing, out EnbSphereClass ball)
    {
        var solid = t_solid ??= [];
        var other = t_other ??= [];
        solid.Clear();
        other.Clear();
        // It may be hidden itself for the moment; the picture shows it all the same.
        if (!Add(thing, solid, other))
        {
            ball = default;
            return false;
        }

        ball = Ball(CollectionsMarshal.AsSpan(solid));
        var glow = Ball(CollectionsMarshal.AsSpan(other));
        if (solid.Count == 0) ball = glow;
        else ball.Radius = MathF.Max(ball.Radius, glow.Radius * GlowPart);
        thing.ValidateTransform();
        ref readonly var at = ref thing.Transform;
        var way = ball.Center - new Vector3(at.M14, at.M24, at.M34);
        // Back by the turned-round matrix: it only turns and moves.
        ball.Center = new(at.M11 * way.X + at.M21 * way.Y + at.M31 * way.Z, at.M12 * way.X + at.M22 * way.Y + at.M32 * way.Z, at.M13 * way.X + at.M23 * way.Y + at.M33 * way.Z);
        return ball.Radius > 0f && float.IsFinite(ball.Radius);
    }

    // False: it hangs on bones.
    private static bool Add(EnbRenderObjClass part, List<Vector3> solid, List<Vector3> other)
    {
        if (part is EnbMeshClass { Model: { } model } mesh)
        {
            if ((model.Bits & EnbMeshModelBits.Skin) != 0) return false;
            Add(mesh, model, solid, other);
        }

        int count = part.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var next = part.GetSubObject(i);
            bool still = next is null || !next.IsNotHiddenAtAll() || Add(next, solid, other);
            next?.ReleaseRef();
            if (!still) return false;
        }

        return true;
    }

    private static void Add(EnbMeshClass mesh, EnbMeshModelClass model, List<Vector3> solid, List<Vector3> other)
    {
        Span<Vector3> places = model.Positions;
        Span<ushort> corners = model.PolygonIndices;
        mesh.ValidateTransform();
        var at = mesh.Transform;
        var move = new Vector3(at.M14, at.M24, at.M34);
        if (model.CurrentMaterial.PolygonShaders[0].IsNull)
        {
            // One for all of it, as nearly always: each corner once.
            var to = IsSolid(model.CurrentMaterial.Shaders[0]) ? solid : other;
            foreach (var place in places) to.Add(at.RotateVector(place) + move);
            return;
        }

        for (int i = 0; i < model.PolygonCount; i++)
        {
            var to = IsSolid(model.CurrentMaterial.GetShader(i, 0)) ? solid : other;
            for (int k = 0; k < 3; k++) to.Add(at.RotateVector(places[corners[i * 3 + k]]) + move);
        }
    }

    private static bool IsSolid(uint shader) => (shader >> BehindShift & BehindMask) == 0;

    // From the middle of the box towards the farthest one, each time a smaller step: near the smallest ball there is.
    private static EnbSphereClass Ball(ReadOnlySpan<Vector3> places)
    {
        if (places.IsEmpty) return default;
        Vector3 least = places[0], most = places[0];
        foreach (var place in places)
        {
            least = Vector3.Min(least, place);
            most = Vector3.Max(most, place);
        }

        var center = (least + most) * 0.5f;
        var best = new EnbSphereClass { Center = center, Radius = float.MaxValue };
        for (int step = 2; step < 14; step++)
        {
            var far = places[0];
            float distance = 0f;
            foreach (var place in places)
            {
                float d = Vector3.DistanceSquared(place, center);
                if (!(d > distance)) continue;
                (far, distance) = (place, d);
            }

            distance = MathF.Sqrt(distance);
            if (distance < best.Radius) best = new EnbSphereClass { Center = center, Radius = distance };
            center += (far - center) / step * 0.5f;
        }

        return best;
    }
}
