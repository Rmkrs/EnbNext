namespace EnbNext.Engine.Packets;

/// <summary>What the handlers share (client/cpacket.cpp).</summary>
internal static class EnbPacketProcess
{
    /// <summary>Not in retail: what a handler needs and retail reads without a test is not there. Reported, and the caller does nothing.</summary>
    public static void ReportMissing() => EnbNext.RetailRender.EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0);

    /// <summary>The source file in their reports.</summary>
    public const uint File = 0x00B953F0;
}
