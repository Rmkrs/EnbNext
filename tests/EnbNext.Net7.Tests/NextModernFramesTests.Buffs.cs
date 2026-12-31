using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The buffs under both frames, and their cards, beside the earlier client's.</summary>
public sealed unsafe partial class NextModernFramesTests
{
    /// <summary>What a server would say of a buff, its parts in any order.</summary>
    private sealed record Told(int Slot, string Kind, long Until = 0, bool Permanent = false, string Scrub = "", params (string Who, string What, int Much, long Until, bool Counts)[] Parts);

    /// <summary>All the buffs of a ship: those of the client, and the same for the earlier client's.</summary>
    private static void Tell(EnbClientGameObject obj, params Told[] all)
    {
        var list = &Ship(obj)->BuffArray;
        for (int i = 0; i < 15; i++)
        {
            var buff = (EnbBuffAuxData*)list->Begin[i];
            var one = all.FirstOrDefault(t => t.Slot == i);
            Set(&buff->BuffType, one?.Kind ?? "");
            Set(&buff->ScrubTypeName, one?.Scrub ?? "");
            buff->IsPermanent.Value = (byte)(one?.Permanent == true ? 1 : 0);
            buff->BuffRemovalTime.Value = one?.Until ?? 0;
            for (int p = 0; p < 5; p++)
            {
                var part = (EnbBuffElementAuxData*)buff->Elements.Begin[p];
                var from = one is not null && p < one.Parts.Length ? one.Parts[p] : ("", "", 0, 0, false);
                Set(&part->SourceEntity, from.Item1);
                Set(&part->SourceObject, from.Item2);
                part->Magnitude.Value = from.Item3;
                part->ExpirationTime.Value = from.Item4;
                part->IsActive.Value = (byte)(from.Item5 ? 1 : 0);
            }
            buff->Object.Property.State = 2;
        }
        list->Property.State = 2;
    }

    /// <summary>The cards of all the buffs that are seen.</summary>
    private static int Cards(string what, Both b, EnbOwnWindow window)
    {
        int cards = 0;
        foreach (var hit in window.Hits.Where(h => h.Part == EnbOwnUnit.Buff).ToArray())
        {
            b.PointAt(window, hit.Part, hit.Index);
            Assert.Equal((hit.Part, hit.Index), window.Hover);
            var here = window.CardNow;
            Assert.NotNull(here);
            Assert.Same(here, window.CardNow);
            b.Compare(what + " on " + hit.Index, 0);
            cards++;
        }
        b.Point(new(1, 1));
        return cards;
    }

    private readonly record struct BuffKind(string Type, string Name);

