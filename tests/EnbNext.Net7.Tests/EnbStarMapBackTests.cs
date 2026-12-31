using EnbNext.Engine;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The background of the star map is hit in the rectangle between its bones back_tl and back_br (00674C10, called at 007C748F), not where the parts of its model are.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStarMapBackTests
{
    [InstalledRetailFact(windowsOnly: true)]
    public void ItIsTheRectangleBetweenTheBonesInEachSize() => Rig.With(rig =>
    {
        using var world = new EnbStarMapInterfaceTests.World(rig, EnbStarMapPipTests.Options());
        var window = world.Window;
        var model = window.Model84!;
        Assert.Contains("back_tl", Names(model), StringComparer.OrdinalIgnoreCase);
        Assert.Contains("back_br", Names(model), StringComparer.OrdinalIgnoreCase);
        var back = Assert.IsType<EnbBoneBackGadget>(window.Gadgets64.Find(EnbStarMapWindow.ActionBack));
        var plain = new EnbWindowBackGadget(model);
        plain.SetView(in back.Layer38);
        List<int> sizes = [];
        for (int size = 0; size < 2; size++)
        {
            for (int i = 0; i < 200; i++) world.Pass();
            var tl = model.GetBoneTransform(back.TopLeft60);
            var br = model.GetBoneTransform(back.BottomRight64);
            Assert.True(br.M14 - tl.M14 > 50f && tl.M24 - br.M24 > 50f, $"{tl.M14} {tl.M24} {br.M14} {br.M24}");
            int inside = 0, only = 0, lost = 0;
            for (int y = 2; y < 480; y += 5)
                for (int x = 2; x < 640; x += 5)
                {
                    bool hit = back.HitTest(x / 640f, y / 480f), before = plain.HitTest(x / 640f, y / 480f);
                    float px = x - 320f, py = 240f - y;
                    Assert.Equal((x, y, px >= tl.M14 && px <= br.M14 && py <= tl.M24 && py >= br.M24), (x, y, hit));
                    if (hit) inside++;
                    if (hit && !before) only++;
                    if (before && !hit) lost++;
                }

            sizes.Add(inside);
            // By the parts of the model there is a hole where the map is: 3,877 of 4,218 points in the large size, 1,521 of 1,862 in the small one.
            Assert.True(only > inside / 2 && lost == 0, $"{inside} of the points hit, {only} of them not by the parts, {lost} by them alone");
            Assert.True(window.OnAction(EnbStarMapWindow.ActionResize));
        }

        EnbGadget.Destroy(plain);
        Assert.NotEqual(sizes[0], sizes[1]);
        Assert.True(sizes.TrueForAll(n => n > 100));
    });

    private static IEnumerable<string> Names(EnbRenderObjClass model) => Enumerable.Range(0, model.GetNumBones()).Select(i => model.GetBoneName(i) ?? "");
}
