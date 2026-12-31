using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's update helpers 006D60C0 (timer), 006CD180 (mouse over), 006CD6F0 (activation), 006CCE60
/// (countdowns) and the text sound list DAT_00BE67B4 (006BCFB0 / 006BD270 / 006BD420 / 006BD060). These build the
/// element through its constructor 006D47C0 (EnbInterfaceTextTestSetup).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextHelperTests : IDisposable
{
    private readonly EnbTextSoundList? _savedList = EnbTextSoundList.Instance;
    private readonly Func<ReadOnlySpan<byte>, EnbAudioSoundEffect?> _savedCreate = EnbTextSoundList.CreateSoundEffect;
    private readonly Func<uint> _savedTime = EnbTextSoundList.TimeGetTime;
    private readonly EnbMouseHandler? _savedMouse = EnbInputHandlers.Mouse;
    private readonly EnbKeyboardHandler? _savedKeyboard = EnbInputHandlers.Keyboard;
    private readonly EnbInterfaceTextTestSetup _text = new();
    private EnbDX8Wrapper _dx8 => _text.Dx8;
    private readonly List<string> _log = [];
    private uint _now = 1000;

    public EnbInterfaceTextHelperTests()
    {
        EnbTextSoundList.Instance = new EnbTextSoundList();
        EnbTextSoundList.CreateSoundEffect = name => new FakeSound(_log, Encoding.ASCII.GetString(name[..EnbStringClass.StrLen(name)]));
        EnbTextSoundList.TimeGetTime = () => _now;
    }

    public void Dispose()
    {
        EnbInputHandlers.Keyboard = _savedKeyboard;
        EnbInputHandlers.Mouse = _savedMouse;
        EnbTextSoundList.TimeGetTime = _savedTime;
        EnbTextSoundList.CreateSoundEffect = _savedCreate;
        EnbTextSoundList.Instance = _savedList;
        _text.Dispose();
    }

    private sealed class FakeSound(List<string> log, string name) : EnbAudioSoundEffect
    {
        public override void VtF0(float value) => log.Add(FormattableString.Invariant($"{name} F0 {value}"));
        public override void VtE4(int value) => log.Add($"{name} E4 {value}");
        public override void VtD4(float value) => log.Add(FormattableString.Invariant($"{name} D4 {value}"));
        public override void Vt94(int value) => log.Add($"{name} 94 {value}");
        public override void VtA0(int value) => log.Add($"{name} A0 {value}");
        public override void ReleaseRef() => log.Add($"{name} release");
        public override void AddRef() => log.Add($"{name} addref");
    }

    private sealed class FakeMouse(float x, float y) : EnbMouseHandler
    {
        public override void GetPosition(out float px, out float py)
        {
            px = x;
            py = y;
        }
    }

    private sealed class FakeKeyboard(bool result, List<string> log) : EnbKeyboardHandler
    {
        public override bool Query(int a, int b)
        {
            log.Add($"key {a} {b}");
            return result;
        }
    }

    private static byte[] Z(string s) => Encoding.ASCII.GetBytes(s + "\0");

    private void Frame(uint dt)
    {
        _dx8.PreviousTextureClock = 5000;
        _dx8.TextureClock = 5000 + dt;
    }

    [Fact]
    public void TheTimerArmsOnItsFirstCall()
    {
        var o = _text.Element();
        Assert.False(o.UpdateTimer());
        Assert.Equal(1, o.Fields270[7]);
        Assert.Equal(0, o.Fields270[0]);
    }

    [Fact]
    public void TheDelayCountsDownWithTheElementHidden()
    {
        var o = _text.Element();
        o.Fields270[7] = 1;
        o.Field26C = 100;
        o.Bits = EnbRenderObjBits.NotHidden;
        Frame(30);
        Assert.True(o.UpdateTimer());
        Assert.Equal(30, o.Fields270[0]);
        Assert.Equal(0, o.Fields270[1]);
        Assert.Equal((EnbRenderObjBits)0, o.Bits & EnbRenderObjBits.NotHidden);
        Assert.Empty(_log);
    }

    [Fact]
    public void TheDelayRunningOutShowsTheElementAndPlaysTheOpeningSound()
    {
        var o = _text.Element();
        o.Fields270[7] = 1;
        o.Field440 = 0;
        o.Fields270[0] = 90;
        o.Fields270[2] = 7;
        o.Field26C = 100;
        o.Byte300 = 1;
        o.Style.Pair68.Name.AssignCString(Z("open"));
        o.Style.Pair68.A = 0.75f;
        o.Style.Pair68.B = 2f;
        Frame(30);
        Assert.False(o.UpdateTimer());
        Assert.Equal(20, o.Fields270[0]);
        Assert.Equal(-10, o.Fields270[1]);
        Assert.Equal(0, o.Field26C);
        Assert.Equal(0, o.Fields270[2]);
        Assert.NotEqual((EnbRenderObjBits)0, o.Bits & EnbRenderObjBits.NotHidden);
        Assert.Equal(["open F0 0.5", "open E4 1", "open D4 0.75", "open 94 1"], _log);
        var list = EnbTextSoundList.Instance!;
        Assert.Equal(1, list.Entries.ActiveCount);
        Assert.Equal(2000, list.Entries.Vector![0]!.Remaining);
        Assert.Equal(_now, list.Entries.Vector![0]!.Time);
    }

    [Fact]
    public void WithoutADelayTheTimerRunsAndPlaysOnlyAtTheStart()
    {
        var o = _text.Element();
        o.Fields270[7] = 1;
        o.Field440 = 0;
        o.Fields270[0] = 5;
        o.Fields270[4] = 40;
        o.Fields270[2] = 3;
        o.Byte300 = 1;
        o.Style.Pair68.Name.AssignCString(Z("open"));
        Frame(16);
        Assert.False(o.UpdateTimer());
        Assert.Equal(5, o.Fields270[1]);
        Assert.Equal(21, o.Fields270[0]);
        Assert.Equal(56, o.Fields270[4]);
        Assert.Equal(4, o.Fields270[2]);
        Assert.Empty(_log);
        o.Fields270[0] = 0;
        Assert.False(o.UpdateTimer());
        Assert.Contains("open 94 1", _log);
    }

    [Fact]
    public void ANegativeLengthReleasesTheSoundAndAnEmptyNamePlaysNothing()
    {
        var list = EnbTextSoundList.Instance!;
        var argument = new EnbTextSoundArgument { A = 1f, B = -1f };
        argument.Name.AssignCString(Z("x"));
        list.Play(ref argument);
        Assert.Equal(["x F0 0.5", "x E4 1", "x D4 1", "x 94 1", "x release"], _log);
        Assert.Equal(0, list.Entries.ActiveCount);
        Assert.False(argument.Name.HasBuffer);
        _log.Clear();
        var empty = new EnbTextSoundArgument { B = 1f };
        list.Play(ref empty);
        Assert.Empty(_log);
        Assert.Equal(0, list.Entries.ActiveCount);
    }

    [Fact]
    public void TheSoundListCountsDownAndDropsSpentSounds()
    {
        var list = EnbTextSoundList.Instance!;
        foreach (var (n, b) in new[] { ("a", 0.1f), ("b", 0.5f), ("c", 60f) })
        {
            var argument = new EnbTextSoundArgument { B = b };
            argument.Name.AssignCString(Z(n));
            list.Play(ref argument);
        }
        Assert.Equal(3, list.Entries.ActiveCount);
        Assert.Equal(10, list.Entries.VectorMax);
        _log.Clear();
        _now += 200;
        list.Update();
        Assert.Equal(["a A0 1", "a release"], _log);
        Assert.Equal(2, list.Entries.ActiveCount);
        Assert.Equal(300, list.Entries.Vector![0]!.Remaining);
        Assert.Equal(60000, list.Entries.Vector![1]!.Remaining);
        _log.Clear();
        list.Destroy();
        Assert.Equal(["c A0 1", "c release", "b A0 1", "b release"], _log);
        Assert.Equal(0, list.Entries.ActiveCount);
        Assert.Equal(0, list.Entries.VectorMax);
    }

    [Fact]
    public void WithoutAnEngineATextHasNoSound()
    {
        EnbTextSoundList.CreateSoundEffect = _savedCreate;
        var argument = new EnbTextSoundArgument();
        argument.Name.AssignCString(Z("x"));
        int before = EnbTextSoundList.Instance!.Entries.ActiveCount;
        EnbTextSoundList.Instance!.Play(ref argument);
        Assert.Equal(before, EnbTextSoundList.Instance!.Entries.ActiveCount);
    }

    [Fact]
    public void TheMouseOverTestUsesThePlacedBoxAndCountsFrames()
    {
        var o = _text.Element();
        o.Field440 = 1;
        o.Field250 = 1;
        o.Byte4E4 = 1;
        o.Byte300 = 1;
        o.Fields270[2] = 9;
        o.Field430 = -10;
        o.Field434 = 10;
        o.Field438 = 10;
        o.Field43C = -10;
        o.Style.Pair74.Name.AssignCString(Z("over"));
        EnbInputHandlers.Mouse = new FakeMouse(0.5f, 0.5f);
        Assert.True(o.MouseOverTest());
        Assert.Equal(1, o.Fields270[8]);
        Assert.Equal(0, o.Fields270[2]);
        Assert.Contains("over 94 1", _log);
        _log.Clear();
        Assert.True(o.MouseOverTest());
        Assert.Equal(2, o.Fields270[8]);
        Assert.Empty(_log);
        EnbInputHandlers.Mouse = new FakeMouse(0f, 0f);
        Assert.False(o.MouseOverTest());
        Assert.Equal(0, o.Fields270[8]);
        o.Byte4E4 = 0;
        o.Fields270[8] = 5;
        Assert.False(o.MouseOverTest());
        Assert.Equal(5, o.Fields270[8]);
    }

    [Fact]
    public void TheMouseOverTestAroundTheTextUsesTheHalfSizesAndTheAlignment()
    {
        var o = _text.Element();
        o.Field440 = 1;
        o.Field250 = 2;
        o.Byte4E4 = 1;
        o.Byte302 = 1;
        o.Field2C4 = 41;
        o.Field2C8 = 9;
        o.Field464 = 100f;
        o.Field468 = -50f;
        o.Style.Dword2C = 0;
        o.Style.Dword30 = 0;
        // The cursor at x = 0.7 (560 - 400 = 160 pixels), y = 0.6 (300 - 360 = -60 pixels).
        EnbInputHandlers.Mouse = new FakeMouse(0.7f, 0.6f);
        // Text centre (100 * 1.25, -50 * 1.25) = (125, -62.5); half sizes 20 / 4.
        Assert.False(o.MouseOverTest());
        o.Field2C4 = 81;
        Assert.True(o.MouseOverTest());
        // Style +0x30 3 moves the cursor left by the half width: 160 - 40 = 120 is still inside 85..165.
        o.Style.Dword30 = 3;
        Assert.True(o.MouseOverTest());
        // Style +0x64 swaps the half sizes: x half 4 -> 160 - 4 = 156 outside 121..129.
        o.Style.Byte64 = 1;
        Assert.False(o.MouseOverTest());
    }

    [Theory]
    // The display is 800 x 600; the text lies at (0, 0), 40 x 20 at each side of its anchor.
    [InlineData(1, 0, 0, -15, true)] // below the anchor at the top
    [InlineData(1, 0, 0, 15, false)]
    [InlineData(2, 0, 0, 15, true)] // above the anchor at the bottom
    [InlineData(2, 0, 0, -15, false)]
    [InlineData(0, 3, 35, 0, true)] // to the right of the anchor at the left
    [InlineData(0, 3, -35, 0, false)]
    [InlineData(0, 4, -35, 0, true)] // to the left of the anchor at the right
    [InlineData(0, 4, 35, 0, false)]
    public void TheMouseIsOverTheTextOnTheSideOfItsAnchor(int down, int across, int x, int y, bool over)
    {
        var o = _text.Element();
        (o.Field440, o.Field250, o.Byte4E4, o.Byte302) = (1, 2, 1, 1);
        (o.Field2C4, o.Field2C8) = (40, 20);
        (o.Field464, o.Field468) = (0f, 0f);
        (o.Position47C, o.Style.F44, o.Style.F48) = (default, 0f, 0f);
        (o.Style.Dword2C, o.Style.Dword30) = (down, across);
        EnbInputHandlers.Mouse = new FakeMouse((400f + x) / 800f, (300f - y) / 600f);
        Assert.Equal(over, o.MouseOverTest());
    }

    [Fact]
    public void TheActivationRestartsTheElementOnAClickOverIt()
    {
        var o = _text.Element();
        o.Field440 = 1;
        o.Field250 = 2;
        o.Byte300 = 1;
        o.Style.F58 = 1.5f;
        o.Style.Pair80.Name.AssignCString(Z("click"));
        o.Fields270[0] = 33;
        o.Fields270[11] = 4;
        o.Field414 = 8;
        o.Byte404 = 1;
        o.Bytes303[0] = 1;
        o.Bytes303[0xFE] = 1;
        EnbInputHandlers.Keyboard = new FakeKeyboard(true, _log);
        Assert.False(o.ActivateTest());
        Assert.Equal(["key 1 0"], _log);
        o.Fields270[8] = 1;
        Assert.True(o.ActivateTest());
        Assert.Equal(1500, o.Fields270[9]);
        Assert.Equal(0, o.Fields270[0]);
        Assert.Equal(0, o.Fields270[11]);
        Assert.Equal(0, o.Field414);
        Assert.Equal(0, o.Byte404);
        Assert.All(o.Bytes303.ToArray(), b => Assert.Equal(0, b));
        Assert.Contains("click 94 1", _log);
        _log.Clear();
        Assert.True(o.ActivateTest());
        Assert.Empty(_log);
        o.Field250 = 1;
        Assert.False(o.ActivateTest());
        Assert.Equal(0, o.Fields270[9]);
        o.Byte301 = 1;
        Assert.True(o.ActivateTest());
        Assert.Equal(1500, o.Fields270[9]);
    }

    [Fact]
    public void TheCountdownsClearTheirFieldsAndTheColourComesBack()
    {
        var o = _text.Element();
        o.Fields254[0] = 1;
        o.Field488 = 3;
        o.Fields254[2] = 2;
        o.Fields270[3] = 6;
        o.Fields254[1] = 1;
        o.Field44C = 1;
        o.Colour1E4 = new EnbTextColour { Red = 255, Green = 128, Blue = 0 };
        o.Fields254[3] = 1;
        o.Fields270[5] = 2;
        o.StepCountdowns();
        Assert.Equal(0, o.Field488);
        Assert.Equal(1, o.Fields254[2]);
        Assert.Equal(6, o.Fields270[3]);
        float scale = BitConverter.Int32BitsToSingle(0x3B80806E);
        Assert.Equal(255f * scale, o.Colour4A4.X);
        Assert.Equal(128f * scale, o.Colour4A4.Y);
        Assert.Equal(0f, o.Colour4A4.Z);
        Assert.Equal(0, o.Fields270[5]);
        o.StepCountdowns();
        Assert.Equal(0, o.Fields270[3]);
        Assert.Equal(0, o.Fields254[2]);
    }
}
