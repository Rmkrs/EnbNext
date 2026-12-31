using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The bone name chain (Common/lego, table 00B08C5C, 0x14 bytes) inside an object on the retail heap, as the effect packets have
/// it: a vector of names, written as one text with '/' between them. The effects themselves are managed and hold theirs as an
/// <see cref="EnbStdVector{T}"/>, filled by <see cref="EnbLegoFactory.Split"/>.</summary>
public unsafe struct EnbBoneNameChain
{
    // +0x00 is the table: its functions delete, write (00846360) and read (00846870); a received packet uses none of them.
    /// <summary>+0x04.</summary>
    public EnbHeapVector<EnbHeapString> Names;

    /// <summary>00404ED5.</summary>
    public void Construct() => Names.Construct();

    /// <summary>00418633.</summary>
    public void Destruct() => Names.Destruct(&DestructName);

    /// <summary>00404070 with 00844CD0: from a text. The old names go first; the block of the vector stays. (Retail's report for a chain that
    /// is not empty cannot come: 00404070 has just emptied it.) An empty text has no name.</summary>
    public void Assign(ref readonly EnbHeapString text)
    {
        Clear();
        if (text.Length == 0) return;       // compared with the "" at 00BF3598
        byte* slash = stackalloc byte[] { (byte)'/', 0 };       // 00BAECD4 -> 00B6E654
        EnbHeapString separator = default;
        separator.Construct(slash);
        Split(in text, in separator);
        separator.Destruct();
    }

    private void Clear()
    {
        for (var name = Names.First; name != Names.Last; name++) name->Destruct();
        Names.Last = Names.First;
    }

    /// <summary>004FC2F0: the pieces between the separators, empty ones too; none behind a separator at the end.</summary>
    private void Split(ref readonly EnbHeapString text, ref readonly EnbHeapString separator)
    {
        Clear();
        if (text.Length == 0) return;
        uint at = 0;
        do
        {
            uint next = text.Find(separator.CStr(), at, separator.Length);
            EnbHeapString piece = default;
            piece.Construct();
            if (next == EnbHeapString.Npos)
            {
                piece.Assign(in text, at, EnbHeapString.Npos);
                Names.Append(&piece, &CopyName, &DestructName);
                piece.Destruct();
                return;
            }
            if (next != at) piece.Assign(in text, at, next - at);
            Names.Append(&piece, &CopyName, &DestructName);
            piece.Destruct();
            at = separator.Length + next;
        }
        while (at != text.Length);
    }

    /// <summary>00844A60: the names with '/' between them; "" without names. The caller destructs the text.</summary>
    public readonly void ToText(EnbHeapString* text)
    {
        text->Construct();
        if (Names.First == Names.Last) return;
        EnbHeapString all = default;
        all.ConstructCopy(in *Names.First);
        for (var name = Names.First + 1; name != Names.Last; name++)
        {
            all.Append(1, (byte)'/');
            all.Append(in *name);
        }
        text->Assign(in all);
        all.Destruct();
    }

    private static void CopyName(EnbHeapString* to, EnbHeapString* from) => to->ConstructCopy(in *from);

    private static void DestructName(EnbHeapString* self) => self->Destruct();
}
