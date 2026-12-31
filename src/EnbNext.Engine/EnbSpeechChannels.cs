using System.Runtime.CompilerServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The sound manager (sound_manager.cpp, 0x340 bytes, one at 00BE82A4): sixteen channels, each with the names that wait and the sound that plays. The server speaks through it (the
/// packets 0x6A and 0x6B), and the cockpit warns (00583DC0, <see cref="EnbCockpitWindow"/>). <para>Not as in retail: a channel that is none is refused with retail's report; retail reports
/// only one above 15 and then writes beside its channels.</para></summary>
public unsafe struct EnbSpeechChannels
{
    /// <summary>How many channels there are.</summary>
    public const int Count = 16;
    private const uint ChannelText = 0x00B9AE1C, File = 0x00B9AE38;

    [InlineArray(Count)]
    private struct Queues { private EnbHeapStdDeque<nint> _element; }

    [InlineArray(Count)]
    private struct Sounds { private nint _element; }

    /// <summary>What waits: four bytes that hold the name.</summary>
    private struct Speech { public byte* Name; }

    private Queues _queues;         // +0, 0x30 bytes each
    private Sounds _sounds;         // +0x300

    /// <summary>00BE82A4: the one of the client.</summary>
    public static EnbSpeechChannels* Current { get; private set; }

    /// <summary>0075AB10, from the start of the game (00527332), behind the sound library.</summary>
    public static void Start()
    {
        Current = EnbRetailHeap.AllocateMemory<EnbSpeechChannels>();
        *Current = default;
    }

    /// <summary>0075AC50, at the end of the game, before the sound library: every sound ends, and nothing waits.</summary>
    public static void End()
    {
        if (Current == null) return;
        for (int i = 0; i < Count; i++)
        {
            Current->Stop(i);
            Current->Empty(i);
        }
        EnbRetailHeap.FreeMemory(Current);
        Current = null;
    }

    /// <summary>How many names wait in a channel.</summary>
    public readonly int Waiting(int channel) => _queues[channel].Count;

    /// <summary>What plays in a channel, or null.</summary>
    public readonly EnbAudibleSound* Playing(int channel) => (EnbAudibleSound*)_sounds[channel];

    /// <summary>0075AE30: the name waits until those before it are over.</summary>
    public void Queue(ReadOnlySpan<byte> name, int channel)
    {
        if (Refuses(channel, 0x3C)) return;
        var speech = EnbRetailHeap.AllocateMemory<Speech>();
        speech->Name = (byte*)EnbRetailHeap.AllocateMemory((uint)name.Length + 1);      // DuplicateCString 009D05B0
        name.CopyTo(new Span<byte>(speech->Name, name.Length));
        speech->Name[name.Length] = 0;
        _queues[channel].PushBack((nint)speech);
    }

    /// <summary>0075B0D0: at once, instead of what plays there. What waits goes on waiting.</summary>
    public void PlayNow(ReadOnlySpan<byte> name, int channel)
    {
        if (Refuses(channel, 0x46)) return;
        Stop(channel);
        _sounds[channel] = (nint)EnbSoundLibrary.Load(name, 1);
    }

    /// <summary>0075B170: nothing waits there any more.</summary>
    public void Empty(int channel)
    {
        if ((uint)channel >= Count) return;
        while (_queues[channel].Count != 0)
        {
            var speech = (Speech*)_queues[channel].Front;
            _queues[channel].PopFront();
            Free(speech);
        }
    }

    /// <summary>0075B2B0: what plays there ends; the next of its names comes with the next frame.</summary>
    public void Stop(int channel)
    {
        if ((uint)channel >= Count || _sounds[channel] == 0) return;
        var sound = (EnbAudibleSound*)_sounds[channel];
        sound->Vt->Stop(sound, true);
        LetGo(channel);
    }

    /// <summary>0075B320, once a frame: a sound that is over goes, and the next name of its channel is said. A name without a sound takes its frame too.</summary>
    public void Update()
    {
        for (int i = 0; i < Count; i++)
        {
            var sound = (EnbAudibleSound*)_sounds[i];
            if (sound != null && !sound->Vt->IsPlaying(sound)) LetGo(i);
            if (_sounds[i] != 0 || _queues[i].Count == 0) continue;
            var next = (Speech*)_queues[i].Front;
            _sounds[i] = (nint)EnbSoundLibrary.Load(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(next->Name), 1);
            _queues[i].PopFront();
            Free(next);
        }
    }

    private static bool Refuses(int channel, int line)
    {
        if ((uint)channel < Count) return false;
        EnbRetailReport.ReportFailIfTriggered(ChannelText, File, line);
        return true;
    }

    private void LetGo(int channel)
    {
        EnbHeapRefCountClass.ReleaseRef(&((EnbAudibleSound*)_sounds[channel])->Base.Counted);
        _sounds[channel] = 0;
    }

    private static void Free(Speech* speech)
    {
        EnbRetailHeap.FreeMemory(speech->Name);
        EnbRetailHeap.FreeMemory(speech);
    }
}
