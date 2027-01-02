using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// What the server and the client ask the player, and what his answers do (sclient.cpp).
public unsafe partial class EnbSClient
{
    // The kinds of a question of the server: before the view, or on the chat's button.
    private const int InFront = 0, OnTheButton = 1, KindsOfAction = 2;

    private static ReadOnlySpan<byte> ConfirmedAction => "CONFIRMED_ACTION_DIALOG"u8;

    // +0x11AC and +0x11DC: the ids of what is asked, the oldest first; +0x120C and +0x123C: those of them that are over already. A std::deque each in retail.
    private EnbHeapVector<uint> _asked11AC, _asked11DC, _over120C, _over123C;

    /// <summary>+0x1378: 1 while the player is asked whether his ship shall be as new ("/resetship").</summary>
    public int ResetShip1378;

    /// <summary>How many wait on the chat's button.</summary>
    internal int ActionsOnTheButton => _asked11DC.Count;

    /// <summary>How many of them there are, over or not.</summary>
    internal int ActionCount => _asked11AC.Count + _asked11DC.Count + _over120C.Count + _over123C.Count;

    private void DestroyAnswers()
    {
        _asked11AC.Destruct();
        _asked11DC.Destruct();
        _over120C.Destruct();
        _over123C.Destruct();
    }

    // The question of the view that is shown (its vt+0x1C, there +0x34); what is missing is reported.
    private EnbQuestionWindow? FindQuestion(int noViewLine, int noListLine, int noQuestionLine)
    {
        if (!HasList(noViewLine, noListLine, out var view)) return null;
        if (view?.Object34 is EnbQuestionWindow question) return question;
        EnbRetailReport.ReportFailIfTriggered(0x00B9865C, SourceFile, noQuestionLine);
        return null;
    }

