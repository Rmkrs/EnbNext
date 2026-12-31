using System.Globalization;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// What Edit mode shows of the client's own windows that are not open: their own art in its place; nothing is opened for it, so the server hears nothing. What Next has of its own shows its samples itself (EnbOwnDesk.Samples).
internal sealed partial class EnbOwnLayoutEditor
{
    private const string Row = "tsi03a_frame", Rows = "tsi03a", Buffs = "TSI02A";
    private readonly EnbOwnBuffs _buffs = new();

    private static string? FileOf(EnbUiGroup part) => part switch
    {
        EnbUiGroup.Cargo => "TSI04A",
        EnbUiGroup.Equipment => "tsi07a",
        EnbUiGroup.Vault => "VAULT00",
        EnbUiGroup.Character => "TSI15A",
        EnbUiGroup.Friends => "tsi28a",
        EnbUiGroup.Guild => "tsi35a",
        EnbUiGroup.GroupFinder => "tsi24a",
        EnbUiGroup.Loot => "PSI09A",
        EnbUiGroup.Map => "tsi26a",
        EnbUiGroup.Options => "opt01a",
        _ => null,
    };

    // Its page lies in a window of its own.
    private const string SkillPage = "TSI12B";

    private EnbOwnModelArt? ArtOf(EnbUiGroup part) => FileOf(part) is not { } file ? null : part is EnbUiGroup.Loot or EnbUiGroup.Map ? Desk.Models.Unfolded(file) : Desk.Models[file];

    // The interface's 640 x 480 with 0 in the middle.
    private EnbUiRect Native(EnbUiRect r)
    {
        double x = _layout.Size.Width / 640, y = _layout.Size.Height / 480;
        return new((320 + r.X) * x, (240 + r.Y) * y, r.Width * x, r.Height * y);
    }

    // On a bone of another model, as near as that is.
    private EnbUiRect? OnBone(string file, string bone, EnbUiRect r, double depth)
    {
        if (Desk.Models[file] is not { } art || art.Model.GetBoneIndex(bone) <= 0) return null;
        var at = art.Model.GetBoneTransform(bone);
        double near = 320 / (320 - at.M34 - depth);
        return Native(new((r.X + at.M14) * near, (r.Y - at.M24) * near, r.Width * near, r.Height * near));
    }

    private EnbUiRect? MemberAt(int i) => Desk.Models[Row] is { } art ? OnBone(Rows, "GROUP0" + (char)('0' + i), art.Design, 0) : null;
    private EnbUiRect? BuffAt(int i, EnbUiRect design) => OnBone(Buffs, (i < 10 ? "BUFF0" : "BUFF1") + (char)('0' + i % 10), design, 0);

    private EnbUiRect? SampleAt(EnbUiGroup part)
    {
        if (ArtOf(part) is { } art)
        {
            var place = Native(art.Design);
            return part == EnbUiGroup.Character && Desk.Models[SkillPage] is { } page ? place.Union(Native(page.Design)) : place;
        }

        EnbUiRect? all = null;
        if (part == EnbUiGroup.Group) for (int i = 0; i < EnbGroupWindow.Most; i++) all = MemberAt(i) is { } row ? all?.Union(row) ?? row : all;
        if (part != EnbUiGroup.Buffs) return all;
        _buffs.ReadSamples(0);
        foreach (var buff in _buffs.All) if (Desk.Models[buff.File] is { } icon && BuffAt(buff.Slot, icon.Design) is { } at) all = all?.Union(at) ?? at;
        return all;
    }

    private bool PutSample(EnbUiGroup part, EnbUiRect bounds)
    {
        switch (part)
        {
            case EnbUiGroup.Tooltip:
                Frame(EnbOwnFrameKind.Window, bounds);
                Write("Tooltip", bounds with { Height = bounds.Height / 2 }, new(.1f, 1, .1f), false);
                Write("Tooltips show here", bounds with { Y = bounds.Center.Y, Height = bounds.Height / 2 }, s_word, false);
                return true;
            case EnbUiGroup.Group:
                bool any = false;
                for (int i = 0; i < EnbGroupWindow.Most; i++)
                {
                    if (MemberAt(i) is not { } row || Desk.Models[Row] is not { } art) break;
                    any = true;
                    Model(art, row);
                    Write("Group member " + (i + 1).ToString(CultureInfo.InvariantCulture), row with { Width = row.Width * .66, Height = row.Height / 2 }, s_word, false);
                }

                return any;
            case EnbUiGroup.Buffs:
                bool some = false;
                foreach (var buff in _buffs.All)
                    if (Desk.Models[buff.File] is { } icon && BuffAt(buff.Slot, icon.Design) is { } at)
                    {
                        Model(icon, at);
                        some = true;
                    }

                return some;
            default:
                if (ArtOf(part) is not { } own) return false;
                if (part == EnbUiGroup.Character && Desk.Models[SkillPage] is { } skills) Model(skills, Native(skills.Design));
                Model(own, Native(own.Design));
                return true;
        }
    }
}
