using System.Reflection;
using System.Text;

namespace EnbNext.Net7.Tests;

/// <summary>The voices of the three classes retail has none for, from the program itself (EnbHostProgram.Make) to the sound: the player chooses the class on the login's screen, and its own speech plays. Nothing is audible: no output is opened, and the mixer is asked for its samples here.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextOwnVoicesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-own-voices-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static string Playing
    {
        get
        {
            var sound = (EnbAudibleSound*)Pointer.Unbox(typeof(EnbSoundLibrary).GetField("s_dialog", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!);
            return sound == null ? "" : Encoding.ASCII.GetString(EnbGadget.TextOf(sound->Vt->GetFileName(sound)));
        }
    }

    private static int Loudest(EnbMilesSoftwareDevice mixer, int milliseconds)
    {
        var mix = new short[milliseconds * 441 / 10 * 2];
        bool silent = mixer.Silent;
        mixer.Silent = false;
        fixed (short* to = mix) mixer.Mix(to, mix.Length / 2);
        mixer.Silent = silent;
        return mix.Max(s => Math.Abs((int)s));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheProgramSpeaksForTheThreeClassesRetailHasNoVoiceFor() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new EnbHostLoopTests.Client(_root, server);
        var login = client.Login();
        fixed (byte* name = "madeup\0"u8, password = "notreal1\0"u8)
        {
            login.SetUserName(name);
            login.SetPassword(password);
        }

        login.SetMode(EnbLoginTask.ModeLogsIn);
        client.Until(() => login.Mode24 == EnbLoginTask.ModeCharacters, "the characters");
        login.SetMode(EnbLoginTask.ModeClass);
        client.Until(() => login.View10?.Screen1B4 is EnbClassInterface { LeftEC: 0f }, "the screen of the class");
        var screen = (EnbClassInterface)login.View10!.Screen1B4!;
        var mixer = (EnbMilesSoftwareDevice)EnbMiles.Device;
        Assert.Null(mixer.Output);
        // The place of its button, and the file.
        foreach (var (place, voice) in new[] { (1, "terran-scout"), (4, "progen-privateer"), (7, "jenquai-seeker") })
        {
            Assert.True(screen.OnAction(EnbClassInterface.ActionClass + place));
            client.Until(() => screen.LeftEC == 0f && EnbSoundLibrary.IsDialogPlaying, voice);
            Assert.Contains(voice + "-1.mp3", Playing, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(2, login.View10.WaitingSpeeches); // its second and third
            Assert.True(Loudest(mixer, 1000) > 1000, voice + " is not heard");
            Assert.Contains(voice + "-1.mp3", Playing, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Empty(client.Told);
    });
}
