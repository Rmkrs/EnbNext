using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the login screen says about the game's files: that they are being brought up to date, or why that did not succeed. The same objects as long as it says the same.</summary>
public interface IEnbNextUpdate
{
    string Title { get; }
    /// <summary>For the player, a line each; empty: the title says it all.</summary>
    string Text { get; }
    /// <summary>It is over and he only has to read it: "OK" closes it, and so do Enter and Escape. Else he waits, and there is no button.</summary>
    bool IsOver { get; }
    /// <summary>Nobody can log in before it has gone well: he can try again, or quit.</summary>
    bool CanTryAgain { get; }
    /// <summary>Only a line, without a dialog: it waits for nothing, and takes no key and no click.</summary>
    bool IsLine => false;
    void TryAgain();
    /// <summary>When he has read it the program ends and starts anew.</summary>
    bool EndsProgram => false;
    /// <summary>What he has asked for himself can still be left: "Cancel".</summary>
    bool CanStop => false;
    void Stop() { }
    /// <summary>He has read it.</summary>
    void Close();
}

// What is said about the game's files: retail's own dialog, that of "Are you sure you want to quit?", in the middle, with everything else dim and not to be used. Only the word that the server did not answer is a line beside the boxes.
public sealed unsafe partial class EnbNextLoginInterface
{
    internal const string UpdateName = "NEXT_UPDATE";
    private const float LineLeft = -80f, LineWidth = 390f, LineRow = -46f;
    private static readonly string[] s_ok = ["OK"], s_again = ["Try again", "Quit"], s_cancel = ["Cancel"], s_none = [];

    private EnbInterfaceTextElementRenderObj? _line;
    private string _shownLine = "";
    private EnbQuestionWindow.Own? _dialog;
    private string? _dialogTitle, _dialogText;
    private int _typedIn = -1;
    private bool _asked;
    // He has read over a window he types in that the program will start anew: it does when that window is closed.
    private bool _ends;
    private const string Later = "EnbNext starts again when you are done here.";

    /// <summary>A window that he types in is over this one: the program ends when that is closed.</summary>
    public bool HasForm => ImportWindow is not null || ComposeWindow is not null;

    /// <summary>The dialog is seen: nothing behind it takes a key or a click.</summary>
    public bool SaysUpdate { get; private set; }
    /// <summary>For the tests.</summary>
    public EnbInterfaceTextElementRenderObj? UpdateLine => _line;
    /// <summary>For the tests: what the line says, that of the update or of the login.</summary>
    internal string LineText => _shownLine;

    // Who waits for his login reads first what the dialog says.
    protected override bool MayLogIn() => _own.Update is not { IsOver: true } && _own.MayLogIn();

    private void MakeLine(IEnbSceneClass scene)
    {
        _line = MakeText(MiddleText, scene, "", View98.Models1B8[0]);
        _line.SetHidden(true);
        _line.SetPosition(new Vector3(LineLeft + LineWidth * 0.5f, LineRow, 0f));
    }

    private void StepUpdate()
    {
        if (_line is null) return;
        var question = View98.Object34 as EnbQuestionWindow;
        bool isOurs = question?.Nexts?.Name == UpdateName, asks = !isOurs && View98.Object34 is IEnbViewQuestion { Open7C: true };
        // Whoever was asked whether he wants to quit, and does not, still waits for his login.
        if (_asked && !asks && WaitsC9) SetReady(false);
        _asked = asks;
        if (isOurs) TakeAnswer(question!);
        var update = ComesCA || GoesCB ? null : _own.Update;
        if (update is not { EndsProgram: true }) _ends = false;
        else if (_ends && !HasForm)
        {
            _ends = false;
            update.Close();
        }

        if (IsBehind && update is not { EndsProgram: true } || _ends) update = null;
        string words = update is null ? "" : HasForm ? Later : update.Text;
        string only = update is { IsLine: true } ? update.Text : "";
        if (!ReferenceEquals(_shownLine, only))
        {
            Write(_line, _shownLine = only);
            _line.SetHidden(only.Length == 0);
        }

        if (update is not { IsLine: false } said)
        {
            if (isOurs) question!.Close();
            EndUpdate();
            return;
        }

        if (question is null || !isOurs && question.Open7C)
        {
            SaysUpdate = false; // another question is there, and this one comes behind it
            return;
        }

        string[] answers = said.IsOver ? s_ok : said.CanTryAgain ? s_again : said.CanStop ? s_cancel : s_none;
        if (_dialog is null || !ReferenceEquals(_dialogTitle, said.Title) || !ReferenceEquals(_dialogText, words) || _dialog.Answers != answers)
        {
            _dialog = new(UpdateName, _dialogTitle = said.Title, _dialogText = words, answers) { IsRetails = true };
            if (isOurs) question.Say(_dialog);
        }

        if (isOurs) return;
        SaysUpdate = question.Ask(_dialog);
        HoldForm(SaysUpdate);
        SetReady(false);
    }

