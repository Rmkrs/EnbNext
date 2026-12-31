using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

public sealed partial class EnbStationConversationTests
{

    [Theory]
    [InlineData("/salute Welcome!", "Welcome!")]
    [InlineData("Thanks /give and goodbye.", "Thanks and goodbye.")]
    [InlineData("Ready?.", "Ready?")]
    [InlineData("Hello /salute", "Hello ")]
    public void DialogueDisplayConsumesRetailCommands(string raw,string expected)
    {
        Assert.Equal(expected,EnbStationDialogueText.Display(raw));
    }
}
