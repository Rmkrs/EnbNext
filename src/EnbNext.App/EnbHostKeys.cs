using SDL;

namespace EnbNext.App;

/// <summary>The keys that are Next's and not the client's, looked at before the client gets the event. </summary> <param
/// name="bound">Whether the player has given F11, with these modifiers, to an action of the game; then it is the game's.</param> <param
/// name="fullScreen">F11 without an action: window and full screen (<see cref="EnbHostWindow.ToggleFullScreen"/>).</param> <param
/// name="developer">Ctrl+Shift+F12: the developer's panel; false when it does not open.</param>
internal sealed class EnbHostKeys(Func<SDL_Keymod, bool> bound, Action fullScreen, Func<bool> developer)
{
    /// <summary>True: the client does not get it.</summary>
    internal bool Handle(in SDL_Event e)
    {
        if ((SDL_EventType)e.type != SDL_EventType.SDL_EVENT_KEY_DOWN) return false;
        switch (e.key.scancode)
        {
            case SDL_Scancode.SDL_SCANCODE_F11 when !bound(e.key.mod):
                if (!e.key.repeat) fullScreen();
                return true;
            case SDL_Scancode.SDL_SCANCODE_F12 when !e.key.repeat && (e.key.mod & SDL_Keymod.SDL_KMOD_CTRL) != 0 && (e.key.mod & SDL_Keymod.SDL_KMOD_SHIFT) != 0:
                return developer();
            default:
                return false;
        }
    }
}
