using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One tutorial line (0xC, AllocateMemory'd by the loader 006AC600): +0 the speech (sound) name and +4 the text
/// (DuplicateCString each), +8 SkipBlend.</summary>
public sealed class EnbTutorialLine
{
    /// <summary>+0</summary>
    public byte[]? Speech;
    /// <summary>+4</summary>
    public byte[]? Text;
    /// <summary>+8</summary>
    public byte SkipBlend;
}

/// <summary>One tutorial step (0x14): +0 its name (DuplicateCString), +4 the vector's allocator byte, +8..+0x10 the vector
/// of line pointers.</summary>
public sealed class EnbTutorialStep
{
    /// <summary>+0</summary>
    public byte[]? Name;
    /// <summary>+4</summary>
    public byte Allocator;
    /// <summary>+8..+0x10</summary>
    public readonly EnbStdVector<EnbTutorialLine?> Lines = new();

    /// <summary>006AC280 (fastcall): +0 freed and 0; each non-null line pointer: its +0 and +4 freed and 0, the line
    /// freed; end = begin; the storage freed; +8..+0x10 = 0.</summary>
    public void Destroy()
    {
        Name = null;
        foreach (var line in Lines.AsSpan())
        {
            if (line is null) continue;
            line.Speech = null;
            line.Text = null;
        }
        Lines.Tidy();
    }
}

/// <summary>The tutorial manager (tutorial.cpp; 0x30, DAT_00BE66C8): +4..+0x14 the SGI hashtable of the step names
/// (006AE250 with 100 asked: the bucket count is the first of the primes 00AFDB44..00AFDBB0 not below it, the same list
/// as the Lego hash's 00B02E88; a key hashes by 006AE7D0 = a copy of it, HashSharedStringTimesFive modulo the bucket
/// count; a node: +0 next, +4..+0x10 the key, +0x14 the step; the insert 006AEBF0 grows first by 006AEE60 for count + 1,
/// as the Lego hash does), +0x18 the list's allocator byte, +0x1C its sentinel (a 0xC node: +0 next, +4 prev, +8 the
/// name), +0x20 its size, +0x24 the current step, +0x28 its line index, +0x2C the last finished step's name.</summary>
public sealed class EnbTutorialManager
{
    /// <summary>DAT_00BE66C8, set only by 006ACF30.</summary>
    public static EnbTutorialManager? Current;

    /// <summary>006ACF30(manager) (cdecl, thunk 0040C1A3): DAT_00BE66C8 = it.</summary>
    public static void SetCurrent(EnbTutorialManager? manager) => Current = manager;

    /// <summary>00527729: the one of the client goes.</summary>
    public static void End()
    {
        Current?.Destroy();
        Current = null;
    }

    /// <summary>The names 006AD4B0 pushes when tutorial.dat exists, in its order (00B81470, 00B8147C, 00B7E064 twice,
    /// 00B7B640, 00B7B754, 00B7B6F4, 00B89EE4, 00B8A04C, 00B89F98, 00B89F2C, 00B8944C).</summary>
    private static readonly byte[][] TutorialDatSteps =
    [
        "Welcome"u8.ToArray(), "WelcomeReg"u8.ToArray(), "ClassSelectionIntro"u8.ToArray(),
        "ClassSelectionIntro"u8.ToArray(), "AvatarCreationIntro"u8.ToArray(), "AvatarCreationHead"u8.ToArray(),
        "AvatarCreationBody"u8.ToArray(), "ShipCreationGeometry"u8.ToArray(), "ShipCreationColor"u8.ToArray(),
        "ShipCreationDecal"u8.ToArray(), "ShipCreationName"u8.ToArray(), "ChooseShard"u8.ToArray(),
    ];

    /// <summary>+4..+0x14 (the bucket vector freed by the destructor's 006AE560: null).</summary>
    public EnbLegoHashMap<EnbTutorialStep>? Steps;
    /// <summary>+0x18: the stack byte local_101 the constructor copies (006AE250 only reads it); nothing in the call wrote
    /// it, so 0.</summary>
    public byte ListAllocator;
    /// <summary>+0x1C: the list's sentinel (006AE690(0, 0): a node linked to itself); 0 after the destructor.</summary>
    public EnbAvatarListNode<byte[]?>? ListHead;
    /// <summary>+0x20</summary>
    public int ListSize;
    /// <summary>+0x24</summary>
    public EnbTutorialStep? Step;
    /// <summary>+0x28</summary>
    public int LineIndex;
    /// <summary>+0x2C (FreeMemory'd before each new copy).</summary>
    public byte[]? LastStepName;

    /// <summary>006AC600 (fastcall, thunk 0041230F): 006AE250(this, 100) sizes the table; +0x18 = the unset stack byte;
    /// +0x1C = 006AE690(0, 0); +0x20..+0x2C = 0. IniDocumentCtorFromFile("tutorialdef.ini" 00B91B34) through the file
    /// factory (PTR_00BC77DC); not loaded -> LogErrorMessage("Tutorial Manager" 00B91ABC, 00BDA908, tutorial.cpp 00B91AD0,
    /// 0x5E, "tutorialdef.ini file not found" 00B91B0C). Else for n = 0, 1, ... while the section "TUTORIAL-%d" (00B91AAC)
    /// exists: its Step (00B91AA4) through 009CB020 (default "" 00BDA908) into a StringClass; a 0x14 step with +4 = the
    /// unset byte, +8..+0x10 = 0, +0 = DuplicateCString of it; 006ADE90 finds the name (a SharedString of its strlen). No
    /// node, or a node whose +0x14 is 0: for i = 0, 1, ... while the key "Speech%d" (00B91A60) exists (009C8FD0): Speech%d
    /// and "Text%d" (00B91A58) through 009CB020 (default ""), SkipBlend (00B91A4C, 009CB860, default 0), a 0xC line
    /// (DuplicateCString of the speech, then of the text, the byte) put at the end of the step's vector by 006AE020 (new
    /// storage of size + max(size, 1)); then 006AEBF0 finds or inserts the name and the node's +0x14 = the step. Else the
    /// step destroyed (006AC280) and freed, LogInfoMessage(00B91ABC, 00BDA908, 00B91AD0, 0x72, "Duplicate tutorial step
    /// definition encountered" 00B91A6C). Each StringClass released. After the sections 006AD4B0(this, 0); the document
    /// destroyed.</summary>
    public EnbTutorialManager(IEnbFileFactory files, Func<bool>? completed = null)
    {
        _completed = completed;
        Steps = new EnbLegoHashMap<EnbTutorialStep>(100);
        ListAllocator = 0;
        ListHead = NewNode(null, null);
        ListSize = 0;
        Step = null;
        LineIndex = 0;
        LastStepName = null;
        using var ini = new EnbIniClass();
        ini.LoadFile(files, "tutorialdef.ini");
        if (!ini.IsLoaded)
        {
            EnbRetailReport.LogErrorMessage(0x00B91ABC, 0x00BDA908, 0x00B91AD0, 0x5E, 0x00B91B0C, 0);
            return;
        }
        var stepName = new EnbStringClass();
        var speech = new EnbStringClass();
        var text = new EnbStringClass();
        for (int n = 0; ; n++)
        {
            byte[] section = Bytes("TUTORIAL-" + n);
            if (ini.FindSection(section) is null) break;
            ini.GetStringClass(ref stepName, section, "Step"u8, ""u8);
            var step = new EnbTutorialStep { Allocator = 0, Name = EnbNlpCrt.Duplicate(stepName.Text) };
            var name = step.Name.AsSpan(0, EnbNlpCrt.StrLen(step.Name));
            if (Steps.Find(name) is null)
            {
                for (int i = 0; ; i++)
                {
                    byte[] key = Bytes("Speech" + i);
                    if (ini.FindEntry(section, key) is null) break;
                    ini.GetStringClass(ref speech, section, key, ""u8);
                    ini.GetStringClass(ref text, section, Bytes("Text" + i), ""u8);
                    byte skipBlend = ini.GetBool(section, "SkipBlend"u8, false) ? (byte)1 : (byte)0;
                    var line = new EnbTutorialLine
                    {
                        Speech = EnbNlpCrt.Duplicate(speech.Text),
                        Text = EnbNlpCrt.Duplicate(text.Text),
                        SkipBlend = skipBlend,
                    };
                    step.Lines.PushBack(line);
                    text.Free();
                    speech.Free();
                }
                Steps.Set(System.Text.Encoding.Latin1.GetString(name), step);
            }
            else
            {
                step.Destroy();
                EnbRetailReport.LogInfoMessage(0x00B91ABC, 0x00BDA908, 0x00B91AD0, 0x72, 0x00B91A6C, 0);
            }
            stepName.Free();
        }
        ProbeTutorialDat(false);
    }

    /// <summary>006AE690(next, prev): a 0xC node, AllocateMemory'd; its next = next, or itself when 0; its prev = prev, or
    /// itself when 0.</summary>
    private static EnbAvatarListNode<byte[]?> NewNode(EnbAvatarListNode<byte[]?>? next, EnbAvatarListNode<byte[]?>? prev)
    {
        var node = new EnbAvatarListNode<byte[]?>();
        node.Next = next ?? node;
        node.Prev = prev ?? node;
        return node;
    }

    /// <summary>006B6880(name) (cdecl): the CRT's fopen(name, "rb" 00B719F0), relative to the process's current
    /// directory; opened -> fclose, true; else false.</summary>
    public static bool FileExists(string name) => File.Exists(name);

    // Not as in retail, whose folder is always that of client.exe: the program says whether the player has entered the game before (IEnbClientHost.TutorialCompleted). Null: the file, as there.
    private readonly Func<bool>? _completed;

    /// <summary>006AD4B0(this, skip) (thiscall): 006B6880("tutorial.dat" 00B91B6C) false -> false. Else, skip 0: each
    /// name of the list above DuplicateCString'd and put before the sentinel (the end) of the +0x18 list (006AE5A0 for
    /// the first nine, the same steps inline through 006AE690 for the last three), the size + 1 each; true.</summary>
    public bool ProbeTutorialDat(bool skip)
    {
        if (!(_completed?.Invoke() ?? FileExists("tutorial.dat"))) return false;
        if (!skip)
        {
            foreach (byte[] name in TutorialDatSteps)
            {
                var head = ListHead!;
                var node = NewNode(head, head.Prev);
                head.Prev = node;
                node.Prev!.Next = node;
                node.Value = EnbNlpCrt.Duplicate(name);
                ListSize++;
            }
        }
        return true;
    }

    /// <summary>006ACD10 (fastcall, thunk 00405C63), which RunClient 00527729 runs before FreeMemory (DAT_00BE66C8 is not
    /// cleared): the table walked from its first node (006AE420; buckets ascending, each chain from its head), each node's
    /// +0x14 step destroyed (006AC280) and freed; 006AED20 frees every node (its key released, 006ADFD0), each bucket 0,
    /// the count 0; each list node's +8 name freed; every list node erased (006AE700: unlinked, freed, the size - 1);
    /// +0x2C freed and 0; the list erased again, its sentinel freed, +0x1C = 0, +0x20 = 0; the buckets emptied again
    /// (006AEE30 per node), the count 0; 006AE560 frees the bucket vector (+8..+0x10 = 0).</summary>
    public void Destroy()
    {
        var steps = Steps!;
        foreach (var entry in steps.Entries()) entry.Value.Destroy();
        steps.Clear(null);
        var head = ListHead!;
        for (var node = head.Next!; node != head; node = node.Next!) node.Value = null;
        EraseList(head);
        LastStepName = null;
        EraseList(head);
        ListHead = null;
        ListSize = 0;
        steps.Clear(null);
        Steps = null;
    }

    /// <summary>The destructor's erase loop: each node after the sentinel through 006AE700(node): its prev's next = its
    /// next, its next's prev = its prev, freed, the size (+0x20) - 1.</summary>
    private void EraseList(EnbAvatarListNode<byte[]?> head)
    {
        var node = head.Next!;
        while (node != head)
        {
            var next = node.Next!;
            node.Prev!.Next = node.Next;
            node.Next!.Prev = node.Prev;
            ListSize--;
            node = next;
        }
    }

    /// <summary>006AE490(&amp;result, key) (thiscall RET 8): the bucket 006AE7D0(key, the bucket count); its chain from
    /// the head until a node whose key has the same bytes (REPE CMPSB over the shorter length) and the same length; that
    /// node or none (the result's +4 is the table).</summary>
    public EnbTutorialStep? Find(ReadOnlySpan<byte> name, out bool found)
    {
        var step = Steps!.Find(name);
        found = step is not null;
        return step;
    }

    /// <summary>006ACF50(name) (thiscall RET 4, thunk 00409345): a SharedString of the name; 006AE490; none ->
    /// LogErrorMessage(\"Tutorial Manager\" 00B91ABC, \"\" 00BDA908, tutorial.cpp 00B91AD0, 0xBE, \"Tutorial step %s not
    /// found!\" 00B91B48, the name) and +0x24 = 0; else +0x24 = the node's +0x14. +0x28 = 0.</summary>
    public void StartStep(ReadOnlySpan<byte> name)
    {
        var text = name[..StrLen(name)];
        var step = Find(text, out bool found);
        if (!found)
        {
            // The argument is the caller's name pointer, which the format's "%s" prints.
            EnbRetailReport.LogErrorMessage(0x00B91ABC, 0x00BDA908, 0x00B91AD0, 0xBE, 0x00B91B48, text.ToArray());
            Step = null;
        }
        else
            Step = step;
        LineIndex = 0;
    }

    /// <summary>006AD350 (fastcall, thunk 00418980): no +0x24 -> none. The index +0x28 below the step's line count (0
    /// without storage) with a line there -> index + 1 and the line. Else +0x2C freed and = DuplicateCString(the step's
    /// name), +0x24 = 0, +0x28 = 0, none.</summary>
    public EnbTutorialLine? NextLine()
    {
        var step = Step;
        if (step is null) return null;
        int index = LineIndex;
        int count = step.Lines.Capacity == 0 ? 0 : step.Lines.Count;
        if (index < count && step.Lines[index] is { } line)
        {
            LineIndex = index + 1;
            return line;
        }
        LastStepName = EnbNlpCrt.Duplicate(step.Name!);
        Step = null;
        LineIndex = 0;
        return null;
    }

    /// <summary>006AD1A0(name) (RET 4), which 00784EA0 asks: the step that was finished last (+0x2C) is this one; true once, for the name is freed then.</summary>
    public bool TakeFinished(ReadOnlySpan<byte> name)
    {
        if (LastStepName is not { } last || !last.AsSpan(0, StrLen(last)).SequenceEqual(name[..StrLen(name)])) return false;
        LastStepName = null;
        return true;
    }

    /// <summary>MarkUiCuePlayed 006AD0A0(name) (RET 4): a copy of the name at the end of the list +0x18. One that is there already stands there twice.</summary>
    public void MarkPlayed(ReadOnlySpan<byte> name)
    {
        var head = ListHead!;
        var node = NewNode(head, head.Prev);
        head.Prev = node;
        node.Prev!.Next = node;
        node.Value = EnbNlpCrt.Duplicate(name[..StrLen(name)]);
        ListSize++;
    }

    /// <summary>HasUiCueBeenPlayed 006AD120(name) (RET 4): it is in the list, compared letter by letter (strcmp).</summary>
    public bool HasBeenPlayed(ReadOnlySpan<byte> name)
    {
        name = name[..StrLen(name)];
        var head = ListHead!;
        for (var node = head.Next!; node != head; node = node.Next!)
            if (node.Value is { } played && played.AsSpan(0, StrLen(played)).SequenceEqual(name)) return true;
        return false;
    }

    private static byte[] Bytes(string s) => System.Text.Encoding.Latin1.GetBytes(s);

    private static int StrLen(ReadOnlySpan<byte> s)
    {
        int n = s.IndexOf((byte)0);
        return n < 0 ? s.Length : n;
    }
}
