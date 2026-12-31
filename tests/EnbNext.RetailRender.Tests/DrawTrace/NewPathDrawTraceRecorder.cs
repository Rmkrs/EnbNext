using System.Numerics;
using EnbNext.DrawTrace;

namespace EnbNext.RetailRender.Tests.DrawTrace;

/// <summary>Records the walled renderer's draws as a golden draw trace, in its own mapping. Before Flush it takes the
/// queued tasks in drain order (FVF groups and containers in list order, per pass the frame list from its drain end, per
/// category the tasks from the head); after Flush it pairs them one to one with the device's DrawIndexedPrimitive calls,
/// checking each call's start index against its task's range record. It holds only the frame it is writing.</summary>
internal sealed class NewPathDrawTraceRecorder(RecordingDX8Device device, EnbMeshRenderer renderer)
{
    private static readonly string[] BlendNames = ["?", "ZERO", "ONE", "SRCCOLOR", "INVSRCCOLOR", "SRCALPHA", "INVSRCALPHA"];
    private static readonly uint[] DestBlendTable = [1, 2, 3, 4, 5, 6, 0, 0]; // 00C01100
    private static readonly uint[] SrcBlendTable = [1, 2, 5, 6];              // 00C01148

    private readonly List<DrawTraceFrame> _frames = [];
    private readonly Dictionary<EnbMeshClass, ulong> _identities = [];
    private List<DrawTraceObject>? _objects;
    private int _frame;

    public void BeginFrame(int number) { _frame = number; _objects = []; }

    public void Object(EnbMeshClass mesh, ulong identity)
    {
        _identities[mesh] = identity;
        _objects!.Add(new DrawTraceObject(identity, "scene-object", !mesh.IsNotHiddenAtAll(), null));
    }

    /// <summary>Takes the queued tasks in drain order, flushes, and pairs the draws.</summary>
    public void Flush()
    {
        var tasks = new List<(RangeView, EnbMeshClass)>();
        foreach (var group in renderer.FvfGroups.Items())
            foreach (var container in group)
            {
                if (!container.HasWork) continue;
                for (int pass = 0; pass < container.PassCount; pass++)
                    foreach (var category in container.Frame(pass).Items())
                        for (var task = category.TaskHead; task is not null; task = task.After()) tasks.Add((task.Range(), task.Mesh!));
            }
        int first = device.Calls.Count;
        RetailCallerFlush.Flush(renderer);
        var draws = device.Calls.Skip(first).Where(call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).ToList();
        Assert.Equal(tasks.Count, draws.Count);
        var records = new List<DrawTraceRecord>();
        for (int i = 0; i < tasks.Count; i++)
        {
            var (record, mesh) = tasks[i];
            Assert.Equal(record.IndexStart, int.Parse(draws[i].Split(' ')[4], System.Globalization.CultureInfo.InvariantCulture));
            var model = mesh.Model!;
            var m = mesh.Transform;
            records.Add(new DrawTraceRecord(
                i, 1, null, Blend(record.Category.Shader), "Immediate", model.SortLevel, _identities[mesh], null, model.Name, null, null,
                null, record.Category.Pass, model.Ranges().Items().IndexOf(record), null, !mesh.IsNotHiddenAtAll(),
                [m.M11, m.M21, m.M31, 0f, m.M12, m.M22, m.M32, 0f, m.M13, m.M23, m.M33, 0f, m.M14, m.M24, m.M34, 1f]));
        }
        _frames.Add(new DrawTraceFrame(_frame, _objects!, records));
        _objects = null;
    }

    /// <summary>The blend 0093B510 writes for a packed shader: "Opaque" for src ONE / dst ZERO with colour write.</summary>
    private static string Blend(uint shader)
    {
        uint src, dst;
        if ((shader & 0x10) == 0) { src = 1; dst = 2; }
        else { src = SrcBlendTable[(shader >> 14) & 3]; dst = DestBlendTable[(shader >> 5) & 7]; }
        return src == 2 && dst == 1 ? "Opaque" : $"{BlendNames[src]}/{BlendNames[dst]}";
    }

    public DrawTraceFile Result(string scene) => new(scene, [.. _frames]);

    /// <summary>The 3x4 transform of a D3D world matrix (rows into columns), as SetTransform stores it.</summary>
    public static EnbMatrix3D FromD3D(in Matrix4x4 w)
        => new()
        {
            M11 = w.M11, M12 = w.M21, M13 = w.M31, M14 = w.M41,
            M21 = w.M12, M22 = w.M22, M23 = w.M32, M24 = w.M42,
            M31 = w.M13, M32 = w.M23, M33 = w.M33, M34 = w.M43,
        };
}