    private void TakeAnswer(EnbQuestionWindow question)
    {
        int answer = question.TakeAnswer("NEXT_UPDATE\0"u8);
        if (answer == 0 || _own.Update is not { } update) return;
        if (update.EndsProgram && HasForm) _ends = true;
        else if (update.IsOver) update.Close();
        else if (update.CanStop) update.Stop();
        else if (!update.CanTryAgain) return;
        else if (answer == 1) update.TryAgain();
        else Task9C.Quit();
    }

    private void LeaveBoxes()
    {
        if (NameA4 is not { } name || PasswordA8 is not { } password) return;
        if (name.Active3C || password.Active3C) _typedIn = name.Active3C ? 0 : 1;
        LogsInAC = false;
        name.SetActive(false);
        password.SetActive(false);
    }

    private void EndUpdate()
    {
        if (_dialog is null) return;
        (_dialog, _dialogTitle, _dialogText) = (null, null, null);
        SaysUpdate = false;
        HoldForm(false);
    }

    // A box that is written in gets the keys before any question does. So for every question on this screen, of the update, of the repair, or one of retail's, it is left as long as that is open; then he goes on in it.
    private void GiveKeysToQuestion()
    {
        if (View98.Object34 is IEnbViewQuestion { Open7C: true })
        {
            if (!IsBehind) LeaveBoxes();
            return;
        }

        int box = _typedIn;
        _typedIn = -1;
        if (box >= 0 && !LoggingInD9 && !ComesCA && !GoesCB && !IsBehind && !IsFetching) GoBackTo(box);
    }

    // It keeps what stands in it, and takes neither keys nor clicks meanwhile.
    private void HoldForm(bool held)
    {
        if (ImportWindow is { } import) import.IsHeld = held;
        if (ComposeWindow is { } compose) compose.IsHeld = held;
    }

    private void DropUpdate()
    {
        if (View98.Object34 is EnbQuestionWindow { Nexts.Name: UpdateName } question) question.Close();
        _dialog = null;
        SaysUpdate = false;
        Drop(ref _line);
    }

    /// <summary>A text in lines of so many units of the screen of 640 x 480, broken between its words, in the letters of <paramref name="like"/>.</summary>
    internal static void Break(EnbInterfaceTextElementRenderObj like, string line, float width, List<string> to)
    {
        while (line.Length > 1 && WidthOf(line) > width)
        {
            int end = line.Length - 1;
            while (end > 1 && WidthOf(line[..end]) > width) end--;
            int space = line.LastIndexOf(' ', end - 1);
            if (space > 0) end = space;
            to.Add(line[..end]);
            line = line[end..].TrimStart();
        }
        to.Add(line);

        float WidthOf(string text)
        {
            Span<byte> bytes = stackalloc byte[Math.Min(text.Length, 0xFF) + 1];
            System.Text.Encoding.Latin1.GetBytes(text.AsSpan(0, bytes.Length - 1), bytes);
            bytes[^1] = 0;
            return like.Font!.TextWidth(bytes) * 640f / like.DisplayWidth;
        }
    }
}
