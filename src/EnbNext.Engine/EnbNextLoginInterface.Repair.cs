using EnbNext.RetailRender;

namespace EnbNext.Engine;

// "Repair Game", the launcher's "Reset Updates": he is asked, and the rest is said as an update is.
public sealed unsafe partial class EnbNextLoginInterface
{
    public const int ActionRepair = 105;
    internal const string RepairName = "NEXT_REPAIR";
    /// <summary>How wide its button is, right of "Import Accounts".</summary>
    private const float RepairWidth = 66f;
    private static readonly EnbQuestionWindow.Own s_repair = new(RepairName, "Check and repair the game files?", "", ["Yes", "No"]) { IsRetails = true, EscapeIsNone = true };

    private Button _repair;

    public EnbButtonGadget? Repair => _repair.Gadget;
    public EnbInterfaceTextElementRenderObj? RepairText => _repair.Text;

    private bool AsksRepair => View98.Object34 is EnbQuestionWindow { Nexts.Name: RepairName };

    private bool AskToRepair()
    {
        if (!_own.CanRepair || View98.Object34 is not EnbQuestionWindow { Open7C: false } question) return false;
        CloseList();
        return question.Ask(s_repair);
    }

    private void StepRepair()
    {
        if (!AsksRepair) return;
        var question = (EnbQuestionWindow)View98.Object34!;
        int answer = question.TakeAnswer("NEXT_REPAIR\0"u8);
        if (answer == 0) return;
        question.Close();
        if (answer == 1) _own.Repair();
    }
}
