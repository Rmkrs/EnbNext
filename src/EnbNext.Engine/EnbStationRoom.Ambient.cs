using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// Those of a station who walk about.
public sealed unsafe partial class EnbStationRoom
{
    // 00642740(person) (RET 4): what somebody does says a section with his first name in "%sstarbase_ambient.ini" (00B8B814), with t, j, p or n for whose station it is; his places are bones of the extra model. Without that model or that file there is nobody.
    // Not as in retail: nor without a place, for who has none reads before its list (0078BA20). Its own reports (00643330) stop a debugger only.
    partial void MakeAmbient(EnbStationPerson* person, EnbStationOccupant occupant)
    {
        if (ExtraBC is not { } extra || EnbClientGameObject.Files is not { } files) return;
        using var ini = new EnbIniClass();
        if (!ini.LoadFile(files, LetterOf(Whose) + "starbase_ambient.ini")) return;
        var data = EnbClientAvatarData.From(&person->Looks20);
        var name = data.Bytes.AsSpan(0xD4, EnbClientAvatarData.NameSize);
        byte[] section = name[..(name.IndexOf((byte)0) is >= 0 and var end ? Math.Min(end, 0x1F) : 0x1F)].ToArray();
        if (!Has(in ini, section, "Location00")) return;

        byte[] text = new byte[0x80];
        string Read(string key) => Encoding.Latin1.GetString(text, 0, Math.Max(ini.GetString(section, Encoding.ASCII.GetBytes(key), ""u8, text), 0)).TrimEnd('\0');
        string before = Read("OffsetBoneName"), to = Read("DestBoneName");       // 00B8B800, 00B8B7F0
        var made = new EnbAmbientAvatarObject(person->Field1C, data, (Client40!.GetSClient() as EnbSClient)?.EnvironmentMap1338);
        made.IsSequential = Has(in ini, section, "Sequential") && ini.GetBool(section, "Sequential"u8, false);
        made.SetHabits(ini.GetInt(section, "MinWait"u8, 5), ini.GetInt(section, "MaxWait"u8, 15), ini.GetInt(section, "RelocateChance"u8, 33), ini.GetInt(section, "ActionChance"u8, 67));

        var first = EnbMatrix3D.Identity;
        for (int i = 0; Has(in ini, section, $"Location{i:00}"); i++)
        {
            int bone = ini.GetInt(section, Encoding.ASCII.GetBytes($"Location{i:00}"), 0);
            if (before.Length != 0) made.AddPlaceBefore(extra.GetBoneTransform($"{before}{bone:00}"));       // 00B7EB74
            var place = extra.GetBoneTransform($"{to}{bone:00}");
            made.AddPlace(in place);
            if (i == 0) first = place;
        }

        int from = 0, last = -1;
        for (int i = 0; Has(in ini, section, $"Action{i:00}"); i++)
        {
            int number = ini.GetInt(section, Encoding.ASCII.GetBytes($"Action{i:00}"), 200);
            last += ini.GetInt(section, Encoding.ASCII.GetBytes($"Chance{i:00}"), 1);
            fixed (byte* thing = Encoding.Latin1.GetBytes(Read($"ExtraName{i:00}") + "\0"), moves = Encoding.Latin1.GetBytes(Read($"ExtraAnim{i:00}") + "\0")) made.AddAction(number, from, last, thing, moves);
            from = last + 1;
        }

        made.SetTransform(in first);
        PutPerson(made, in first);
        made.SetShadow(true);
        made.SetF204(1);
        made.F2BC?.SetLodBias(1f);
        made.SetRuns(false);
        occupant.Ambient08 = made;
    }

    private static bool Has(in EnbIniClass ini, byte[] section, string key) => ini.FindEntry(section, Encoding.ASCII.GetBytes(key)) is not null;
}