    // Those of buffdef.ini, by their names.
    private static BuffKind[] Kinds(Both b)
    {
        b.Compare("first", 0);
        using var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(EnbClientGameObject.Files!, "buffdef.ini"));
        var kinds = new List<BuffKind>();
        while (ini.FindSection(Encoding.ASCII.GetBytes("BUFF-" + kinds.Count)) is { } section)
            kinds.Add(new(Text(section, "BuffType"), Text(section, "BuffToolTip")));
        static string Text(EnbIniSection section, string entry) => EnbIniClass.FindEntry(section, Encoding.ASCII.GetBytes(entry)) is { } found ? Encoding.Latin1.GetString(found.Value) : "";
        return [.. kinds.DistinctBy(static k => k.Type).OrderBy(static k => k.Type, StringComparer.Ordinal)];
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void TheBuffsStandUnderBothFrames(double scale) => With(b =>
    {
        Someone(b);
        var obj = Aim(b, 60, 0, "", false, default);
        Set(&Ship(obj)->Name, "Drone");
        Vitals(obj, 40f, 100f, .5f, 200f);
        b.Before = () => Lines(b);
        b.Compare("none at all");
        var kinds = Kinds(b);
        long now = b.Client.FrameTime;
        (string, string, int, long, bool)[] many =
        [
            ("", "a thing", 5, now + 100, false), ("Zoe", "a weak one", 1, now + 100, true), ("", "", 9, 0, true), ("anna", "the strong one", 7, now + 100, true), ("Bert", "the strong one", 7, now + 100, true),
        ];
        Told[] some =
        [
            new(0, kinds[0].Type, now + 7_300_000, Parts: many), new(1, kinds[1].Type, now + 3_600_000), new(2, kinds[2].Type, now + 3_598_000, Scrub: "Stealth"), new(3, "No such kind", now + 100_000), new(4, kinds[3].Type, 0, true, "", many[0]),
            new(6, kinds[4].Type, 0), new(7, kinds[5].Type, now + 1_500), new(9, kinds[6].Type, now + 61_000, Parts: [many[0], many[1]]), new(14, kinds[7].Type, -1, true),
        ];
        Tell(b.Player, some);
        Tell(obj, some[..5]);
        b.Compare("some");
        Assert.Equal([0, 1, 2, 4, 7, 9, 14], b.Self.Hits.Where(h => h.Part == EnbOwnUnit.Buff).Select(h => h.Index));
        Assert.Equal(7 + 4, Cards("some", b, b.Self) + Cards("some of the target", b, b.Target));
        // As time goes: another number under them, and gone when it has come.
        foreach (uint passed in new uint[] { 500, 700, 800, 400, 3000, 56_000, 2000, 1000, 3_600_000, 4_000_000 })
        {
            b.Compare("after " + passed, passed);
            Cards("after " + passed, b, b.Self);
        }
        Assert.Equal([4, 14], b.Self.Hits.Where(h => h.Part == EnbOwnUnit.Buff).Select(h => h.Index));
        // The card of the one the mouse rests on counts too.
        Tell(b.Player, new Told(3, kinds[9].Type, b.Client.FrameTime + 100_000));
        b.Compare("counts");
        b.PointAt(b.Self, EnbOwnUnit.Buff, 3);
        for (int i = 0; i < 3; i++)
        {
            b.Compare("counts " + i, 1000);
        }
        b.Point(new(1, 1));
        // One goes, one comes, one is another one, one has more that gives it, one lasts longer.
        now = b.Client.FrameTime;
        some = [new(0, kinds[8].Type, now + 9000, Parts: many[..2]), new(4, kinds[3].Type, 0, true, "", [many[0], many[1], many[3]]), new(8, kinds[1].Type, now + 5000)];
        Tell(b.Player, some);
        b.Compare("others");
        Assert.Equal(3, Cards("others", b, b.Self));
        Tell(b.Player, some = [some[0] with { Until = now + 90_000 }, some[1] with { Scrub = "Gravity" }, some[2] with { Permanent = true }]);
        b.Compare("longer");
        Assert.Equal(3, Cards("longer", b, b.Self));
        // Only one more that gives it, and only another one, while the mouse is on it.
        some = [new(4, kinds[3].Type, 0, true, "", many[0])];
        Tell(b.Player, some);
        b.Compare("one gives it");
        b.PointAt(b.Self, EnbOwnUnit.Buff, 4);
        foreach (var parts in new[] { [many[0], many[1]], new[] { many[0], many[3] } })
        {
            Tell(b.Player, some = [some[0] with { Parts = parts }]);
            b.Compare("another gives it", 0);
        }
        b.Point(new(1, 1));
        // More than two rows have room for: fifteen, beside large buttons.
        var all = Enumerable.Range(0, 15).Select(i => new Told(i, kinds[i].Type, now + 50_000 * (i + 1))).ToArray();
        Tell(b.Player, all);
        Tell(obj, all);
        b.Compare("all");
        Assert.Equal(30, Cards("all", b, b.Self) + Cards("all of the target", b, b.Target));
        b.Answer(60, EnbVerbs.Scan, EnbVerbs.Group, EnbVerbs.Trade, EnbVerbs.Follow);
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-buffs-" + Guid.NewGuid().ToString("N"));
        var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
        layout.SetContext(false, b.Desk.Size);
        layout.Begin();
        layout.Create("Mine", false);
        layout.SetOption("TargetFrame/Verbs=200", true);
        Assert.True(layout.Save(), layout.Error);
        b.Desk.Layout = layout;
        b.Compare("beside large buttons");
        int seen = b.Target.Hits.Count(h => h.Part == EnbOwnUnit.Buff);
        Assert.True(seen is > 0 and < 15, seen.ToString());
        Directory.Delete(folder, true);
        // A click on one does nothing.
        b.PointAt(b.Self, EnbOwnUnit.Buff, 3);
        foreach (ushort button in new ushort[] { 1, 2 })
        {
            b.Press(button);
            b.Press(button, true);
        }
        Assert.Empty(b.Client.Sent);
        Assert.False(b.Desk.Menu.IsOpen);
        Tell(obj);
        Tell(b.Player);
        b.Point(new(1, 1));
        b.Compare("none any more");
        Assert.DoesNotContain(b.Self.Hits, h => h.Part == EnbOwnUnit.Buff);
    }, scale);

