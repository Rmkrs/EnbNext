using System.Text;
using EnbNext.Engine;
using EnbNext.Net7;

namespace EnbNext.App;

/// <summary>A server that goes away does not end the client: the player is told and is at the login, where he can try again. The ported tasks are as retail has them, whose client ends with the answer to "Lost connection to the global server."; the host
/// answers differently: a login that ends that way is followed by a new one, with the same name. <para><see cref="EnbHostNetwork.ConnectToGlobal"/> does the other half: the login always gets a connection, and hears with its ticket whether there is a
/// server.</para></summary> <param name="makeLogin">The login at its first screen, with that name; null: without one. Who hears of a new login hears of this one too.</param> <param name="reconnect">While that is on its way nobody is told that he has
/// left.</param> <param name="byArguments">True: a login from the launch arguments, whose end is the client's (<see cref="EnbHostLaunch"/>).</param>
internal sealed unsafe class EnbHostWayBack(EnbHostWayBack.NewLogin makeLogin, EnbHostReconnect? reconnect = null, Func<bool>? byArguments = null)
{
    internal delegate EnbLoginTask NewLogin(byte* name);

    private static ReadOnlySpan<byte> Lost => "The connection to the server was lost. Please try logging in again.\0"u8;       // LoginFailureFeedback

    private EnbLoginTask? _failed;
    private bool _wasPlaying;

    /// <summary>Before each turn of the kernel. While nobody logs in, the player does not hear of a server that restarts. So one that has ended there is let go of, and the task makes the next one by itself.</summary>
    public void Before(EnbKernel kernel)
    {
        // Neither has he asked to leave, nor has the client told him of a lost connection.
        if (kernel.Front04 is EnbGameTask { Client78: { } client }) _wasPlaying = client is { LogoffKind138C: 0, IsConnectionLost: false };
        if (kernel.Front04 is not EnbLoginTask { Connected30: true, Mode24: EnbLoginTask.ModeLogin or EnbLoginTask.ModeLogsIn } login) return;
        if (login.Connection2C != null && !login.Connection2C->Vt->IsConnected(login.Connection2C)) login.Disconnect();
    }

    /// <summary>Behind each turn, and before anybody asks whether the client ends (<see cref="EnbKernel.IsAlive"/>).</summary>
    public void Behind(EnbKernel kernel)
    {
        if (kernel.Front04 is not EnbLoginTask login) return;
        if (_wasPlaying && reconnect is not { Active: true } && login.Question34 is { Open7C: false } question) question.Ask("OK\0"u8, Lost, 0x140);
        _wasPlaying = false;
        if (login.Mode24 == EnbLoginTask.ModeError) _failed = login;
        else if (login.Mode24 != EnbLoginTask.ModeEnd || !ReferenceEquals(login, _failed)) return;
        else if (byArguments?.Invoke() != true) Again(kernel, login);
    }

    private void Again(EnbKernel kernel, EnbLoginTask login)
    {
        _failed = null;
        kernel.Ends0C = false;
        var next = makeLogin(login.UserName1084);
        kernel.Add(next);
        kernel.BringToFront(next);
        kernel.Remove(login);
    }
}
