using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The avatar update's state cases 00782200 / 007826A0 / 00782850 with 00781880, 007829B0 and the NLP's
/// 0078EE00.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarStateStepTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAvatarStateStepTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRetailReport.DiagnosticManager = _savedManager;
    }

    private sealed class Files(string? text) : IEnbFileFactory
    {
        public readonly List<string> Asked = [];
        public IEnbFileClass? GetFile(string name)
        {
            Asked.Add(name);
            return text is null ? null : new EnbIniTestDocs.TextFile(name, Encoding.Latin1.GetBytes(text));
        }
        public void ReturnFile(IEnbFileClass file) { }
    }

    private sealed class Anim(string name, int frames) : EnbHAnimClass
    {
        public override string GetName() => name;
        public override int Load(EnbChunkLoadClass loader) => 0;
        public override int GetNumFrames() => frames;
        public override float GetFrameRate() => 30f;
        public override System.Numerics.Vector3 GetTranslation(int pivot, float frame) => default;
        public override System.Numerics.Quaternion GetOrientation(int pivot, float frame) => default;
        public override EnbMatrix3D GetTransform(int pivot, float frame) => new();
        public override bool GetVisibility(int pivot, float frame) => true;
        public override int GetNumPivots() => 1;
        public override bool IsNodeMotionPresent(int pivot) => false;
    }

    private sealed class Assets(int frames) : EnbW3DAssetManager
    {
        public readonly List<string> AnimNames = [];
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            AnimNames.Add(name);
            return new Anim(name, frames);
        }
    }

    private sealed class Head : EnbRenderObjClass
    {
        public readonly List<string> Calls = [];
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Clone() => new Head();
        public override void SetAnimation() => Calls.Add("none");
        public override void SetAnimation(EnbHAnimClass? anim, float frame, int playMode) => Calls.Add($"{anim is not null} {frame} {playMode}");
    }

    private sealed class Body(Head head) : EnbRenderObjClass
    {
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Body(head);
        public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> name)
        {
            head.AddRef();
            return head;
        }
    }

    private const string PersonalityText =
        "[HEADER]\r\nLabel=Calm\r\nFidgetDelay=30\r\nSpeechDelay=4\r\nBlinkDelay=60\r\n" +
        "[BANIM-0]\r\nTag=walk_forward\r\nAnimNumber=21\r\n[BANIM-1]\r\nTag=run_forward\r\nAnimNumber=22\r\n" +
        "[BANIM-2]\r\nTag=walk_backward\r\nAnimNumber=23\r\n[BANIM-3]\r\nTag=sit_down\r\nAnimNumber=24\r\n" +
        "[BANIM-4]\r\nTag=stand_up\r\nAnimNumber=25\r\n" +
        "[BANIM-5]\r\nTag=sit_talk1\r\nAnimNumber=31\r\n[BANIM-6]\r\nTag=sit_talk2\r\nAnimNumber=32\r\n" +
        "[BANIM-7]\r\nTag=sit_talk3\r\nAnimNumber=33\r\n[BANIM-8]\r\nTag=sit_talk4\r\nAnimNumber=34\r\n" +
        "[BANIM-9]\r\nTag=sit_talk5\r\nAnimNumber=35\r\n";

    private static EnbClientAvatarObject Make()
    {
        var personality = new EnbNlpPersonality();
        Assert.True(personality.Load(new Files(PersonalityText), "personalities\\Personality01.ini"));
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        return new EnbClientAvatarObject(data, 0, 0, null) { Nlp = new EnbPlayerNlp { Personality = personality } };
    }

    private static EnbHMorphAnimClass Morph()
    {
        var morph = new EnbHMorphAnimClass { ChannelCount = 3, Keys = new EnbMorphKeyVectorClass[3] };
        for (int i = 0; i < 3; i++) morph.Keys[i] = new EnbMorphKeyVectorClass();
        return morph;
    }

    private static unsafe (uint, uint)[] KeysOf(EnbHMorphAnimClass morph, int channel)
    {
        var keys = morph.Keys![channel];
        return [.. Enumerable.Range(0, keys.Count).Select(i => (keys.Data![i].First, keys.Data[i].Second))];
    }

    [Fact]
    public void QueuedLinesCopyTheirTextAndGrowTheVectorOneTwoFour()
    {
        var obj = Make();
        var text = "hello\0junk"u8.ToArray();
        obj.QueueLine(3, text, 2);
        text[0] = (byte)'j';
        Assert.Equal((1, 1), (obj.F2A4.Count, obj.F2A4.Capacity));
        obj.QueueLine(-4, "b\0"u8, -1);
        obj.QueueLine(5, "c\0"u8, 0);
        Assert.Equal((3, 4), (obj.F2A4.Count, obj.F2A4.Capacity));
        var first = obj.F2A4[0]!;
        Assert.Equal((3, 2), ((int)first.Number, first.Mood));
        Assert.Equal("hello\0"u8.ToArray(), first.Text);
        Assert.Equal(-4, obj.F2A4[1]!.Number);
    }

    [Fact]
    public void ALineWithoutTheMorphLoadsItsAnimationSetsTheMoodAndIsErased()
    {
        var assets = new Assets(10);
        EnbW3DAssetManager.Instance = assets;
        var obj = Make();
        obj.F22C = 5f;
        obj.F244 = 2;
        obj.F208 = 1;
        obj.F250 = 1f;
        obj.F220 = 1;
        obj.QueueLine(7, "hi\0"u8, 2);
        obj.QueueLine(8, "yo\0"u8, -1);
        obj.StepTalk();
        Assert.Equal(["AMDEFAULTSKEL.ABANIM00-07"], assets.AnimNames);
        Assert.Equal(2, obj.AvatarData.ReadInt32(0x114 - 0xF8));
        Assert.Equal((0f, 0, 0f, 0), (obj.F22C, obj.F244, obj.F250, (int)obj.F220));
        Assert.Equal(1, obj.F2A4.Count);
        Assert.Equal(8, obj.F2A4[0]!.Number);
        Assert.Equal(1, obj.F208);
        // A negative mood keeps +0x114; the queue empty with +0x248 0 ends the state.
        obj.StepTalk();
        Assert.Equal(2, obj.AvatarData.ReadInt32(0x114 - 0xF8));
        Assert.Equal(0, obj.F2A4.Count);
        Assert.Equal(2, obj.F2A4.Capacity);
        Assert.Equal(0, obj.F208);
    }

    [Fact]
    public void AnEmptyQueueWithNoTalkLeftEndsTheState()
    {
        var obj = Make();
        obj.F208 = 1;
        obj.F248 = 0;
        obj.StepTalk();
        Assert.Equal(0, obj.F208);
    }

    [InstalledRetailFact]
    public void TheTalkPickUsesTheFrameThresholdsAndSitTalkWhenSitting()
    {
        Assert.Equal(new byte[] { 7, 15, 30, 45, 60 }, EnbPlayerNlp.TalkThresholds);
        var nlp = Make().Nlp!;
        Assert.Equal(31, nlp.TalkAnimNumber(6, true));
        Assert.Equal(32, nlp.TalkAnimNumber(7, true));
        Assert.Equal(34, nlp.TalkAnimNumber(44, true));
        Assert.Equal(35, nlp.TalkAnimNumber(59, true));
        Assert.Equal(35, nlp.TalkAnimNumber(1000, true));
        Assert.Equal(0, new EnbPlayerNlp().TalkAnimNumber(0, true));
        Assert.Empty(_lines);
    }

    [InstalledRetailFact]
    public void TalkLeftPlaysASitTalkAndCountsDownByItsFrames()
    {
        var assets = new Assets(25);
        EnbW3DAssetManager.Instance = assets;
        var obj = Make();
        obj.F210 = 1;
        obj.F208 = 1;
        obj.F248 = 40;
        obj.StepTalk();
        Assert.Equal(["AMDEFAULTSKEL.ABANIM00-34"], assets.AnimNames);
        Assert.Equal(15, obj.F248);
        obj.StepTalk();
        Assert.Equal(0, obj.F248);
        Assert.Equal(1, obj.F208);
    }

    private const string FacialText =
        "[Index-0000]\r\nFrame=2\r\nMood=Happy\r\nBrow=Close1\r\nEye=Left\r\n" +
        "[Index-0001]\r\nFrame=5\r\nBrow=wink\r\nEye=Blink\r\n" +
        "[Index-0002]\r\nFrame=9\r\nBrow=Open1\r\n" +
        "[Index-0004]\r\nFrame=3\r\nBrow=Open2\r\n";

    [Fact]
    public void WithTheMorphTheLineBuildsSpeechAndTheFacialKeysOfItsAnimationFile()
    {
        var assets = new Assets(10) { FileFactory = new Files(FacialText) };
        EnbW3DAssetManager.Instance = assets;
        var head = new Head();
        var obj = Make();
        obj.F2BC = new Body(head);
        obj.FBC = Morph();
        obj.QueueLine(7, "\0"u8, 1);
        obj.StepTalk();
        // 0x114 = 1 from the line: the last brow key is 1 * 5; the mood (Happy = 2) stays for section 1.
        Assert.Equal([(0u, 0u), (2u, 11u), (5u, 14u), (9u, 5u)], KeysOf(obj.FBC, 1));
        Assert.Equal([(0u, 0u), (2u, 1u), (9u, 0u)], KeysOf(obj.FBC, 2));
        Assert.Equal(5, obj.F240);
        Assert.Equal(-1, obj.F24C);
        Assert.Equal(["True 0 2"], head.Calls);
        Assert.Equal(["AMDEFAULTSKEL.ABANIM00-07"], ((Files)assets.FileFactory).Asked);
    }

    [Fact]
    public void NoFacialFileOrTooFewFramesFallsBackToTheBlinkKeys()
    {
        EnbW3DAssetManager.Instance = new Assets(2) { FileFactory = new Files(FacialText) };
        var obj = Make();
        obj.FBC = Morph();
        Assert.False(obj.LoadFacialKeys("x"));
        obj.LoadBodyAnimation("short");
        Assert.False(obj.LoadFacialKeys("x"));
        EnbW3DAssetManager.Instance = new Assets(10) { FileFactory = new Files(null) };
        obj.FC0[0] = null;
        obj.LoadBodyAnimation("long");
        Assert.False(obj.LoadFacialKeys("x"));
        Assert.Empty(KeysOf(obj.FBC, 1));
    }

    [Fact]
    public void LocomotionPicksTheTagAndUsesTheDefaultSkeletonName()
    {
        var assets = new Assets(10);
        EnbW3DAssetManager.Instance = assets;
        var obj = Make();
        obj.AvatarData.Text = Encoding.Latin1.GetBytes("NPCSKEL");
        obj.AvatarData.Bytes[0x118 - 0xF8] = 3;
        obj.F20C = 0;
        obj.F22C = 4f;
        obj.F238 = 9;
        obj.F2F4 = 0;
        obj.StartLocomotion();
        Assert.Equal((1, 0f, 0), (obj.F20C, obj.F22C, obj.F238));
        obj.F2F4 = 1;
        obj.StartLocomotion();
        obj.F2F8 = 2;
        obj.F20C = 2;
        obj.StartLocomotion();
        Assert.Equal(2, obj.F20C);
        Assert.Equal(["AMDEFAULTSKEL.ABANIM03-21", "AMDEFAULTSKEL.ABANIM03-22", "AMDEFAULTSKEL.ABANIM03-23"], assets.AnimNames);
    }

    [Fact]
    public void SitDownThenStandUpAndAnyOtherSeatStateLooksUpTheEmptyTag()
    {
        var assets = new Assets(10);
        EnbW3DAssetManager.Instance = assets;
        var obj = Make();
        obj.F210 = 1;
        obj.F208 = 3;
        obj.SitOrStand();
        Assert.Equal((3, 0), (obj.F210, obj.F208));
        obj.F210 = 2;
        obj.SitOrStand();
        Assert.Equal(0, obj.F210);
        Assert.Empty(_lines);
        obj.SitOrStand();
        Assert.Equal([0x2C4], _lines);
        Assert.Equal(["AMDEFAULTSKEL.ABANIM00-24", "AMDEFAULTSKEL.ABANIM00-25", "AMDEFAULTSKEL.ABANIM00-00"], assets.AnimNames);
    }

    [Fact]
    public void TheFrameUpdateRunsState3EndToEnd()
    {
        var dx8 = EnbMainViewOptionsApplyTests.Dx8();
        dx8.PreviousTextureClock = 0;
        dx8.TextureClock = 16;
        var assets = new Assets(10) { Dx8 = dx8 };
        EnbW3DAssetManager.Instance = assets;
        var obj = Make();
        obj.F2BC = new EnbNullRenderObjClass("B");
        obj.F2B8 = new EnbNullRenderObjClass("H");
        obj.F204 = 1;
        obj.FE4 = EnbWW3D.FrameCount + 1;
        obj.F208 = 3;
        obj.F210 = 1;
        obj.AnimateFrame();
        Assert.Equal((0, 3), (obj.F208, obj.F210));
        Assert.Equal(["AMDEFAULTSKEL.ABANIM00-24"], assets.AnimNames);
        Assert.Equal("AMDEFAULTSKEL.ABANIM00-24", obj.FC0[0]!.GetName());
    }
}
