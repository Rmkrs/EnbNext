using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The one set of client objects of the process: the asset manager DAT_00BFAEE0, WW3D and the device C0063C, made once by
/// RunClient 00526DE0 at the start and gone at the exit. Every view draws on them; none makes or resizes them. The size is the
/// window's (00BB9C48 / 00BB9C4C), given by the owner of the window before a frame begins.
/// <para>The files come from the installation, not from the bundle of a screen: the front end and the session each load a bundle of
/// their own over the same folder, and the first one's file resolver serves the whole run.</para>
/// <para>Another graphics card means another GL context, on which nothing of the old one exists: the host ends before and starts
/// again after it. Retail has no such step.</para></summary>
internal static class EnbRetailHost
{
    private const int GlCurrentProgram = 0x8B8D;
    private static EnbOpenGlDX8Program? s_program;
    private static EnbGlApi? s_gl;

    /// <summary>The client objects, or null before the start, after the end and when they could not be made.</summary>
    internal static EnbRetailStaticMeshes? Current { get; private set; }

    /// <summary>Why there is no host.</summary>
    internal static string Diagnostic { get; private set; } = NotStarted;
    private const string NotStarted = "the retail host has not been started";

    /// <summary>The adapter's program, which a view binds while it draws through the host.</summary>
    internal static int Program => s_program!.Program;

    /// <summary>In RunClient's order: the asset manager and WW3D's init (the constructor), the mode set with the device create
    /// (00442CB0), a thumbnail made for a texture that has none (00442D91: 00BFAEA5 = 1) and the thumbnail packages (004E4D10). The
    /// .th6 files are the client's own (EnbThumbnailFiles), in place before the device create reads global.th6 (0091B840). A second call while the host lives does nothing. A failure leaves no host
    /// and its reason in <see cref="Diagnostic"/>; the views then draw as they do without WW3D.</summary>
    /// <param name="thumbnailFolder">Where the thumbnails are kept (EnbThumbnailFiles.DefaultFolder for the player); null: in memory only.</param>
    internal static bool Start(EnbGlApi gl, IEnbFileFactory files, string clientExecutablePath, string? mixFilesDirectory, int width, int height, string? thumbnailFolder = null)
    {
        if (Current is not null) return true;
        gl.GetIntegerv(GlCurrentProgram, out int previous);
        EnbRetailStaticMeshes? host = null;
        try
        {
            EnbThumbnailFiles? thumbnails = null;
            if (mixFilesDirectory is not null)
                EnbThumbnailManager.MixfileFiles = thumbnails = new EnbThumbnailFiles(mixFilesDirectory, thumbnailFolder);
            var program = EnbOpenGlDX8Program.Create(gl);
            gl.UseProgram(program.Program);
            var device = s_making = program.CreateDevice();
            host = new EnbRetailStaticMeshes(files, device);
            host.CreateDevice(new EnbOpenGlD3D8(gl, device), width, height, EnbMissingTexture.Load(clientExecutablePath));
            EnbThumbnailManager.MakeOnDemand = true;
            if (mixFilesDirectory is not null) EnbRetailStaticMeshes.RegisterThumbnailPackages(mixFilesDirectory);
            thumbnails?.Release();
            (Current, s_program, s_gl, Diagnostic) = (host, program, gl, "");
            return true;
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or IOException)
        {
            host?.Dispose();
            Diagnostic = "retail host: " + e.Message;
            return false;
        }
        catch
        {
            host?.Dispose();
            throw;
        }
        finally
        {
            s_making = null;
            gl.UseProgram(previous);
        }
    }

    // While the start still goes on.
    private static EnbOpenGlDX8Device? s_making;

    /// <summary>The window's client area now. A new size resets the device, which makes GL objects, so the program bound before is
    /// bound again.</summary>
    internal static void Resize(int width, int height)
    {
        if (Current is not { } host || width <= 0 || height <= 0) return;
        if (host.Dx8.ResolutionWidth == width && host.Dx8.ResolutionHeight == height) return;
        var gl = s_gl!;
        gl.GetIntegerv(GlCurrentProgram, out int previous);
        gl.UseProgram(Program);
        try
        {
            host.Resize(width, height);
            EnbTextStyleManager.Instance?.TakeSize();
        }
        finally { gl.UseProgram(previous); }
    }

    /// <summary>Another GL context in place of the one the host was started on, bound now: the graphics device was lost and there is a new
    /// one, or the player chose another card. Nothing of the client ends: retail's own way back from a lost device (00921C50) runs, and
    /// its Reset gives every texture and buffer its GL side again. False: there is no host, or the new device went too.</summary>
    internal static bool Renew(EnbGlApi gl)
    {
        if (Current is not { } host || host.Dx8.Device is not EnbOpenGlDX8Device device) return false;
        gl.GetIntegerv(GlCurrentProgram, out int previous);
        s_gl = gl;
        device.Renew(gl);
        host.Dx8.DeviceLost = true;
        try { return host.Dx8.RecoverLostDevice(); }
        finally { gl.UseProgram(previous); }
    }

    /// <summary>Within a frame of the client something is drawn that does not know of retail's device (<see cref="EnbOpenGlDX8Device.DrawPlain"/>).</summary>
    internal static void DrawPlain(EnbGlApi gl, Action<EnbGlApi> draw)
    {
        if ((Current?.Dx8.Device ?? s_making) is EnbOpenGlDX8Device device) device.DrawPlain(gl, draw);
        else draw(gl);
    }

    /// <summary>The host's: is the graphics device gone? The client then draws nothing until <see cref="Renew"/>, as retail does (00924890, 009179D0).</summary>
    internal static void AskWhetherLost(Func<bool> lost)
    {
        if (Current?.Dx8.Device is EnbOpenGlDX8Device device) device.Lost = lost;
    }

    /// <summary>The end of the client (RunClient's shutdown steps), while the GL context still is there.</summary>
    internal static void Stop()
    {
        if (Current is not { } host) return;
        (Current, s_program, s_gl, Diagnostic) = (null, null, null, NotStarted);
        host.Dispose();
    }
}
