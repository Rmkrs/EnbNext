using EnbNext.Assets;

public sealed class EnbSharedChatStorageTests
{

    [Fact]
    public void TypedChatOptionsRemainReadableByRetailAndKeepUnrelatedSettings()
    {
        string input = "[INT-007]\nOptionName=DefaultChatWindow\nOptionValue=3\n[BOOL-000]\nOptionName=Channel_Local\nOptionValue=yes\n[INT-008]\nOptionName=Unrelated\nOptionValue=42\n";
        string output = EnbRetailCinematicOptionsWriter.UpdateValues(input,
            [("INT", "DefaultChatWindow", "2"), ("INT", "ChatWinSplit_VertSplit", "180"), ("BOOL", "Channel_Local", "no"), ("STRING", "Channel_Label", "New Players")]);
        var values = EnbRetailIniDocument.Parse(output).EnumerateSections().Select(s => s.Value)
            .Where(s => s.ContainsKey("OptionName")).ToDictionary(s => s["OptionName"], s => s["OptionValue"]);
        Assert.Equal("2", values["DefaultChatWindow"]);
        Assert.Equal("180", values["ChatWinSplit_VertSplit"]);
        Assert.Equal("no", values["Channel_Local"]);
        Assert.Equal("New Players", values["Channel_Label"]);
        Assert.Equal("42", values["Unrelated"]);
    }
}
