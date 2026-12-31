using EnbNext.Assets;
namespace EnbNext.RetailRender;

/// <summary>The RSL state factory at BDC0A0 (vtable 00AE7F30, set by the static initializer 0045A2B0); its vt+0 is
/// 0045C430 (thunk 004086A2).</summary>
public sealed class EnbRenderStateFactory : IEnbRenderStateFactory
{
    /// <summary>BDC0A0: the factory 0045BE40's callers pass (LoadRenderSettingsIni 00763E70, 00764060).</summary>
    public static IEnbRenderStateFactory Global = new EnbRenderStateFactory();

    /// <summary>0045C430(definition, ini, section, type, index): id = ConfigGetInteger(section, \"ID\" (00B70F94), index);
    /// then by type (strcmp): \"object\" -> 0045AB20(definition, ini, section, id), 0; \"message\" -> 0045B1E0(definition,
    /// id, LINK (-1), 0045A530(ini, section), MESSAGE (0)), 1; \"link\" -> 0045B300(definition, id, LINK, 0045A530), 5;
    /// \"bone\" -> 0045BC30(definition, ini, section, id), 2; \"effect_pass\" -> 0045B990(definition, ini, section, id), 6;
    /// \"sound\" -> 0045B3E0(definition, id, LINK, 0045A530, MESSAGE, SOUND or null), 3; \"anim\" -> 0045AD90(definition,
    /// ini, section, id), 4; any other type -1. MESSAGE (00B70FD0) defaults to 0, LINK (00B70FC8) to -1, SOUND (00B71170)
    /// through IniGetString ("", 0x104) passed only when longer than 0.</summary>
    public int CreateState(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, string type, int index)
    {
        int id = EnbRetailIni.GetInt(ini, section, "ID", index);
        return type switch
        {
            "object" => Object(definition, ini, section, id),
            "message" => Message(definition, ini, section, id),
            "link" => Link(definition, ini, section, id),
            "bone" => Bone(definition, ini, section, id),
            "effect_pass" => EffectPass(definition, ini, section, id),
            "sound" => Sound(definition, ini, section, id),
            "anim" => Anim(definition, ini, section, id),
            _ => -1,
        };
    }

    private static int Object(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, int id)
    {
        EnbRenderStateObject.Create(definition, ini, section, id);
        return 0;
    }

    private static int Bone(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, int id)
    {
        EnbRenderStateBone.CreateBone(definition, ini, section, id);
        return 2;
    }

    private static int EffectPass(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, int id)
    {
        EnbRenderStateEffectPass.CreateEffectPass(definition, ini, section, id);
        return 6;
    }

    private static int Message(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, int id)
    {
        int message = EnbRetailIni.GetInt(ini, section, "MESSAGE", 0);
        uint flags = EnbRenderStateLists.ReadFlags(ini, section);
        int link = EnbRetailIni.GetInt(ini, section, "LINK", -1);
        EnbRenderStateMessage.Create(definition, id, link, flags, message);
        return 1;
    }

    private static int Link(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, int id)
    {
        uint flags = EnbRenderStateLists.ReadFlags(ini, section);
        int link = EnbRetailIni.GetInt(ini, section, "LINK", -1);
        EnbRenderStateLink.Create(definition, id, link, flags);
        return 5;
    }

    private static int Sound(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, int id)
    {
        int message = EnbRetailIni.GetInt(ini, section, "MESSAGE", 0);
        int link = EnbRetailIni.GetInt(ini, section, "LINK", -1);
        uint flags = EnbRenderStateLists.ReadFlags(ini, section);
        string sound = EnbRetailIni.GetString(ini, section, "SOUND", "", 0x104);
        EnbRenderStateSound.Create(definition, id, link, flags, message, sound.Length > 0 ? sound : null);
        return 3;
    }

    private static int Anim(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, int id)
    {
        EnbRenderStateAnim.Create(definition, ini, section, id);
        return 4;
    }
}
