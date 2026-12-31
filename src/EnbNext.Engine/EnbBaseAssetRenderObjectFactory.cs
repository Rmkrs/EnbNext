using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The client as CreateClientBaseAssetRenderObject 006F5140 and 006F51D0 read it.</summary>
public interface IEnbBaseAssetClient
{
    /// <summary>The resource context's +0x18 definition store (006F51D0's RSLID branch).</summary>
    EnbRenderStateListStore? Definitions { get; }
    /// <summary>The client's vt+0x18 object's byte +0x1320 (false when vt+0x18 gives null).</summary>
    bool OverbrightOnCreate { get; }
}

/// <summary>CreateBaseAssetRenderObjectFromConfig 006F51D0(baseId, resources, scale, hsv), over basset.ini (00B93CEC,
/// loaded once into BE6CE0).</summary>
public static class EnbBaseAssetRenderObjectFactory
{
    /// <summary>The basset.ini document 006F51D0 loads once into BE6CE0.</summary>
    public static EnbRetailIniDocument? Basset;

    /// <summary>006F5140 over the global basset.ini (BE6CE0), as the callers without a document of their own (00729770)
    /// make it; not loaded yet -> thrown (retail loads it on its first use through the asset manager's files).</summary>
    public static EnbRenderObjClass? CreateClientBaseAssetRenderObject(int baseId, IEnbBaseAssetClient? client, float scale,
        ReadOnlySpan<float> hsv)
        => CreateClientBaseAssetRenderObject(Basset!,
            baseId, client, scale, hsv);

    /// <summary>CreateClientBaseAssetRenderObject 006F5140(baseId, client, scale, hsv) (thunk 00406505): o = client ?
    /// client vt+0x18() : null; the asset manager's byte +0x4075 = 1; o with byte +0x1320 -> DAT_00BFAE52 = 1; 006F51D0;
    /// DAT_00BFAE52 = 0; +0x4075 = 1 again; 006F51D0's result.</summary>
    public static EnbRenderObjClass? CreateClientBaseAssetRenderObject(EnbRetailIniDocument basset, int baseId,
        IEnbBaseAssetClient? client, float scale, ReadOnlySpan<float> hsv)
    {
        bool overbright = client is not null && client.OverbrightOnCreate;
        EnbMeshModelClass.AssetManagerCollapse = true;
        if (overbright) EnbMeshModelClass.PriGradientFix = true;
        var obj = CreateBaseAssetRenderObjectFromConfig(basset, baseId, client?.Definitions, scale, hsv);
        EnbMeshModelClass.PriGradientFix = false;
        EnbMeshModelClass.AssetManagerCollapse = true;
        return obj;
    }

    /// <summary>baseId -1 -> a 0xAC null object 00941330("NULL" 00B6F588). \"BASE-%d\" (00B93BC0) missing -> the asset
    /// manager's vt+0x14 (Create_Render_Obj) of \"missing\" (00B93CE0). OverbrightOff (00B93CD0, 009CB860) set -> BFAE52 = 0.
    /// NULLOBJECT (00B93CC0) present -> the null object. RSLID (00B93CB8) present: its value (ConfigGetInteger, -1) not -1
    /// with a resource context -> the definition (00764030, the context's +0x18 store), a 0x100 RSL render object
    /// 0045FFB0(definition, scale, hsv); LINKID (00B93CB0, -1) and RSID (00B93CA8, -1): no LINKID -> 004604D0(RSID); else
    /// 00460880(LINKID, RSID) then 004604D0(LINKID); RSLID -1 or no context -> \"missing\". FILE (00B70F98) present: FILE
    /// and NAME (00B84184) through IniGetString (0xFF); vt+0x78 (0048B220)(name, scale, hsv); none -> vt+8 (Load_3D_Assets)
    /// of the file and vt+0x78 again; still none -> the log line and \"missing\". Width (00B72628) present -> the segment
    /// line (004981E0 / 004983A0 / 00498320, <see cref="EnbSegmentedLineClass.LoadFromIni"/>). None of these -> null.</summary>
    public static EnbRenderObjClass? CreateBaseAssetRenderObjectFromConfig(EnbRetailIniDocument basset, int baseId,
        EnbRenderStateListStore? definitions, float scale, ReadOnlySpan<float> hsv)
    {
        if (baseId == -1) return new EnbNullRenderObjClass("NULL");
        var assets = EnbW3DAssetManager.Instance!;
        if (basset.NumberedSection("BASE-", baseId) is not { } section || !basset.TryGetSection(section, out var values)) return assets.CreateRenderObj("missing");
        if (EnbRetailIni.GetBool(basset, section, "OverbrightOff", false)) EnbMeshModelClass.PriGradientFix = false;
        if (values.ContainsKey("NULLOBJECT")) return new EnbNullRenderObjClass("NULL");
        if (values.ContainsKey("RSLID"))
        {
            int rslId = EnbRetailIni.GetInt(basset, section, "RSLID", -1);
            if (rslId == -1 || definitions is null) return assets.CreateRenderObj("missing");
            var definition = definitions.Get(rslId)!;
            var obj = new EnbRslRenderObjClass(definition, scale, hsv);
            int link = EnbRetailIni.GetInt(basset, section, "LINKID", -1);
            int rs = EnbRetailIni.GetInt(basset, section, "RSID", -1);
            try
            {
                if (link == -1)
                {
                    obj.ShowState(rs);
                    return obj;
                }
                obj.SetStateLink(link, rs);
                obj.ShowState(link);
                return obj;
            }
            catch
            {
                // Not retail's: what throws here ends retail. Nobody has the object yet, so it goes.
                obj.ReleaseRef();
                throw;
            }
        }
        if (values.ContainsKey("FILE"))
        {
            string file = EnbRetailIni.GetString(basset, section, "FILE", "", 0xFF);
            string name = EnbRetailIni.GetString(basset, section, "NAME", "", 0xFF);
            if (CreateRenderObj(assets, name, scale, hsv) is { } model) return model;
            assets.Load3DAssets(file);
            if (CreateRenderObj(assets, name, scale, hsv) is { } loaded) return loaded;
            EnbRetailReport.LogErrorMessage(0x00B93C60, 0x00BDA908, 0x00B93B80, 0x3A7, 0x00B93C70, System.Text.Encoding.Latin1.GetBytes(name));       // "Could not create render object %s from file %s"
            return assets.CreateRenderObj("missing");
        }
        if (values.ContainsKey("Width"))
        {
            var line = EnbSegmentedLineClass.LoadFromIni(basset, section, scale, hsv);
            line.RefCount++;
            line.RefCount--;
            return line;
        }
        return null;
    }

    /// <summary>The asset manager's vt+0x78: the game's ENBAssetManager (DAT_00BFAEE0) is 0048B220 (<see
    /// cref="EnbGameAssetManager.CreateRenderObj(string, float, ReadOnlySpan{float})"/>): a neutral scale and HSV go to the base
    /// 0091D4B0 (no Post_Process), a variant through its key.</summary>
    public static EnbRenderObjClass? CreateRenderObj(EnbW3DAssetManager assets, string name, float scale, ReadOnlySpan<float> hsv)
        => ((EnbGameAssetManager)assets).CreateRenderObj(name, scale, hsv);
}
