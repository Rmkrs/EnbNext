using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The game callback object animation events go to: DAT_00BFA5B4, set by the sound init 0043E8D0 (0090A0A0) to
/// the object at 00BDAC40 (vtable 00AE74EC). vt+0 plays a sound by name at a transform (00440280 -> 0043EFE0), vt+4 loads
/// one (004402B0 -> LoadAudioResource(name, 2)).</summary>
public interface IEnbAnimationEventHook
{
    /// <summary>vt+0(name, root): an event played at the bone's transform.</summary>
    void Play(string name, in EnbPivotClass root);

    /// <summary>vt+4(name): an event whose third token was 2.</summary>
    void Load(string name);
}

/// <summary>One 0x0C event of a list: +0 the frame, +4 the name, +8 one when its third token parsed to 2.</summary>
public sealed class EnbAnimationEvent
{
    public int Frame;
    public string Name = "";
    public bool LoadOnly;
}

/// <summary>One 0x14 event list (0090A1D0): +0 a SimpleDynVecClass of event pointers (00B10434; add 0090A2E0), +0x10 the bone
/// name (the section's BoneName value, "" (00B8B3DC) without one). Made once, when WW3D starts.</summary>
public sealed class EnbAnimationEventList
{
    public readonly EnbSimpleDynVecClass<EnbAnimationEvent> Events = new();
    public string BoneName = "";
}

/// <summary>The animation sound events: a table of the event lists by animation name in capitals (00BFA5A0), all lists in order (00BFA588)
/// and the hook (00BFA5B4).</summary>
public static class EnbAnimationEventTable
{
    /// <summary>00BFA5A0: the lists by name; the value is the list's place in <see cref="AllLists"/>, where retail has its address. A later
    /// section of the same name hides the earlier one.</summary>
    public static EnbHashTemplateClass<int> Lists = new();
    /// <summary>BFA588 (count BFA598): every list added, in order; a DynamicVectorClass (add 0090A670).</summary>
    public static readonly EnbDynamicVectorClass<EnbAnimationEventList> AllLists = new();
    /// <summary>BFA5B4: the hook, null until the sound system sets it.</summary>
    public static IEnbAnimationEventHook? Hook;

    /// <summary>00909540(ini) (default "w3danimsound.ini", 00BB95FC), from WW3D init 00917660 when its third argument is 0:
    /// only while no list is loaded (BFA598 &lt; 1); the file from the factory (PTR_DAT_00BC77DC vt+4), read when available
    /// (vt+0x14) and given back (vt+8); each section, its name in capitals (00A41C70), gives a list: the BoneName key's value
    /// (case-sensitive key) to +0x10; every other key's value split on "," (00B6E8F8) into 2 or 3 tokens makes an event
    /// (frame = atoi of the first (00A27762), the second trimmed as the name, LoadOnly when a third parses to 2); a list
    /// with events goes into the table, an empty one is freed (00909B60). INIClass (009C7DA0) is read through the retail
    /// INI document's sections and keys in file order.</summary>
    public static void Load(IEnbFileFactory factory, string? name = null)
    {
        if (AllLists.Count >= 1) return;
        name ??= "w3danimsound.ini";
        if (factory.GetFile(name) is not { } file) return;
        string? text = null;
        if (file.IsAvailable(0) && file.Open(1) != 0)
        {
            using var bytes = new MemoryStream();
            var buffer = new byte[4096];
            int read;
            while ((read = file.Read(buffer)) > 0) bytes.Write(buffer, 0, read);
            file.Close();
            text = System.Text.Encoding.Latin1.GetString(bytes.ToArray());
        }
        factory.ReturnFile(file);
        if (text is null) return;
        LoadText(text);
    }

