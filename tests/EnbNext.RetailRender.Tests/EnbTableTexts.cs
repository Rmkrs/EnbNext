using System.Text;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>What the tests read as strings and lists: the entries of the texture table, the recolour keys and %g.</summary>
internal static class EnbTableTexts
{
    public static unsafe List<(string Name, EnbTextureClass Texture)> NamedTextures(this EnbW3DAssetManager manager)
    {
        var list = new List<(string, EnbTextureClass)>();
        ref var table = ref manager.TextureTable;
        for (int b = 0; b < table.Capacity; b++)
            for (int i = table.Buckets[b]; i != -1; i = table.Entries[i].Next)
                list.Add((Encoding.Latin1.GetString(table.Entries[i].Key.Text), table.Entries[i].Value.Get<EnbTextureClass>()!));
        return list;
    }

    /// <summary>A tree into the next slot and the table of names, as 00964130 puts it there.</summary>
    public static void Put(this EnbHTreeManager trees, EnbHTreeClass tree, string? name = null)
    {
        trees.Slots[trees.Count] = tree;
        var key = EnbStringClass.LoweredCopy(name ?? tree.Name);
        trees.Names.Add(in key, trees.Count++);
        key.Free();
    }

    public static string Recolor(string name, float[] hsv)
        => EnbW3DAssetManager.RecolorKey(new char[EnbW3DAssetManager.KeyFrameSize], name, hsv).ToString();

    public static string Frame(string name, string suffix)
        => EnbW3DAssetManager.FrameKey(new char[EnbW3DAssetManager.KeyFrameSize], name, suffix).ToString();

    public static string G(double value)
    {
        Span<char> text = stackalloc char[0x40];
        return text[..EnbCrtFloatFormat.FormatG(value, text)].ToString();
    }
}
