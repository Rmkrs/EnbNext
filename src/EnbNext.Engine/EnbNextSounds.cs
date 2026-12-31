using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What EnbNext adds to retail's sounds: the nine speeches of the classes retail does not have a voice for. They stand in the library beside the entries of
/// sounds.ini, with what those give the speeches of the six retail classes (once, volume 0.8, priority 1, speech), and are played like them.</summary>
public static class EnbNextSounds
{
    // The names the character creation asks for; behind the prefix the file in Assets/Audio/CharacterCreation.
    private const string Prefix = "enbnext:audio/character-creation/";
    private static readonly string[] s_files =
    [
        "terran-scout-1.mp3", "terran-scout-2.mp3", "terran-scout-3.mp3", "progen-privateer-1.mp3", "progen-privateer-2.mp3", "progen-privateer-3.mp3",
        "jenquai-seeker-1.mp3", "jenquai-seeker-2.mp3", "jenquai-seeker-3.mp3",
    ];

    /// <summary>The name of a class's speech, 1 to 3.</summary>
    public static string Name(string who, int part) => $"{Prefix}{who}-{part}.mp3";

    /// <summary>After <see cref="EnbSoundLibrary.Startup"/>.</summary>
    public static void Add(string applicationDirectory)
    {
        EnbWWAudioClass.OwnFiles = new Files(applicationDirectory);
        AddDefinitions();
    }

    /// <summary>Whether they are in the library.</summary>
    internal static unsafe bool AreThere => EnbSoundLibrary.Find(Encoding.ASCII.GetBytes(Prefix + s_files[0])) != null;

    /// <summary>Also when the libraries are read again (<see cref="EnbSoundLibrary.ReloadLibraries"/>).</summary>
    internal static unsafe void AddDefinitions()
    {
        byte* name = stackalloc byte[0x40];
        foreach (string f in s_files)
        {
            byte[] file = Encoding.ASCII.GetBytes(Prefix + f);
            EnbSoundDefinition* d = EnbSoundDefinition.Construct(EnbRetailHeap.AllocateMemory<EnbSoundDefinition>(), file);
            d->Name.Assign(name, EnbSoundLibrary.CopyInCapitals(file, name));   // as the names of sounds.ini
            d->Volume = 0.8f;
            d->Priority = 1f;
            d->SoundType = 2;
            EnbSoundLibrary.Add(d);
        }
    }

    // The factory of the sound engine's own (+0x44): these files, and the game's for every other name.
    private sealed class Files(string applicationDirectory) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name)
        {
            if (name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            {
                foreach (string f in s_files)
                {
                    if (name.AsSpan(Prefix.Length).Equals(f, StringComparison.OrdinalIgnoreCase))
                        return new EnbRawFileClass(Path.Combine(applicationDirectory, "Assets", "Audio", "CharacterCreation", f));
                }
            }
            return EnbGameFiles.Factory.GetFile(name);
        }

        public void ReturnFile(IEnbFileClass file)
        {
            if (file is not EnbRawFileClass) EnbGameFiles.Factory.ReturnFile(file);
        }
    }
}
