using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The line the player types a chat message in (0x80 bytes, vtable 00AF99D8; chatgadg.cpp): one, made with the chat window
/// (00562D32). It shows nothing itself; the window draws its text (005714E2). Managed like every gadget; its texts are on the retail heap.
/// Type: +0x80.</summary>
public unsafe class EnbChatGadget : EnbInputGadget
{
    /// <summary>00B8C8A8: ChatGadg.cpp.</summary>
    private const uint File = 0x00B8C8A8;

    /// <summary>00BE7B98 and the maps beside it.</summary>
    public static IEnbControlKeys? Keys;
    /// <summary>00B8C714: the keys have no ids yet.</summary>
    private static bool s_keysUnset = true;

    /// <summary>For the tests, with <see cref="EnbControlKeysManager.Forget"/>.</summary>
    internal static void ForgetKeys() => s_keysUnset = true;

    /// <summary>00BE5E78: the module's name, made before main (0065BEA0).</summary>
    private static EnbHeapString s_module;

    [InlineArray(10)]
    private struct Lines
    {
        private nint _line;
    }

    /// <summary>+0x44: the client.</summary>
    public readonly IEnbInterfaceClient Client44;
    /// <summary>+0x48: the last ten lines, copies on the retail heap; <see cref="Submit"/> writes them.</summary>
    private Lines _lines48;
    /// <summary>+0x70: the place of the next line.</summary>
    public int NextLine70;
    /// <summary>+0x74: the line shown last.</summary>
    public int ShownLine74;
    /// <summary>+0x78: chat.ini, the messages kept under a key.</summary>
    private EnbIniClass _ini78;
    /// <summary>+0x7C: a line was brought back, so up goes on from it.</summary>
    public bool Recalled7C;

    /// <summary>The line at +0x48 + 4 i.</summary>
    public ref nint Line48(int i) => ref _lines48[i];

    /// <summary>0065BFD0(client) (thunk 00402C2F, RET 4): 0xFF characters, Enter in them allowed (00B08CA8). The first one names its keys to the
    /// ControlKeysManager: 0..11, then 12..20 to keep a message and 21..29 to send it. chat.ini is read.</summary>
    public EnbChatGadget(IEnbInterfaceClient client) : base(0xFF, 0x40, null)
    {
        Client44 = client;
        if (s_keysUnset)
        {
            s_keysUnset = false;
            if (s_module.Length == 0) s_module.Construct(P("chatgadg"u8));
            SetKeyId("Channel Message"u8, 0);
            SetKeyId("Radio Message"u8, 1);
            SetKeyId("Group Message"u8, 2);
            SetKeyId("Guild Message"u8, 3);
            SetKeyId("Local Message"u8, 4);
            SetKeyId("Sector Message"u8, 5);
            SetKeyId("Command Message"u8, 6);
            SetKeyId("Target Message"u8, 7);
            SetKeyId("Reply Last Message"u8, 8);
            SetKeyId("Reply Menu"u8, 9);
            SetKeyId("Target Position"u8, 10);
            SetKeyId("Player Position"u8, 11);
            Span<byte> name = stackalloc byte[0x18];
            for (int i = 1; i <= 9; i++)
            {
                Format(name, "Save Quick Message %d"u8, i);
                SetKeyId(name, i + 0xB);
                Format(name, "Send Quick Message %d"u8, i);
                SetKeyId(name, i + 0x14);
            }
        }
        _ini78 = new EnbIniClass();
        _ini78.LoadFile(EnbClientGameObject.Files!, "chat.ini");
    }

    private static byte* P(ReadOnlySpan<byte> text) => (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(text));

    private static void SetKeyId(ReadOnlySpan<byte> name, int id)
    {
        EnbHeapString key = default;
        fixed (byte* p = name) key.Construct(p);
        Keys!.SetKeyId(in s_module, in key, id);
        key.Destruct();
    }

    private static void Format(Span<byte> to, ReadOnlySpan<byte> format, int number)
    {
        var text = new EnbCrtSnprintf(to, format);
        text.Int(number);
        text.End();
    }

    /// <summary>vt+0 0065C940 -&gt; 0065C970: chat.ini, the ten lines, then the input gadget's.</summary>
    protected override void Destruct()
    {
        _ini78.Dispose();
        _ini78 = default;
        for (int i = 0; i < 10; i++)
        {
            EnbRetailHeap.FreeMemory((void*)_lines48[i]);
            _lines48[i] = 0;
        }
        base.Destruct();
    }

