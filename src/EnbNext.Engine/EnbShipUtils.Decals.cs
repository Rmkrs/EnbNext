using System.Numerics;
using EnbNext.RetailRender;
using EnbDecalEntry = EnbNext.Engine.Packets.EnbDecalEntry;

namespace EnbNext.Engine;

public static partial class EnbShipUtils
{
    private const uint ShipUtilsFile = 0x00BA7530, NoRobj = 0x00B7200C, NoRobjName = 0x00BA7564, BadSlot = 0x00BA7508;
    /// <summary>How many places for a decal a ship has (MAX_NUM_DECAL_SLOTS).</summary>
    public const int DecalSlots = 16;
    private const int NoDecal = 0x7FFFFFF;

    /// <summary>0080E8C0(robj, decals, definitions) (cdecl): the decals by their place, the last of a place counts, the four numbers of the colour between 0 and 1 (0 when it
    /// is none). A place beyond the last is reported and is the last. Then <see cref="ApplyDecals"/>.</summary>
    public static void SetDecals(EnbRenderObjClass? robj, ReadOnlySpan<EnbDecalEntry> decals, EnbDecalDefinitionManager definitions)
    {
        Span<EnbDecalEntry> slots = stackalloc EnbDecalEntry[DecalSlots];
        slots.Fill(new EnbDecalEntry { Field04 = NoDecal });
        foreach (ref readonly var decal in decals)
        {
            uint slot = (uint)decal.Field00;
            if (slot >= DecalSlots)
            {
                EnbRetailReport.ReportFailIfTriggered(BadSlot, ShipUtilsFile, 0x1B1);
                slot = DecalSlots - 1;
            }
            slots[(int)slot] = new EnbDecalEntry
            {
                Field00 = (int)slot, Field04 = decal.Field04,
                Field08 = new Vector4(Part(decal.Field08.X), Part(decal.Field08.Y), Part(decal.Field08.Z), Part(decal.Field08.W)),
            };
        }
        ApplyDecals(robj, slots, definitions);
    }

    private static float Part(float value) => value >= 0f ? value > 1f ? 1f : value : 0f;

