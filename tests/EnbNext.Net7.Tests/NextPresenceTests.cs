using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using EnbNext.App;
using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

/// <summary>What Discord is told while the ported client plays. No Discord is looked for: the way there is a pipe of the test's own, or none.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed class NextPresenceTests
{
    private sealed class Client : IEnbPresentClient
    {
        public bool IsPlaying { get; set; } = true;
        public bool IsThere { get; set; } = true;
        public string? Place { get; set; } = "Earth Station";
        public bool IsDocked { get; set; }
        public int Level { get; set; } = 12;
        public string? Class { get; set; } = "Terran Trader";
        public string? Name { get; set; } = "Test One";
    }

    private readonly Client _client = new();
    private EnbDiscordPresenceOptions? _options = new(true);
    private readonly List<DiscordPresenceActivity?> _shown = [];
    private long _milliseconds = 5000, _seconds = 100;
    private int _connected;

    // What would be shown is taken where several clients come together, so that nothing goes on to a Discord.
    private EnbHostPresence New() => new(_client, () => _options, () => throw new InvalidOperationException("nothing is to be shown"), () => _milliseconds, () => _seconds)
    {
        Together = own => { _shown.Add(own); return null; },
    };

    private DiscordPresenceActivity? Second(EnbHostPresence presence)
    {
        _milliseconds += 1000;
        _seconds++;
        int before = _shown.Count;
        presence.Turn();
        Assert.Equal(before + 1, _shown.Count);
        return _shown[^1];
    }

    [Fact]
    public void ItIsLookedAtOnceASecond()
    {
        var presence = New();
        presence.Turn();
        presence.Turn();
        _milliseconds += 999;
        presence.Turn();
        Assert.Single(_shown);
        _milliseconds++;
        presence.Turn();
        Assert.Equal(2, _shown.Count);
        presence.Update();          // the options were changed
        Assert.Equal(3, _shown.Count);
    }

    [Fact]
    public void WhereAndWhoAndSinceWhen()
    {
        var presence = New();
        _client.IsThere = false;            // the first sector is loaded
        Assert.Null(Second(presence));
        Assert.Null(presence.Place);
        _client.IsThere = true;
        _client.Place = "Luna";
        var first = Second(presence);
        Assert.Equal(new DiscordPresenceActivity("Luna", "Terran Trader · Level 12", 102), first);
        Assert.Same(first, Second(presence));

        // Between two sectors the last place stays, whatever the client has by then.
        _client.IsThere = false;
        _client.Place = null; _client.Level = 0; _client.Class = null;
        Assert.Same(first, Second(presence));
        Assert.Equal("Luna", presence.Place);
        (_client.IsThere, _client.IsDocked, _client.Level) = (true, true, 13);
        _client.Class = "Terran Trader";
        _client.Place = "Café";
        Assert.Equal(new DiscordPresenceActivity("Docked at Café", "Terran Trader · Level 13", 102), Second(presence));

        // Each alone.
        _client.IsDocked = false;
        Assert.Equal("Café", Second(presence)!.Details);
        _client.Level = 14;
        Assert.Equal("Terran Trader · Level 14", Second(presence)!.State);
        _client.Class = "Jenquai Explorer";
        Assert.Equal("Jenquai Explorer · Level 14", Second(presence)!.State);
        _client.Level = -1;
        Assert.Equal("Jenquai Explorer · Level 0", Second(presence)!.State);

        // The session is over: nothing, and the next one counts anew and knows no place.
        _client.IsPlaying = false;
        Assert.Null(Second(presence));
        Assert.Null(presence.Place);
        (_client.IsPlaying, _client.IsThere) = (true, false);
        Assert.Null(Second(presence));
        _client.IsThere = true;
        Assert.Equal(_seconds + 1, Second(presence)!.StartedAt);
    }

    [Fact]
    public void TheNextSessionAtTheSamePlaceCountsAnew()
    {
        var presence = New();
        Assert.Equal(101, Second(presence)!.StartedAt);
        _client.IsPlaying = false;
        Assert.Null(Second(presence));
        _client.IsPlaying = true;
        Assert.Equal(103, Second(presence)!.StartedAt);
    }

    [Fact]
    public void TheNameOnlyWhenThePlayerWantsIt()
    {
        var presence = New();
        Assert.DoesNotContain("Test One", Second(presence)!.ToString());
        _options = new(true, true);
        var named = Second(presence);
        Assert.Equal("Test One · Terran Trader · Level 12", named!.State);
        Assert.Same(named, Second(presence));
        _client.Name = "Test Two";
        Assert.Equal("Test Two · Terran Trader · Level 12", Second(presence)!.State);
        _options = new(true);
        Assert.Equal("Terran Trader · Level 12", Second(presence)!.State);
        // Switched off for a while: it was played all the same.
        foreach (var off in new[] { new EnbDiscordPresenceOptions(), null })
        {
            _options = off;
            Assert.Null(Second(presence));
        }
        _options = new(true);
        Assert.Equal(101, Second(presence)!.StartedAt);
        _client.Place = " ";       // a place without a name is none
        Assert.Null(Second(presence));
    }

    [Fact]
    public void WhileNothingChangesNothingIsMade()
    {
        var chosen = new EnbDiscordPresenceOptions(true, true);
        var presence = new EnbHostPresence(_client, () => chosen, () => throw new InvalidOperationException(), () => _milliseconds, () => _seconds) { Together = own => null };
        for (int i = 0; i < 50; i++) { _milliseconds += 1000; presence.Turn(); }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) { _milliseconds += 1000; presence.Turn(); }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public async Task OffNothingOfDiscordIsMade()
    {
        _options = new();
        var presence = new EnbHostPresence(_client, () => _options, () => { _connected++; return new(_ => Task.FromResult<Stream?>(null)); }, () => _milliseconds, () => _seconds);
        for (int i = 0; i < 5; i++) { _milliseconds += 1000; presence.Turn(); }
        Assert.Equal(0, _connected);
        _options = new(true);
        for (int i = 0; i < 5; i++) { _milliseconds += 1000; _client.Level++; presence.Turn(); }
        Assert.Equal(1, _connected);
        await presence.End().WaitAsync(TimeSpan.FromSeconds(30));
        // The end is the end.
        _client.Level++;
        presence.Update();
        Assert.Equal(1, _connected);
        await presence.End().WaitAsync(TimeSpan.FromSeconds(30));
        // Also when nothing was shown before it.
        var never = new EnbHostPresence(_client, () => _options, () => { _connected++; return new(_ => Task.FromResult<Stream?>(null)); }, () => _milliseconds, () => _seconds);
        await never.End();
        never.Update();
        Assert.Equal(1, _connected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DiscordHearsItAndHearsTheEnd(bool ofTheClient)
    {
        string name = "enbnext-test-" + Guid.NewGuid().ToString("N");
        await using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var presence = new EnbHostPresence(_client, () => _options, () => new(async stop =>
        {
            var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            await pipe.ConnectAsync(stop);
            return pipe;
        }), () => _milliseconds, () => _seconds);
        presence.Turn();
        await server.WaitForConnectionAsync(limit.Token);
        Assert.Equal(0, (await DiscordPresenceClient.ReadAsync(server, limit.Token)).Opcode);
        await DiscordPresenceClient.WriteAsync(server, 1, "{\"evt\":\"READY\"}"u8.ToArray(), limit.Token);
        Assert.Equal("Earth Station", (await Activity()).GetProperty("details").GetString());
        _client.IsDocked = true;
        _milliseconds += 1000;
        presence.Turn();
        Assert.Equal("Docked at Earth Station", (await Activity()).GetProperty("details").GetString());
        // To the characters, or the client ends: it is taken away.
        Task end = Task.CompletedTask;
        if (ofTheClient) end = presence.End();
        else
        {
            _client.IsPlaying = false;
            _milliseconds += 1000;
            presence.Turn();
        }
        Assert.Equal(JsonValueKind.Null, (await Activity()).ValueKind);
        await end.WaitAsync(limit.Token);
        await presence.End().WaitAsync(limit.Token);

        async Task<JsonElement> Activity()
        {
            var (_, payload) = await DiscordPresenceClient.ReadAsync(server, limit.Token);
            using var json = JsonDocument.Parse(Encoding.UTF8.GetString(payload));
            return json.RootElement.GetProperty("args").GetProperty("activity").Clone();
        }
    }
}