    /// <summary>vt+0x2C 0065CA10(event, x, y, events) (RET 0x10). While a view holds the game (+0x1368) every event is taken and does nothing. No key:
    /// false. Not active: only a key of the chat's own (<see cref="OnChatKey"/>). Active, a press: Tab the next destination, with shift the one
    /// before; Enter <see cref="Submit"/>; Escape leaves and the text goes; up and down bring the lines back; any other key types (fontclick.wav),
    /// or is a key of the chat's own. Then, on a release too, the gadget's 0065F4B0, true.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        var client = Client44.GetSClient()!;
        if (client.IsHeld1368) return true;
        if ((events & 0x100) == 0) return false;
        if (!Active3C)
        {
            if (!OnChatKey(ref e)) return false;
            GadgetOnEvent(ref e, x, y, events);
            return true;
        }
        if ((e.Flags & 0x1000) == 0)
        {
            switch (e.Key)
            {
                case 9:
                    if (client.ChatPanel127C is { } panel)
                    {
                        panel.RebuildDestinations();
                        panel.NextDestination((e.Flags & 0x100) != 0);
                    }
                    break;
                case 0xD:
                    Submit();
                    break;
                case 0x1B:
                    SetActive(false);
                    Text30->Clear();
                    break;
                case 0x26:
                    if (_lines48[ShownLine74] == 0) break;
                    if (Recalled7C)
                    {
                        do
                        {
                            if (--ShownLine74 < 0) ShownLine74 = 9;
                        } while (_lines48[ShownLine74] == 0);
                    }
                    ShowLine();
                    break;
                case 0x28:
                    if (_lines48[ShownLine74] == 0) break;
                    do
                    {
                        if (++ShownLine74 >= 10) ShownLine74 = 0;
                    } while (_lines48[ShownLine74] == 0);
                    ShowLine();
                    break;
                default:
                    if (Text30->Key(e))
                    {
                        EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2);
                        Changed38 = true;
                    }
                    else OnChatKey(ref e);
                    break;
            }
        }
        GadgetOnEvent(ref e, x, y, events);
        return true;
    }

    private void ShowLine()
    {
        Text30->Clear();
        Text30->InsertText((byte*)_lines48[ShownLine74]);
        Changed38 = true;
        Recalled7C = true;
    }

    /// <summary>SubmitChatInput 0065CCD0 (thunk 004069D8; raw): the line as a command (the client's vt+0x34), or said where the chat window says. It is kept, unless it is the one that was brought back or sent
    /// last, and the gadget is left. No sclient: reported (00B766B4, line 0x136), and all stays.</summary>
    protected virtual void Submit()
    {
        if (Client44.GetSClient() is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x136);
            return;
        }
        byte* line = Text30->CopyText(0xFFFFFFFF, null);
        if (*line == 0) EnbRetailHeap.FreeMemory(line);
        else
        {
            if (*line != '/' || !Client44.RunCommand34(line)) client.SubmitLine(line);
            byte* shown = (byte*)_lines48[ShownLine74];
            if (shown != null && MemoryMarshal.CreateReadOnlySpanFromNullTerminated(shown).SequenceEqual(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(line))) EnbRetailHeap.FreeMemory(line);
            else
            {
                if (_lines48[NextLine70] != 0) EnbRetailHeap.FreeMemory((void*)_lines48[NextLine70]);
                _lines48[NextLine70] = (nint)line;
                ShownLine74 = NextLine70;
                if (++NextLine70 == 10) NextLine70 = 0;
            }
        }
        Recalled7C = false;
        SetActive(false);
        Text30->Clear();
    }

    /// <summary>0065DE90(event) (thunk 004097B4, RET 4) -&gt; the key is one of the chat's. 0..8 choose where the line goes, 6 begins a command, 9 opens
    /// the menu of answers, 10 and 11 write a place, 12..20 keep the line under a number while it is active, else bring that one back, 21..29
    /// bring it back. What brings a whole text sends it when the gadget is not active; the others make it active (message_1.wav).
    /// No sclient: reported (00B766B4, line 0x1DA).</summary>
    private bool OnChatKey(ref EnbInputEvent e)
    {
        if (Client44.GetSClient() is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x1DA);
            return false;
        }
        int id = Keys!.FindKeyId(client, in s_module, ref e);
        if (id == -1) return false;
        var panel = client.ChatPanel127C;
        switch (id)
        {
            case 0:
                if (Active3C) return true;
                Text30->Clear();
                if (panel is null || !panel.SelectLastChannel()) return true;
                break;
            case 1:
                if (panel is null || !panel.SelectChannel(4)) return true;
                break;
            case 2:
                if (panel is null || !panel.SelectChannel(3)) return true;
                break;
            case 3:
                if (panel is null || !panel.SelectChannel(2)) return true;
                break;
            case 4:
                panel?.SelectChannel(1);
                break;
            case 5:
                panel?.SelectChannel(0);
                break;
            case 6:
                if (Active3C) return true;
                Text30->InsertText(P("/"u8));
                Typed3B = true;
                break;
            case 7:
                if (SelectTarget() is not { } found) return true;
                if (!found) panel?.SelectChannel(0);
                break;
            case 8:
                if (panel is null || !panel.SelectChannel(9)) return true;
                break;
            case 9:
                panel?.OpenReplyMenu(true);
                return true;
            case 10:
                if (WriteTargetPosition() && !Active3C) Submit();
                return true;
            case 11:
                WritePlayerPosition();
                if (!Active3C) Submit();
                return true;
            case >= 0x15 and <= 0x1D:
                if (!RecallMessage(id - 0x14)) return true;
                if (Active3C) Changed38 = true;
                else Submit();
                return true;
            case >= 0xC and <= 0x14:
                if (Active3C)
                {
                    KeepMessage(id - 0xB);
                    return true;
                }
                RecallMessage(id - 0xB);
                Typed3B = true;
                break;
            default:
                return false;
        }
        if (!Active3C)
        {
            EnbRslSoundSystem.LoadAudioResource("message_1.wav"u8, 2);
            SetActive(true);
        }
        Changed38 = true;
        return true;
    }

    /// <summary>The number of a kept message: outside 1..9 reported (00B8C958, 00B8C938), without an sclient too (00B766B4).</summary>
    private IEnbInterfaceClient? CheckMessage(int number, int line, int clientLine)
    {
        if (number < 1) EnbRetailReport.ReportFailIfTriggered(0x00B8C958, File, line);
        else if (number > 9) EnbRetailReport.ReportFailIfTriggered(0x00B8C938, File, line + 1);
        else if (Client44.GetSClient() is { } client) return client;
        else EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, clientLine);
        return null;
    }

    /// <summary>008B44E0 -&gt; 00A2AC7C: the avatar's id in decimal digits with a 0 behind them.</summary>
    private static void SectionOf(IEnbInterfaceClient client, Span<byte> section)
    {
        System.Buffers.Text.Utf8Formatter.TryFormat(client.AvatarId12E8, section, out int length);
        section[length] = 0;
    }

    /// <summary>0065E250(number) (RET 4): the text under MSG_number in the avatar's section of chat.ini, the file written, and a line that
    /// says so.</summary>
    public bool KeepMessage(int number)
    {
        if (CheckMessage(number, 0x265, 0x269) is not { } client) return false;
        byte* keyText = stackalloc byte[0x20], text = stackalloc byte[0x100], said = stackalloc byte[0x100];
        Span<byte> key = new(keyText, 0x20), section = stackalloc byte[0x18];
        Format(key, "MSG_%d"u8, number);
        Text30->CopyText(0x100, text);
        SectionOf(client, section);
        _ini78.PutString(section, key, new ReadOnlySpan<byte>(text, 0x100));
        _ini78.Save(EnbIniClass.WritingFiles!, "chat.ini");
        var line = new EnbCrtSnprintf(new Span<byte>(said, 0x100), "Quick message %s has been saved in %s."u8);
        line.Str(key);
        line.Str("chat.ini"u8);
        line.End();
        client.AddChatMessage(0, said, false);
        return true;
    }

    /// <summary>0065E3E0(number) (RET 4): the text of MSG_number put in at the cursor, nothing when there is none.</summary>
    public bool RecallMessage(int number)
    {
        if (CheckMessage(number, 0x281, 0x285) is not { } client) return false;
        Span<byte> key = stackalloc byte[0x14], section = stackalloc byte[0x18];
        byte* text = stackalloc byte[0x100];
        Format(key, "MSG_%d"u8, number);
        SectionOf(client, section);
        _ini78.GetString(section, key, "\0"u8, new Span<byte>(text, 0x100));
        Text30->InsertText(text);
        return true;
    }

    private static void Place(ref EnbCrtSnprintf text, EnbClientGameObject obj)
    {
        var at = obj.GetTransform28(true);
        text.Float(at.M14 * 0.001f);
        text.Float(at.M24 * 0.001f);
        text.Float(at.M34 * 0.001f);
        text.End();
    }

    // At 0065E02F; 0065E520 is the same as a function, which nothing calls.
    private void WritePlayerPosition()
    {
        if (Client44.GetPlayerObject() is not { } player) return;
        byte* text = stackalloc byte[0x100];
        var line = new EnbCrtSnprintf(new Span<byte>(text, 0x100), "Position (%1.2f, %1.2f, %1.2f) "u8);
        Place(ref line, player);
        Text30->InsertText(text);
        Changed38 = true;
    }

    /// <summary>0065E5E0 (thunk 00412ECC): "Target 'name' at (x, y, z) " of the main view's target, in thousands, or "No target.". <para>Two hazards of
    /// retail are refused. A target whose AuxData has no valid Name ends the client there (0065E684 reads at 0x84): here it is reported ("Name" 00B73CA8,
    /// without a line of retail's: 0), nothing is written and false, so the key does nothing. A name longer than the 0x100 bytes writes over the frame
    /// there: here the text is cut, and the place left out when no room is left.</para></summary>
    private bool WriteTargetPosition()
    {
        if (Client44.GetSClient()?.GetMainViewTarget() is not { } target) Text30->InsertText(P("No target."u8));
        else
        {
            byte* name = null, text = stackalloc byte[0x100];
            if (target.AuxDataTree != null)
            {
                var property = Client44.GetSClient()!.FindAuxDataText(target, "Name"u8);
                if (property == null)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B73CA8, File, 0);
                    return false;
                }
                name = property->Value;
            }
            TargetText(text, name, target);
            Text30->InsertText(text);
        }
        Changed38 = true;
        return true;
    }

    /// <summary>The text of <see cref="WriteTargetPosition"/> in 0x100 bytes, always with its 0.</summary>
    public static void TargetText(byte* text, byte* name, EnbClientGameObject target)
    {
        *text = 0;
        if (name != null && *name != 0)
        {
            var head = new EnbCrtSnprintf(new Span<byte>(text, 0x100), "Target '%s' at "u8);
            head.Str(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name));
            head.End();
            text[0xFF] = 0;
        }
        if (*text == 0) new EnbCrtSnprintf(new Span<byte>(text, 0x100), "Target at "u8).End();
        int length = EnbStringEditor.StrLen(text);
        if (length >= 0xFF) return;
        var line = new EnbCrtSnprintf(new Span<byte>(text + length, 0x100 - length), "(%1.2f, %1.2f, %1.2f) "u8);
        Place(ref line, target);
        text[0xFF] = 0;
    }

    /// <summary>0065E7C0(to the target) (thunk 00402F68, RET 4): active, with no text. To the target: only when <see cref="SelectTarget"/> found
    /// one.</summary>
    public void Open(bool toTarget)
    {
        if (Active3C || toTarget && SelectTarget() != true) return;
        SetActive(true);
        Changed38 = true;
        Text30->Clear();
    }

    /// <summary>0065E840 (thunk 00412607): the line goes to the player whose ship is the main view's target: its AuxData's Owner, from '[' on as many
    /// characters left out as ']' has before it, and two (005658B0). No such target: to all near (1), false. No sclient (00B766B4, line 0x2D9) or no chat
    /// window (00B8C9B4, line 0x2DC): reported, false. <para>A player's ship whose AuxData has no valid Owner ends the client there (0065E95E reads at
    /// 0x84). That hazard is refused: reported ("Owner" 00B7FACC, without a line of retail's: 0) and no answer, with which the callers do
    /// nothing.</para></summary>
    private bool? SelectTarget()
    {
        if (Client44.GetSClient() is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x2D9);
            return false;
        }
        if (client.ChatPanel127C is not { } panel)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8C9B4, File, 0x2DC);
            return false;
        }
        if (client.GetMainViewTarget() is { } target && target.AuxDataTree != null && target.IsActivePlayerType())
        {
            var property = client.FindAuxDataText(target, "Owner"u8);
            if (property == null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B7FACC, File, 0);
                return null;
            }
            byte* owner = property->Value;
            if (owner != null && *owner != 0)
            {
                EnbHeapString name = default;
                name.Construct(owner);
                uint open = name.Find(P("["u8), 0, 1), close = name.Find(P("]"u8), 0, 1);
                if (open != EnbHeapString.Npos && close != EnbHeapString.Npos) name.Erase(open, close + 2);
                panel.SelectPlayer(name.CStr());
                name.Destruct();
                return true;
            }
        }
        panel.SelectChannel(1);
        return false;
    }

    /// <summary>0065EBF0(to, size, cursor, insert) (thunk 0040FE43, RET 0x10): 006AA340 without a prompt and as it is. A size below 11 (00B8C9CC,
    /// line 0x30F) or no place (00B8C9C4, line 0x310) is asserted.</summary>
    public void GetText(byte* to, uint size, int* cursor, bool* insert)
    {
        if ((int)size <= 10) EnbRetailReport.ReportAssertionFailure(0x00B8C9CC, File, 0x30F);
        if (to == null) EnbRetailReport.ReportAssertionFailure(0x00B8C9C4, File, 0x310);
        GetText(to, size, cursor, insert, P("\0"u8), false);
    }
}
