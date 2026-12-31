using System.Globalization;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Somebody of a station who walks about by himself (0078A910..0078BEA0), against retail's own listing (<see cref="EnbAmbientAvatarTraceTests"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAmbientAvatarTests
{
    private static EnbMatrix3D At(float x, float y = 0f) => new() { M11 = 1f, M22 = 1f, M33 = 1f, M14 = x, M24 = y };

    private static void With(Action<EnbInstalledInterfaceRig, EnbClientAvatarData> body) => EnbCharacterViewTests.With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        var random = EnbGameRandom.Bdbb84;
        var data = EnbClientAvatarData.Copy(view.People3B8[10]!.AvatarData);
        data.Bytes[0x20] = 3;       // +0x118: the one whose movements 200 to 206 are installed
        body(rig, data);
        EnbGameRandom.Bdbb84 = random;
        EnbCharacterViewTests.Drop(view);
    });

    private static void AddAction(EnbAmbientAvatarObject person, string line)
    {
        string[] a = line.Split(':');
        int N(int i) => int.Parse(a[i], CultureInfo.InvariantCulture);
        fixed (byte* model = Encoding.Latin1.GetBytes(a[3] + "\0"), animation = Encoding.Latin1.GetBytes(a[4] + "\0")) person.AddAction(N(0), N(1), N(2), model, animation);
    }

    private static string Hex(float f) => BitConverter.SingleToUInt32Bits(f).ToString("x8");

    [InstalledRetailFact(windowsOnly: true)]
    public void HeDecidesAsRetailDoes() => With((rig, data) =>
    {
        Replay(rig, data, false);       // the files are read
        Replay(rig, data, true);
    });

    private static void Replay(EnbInstalledInterfaceRig rig, EnbClientAvatarData data, bool counts)
    {
        string[] lines = EnbAmbientAvatarTraceTests.Trace.ReplaceLineEndings("\n").Split('\n');
        int steps = 0, acts = 0, things = 0, ends = 0;
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        EnbAmbientAvatarObject? person = null;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith('#'))
            {
                person?.ReleaseRef();
                if (counts) Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
                string[] who = lines[++i].Split('|');
                person = new EnbAmbientAvatarObject(3, data, null) { IsSequential = who[0] == "1" };
                person.FBC?.ReleaseRef();
                person.FBC = null;      // the tool's person has no face, whose keys would draw from the same chance
                foreach (string x in who[1].Split(',')) person.AddPlace(At(int.Parse(x, CultureInfo.InvariantCulture)));
                if (who[2].Length > 0) foreach (string x in who[2].Split(',')) person.AddPlaceBefore(At(int.Parse(x, CultureInfo.InvariantCulture)));
                int[] habits = [.. who[3].Split(',').Select(x => int.Parse(x, CultureInfo.InvariantCulture))];
                person.SetHabits(habits[0], habits[1], habits[2], habits[3]);
                if (who[4].Length > 0) foreach (string action in who[4].Split(';')) AddAction(person, action);
                continue;
            }

            if (lines[i] == "there")
            {
                person!.ClearWay(false);
                continue;
            }

            person!.IsHeld = lines[i] == "hold";
            if (person.IsHeld) i++;
            string[] step = lines[i].Split(" = "), given = step[0].Split(' '), retail = step[1].Split(' ', 7);
            var before = person.Thing;
            before?.AddRef();
            EnbGameRandom.Bdbb84 = new EnbRandomClass(uint.Parse(given[0], CultureInfo.InvariantCulture));
            rig.Pass(uint.Parse(given[1], CultureInfo.InvariantCulture));
            (person.F220, person.F208) = (byte.Parse(given[2], CultureInfo.InvariantCulture), 0);
            person.ActByHimself();
            List<float> way = [];
            for (var node = person.Way318.First; node != person.Way318.Head; node = node->Next) way.Add(node->Value.At[3]);
            string found = $"{Hex(person.Clock.Time)} {Hex(person.Clock.Waits)} {person.Place} {(person.IsFirst ? 1 : 0)} {person.F208}{person.F220} {(way.Count == 0 ? "-" : string.Join(',', way))}";
            Assert.Equal((i, string.Join(' ', retail[..6])), (i, found));
            string said = retail[6];
            steps++;
            if (said.Contains("act ", StringComparison.Ordinal))
            {
                acts++;
                string number = said[(said.IndexOf("act ", StringComparison.Ordinal) + 4)..].Split(',')[0];
                Assert.Contains(person.FC0, a => a?.GetName()?.EndsWith("-" + number, StringComparison.Ordinal) == true);
            }

            bool isThere = said.Contains("thing ", StringComparison.Ordinal);
            if (isThere) things++;
            if (said != "-") Assert.Equal(isThere, person.Thing is not null);
            if (person.Thing is { } thing)
            {
                Assert.Equal("bottlep", thing.GetName(), ignoreCase: true);
                Assert.Same(person.F2BC, thing.GetContainer());
            }

            if (said.StartsWith("stops", StringComparison.Ordinal))
            {
                ends++;
                Assert.NotNull(before);
                Assert.Null(before.GetContainer());
                Assert.Equal(1, before.RefCount);
            }

            before?.ReleaseRef();
        }

        person!.ReleaseRef();
        if (counts) Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        Assert.True(steps > 150 && acts > 20 && things > 10 && ends > 10, $"{steps} steps, {acts} actions, {things} things, {ends} gone");
    }

    /// <summary>Through his frame: he goes about, does things and comes back; one of another kind, or one who is held, does not.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeWalksAboutByHimself() => With((rig, data) =>
    {
        EnbGameRandom.Bdbb84 = new EnbRandomClass(20);
        EnbAmbientAvatarObject Make(int kind)
        {
            var made = new EnbAmbientAvatarObject(kind, data, null);
            made.AddPlace(At(0f));
            made.AddPlace(At(30f, 3f));     // not in one line: what lies exactly behind a person is never turned to, in retail too (00788D13: the turn is as large as the side)
            made.AddPlace(At(28f, 30f));
            made.SetHabits(1, 3, 50, 50);
            AddAction(made, "205:0:99:bottlep:bottlep.bottlepanim-205");
            made.SetTransform(At(0f));
            made.SetF204(1);
            made.BeginToWait();
            return made;
        }

        var person = Make(3);
        var other = Make(2);
        HashSet<int> places = [];
        int things = 0, frames = 0;
        float far = 0f;
        void Frame()
        {
            rig.Pass(33);
            EnbWW3D.FrameCount++;
            person.AnimateFrame();
            other.AnimateFrame();
        }

        for (; frames < 9000 && !(places.Count == 3 && things > 100); frames++)
        {
            Frame();
            places.Add(person.Place);
            if (person.Thing is not null) things++;
            far = Math.Max(far, person.F330[3]);
        }

        Assert.Equal((3, true), (places.Count, things > 100));
        Assert.InRange(far, 25f, 40f);
        Assert.Equal((0, 0f, 0), (other.Place, other.F330[3], other.Way318.Count));
        Assert.Null(other.Thing);

        // Held he goes to where he was going, and no further.
        for (int i = 0; i < 9000 && person.Thing is null; i++) Frame();
        Assert.NotNull(person.Thing);
        person.SetGoesOn(false);
        Assert.Null(person.Thing);
        for (int i = 0; i < 1500; i++) Frame();
        int place = person.Place;
        for (int i = 0; i < 1500; i++) Frame();
        Assert.Equal((place, 0, true), (person.Place, person.Way318.Count, person.Thing is null));
        person.SetGoesOn(true);
        for (int i = 0; i < 1500 && person.Place == place && person.Thing is null; i++) Frame();
        Assert.True(person.Place != place || person.Thing is not null);

        // His time begins anew, with a new draw.
        for (int i = 0; i < 3000 && person.Clock.Time == 0f; i++) Frame();
        Assert.True(person.Clock.Time > 0f);
        EnbGameRandom.Bdbb84 = new EnbRandomClass(5);
        float waits = new EnbRandomClass(5).Pick(1, 3);
        person.BeginToWait();
        Assert.Equal((0f, waits), person.Clock);
        person.ReleaseRef();
        other.ReleaseRef();
    });

    /// <summary>Fewer points before the places than places: retail reads behind the list. He stands still, and it is reported; with one more than places he goes as retail does.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WithTooFewPointsBeforeThePlacesHeStands() => With((rig, data) =>
    {
        foreach (bool inOrder in new[] { false, true })
            foreach (int before in new[] { 1, 4, 5, 6 })
            {
                var person = new EnbAmbientAvatarObject(3, data, null) { IsSequential = inOrder };
                for (int k = 0; k < 5; k++) person.AddPlace(At(k));
                for (int k = 0; k < before; k++) person.AddPlaceBefore(At(k + 100));
                var walk = typeof(EnbAmbientAvatarObject).GetMethod("WalkByWay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.CreateDelegate<Action>(person);
                rig.Said.Clear();
                for (int i = 0; i < 20; i++) walk();
                if (before < 5)
                {
                    Assert.Equal((0, 0, 20), (person.Way318.Count, person.Place, rig.Said.Count));
                    Assert.All(rig.Said, line => Assert.StartsWith("0", line, StringComparison.Ordinal));
                }
                else
                {
                    Assert.NotEqual(0, person.Way318.Count);
                    Assert.Empty(rig.Said);
                }

                person.ReleaseRef();
            }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothing() => With((rig, data) =>
    {
        uint blocks = 0;
        int handles = 0;
        for (int i = 0; i < 100; i++)
        {
            var person = new EnbAmbientAvatarObject(3, data, null);
            for (int k = 0; k < 5; k++)
            {
                person.AddPlace(At(k));
                person.AddPlaceBefore(At(k + 100));
                AddAction(person, "205:0:99:bottlep with a name that is long enough:bottlep.bottlepanim-205");
            }

            Assert.Equal((5, "bottlep with a name that is long enough"), (person.Actions.Length, person.Actions[4].Model.ToString()));
            person.ReleaseRef();
            var (used, live) = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live);
            if (i > 0) Assert.Equal((blocks, handles), (used, live));
            (blocks, handles) = (used, live);
        }
    });
}
