using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbOptionPagesTests;
using Stage = EnbNext.Net7.Tests.EnbChatPanelTests.Stage;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The page of the keys, with the installed control_keys.ini and the question of the view.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbOptionKeysTests : IDisposable
{
    private readonly EnbOptionPagesTests _globals = new();
    public void Dispose() => _globals.Dispose();

    private const ushort Shift = 0x100, Control = 0x200, Alt = 0x400;

    private static void WithKeys(Action<Stage, EnbQuestionWindow, EnbClientKeys> body) => With(s =>
    {
        var layer = new EnbRenderLayer();
        layer.SetScene(s.View.GetScene());
        layer.SetCamera(s.View.GetUiCamera());
        var question = new EnbQuestionWindow(s.View, in layer);
        layer.Release();
        question.Load();
        s.Client.MainView1354!.Object34 = question;
        body(s, question, EnbControlKeysManager.Find(s.Client)!);
        s.Panel.CloseOptionsPage();
        s.Client.MainView1354.Object34 = null;
        Assert.Equal(1, question.Count3C); // the page has let it go
        question.Close();
        question.Release();
    });

    private static nint[] KeysOf(EnbClientKeys keys, int group)
    {
        EnbHeapVector<nint> list = default;
        list.Construct();
        keys.GetKeysOf(group, &list);
        nint[] found = list.Entries.ToArray();
        list.Destruct();
        return found;
    }

    private static string Written(EnbKeyChord key) => ((key.Flags & Control) != 0 ? "Ctrl-" : "") + ((key.Flags & Alt) != 0 ? "Alt-" : "") + ((key.Flags & Shift) != 0 ? "Shift-" : "") + EnbRetailKeyIdentity.Name(key.Key);
    private static string Latin(byte* text) => Encoding.Latin1.GetString(text, EnbStringEditor.StrLen(text));
    internal static string Shown(EnbInterfaceTextElementRenderObj? text) => Rig.TextOf(text!).Trim();
    private static string Shown(EnbOptionKeysWindow page, int row, bool first) => Shown(page.KeyOf(row, first)!.Text34);
    private static string Lines(EnbQuestionWindow question) => string.Join(" ", Enumerable.Range(0, 16).Select(question.Line).Where(l => l is not null).Select(l => Shown((EnbInterfaceTextElementRenderObj)l!.RenderObject08!)));
    private static string Flat(string text) => string.Join(" ", text.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries));

    /// <summary>What the page shows of those keys, from that one on.</summary>
    private static void Shows(EnbOptionKeysWindow page, nint[] keys, int from)
    {
        Assert.Equal((keys.Length, from), (page.Count, page.FirstB8));
        for (int row = 0; row < EnbOptionKeysWindow.Rows; row++)
        {
            bool there = from + row < keys.Length;
            var mapping = there ? (EnbKeyMapping*)keys[from + row] : null;
            string always = there ? Latin(mapping->GetFixedKey()) : "";
            bool own = there && always.Length == 0;
            Assert.Equal((row, there ? Latin(mapping->GetText()).Trim() : ""), (row, Shown(page.NameOf(row))));
            Assert.Equal((row, own, own), (row, page.KeyOf(row, true)!.IsEnabled(), page.KeyOf(row, false)!.IsEnabled()));
            Assert.Equal((row, !there), (row, page.FixedOf(row)!.IsHidden()));
            Assert.Same(page.KeyOf(row, true)!.Text34, page.FixedOf(row)); // retail looks the same text up twice
            if (always.Length != 0) Assert.Equal(always.Trim(), Shown(page.FixedOf(row)));
            if (own) Assert.Equal((Written(mapping->First).Trim(), Written(mapping->Second).Trim()), (Shown(page, row, true), Shown(page, row, false)));
        }
    }

    /// <summary>The player presses the key and lets it go, and the page makes its step.</summary>
    private static void Press(EnbOptionKeysWindow page, ushort key, ushort flags = 0)
    {
        foreach (ushort up in (ushort[])[0, 0x1000])
        {
            var e = new EnbInputEvent { Key = key, Flags = (ushort)(flags | up) };
            Assert.True(page.KeyPress16C!.OnEvent(ref e, 0f, 0f, 0x100));
            Assert.Equal((0, 0), ((int)e.Key, (int)e.Flags));
        }
        page.Step();
    }

    /// <summary>The first row of the page the player can change; the rows are those of the first keys.</summary>
    private static int Free(nint[] keys, int after = -1)
    {
        for (int i = after + 1; i < EnbOptionKeysWindow.Rows; i++)
            if (*((EnbKeyMapping*)keys[i])->GetFixedKey() == 0) return i;
        throw new InvalidOperationException("no key of the group can be changed");
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeysOfEachGroup() => WithKeys((s, _, keys) =>
    {
        var page = Page<EnbOptionKeysWindow>(s, 8);
        Shows(page, KeysOf(keys, 0), 0);
        Assert.Equal((1, -1), (ActionOf(page, 0x1B), ActionOf(page, 0xD)));
        Assert.False(page.SliderB4!.Horizontal84);
        Assert.Equal(11 + 22 + 3, page.Gadgets64.Count); // the slider, the one that waits, the background
        string?[] parts = ["BUTTON03", "BUTTON00", "BUTTON01", "BUTTON02", "TOP_BUTTON00", "TOP_BUTTON01", "TOP_BUTTON02", "TOP_BUTTON03", "TOP_BUTTON04", "TOP_BUTTON05"];
        Texts(page, [.. parts.Select(p => p + "_tsi31a")]);
        for (int i = 0; i < EnbOptionKeysWindow.Rows; i++) Assert.Equal((5u, 5u), (page.KeyOf(i, true)!.Looks60 & 5, page.KeyOf(i, false)!.Looks60 & 5));
        int longest = 0, fixedKeys = 0;
        int[] groups = [0, 3, 4, 1, 5, 2];
        for (int i = 5; i >= 0; i--)
        {
            s.Sounds.Clear();
            for (int row = 0; row < EnbOptionKeysWindow.Rows; row++) page.FixedOf(row)!.SetActiveColour(true); // as under the mouse
            Assert.False(page.OnAction(EnbOptionKeysWindow.FirstGroup + i));
            Assert.Equal("Roll_Select02b.wav", Assert.Single(s.Sounds, static sound => sound != "slider_bar_1.wav"));
            var of = KeysOf(keys, groups[i]);
            Shows(page, of, 0);
            for (int row = 0; row < Math.Min(of.Length, EnbOptionKeysWindow.Rows); row++)
                if (*((EnbKeyMapping*)of[row])->GetFixedKey() != 0) Assert.Equal((row, 0), (row, page.FixedOf(row)!.Field44C));
            fixedKeys += of.Count(k => *((EnbKeyMapping*)k)->GetFixedKey() != 0);
            longest = Math.Max(longest, of.Length);
            if (of.Length <= EnbOptionKeysWindow.Rows) continue;
            // The slider: no sound, and the rows from there on.
            page.SliderB4!.SetValue(2f, false);
            s.Sounds.Clear();
            Assert.False(page.OnAction(EnbOptionKeysWindow.SliderId));
            Assert.Empty(s.Sounds);
            Shows(page, of, Math.Min(2, of.Length - EnbOptionKeysWindow.Rows));
        }
        Assert.True(longest > EnbOptionKeysWindow.Rows && fixedKeys > 0, $"{longest} {fixedKeys}");
        Assert.False(page.OnAction(0) || page.OnAction(0x25));
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AKeyIsChanged() => WithKeys((s, question, keys) =>
    {
        var page = Page<EnbOptionKeysWindow>(s, 8);
        var of = KeysOf(keys, 0);
        int row = Free(of), next = Free(of, row);
        EnbKeyMapping* mapping = (EnbKeyMapping*)of[row], other = (EnbKeyMapping*)of[next];
        void Begin(int at, bool first)
        {
            var e = new EnbInputEvent { Key = (ushort)page.KeyOf(at, first)!.GetNumber() }; // as the gadget tells it
            Assert.True(s.View.Dispatcher04.Dispatch(in e));
            Assert.True(page.Waits && page.KeyPress16C!.IsEnabled() && page.KeyPress16C.Text30 == page.KeyOf(at, first)!.Text34);
            Assert.Equal("????", Shown(page, at, first));
        }

        // One that nobody has, in both places.
        foreach (var (first, flags) in new[] { (true, (ushort)(Control | Alt | Shift)), (false, (ushort)(Control | Alt)) })
        {
            Begin(row, first);
            page.Step(); // nothing yet
            Assert.True(page.Waits);
            Press(page, 0x7B, flags);
            Assert.False(page.Waits || question.Open7C);
            Assert.Equal((0x7B, flags), ((int)(*mapping)[first ? 0 : 1].Key, (*mapping)[first ? 0 : 1].Flags));
            Assert.Equal(Written(new EnbKeyChord { Key = 0x7B, Flags = flags }), Shown(page, row, first));
        }

        // One that something else has: no, then yes.
        foreach (int answer in (int[])[2, 1])
        {
            Begin(next, true);
            var before = other->First;
            Press(page, 0x7B, Control | Alt | Shift);
            Assert.True(question.Open7C && page.Waits && page.Question178 == question);
            Assert.Equal("YES_NO", Encoding.ASCII.GetString(question.Name18C));
            Assert.Equal(Flat($"Ctrl-Alt-Shift-{EnbRetailKeyIdentity.Name(0x7B)} is already tied to: {Latin(mapping->GetText())} Do you want to change it to: {Latin(other->GetText())}?"), Flat(Lines(question)));
            // Nothing else works meanwhile, and nothing happens without an answer.
            Assert.True(page.OnAction(1) && page.OnAction(EnbOptionKeysWindow.FirstGroup + 1) && page.Open7C);
            page.Step();
            Assert.True(question.Open7C);
            Assert.True(question.OnAction(answer));
            page.Step();
            Assert.False(question.Open7C || page.Waits || page.Question178 is not null);
            Assert.Equal(1, question.Count3C);
            Assert.Equal(answer == 1 ? 0x7B : before.Key, other->First.Key);
            Assert.Equal(answer == 1 ? 0 : 0x7B, mapping->First.Key);
            Shows(page, of, 0);
        }

        // Escape: the key goes after a question; the other key of the row stays.
        foreach (int answer in (int[])[2, 1])
        {
            Begin(row, false);
            Press(page, 0x1B);
            Assert.Equal("YES_NO", Encoding.ASCII.GetString(question.Name18C));
            Assert.Equal(Flat($"Do you wish to clear Ctrl-Alt-{EnbRetailKeyIdentity.Name(0x7B)} from {Latin(mapping->GetText())}?"), Flat(Lines(question)));
            Assert.True(question.OnAction(answer));
            page.Step();
            Assert.False(question.Open7C || page.Waits);
            Assert.Equal(answer == 1 ? 0 : 0x7B, mapping->Second.Key);
            Shows(page, of, 0);
        }

        // Where there is no key nothing can be cleared, and these are never taken.
        string alone = "Ctrl, Alt, and Shift cannot be used alone. They can be used as modifiers to other keys.";
        foreach (var (key, flags) in new (ushort, ushort)[] { (0x1B, 0), (0x2C, 0), (0x5B, Control), (0x5C, 0), ('A', Alt), ('9', Alt), (0, Control) })
        {
            Begin(row, false);
            if (key != 0) Press(page, key, flags);
            else
            {
                page.KeyPress16C!.Key34.Flags = flags;
                page.KeyPress16C.SetEnabled(false); // as when control is let go alone
                page.Step();
            }

            Assert.True(question.Open7C, $"{key:X} {flags:X}");
            Assert.Equal("", Shown(page, row, false)); // what was there is seen again at once
            Assert.False(page.Waits);
            Assert.Equal("OK", Encoding.ASCII.GetString(question.Name18C));
            Assert.Equal(key == 0 ? alone : Flat(Written(new EnbKeyChord { Key = key, Flags = flags }) + " is not allowed as a hot key!"), Flat(Lines(question)));
            Assert.True(question.OnAction(1));
            page.Step();
            Assert.False(question.Open7C);
            Assert.Equal(0u, mapping->Second.Value);
        }

        // Alt with another key too, a letter with two of them, and Escape that is not alone.
        foreach (var (key, flags) in new (ushort, ushort)[] { ('A', Control | Alt | Shift), (0x7A, Alt | Control | Shift), (0x1B, Control | Shift) })
        {
            Begin(row, false);
            Press(page, key, flags);
            Assert.False(question.Open7C);
            Assert.Equal((key, flags), (mapping->Second.Key, mapping->Second.Flags));
        }

        // A letter alone is one, whether something else has it or not.
        Begin(row, false);
        Press(page, 'A');
        if (question.Open7C)
        {
            Assert.Equal("YES_NO", Encoding.ASCII.GetString(question.Name18C));
            Assert.True(question.OnAction(2));
            page.Step();
        }
        else Assert.Equal('A', mapping->Second.Key);

        // Another press ends the waiting.
        Begin(row, true);
        Begin(row, false);
        Assert.Equal(Written(mapping->First).Trim(), Shown(page, row, true));
        Assert.True(page.OnAction(EnbOptionKeysWindow.KeyId) && page.Waits); // but not the gadget's own
        page.OnAction(EnbOptionKeysWindow.FirstGroup);
        Assert.False(page.Waits || page.KeyPress16C!.IsEnabled());
        // With the slider moved a row is the key that is seen there.
        page.OnAction(EnbOptionKeysWindow.FirstGroup);
        page.SliderB4!.SetValue(1f, false);
        page.OnAction(EnbOptionKeysWindow.SliderId);
        Assert.Equal(1, page.FirstB8);
        int below = Free(of, 0) - 1;
        Begin(below, false);
        Press(page, 0x79, Control | Alt | Shift);
        Assert.Equal(0x79, ((EnbKeyMapping*)of[below + 1])->Second.Key);
        page.OnAction(EnbOptionKeysWindow.FirstGroup);

        // A row without a key does nothing.
        int shortest = Enumerable.Range(0, 6).MinBy(g => KeysOf(keys, g).Length);
        var few = KeysOf(keys, shortest);
        if (few.Length < EnbOptionKeysWindow.Rows)
        {
            page.OnAction(EnbOptionKeysWindow.FirstGroup + Array.IndexOf([0, 3, 4, 1, 5, 2], shortest));
            Assert.True(page.OnAction(EnbOptionKeysWindow.FirstKey + few.Length) && !page.Waits);
        }

        // It is closed with its question.
        page.OnAction(EnbOptionKeysWindow.FirstGroup);
        Begin(row, true);
        Press(page, 0x2C);
        Assert.True(question.Open7C);
        page.Close();
        Assert.False(question.Open7C || page.Question178 is not null);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeysAreKeptOrTakenBack() => WithKeys((s, _, keys) =>
    {
        var disk = new Disk();
        nint[] of = KeysOf(keys, 0);
        int row = Free(of);
        uint Now() => ((EnbKeyMapping*)KeysOf(keys, 0)[row])->First.Value;
        uint before = Now(), chosen = 0x7B | (uint)(Control | Alt | Shift) << 16;
        EnbOptionKeysWindow Changed(EnbOptionKeysWindow page)
        {
            page.OnAction(EnbOptionKeysWindow.FirstKey + row);
            Press(page, 0x7B, Control | Alt | Shift);
            Assert.Equal(chosen, Now());
            s.Sounds.Clear();
            return page;
        }

        foreach (var (id, next) in new[] { (EnbOptionPage.ExitId, 0), (EnbOptionKeysWindow.Cancel, 1) })
        {
            var page = Changed(Page<EnbOptionKeysWindow>(s, 8));
            Assert.True(page.OnAction(id));
            Done(s, page, next);
            Assert.Equal((before, 0), (Now(), disk.Written));
        }

        // The two sets of control_keys.ini; the group stays, from its beginning.
        var sets = Page<EnbOptionKeysWindow>(s, 8);
        sets.OnAction(EnbOptionKeysWindow.FirstGroup + 1);
        var found = new List<string>();
        foreach (int id in (int[])[EnbOptionKeysWindow.Simulator, EnbOptionKeysWindow.PointAndClick])
        {
            Assert.False(sets.OnAction(id));
            string all = string.Join(" ", Enumerable.Range(0, 6).SelectMany(g => KeysOf(keys, g)).Select(k => $"{((EnbKeyMapping*)k)->First.Value:X}/{((EnbKeyMapping*)k)->Second.Value:X}"));
            keys.SetToDefaults(id == EnbOptionKeysWindow.Simulator);
            Assert.Equal(string.Join(" ", Enumerable.Range(0, 6).SelectMany(g => KeysOf(keys, g)).Select(k => $"{((EnbKeyMapping*)k)->First.Value:X}/{((EnbKeyMapping*)k)->Second.Value:X}")), all);
            Shows(sets, KeysOf(keys, 3), 0);
            found.Add(all);
        }

        Assert.NotEqual(found[0], found[1]);
        s.Sounds.Clear();
        sets.OnAction(EnbOptionKeysWindow.Cancel);
        Done(s, sets, 1);

        var kept = Changed(Page<EnbOptionKeysWindow>(s, 8));
        Assert.True(kept.OnAction(EnbOptionKeysWindow.Ok));
        Done(s, kept, 1);
        keys.Restore();
        Assert.Equal((chosen, 1), (Now(), disk.Written));

        // Asked for by the chat itself: no way back to the menu.
        s.Panel.CloseOptionsPage();
        foreach (int id in (int[])[EnbOptionKeysWindow.Cancel, EnbOptionKeysWindow.Ok])
        {
            var alone = new EnbOptionKeysWindow(s.Client, true);
            alone.Load();
            alone.SetView(s.View, true);
            alone.OnAction(id);
            Assert.Equal((0, 1, false), (s.Panel.NextPage108, alone.Value98, alone.Open7C));
            alone.SetView(null, false);
            alone.Release();
        }
    });

    /// <summary>Quiet frames make nothing, also while it waits for a key; a hundred rounds with a question leave no block and no handle.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredRoundsOfTheKeysLeaveNothing() => WithKeys((s, question, keys) =>
    {
        _ = new Disk();
        int row = Free(KeysOf(keys, 0));
        (int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        (int, int, int, int, uint, int, uint) before = default;
        for (int round = 0; round < 110; round++)
        {
            var page = Page<EnbOptionKeysWindow>(s, 8);
            for (int g = 0; g < 6; g++) page.OnAction(EnbOptionKeysWindow.FirstGroup + g);
            page.OnAction(EnbOptionKeysWindow.FirstGroup);
            if (round == 5) EnbAllocations.None(50, page.Step);
            page.OnAction(EnbOptionKeysWindow.FirstKey + row);
            if (round == 5) EnbAllocations.None(50, page.Step);
            Press(page, 0x2C);
            Assert.True(question.Open7C);
            s.Panel.CloseOptionsPage();
            Assert.False(question.Open7C);
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            if (round == 9) before = Now();
            if (round > 9 && round % 10 == 9) Assert.Equal((round, before), (round, Now()));
        }
    });
}
