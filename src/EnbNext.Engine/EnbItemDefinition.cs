using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the client knows of a kind of item (0x60 bytes, constructor 00831340; its registry is the client's +0xC94, see <see cref="EnbClientBase.Items"/>). The packet 0x25 makes one for each id it has not seen yet
/// (007371B0). Managed for its icon; its texts and its fields are on the retail heap. Retail has a node of 0x1C bytes beside it; here it is its own node. The names of the fields are those of Next's
/// Net7ItemTemplate.</summary>
public sealed unsafe class EnbItemDefinition : EnbClientRegistryNode<EnbItemDefinition>
{
    /// <summary>00BF3278: basset.ini, read by the first one that has an icon.</summary>
    internal static EnbIniClass Basset;

    /// <summary>+0 / +4 / +8 / +0xC.</summary>
    public uint Id00;
    public int Category04, Subcategory08, ItemType0C;
    /// <summary>+0x10: its icon, counted; none without one in basset.ini.</summary>
    public EnbRenderObjClass? Icon10;
    /// <summary>+0x14 / +0x24 / +0x34: the packet's +0x20, +0x30 and +0x40.</summary>
    public EnbHeapString Name14, Text24, Text34;
    /// <summary>+0x44 / +0x48 / +0x4C / +0x50 / +0x54 / +0x58.</summary>
    public int GameBasset44, TechLevel48, Cost4C, MaxStack50, EffectUsage54, Flags58;
    /// <summary>Not in the original client: the number of the icon, which retail does not keep; for the player's other clients.</summary>
    public readonly int IconAsset;
    /// <summary>Not in the original client: the file of the icon, null without one; the texture of the icon is cut out of it and has no name.</summary>
    public string? IconName { get; private set; }
    /// <summary>+0x5C: its fields, counted, never null.</summary>
    public EnbItemInfo* Info5C;

    /// <summary>ConstructClientItemDefinition 00831340 (RET 0x3C; raw): no fields: an empty list of them. <paramref name="iconBaseAsset"/>: the section BASE-%d of basset.ini has "Icon" and its "Width" and "Height" (-1:
    /// those of the picture); -1 for none.</summary>
    public EnbItemDefinition(uint id, int category, int subcategory, EnbItemInfo* info, int gameBasset, int iconBaseAsset, int itemType, int techLevel, int cost, int maxStack, int effectUsage, int flags,
        ref readonly EnbHeapString name, ref readonly EnbHeapString text24, ref readonly EnbHeapString text34)
    {
        NodeObject = this;
        NodeFlags |= 0x20;
        (Id00, Category04, Subcategory08, ItemType0C) = (id, category, subcategory, itemType);
        Name14.ConstructCopy(in name);
        Text24.ConstructCopy(in text24);
        Text34.ConstructCopy(in text34);
        (GameBasset44, TechLevel48, Cost4C, MaxStack50, EffectUsage54, Flags58) = (gameBasset, techLevel, cost, maxStack, effectUsage, flags);
        if (info != null)
        {
            info->Counted.RefCount++;
            Info5C = info;
        }
        else Info5C = EnbItemInfo.Create();
        IconAsset = iconBaseAsset;
        if (iconBaseAsset != -1) Icon10 = MakeIcon(iconBaseAsset);
    }

    private EnbRenderObjClass? MakeIcon(int baseAsset)
    {
        if (Basset.IsNull)
        {
            if (EnbClientGameObject.Files is not { } files) return null;
            Basset = new EnbIniClass();
            Basset.LoadFile(files, "basset.ini");
        }
        Span<byte> section = stackalloc byte[0x20];
        "BASE-"u8.CopyTo(section);
        baseAsset.TryFormat(section[5..], out int length, default, System.Globalization.CultureInfo.InvariantCulture);
        section = section[..(5 + length)];
        // 009CB1A0's copy of the text lives in that call only.
        if (Basset.FindEntry(section, "Icon"u8) is not { } entry) return null;
        string name = System.Text.Encoding.Latin1.GetString(entry.Value);
        if (name.Length == 0) return null;
        IconName = name;
        return new EnbScreenSpriteRenderObj(name, 0f, 0f, false, false, false, SizeOf(section, "Width"u8), SizeOf(section, "Height"u8), false);
    }

    // Not as in retail: a size that is no size is reported and is that of the picture; retail divides by 0 with one, or makes a tile for each 256 of 100000.
    private static int SizeOf(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key)
    {
        int size = Basset.GetInt(section, key, -1);
        if (size is -1 or > 0 and <= 4096) return size;
        EnbRetailReport.ReportFailIfTriggered(0x00B6F5E0, 0x00B94FC8, 0);
        return -1;
    }

    /// <summary>008316D0: the icon out of its scene and let go, the fields let go, the texts freed.</summary>
    public void Destroy()
    {
        if (Icon10 is not null)
        {
            Icon10.RemoveFromScene();
            Icon10.ReleaseRef();
            Icon10 = null;
        }
        if (Info5C != null) EnbHeapRefCountClass.ReleaseRef(&Info5C->Counted);
        Info5C = null;
        Text34.Destruct();
        Text24.Destruct();
        Name14.Destruct();
    }

    /// <summary>LiveInventoryItem_GetPrimaryUiRenderable 00831840: the texture of the icon, counted for the caller; BLANK.TGA when the icon has none, null without an icon.</summary>
    public EnbTextureClass? GetIconTexture()
    {
        if (Icon10 is null) return null;
        var texture = EnbRenderObjFunctions.GetTexture(Icon10, 0);
        if (texture is null) return EnbW3DAssetManager.Instance!.GetTexture("BLANK.TGA", 1, 0, true);
        texture.AddRef();
        return texture;
    }
}

public unsafe partial class EnbClientBase
{
    /// <summary>+0xC94: the kinds of items the client knows; the id -1 is the "Null Item" (00726100).</summary>
    public readonly EnbClientRegistry<EnbItemDefinition> Items = new();

    private static EnbItemDefinition NewNullItem()
    {
        EnbHeapString name = default, none = default;
        none.Construct();
        fixed (byte* text = "Null Item\0"u8) name.Construct(text);
        var item = new EnbItemDefinition(uint.MaxValue, -1, -1, null, -1, -1, -1, 0, 0, 1, 0, 0, in name, in none, in none);
        name.Destruct();
        none.Destruct();
        return item;
    }

    /// <summary>InventoryObjectRegistry_FindByRuntimeId 008318B0(id, client) (cdecl): null for one the client has not heard of.</summary>
    public EnbItemDefinition? FindItem(uint id) => Items.Find(id)?.NodeObject;

    /// <summary>The loop of ClientBaseDtor 00726C60 at 00726E95: each item out of the registry and freed.</summary>
    public void DeleteItems()
    {
        while (Items.First is { } node)
        {
            Items.Remove(node);
            node.NodeObject!.Destroy();
        }
    }
}
