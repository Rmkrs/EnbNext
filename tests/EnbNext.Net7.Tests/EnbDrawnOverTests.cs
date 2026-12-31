using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The order in which the parts of an interface are drawn: what has no static sort level in the walk of the scene, before everything else; then the layers of the windows one after the other, each from its highest level down.</summary>
internal static class EnbDrawnOverTests
{
    private readonly record struct Leaf(string Name, bool IsText, EnbUiSortSubList? Layer, int Level, int At, float Left, float Right, float Low, float High);

    /// <summary>With the levels that the files of the client's models have by their shaders, as the client sets it at its start (005270F5) and the rig does not.</summary>
    public static void AsInTheClient(Action body)
    {
        bool before = EnbMeshModelClass.ShaderSortLevels;
        EnbMeshModelClass.ShaderSortLevels = true;
        try { body(); }
        finally { EnbMeshModelClass.ShaderSortLevels = before; }
    }

    private static List<Leaf> Leaves(EnbCharacterView view)
    {
        List<Leaf> all = [];
        var list = view.GetSortList()!;
        void Add(EnbRenderObjClass one, string name, bool isText, EnbUiSortSubList? layer)
        {
            if (one is EnbMeshClass { Model: { } model } && (model.Bits & EnbMeshModelBits.Skin) != 0 && one.GetContainer() is { } whole && whole.GetHTree() is { } bones)
            {
                // A frame is as large as its animation makes it; its box is that of the file.
                var at = new Vector3[model.VertexCount];
                whole.UpdateSubObjectTransforms();
                model.DeformSkinPositions(at, bones);
                all.Add(new Leaf(name, isText, layer, one.GetStaticSortLevel(), all.Count, at.Min(p => p.X), at.Max(p => p.X), at.Min(p => p.Y), at.Max(p => p.Y)));
                return;
            }

            ref readonly var box = ref one.GetBoundingBox();
            all.Add(new Leaf(name, isText, layer, one.GetStaticSortLevel(), all.Count, box.Center.X - box.Extent.X, box.Center.X + box.Extent.X, box.Center.Y - box.Extent.Y, box.Center.Y + box.Extent.Y));
        }

        void Take(EnbRenderObjClass one, EnbUiSortSubList? layer)
        {
            if (one.IsHidden()) return;
            if (one is EnbInterfaceTextElementRenderObj text)
            {
                string said = Encoding.Latin1.GetString(text.Style.String08.Text).Trim('\0', ' ');
                if (said != "") Add(one, "\"" + said + "\"", true, layer);
                return;
            }

            int parts = one.GetNumSubObjects();
            if (parts == 0 && one is EnbMeshClass) Add(one, one.GetName() ?? "", false, layer);
            for (int i = 0; i < parts; i++)
                if (one.GetSubObject(i) is { } part)
                {
                    Take(part, layer);
                    part.ReleaseRef();
                }
        }

        foreach (var root in ((EnbClientUiView)view.GetScene()!).RenderList) Take(root, list.RenderObjMap.Find(root)?.Value);
        return all;
    }

    private static bool IsDrawnBefore(Leaf one, Leaf other)
    {
        if (one.Level == 0 || other.Level == 0) return one.Level == other.Level ? one.At < other.At : one.Level == 0;
        if (!ReferenceEquals(one.Layer, other.Layer)) return one.Layer!.Index < other.Layer!.Index;
        return one.Level == other.Level ? one.At < other.At : one.Level > other.Level;
    }

    /// <summary>What of a window has something drawn over it that must not be: over its texts and its small parts (by the end of their names) everything that is neither, over all the rest of it what belongs to another window, and in a window of frames, the
    /// one in the other, whatever it lies in. What has the same level as what lies below it counts too: there only the order in which the two came into the scene would tell.</summary>
    public static string[] Covered(EnbCharacterView view, EnbInterfaceWindow window, bool frames, params string[] small)
    {
        var all = Leaves(view);
        bool IsSmall(Leaf leaf) => leaf.IsText || Array.Exists(small, s => leaf.Name.EndsWith(s, StringComparison.OrdinalIgnoreCase));
        // The flash of a button (006603A0) is a clone of it, one level before it as its text is; it only adds light, and lies over retail's own texts the same way.
        all = all.FindAll(flash => flash.IsText || !all.Exists(x => x.Name == flash.Name && x.Level == flash.Level + 1 && MathF.Abs(x.Left - flash.Left) + MathF.Abs(x.Right - flash.Right) + MathF.Abs(x.Low - flash.Low) + MathF.Abs(x.High - flash.High) < 1f));
        List<string> covered = [];
        int own = 0, texts = 0;
        foreach (var one in all)
        {
            if (one.Layer?.Interface is not { } its || !ReferenceEquals(its, window.Local78)) continue;
            own++;
            if (one.IsText) texts++;
            foreach (var over in all)
            {
                bool same = ReferenceEquals(over.Layer, one.Layer);
                if (over.Layer?.Interface is null || !(same && one.Level == over.Level && over.At != one.At) && !IsDrawnBefore(one, over)) continue;
                if (same && (IsSmall(over) || !IsSmall(one) && !(frames && IsWithin(one, over)))) continue;
                if (Math.Min(one.Right, over.Right) - Math.Max(one.Left, over.Left) > 1f && Math.Min(one.High, over.High) - Math.Max(one.Low, over.Low) > 1f)
                    covered.Add($"{one.Name} ({one.Level}) under {over.Name} ({over.Level})");
            }
        }

        // The edges of the frames are drawn a little larger than what they are given.
        static bool IsWithin(Leaf one, Leaf over) => one.Left >= over.Left - 1f && one.Right <= over.Right + 1f && one.Low >= over.Low - 1f && one.High <= over.High + 1f && (one.Right - one.Left) * (one.High - one.Low) < 0.9f * (over.Right - over.Left) * (over.High - over.Low);

        Assert.True(own > 5 && texts > 3, $"{own} parts, {texts} texts");
        return [.. covered];
    }
}
