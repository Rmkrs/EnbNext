namespace EnbNext.RetailRender;

/// <summary>The last argument LogErrorMessage / LogInfoMessage pass to the format, as the call sites push it: the address
/// of one of retail's strings (or a plain value), or a C string on the heap or the stack, which retail's "%s" reads
/// through its pointer and which has no image address here: its bytes. Type: +0x4 (the pushed dword).</summary>
public readonly struct EnbReportArgument
{
    /// <summary>The pushed dword when it is an image address or a value (0 for a heap string).</summary>
    public readonly uint Address;
    /// <summary>The bytes of a heap or stack C string the pointer points at (null for an image address or value).</summary>
    public readonly byte[]? Text;

    private EnbReportArgument(uint address, byte[]? text)
    {
        Address = address;
        Text = text;
    }

    public static implicit operator EnbReportArgument(uint address) => new(address, null);
    public static implicit operator EnbReportArgument(byte[]? text) => new(0, text);
    public static implicit operator uint(EnbReportArgument argument) => argument.Address;
}

/// <summary>The retail report globals: ReportAssertionFailure 0040AA51 (a JMP to 004E9410) and ReportFailIfTriggered
/// 00402C3E (a JMP to 004E9450), cdecl (text, file, line), and the LogErrorMessage 0040862A (a JMP to 004BC260) both
/// call. Neither stops anything: they log and return, and the caller goes on. The text, file and format arguments are
/// the addresses of retail's strings, as the call sites push them.</summary>
public static class EnbRetailReport
{
    /// <summary>The queue side of LogErrorMessage: DAT_00BE55D0, the diagnostic message manager, with its enabled test
    /// thunk 004BCD10, FormatStringBounded (0x800 bytes of the format and the argument), QueueDiagnosticMessage(channel,
    /// tag, file, line, 8, 0, 0, text) and DispatchPendingDiagnosticMessages(manager). Null: no manager, nothing is
    /// queued (retail's test of DAT_00BE55D0).</summary>
    public delegate void DiagnosticQueue(uint channel, uint tag, uint file, int line, uint format, EnbReportArgument argument);

    /// <summary>DAT_00BE55D0 with its 004BCD10 test, as the delegate above.</summary>
    public static DiagnosticQueue? DiagnosticManager;

    /// <summary>LogErrorMessage 0040862A(channel, tag, file, line, format, argument) (body 004BC260): the profiler scope
    /// "Message_Error" (00B73BF4) when DAT_00C40488 is set, then, with the manager DAT_00BE55D0 set and enabled
    /// (004BCD10), the message formatted, queued and dispatched; then return.</summary>
    public static void LogErrorMessage(uint channel, uint tag, uint file, int line, uint format, EnbReportArgument argument)
        => DiagnosticManager?.Invoke(channel, tag, file, line, format, argument);

    /// <summary>LogInfoMessage 00405D3F(channel, tag, file, line, format, argument) (cdecl): the profiler scope
    /// "Message_Info" (00B73BD4) when DAT_00C40488 is set, then with the manager DAT_00BE55D0 set and enabled (004BCD10)
    /// the message formatted (FormatStringBounded 0x800) and queued as type 2 (LogErrorMessage queues type 8; the queue
    /// and its dispatch are elsewhere, so both reach the same delegate here); then return.</summary>
    public static void LogInfoMessage(uint channel, uint tag, uint file, int line, uint format, EnbReportArgument argument)
        => DiagnosticManager?.Invoke(channel, tag, file, line, format, argument);

    /// <summary>ReportAssertionFailure 0040AA51 -&gt; 004E9410(text, file, line): LogErrorMessage(the empty string
    /// 00BDA908, "G_ASSERT" 00B750AC, file, line, "ASSERTION FAILED: %s" 00B750B8, text), then return.</summary>
    public static void ReportAssertionFailure(uint text, uint file, int line)
        => LogErrorMessage(0x00BDA908, 0x00B750AC, file, line, 0x00B750B8, text);

    /// <summary>ReportFailIfTriggered 00402C3E -&gt; 004E9450(text, file, line): LogErrorMessage(00BDA908, "FAIL_IF"
    /// 00B750D4, file, line, "ERROR: %s" 00B750E0, text), then return.</summary>
    public static void ReportFailIfTriggered(uint text, uint file, int line)
        => LogErrorMessage(0x00BDA908, 0x00B750D4, file, line, 0x00B750E0, text);
}