    [InstalledRetailFact(windowsOnly: true)]
    public void EachKindHasItsPictureAndItsWords() => With(b =>
    {
        Someone(b);
        var kinds = Kinds(b);
        Assert.True(kinds.Length > 40, kinds.Length.ToString());
        int cards = 0;
        for (int at = 0; at < kinds.Length; at += 15)
        {
            Tell(b.Player, [.. kinds.Skip(at).Take(15).Select((k, i) => new Told(i, k.Type, 0, true))]);
            b.Compare("from " + at);
            var here = b.Self.Elements.OfType<EnbOwnModel>().Where(m => m.Bounds.Width == m.Bounds.Height).ToList();
            NextFixed.Is(here.Count);
            for (int i = 0; i < here.Count; i++) NextFixed.Is(here[i].Design);
            cards += Cards("from " + at, b, b.Self);
        }
        Assert.True(cards > kinds.Length - 5, $"{cards} of {kinds.Length}");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheCardSaysWhatThePlayerDidForIt() => With(b =>
    {
        Someone(b);
        EnbSkillNames.Forget();
        EnbSkillAbilities.Release();
        var kinds = Kinds(b);
        var skills = &((EnbLocalPlayerAuxData*)b.Client.LocalPlayer.Player)->RPGInfo.Skills;
        skills->Property.State = 1;
        void Learn(string name, int level)
        {
            fixed (byte* text = Encoding.Latin1.GetBytes(name + "\0")) Set(&((EnbSkillAuxData*)skills->Begin[EnbSkillNames.Find(text)])->Level, level);
        }
        string? Said(int slot)
        {
            b.Compare("givers", 0);
            b.Point(new(1, 1)); // what the mouse is on is asked when it moves
            b.PointAt(b.Self, EnbOwnUnit.Buff, slot);
            var last = b.Self.CardNow!.Sections.LastOrDefault();
            return last is { Heading: { } heading } && heading.StartsWith("From ", StringComparison.Ordinal) ? heading + ": " + last.Lines[0].Text : null;
        }
        void Has(params Told[] all)
        {
            Tell(b.Player, all);
            b.Point(new(1, 1));
            b.Compare("has", 0);
        }
        void UsedItem(string name, params EnbItemSpecial[] effects)
        {
            b.Self.Gave.UsedItem(name, effects, b.Client.FrameTime);
        }
        void UsedAbility(int id)
        {
            b.Self.Gave.UsedAbility(id, b.Client.FrameTime);
        }
        string a = kinds[0].Type, c = kinds[1].Type;
        b.Compare("begin");
        // An item, by how long its effect lasts.
        long now = b.Client.FrameTime;
        EnbItemSpecial minute = new("Effect: Turbo (Activate)", "Turns faster for 1.5 minutes."), long_ = new("Hull", "Mends For 1 hour"), none = new("Effect: Power", "Adds 2 power."), odd = new("Effect: Odd", "Only for show for 20 seconds");
        UsedItem("Turbo Box", minute, long_, none);
        Has(new Told(0, a, now + 95_000), new Told(1, c, now + 3_600_000));
        Assert.Equal("From Turbo Box: Turbo (Activate)", Said(0));
        Assert.Equal("From Turbo Box: Hull", Said(1));
        // Once is enough: the next one of that length has another giver.
        Has(new Told(0, a, now + 95_000), new Told(1, c, now + 3_600_000), new Told(2, a, now + 96_000));
        Assert.Null(Said(2));
        Assert.Equal("From Turbo Box: Turbo (Activate)", Said(0));
        // Two that fit: none. Nor one that is too long, or that never ends.
        UsedItem("Twins", minute, minute);
        Has(new Told(3, a, now + 90_000));
        Assert.Null(Said(3));
        UsedItem("Odd", odd);
        Has(new Told(4, a, now + 35_001), new Told(5, c, now + 36_000), new Told(6, c, 0, true));
        Assert.Null(Said(6));
        Assert.Null(Said(5));
        Assert.Null(Said(4));
        Has(new Told(4, a, now + 35_000));
        Assert.Equal("From Odd: Odd", Said(4));
        // One that never ends is nobody's, whatever the server says of its end.
        UsedItem("Turbo Box", minute);
        Has(new Told(7, a, now + 90_000, true));
        Assert.Null(Said(7));
        Has(new Told(8, a, now + 90_000));
        Assert.Equal("From Turbo Box: Turbo (Activate)", Said(8));
        // An item without such an effect changes nothing; a quarter of a minute later it is not that item's any more.
        UsedItem("Turbo Box", minute);
        UsedItem("Nothing", none);
        b.Compare("a while", 15_000);
        now = b.Client.FrameTime;
        Has(new Told(0, c, now + 90_000));
        Assert.Equal("From Turbo Box: Turbo (Activate)", Said(0));
        UsedItem("Turbo Box", minute);
        b.Compare("too long", 15_001);
        now = b.Client.FrameTime;
        Has(new Told(0, a, now + 90_000));
        Assert.Null(Said(0));
        // An ability, by its name or that of its skill.
        string Kind(int ability) => Encoding.Latin1.GetString(EnbSkillAbilities.Get(ability).Name00.Span);
        string SkillOf(int ability) => Encoding.Latin1.GetString(EnbGadget.TextOf(EnbSkillNames.GetName(EnbSkillAbilities.Get(ability).Skill14)));
        bool Fits(string name, BuffKind k) => name.Equals(k.Type.Replace('_', ' ').Trim(), StringComparison.OrdinalIgnoreCase) || name.Equals(k.Name.Trim(), StringComparison.OrdinalIgnoreCase);
        var gives = Enumerable.Range(0, EnbSkillAbilities.Count).Where(i => EnbSkillAbilities.Get(i).Skill14 >= 0).SelectMany(i => kinds.Where(k => Fits(Kind(i), k) || Fits(SkillOf(i), k)).Take(1).Select(k => (Ability: i, k.Type))).ToList();
        Assert.True(gives.Count > 5, gives.Count.ToString());
        int told = 0;
        foreach (var (ability, kind) in gives)
            foreach (int level in new[] { 0, 3 })
            {
                Learn(SkillOf(ability), level);
                now = b.Client.FrameTime += 1;
                UsedAbility(ability);
                Has(new Told(0, kind, now + 500_000), new Told(1, kind, now + 600_000));
                Assert.Equal($"From your {Kind(ability)}: {SkillOf(ability)}{(level > 0 ? " level 3" : "")}", Said(0));
                // The second is another's; unless a skill that works by itself is called so.
                if (Said(1) is not null) told++;
                Learn(SkillOf(ability), 0);
            }
        // Another buff than the ability gives; too late.
        UsedAbility(gives[0].Ability);
        string other = kinds.First(k => !Fits(Kind(gives[0].Ability), k) && !Fits(SkillOf(gives[0].Ability), k)).Type;
        Has(new Told(2, other, now + 700_000));
        Assert.Null(Said(2));
        b.Compare("too late", 15_001);
        Has(new Told(2, gives[0].Type, b.Client.FrameTime + 700_000));
        Assert.Null(Said(2));
        // A skill that works by itself.
        int passive = 0;
        string his = "", itsSkill = "";
        foreach (var kind in kinds)
        {
            int skill = -1;
            foreach (string name in new[] { kind.Type.Replace('_', ' ').Trim(), kind.Name.Trim() })
                fixed (byte* text = Encoding.Latin1.GetBytes(name + "\0")) if (skill < 0) skill = EnbSkillNames.Find(text);
            if (skill < 0) continue;
            string called = Encoding.Latin1.GetString(EnbGadget.TextOf(EnbSkillNames.GetName(skill)));
            foreach (int level in new[] { 0, 1, 7 })
            {
                Learn(called, level);
                Has();
                Has(new Told(2, kind.Type, 0, true));
                string? said = Said(2);
                bool alone = !EnbSkillAbilities.OfSkill(skill).Abilities.ToArray().Any(x => x.IsActivated1C);
                Assert.Equal(alone && level > 0 ? $"From your {called} skill: Level {level}" : null, said);
                if (said is not null) (passive, his, itsSkill) = (passive + 1, kind.Type, called);
            }
            Learn(called, 0);
        }
        Assert.True(passive > 0, $"{passive} {told}");
        // By the kind alone, whose words are parted by lines there.
        Assert.Equal("From your Combat Trance skill", new EnbOwnBuffGivers(_ => 3).Passive(new EnbOwnBuff(0) { Kind = "Combat_Trance", Called = "Another", IsKnown = true })?.Heading);
        // The target's say nothing of him.
        var obj = Aim(b, 60, 0, "", false, default);
        Vitals(obj, 40f, 100f, .5f, 200f);
        b.Before = () => Lines(b);
        now = b.Client.FrameTime;
        UsedItem("Turbo Box", minute);
        Learn(itsSkill, 3);
        Tell(obj, new Told(0, a, now + 90_000), new Told(1, his, 0, true));
        b.Compare("the target's");
        Assert.Equal(2, Cards("the target's", b, b.Target));
        b.PointAt(b.Target, EnbOwnUnit.Buff, 1);
        Assert.DoesNotContain(b.Target.CardNow!.Sections, s => s.Heading.StartsWith("From", StringComparison.Ordinal));
        b.Point(new(1, 1));
        Learn(itsSkill, 0);
        // Long after, what is known of the ones that are over is let go.
        b.Compare("long after", 1_000_000);
        for (int i = 0; i < 70; i++)
        {
            Has(new Told(0, a, b.Client.FrameTime + 100));
            b.Compare("many", 101);
        }
        Assert.True(((System.Collections.ICollection)typeof(EnbOwnBuffGivers).GetField("_known", Own)!.GetValue(b.Self.Gave)!).Count <= 65);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameWithBuffsMakesNothing() => With(b =>
    {
        Someone(b);
        var kinds = Kinds(b);
        var obj = Aim(b, 60, 0, "", false, default);
        Vitals(obj, 40f, 100f, .5f, 200f);
        long now = b.Client.FrameTime;
        var all = Enumerable.Range(0, 15).Select(i => new Told(i, kinds[i].Type, now + 5_000_000 * (i % 3) + 40_000, i % 4 == 0, "", ("a", "b", 1, 2, true), ("c", "d", 1, 2, false))).ToArray();
        Tell(b.Player, all);
        Tell(obj, all);
        for (int i = 0; i < 20; i++) b.Step(200);
        b.PointAt(b.Self, EnbOwnUnit.Buff, 1);
        b.Time += 1000;
        void Quiet()
        {
            b.Desk.Step();
            EnbOwnInterface.Draw(null!);
        }
        for (int i = 0; i < 300; i++) Quiet();
        Assert.Contains(b.Desk.Tooltip.Shown!.Value.Lines, l => l.Texture is not null);
        int laid = b.Target.Layouts + b.Self.Layouts;
        EnbAllocations.None(300, Quiet);
        NextModernChatTests.NoFault();
        Assert.Equal(laid, b.Target.Layouts + b.Self.Layouts);
        // Nor does one in which they count down.
        b.Point(new(1, 1));
        void Counts()
        {
            b.Client.FrameTime += 100;
            if (b.Client.FrameTime > now + 30_000) b.Client.FrameTime = (uint)now;
            Quiet();
        }
        for (int i = 0; i < 700; i++) Counts();
        EnbAllocations.None(300, Counts);
        uint heap = 0;
        for (int i = 0; i < 100; i++)
        {
            b.Self.Close();
            b.Target.Close();
            Assert.True(b.Self.Open() && b.Target.Open());
            b.Step(0);
            Assert.Equal(30, b.Self.Hits.Concat(b.Target.Hits).Count(h => h.Part == EnbOwnUnit.Buff));
            if (i == 5) heap = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }
        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    });
}
