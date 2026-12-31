using System.Text.RegularExpressions;

namespace EnbNext.Net7.Tests;

/// <summary>An ini document lies on retail's heap, and nothing but its Dispose frees it. So everyone that makes one lets it go.</summary>
public sealed class EnbIniOwnersTests
{
    // Who keeps one, and who lets it go.
    private static readonly Dictionary<string, string> s_keepers = new()
    {
        ["EnbCameraDock.cs"] = "dock.ini, 00BE8670: read once and kept, as in retail; ForgetFile of the tests",
        ["EnbClassInterface.cs"] = "+0x144 of the window, with which it goes",
        ["EnbDynamicWindow.cs"] = "dynawin.ini, 00BE59F8: read once and kept, as in retail",
        ["EnbGadget.cs"] = "tooltip.ini, 00BE5F10: read once and kept, as in retail",
        ["EnbMusicManager.cs"] = "+0x1F4 of the manager, with which it goes",
        ["EnbChatGadget.cs"] = "+0x78 of the gadget, with which it goes",
        ["EnbEffectFactory.cs"] = "the definitions of the effects, read once and kept, as in retail",
        ["EnbItemDefinition.cs"] = "basset.ini, read once and kept, as in retail",
        ["EnbShipUtils.Blood.cs"] = "the colours of blood, read once and kept, as in retail",
        ["EnbStarbaseLights.cs"] = "the lights of the rooms of all stations (00764480), from the start of the client to its end (EnbClientStart)",
        ["EnbStarbaseAmbient.cs"] = "of the station's sounds, with which it goes",
        ["EnbWWAudio.Setup.cs"] = "the volumes, which go with the sound engine",
    };

    [Fact]
    public void WhoMakesADocumentLetsItGo()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "EnbNext.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        List<string> open = [];
        HashSet<string> kept = [];
        int makers = 0;
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root.FullName, "src"), "*.cs", SearchOption.AllDirectories))
        {
            string name = Path.GetFileName(file);
            if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)) continue;
            foreach (string line in File.ReadLines(file))
            {
                if (line.TrimStart().StartsWith("//", StringComparison.Ordinal) || !Regex.IsMatch(line, @"new EnbIniClass\(|EnbIniClass \w+ = new\(")) continue;
                makers++;
                if (Regex.IsMatch(line, @"^\s*using (var|EnbIniClass) ")) continue;
                if (s_keepers.ContainsKey(name)) kept.Add(name);
                else open.Add(name + ": " + line.Trim());
            }
        }
        Assert.Empty(open);
        Assert.Equal(s_keepers.Keys.Order(StringComparer.Ordinal), kept.Order(StringComparer.Ordinal)); // the list says nothing that is no longer so
        Assert.True(makers > 30, makers.ToString());
    }
}
