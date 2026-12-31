using System.Runtime.CompilerServices;
using EnbNext.Engine.Packets;

namespace EnbNext.Net7.Tests;

/// <summary>In every run of this project an exception of a packet's handler reaches the caller of the loop, so that no fault hides.</summary>
internal static class EnbPacketFaultCheck
{
    [ModuleInitializer]
    internal static void On() => EnbSClientPackets.PassFaults = true;
}