    private bool HasList(int noViewLine, int noListLine, out EnbUiView? view)
    {
        view = null;
        if (ActiveView1350 is not { } shown)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B98674, SourceFile, noViewLine);
            return false;
        }

        if (shown.GetClientViewBase() is not { } list)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B98668, SourceFile, noListLine);
            return false;
        }

        view = list as EnbUiView;
        return true;
    }

    /// <summary>00742FB3..00742FC6: the four that look whether a question is answered.</summary>
    protected virtual void ProcessDialogs()
    {
        AnswerResetShip();
        AnswerGuild();
        AnswerPoints();
        AnswerAction();
    }

    // 007429B0
    private void AnswerResetShip()
    {
        if (ResetShip1378 != 1 || FindQuestion(0x2ED, 0x2F0, 0x2F3) is not { } question) return;
        int answer = question.TakeAnswer("YES_NO"u8);
        if (answer < 1) return;
        question.Close();
        ResetShip1378 = 0;
        if (answer != 1) return;
        fixed (byte* line = "/resetship\0"u8) ((IEnbInterfaceClient)this).SendLine(line, 4, null);
    }

    // 0074EDB0. The window of the guild asks for its list again after what may have changed it.
    private void AnswerGuild()
    {
        if (FindQuestion(0x12C4, 0x12C7, 0x12CA) is not { } question) return;
        IEnbInterfaceClient client = this;
        byte* about = stackalloc byte[0x400];
        int length = Math.Min(QuestionAbout119C.Length, 0x3FF);
        QuestionAbout119C.AsSpan(0, length).CopyTo(new Span<byte>(about, length));
        about[length] = 0;

        bool changed = false;
        int answer = Take("GUILD_LEADER_CONFIRM"u8);
        if (answer > 0) client.SendGuildLeaderAnswer(about, answer == 1);
        changed |= answer == 1;
        changed |= Do("GUILD_PROMOTE_CONFIRM"u8, 2);
        changed |= Do("GUILD_NEWLEADER_CONFIRM"u8, 4);
        changed |= Do("GUILD_DEMOTE_CONFIRM"u8, 6);
        changed |= Do("GUILD_REMOVE_CONFIRM"u8, 8);
        Do("GUILD_LEAVE_CONFIRM"u8, 10);
        Do("GUILD_DISBAND_CONFIRM"u8, 0xC);
        answer = Take("GUILD_RECRUIT_CONFIRM"u8);
        if (answer > 0) client.SendGuildRecruitAnswer(answer == 1);
        changed |= answer == 1;
        Do("GUILD_GM_DISBAND_CONFIRM"u8, 0xE);
        Do("GUILD_GM_REMOVE_CONFIRM"u8, 0x11);
        Do("GUILD_GM_PROMOTE_CONFIRM"u8, 0x13);
        Do("GUILD_GM_DEMOTE_CONFIRM"u8, 0x15);
        *about = 0;
        changed |= Do("GUILD_GM_RENAME_CONFIRM"u8, 0xF);     // without a name: 00BDA908
        if (changed) AskGuildForList();

        int Take(ReadOnlySpan<byte> name)
        {
            int of = question.TakeAnswer(name);
            if (of > 0) question.Close();
            return of;
        }

        bool Do(ReadOnlySpan<byte> name, int action)
        {
            if (Take(name) != 1) return false;
            client.SendGuildAction(action, about);
            return true;
        }
    }

    // 00751660
    private void AnswerPoints()
    {
        if (FindQuestion(0x151F, 0x1522, 0x1525) is not { } question) return;
        int answer = question.TakeAnswer("SPEND_BUDDY_POINTS"u8);
        if (answer < 1) return;
        question.Close();
        if (answer != 1) return;
        ((IEnbInterfaceClient)this).SendBonusPoints(BonusPoints14F4);
        BonusPoints14F4 = 0;
    }

    // ProcessConfirmedActionDialog 0074F5C0
    private void AnswerAction()
    {
        if (FindQuestion(0x1372, 0x1375, 0x1378) is not { } question || !question.Name18C.SequenceEqual(ConfirmedAction)) return;
        int answer = question.TakeAnswer(ConfirmedAction);
        if (answer > 0)
        {
            question.Close();
            if (_asked11AC.Count == 0) EnbRetailReport.ReportAssertionFailure(0x00B9A4AC, SourceFile, 0x1389);
            else
            {
                uint id = TakeFirst(ref _asked11AC);
                Forget(ref _over120C, id);
                ((IEnbInterfaceClient)this).SendActionAnswer(id, answer == 1);
            }
        }

        EndActions();
    }

    // 00742FA4 and the like: 0074FA30, 0074FEC0, and the list of the guild.
    private void EndActions()
    {
        CloseEndedQuestions();
        HideEndedButton();
        AskGuildForList();
    }

    private void AskGuildForList()
    {
        if ((ChatPanel as Packets.IEnbServerChat)?.GuildE0 is { Open7C: true } guild && IsInGuild()) guild.AskForList();
    }

    private static uint TakeFirst(ref EnbHeapVector<uint> list)
    {
        uint first = list[0];
        list.Entries[1..].CopyTo(list.Entries);
        list.Last--;
        return first;
    }

    private static bool Forget(ref EnbHeapVector<uint> list, uint id)
    {
        int at = list.Entries.IndexOf(id);
        if (at < 0) return false;
        list.Entries[(at + 1)..].CopyTo(list.Entries[at..]);
        list.Last--;
        return true;
    }

    // 0074FA30: the questions in front whose time is over go, as long as the oldest one is such.
    private void CloseEndedQuestions()
    {
        if (FindQuestion(0x13A4, 0x13A7, 0x13AA) is not { } question) return;
        while (_over120C.Count != 0 && question.Name18C.SequenceEqual(ConfirmedAction))
        {
            if (_asked11AC.Count == 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B9A4C8, SourceFile, 0x13B6);
                _over120C.Clear();
                return;
            }

            if (!Forget(ref _over120C, _asked11AC[0])) return;
            TakeFirst(ref _asked11AC);
            question.Close();
        }
    }

    // 0074FEC0: the same for the oldest one on the chat's button, which goes with the last one.
    private void HideEndedButton()
    {
        if (ChatPanel is not EnbChatPanel chat)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9A534, SourceFile, 0x13CF);
            return;
        }

        if (!chat.IsAsking264) return;
        if (_asked11DC.Count == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9A4E4, SourceFile, 0x13D1);
            _over123C.Clear();
            return;
        }

        if (!Forget(ref _over123C, _asked11DC[0])) return;
        TakeFirst(ref _asked11DC);
        if (_asked11DC.Count == 0) chat.Ask(false, default);
    }

    /// <summary>AutoAcceptPendingActionConfirmation 00750800, the chat's button: yes to the oldest one of its questions, and the button goes.</summary>
    public void AcceptPending00750800()
    {
        if (ChatPanel is not EnbChatPanel { IsAsking264: true } chat) return;
        if (_asked11DC.Count == 0) EnbRetailReport.ReportAssertionFailure(0x00B9A4AC, SourceFile, 0x1440);
        else
        {
            uint id = TakeFirst(ref _asked11DC);
            Forget(ref _over123C, id);
            ((IEnbInterfaceClient)this).SendActionAnswer(id, true);
        }

        chat.Ask(false, default);
    }

    /// <summary>0074E710(text, id, kind), from packet 0xBE: the server asks: 0 before the view, 1 on the chat's button; any other kind is asserted (line 0x12B5).</summary>
    public void OfferAction(byte* text, uint id, int type)
    {
        if (AnswerForPlayer(text, id, type)) return;
        if (!HasList(0x1296, 0x1299, out var view)) return;
        var says = text == null ? ""u8 : EnbGadget.TextOf(text);
        switch (type)
        {
            case InFront:
                if (view?.Object34 is not EnbQuestionWindow question)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B9865C, SourceFile, 0x12A0);
                    return;
                }

                _asked11AC.Append(id);
                question.Ask(ConfirmedAction, false, says, 0x140, false, false);
                return;
            case OnTheButton:
                if (ChatPanel is not EnbChatPanel chat || text == null) return;
                chat.Ask(true, new ReadOnlySpan<byte>(text, says.Length + 1));     // with its 0
                _asked11DC.Append(id);
                return;
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, SourceFile, 0x12B5);
                return;
        }
    }

    /// <summary>0074EB00(kind, id), from packet 0xBF: the time of that question is over. A kind that is none is asserted (line 0x12BC); retail goes on into what lies behind its lists, here it ends.</summary>
    public void EndAction(int type, uint id)
    {
        HearOver(id, type);
        if (type is < 0 or >= KindsOfAction)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B9A490, SourceFile, 0x12BC);
            return;
        }

        if (type == InFront) _over120C.Append(id);
        else _over123C.Append(id);
        EndActions();
    }

    /// <summary>00750F70(name, kind): the ship of who speaks, in a station the person, has the colour of the kind for two seconds.</summary>
    public void MarkSpeaker(byte* name, int kind)
    {
        if (name == null || *name == 0) return;
        var colour = ((IEnbInterfaceClient)this).GetChatColour(kind);
        if (IsInAvatarPresentation) (CockpitView135C as Packets.IEnbServerStation)?.Room60?.MarkSpeaker(name, colour);
        else FindObjectByName(EnbGadget.TextOf(name))?.StartTime174(colour);
    }

    // 0074309D..007430ED: the player has read that the connection is lost: the client ends.
    private void AnswerLostConnection()
    {
        if (!IsConnectionLost || ShownQuestion is not { } question || question.TakeAnswer(default) < 1) return;
        Result = FrameResult.End;
        (MainView1354?.Object34 as EnbQuestionWindow)?.Close();
        IsConnectionLost = false;
    }
}
