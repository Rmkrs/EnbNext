using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

[Xunit.Trait("Category", "Heavy")] // reads every sound that sounds.ini names
public sealed unsafe class EnbInstalledSoundCorpusTests
{

    /// <summary>Every sound and piece of music that the installed sounds.ini and music.ini name, and that is there, is of a kind the mixer plays, but for twelve: a WAVE file whose head it reads, of a format it decodes, or an MP3 that gives samples.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMixerTakesEverySound()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var installed = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!);
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string list in new[] { "sounds.ini", "music.ini" })
        {
            Assert.True(installed.TryRead(list, out var ini, out _, out _), list);
            foreach (string line in System.Text.Encoding.Latin1.GetString(ini).Split('\n').Select(static line => line.Split(';')[0].Trim()))
                foreach (string part in line.Split('=', ',')) if (part.Trim() is var name && (name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) && !name.StartsWith('[')) names.Add(name);
        }

        var (waves, songs) = (0, 0);
        List<string> refused = [];
        var samples = new float[4096];
        foreach (string name in names)
        {
            if (!installed.TryRead(name, out var bytes, out _, out _)) continue;
            fixed (byte* p = bytes)
            {
                if (name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                {
                    EnbMilesSoundInfo info;
                    waves++;
                    if (EnbMilesMixer.WavInfo(p, &info, bytes.Length) == 0 || EnbMilesMixer.FrameCount(info.Format, info.Channels, info.Bits, info.BlockSize, info.DataLength) == 0) refused.Add($"{name} format {(bytes.Length < 22 ? -1 : BitConverter.ToUInt16(bytes, 20))}");
                    continue;
                }

                songs++;
                var file = EnbMilesFile.Of(p, bytes.Length);
                EnbMp3Layer3* song = EnbMp3Layer3.Open(&file);
                if (song == null || song->ReadSamples(samples) == 0) refused.Add(name);
                if (song != null) EnbMp3Layer3.Close(song);
            }
        }

        // Twelve are WAVE files of floating-point numbers (format 3), and silent as in retail: Miles takes the formats 1 and 0x11, and for any other a codec with that number,
        // for a stream (Mss32.dll 21121636..2112166F) and for a sample (211153D0). The only codec there is, mp3dec.asi, has 0x55 (26F016A0). No other sound may join them.
        string[] silent = [.. Enumerable.Range(1, 5).Select(static i => $"ishstatgm{i}.wav format 3"), .. Enumerable.Range(1, 7).Select(static i => $"seekbrmiss{i}.wav format 3")];
        Assert.Equal(string.Join(" | ", silent), string.Join(" | ", refused));
        Assert.True(waves > 1000 && songs > 10, $"{waves} waves, {songs} songs");
    }
}
