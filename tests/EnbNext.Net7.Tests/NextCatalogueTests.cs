using System.Diagnostics;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The catalogue of all items on the ported client.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextCatalogueTests(Xunit.Abstractions.ITestOutputHelper output)
{
    /// <summary>All of them in the order of their names, read a little in each frame, found by what is said of them and by their kinds. Which there are is the business of the server.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItHasTheItemsOfTheServer() => Rig.With(rig =>
    {
        using var catalogue = new EnbNextCatalogue(null);
        Assert.Equal((0, 0.0, false), (catalogue.Count, catalogue.Part, catalogue.Step()));
        var opening = Stopwatch.StartNew();
        catalogue.Begin();
        output.WriteLine($"opened in {opening.Elapsed.TotalMilliseconds:F0} ms");
        Assert.False(catalogue.Step(0));                 // one of them, and the frame goes on
        Assert.InRange(catalogue.Part, 1e-9, .001);
        int frames = 0;
        double longest = 0, all = 0;
        while (!catalogue.IsReady)
        {
            var watch = Stopwatch.StartNew();
            bool done = catalogue.Step();
            Assert.Equal(catalogue.IsReady, done);
            (longest, all, frames) = (Math.Max(longest, watch.Elapsed.TotalMilliseconds), all + watch.Elapsed.TotalMilliseconds, frames + 1);
            Assert.True(frames < 100_000 && catalogue.Error is null);
        }

        output.WriteLine($"{catalogue.Count} items, {all:F0} ms in {frames} frames, the longest {longest:F1}");
        Assert.Equal((1.0, false), (catalogue.Part, catalogue.Step()));
        Assert.True(catalogue.Count > 3000, catalogue.Count.ToString());
        for (int i = 1; i < catalogue.Count; i++)
        {
            int order = string.Compare(catalogue.Name(i - 1), catalogue.Name(i), StringComparison.OrdinalIgnoreCase);
            Assert.True(order < 0 || order == 0 && catalogue.Level(i - 1) <= catalogue.Level(i), $"{catalogue.Name(i - 1)} {catalogue.Level(i - 1)}, {catalogue.Name(i)} {catalogue.Level(i)}");
        }

        Assert.Equal(catalogue.Count, Enumerable.Range(0, catalogue.Count).Select(catalogue.Id).Distinct().Count());
        // A kind of the inventory is not everything and not nothing; a word that nothing says finds nothing.
        Assert.Contains(Enumerable.Range(0, EnbItemInformation.Filters.Length), kind => Enumerable.Range(0, catalogue.Count).Count(i => catalogue.Matches(i, kind)) is var n && n > 0 && n < catalogue.Count);
        Assert.DoesNotContain(Enumerable.Range(0, catalogue.Count), i => catalogue.Says(i, "zzzzzz"));
        var facts = new EnbOwnItemFacts();
        for (int i = 0; i < catalogue.Count; i += Math.Max(1, catalogue.Count / 150))
        {
            var item = catalogue.Item(i)!;
            Assert.Same(item, catalogue.Item(i));
            catalogue.Read(item, facts);
            Assert.Equal((catalogue.Name(i), catalogue.Level(i)), (facts.Name, facts.Level));
            foreach (string said in facts.Specials.Select(static s => s.Special.Text).Append(facts.Name).Append(catalogue.Type(i)).Append(facts.Description)) Assert.True(catalogue.Says(i, said.ToLowerInvariant()), $"{facts.Name}: {said}");
            Assert.DoesNotContain(facts.Attributes, a => a.Name is "Quality" or "Structure");
        }

        // The same installation: nothing is read again.
        catalogue.Begin();
        Assert.True(catalogue.IsReady);
        // Many items name more numbers than their text shows (0x10A): the client says so of each it shows, and Next leaves it.
        rig.Said.RemoveAll(s => s == "266");
        Assert.True(rig.Said.Count == 0, rig.Said.Count + " " + string.Join(" ", rig.Said.GroupBy(x => x).Select(g => g.Key + " x" + g.Count()).Take(20)));
    });

    /// <summary>Items that nobody shows any more go, and nothing is left of the whole.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingIsLeftOfIt() => Rig.With(rig =>
    {
        (uint, int) before = default;
        for (int round = 0; round < 5; round++)
        {
            using (var catalogue = new EnbNextCatalogue(null))
            {
                catalogue.Begin();
                while (!catalogue.Step(1000)) { }
                var first = catalogue.Item(0)!;
                var icon = first.Icon10;
                for (int i = 1; i <= EnbNextCatalogue.Kept; i++) catalogue.Item(i);
                Assert.True(first.Icon10 is null);
                Assert.NotSame(first, catalogue.Item(0));
                Assert.True(icon is null || icon.Freed);
                for (int i = 0; i < 200; i++) catalogue.Item(i % 20);
                var kept = catalogue.Item(7);
                for (int i = 100; i < 300; i++)
                {
                    catalogue.Item(i);
                    Assert.Same(kept, catalogue.Item(7));       // one that is asked for stays
                }

                EnbAllocations.None(100, () => catalogue.Item(7));
            }

            (uint, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live);
            // Not more than before; something older can go meanwhile.
            if (round > 1) Assert.True(now.Item1 <= before.Item1 && now.Item2 <= before.Item2, $"{before} then {now}");
            if (round > 0) before = now;
        }
    });
}
