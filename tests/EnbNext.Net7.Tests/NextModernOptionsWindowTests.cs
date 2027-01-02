using System.Reflection;
using Pair = EnbNext.Net7.Tests.NextModernInventoryTests.Pair;

namespace EnbNext.Net7.Tests;

/// <summary>The window of the options in the Modern UI on the ported client over options that are made up; the ported options have their own test (NextModernOptionsTests).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernOptionsWindowTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly NextModernInventoryTests _globals = new();
    public void Dispose() => _globals.Dispose();

    /// <summary>Options that are made up: every kind of row, more of them than the window has room for; what was asked of them.</summary>
    private sealed class Behind : IEnbOwnOptions
    {
        private static readonly string[] s_all = ["camera", "controls", "interface", "graphics", "advanced", "sound", "fonts", "social", "navigation", "quality", "modern", "labels", "credits"];
        public readonly List<string> Asked = [];
        private List<EnbModernOptionRow> _rows = [];
        private (string Row, int Slot)? _waits;
        private char _taken;
        public bool IsOpen { get; private set; }
        public nuint Over => 0;
        public string Title => "Options";
        public IReadOnlyList<(string Key, string Label)> Categories { get; } = [.. s_all.Select(static c => (c, "The " + c))];
        public string Category { get; private set; } = "";
        public string? Error { get; set; }
        public (string Text, bool Notice)? Question { get; private set; }
        public IReadOnlyList<EnbModernOptionRow> Rows => _rows;

        public void Open(string category)
        {
            (IsOpen, Error, Question, _waits) = (true, null, null, null);
            Show(category);
        }

        private void Show(string category)
        {
            Category = category;
            string[] many = [.. Enumerable.Range(1, 12).Select(static i => "Choice " + i)];
            if (category == "controls")
            {
                Group(0);
                return;
            }

            _rows =
            [
                .. Enumerable.Range(0, 4).Select(i => new EnbModernOptionRow($"{category}/check{i}", EnbModernOptionKind.Check, "Tick " + i, i == 0 ? 0 : 1, On: i != 2, SideId: i == 1 ? category + "/side" : null, SideLabel: "beside it", SideEnabled: true)),
                new(category + "/slider", EnbModernOptionKind.Slider, "How much", Value: 3, Steps: 11, ValueText: "3"), new(category + "/list", EnbModernOptionKind.Choice, "Which", Value: 0, ValueText: many[0], Choices: many),
                new(category + "/press", EnbModernOptionKind.Button, "Do it"), new(category + "/head", EnbModernOptionKind.Heading, "More of them"),
                .. Enumerable.Range(4, 8).Select(i => new EnbModernOptionRow($"{category}/check{i}", EnbModernOptionKind.Check, "Tick " + i, On: true)), new(category + "/last", EnbModernOptionKind.Slider, "The last", Value: 0, Steps: 4, ValueText: "0"),
            ];
            if (category == "modern") _rows = [.. _rows.Where(static r => r.Kind != EnbModernOptionKind.Button), new("modern/chatfolder", EnbModernOptionKind.Button, "Open the folder")];
        }

        private void Group(int group)
        {
            string[] groups = ["The ship", "The view", "The windows", "The chat"];
            _rows = [new("controls/group", EnbModernOptionKind.Choice, "Controls", Value: group, ValueText: groups[group], Choices: groups), new("controls/head", EnbModernOptionKind.Heading, groups[group], Choices: ["First", "Second"]),
                .. Enumerable.Range(0, 20 + group).Select(i => new EnbModernOptionRow($"controls/key/{group}-{i}", EnbModernOptionKind.Keys, "Control " + i, Enabled: i % 9 != 8, Choices: ["F" + i, ""]))];
        }

        public void Say(Func<EnbModernOptionRow, EnbModernOptionRow> with) => _rows = [.. _rows.Select(with)];
        private void Change(string id, Func<EnbModernOptionRow, EnbModernOptionRow> change) => _rows = [.. _rows.Select(r => r.Id == id || r.SideId == id ? change(r) : r)];
        public void Select(string category)
        {
            Asked.Add("select " + category);
            if (category != "credits") Show(category);
        }

        public void Toggle(string row)
        {
            Asked.Add("toggle " + row);
            Change(row, r => r.Id == row ? r with { On = !r.On } : r with { SideOn = !r.SideOn });
            // The first one is what the others hang on.
            if (row == Category + "/check0") _rows = [.. _rows.Select((r, i) => i == 0 ? r : r with { Enabled = _rows[0].On, SideEnabled = _rows[0].On && r.SideId is not null })];
        }

        public void Slide(string row, int value)
        {
            Asked.Add($"slide {row} {value}");
            Change(row, r => r with { Value = value, ValueText = value.ToString() });
        }

        public void Choose(string row, int choice)
        {
            Asked.Add($"choose {row} {choice}");
            if (Category == "controls") Group(choice);
            else Change(row, r => r with { Value = choice, ValueText = r.Choices![choice] });
        }

        public void Press(string button) => Asked.Add("press " + button);
        public void Paint(string row, EnbNext.Assets.EnbRgb colour) => Asked.Add("paint " + row);

        public void WaitForKey(string row, int slot)
        {
            Asked.Add($"key {row} {slot}");
            bool again = _waits == (row, slot);
            _waits = again ? null : (row, slot);
            _rows = [.. _rows.Select(r => r.Kind == EnbModernOptionKind.Keys ? r with { Value = !again && r.Id == row ? slot : 0 } : r)];
        }

        public void Answer(bool yes)
        {
            Asked.Add("answer " + yes);
            if (yes && Question is { Notice: false }) Give();
            Question = null;
        }

        private void Give()
        {
            if (_waits is not { } waits) return;
            _waits = null;
            Change(waits.Row, r => r with { Value = 0, Choices = waits.Slot == 1 ? [_taken.ToString(), r.Choices![1]] : [r.Choices![0], _taken.ToString()] });
        }

        // A vowel is another control's already, and Z is nobody's.
        public bool Take(in EnbInputEvent e)
        {
            bool up = (e.Flags & 0x1000) != 0;
            if (Question is not null)
            {
                if (!up && e.Key is 0xD or 0x1B) Answer(e.Key == 0xD);
                return true;
            }

            if (_waits is null || up) return false;
            _taken = (char)e.Key;
            if (_taken == 'Z') Question = ("Z cannot be a control.", true);
            else if ("AEIOU".Contains(_taken)) Question = (_taken + " is another control's. Take it?", false);
            else Give();
            return true;
        }

        public void Ok()
        {
            Asked.Add("ok");
            IsOpen = false;
        }

        public void Cancel()
        {
            Asked.Add("cancel");
            IsOpen = false;
        }
    }

    private sealed class Both : IDisposable
    {
        public readonly Pair Pair;
        public readonly Behind Behind;
        public readonly EnbOwnOptions Here;

        public Both(Pair pair)
        {
            Pair = pair;
            Behind = new();
            Here = new(pair.Desk, Behind);
        }

        public void Dispose()
        {
            Here.Leave();
        }

        public void Frame()
        {
            Here.Follow();
            Pair.Frame();
        }

        public void Open(string category)
        {
            Behind.Open(category);
            Pair.Point(new(1, 1));
            Frame();
            Frame();
            Assert.True(Here.IsOpen);
            Behind.Asked.Clear();
        }

        public void Same(string what) => NextFixed.Window(what, Here);

        public void Over(int part, int index = 0)
        {
            var bounds = Here.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds;
            var at = part == EnbOwnWindow.ScrollTrack ? new(bounds.Center.X, bounds.Bottom - 2) : bounds.Center;
            // After a press the light comes back when the mouse moves.
            if (Math.Abs(Pair.Pointer.X - at.X) < .5 && Math.Abs(Pair.Pointer.Y - at.Y) < .5) at = new(at.X - 1, at.Y);
            Pair.Point(at);
            Frame();
            Assert.Equal((part, index), Here.Hover);
        }

        public void Click(int part, int index = 0, byte button = 1)
        {
            Over(part, index);
            Pair.Press(button);
            Frame();
            Pair.Release();
            Frame();
        }

        public void Turn(int by)
        {
            Pair.Wheel(by, "");
            Frame();
        }

        /// <summary>A key, down and up, for both.</summary>
        public void Type(ushort key)
        {
            foreach (ushort flags in new ushort[] { 0, 0x1000 })
            {
                Pair.Put(key, flags);
            }

            Frame();
            Frame();
        }

        public (int Part, int Index)[] Places(params int[] parts) => [.. Here.Hits.Select(h => (h.Part, h.Index)).Where(h => parts.Length == 0 || parts.Contains(h.Part))];
    }

    private static void With(Action<Both> body, double scale = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new Pair(rig, world, view, scale);
        using var both = new Both(pair);
        rig.Said.Clear();
        body(both);
        Assert.Empty(rig.Said);
    });

    /// <summary>Every category as it opens, with the mouse on each place, and all of its rows by the wheel.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void EachCategoryIsAsToday(double scale) => With(both =>
    {
        both.Open("camera");
        string[] all = [.. both.Behind.Categories.Select(static c => c.Key)];
        Assert.Equal(["camera", "controls", "interface", "graphics", "advanced", "sound", "fonts", "social", "navigation", "quality", "modern", "labels", "credits"], all);
        foreach (string category in all.Where(static c => c != "credits"))
        {
            both.Open(category);
            Assert.NotEmpty(both.Behind.Rows);
            both.Same(category);
            foreach (var (part, index) in both.Places().Where(static h => h.Part is not (EnbOwnWindow.Body or EnbOwnPage.ListPart)))
            {
                both.Over(part, index);
                both.Same($"{category}, over {part}/{index}");
            }

            for (int i = 0, first = -1; first != both.Here.First && i < 6; i++)
            {
                first = both.Here.First;
                both.Pair.Point(both.Here.Hits.Single(h => h.Part == EnbOwnPage.ListPart).Bounds is var pane ? new(pane.X + 2, pane.Y + 2) : default);
                both.Frame();
                for (int n = 0; n < 5; n++) both.Turn(-1);
                both.Same($"{category}, from {both.Here.First}");
            }
        }

    }, scale);

    /// <summary>What a row does is said over all of its line: the name beside a slider, a dim one, and the second tick for itself. A click there does nothing that it did not before, and the wheel still turns the list.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ARowSaysWhatItDoes() => With(both =>
    {
        both.Open("camera");
        both.Behind.Say(static r => r with { About = "about " + r.Label, SideAbout = r.SideId is null ? null : "beside " + r.Label, Needs = "needs", SideNeeds = "needs beside" });
        both.Frame();
        EnbOwnWindow.Hit Of(int part, int index) => both.Here.Hits.Last(h => (h.Part, h.Index) == (part, index));
        string? At(double x, double y)
        {
            both.Pair.Point(new(x, y));
            both.Frame();
            return both.Here.Tip;
        }

        var slider = Of(EnbOwnOptions.Slider, 4).Bounds;
        var line = Of(EnbOwnOptions.OfRow, 4).Bounds;
        Assert.Equal("about How much", At(line.X + 20, line.Center.Y));
        Assert.Equal((EnbOwnOptions.OfRow, 4), both.Here.Hover);
        Assert.Equal("about How much", At(slider.Center.X, slider.Center.Y));
        Assert.Equal((EnbOwnOptions.Slider, 4), both.Here.Hover);
        var list = Of(EnbOwnOptions.OfRow, 5).Bounds;
        Assert.Equal("about Which", At(list.X + 20, list.Center.Y));
        var side = Of(EnbOwnOptions.Side, 1).Bounds;
        Assert.Equal("beside Tick 1", At(side.Center.X, side.Center.Y));
        Assert.Equal("about Tick 1", At(line.X + 20, side.Center.Y));
        Assert.Null(both.Here.TipHint);
        both.Click(EnbOwnOptions.Check, 0); // what hangs on it is dim
        both.Behind.Asked.Clear();
        Assert.Equal("about Tick 1", At(line.X + 20, side.Center.Y));
        Assert.Equal((EnbOwnOptions.OfRow, 1), both.Here.Hover);
        Assert.Equal("needs", both.Here.TipHint);
        both.Pair.Press(1);
        both.Frame();
        both.Pair.Release();
        both.Frame();
        Assert.Equal("beside Tick 1", At(side.Center.X, side.Center.Y));
        Assert.Equal("needs beside", both.Here.TipHint);
        Assert.Empty(both.Behind.Asked);
        both.Turn(-1);
        Assert.Equal(1, both.Here.First);
    });

    /// <summary>A click on each tick, slider and button, each choice of a list, and the wheel on a slider do to these options what the same does to the earlier client's.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameClicksDoTheSame() => With(both =>
    {
        int ticks = 0, sliders = 0, lists = 0, buttons = 0, sides = 0;
        foreach (string category in new[] { "camera", "interface", "sound", "fonts", "social", "navigation", "quality", "modern", "labels", "advanced", "graphics" })
        {
            both.Open(category);
            // Everything on, so that nothing is dim for want of what it hangs on.
            foreach (var (part, index) in both.Places(EnbOwnOptions.Check))
                if (both.Behind.Rows[index] is { On: false }) both.Click(part, index);
            both.Same(category + ", all on");
            both.Pair.Sounds.Clear();
            for (int first = 0; ; first += 14)
            {
                foreach (var (part, index) in both.Places(EnbOwnOptions.Check, EnbOwnOptions.Side, EnbOwnOptions.Slider, EnbOwnOptions.Choice, EnbOwnOptions.Press))
                {
                    if (!both.Places().Contains((part, index))) continue; // a tick before it has taken it away
                    both.Click(part, index);
                    both.Same($"{category}, {part}/{index}");
                    // Back again, for what hangs on it is dim otherwise.
                    if (part is EnbOwnOptions.Check or EnbOwnOptions.Side && both.Places().Contains((part, index)))
                    {
                        both.Click(part, index);
                        both.Same($"{category}, {part}/{index} again");
                    }
                    if (part == EnbOwnOptions.Slider)
                    {
                        sliders++;
                        both.Over(part, index);
                        both.Turn(1);
                        both.Same($"{category}, the wheel on {index}");
                        Assert.Contains(both.Behind.Asked, a => a.StartsWith("slide " + both.Behind.Rows[both.Here.First + index].Id + " ", StringComparison.Ordinal));
                    }
                    else if (part == EnbOwnOptions.Choice)
                    {
                        lists++;
                        int most = both.Places(EnbOwnOptions.Pick).Length;
                        Assert.True(most > 0);
                        both.Over(EnbOwnOptions.Pick, both.Places(EnbOwnOptions.Pick)[^1].Index);
                        both.Same($"{category}, in the list of {index}");
                        both.Turn(-1);
                        both.Same($"{category}, the wheel in the list of {index}");
                        both.Click(part, index);
                        Assert.Empty(both.Places(EnbOwnOptions.Pick));
                        both.Click(part, index);
                        both.Click(EnbOwnOptions.Pick, both.Places(EnbOwnOptions.Pick)[0].Index);
                        Assert.StartsWith("choose ", both.Behind.Asked[^1]);
                        Assert.Empty(both.Places(EnbOwnOptions.Pick));
                        both.Same($"{category}, chosen in {index}");
                    }
                    else if (part == EnbOwnOptions.Press) buttons++;
                    else ticks++;
                    if (part == EnbOwnOptions.Side) sides++;

                    NextFixed.Is((object)both.Pair.Sounds.ToArray());
                    both.Pair.Sounds.Clear();
                }

                if (first + 14 >= both.Behind.Rows.Count) break;
                both.Pair.Point(both.Here.Hits.Single(h => h.Part == EnbOwnPage.ListPart).Bounds is var pane ? new(pane.X + 2, pane.Y + 2) : default);
                both.Frame();
                for (int i = 0; i < 14; i++) both.Turn(-1);
            }
        }

        Assert.True(ticks > 50 && sliders > 6 && lists > 3 && buttons > 0 && sides > 0, $"{ticks} ticks, {sliders} sliders, {lists} lists, {buttons} buttons, {sides} beside a tick");
    });

    /// <summary>A list closes when its row goes out of sight, and stays closed.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AListGoesWithItsRow() => With(both =>
    {
        both.Open("controls");
        both.Click(EnbOwnOptions.Choice, both.Places(EnbOwnOptions.Choice)[0].Index);
        Assert.NotEmpty(both.Places(EnbOwnOptions.Pick));
        var (part, index) = both.Places(EnbOwnOptions.KeyOf)[^1];
        both.Over(part, index);
        both.Turn(-1);
        Assert.Empty(both.Places(EnbOwnOptions.Pick));
        both.Same("out of sight");
        both.Over(EnbOwnWindow.ScrollThumb);
        both.Turn(1);
        Assert.Equal(0, both.Here.First);
        Assert.Empty(both.Places(EnbOwnOptions.Pick));
        both.Same("in sight again");

        // On the edge of the list nothing is chosen, and it stays.
        both.Click(EnbOwnOptions.Choice, both.Places(EnbOwnOptions.Choice)[0].Index);
        var edge = both.Here.Hits.Single(static h => h.Part == EnbOwnOptions.List).Bounds;
        both.Pair.Point(new(edge.X + 1, edge.Y + 1));
        both.Frame();
        Assert.Equal((EnbOwnOptions.List, 0), both.Here.Hover);
        both.Pair.Press(1);
        both.Pair.Release();
        both.Frame();
        Assert.NotEmpty(both.Places(EnbOwnOptions.Pick));
        both.Click(EnbOwnOptions.Choice, both.Places(EnbOwnOptions.Choice)[0].Index);

        // Another row lies under the mouse when the button goes up.
        both.Over(part, index - 8);
        both.Behind.Asked.Clear();
        both.Pair.Press(1);
        both.Pair.Wheel(-1, "mopt/pane");
        both.Frame();
        both.Pair.Release();
        both.Frame();
        Assert.Equal(1, both.Here.First);
        Assert.Empty(both.Behind.Asked);

        // The wheel over the categories turns nothing; the bar turns the rows.
        both.Over(EnbOwnOptions.Category, 3);
        both.Turn(-1);
        Assert.Equal(1, both.Here.First);
        both.Click(EnbOwnWindow.ScrollTrack);
        Assert.True(both.Here.First > 1);
        both.Same("a page further");
    });

    /// <summary>A dim button works, as the earlier client's: the folder of the chat's logs opens also while the Modern UI is switched off here.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ADimButtonWorksAsTodays() => With(both =>
    {
        both.Open("modern");
        both.Click(EnbOwnOptions.Check, 0);
        both.Pair.Point(both.Here.Hits.Single(h => h.Part == EnbOwnPage.ListPart).Bounds is var pane ? new(pane.X + 2, pane.Y + 2) : default);
        both.Frame();
        for (int i = 0; i < 14; i++) both.Turn(-1);
        var (part, index) = Assert.Single(both.Places(EnbOwnOptions.Press));
        Assert.False(both.Behind.Rows[both.Here.First + index / EnbOwnOptions.Buttons].Enabled);
        both.Behind.Asked.Clear();
        both.Click(part, index);
        both.Same("dim");
        Assert.Contains("modern/chatfolder", Assert.Single(both.Behind.Asked));
    });

    /// <summary>The thumb goes with the mouse as long as the button is held, and stays lit; with the right button it stays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheThumbGoesWithTheMouse() => With(both =>
    {
        both.Open("sound");
        var (part, index) = both.Places(EnbOwnOptions.Slider)[0];
        var place = both.Here.Hits.Single(h => (h.Part, h.Index) == (part, index)).Bounds;
        both.Over(part, index);
        both.Pair.Press(1);
        both.Pair.Point(new(place.X - 50, place.Bottom + 90));
        both.Frame();
        Assert.EndsWith(" 0", both.Behind.Asked[^1]);
        both.Pair.Point(new(place.Right + 90, place.Y));
        both.Frame();
        Assert.EndsWith(" " + (both.Behind.Rows[index].Steps - 1), both.Behind.Asked[^1]);
        Assert.Equal((part, index), both.Here.Held);
        both.Same("held at its end");
        int asked = both.Behind.Asked.Count;
        both.Pair.Point(new(place.Right + 95, place.Y + 3));
        both.Frame();
        Assert.Equal(asked, both.Behind.Asked.Count); // no other value
        both.Pair.Release();
        both.Frame();
        both.Same("at its end");
        both.Behind.Asked.Clear();
        both.Click(part, index, 2);
        Assert.Empty(both.Behind.Asked);
    });

    /// <summary>A control waits for its key, takes it, asks when another has it, says when one is not allowed; the window waits for the answer, by the mouse and by Enter and Escape. The groups of the controls, and the defaults.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeysOfTheControls() => With(both =>
    {
        both.Open("controls");
        var keys = both.Places(EnbOwnOptions.KeyOf);
        Assert.True(keys.Length > 6);
        both.Click(keys[0].Part, keys[0].Index);
        both.Same("it waits");
        Assert.StartsWith("key controls/key/", both.Behind.Asked[^1]);
        both.Click(keys[0].Part, keys[0].Index);
        both.Same("it waits no more");
        int questions = 0;
        // Letters until one is asked about, answered each time by another way.
        foreach (char letter in "ABCDEFGHIJKLMNOPQRSTUVWXYZ")
        {
            both.Click(keys[1].Part, keys[1].Index);
            both.Type(letter);
            both.Same("the key " + letter);
            if (both.Behind.Question is not { Notice: false }) continue;
            both.Behind.Asked.Clear();
            both.Over(EnbOwnOptions.Yes);
            both.Same("asked");
            // Behind the question nothing can be pressed.
            both.Pair.Point(both.Here.Hits.First(h => h.Part == EnbOwnOptions.Category).Bounds.Center);
            both.Frame();
            Assert.Equal((EnbOwnOptions.Ask, 0), both.Here.Hover);
            both.Pair.Press(1);
            both.Pair.Release();
            both.Frame();
            Assert.Empty(both.Behind.Asked);
            switch (questions++)
            {
                case 0: both.Click(EnbOwnOptions.No); break;
                case 1: both.Click(EnbOwnOptions.Yes); break;
                case 2: both.Type(0x1B); break;
                default: both.Type(0xD); break;
            }

            Assert.Null(both.Behind.Question);
            Assert.True(both.Here.IsOpen);
            both.Same("answered " + questions);
        }

        Assert.True(both.Behind.Question is { Notice: true });
        both.Click(EnbOwnOptions.Read);
        Assert.True(questions > 3, questions + " questions");
        var (group, at) = both.Places(EnbOwnOptions.Choice)[0];
        both.Pair.Point(both.Here.Hits.Single(h => h.Part == EnbOwnPage.ListPart).Bounds is var pane ? new(pane.X + 2, pane.Y + 2) : default);
        both.Frame();
        both.Turn(-1);
        both.Turn(1);
        both.Click(group, at);
        both.Click(EnbOwnOptions.Pick, 1);
        both.Same("another group");
        Assert.Equal(0, both.Here.First);
        // Each group, with the keys that cannot be changed.
        int groups = both.Behind.Rows[0].Choices!.Count, fixedKeys = 0;
        for (int i = 0; i < groups; i++)
        {
            both.Pair.Point(new(1, 1));
            both.Frame();
            while (both.Here.First > 0)
            {
                both.Pair.Point(new(pane.X + 2, pane.Y + 2));
                both.Frame();
                both.Turn(1);
            }

            both.Click(group, at);
            while (!both.Places(EnbOwnOptions.Pick).Contains((EnbOwnOptions.Pick, i)))
            {
                both.Over(EnbOwnOptions.Pick, both.Places(EnbOwnOptions.Pick)[0].Index);
                both.Turn(i < both.Places(EnbOwnOptions.Pick)[0].Index ? 1 : -1);
            }

            both.Click(EnbOwnOptions.Pick, i);
            for (int first = -1; first != both.Here.First;)
            {
                first = both.Here.First;
                both.Same($"group {i} from {first}");
                fixedKeys += both.Behind.Rows.Skip(first).Take(14).Count(static r => r is { Kind: EnbModernOptionKind.Keys, Enabled: false });
                both.Pair.Point(new(pane.X + 2, pane.Y + 2));
                both.Frame();
                for (int n = 0; n < 14; n++) both.Turn(-1);
            }
        }

        Assert.True(groups > 3 && fixedKeys > 0, $"{groups} groups, {fixedKeys} fixed keys");
        both.Click(EnbOwnOptions.Cancel);
        Assert.False(both.Here.IsOpen);
    });

    /// <summary>Another category begins at its top and closes an open list; what could not be kept is said; OK, Cancel, the cross and Escape close it, each once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItsCategoriesAndItsEnd() => With(both =>
    {
        both.Open("quality");
        both.Pair.Point(both.Here.Hits.Single(h => h.Part == EnbOwnPage.ListPart).Bounds is var pane ? new(pane.X + 2, pane.Y + 2) : default);
        both.Frame();
        both.Turn(-1);
        Assert.Equal(1, both.Here.First);
        both.Click(EnbOwnOptions.Category, 10, 2);
        Assert.Empty(both.Behind.Asked);
        both.Click(EnbOwnOptions.Category, 10);
        Assert.Equal(["select modern"], both.Behind.Asked);
        Assert.Equal(("modern", 0), (both.Behind.Category, both.Here.First));
        both.Same("another category");
        both.Behind.Error = "It could not be kept, for a reason that is told with so many words that they do not find room beside the two buttons of this window, whatever its size";
        both.Frame();
        both.Same("a reason");
        both.Click(EnbOwnOptions.Category, 12);
        Assert.Equal("select credits", both.Behind.Asked[^1]);
        foreach (var (what, end) in new (string, Action)[] { ("ok", () => both.Click(EnbOwnOptions.Ok)), ("cancel", () => both.Click(EnbOwnOptions.Cancel)), ("cancel", () => both.Click(EnbOwnWindow.CloseButton)), ("cancel", () => Assert.True(both.Pair.Put(0x1B))) })
        {
            both.Open("camera");
            end();
            both.Frame();
            Assert.Equal([what], both.Behind.Asked);
            Assert.False(both.Here.IsOpen || both.Behind.IsOpen);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItIsLaidOutOnlyWhenItChanges() => With(both =>
    {
        both.Open("camera");
        both.Over(EnbOwnOptions.Category, 3);
        both.Pair.Desk.Step();
        EnbOwnInterface.Draw(both.Pair.View);
        int before = both.Here.Layouts;
        for (int i = 0; i < 50; i++)
        {
            both.Here.Follow();
            EnbOwnInterface.Draw(both.Pair.View);
        }

        Assert.Equal(before, both.Here.Layouts);
        both.Here.Leave();
        Assert.False(both.Here.IsOpen);
    });
}
