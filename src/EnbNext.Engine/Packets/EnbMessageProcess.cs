using System.Globalization;
using EnbNext.Net7.Retail;

namespace EnbNext.Engine.Packets;

/// <summary>The lines over the screen (the sclient's +0x1280, EnbSClient.Lines1280) as the server's packets use them. <see cref="EnbLineDisplay"/>.</summary>
public unsafe interface IEnbServerLines
{
    /// <summary>005A7690(text, milliseconds, kind, priority) (RET 0x10): 0x20 with the packet's priority; 005A7A20 (0x21) is the same with 7, 005A7A50 (0x22) with 3.</summary>
    void Show(byte* text, int milliseconds, byte* kind, int priority);
    /// <summary>005A7A80(text) (0x23).</summary>
    void ShowSuperLine(byte* text);
    /// <summary>005A7DE0 (0x24): all of them go.</summary>
    void Clear();
}

/// <summary>The question in front of a view (+0x34) as the server's packets ask it: <see cref="EnbQuestionWindow"/>.</summary>
public interface IEnbServerQuestion
{
    /// <summary>00588A70(name, at the mouse, text, width, closes, first) (RET 0x18).</summary>
    void Ask(ReadOnlySpan<byte> name, bool atMouse, ReadOnlySpan<byte> text, int width, bool closes, bool first);
}

/// <summary>Process_Packet of the messages of the server: 0x1D, 0x1E, 0x20 to 0x24, 0x60, 0x62.</summary>
internal static unsafe class EnbMessageProcess
{
    internal const int QueuePriority = 7;
    private const int PushPriority = 3, QuestionWidth = 0x140;

    private static IEnbPacketSClient SClient(object to) => (IEnbPacketSClient)((EnbClientBase)to).GetSClient()!;

    /// <summary>0x1D: 00736760.</summary>
    public static bool MessageString(EnbPacket* packet, object to)
    {
        var self = (EnbMessageStringPacket*)packet;
        if (self->Text != null) (SClient(to) as EnbSClient)?.HearServer(self->Number, EnbGadget.TextOf(self->Text)); // Next's own
        SClient(to).AddChatMessage(self->Number, self->Text, false);
        return true;
    }

    /// <summary>0x1E: 00736930. Only kind 1, the invitation to a group, asks; every other one does nothing.</summary>
    public static bool GroupAction(EnbPacket* packet, object to)
    {
        var self = (EnbMessageStringPacket*)packet;
        if (self->Number == 1 && SClient(to) is EnbSClient { OwnAnswers.TakesInvitations: true } own) own.AcceptInvitation(); // Next's own
        else if (self->Number == 1) Ask(SClient(to), "GROUP_INVITE"u8, self->Text, closes: false);
        return true;
    }

    /// <summary>0x20: 00736A20.</summary>
    public static bool PriorityLine(EnbPacket* packet, object to) => Line(packet, to, ((EnbMessageLinePacket*)packet)->DisplayPriority);
    /// <summary>0x21: 00736AE0. The packet's own priority is not used.</summary>
    public static bool QueueLine(EnbPacket* packet, object to) => Line(packet, to, QueuePriority);
    /// <summary>0x22: 00736BA0. The packet's own priority is not used.</summary>
    public static bool PushLine(EnbPacket* packet, object to) => Line(packet, to, PushPriority);

    private static bool Line(EnbPacket* packet, object to, int priority)
    {
        var self = (EnbMessageLinePacket*)packet;
        SClient(to).ServerLines1280?.Show(self->Text, self->TimeMs, self->EphemeralType, priority);
        return true;
    }

    /// <summary>0x23: 00736C60.</summary>
    public static bool SuperLine(EnbPacket* packet, object to)
    {
        SClient(to).ServerLines1280?.ShowSuperLine(((EnbSuperLinePacket*)packet)->Text);
        return true;
    }

    /// <summary>0x24: 00736D00.</summary>
    public static bool ClearLines(EnbPacket* packet, object to)
    {
        SClient(to).ServerLines1280?.Clear();
        return true;
    }

    /// <summary>0x60: 00736800. Two lines: the time of the packet, and that of this PC, each with the line end that ctime gives.</summary>
    public static bool MessageTime(EnbPacket* packet, object to)
    {
        var self = (EnbMessageTimePacket*)packet;
        var sclient = SClient(to);
        Span<byte> time = stackalloc byte[EnbCTime.Size];
        AddTime(sclient, self->Colour, "Server Time: "u8, EnbCTime.Format(self->Time, time));
        AddTime(sclient, self->Colour, "Local Time: "u8, EnbCTime.Format((int)DateTimeOffset.UtcNow.ToUnixTimeSeconds(), time));
        return true;
    }

    private static void AddTime(IEnbPacketSClient sclient, int colour, ReadOnlySpan<byte> before, ReadOnlySpan<byte> time)
    {
        byte* line = stackalloc byte[0x4C];
        before.CopyTo(new Span<byte>(line, 0x4C));
        time.CopyTo(new Span<byte>(line + before.Length, 0x4C - before.Length));
        line[before.Length + time.Length] = 0;
        sclient.AddChatMessage(colour, line, false);
    }

    /// <summary>0x62: 00736DA0. The kind says which answers there are; with "OK" alone and "server_message" the answer only closes the question.</summary>
    public static bool Dialog(EnbPacket* packet, object to)
    {
        var self = (EnbDialogPacket*)packet;
        var sclient = SClient(to);
        switch (self->Type)
        {
            case 0: Ask(sclient, "OK"u8, self->Text, closes: true); break;
            case 1: Ask(sclient, "YES_NO"u8, self->Text, closes: false); break;
            case 2: Ask(sclient, "OK_CANCEL"u8, self->Text, closes: false); break;
            default: Ask(sclient, "server_message"u8, self->Text, closes: true); break;
        }
        return true;
    }

    // +0x34 of the station's view +0x135C while that is shown, else of the main view +0x1354. Without a view nothing is asked, and nothing is said about it.
    private static void Ask(IEnbPacketSClient sclient, ReadOnlySpan<byte> name, byte* text, bool closes)
        => sclient.ServerQuestion34?.Ask(name, false, System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text), QuestionWidth, closes, false);
}

/// <summary>ctime 00A2A97C of the C library (MSVC 6): "Wed Jan 02 02:03:55 1980" and a line end, in the time of this PC. A time below 0 has none; sprintf writes "(null)" for it.</summary>
internal static class EnbCTime
{
    /// <summary>Room for any of them.</summary>
    public const int Size = 0x20;

    public static ReadOnlySpan<byte> Format(int seconds, Span<byte> into)
    {
        if (seconds < 0) return "(null)"u8;
        var local = DateTimeOffset.FromUnixTimeSeconds(seconds).ToLocalTime();
        local.TryFormat(into, out int length, "ddd MMM dd HH:mm:ss yyyy\n", CultureInfo.InvariantCulture);
        return into[..length];
    }
}
