using System.Runtime.CompilerServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>Every run of this project looks at the handles of EnbManagedRef: a field that is copied, or freed twice, throws. And at its memory.</summary>
internal static class EnbManagedHandleCheck
{
    [ModuleInitializer]
    internal static void On()
    {
        EnbManagedHandles.Check(1 << 16);
        EnbTestProcessLimit.Watch();
    }
}
