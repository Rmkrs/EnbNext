using System.Numerics;
using System.Text;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>Another size of the window gives the same letters and places as a start with that size, there and back, and leaves nothing behind.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbFontsAgainTests : IDisposable
{
    private static readonly (int Width, int Height)[] s_sizes = [(800, 600), (1280, 720), (2560, 1440), (1024, 768), (640, 480), (3840, 2160)];
    private const string Long = "The quick brown pilot jumps over the lazy asteroid, again and again, until nobody in the whole sector has a word left to say about it.";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-fonts-again-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    // A window's model with a text that is cut to its width.
    private sealed class Panel : EnbRenderObjClass
    {
        public override string? GetName() => "made up panel";
        public override void AddSubObjectToBone(EnbRenderObjClass obj, ReadOnlySpan<char> bone)
        {
            obj.AddRef();
            obj.SetContainer(this);
        }

        public override int RemoveSubObject(EnbRenderObjClass obj)
        {
            obj.SetContainer(null);
            obj.ReleaseRef();
            return 1;
        }

        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    // Once in each start: the manager keeps it.
    private static void MakeStyle()
    {
        var style = new EnbTextStyle();
        style.Name.AssignCString("W_MADE_UP\0"u8);
        style.String08.AssignCString(Encoding.Latin1.GetBytes(Long + "\0"));
        style.String0C.AssignCString("made up panel\0"u8);
        style.F4C = 150f;
        EnbTextStyleManager.Instance!.Styles.Set("W_MADE_UP", style);
    }

    // One of each that measures its letters: a text, a window with a line and with lines that are cut, one inside another, and the texts of a model.
    private sealed class Things : IDisposable
    {
        private readonly EnbInterfaceTextElementRenderObj _text = new("Chat_Line_00\0"u8, null, Encoding.Latin1.GetBytes("A label\0"));
        private readonly EnbDynamicWindow _window = new("DIALOG_BOX_WINDOW"u8), _inner = new("DIALOG_BOX_INFO"u8);
        private readonly EnbDynamicText _line;
        private readonly EnbDynamicLines _lines;
        private readonly Panel _panel = new();

        public Things()
        {
            EnbAttachedTexts.Instance!.Add(_panel);
            _line = EnbDynamicText.Make("Chat_Line_00\0"u8, "One line of it\0"u8, EnbDynamicElement.GrowX)!;
            _lines = EnbDynamicLines.Make("Chat_Line_00\0"u8, new Vector2(150f, 10f), 0)!;
            _lines.SetText(Encoding.Latin1.GetBytes(Long + "\0"));
            _inner.Add(_line, 0);
            _window.Add(_inner, 0);
            _window.Add(_lines, 1);
            var middle = new Vector2(20f, 10f);
            _window.CentreOn(ref middle);
            // The lines have asked for their height only now (0051BFB0), as in retail.
            middle = new Vector2(20f, 10f);
            _window.CentreOn(ref middle);
        }

        public string Say()
        {
            var said = new StringBuilder();
            void Of(string name, EnbInterfaceTextElementRenderObj text)
            {
                ref readonly var box = ref text.GetBoundingBox();
                said.Append(System.Globalization.CultureInfo.InvariantCulture, $"{name}: {text.Font!.Height()} {text.FontScale} {text.DisplayWidth}x{text.DisplayHeight} {box.Extent.X:F2} {box.Extent.Y:F2} at {text.Transform.M14:F1} {text.Transform.M24:F1}\n");
            }

            Of("text", _text);
            Of("line", _line.Text4C!);
            for (int i = 0; i < _lines.LineCount; i++) Of("lines " + Rig.TextOf(_lines.Line(i)!.Text4C!), _lines.Line(i)!.Text4C!);
            said.Append(System.Globalization.CultureInfo.InvariantCulture, $"panel: {EnbAttachedTexts.Instance!.Peek(_panel)!.Count} lines, {EnbAttachedTexts.Instance.Get("W_MADE_UP_1\0"u8, _panel).Position47C.Y:F2}\n");
            var (size, middle) = (_window.GetGivenSize(), _window.GetMiddle());
            said.Append(System.Globalization.CultureInfo.InvariantCulture, $"window {size.X:F1} {size.Y:F1} about {middle.X:F0} {middle.Y:F0}");
            return said.ToString();
        }

        public void Dispose()
        {
            EnbAttachedTexts.Instance!.Remove(_panel);
            _panel.ReleaseRef();
            _text.ReleaseRef();
            _window.Clear(true);
            _window.ReleaseRef();
            _inner.ReleaseRef();
            _line.ReleaseRef();
            _lines.ReleaseRef();
        }
    }

    private static string StartedWith(int width, int height)
    {
        string said = "";
        Rig.With(_ =>
        {
            MakeStyle();
            using var things = new Things();
            said = things.Say();
        }, width, height);
        return said;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherSizeIsAsAStartWithIt()
    {
        var wanted = s_sizes.Select(static s => StartedWith(s.Width, s.Height)).ToArray();
        Assert.Equal(wanted.Length, wanted.Distinct().Count());
        Rig.With(_ =>
        {
            MakeStyle();
            using var things = new Things();
            Assert.Equal(wanted[0], things.Say());
            Assert.False(EnbTextStyleManager.Instance!.TakeSize());
            foreach (int i in (int[])[1, 2, 3, 2, 5, 4, 0, 2])
            {
                EnbRetailHost.Resize(s_sizes[i].Width, s_sizes[i].Height);
                Assert.Equal(wanted[i], things.Say());
            }

            // A small picture of focus mode is smaller than the first set of fontsys.ini.
            EnbRetailHost.Resize(320, 240);
            Assert.NotEqual("", things.Say());
            EnbRetailHost.Resize(s_sizes[1].Width, s_sizes[1].Height);
            Assert.Equal(wanted[1], things.Say());
        }, s_sizes[0].Width, s_sizes[0].Height);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredSizesLeaveNothing() => Rig.With(_ =>
    {
        MakeStyle();
        using var things = new Things();
        uint blocks = 0;
        for (int i = 0; i <= 100; i++)
        {
            var (width, height) = s_sizes[i % 5];
            using (new Things()) EnbRetailHost.Resize(width, height); // and others that come and go
            if (i % 5 != 0) continue;
            uint now = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (i == 5) blocks = now;
            else if (i > 5) Assert.Equal(blocks, now);
        }

        Assert.Equal(2, CountOf(EnbTextStyleManager.Instance!));
    }, 640, 480);

    private static int CountOf(EnbTextStyleManager styles)
    {
        int count = 0;
        for (var window = styles.Windows; window is not null; window = window.LivingNext) count++;
        return count;
    }

    /// <summary>The whole client: the login and the game started small and made large have the letters of a client that was started large, and the chat is cut anew.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWholeClientTakesAnotherSize() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        var styles = EnbTextStyleManager.Instance!;
        void AllHave(int width)
        {
            client.Surface.Size = width;
            for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
            int count = 0;
            for (var text = styles.Texts; text is not null; text = text.LivingNext, count++)
            {
                Assert.Equal((width, width * 3 / 4), (text.DisplayWidth, text.DisplayHeight));
                Assert.Same(styles.FindFont(text.Style.FontNames[text.FontIndex], out float scale).Font, text.Font);
                Assert.Equal(scale, text.FontScale);
            }

            Assert.True(count > 10, count + " texts");
        }

        client.Login();
        for (int i = 0; i < 20; i++) client.Host.Turn();
        AllHave(2560);
        AllHave(1280);
        EnbOwnThingsTests.Enters(client);
        for (int i = 0; i < 20; i++) client.Host.Turn();
        var chats = styles.FontUsers.OfType<EnbChatLines>().ToArray();
        float[] Heights() => [.. chats.Select(static chat => chat.LineHeight78)];
        var made = Heights(); // with the size it has now, for a picture that is 480 high
        Assert.NotEmpty(made);
        AllHave(2560);
        Assert.All(Heights().Zip(made), static pair => Assert.NotEqual(pair.Second, pair.First));
        AllHave(800);
        AllHave(1280);
        Assert.Equal(made, Heights());
        Assert.Empty(client.Told);
        client.Host.End();
        Assert.Empty(styles.FontUsers);
    });
}
