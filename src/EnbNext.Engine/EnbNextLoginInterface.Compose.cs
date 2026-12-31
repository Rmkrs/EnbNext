namespace EnbNext.Engine;

// The window in which a group is put together, over this one.
public sealed unsafe partial class EnbNextLoginInterface
{
    /// <summary>As long as it is there; this one waits behind it.</summary>
    public EnbNextComposeWindow? ComposeWindow { get; private set; }

    /// <summary>Another window is over this one.</summary>
    private bool IsBehind => ImportWindow is not null || ComposeWindow is not null || NewsWindow is not null;

    // Nothing of this window takes the letters or the mouse any more.
    private void StandBack()
    {
        CloseList();
        NameA4?.SetActive(false);
        PasswordA8?.SetActive(false);
        LogsInAC = false;
        SetReady(false);
        Cover();
    }

    private void ComeBack()
    {
        Uncover();
        if (!WaitsC9 && !ComesCA && !GoesCB && !SaysUpdate) SetReady(true);
    }

    private void Compose(Guid group)
    {
        if (_groups!.Compose(group) is not { } composer) return;
        StandBack();
        ComposeWindow = new EnbNextComposeWindow(View98, Scene44, composer);
        ComposeWindow.Open();
    }

    private void StepCompose()
    {
        if (ComposeWindow is not { } window) return;
        if (window.Open7C) window.Step();       // the view steps its screen alone
        if (window.Open7C) return;
        DropCompose();
        ComeBack();
    }

    private void DropCompose()
    {
        if (ComposeWindow is not { } window) return;
        ComposeWindow = null;
        window.SetView(null, false);
        window.Release();
    }
}
