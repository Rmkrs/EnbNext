using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The avatar update's idle pick (00784324..007843CA): the tutorial line 006AD350, the NLP parse into +0xE8,
/// 007861B0 (LoadAudioResource into +0x2E8), the command walk 00784700, and the +0x2EC countdown's 006ACF50.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAvatarIdlePickTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbTutorialManager? _savedTutorial = EnbTutorialManager.Current;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _savedLoad = EnbRslSoundSystem.LoadAudioResource;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<(int Line, EnbReportArgument Argument)> _reports = [];
    private readonly List<string> _calls = [];

    public EnbAvatarIdlePickTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, argument) => _reports.Add((line, argument));

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbTutorialManager.Current = _savedTutorial;
        EnbRslSoundSystem.LoadAudioResource = _savedLoad;
        EnbRetailReport.DiagnosticManager = _savedManager;
    }

    private sealed class Files(string? text) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name)
            => text is null ? null : new EnbIniTestDocs.TextFile(name, Encoding.Latin1.GetBytes(text));
        public void ReturnFile(IEnbFileClass file) { }
    }

    private sealed class Anim(string name) : EnbHAnimClass
    {
        public override string GetName() => name;
        public override int Load(EnbChunkLoadClass loader) => 0;
        public override int GetNumFrames() => 10;
        public override float GetFrameRate() => 30f;
        public override System.Numerics.Vector3 GetTranslation(int pivot, float frame) => default;
        public override System.Numerics.Quaternion GetOrientation(int pivot, float frame) => default;
        public override EnbMatrix3D GetTransform(int pivot, float frame) => new();
        public override bool GetVisibility(int pivot, float frame) => true;
        public override int GetNumPivots() => 1;
        public override bool IsNodeMotionPresent(int pivot) => false;
    }

    private sealed class Assets : EnbW3DAssetManager
    {
        public readonly List<string> AnimNames = [];
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            AnimNames.Add(name);
            return new Anim(name);
        }
    }

    private sealed class Sound(string tag, List<string> calls) : IEnbRslSound
    {
        public void SetTransform(in EnbMatrix3D transform) => calls.Add(tag + ":3C");
        public void Slot6C(int value) => calls.Add(tag + ":6C");
        public void Slot70() => calls.Add(tag + ":70");
        public void SlotA0(int value) => calls.Add(tag + ":A0:" + value);
        public void SlotA4(int value) => calls.Add(tag + ":A4");
        public void SlotAC(int value) => calls.Add(tag + ":AC:" + value);
        public bool IsPlaying() => true;
        public void SlotE4(uint once) => calls.Add(tag + ":E4");
        public void Release() => calls.Add(tag + ":release");
        public void AddRef() => calls.Add(tag + ":addref");
    }

    private const string PersonalityText =
        "[HEADER]\r\nLabel=Calm\r\nFidgetDelay=30\r\nSpeechDelay=4\r\nBlinkDelay=60\r\n" +
        "[BANIM-0]\r\nTag=breathe1\r\nAnimNumber=9\r\n[BANIM-1]\r\nTag=stand_still\r\nAnimNumber=12\r\n";

    private static EnbClientAvatarObject Make()
    {
        var personality = new EnbNlpPersonality();
        Assert.True(personality.Load(new Files(PersonalityText), "personalities\\Personality01.ini"));
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        return new EnbClientAvatarObject(data, 0, 0, null) { Nlp = new EnbPlayerNlp { Personality = personality } };
    }

    private static EnbTutorialManager Tutorial()
    {
        var m = new EnbTutorialManager(new Files(
            "[TUTORIAL-0]\r\nStep=intro\r\nSpeech0=hello.wav\r\nText0=Hi there\r\nSkipBlend=1\r\n"));
        EnbTutorialManager.SetCurrent(m);
        return m;
    }

    private static void Add(EnbChatEditStream stream, sbyte type, byte value, string? text = null)
    {
        if (text is null)
        {
            stream.Add(type, value, null, 0);
            return;
        }
        byte[] bytes = Encoding.Latin1.GetBytes(text + "\0");
        fixed (byte* p = bytes) stream.Add(type, value, p, (short)bytes.Length);
    }

    [Fact]
    public void ANonPlayerAvatarTakesTheTutorialLineSpeaksItAndQueuesTheBreathe()
    {
        var assets = new Assets();
        EnbW3DAssetManager.Instance = assets;
        var m = Tutorial();
        m.StartStep("intro\0"u8);
        var loads = new List<(string?, int)>();
        EnbRslSoundSystem.LoadAudioResource = (name, mode) =>
        {
            loads.Add((EnbRslSoundSystem.Text(name), mode));
            return new Sound("new", _calls);
        };
        var obj = Make();
        obj.AvatarData.Bytes[0x100 - 0xF8] = 1;
        obj.F20C = 2;
        obj.F204 = 3;
        obj.F2E8 = new Sound("old", _calls);
        obj.QueueLine(3, "stale\0"u8, 0);
        obj.StepState();
        Assert.Equal(1, m.LineIndex);
        Assert.Equal([("hello.wav", 1)], loads);
        // 007861B0: the old sound stopped and released, the new one referenced, stored and its holder released.
        Assert.Equal(["old:A0:1", "old:release", "new:addref", "new:release"], _calls);
        Assert.NotNull(obj.F2E8);
        // +0x215 = the line's SkipBlend, which 007831C0 (the breathe line's load in 00782200) reads and clears.
        Assert.Equal((byte)0, obj.F215);
        Assert.Equal(-1, obj.F24C);
        // The parse without a lexicon adds one type-1 entry with value 0 (skipped); the end entry queues breathe1 (9),
        // which 00782200 then plays and erases; the stale line was dropped by the walk.
        Assert.Equal(1, obj.F314);
        Assert.Equal(["AMDEFAULTSKEL.ABANIM00-09"], assets.AnimNames);
        Assert.Equal(0, obj.F2A4.Count);
        Assert.Equal(0, obj.F208);
    }

    [Fact]
    public void WithoutATutorialLineTheIdleAnimationIsPicked()
    {
        var assets = new Assets();
        EnbW3DAssetManager.Instance = assets;
        Tutorial();
        var obj = Make();
        obj.AvatarData.Bytes[0x100 - 0xF8] = 1;
        obj.StepState();
        Assert.Equal(1, obj.F220);
        Assert.NotEmpty(assets.AnimNames);
    }

    [Fact]
    public void TheCommandWalkFollowsTheEntryTypes()
    {
        var obj = Make();
        obj.F20C = 2;
        Add(obj.FE8, 0, 5);
        Add(obj.FE8, 1, 7, "yo");
        Add(obj.FE8, 9, 1);
        Add(obj.FE8, 3, 4);
        Add(obj.FE8, 2, 0);
        Add(obj.FE8, 6, 0);
        obj.FE8.End();
        obj.WalkCommands();
        var line = Assert.Single(obj.F2A4.AsSpan().ToArray())!;
        Assert.Equal((7, "yo\0", 5), ((int)line.Number, Encoding.Latin1.GetString(line.Text), line.Mood));
        Assert.Equal(4, obj.AvatarData.ReadInt32(0x114 - 0xF8));
        // 6 with +0x20C 2 and +0x210 0: +0x20C = 0, +0x214 = 1, +0x208 = 2; the end then returns (+0x20C not 2).
        Assert.Equal((0, (byte)1, 2, 0), (obj.F20C, obj.F214, obj.F208, obj.F314));
    }

    [Fact]
    public void TheSitEntriesAndTheBreatheGuard()
    {
        var obj = Make();
        obj.F22C = 3f;
        obj.F244 = 5;
        Add(obj.FE8, 4, 0);
        Add(obj.FE8, 7, 0);
        obj.FE8.End();
        obj.WalkCommands();
        Assert.Equal((1, 3, (byte)1, 2, 0f, 0), (obj.F210, obj.F208, obj.F214, obj.F20C, obj.F22C, obj.F244));
        Assert.Equal(0, obj.F2A4.Count);

        obj.FE8.Clear();
        obj.F210 = 3;
        obj.F214 = 0;
        Add(obj.FE8, 5, 0);
        obj.FE8.End();
        obj.WalkCommands();
        Assert.Equal((2, 3, (byte)1), (obj.F210, obj.F208, obj.F214));

        // +0x204 1 with no mood: the end queues nothing; a mood lets breathe1 through with it.
        obj.FE8.Clear();
        obj.F210 = 0;
        obj.F204 = 1;
        obj.FE8.End();
        obj.WalkCommands();
        Assert.Equal(0, obj.F2A4.Count);
        obj.FE8.Clear();
        Add(obj.FE8, 0, 6);
        obj.FE8.End();
        obj.WalkCommands();
        var line = Assert.Single(obj.F2A4.AsSpan().ToArray())!;
        Assert.Equal((9, 6), ((int)line.Number, line.Mood));
        Assert.Equal((1, 1), (obj.F314, obj.F208));
    }

    [Fact]
    public void TheNameCountdownStartsTheTutorialStepAndReportsAnUnknownOne()
    {
        var m = Tutorial();
        var obj = Make();
        obj.F2EC = "intro";
        obj.F2F0 = 0.01f;
        obj.StepNameCountdown(0.02f);
        Assert.NotNull(m.Step);
        Assert.Equal(60f, obj.F2F0);
        obj.F2EC = "gone";
        obj.F2F0 = 0f;
        obj.StepNameCountdown(0.5f);
        Assert.Null(m.Step);
        var report = Assert.Single(_reports);
        Assert.Equal(0xBE, report.Line);
        Assert.Equal("gone"u8.ToArray(), report.Argument.Text);
    }
}
