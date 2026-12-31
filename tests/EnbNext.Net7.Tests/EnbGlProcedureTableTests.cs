using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

// The exact zero-allocation count of the cached lookup is load-sensitive (it failed only in the saturated parallel run):
// it runs in the non-parallel collection with the other exact allocation counts.
[Collection(LoadSensitiveCollection.Name)]
public sealed class EnbGlProcedureTableTests
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Twice(int value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Other(int value);

    [Fact]
    public void EachEntryPointIsConvertedOncePerContextAndSignature()
    {
        // Deliberately no GL context: the resolver hands out the C runtime's abs export for every name.
        nint address = NativeLibrary.GetExport(NativeLibrary.Load("ucrtbase.dll"), "abs");
        int resolved = 0;
        var gl = (EnbGlApi)RuntimeHelpers.GetUninitializedObject(typeof(EnbGlApi));
        typeof(EnbGlApi).GetField("resolver", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(gl, (Func<string, nint>)(name => { resolved++; return name == "missing" ? 0 : address; }));

        var first = gl.Procedure<Twice>("glTwice");
        Assert.Equal(7, first(-7));
        Assert.Same(first, gl.Procedure<Twice>("glTwice"));
        Assert.Equal(1, resolved);
        Assert.NotSame((Delegate)first, gl.Procedure<Other>("glTwice"));
        Assert.NotSame(first, gl.Procedure<Twice>("glAgain"));
        Assert.Equal(3, resolved);
        Assert.Throws<NotSupportedException>(() => gl.Procedure<Twice>("missing"));

        EnbAllocations.None(100, () => gl.Procedure<Twice>("glTwice"));
    }
}
