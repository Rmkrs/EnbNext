using System.Text.Json;

namespace EnbNext.Net7.Tests;

internal enum EnbWireDirection
{
    Inbound,
    Outbound,
}

internal enum EnbWireTransport
{
    Tcp,
    Udp,
}

/// <summary>One frame of a session that the Next before the ported client recorded, as it was on the wire.</summary>
internal sealed record EnbWireFrame(long Index, long ElapsedMicroseconds, DateTimeOffset TimestampUtc, EnbWireDirection Direction, EnbWireTransport Transport, string Channel, string LocalEndPoint, string RemoteEndPoint, byte[] WireBytes);

/// <summary>Reads those recordings (*.enbcap.jsonl): the frames in their order; the marks between them are left out.</summary>
internal static class EnbWireFile
{
    public static IReadOnlyList<EnbWireFrame> ReadFrames(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var frames = new List<EnbWireFrame>();

        foreach (string line in File.ReadLines(EnbNext.Installation.EnbPathCase.Resolve(path)))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            using JsonDocument document = JsonDocument.Parse(line);
            JsonElement root = document.RootElement;
            if (!root.TryGetProperty("type", out JsonElement type) || type.GetString() != "frame")
                continue;

            string directionText = root.GetProperty("direction").GetString()
                ?? throw new InvalidDataException("Capture frame direction is missing.");
            string transportText = root.GetProperty("transport").GetString()
                ?? throw new InvalidDataException("Capture frame transport is missing.");
            string wireBase64 = root.GetProperty("wireBase64").GetString()
                ?? throw new InvalidDataException("Capture frame wire bytes are missing.");

            frames.Add(new EnbWireFrame(
                root.GetProperty("index").GetInt64(),
                root.GetProperty("elapsedMicroseconds").GetInt64(),
                root.GetProperty("timestampUtc").GetDateTimeOffset(),
                ParseDirection(directionText),
                ParseTransport(transportText),
                root.GetProperty("channel").GetString() ?? string.Empty,
                root.GetProperty("localEndPoint").GetString() ?? string.Empty,
                root.GetProperty("remoteEndPoint").GetString() ?? string.Empty,
                Convert.FromBase64String(wireBase64)));
        }

        frames.Sort(static (left, right) => left.Index.CompareTo(right.Index));
        return frames;
    }

    private static EnbWireDirection ParseDirection(string value)
        => value switch
        {
            "in" => EnbWireDirection.Inbound,
            "out" => EnbWireDirection.Outbound,
            _ => throw new InvalidDataException($"Unknown capture direction '{value}'."),
        };

    private static EnbWireTransport ParseTransport(string value)
        => value switch
        {
            "tcp" => EnbWireTransport.Tcp,
            "udp" => EnbWireTransport.Udp,
            _ => throw new InvalidDataException($"Unknown capture transport '{value}'."),
        };
}
