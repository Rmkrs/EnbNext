using System.Runtime.CompilerServices;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>Every run of this project looks at the handles of EnbManagedRef: a field that is copied, or freed twice, throws.</summary>
internal static class EnbManagedHandleCheck
{
    [ModuleInitializer]
    internal static void On() => EnbManagedHandles.Check(1 << 16);
}
