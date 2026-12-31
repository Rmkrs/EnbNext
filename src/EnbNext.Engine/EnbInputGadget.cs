using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A gadget that takes the keys while it is the active one (0x44 bytes, vtable 00AFD980, 30 slots; textgadg.cpp): the base of
/// the text gadget 00AFDA10 and the chat gadget 00AF99D8. Its two texts and their buffers are on the retail heap. Type: +0x44.</summary>
public unsafe class EnbInputGadget : EnbGadget
{
    /// <summary>00B91874: textgadg.cpp.</summary>
    private const uint File = 0x00B91874;

    /// <summary>00BE66C0 ("ActiveUI"): the gadget that gets the keys.</summary>
    public static EnbInputGadget? ActiveUI;

    /// <summary>+0x30: the text.</summary>
    public EnbStringEditor* Text30;
    /// <summary>+0x34: as many stars, made when they are asked for.</summary>
    public EnbStringEditor* Stars34;
    /// <summary>+0x38: the text or <see cref="Active3C"/> changed.</summary>
    public bool Changed38;
    /// <summary>+0x39: left with Tab, and no gadget follows.</summary>
    public bool Tab39;
    /// <summary>Not in the original client: <see cref="Tab39"/> was with shift; and: left with Enter.</summary>
    public bool TabsBack, Entered;
    /// <summary>+0x3A: left with Escape.</summary>
    public bool Escape3A;
    /// <summary>+0x3B: something was typed; without it the text goes when the gadget becomes active.</summary>
    public bool Typed3B;
    /// <summary>+0x3C: it gets the keys.</summary>
    public bool Active3C;
    /// <summary>+0x40: the gadget Tab goes to.</summary>
    public EnbInputGadget? Next40;
    /// <summary>Next's own, for a name or a password of the login: what is pasted goes in as it is, only without line ends. Any other box takes of it what can be typed (<see cref="EnbStringEditor.Key"/>).</summary>
    public bool Pastes;

    /// <summary>006AA000(max length, flags, characters) (RET 0xC; raw): takes keys (0x100); the text with these flags, the stars with those of
    /// 00B08CC4.</summary>
    public EnbInputGadget(int maxLength, uint flags, byte* characters) : base(0x100)
    {
        Text30 = EnbStringEditor.Construct(EnbRetailHeap.AllocateMemory<EnbStringEditor>(), maxLength, null, flags, characters);
        Stars34 = EnbStringEditor.Construct(EnbRetailHeap.AllocateMemory<EnbStringEditor>(), maxLength, null, 0x2C0, null);
    }

    /// <summary>vt+0 006AA110 -&gt; 006AA140: the active one is no longer (006AA720 itself, not the slot); both texts
    /// freed.</summary>
    protected override void Destruct()
    {
        if (ActiveUI == this) SetActiveHere(false);
        if (Text30 != null)
        {
            Text30->Destruct();
            EnbRetailHeap.FreeMemory(Text30);
            Text30 = null;
        }
        if (Stars34 != null)
        {
            Stars34->Destruct();
            EnbRetailHeap.FreeMemory(Stars34);
            Stars34 = null;
        }
        base.Destruct();
    }

