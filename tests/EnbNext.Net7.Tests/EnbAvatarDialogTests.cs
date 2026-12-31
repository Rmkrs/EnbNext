using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Station = EnbNext.Net7.Tests.EnbAnalyzeWindowTests.Station;

namespace EnbNext.Net7.Tests;

/// <summary>Somebody asks what can be done for a ship that is out of order (ui_avatar_dialog.cpp), with the installed model TLI01A, its texts and styles. In the client: <see cref="EnbSClientSequenceTests"/>.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAvatarDialogTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public EnbAvatarDialogTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose() => EnbRslSoundSystem.LoadAudioResource = _soundsBefore;

    private static void With(Action<Rig, EnbItemsTestWorld, Station> body) => EnbAnalyzeWindowTests.With((rig, world, station, windows) =>
    {
        world.AddPlayer();
        var (personalities, tutorial, definitions) = (EnbPersonalityManager.Current, EnbTutorialManager.Current, new EnbReadFiles());
        EnbReadFiles.Looks = null;
        EnbTutorialManager.SetCurrent(new EnbTutorialManager(rig.Files));
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(rig.Files));
        rig.Said.Clear();
        s_sounds.Clear();
        try { body(rig, world, station); }
        finally
        {
            EnbPersonalityManager.SetCurrent(personalities);
            EnbTutorialManager.SetCurrent(tutorial);
            definitions.Dispose();
        }
    });

    /// <summary>The packet 0x90 as the server sends it: the looks of a person there is, what he says, the three answers and the last word to each.</summary>
    internal static EnbPacket* Question(string first, string last, string text, string[] answers, string[] words, int gender = 0)
    {
        var looks = EnbClientAvatarData.CreateDefault(0, 0, gender);
        var body = new EnbPacketTestFrame().Text("not used");
        byte[] Name(string name) => Encoding.ASCII.GetBytes(name.PadRight(0x14, '\0'));
        body.Byte(Name(first)).Byte(Name(last));
        foreach (var (at, size) in new[] { (0x08, 4), (0x0C, 2), (0x10, 0x10), (0x20, 14), (0x30, 0x6C), (0x9C, 0x10) }) body.Byte(looks.Bytes.AsSpan(at, size).ToArray());
        body.Text("").Byte(looks.Bytes.AsSpan(0xAC, 0x28).ToArray()).Text(text);
        foreach (string s in answers.Concat(words)) body.Text(s);
        return body.Make(0x90);
    }

    private static void Ask(EnbAvatarDialog dialog, string text, string[] answers, string[] words, string last = "")
    {
        var packet = Question("Hestia", last, text, answers, words);
        dialog.Show((EnbIncapacitanceDetailsPacket*)packet);
        EnbPacket.Delete(packet);
    }

    private static EnbAvatarDialog Make(EnbItemsTestWorld world, Station station)
    {
        var dialog = new EnbAvatarDialog(world);
        dialog.Load();
        dialog.SetView(station, false);
        return dialog;
    }

    private static void Free(EnbAvatarDialog dialog)
    {
        dialog.SetView(null, false);
        dialog.Release();
    }

    private static void Frame(Rig rig, EnbAvatarDialog dialog, EnbUiView view)
    {
        rig.Pass(20);
        if (dialog.PersonE4 is { } person) person.FE4++; // as if the frame before had been drawn
        view.UpdateView();
    }

    private static EnbInterfaceTextElementRenderObj Element(EnbAvatarDialog dialog, string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "_TLI01A_AV\0"), dialog.Mesh84.Model1C!);
    private static string Text(EnbAvatarDialog dialog, string name) => Rig.TextOf(Element(dialog, name)).TrimEnd();
    private static string Said(EnbAvatarDialog dialog) => string.Join("|", Enumerable.Range(0, 6).Select(i => Text(dialog, $"Talk{i:00}")));
    private static string Answers(EnbAvatarDialog dialog) => string.Join("|", Enumerable.Range(0, 5).Where(i =>
    {
        var button = dialog.GetButton(4 + i);
        Assert.Equal(button.IsEnabled(), !button.Object30!.IsHidden());
        return button.IsEnabled();
    }).Select(i => Text(dialog, $"WRAP_Answer{i:00}")));

    private static readonly string[] s_answers = ["Tow me", "Wait for help", "Nothing"], s_words = ["Hold on.", "We tell the others.", ""];

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsAreInTheInstalledModel() => With((rig, world, station) =>
    {
        var dialog = Make(world, station);
        Assert.Empty(rig.Said);
        var model = dialog.Mesh84.Model1C!;
        string[] parts = ["MORE", "SKILL", "TRADE", "EXIT", "ANSWER00", "ANSWER01", "ANSWER02", "ANSWER03", "ANSWER04"];
        string?[] texts = ["More", "Skill", "Trade", null, "WRAP_Answer00", "WRAP_Answer01", "WRAP_Answer02", "WRAP_Answer03", "WRAP_Answer04"];
        for (int i = 0; i < parts.Length; i++)
        {
            var part = model.GetSubObjectByName(parts[i]);
            var button = dialog.GetButton(i);
            Assert.True(part is not null, parts[i]);
            Assert.Same(part, button.Object30);
            Assert.Equal((parts[i], 0x55u, 3u, i >= 3, i < 3), (parts[i], button.EventMask10, button.Looks60, button.IsEnabled(), part.IsHidden()));
            if (texts[i] is { } text)
            {
                Assert.Same(Element(dialog, text), button.Text34);
                Assert.Equal((part.GetStaticSortLevel() - 1, i < 3), (button.Text34!.GetStaticSortLevel(), button.Text34.IsHidden()));
            }
            else Assert.Null(button.Text34);
            part.ReleaseRef();
        }
        foreach (string name in new[] { "TALK00", "PICTURE" })
        {
            var part = model.GetSubObjectByName(name);
            Assert.True(part is not null, name);
            part.ReleaseRef();
        }
        Assert.NotNull(EnbInterfaceLayoutMap.Instance!.Files.Find("fc_tli01a.ini"));
        Assert.Equal((-1, false), (dialog.GetAnswer(), dialog.Open7C));
        for (int id = 1; id < 12; id++) Assert.Equal(id is 1 or >= 4 and <= 9, dialog.OnAction(id));
        EnbRenderObjClass[] held = [.. Enumerable.Range(0, 6).Select(i => (EnbRenderObjClass)Element(dialog, $"Talk{i:00}"))];
        Free(dialog);
        Assert.All(held, text => Assert.Equal(0, text.RefCount));
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fc_tli01a.ini"));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuestionIsAnswered() => With((rig, world, station) =>
    {
        var dialog = Make(world, station);
        string words = string.Join(' ', Enumerable.Range(0, 20).Select(i => $"word{i:00}"));
        Ask(dialog, words, s_answers, s_words, "Vale");
        var person = dialog.PersonE4!;
        Assert.Equal((true, "message_1.wav", "Hestia Vale", "Tow me|Wait for help|Nothing", -1), (dialog.Open7C, string.Join(",", s_sounds), Text(dialog, "NAME"), Answers(dialog), dialog.GetAnswer()));
        string[] lines = Said(dialog).Split('|');
        Assert.Equal((words, true, true), (string.Join(' ', lines.Where(static s => s.Length != 0)), lines[1].Length != 0, lines[0].Length < words.Length));
        var part = dialog.Mesh84.Model1C!.GetSubObjectByName("TALK00")!;
        var wrap = new EnbTextWrap { Font28 = Element(dialog, "Talk00").Font };
        fixed (byte* text = Encoding.ASCII.GetBytes(words + "\0")) wrap.Wrap(text, part.GetBoundingBox().Extent.X * 2f * 0.95f, 0);
        Assert.Equal(Encoding.ASCII.GetString(EnbGadget.TextOf(wrap.Line(0))).TrimEnd(), lines[0]);
        wrap.Destruct();
        part.ReleaseRef();
        Assert.Same(person, dialog.PictureD4!.Person2C);
        Assert.Equal((false, false, true), (Element(dialog, "Reply").IsHidden(), dialog.GetButton(0).IsEnabled(), dialog.GetButton(0).Object30!.IsHidden()));
        int before = dialog.GetButton(3).Object30!.GetStaticSortLevel() - 1;
        Assert.Equal((before, before), (Element(dialog, "NAME").GetStaticSortLevel(), Element(dialog, "Reply").GetStaticSortLevel()));
        Assert.Equal(0, person.F220); // he speaks
        for (int i = 0; i < 5; i++) Frame(rig, dialog, station);
        Assert.True(dialog.Open7C);

        // While it is open another question changes the lines, not the answers that are shown and not who is seen.
        Ask(dialog, "Well?", ["Other"], ["b", "c", "d", "e", "f"]);
        Assert.Equal(("Well?|||||", "Tow me|Wait for help|Nothing", "Hestia"), (Said(dialog), Answers(dialog), Text(dialog, "NAME")));
        Assert.Same(person, dialog.PictureD4.Person2C);
        Assert.NotSame(person, dialog.PersonE4);
        dialog.Close();
        Assert.Null(dialog.PictureD4.Person2C);

        s_sounds.Clear();
        Ask(dialog, "Well?", s_answers, s_words);
        for (int i = 0; i < 5000 && dialog.PersonE4!.F220 == 0; i++) Frame(rig, dialog, station);
        Assert.NotEqual(0, dialog.PersonE4!.F220); // he has asked
        s_sounds.Clear();
        Assert.True(dialog.OnAction(6));
        Assert.Equal(0, dialog.PersonE4.F220);
        Assert.Equal((1, "fontclick.wav", "We tell the others.|||||", "", true), (dialog.GetAnswer(), string.Join(",", s_sounds), Said(dialog), Answers(dialog), Element(dialog, "Reply").IsHidden()));
        Assert.Equal((true, true, false), (dialog.Open7C, dialog.GetButton(0).IsEnabled(), dialog.GetButton(0).Object30!.IsHidden()));
        // He says it to its end, and it closes.
        int frames = 0;
        while (dialog.Open7C && frames < 5000)
        {
            Assert.Equal(0, dialog.PersonE4!.F220);
            Frame(rig, dialog, station);
            frames++;
        }
        Assert.InRange(frames, 5, 4999);
        Assert.Equal((1, false), (dialog.GetAnswer(), dialog.PersonE4!.F220 == 0));

        // Or the player does not wait for that.
        Ask(dialog, "Well?", s_answers, s_words);
        Assert.Equal((-1, false), (dialog.GetAnswer(), dialog.GetButton(0).IsEnabled()));
        dialog.OnAction(5);
        Frame(rig, dialog, station);
        s_sounds.Clear();
        dialog.OnAction(1);
        Assert.Equal((0, false, "Roll_Select02b.wav"), (dialog.GetAnswer(), dialog.Open7C, string.Join(",", s_sounds)));
        // To the last answer he has nothing to say.
        Ask(dialog, "Well?", s_answers, s_words);
        dialog.OnAction(7);
        Assert.Equal((2, false, "Well?|||||"), (dialog.GetAnswer(), dialog.Open7C, Said(dialog)));
        // No answer.
        Ask(dialog, "Well?", ["", "Wait", ""], s_words);
        Assert.Equal("Wait", Answers(dialog));
        dialog.OnAction(4);
        Assert.Equal((-1, false), (dialog.GetAnswer(), dialog.Open7C));
        dialog.Show(null);
        Assert.False(dialog.Open7C);
        Assert.Empty(rig.Said);

        // Freed while it is open, in no view.
        dialog.SetView(null, false);
        Ask(dialog, "Well?", s_answers, s_words);
        dialog.PersonE4!.FE4++;
        rig.Said.Clear();
        while (dialog.Count3C > 0) dialog.Release();
        Assert.Contains($"{0x55}", rig.Said);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItLeavesNothingBehindAndAFrameMakesNoGarbage() => With((rig, world, station) =>
    {
        void Round(int i)
        {
            var dialog = Make(world, station);
            Ask(dialog, "Your ship is out of order, and nobody is near.", s_answers, s_words);
            Frame(rig, dialog, station);
            Ask(dialog, "Well?", s_answers, s_words);
            dialog.OnAction(5 + i % 3);
            Frame(rig, dialog, station);
            dialog.Close();
            Free(dialog);
            s_sounds.Clear();
            rig.Said.Clear();
        }
        uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        for (int i = 0; i < 12; i++) Round(i);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C!.GroupCount);
        for (int i = 0; i < 24; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C.GroupCount));

        var open = Make(world, station);
        Frame(rig, open, station);
        EnbAllocations.None(300, () => Frame(rig, open, station));
        Ask(open, "Well?", s_answers, s_words);
        for (int i = 0; i < 30; i++) Frame(rig, open, station);
        long least = long.MaxValue;
        for (int i = 0; i < 300; i++)
        {
            long at = GC.GetAllocatedBytesForCurrentThread();
            Frame(rig, open, station);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - at);
        }
        Assert.Equal(0, least); // more only in a frame in which the person begins a movement
        open.Close();
        Free(open);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AskedAgainItIsAsNew() => With((rig, world, station) =>
    {
        var (dialog, other) = (Make(world, station), Make(world, station));
        Assert.Equal(10, dialog.Gadgets64.Count); // nine buttons and the back
        // The looks of its parts are its own.
        for (int i = 0; i < 9; i++)
        {
            var (mine, its) = (dialog.GetButton(i).Object30!.GetMaterialInfo(), other.GetButton(i).Object30!.GetMaterialInfo());
            if (mine.VertexMaterials.Count > 0) Assert.NotSame(mine.VertexMaterials[0], its.VertexMaterials[0]);
            mine.ReleaseRef();
            its.ReleaseRef();
        }
        Free(other);
        Ask(dialog, "Well?", s_answers, s_words);
        dialog.OnAction(5);
        Assert.Equal((true, false), (Element(dialog, "Reply").IsHidden(), dialog.GetButton(0).Object30!.IsHidden()));
        dialog.OnAction(1);
        s_sounds.Clear();
        dialog.Close(); // it is
        Assert.Empty(s_sounds);
        Ask(dialog, "Well?", s_answers, s_words);
        Assert.Equal((false, true, false), (Element(dialog, "Reply").IsHidden(), dialog.GetButton(0).Object30!.IsHidden(), dialog.GetButton(0).IsEnabled()));
        // He asks to the end, and waits for an answer.
        for (int i = 0; i < 5000 && dialog.PersonE4!.F220 == 0; i++) Frame(rig, dialog, station);
        Assert.NotEqual(0, dialog.PersonE4!.F220);
        for (int i = 0; i < 5; i++) Frame(rig, dialog, station);
        Assert.True(dialog.Open7C);
        dialog.Close();
        Free(dialog);
        rig.Said.Clear();
    });
}
