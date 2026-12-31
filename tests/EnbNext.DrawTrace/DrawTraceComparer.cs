namespace EnbNext.DrawTrace;

/// <summary>The first difference between two traces: strings and integers exactly, World within a tolerance (an
/// x87/SSE last-bit drift does not fail a golden).</summary>
public static class DrawTraceComparer
{
    public static string? FirstDifference(DrawTraceFile expected, DrawTraceFile actual, float tolerance = 1e-4f)
    {
        if (expected.Scene != actual.Scene) return $"scene: expected '{expected.Scene}', actual '{actual.Scene}'";
        for (int f = 0; f < Math.Max(expected.Frames.Count, actual.Frames.Count); f++)
        {
            if (f >= expected.Frames.Count) return $"frame {actual.Frames[f].Number}: not expected";
            if (f >= actual.Frames.Count) return $"frame {expected.Frames[f].Number}: missing";
            var e = expected.Frames[f]; var a = actual.Frames[f];
            if (e.Number != a.Number) return $"frame index {f}: expected frame {e.Number}, actual {a.Number}";
            for (int o = 0; o < Math.Max(e.Objects.Count, a.Objects.Count); o++)
            {
                if (o >= e.Objects.Count) return $"frame {e.Number} object {o}: not expected ({a.Objects[o].RenderIdentity:X})";
                if (o >= a.Objects.Count) return $"frame {e.Number} object {o}: missing ({e.Objects[o].RenderIdentity:X})";
                var eo = e.Objects[o]; var ao = a.Objects[o];
                if (eo.RenderIdentity != ao.RenderIdentity) return Field(e.Number, $"object {o}", "RenderIdentity", eo.RenderIdentity.ToString("X"), ao.RenderIdentity.ToString("X"));
                if (eo.Kind != ao.Kind) return Field(e.Number, $"object {o}", "Kind", eo.Kind, ao.Kind);
                if (eo.Hidden != ao.Hidden) return Field(e.Number, $"object {o}", "Hidden", eo.Hidden, ao.Hidden);
                if (eo.Lod != ao.Lod) return Field(e.Number, $"object {o}", "Lod", eo.Lod, ao.Lod);
            }
            for (int d = 0; d < Math.Max(e.Draws.Count, a.Draws.Count); d++)
            {
                if (d >= e.Draws.Count) return $"frame {e.Number} draw {d}: not expected ({a.Draws[d].MeshName})";
                if (d >= a.Draws.Count) return $"frame {e.Number} draw {d}: missing ({e.Draws[d].MeshName})";
                if (DrawDifference(e.Number, e.Draws[d], a.Draws[d], tolerance) is { } difference) return difference;
            }
        }
        return null;
    }

    private static string? DrawDifference(int frame, DrawTraceRecord e, DrawTraceRecord a, float tolerance)
    {
        string at = $"draw {e.Ordinal}";
        if (e.Ordinal != a.Ordinal) return Field(frame, at, "Ordinal", e.Ordinal, a.Ordinal);
        if (e.Layer != a.Layer) return Field(frame, at, "Layer", e.Layer, a.Layer);
        if (e.Pass != a.Pass) return Field(frame, at, "Pass", e.Pass, a.Pass);
        if (e.Blend != a.Blend) return Field(frame, at, "Blend", e.Blend, a.Blend);
        if (e.SortDisposition != a.SortDisposition) return Field(frame, at, "SortDisposition", e.SortDisposition, a.SortDisposition);
        if (e.SortLevel != a.SortLevel) return Field(frame, at, "SortLevel", e.SortLevel, a.SortLevel);
        if (e.RenderIdentity != a.RenderIdentity) return Field(frame, at, "RenderIdentity", e.RenderIdentity.ToString("X"), a.RenderIdentity.ToString("X"));
        if (e.MeshName != a.MeshName) return Field(frame, at, "MeshName", e.MeshName, a.MeshName);
        if (e.RenderObjectName != a.RenderObjectName) return Field(frame, at, "RenderObjectName", e.RenderObjectName, a.RenderObjectName);
        if (e.HierarchyName != a.HierarchyName) return Field(frame, at, "HierarchyName", e.HierarchyName, a.HierarchyName);
        if (e.PivotIndex != a.PivotIndex) return Field(frame, at, "PivotIndex", e.PivotIndex, a.PivotIndex);
        if (e.InstancePath != a.InstancePath) return Field(frame, at, "InstancePath", e.InstancePath, a.InstancePath);
        if (e.MaterialPass != a.MaterialPass) return Field(frame, at, "MaterialPass", e.MaterialPass, a.MaterialPass);
        if (e.BindingOrdinal != a.BindingOrdinal) return Field(frame, at, "BindingOrdinal", e.BindingOrdinal, a.BindingOrdinal);
        if (e.Lod != a.Lod) return Field(frame, at, "Lod", e.Lod, a.Lod);
        if (e.Hidden != a.Hidden) return Field(frame, at, "Hidden", e.Hidden, a.Hidden);
        for (int i = 0; i < 16; i++)
        {
            float x = e.World[i], y = a.World[i];
            if (float.IsNaN(x) ? !float.IsNaN(y) : !(Math.Abs(x - y) <= tolerance))
                return Field(frame, at, $"World[{i}]", x, y);
        }
        return null;
    }

    private static string Field(int frame, string at, string field, object? expected, object? actual)
        => $"frame {frame} {at} {field}: expected '{expected ?? "-"}', actual '{actual ?? "-"}'";
}
