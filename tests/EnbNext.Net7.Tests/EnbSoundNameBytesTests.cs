using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The sound seams LoadAudioResource 0043ED30 and 0043EFE0 take the retail char* bytes, so the gameplay callers
/// (the avatar's 007861B0, the footsteps 00442930 / 004428E0) make no string.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSoundNameBytesTests : IDisposable
{
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _savedLoad = EnbRslSoundSystem.LoadAudioResource;
    private readonly Func<ReadOnlySpan<byte>, EnbMatrix3D, int, float, IEnbRslSound?> _savedCreate = EnbRslSoundSystem.Create;
    private readonly byte[]?[] _walking = (byte[]?[])EnbFootstepSounds.Walking.Clone();

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _savedLoad;
        EnbRslSoundSystem.Create = _savedCreate;
        _walking.CopyTo(EnbFootstepSounds.Walking, 0);
    }

    private sealed class Sound : IEnbRslSound
    {
        public int Count;
        public void SetTransform(in EnbMatrix3D transform) { }
        public void Slot6C(int value) { }
        public void Slot70() { }
        public void SlotA0(int value) { }
        public void SlotA4(int value) { }
        public void SlotAC(int value) { }
        public bool IsPlaying() => true;
        public void SlotE4(uint once) { }
        public void Release() => Count--;
        public void AddRef() => Count++;
    }

    private static EnbClientAvatarObject Make()
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        return new EnbClientAvatarObject(data, 0, 0, null);
    }

    [Fact]
    public void PlaySpeechHandsTheLinesBytesToTheSeam()
    {
        string? seen = null;
        int seenMode = 0;
        var sound = new Sound();
        EnbRslSoundSystem.LoadAudioResource = (name, mode) => { seen = EnbRslSoundSystem.Text(name); seenMode = mode; return sound; };
        var obj = Make();
        obj.PlaySpeech("hello.wav\0"u8.ToArray());
        Assert.Equal(("hello.wav", 1), (seen, seenMode));
        Assert.Same(sound, obj.F2E8);
        // A null name is the null char*: the empty span.
        obj.PlaySpeech(null);
        Assert.Equal("", seen);
    }

    [Fact]
    public void PlaySpeechAllocatesNothingOnAWarmedPath()
    {
        var sound = new Sound();
        EnbRslSoundSystem.LoadAudioResource = (_, _) => sound;
        var obj = Make();
        byte[] name = "tutorial_01.wav\0"u8.ToArray();
        obj.PlaySpeech(name);
        obj.PlaySpeech(name);
        EnbAllocations.None(100, () => obj.PlaySpeech(name));
        Assert.Same(sound, obj.F2E8);
    }

    [Fact]
    public void AFootstepAllocatesNothingOnAWarmedPath()
    {
        int plays = 0;
        EnbRslSoundSystem.Create = (_, _, _, _) => { plays++; return null; };
        EnbFootstepSounds.Walking[0] = "step\0"u8.ToArray();
        var at = EnbMatrix3D.Identity;
        EnbFootstepSounds.PlayWalking(0, at);
        EnbAllocations.None(100, () => EnbFootstepSounds.PlayWalking(3, at));
        Assert.Equal(101, plays);
    }
}
