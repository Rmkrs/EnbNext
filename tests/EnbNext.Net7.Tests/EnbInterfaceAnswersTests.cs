using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>What the windows and the views ask for is there. An interface of the port may say something for a class that has nothing to say; when the client itself leaves such an answer standing, that is a debt, or it has a reason here.</summary>
public sealed class EnbInterfaceAnswersTests
{
    // The answers of interfaces of the port that the class leaves standing.
    private static List<string> LeftStanding(Type type)
    {
        List<string> left = [];
        foreach (var asked in type.GetInterfaces())
        {
            if (asked.Assembly != typeof(EnbSClient).Assembly || asked.IsGenericType) continue;
            var map = type.GetInterfaceMap(asked);
            for (int i = 0; i < map.TargetMethods.Length; i++)
                if (map.TargetMethods[i]?.DeclaringType is { IsInterface: true }) left.Add(asked.Name + "." + map.InterfaceMethods[i].Name);
        }
        left.Sort(StringComparer.Ordinal);
        return left;
    }

    [Fact]
    public void TheClientHasAnAnswerOfItsOwnForEachQuestion() => Assert.Equal(
        [
            "IEnbInterfaceClient.FindSkill",                // is the answer: 00818520 asks no client
            "IEnbInterfaceClient.get_ShowsGadgetNames10",   // the byte +0x10, which nothing in client.exe sets
        ], LeftStanding(typeof(EnbSClient)));

    [Fact]
    public void TheMainViewAndTheBrowserToo()
    {
        Assert.Empty(LeftStanding(typeof(EnbMainView)));
        Assert.Empty(LeftStanding(typeof(EnbBrowserLinks)));
        Assert.Empty(LeftStanding(typeof(EnbControlKeysManager)));
    }

    // The last windows of the main view (0050C690) are none of those that take everything and do nothing.
    [Fact]
    public void NoWindowOfThePortIsAPlaceholder()
    {
        var debris = LeftStanding(typeof(EnbDebrisWindow));
        Assert.DoesNotContain("IEnbMainViewInterface.SelectView", debris);
        Assert.DoesNotContain("IEnbMainViewInterface.Apply0053E030", debris);
        Assert.DoesNotContain("IEnbMainViewInterface.Move0053E470", debris);
    }
}