    /// <summary>vt+0x2C 006AA200(event, x, y, events) (RET 0x10; raw): false without a key event or when it is not active. A press: Tab
    /// (Roll_Select02b.wav) leaves it for <see cref="Next40"/>, or notes it; Enter (the same sound) and Escape (noted) leave it; any other key clicks
    /// (fontclick.wav) and goes to the text. Then, on a release too, the base's, and true.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if ((events & 0x100) == 0 || !Active3C) return false;
        if ((e.Flags & 0x1000) == 0)
        {
            switch (e.Key)
            {
                case 9:
                    TabsBack = (e.Flags & 0x100) != 0;
                    EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2);
                    SetActive(false);
                    if (Next40 is not null) Next40.SetActive(true);
                    else Tab39 = true;
                    break;
                case 0xD:
                    EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2);
                    SetActive(false);
                    Entered = true;
                    break;
                case 0x1B:
                    EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2);
                    SetActive(false);
                    Escape3A = true;
                    break;
                default:
                    EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2);
                    if (Pastes && EnbClipboard.IsPaste(in e)) EnbClipboard.Host!.Read(Paste);
                    else if (Text30->Key(e)) Typed3B = Changed38 = true;
                    break;
            }
        }
        base.OnEvent(ref e, x, y, events);
        return true;
    }

    // As much as there is room for; the copy with its 0 is cleared, for it can be a password.
    private void Paste(ReadOnlySpan<byte> pasted)
    {
        int most = Text30->MaxLength08, count = 0;
        byte* text = stackalloc byte[most + 1];
        var copy = new Span<byte>(text, most + 1);
        copy.Clear();
        for (int i = 0; i < pasted.Length && count < most; i++) if (pasted[i] >= ' ') copy[count++] = pasted[i];
        if (Text30->InsertText(text)) Typed3B = Changed38 = true;
        System.Security.Cryptography.CryptographicOperations.ZeroMemory(copy);
    }

    /// <summary>0065F4B0 itself, for the chat gadget, whose slot goes round 006AA200.</summary>
    private protected void GadgetOnEvent(ref EnbInputEvent e, float x, float y, uint events) => base.OnEvent(ref e, x, y, events);

    /// <summary>vt+0x30 0065C920: never on it.</summary>
    public override bool HitTest(float x, float y) => false;

    /// <summary>vt+0x74 006AA720(on).</summary>
    public virtual void SetActive(bool on) => SetActiveHere(on);

    /// <summary>006AA720(on) (thunk 0040C211, RET 4; raw): nothing when it is so already. On: the active gadget is this one (it was already:
    /// reported, 00B918A4, line 0x123; another one: that one's vt+0x74(0)), and a text nobody typed in goes. Off: none is, if it was
    /// this. Then the key repeat on or off (0042EE00) and the flag +0x38.</summary>
    private protected void SetActiveHere(bool on)
    {
        if (Active3C == on) return;
        Active3C = on;
        if (on)
        {
            Entered = false;
            if (ActiveUI == this) EnbRetailReport.ReportFailIfTriggered(0x00B918A4, File, 0x123);
            else ActiveUI?.SetActive(false);
            ActiveUI = this;
            if (!Typed3B) Text30->Clear();
        }
        else if (ActiveUI == this) ActiveUI = null;
        EnbInputHandlers.SetKeyRepeat(Active3C);
        Changed38 = true;
    }

    /// <summary>006AA340(to, size, cursor, insert, prompt, as stars) (RET 0x18; raw): the prompt and behind it the text (or as many stars), cut at the
    /// size; the cursor's place in it and <see cref="EnbStringEditor.Insert1C"/> for a caller that wants them. No place to write
    /// is asserted ("print" 00B8C9C4, line 0xC2), and so is a prompt that does not fit (00B91840, line 0xC7), which is copied all the
    /// same. (The assertion of line 0xC3 cannot fire: without a cursor retail uses its own.) Retail has 0x100 bytes for the stars.</summary>
    public void GetText(byte* to, uint size, int* cursor, bool* insert, byte* prompt, bool asStars)
    {
        int ownCursor;
        if (cursor == null) cursor = &ownCursor;
        if (to == null) EnbRetailReport.ReportAssertionFailure(0x00B8C9C4, File, 0xC2);
        if (prompt == null) *to = 0;
        else
        {
            int length = EnbStringEditor.StrLen(prompt);
            if (size <= (uint)length) EnbRetailReport.ReportAssertionFailure(0x00B91840, File, 0xC7);
            new ReadOnlySpan<byte>(prompt, length + 1).CopyTo(new Span<byte>(to, length + 1));
        }
        *cursor = EnbStringEditor.StrLen(to);
        var text = Text30;
        if (asStars)
        {
            MakeStars();
            text = Stars34;
        }
        byte* copy = text->CopyText(0xFFFFFFFF, null);
        int start = EnbStringEditor.StrLen(to);
        // strncat 00A2A7A0
        uint room = size - (uint)start - 1;
        byte* end = to + start;
        for (byte* from = copy; room != 0 && *from != 0; room--) *end++ = *from++;
        *end = 0;
        *cursor += (int)(Text30->Cursor18 - Text30->Text00);
        EnbRetailHeap.FreeMemory(copy);
        if (insert != null) *insert = Text30->Insert1C;
    }

    /// <summary>006AA570(text, keep) (RET 8): the text put in at the cursor, instead of the old one or, with <paramref name="keep"/>, into
    /// it.</summary>
    public void SetText(byte* text, bool keep)
    {
        Changed38 = true;
        if (!keep) Text30->Clear();
        if (text != null && *text != 0) Text30->InsertText(text);
    }

    /// <summary>006AA5F0 (and inline in 006AA340): <see cref="Stars34"/> as long as the text. Nothing calls it.</summary>
    public void MakeStars()
    {
        byte* stars = stackalloc byte[0x100];
        var span = new Span<byte>(stars, 0x100);
        int length = EnbStringEditor.StrLen(Text30->Text00);
        span[..length].Fill((byte)'*');
        span[length] = 0;
        Stars34->Clear();
        Stars34->InsertText(stars);
    }

    /// <summary>006AA690: the length of the text.</summary>
    public int GetLength() => EnbStringEditor.StrLen(Text30->Text00);

    /// <summary>006AA6C0: a copy of the text on the retail heap, which the caller frees.</summary>
    public byte* CopyText() => Text30->CopyText((uint)EnbStringEditor.StrLen(Text30->Text00) + 1, null);

    /// <summary>006AA6F0: the same of the stars. Nothing calls it.</summary>
    public byte* CopyStars() => Stars34->CopyText((uint)EnbStringEditor.StrLen(Stars34->Text00) + 1, null);
}
