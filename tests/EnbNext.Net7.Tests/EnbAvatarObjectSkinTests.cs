using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The idle pick 00781EA0, the NLP body tag 0078F640 over the personality's 0078FC20, the animation name
/// 00781D10 and the load 007831C0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarObjectSkinTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAvatarObjectSkinTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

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
        public readonly List<string> AnimNames = [];
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            AnimNames.Add(name);
            var found = anims.FirstOrDefault(a => a.GetName() == name);
            found?.AddRef();
            return found;
        }
    }

    private const string PersonalityText =
        "[HEADER]\r\nLabel=Calm\r\nFidgetDelay=30\r\n" +
        "[BANIM-0]\r\nTag=breathe1\r\nAnimNumber=3\r\n[BANIM-1]\r\nTag=Breathe2\r\nAnimNumber=5\r\n" +
        "[BANIM-2]\r\nTag=bored1\r\nAnimNumber=7\r\n[BANIM-3]\r\nTag=sit_breathe\r\nAnimNumber=9\r\n" +
        "[BANIM-4]\r\nTag=stand_still\r\nAnimNumber=11\r\n";

    private static EnbNlpPersonality Personality()
    {
        var personality = new EnbNlpPersonality();
        Assert.True(personality.Load(new OneFile(PersonalityText), "personalities\\Personality01.ini"));
        return personality;
    }

    private static EnbClientAvatarObject Make(byte gender = 0, byte personality = 0)
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        data.Bytes[0x18] = gender;
        data.Bytes[0x20] = personality;
        var obj = new EnbClientAvatarObject(data, 0, 0, null) { Nlp = new EnbPlayerNlp { Personality = Personality() } };
        return obj;
    }

    [Fact]
    public void TheTagLookupIsCaseInsensitiveWithinTheFirstLetterGroup()
    {
        var p = Personality();
        Assert.Equal(5, p.Banims![p.FindBanim("BREATHE2\0"u8)].Value);
        Assert.Equal(3, p.Banims![p.FindBanim("breathe1\0"u8)].Value);
        Assert.Equal(-1, p.FindBanim("breathe3\0"u8));
        Assert.Equal(-1, p.FindBanim("wave\0"u8));
        var nlp = new EnbPlayerNlp { Personality = p };
        Assert.Equal(9, nlp.GetBodyAnimNumber("sit_breathe\0"u8));
        Assert.Empty(_lines);
        Assert.Equal(0, nlp.GetBodyAnimNumber("wave\0"u8));
        Assert.Equal([0x2C4], _lines);
    }

    [Fact]
    public void TheNameUsesTheDefaultSkeletonOrTheAvatarName()
    {
        Assert.Equal("AMDEFAULTSKEL.ABANIM02-05", Make(0, 2).BodyAnimName(5, new char[EnbClientAvatarObject.AnimNameSize]).ToString());
        Assert.Equal("AFDEFAULTSKEL.ABANIM00-11", Make(1, 0).BodyAnimName(11, new char[EnbClientAvatarObject.AnimNameSize]).ToString());
        var named = Make(0, 3);
        named.AvatarData.Text = Encoding.Latin1.GetBytes("NPCSKEL");
        Assert.Equal("NPCSKEL.ABANIM03-07", named.BodyAnimName(7, new char[EnbClientAvatarObject.AnimNameSize]).ToString());
    }

    [Fact]
    public void EachIdleMovementIsAskedForByItsTag()
    {
        string[] tags = ["breathe1", "breathe2", "breathe3", "breathe4", "bored1", "bored2", "bored3", "bored4", "bored", "stand_still", "sit_breathe"];
        var personality = new EnbNlpPersonality();
        Assert.True(personality.Load(new OneFile("[HEADER]\r\nLabel=Calm\r\nFidgetDelay=30\r\n" + string.Concat(tags.Select((tag, i) => $"[BANIM-{i}]\r\nTag={tag}\r\nAnimNumber={i + 1}\r\n"))), "personalities\\Personality01.ini"));
        var assets = new Assets();
        EnbW3DAssetManager.Instance = assets;
        var person = Make();
        person.Nlp!.Personality = personality;
        string[] Asked(int rounds, Action before)
        {
            assets.AnimNames.Clear();
            for (int i = 0; i < rounds; i++)
            {
                before();
                person.PickIdleAnimation();
            }
            return [.. assets.AnimNames.Select(name => tags[int.Parse(name["AMDEFAULTSKEL.ABANIM00-".Length..]) - 1])];
        }
        string[] all = Asked(600, () => person.F22C = 0f);
        Assert.Equal(["breathe1", "breathe2", "breathe3", "breathe4"], all.Distinct().Order());
        for (int i = 1; i < all.Length; i++) Assert.True(all[i - 1] == "breathe1" || all[i] == "breathe1", "after another breath the first comes");
        all = Asked(600, () => person.F22C = 1e9f);
        for (int i = 0; i < all.Length; i++) Assert.Equal(i % 5 == 4, all[i] == "bored"); // four of them, then the long one
        Assert.Equal(["bored", "bored1", "bored2", "bored3", "bored4"], all.Distinct().Order());
        person.F231 = 1;
        Assert.Equal(["stand_still"], Asked(1, () => person.F22C = 0f));
        person.F210 = 1;
        Assert.Equal(["sit_breathe"], Asked(1, () => { }));
        Assert.DoesNotContain(0x2C4, _lines);
    }

    [Fact]
    public void AMissingAnimationReportsAndLeavesTheSlotEmpty()
    {
        EnbW3DAssetManager.Instance = new Assets();
        var obj = Make();
        obj.F215 = 1;
        obj.LoadBodyAnimation("none");
        Assert.Equal([0x87A], _lines);
        Assert.All(obj.FC0, Assert.Null);
        Assert.Equal(0, obj.F215);
    }

    [Fact]
    public void TheFirstAnimationGoesToSlotZeroAndTheSecondSetsTheBlendTime()
    {
        var a = new Anim("a", 10, 30f);
        var b = new Anim("b", 10, 30f);
        var slow = new Anim("slow", 100, 30f);
        var still = new Anim("still", 10, 0f);
        EnbW3DAssetManager.Instance = new Assets(a, b, slow, still);
        var obj = Make();
        obj.LoadBodyAnimation("a");
        Assert.Same(a, obj.FC0[0]);
        Assert.Equal((0f, 0f), (obj.F218, obj.F21C));
        Assert.Equal(-1, obj.FDC[0]);
        obj.LoadBodyAnimation("b");
        Assert.Same(a, obj.FC0[0]);
        Assert.Same(b, obj.FC0[1]);
        Assert.Equal(10f / 30f, obj.F218);
        Assert.Equal(obj.F218, obj.F21C);
        obj.LoadBodyAnimation("slow");
        Assert.Equal(0.5f, obj.F218);
        obj.LoadBodyAnimation("still");
        Assert.Equal((0.5f, 0.5f), (obj.F218, obj.F21C));
        obj.F215 = 1;
        obj.LoadBodyAnimation("b");
        Assert.Same(b, obj.FC0[0]);
        Assert.Null(obj.FC0[1]);
        Assert.Equal((0f, 0f), (obj.F218, obj.F21C));
    }

    [Fact]
    public void SittingPicksSitBreathe()
    {
        var assets = new Assets();
        EnbW3DAssetManager.Instance = assets;
        var obj = Make(0, 1);
        obj.F210 = 1;
        obj.PickIdleAnimation();
        Assert.Equal(1, obj.F220);
        Assert.Equal(["AMDEFAULTSKEL.ABANIM01-09"], assets.AnimNames);
        Assert.Equal([0x87A], _lines);
    }

    [Fact]
    public void StandingPicksStandStillOrBreatheOneFirst()
    {
        var assets = new Assets();
        EnbW3DAssetManager.Instance = assets;
        var obj = Make();
        obj.F231 = 1;
        obj.PickIdleAnimation();
        obj.F231 = 0;
        obj.PickIdleAnimation();
        Assert.Equal(1, obj.F314);
        Assert.Equal(["AMDEFAULTSKEL.ABANIM00-11", "AMDEFAULTSKEL.ABANIM00-03"], assets.AnimNames);
    }

    [Fact]
    public void PastTheFidgetDelayItPicksBoredAndRestartsTheClock()
    {
        var assets = new Assets();
        EnbW3DAssetManager.Instance = assets;
        var obj = Make();
        obj.F22C = 31f;
        obj.F250 = 5;
        obj.PickIdleAnimation();
        Assert.Equal(1, obj.F244);
        Assert.Equal(0f, obj.F22C);
        Assert.Equal(0, obj.F250);
        Assert.InRange(obj.F224, 0, 15);
        obj.F22C = 31f + obj.F224;
        obj.F244 = 4;
        obj.PickIdleAnimation();
        Assert.Equal(0, obj.F244);
        // "bored" has no BANIM tag here: 0078F640 reports and the number is 0.
        Assert.Equal("AMDEFAULTSKEL.ABANIM00-00", assets.AnimNames[^1]);
        Assert.Contains(0x2C4, _lines);
    }
}
