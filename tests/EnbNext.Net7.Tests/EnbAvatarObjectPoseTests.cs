using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The morph key reset 009886B0 and append 00988610, the speech keys 00782FF0, the blink keys 00782CA0 and the
/// head morph 00783470, as 00781EA0 runs them.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarObjectPoseTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;

    public EnbAvatarObjectPoseTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, _, _, _) => { };

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRetailReport.DiagnosticManager = _savedManager;
    }

    private sealed class OneFile(string text) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => new EnbIniTestDocs.TextFile(name, Encoding.Latin1.GetBytes(text));
        public void ReturnFile(IEnbFileClass file) { }
    }

    private sealed class Anim(string name, int frames, float rate) : EnbHAnimClass
    {
        public override string GetName() => name;
        public override int Load(EnbChunkLoadClass loader) => 0;
        public override int GetNumFrames() => frames;
        public override float GetFrameRate() => rate;
        public override System.Numerics.Vector3 GetTranslation(int pivot, float frame) => default;
        public override System.Numerics.Quaternion GetOrientation(int pivot, float frame) => default;
        public override EnbMatrix3D GetTransform(int pivot, float frame) => new();
        public override bool GetVisibility(int pivot, float frame) => true;
        public override int GetNumPivots() => 1;
        public override bool IsNodeMotionPresent(int pivot) => false;
    }

    private sealed class Assets(params EnbHAnimClass[] anims) : EnbW3DAssetManager
    {
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            var found = anims.FirstOrDefault(a => a.GetName() == name);
            found?.AddRef();
            return found;
        }
    }

    /// <summary>A head: the Set_Animation calls it receives.</summary>
    private sealed class Head : EnbRenderObjClass
    {
        public readonly List<string> Calls = [];
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Clone() => new Head();
        public override void SetAnimation() => Calls.Add("none");
        public override void SetAnimation(EnbHAnimClass? anim, float frame, int playMode) => Calls.Add($"{anim is not null} {frame} {playMode}");
    }

    /// <summary>A body model: the names looked up, the head under one name.</summary>
    private sealed class Body(string headName, Head head) : EnbRenderObjClass
    {
        public readonly List<string> Names = [];
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Body(headName, head);
        public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> name)
        {
            Names.Add(name.ToString());
            if (name.ToString() != headName) return null;
            head.AddRef();
            return head;
        }
    }

    private const string PersonalityText =
        "[HEADER]\r\nLabel=Calm\r\nFidgetDelay=30\r\nSpeechDelay=4\r\nBlinkDelay=60\r\n" +
        "[BANIM-0]\r\nTag=stand_still\r\nAnimNumber=11\r\n";

    private static EnbClientAvatarObject Make(int kind = 1)
    {
        var personality = new EnbNlpPersonality();
        Assert.True(personality.Load(new OneFile(PersonalityText), "personalities\\Personality01.ini"));
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        data.Bytes[0x114 - 0xF8] = (byte)kind;
        var obj = new EnbClientAvatarObject(data, 0, 0, null) { Nlp = new EnbPlayerNlp { Personality = personality } };
        obj.FBC = Morph();
        return obj;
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
    public void TheAppendGrowsByAQuarterAtLeastFourAndKeepsTheLargestFrame()
    {
        var morph = Morph();
        morph.AddKey(0, 0, 5);
        Assert.Equal((4, 1, 0), (morph.Keys![0].Capacity, morph.Keys[0].Count, morph.FrameCount));
        morph.AddKey(0, 10, 1);
        morph.AddKey(0, 7, 2);
        morph.AddKey(0, 8, 3);
        Assert.Equal(10, morph.FrameCount);
        morph.AddKey(0, 12, 4);
        Assert.Equal((8, 5), (morph.Keys[0].Capacity, morph.Keys[0].Count));
        Assert.Equal([(0u, 5u), (10u, 1u), (7u, 2u), (8u, 3u), (12u, 4u)], KeysOf(morph, 0));
        Assert.Equal(12, morph.FrameCount);
        // The frame goes through FILD qword (unsigned) and FST float: 2^24 + 1 rounds to 2^24.
        morph.AddKey(1, 16777217, 0);
        Assert.Equal(16777216, morph.FrameCount);
        // -1 is 0xFFFFFFFF: above, 2^32 as a float, __ftol's low dword 0.
        morph.AddKey(1, -1, 0);
        Assert.Equal(0, morph.FrameCount);
    }

    [Fact]
    public void TheResetEmptiesEveryChannelAndFreesOnlyAQuarterAboveZero()
    {
        var morph = Morph();
        for (int i = 0; i < 6; i++) morph.AddKey(0, i, i);
        morph.Keys![1].Resize(3);
        morph.AddKey(1, 2, 2);
        morph.Keys[0].Field10 = 3;
        morph.ClearKeys();
        Assert.Equal((0, 0, 0), (morph.Keys[0].Capacity, morph.Keys[0].Count, morph.Keys[0].Field10));
        unsafe { Assert.True(morph.Keys[0].Data == null); }
        Assert.Equal((3, 0), (morph.Keys[1].Capacity, morph.Keys[1].Count));
        Assert.Equal(0, morph.FrameCount);
    }

    [Fact]
    public void EmptyTextGivesTheTwoRestKeysAndNoSpeech()
    {
        EnbW3DAssetManager.Instance = new Assets();
        var obj = Make(1);
        obj.FC0[0] = new Anim("a", 10, 30f);
        obj.BuildSpeechKeys(""u8);
        // speech delay 4, base 1 * 0x11: (0, 17), then +4 +4 -> (8, 17).
        Assert.Equal([(0u, 17u), (8u, 17u)], KeysOf(obj.FBC!, 0));
        Assert.Equal(0, obj.F248);
        Assert.Equal(-1, obj.F24C);
        Assert.Equal(8, obj.FBC!.FrameCount);

        var other = Make(3);
        other.FC0[0] = new Anim("a", 10, 30f);
        other.FC0[1] = new Anim("b", 3, 30f);
        other.BuildSpeechKeys("\0"u8);
        Assert.Equal([(0u, 0u), (8u, 0u)], KeysOf(other.FBC!, 0));
        // The second slot's frames: 8 - 3.
        Assert.Equal(5, other.F248);
    }

    [Fact]
    public void TextPutsOneKeyPerSoundCode()
    {
        var saved = (int[])EnbNlpLetterGroups.Index.Clone();
        Array.Clear(EnbNlpLetterGroups.Index);
        try
        {
            var obj = Make(1);
            obj.FC0[0] = new Anim("a", 10, 30f);
            obj.BuildSpeechKeys("bob\0"u8);
            // 00791400 gives 9, 3, 9 (EnbNlpTextSoundsTests): each + 1 + 17, four frames apart, then the rest key.
            Assert.Equal([(0u, 17u), (4u, 27u), (8u, 21u), (12u, 27u), (20u, 17u)], KeysOf(obj.FBC!, 0));
            Assert.Equal(10, obj.F248);
            Assert.Equal(20, obj.F24C);
        }
        finally
        {
            saved.CopyTo(EnbNlpLetterGroups.Index, 0);
        }
    }

    private static void AssertBlinks(EnbClientAvatarObject obj, int last, int oldBase)
    {
        var eyes = KeysOf(obj.FBC!, 1);
        var brows = KeysOf(obj.FBC!, 2);
        int n = (eyes.Length - 2) / 3;
        Assert.Equal(2 + 3 * n, eyes.Length);
        Assert.Equal(2 + 4 * n, brows.Length);
        uint k = (uint)obj.F240;
        Assert.Contains(obj.F240, new[] { 5, 7 });
        Assert.Equal((0u, (uint)oldBase), eyes[0]);
        Assert.Equal(((uint)last, k), eyes[^1]);
        Assert.Equal((0u, 0u), brows[0]);
        Assert.Equal(((uint)last, 0u), brows[^1]);
        for (int i = 0; i < n; i++)
        {
            var f = eyes[1 + i * 3].Item1;
            Assert.Equal(new[] { (f, k), (f + 2, k + 1), (f + 4, k) }, eyes[(1 + i * 3)..(4 + i * 3)]);
            var g = brows[1 + i * 4];
            Assert.Equal(0u, g.Item2);
            Assert.Equal(g.Item1 + 2, brows[2 + i * 4].Item1);
            Assert.Contains(brows[2 + i * 4].Item2, new[] { 1u, 3u });
            Assert.Equal(brows[2 + i * 4].Item2, brows[3 + i * 4].Item2);
            Assert.Equal((brows[3 + i * 4].Item1 + 2, 0u), brows[4 + i * 4]);
        }
    }

    [Fact]
    public void BlinksFollowTheFramesAndTheSpeechRest()
    {
        var obj = Make(1);
        obj.FC0[0] = new Anim("a", 10, 30f);
        obj.F240 = 9;
        obj.BuildBlinkKeys();
        AssertBlinks(obj, 9, 9);

        var longer = Make(1);
        longer.FC0[0] = new Anim("a", 200, 30f);
        longer.F248 = 40;
        longer.F208 = 1;
        longer.BuildBlinkKeys();
        AssertBlinks(longer, 239, 0);
    }

    [Fact]
    public void TheHeadPlaysTheMorphOrClearsItsAnimation()
    {
        var head = new Head();
        var obj = Make();
        obj.AvatarData.Bytes[0x11C - 0xF8] = 3;
        var body = new Body("AMTHEAD03", head);
        obj.F2BC = body;
        obj.ApplyHeadMorph();
        Assert.Equal(["none"], head.Calls);
        obj.FBC!.AddKey(0, 5, 0);
        obj.ApplyHeadMorph();
        Assert.Equal(["none", "True 0 2"], head.Calls);
        obj.AvatarData.Bytes[8] = 1;
        obj.ApplyHeadMorph();
        Assert.Equal(["AMTHEAD03", "AMTHEAD03", "ANPCHEAD003"], body.Names);
    }

    [Fact]
    public void TheIdlePickRunsThePoseStepsWhenAnAnimationLoaded()
    {
        var a = new Anim("AMDEFAULTSKEL.ABANIM00-11", 10, 30f);
        EnbW3DAssetManager.Instance = new Assets(a);
        var head = new Head();
        var obj = Make(1);
        obj.F2BC = new Body("AMTHEAD00", head);
        obj.F231 = 1;
        obj.FBC!.AddKey(0, 50, 0);
        obj.PickIdleAnimation();
        Assert.Same(a, obj.FC0[0]);
        Assert.Equal(-1, obj.F24C);
        Assert.Equal([(0u, 17u), (8u, 17u)], KeysOf(obj.FBC, 0));
        AssertBlinks(obj, 9, 0);
        Assert.Equal(["True 0 2"], head.Calls);
    }
}
