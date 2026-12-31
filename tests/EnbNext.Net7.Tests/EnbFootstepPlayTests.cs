using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The footsteps 00442930 / 004428E0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbFootstepPlayTests : IDisposable
{
    private static byte[] B(string text) => System.Text.Encoding.Latin1.GetBytes(text + "\0");
    private static string? S(byte[]? name) => name is null ? null : EnbRslSoundSystem.Text(name);
    private static string?[] S(byte[]?[] names) => [.. names.Select(S)];

    private readonly Func<ReadOnlySpan<byte>, EnbMatrix3D, int, float, IEnbRslSound?> _saved = EnbRslSoundSystem.Create;
    private readonly byte[]?[] _walking = (byte[]?[])EnbFootstepSounds.Walking.Clone();
    private readonly byte[]?[] _running = (byte[]?[])EnbFootstepSounds.Running.Clone();
    private readonly List<string> _played = [];

    public EnbFootstepPlayTests()
    {
        Array.Clear(EnbFootstepSounds.Walking);
        Array.Clear(EnbFootstepSounds.Running);
        EnbRslSoundSystem.Create = (name, m, mode, volume) => { _played.Add($"{EnbRslSoundSystem.Text(name)} {m.M24} {mode} {volume}"); return null; };
    }

    public void Dispose()
    {
        EnbRslSoundSystem.Create = _saved;
        _walking.CopyTo(EnbFootstepSounds.Walking, 0);
        _running.CopyTo(EnbFootstepSounds.Running, 0);
    }

    private static EnbMatrix3D At(float y) => new() { M11 = 1f, M22 = 1f, M33 = 1f, M24 = y };

    [Fact]
    public void ANamedSurfacePlaysItsOwnSoundWithMode2AndFullVolume()
    {
        EnbFootstepSounds.Walking[0] = B("dirt");
        EnbFootstepSounds.Walking[5] = B("metal");
        EnbFootstepSounds.PlayWalking(5, At(3f));
        Assert.Equal(["metal 3 2 1"], _played);
    }

    [Fact]
    public void AnUnnamedOrOutOfRangeSurfaceFallsBackToEntry0()
    {
        EnbFootstepSounds.Running[0] = B("run0");
        EnbFootstepSounds.PlayRunning(7, At(1f));
        EnbFootstepSounds.PlayRunning(-1, At(1f));
        EnbFootstepSounds.PlayRunning(0x20, At(1f));
        Assert.Equal(["run0 1 2 1", "run0 1 2 1", "run0 1 2 1"], _played);
    }

    [Fact]
    public void NoEntry0PlaysNothingAndTheTablesAreSeparate()
    {
        EnbFootstepSounds.Running[3] = B("run3");
        EnbFootstepSounds.PlayWalking(3, At(0f));
        EnbFootstepSounds.PlayRunning(4, At(0f));
        Assert.Empty(_played);
    }
}