    /// <summary>The section walk of 00909540 on the INI text.</summary>
    public static void LoadText(string text)
    {
        var ini = EnbNext.Assets.EnbRetailIniDocument.ParseRetail(text);
        Span<Range> tokens = stackalloc Range[3];
        for (int section = 0; section < ini.SectionCount; section++)
        {
            var list = new EnbAnimationEventList();
            for (int index = 0; ini.TryGetEntry(section, index, out string entry, out string value); index++)
            {
                if (entry == "BoneName")
                {
                    list.BoneName = value;
                    continue;
                }
                int count = Split(value, tokens);
                if (count is > 1 and < 4)
                {
                    var evt = new EnbAnimationEvent
                    {
                        Frame = Atoi(value.AsSpan(tokens[0])),
                        Name = value.AsSpan(tokens[1]).Trim(" \t\r\n\v\f").ToString(),
                    };
                    if (count == 3 && Atoi(value.AsSpan(tokens[2])) == 2) evt.LoadOnly = true;
                    list.Events.Add(evt, 0);
                }
            }
            if (list.Events.Count == 0) continue;
            var key = new EnbStringClass();
            key.AssignManaged(ini.SectionName(section));
            key.ToUpper();
            Lists.Add(in key, AllLists.Count);
            key.Free();
            AllLists.Add(list);
        }
    }

    // The token walk of 00909540: from the value, while the rest is longer than one character: past a leading "," (only
    // after the first token), the text up to the next "," is a token when it is not empty or is the first; then on from
    // that next ",". A value of one character or none gives no token. Retail counts them first and copies them to an array of
    // StringClass; only the count and the first three are used.
    private static int Split(string value, Span<Range> tokens)
    {
        int count = 0;
        int at = 0;
        while (at + 1 < value.Length)
        {
            if (value[at] == ',' && count > 0) at++;
            int end = value.IndexOf(',', at);
            int stop = end < 0 ? value.Length : end;
            if (stop > at || count == 0)
            {
                if (count < tokens.Length) tokens[count] = at..stop;
                count++;
            }
            if (end < 0) break;
            at = end;
        }
        return count;
    }

    // atoi (00A27762 -> 00A276D7): leading white space, a sign, then decimal digits.
    private static int Atoi(ReadOnlySpan<char> s)
    {
        int i = 0;
        while (i < s.Length && (s[i] == ' ' || (s[i] >= '\t' && s[i] <= '\r'))) i++;
        bool negative = false;
        if (i < s.Length && (s[i] == '-' || s[i] == '+')) negative = s[i++] == '-';
        int value = 0;
        while (i < s.Length && s[i] >= '0' && s[i] <= '9') value = unchecked(value * 10 + (s[i++] - '0'));
        return negative ? -value : value;
    }

    /// <summary>The list of an animation name, else null: the look-up of 00909D30, 00909E60 and 00909F90 with their copy of the name in capitals
    /// (0090A340).</summary>
    public static unsafe EnbAnimationEventList? Find(string name)
    {
        var key = new EnbStringClass(0, true);
        key.AssignManaged(name);
        key.ToUpper();
        int entry = Lists.Find(in key);
        key.Free();
        return entry == -1 ? null : AllLists.Vector![Lists.Entries[entry].Value];
    }

    /// <summary>00909D30(anim): null anim gives null; else the list of its name (vt+8): its bone name (+0x10), or
    /// null without a list.</summary>
    public static string? BoneNameOf(EnbHAnimClass? anim)
    {
        if (anim is null) return null;
        return Find(anim.GetName())?.BoneName;
    }

    /// <summary>00909F90(anim, prev, cur, root): no hook or no animation gives prev; else for each event of the animation's
    /// list (by its name) whose frame f has prev &lt; f &lt;= cur: LoadOnly calls the hook's vt+4(name), else vt+0(name,
    /// root); the last fired frame is returned (as a float), else prev.</summary>
    public static float Fire(EnbHAnimClass? anim, float prev, float cur, in EnbPivotClass root)
    {
        if (Hook is not { } hook || anim is null) return prev;
        var list = Find(anim.GetName());
        if (list is null || list.Events.Count == 0) return prev;
        float last = prev;
        for (int i = 0; i < list.Events.Count; i++)
        {
            var evt = list.Events[i];
            float f = evt.Frame;
            if (prev < f && f <= cur)
            {
                if (evt.LoadOnly) hook.Load(evt.Name);
                else hook.Play(evt.Name, in root);
                last = f;
            }
        }
        return last;
    }

    /// <summary>00909C00: every entry back on the free list, every list freed, then the vector emptied and given a new block of
    /// its old size (vt+0xC, vt+8).</summary>
    public static void Shutdown()
    {
        Lists.Clear();
        AllLists.ClearToSize();
    }
}
