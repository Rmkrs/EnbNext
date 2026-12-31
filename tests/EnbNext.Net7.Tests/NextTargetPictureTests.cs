using System.Numerics;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>In Next's own frame the picture of the target fills its frame with what is seen of it; on the glass of the scanner it stays as in retail.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextTargetPictureTests
{
    private const int Id = 200000;

    private static void Packet(EnbSClient client, short opcode, EnbPacketTestFrame body)
    {
        var packet = body.Make(opcode);
        Assert.True(packet->Vt->ProcessPacket(packet, client));
        EnbPacket.Delete(packet);
    }

    private static void Turn(EnbSClient client, Vector3 at, Quaternion q) => Packet(client, 0x40, new EnbPacketTestFrame().Int(Id).Float(at.X, at.Y, at.Z, q.X, q.Y, q.Z, q.W));

    private static void State(EnbSClient client, int state) => Packet(client, 0x30, new EnbPacketTestFrame().Int(Id, state));

    private static void With(int type, short asset, Action<EnbInstalledInterfaceRig, EnbSClient, EnbScannerWindow, EnbTargetSceneMonitor, EnbClientGameObject> body)
    {
        using var around = new EnbSClientSequenceTests();
        NextClassicAutopilotTests.InSpace((rig, client, cockpit, _) =>
        {
            Packet(client, 0x04, new EnbPacketTestFrame().Int(Id).Float(1f).Short(asset).Byte((byte)type).Float(0f, 0f, 0f));
            Turn(client, new(30000f, 9000f, 5000f), Quaternion.Identity);
            var scanner = cockpit.ScannerD4!;
            body(rig, client, scanner, scanner.Monitors.ToArray().OfType<EnbTargetSceneMonitor>().Single(), client.FindClientObjectByObjectId(Id)!);
            scanner.SetTarget(null);
        });
    }

    // The corners of all solid triangles that are shown, in the world; or of all, for a thing that has none.
    private static void Corners(EnbRenderObjClass part, List<Vector3> to, bool all = false)
    {
        if (part is EnbMeshClass { Model: { } model })
        {
            part.ValidateTransform();
            var at = part.Transform;
            Span<Vector3> places = model.Positions;
            Span<ushort> corners = model.PolygonIndices;
            for (int i = 0; i < model.PolygonCount * 3; i++)
                if (all || (model.CurrentMaterial.GetShader(i / 3, 0) >> 5 & 7) == 0) to.Add(at.RotateVector(places[corners[i]]) + new Vector3(at.M14, at.M24, at.M34));
        }

        for (int i = 0; i < part.GetNumSubObjects(); i++)
        {
            var next = part.GetSubObject(i);
            if (next is not null && next.IsNotHiddenAtAll()) Corners(next, to, all);
            next?.ReleaseRef();
        }
    }

    // How far they reach in the picture: 1 is its edge.
    private static float Reach(EnbTargetSceneMonitor picture, EnbClientGameObject thing)
    {
        var all = new List<Vector3>();
        Corners(thing.RenderObject!, all);
        if (all.Count == 0) Corners(thing.RenderObject!, all, true);
        Assert.NotEmpty(all);
        var at = picture.Camera08.Transform;
        float most = 0f;
        foreach (var corner in all)
        {
            var way = corner - new Vector3(at.M14, at.M24, at.M34);
            float x = at.M11 * way.X + at.M21 * way.Y + at.M31 * way.Z, y = at.M12 * way.X + at.M22 * way.Y + at.M32 * way.Z, z = -(at.M13 * way.X + at.M23 * way.Y + at.M33 * way.Z);
            Assert.True(z > picture.Camera08.ZNear && z < picture.Camera08.ZFar, $"{z} is not between {picture.Camera08.ZNear} and {picture.Camera08.ZFar}");
            most = MathF.Max(most, MathF.Max(MathF.Abs(x), MathF.Abs(y)) / z * 2f);
        }

        return most;
    }

    private static float Way(EnbTargetSceneMonitor picture, EnbClientGameObject thing) => Vector3.Distance(EnbTargetMonitor.PlaceOf(picture.Camera08), EnbTargetMonitor.PlaceOf(thing.RenderObject!));

    /// <summary>The gates as they stand there (state 1), a station, a planet, a monster, an asteroid: seen from any side they reach near the edge and never over it, and the camera stays as near while they turn. Akeron's Gate (1461) was 16 of 102 pixels.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(11, 1461, true)]
    [InlineData(11, 48, true)]
    [InlineData(11, 1462, true)]
    [InlineData(11, 1463, true)]
    [InlineData(12, 380, false)]
    [InlineData(0, 14, false)]
    [InlineData(38, 1822, false)]
    [InlineData(1, 1615, false)]
    [InlineData(37, 2052, false)] // stands beside the middle of its model
    public void ItFillsItsFrameFromAnySide(int type, short asset, bool rests) => With(type, asset, (rig, client, scanner, picture, thing) =>
    {
        if (rests) State(client, 1);
        // It is turned already when it is chosen.
        Turn(client, new(30000f, 9000f, 5000f), Quaternion.CreateFromYawPitchRoll(2f, 1f, 0.5f));
        EnbSClientSequenceTests.Run(client, rig, 20);
        scanner.SetUnseen(true);
        scanner.SetTarget(thing);
        float best = 0f, first = 0f;
        for (int i = 0; i < 8; i++)
        {
            Turn(client, new(30000f, 9000f, 5000f), Quaternion.CreateFromYawPitchRoll(i * 0.8f, i * 0.5f, i * 0.3f));
            EnbSClientSequenceTests.Run(client, rig, 20);
            float reach = Reach(picture, thing);
            Assert.True(EnbSeenBounds.Measure(thing.RenderObject!, out var ball));
            float way = Vector3.Distance(EnbTargetMonitor.PlaceOf(picture.Camera08), picture.Proxy54.Transform.RotateVector(ball.Center) + EnbTargetMonitor.PlaceOf(picture.Proxy54));
            Assert.True(reach <= 1f, $"turn {i}: {reach}");
            best = MathF.Max(best, reach);
            if (i == 0) first = way;
            Assert.InRange(way / first, 0.97f, 1.03f);
        }

        Assert.True(best > 0.7f, $"best {best} turn 9");
    });

    /// <summary>On the glass it is as in retail: 1.8 of the radii of the model's own sphere before it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnTheGlassItIsAsInRetail() => With(11, 1461, (rig, client, scanner, picture, thing) =>
    {
        State(client, 1);
        EnbSClientSequenceTests.Run(client, rig, 20);
        scanner.SetTarget(thing);
        EnbSClientSequenceTests.Run(client, rig, 5);
        var sphere = picture.Proxy54.GetBoundingSphere();
        Assert.Equal(sphere.Radius * 1.8f, Vector3.Distance(EnbTargetMonitor.PlaceOf(picture.Camera08), sphere.Center), sphere.Radius * 1e-3f);
        Assert.True(Reach(picture, thing) < 0.3f);
    });

    /// <summary>A gate that opens gets five times as wide: the camera goes back softly with it, and everything is in the picture again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheCameraFollowsAGateThatOpens() => With(11, 1461, (rig, client, scanner, picture, thing) =>
    {
        State(client, 1);
        EnbSClientSequenceTests.Run(client, rig, 20);
        scanner.SetUnseen(true);
        scanner.SetTarget(thing);
        EnbSClientSequenceTests.Run(client, rig, 5);
        float before = Way(picture, thing), way = before;
        State(client, 2);
        for (int i = 0; i < 1200; i++)
        {
            EnbSClientSequenceTests.Run(client, rig, 1);
            float now = Way(picture, thing);
            Assert.InRange(now / way, 0.75f, 1.33f);
            way = now;
        }

        Assert.True(way > 2f * before, $"{before} {way}");
        Assert.True(Reach(picture, thing) <= 1.02f, $"{Reach(picture, thing)}");
    });

    /// <summary>The head of a comet is small in its glow: the camera stays so far away that the glow is not all there is.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheGlowHasItsRoom() => With(37, 64, (rig, client, scanner, picture, thing) =>
    {
        Assert.True(EnbSeenBounds.Measure(thing.RenderObject!, out var ball));
        var corners = new List<Vector3>();
        Corners(thing.RenderObject!, corners);
        var middle = corners.Aggregate(Vector3.Zero, static (a, b) => a + b) / corners.Count;
        Assert.True(ball.Radius > 1.4f * corners.Max(c => Vector3.Distance(c, middle)), $"{ball.Radius} {corners.Max(c => Vector3.Distance(c, middle))}");
    });

    /// <summary>What has no triangle (a line), and what moves on bones (a manta, a vulture: their sphere has room for their wings), has the sphere of its model, as before.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(38, 1000)]
    [InlineData(0, 323)]
    [InlineData(0, 160)]
    public void OthersHaveTheirSphere(int type, short asset) => With(type, asset, (rig, client, scanner, picture, thing) =>
    {
        Assert.False(EnbSeenBounds.Measure(thing.RenderObject!, out _));
        scanner.SetUnseen(true);
        scanner.SetTarget(thing);
        EnbSClientSequenceTests.Run(client, rig, 3);
        var sphere = picture.Proxy54.GetBoundingSphere();
        Assert.Equal(sphere.Radius * 1.8f, Vector3.Distance(EnbTargetMonitor.PlaceOf(picture.Camera08), sphere.Center), sphere.Radius * 1e-2f);
    });
}
