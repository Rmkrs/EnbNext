using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The sounds by name.
public static unsafe partial class EnbSoundLibrary
{
    /// <summary>0043ED30, LoadAudioResource(name, mode): a 2D sound by its name, for mode see <see cref="EnbSoundDefinition.Create(EnbSoundDefinition*, int)"/>;
    /// speech goes the way of <see cref="PlayDialog"/>. A name that sounds.ini does not have makes no sound, but in the scripted movie view.</summary>
    public static EnbAudibleSound* Load(ReadOnlySpan<byte> name, int mode)
    {
        EnbSoundDefinition* d = Find(name);
        if (d != null) return d->SoundType == 2 ? PlayDialog(d, mode, name) : EnbSoundDefinition.Create(d, mode);
        if (!PlaysFiles) return null;
        EnbSoundDefinition file;
        EnbSoundDefinition.Construct(&file, name);
        EnbAudibleSound* sound = EnbSoundDefinition.Create(&file, mode);
        EnbSoundDefinition.Destruct(&file);
        return sound;
    }

    /// <summary>0043EFE0(name, transform, mode, scale): the same with a place.</summary>
    public static EnbSound3D* Create(ReadOnlySpan<byte> name, EnbMatrix3D* transform, int mode, float scale)
    {
        EnbSoundDefinition* d = Find(name);
        if (d != null) return EnbSoundDefinition.Create(d, transform, mode, scale);
        if (!PlaysFiles) return null;
        EnbSoundDefinition file;
        EnbSoundDefinition.Construct(&file, name);
        EnbSound3D* sound = EnbSoundDefinition.Create(&file, transform, mode, scale);
        EnbSoundDefinition.Destruct(&file);
        return sound;
    }

    // The group of a sound without a definition is in retail the address of the one on the stack, so sounds made at the same place share it. Here too.
}
