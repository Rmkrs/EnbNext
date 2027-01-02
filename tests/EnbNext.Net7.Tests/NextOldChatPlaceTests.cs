using EnbNext.Presentation;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>A layout of a version that still placed the chat with the other parts: the chat stands where it stood and is as large, also with the damage meter on. The numbers are those of the version before "UI Scale" had a meaning for these parts.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextOldChatPlaceTests
{
    // How wide the screen is (its height is three quarters of that), the options of the layout, the place of the chat in it; and where the chat stands.
    private static readonly (int Wide, string Options, EnbUiPlacement Put, string At)[] s_cases =
    [
        (1024, "", new(.05, -.1, .6), "66 307 181.9 80.8"),
        (1024, "ActionBar/Rows=3+3", new(.05, -.1, 1), "76 186 355.4 232.4"),
        (1024, "ActionBar/Rows=3+3 Utility/Vertical", new(0, .1, .6), "15 235 213.3 139.5"),
        (853, "", new(.02, 0, .5), "28 84 180 102.2"),
        (853, "ActionBar/Rows=3+3 Utility/Vertical", new(.3, -.2, .9), "276 24 247.1 184"),
        (1600, "ActionBar/Rows=3+3 Utility/Vertical", new(.1, -.3, 1.2), "203 133 670.5 435.8"),
    ];

    [InstalledRetailFact(windowsOnly: true)]
    public void AnOldLayoutKeepsItsChat() => EnbHostLoopTests.Alone(server =>
    {
        string root = Path.Combine(Path.GetTempPath(), "enb-old-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var client = new Whole(root, server, choices: new(ModernUi: true));
            EnbOwnThingsTests.Enters(client).SetMode(0);
            var (own, things) = (client.Own, client.Own.Things!);
            own.Options.Keep(own.Options.Kept with { Multibox = own.Options.Kept.Multibox with { Enabled = true, EnableDamageMeter = true, ShowDamageMeter = true } });
            void Turns()
            {
                for (int i = 0; i < 6; i++) Assert.True(client.Host.Turn());
            }

            List<string> found = [];
            var layout = things.Desk.Layout!;
            foreach (var (wide, options, put, _) in s_cases)
            {
                client.Surface.Size = wide;
                Assert.True(things.Editor.Begin());
                layout.Create("Old " + found.Count, false);
                foreach (string option in options.Split(' ', StringSplitOptions.RemoveEmptyEntries)) layout.SetOption(option, true);
                layout.Set(EnbUiGroup.ModernChat, put);
                Assert.True(layout.Save(), layout.Error);
                things.Editor.Close();
                Turns();
                var at = things.Modern!.Chat.Windows[0].Bounds;
                found.Add(FormattableString.Invariant($"{at.X:0.#} {at.Y:0.#} {at.Width:0.#} {at.Height:0.#}"));
            }

            Assert.True(s_cases.Select(static c => c.At).SequenceEqual(found), string.Join(" | ", found));
            client.Host.End();
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    });
}