    /// <summary>0080EAF0(robj, slots, definitions) (cdecl). A mesh whose name, behind its first '.', begins with "decal" and two digits is the place of that number: its model becomes its
    /// own and gets the passes of the decal, or those that draw nothing. Any other mesh stays as it is; of anything else each part is looked at.</summary>
    public static void ApplyDecals(EnbRenderObjClass? robj, ReadOnlySpan<EnbDecalEntry> slots, EnbDecalDefinitionManager definitions)
    {
        if (robj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRobj, ShipUtilsFile, 0x29);
            return;
        }
        if (robj.GetClassId() != 0)
        {
            int count = robj.GetNumSubObjects();
            for (int i = 0; i < count; i++)
            {
                var part = robj.GetSubObject(i);
                ApplyDecals(part, slots, definitions);
                part!.ReleaseRef();
            }
            return;
        }
        if (robj.GetName() is not { } name)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRobjName, ShipUtilsFile, 0x2D);
            return;
        }
        var place = NameInModel(name);
        if (place.Length < 7 || !place.StartsWith("decal", StringComparison.OrdinalIgnoreCase) || !char.IsAsciiDigit(place[5]) || !char.IsAsciiDigit(place[6])) return;
        int slot = (place[5] - '0') * 10 + (place[6] - '0');
        if (slot >= DecalSlots)
        {
            EnbRetailReport.ReportFailIfTriggered(BadSlot, ShipUtilsFile, 0x3B);
            slot = DecalSlots - 1;
        }
        EnbDecalMaterial material = default;
        material.Assign(in definitions.Nothing);
        if (slots[slot].Field04 != NoDecal) definitions.Fill(slots[slot].Field04, slots[slot].Field08, ref material);
        var mesh = (EnbMeshClass)robj;
        EnbRenderObjectInstanceLocal.EnsureUniqueModelData(mesh, mesh.Model!.HasRangeRecords);
        var description = mesh.Model!.CurrentMaterial;
        var info = robj.GetMaterialInfo();
        info.Reset();
        description.PassCount = material.PassCount;
        for (int pass = 0; pass < material.PassCount; pass++)
        {
            for (int stage = 0; stage < 2; stage++)
            {
                var texture = material.Textures[pass * 2 + stage];
                description.SetTexture(texture, pass, stage);
                if (texture != null) info.AddTexture(texture);
            }
            description.SetShader(material.Shaders[pass], pass);
            var vertex = material.Materials[pass];
            description.SetVertexMaterial(vertex, pass);
            vertex?.AddRef();
            info.VertexMaterials.Add(vertex!);
        }
        info.ReleaseRef();
        material.Release();
    }

    // Behind the first '.', or the whole name.
    private static ReadOnlySpan<char> NameInModel(string name) => name.AsSpan(name.IndexOf('.') + 1);

    /// <summary>0080FF20(robj, name, colour) (cdecl): the name in the letters of "ship_font.tga", which has to be 16 high, in a texture of four lines. The
    /// font is read for each name, as in retail.</summary>
    public static void SetNameDecal(EnbRenderObjClass? robj, ReadOnlySpan<byte> name, Vector3 colour)
    {
        var font = new EnbInterfaceFont("ship_font.tga", 1, 1f);
        if (font.Height() != 16)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA764C, ShipUtilsFile, 0x1DD);
            font.Release();
            return;
        }
        var written = new EnbFontTextTexture();
        written.Build(font, name, 4);
        if (written.Texture is { } texture)
        {
            texture.AddRef();
            written.Destroy();
            texture.MinFilter = texture.MagFilter = 2;
            ApplyNameDecal(robj, texture, colour);
            texture.ReleaseRef();
        }
        else
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA763C, ShipUtilsFile, 0x1E3);
            written.Destroy();
        }
        font.Release();
    }

    /// <summary>00810130(robj, texture, colour) (cdecl): as <see cref="ApplyDecals"/> for the meshes "namedecal". A model with other arrays for its polygons is reported
    /// and stays as it is.</summary>
    public static void ApplyNameDecal(EnbRenderObjClass? robj, EnbTextureClass texture, Vector3 colour)
    {
        if (robj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRobj, ShipUtilsFile, 0x165);
            return;
        }
        if (robj.GetClassId() != 0)
        {
            int count = robj.GetNumSubObjects();
            for (int i = 0; i < count; i++)
            {
                var part = robj.GetSubObject(i);
                ApplyNameDecal(part, texture, colour);
                part!.ReleaseRef();
            }
            return;
        }
        if (robj.GetName() is not { } name)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRobjName, ShipUtilsFile, 0x169);
            return;
        }
        if (!NameInModel(name).StartsWith("namedecal", StringComparison.OrdinalIgnoreCase)) return;
        var mesh = (EnbMeshClass)robj;
        EnbRenderObjectInstanceLocal.EnsureUniqueModelData(mesh, mesh.Model!.HasRangeRecords);
        var description = mesh.Model!.CurrentMaterial;
        if (!description.PolygonVertexMaterials[0].IsNull)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA76D4, ShipUtilsFile, 0x185);
            return;
        }
        if (!description.PolygonTextures[0].IsNull)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA76AC, ShipUtilsFile, 0x186);
            return;
        }
        if (!description.PolygonShaders[0].IsNull)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA768C, ShipUtilsFile, 0x187);
            return;
        }
        var info = robj.GetMaterialInfo();
        info.Reset();
        description.SetTexture(texture, 0, 0);
        info.AddTexture(texture);
        description.SetShader(EnbLandClass.PresetShaderC01140 | 0x40000, 0);
        if (description.VertexMaterials[0] is { } vertex)
        {
            vertex.SetDiffuse(colour);
            vertex.SetAmbient(colour);
            vertex.AddRef();
            info.VertexMaterials.Add(vertex);
        }
        else
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA75BC, ShipUtilsFile, 0x191);
        }
        info.ReleaseRef();
    }
}
