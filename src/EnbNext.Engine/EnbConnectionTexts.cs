using System.Globalization;
using EnbNext.Net7;

namespace EnbNext.Engine;

/// <summary>What the indicator of the connection says.</summary>
internal static class EnbConnectionTexts
{
    /// <summary>Latency below <see cref="GoodLatency"/> is good, below <see cref="FairLatency"/> fair, otherwise poor. A time
    /// request still unanswered after <see cref="SlowAnswer"/> makes it at least fair, after <see cref="LateAnswer"/> poor;
    /// after <see cref="LostAnswer"/> it counts as lost and no longer colours the indicator. The Net7 server sends on a beat
    /// of about 125 ms, so its answer waits up to two beats on top of the network's round trip (110 to 251 ms from Europe);
    /// the limits leave room for that.</summary>
    public const long GoodLatency = 400, FairLatency = 800, SlowAnswer = 2000, LateAnswer = 5000, LostAnswer = 30000;
    /// <summary>An awaited dock, gate, launch or conversation answer this late counts as lost: the tooltip offers a reconnect.</summary>
    public const long StuckAnswer = 20000;

    internal static int Level(Net7ConnectionSample sample)
    {
        int level = sample.LatencyMilliseconds is long latency ? latency < GoodLatency ? 1 : latency < FairLatency ? 2 : 3 : 0;
        if (sample.PendingMilliseconds is long waiting && waiting < LostAnswer)
            level = Math.Max(level, waiting >= LateAnswer ? 3 : waiting >= SlowAnswer ? 2 : level);
        if (sample.Awaited != Net7AwaitedAnswer.None)
            level = Math.Max(level, sample.AwaitedMilliseconds >= LateAnswer ? 3 : sample.AwaitedMilliseconds >= SlowAnswer ? 2 : level);
        return level;
    }

    internal static string ConnectionTip(Net7ConnectionSample? sample, double received, double sent, LivePerformanceSnapshot? performance)
    {
        var text = new System.Text.StringBuilder();
        AppendConnectionTip(text, sample, received, sent, performance);
        return text.ToString();
    }

    internal static void AppendConnectionTip(System.Text.StringBuilder text, Net7ConnectionSample? sample, double received, double sent, LivePerformanceSnapshot? performance)
    {
        var invariant = CultureInfo.InvariantCulture;
        text.Append("Connection\n");
        if (sample is not { } s) text.Append("Not connected\n");
        else
        {
            if (s.LatencyMilliseconds is long latency)
            {
                text.Append("Latency: ").Append(latency).Append(" ms, measured ");
                AppendAgo(text, s.LatencyAgeMilliseconds); text.Append('\n');
            }
            else text.Append("Latency: not measured yet\n");
            if (s.PendingMilliseconds is long waiting)
            {
                if (waiting >= LostAnswer) text.Append("The server did not answer the last measurement\n");
                else if (waiting >= SlowAnswer) { text.Append("Waiting "); AppendSeconds(text, waiting); text.Append(" for the server to answer\n"); }
            }
            if (s.Awaited != Net7AwaitedAnswer.None && s.AwaitedMilliseconds >= SlowAnswer)
            {
                text.Append("Waiting "); AppendSeconds(text, s.AwaitedMilliseconds); text.Append(" for the server to ").Append(Awaiting(s.Awaited)).Append('\n');
                if (s.ServerAnswersWhileAwaiting == true)
                {
                    text.Append("The server still answers");
                    if (s.LatencyMilliseconds is long answered) text.Append(" (latency ").Append(answered).Append(" ms)");
                    text.Append(",\nso the delay is on the server's side\n");
                }
                else if (s.ServerAnswersWhileAwaiting == false)
                    text.Append("The server does not answer at all: your internet\nconnection or the server may be down\n");
                else if (s.AwaitedMilliseconds >= Net7ConnectionMeter.ProbeAfter)
                    text.Append("Checking whether the server still answers\n");
                if (s.AwaitedMilliseconds >= StuckAnswer) text.Append("Type /reconnect to log in again\n");
            }
            text.Append("Last data from the server: ");
            if (s.LastReceivedAgeMilliseconds is long age) AppendAgo(text, age); else text.Append("none yet");
            text.Append('\n');
            text.Append("Receiving "); AppendRate(text, received); text.Append(" per second\n");
            text.Append("Sending "); AppendRate(text, sent); text.Append(" per second\n");
        }
        if (performance is { Fps: > 0 } p)
            text.Append("\nFrame rate: ").Append(invariant, $"{Math.Round(p.Fps)}").Append(" frames per second\n")
                .Append("Frame time: ").Append(invariant, $"{1000 / p.Fps:0.0}").Append(" ms on average\n");
        text.Append("\nLatency is measured when you enter a sector\nand from time to time while you fly.");
    }

    private static string Awaiting(Net7AwaitedAnswer answer) => answer switch
    {
        Net7AwaitedAnswer.Dock => "dock you",
        Net7AwaitedAnswer.Landing => "land you",
        Net7AwaitedAnswer.Gate => "take you through the gate",
        Net7AwaitedAnswer.Launch => "launch you from the station",
        _ => "answer the conversation",
    };
    private static void AppendAgo(System.Text.StringBuilder text, long milliseconds)
    {
        if (milliseconds < 1000) { text.Append("just now"); return; }
        AppendSeconds(text, milliseconds); text.Append(" ago");
    }
    private static void AppendSeconds(System.Text.StringBuilder text, long milliseconds)
    {
        long seconds = milliseconds / 1000;
        if (seconds < 60) Count(text, seconds, "second");
        else if (seconds < 3600) Count(text, seconds / 60, "minute");
        else Count(text, seconds / 3600, "hour");
        static void Count(System.Text.StringBuilder text, long n, string unit)
        {
            text.Append(n).Append(' ').Append(unit);
            if (n != 1) text.Append('s');
        }
    }
    private static void AppendRate(System.Text.StringBuilder text, double bytes)
    {
        if (bytes < 1024) text.Append((long)Math.Round(bytes)).Append(" bytes");
        else text.Append(CultureInfo.InvariantCulture, $"{bytes / 1024:0.0}").Append(" KB");
    }
}
