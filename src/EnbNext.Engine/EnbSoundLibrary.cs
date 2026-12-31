using System.Runtime.CompilerServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One file a sound can choose (0x14).</summary>
public struct EnbSoundFileChoice
{
    /// <summary>+0x00: empty for silence ("NULL" in sounds.ini).</summary>
    public EnbHeapString Name;
    /// <summary>+0x10.</summary>
    public int Weight;
}

/// <summary>The std::vector of them (0x10).</summary>
public unsafe struct EnbSoundFileChoices
{
    /// <summary>+0x00: the allocator object, which has no fields.</summary>
    public byte Allocator;
    /// <summary>+0x04, +0x08, +0x0C.</summary>
    public EnbSoundFileChoice* First, Last, End;

    public readonly int Count => (int)(Last - First);

    /// <summary>0043D6D4 .. 0043D79D: room for so many.</summary>
    public void Reserve(int count)
    {
        if (End - First < count) Move(count);
    }

    /// <summary>004408F0 at the end, with one: the room doubles.</summary>
    public void Add(ReadOnlySpan<byte> name, int weight)
    {
        if (Last == End) Move(Count + Math.Max(Count, 1));
        Last->Name = default;
        fixed (byte* text = name) Last->Name.Assign(text, (uint)name.Length);
        Last->Weight = weight;
        Last++;
    }

    // The strings are moved as they are; retail copies each, which shares the characters, and lets the old one go.
    private void Move(int room)
    {
        var block = (EnbSoundFileChoice*)EnbRetailHeap.AllocateMemory((uint)(room * sizeof(EnbSoundFileChoice)));
        int count = Count;
        for (int i = 0; i < count; i++) block[i] = First[i];
        EnbRetailHeap.FreeMemory(First);
        First = block;
        Last = block + count;
        End = block + room;
    }

    public void Destruct()
    {
        for (EnbSoundFileChoice* f = First; f != Last; f++) f->Name.Destruct();
        EnbRetailHeap.FreeMemory(First);
        First = Last = End = null;
    }
}

/// <summary>What sounds.ini says of a sound (0x68 bytes, on the retail heap; soundlibrary.cpp). A sound made from it has its address as its group (+0x80), and the
/// instances of a group are limited.</summary>
public unsafe struct EnbSoundDefinition
{
    /// <summary>+0x00.</summary>
    public EnbHeapString Name;
    /// <summary>+0x10.</summary>
    public EnbSoundFileChoices Files;
    /// <summary>+0x20: 0 takes the first file.</summary>
    public int TotalWeight;
    /// <summary>+0x24: 0 for ever.</summary>
    public int LoopCount;
    /// <summary>+0x28.</summary>
    public float DropOffRadius;
    /// <summary>+0x2C.</summary>
    public float MaxVolumeRadius;
    /// <summary>+0x30.</summary>
    public float Priority;
    /// <summary>+0x34.</summary>
    public float Volume;
    /// <summary>+0x38, +0x3C: at most so much below and above the volume.</summary>
    public float MinVolumeShift, MaxVolumeShift;
    /// <summary>+0x40, +0x44: the same for the pitch.</summary>
    public float MinPitchShift, MaxPitchShift;
    /// <summary>+0x48, +0x4C: the pitch's limits as parts of it. Both 1: no Doppler effect.</summary>
    public float MinDopplerShift, MaxDopplerShift;
    /// <summary>+0x50.</summary>
    public float DopplerTweak;
    /// <summary>+0x54: 1 an effect, 2 speech.</summary>
    public int SoundType;
    /// <summary>+0x58.</summary>
    public int MaxInstances;
    /// <summary>+0x5C.</summary>
    public float Pitch;
    /// <summary>+0x60: milliseconds between two of it.</summary>
    public uint Delay;
    /// <summary>+0x64: not before this time.</summary>
    public uint NextTime;

    /// <summary>00B6F3FC .. 00B6F410, which SOUND_DEFAULTS changes.</summary>
    public static float DefaultDropOffRadius = 1200f, DefaultMaxVolumeRadius = 400f, DefaultPriority = 0.9f, DefaultVolume = 0.8f, DefaultDialogVolume = 0.8f;
    public static int DefaultMaxInstances = 4;

    private static void ConstructDefaults(EnbSoundDefinition* self)
    {
        *self = default;
        self->LoopCount = 1;
        self->DropOffRadius = DefaultDropOffRadius;
        self->MaxVolumeRadius = DefaultMaxVolumeRadius;
        self->Priority = DefaultPriority;
        self->Volume = DefaultVolume;
        self->MinDopplerShift = 1f;
        self->MaxDopplerShift = 1f;
        self->DopplerTweak = 0.1f;
        self->SoundType = 1;
        self->MaxInstances = DefaultMaxInstances;
        self->Pitch = 1f;
    }

    /// <summary>0043DF90(file name): that one file, with the defaults.</summary>
    public static EnbSoundDefinition* Construct(EnbSoundDefinition* self, ReadOnlySpan<byte> fileName)
    {
        ConstructDefaults(self);
        fixed (byte* text = fileName) self->Name.Assign(text, (uint)fileName.Length);
        self->Files.Add(fileName, 0);
        return self;
    }

    /// <summary>0043D3E0(ini, section).</summary>
    public static EnbSoundDefinition* Construct(EnbSoundDefinition* self, EnbIniClass ini, ReadOnlySpan<byte> section)
    {
        ConstructDefaults(self);
        byte* name = stackalloc byte[0x40];
        self->Name.Assign(name, EnbSoundLibrary.CopyInCapitals(section, name));
        Span<byte> file = stackalloc byte[0x50];
        ini.GetString(section, "SoundFilename"u8, ""u8, file);
        if (file[0] != 0) self->Files.Add(file[..EnbIniClass.StrLen(file)], 0);
        else
        {
            byte[] list = [.. section, .. "\\Files"u8];
            var node = ini.FindSection(list)?.FirstEntry;
            int count = 0;
            for (var n = node; n is { } one; n = one.Next) count++;
            if (count == 0) EnbRetailReport.ReportAssertionFailure(0x00B6F57C, 0x00B6F598, 0xD4);
            self->Files.Reserve(count);
            for (; node is { } entry; node = entry.Next)
            {
                var choice = entry.Key;
                int weight = ini.GetInt(list, choice, 0);
                if (weight <= 0) continue;
                self->Files.Add(choice.SequenceEqual("NULL"u8) ? default : choice, weight);
                self->TotalWeight += weight;
            }
            if (self->Files.Count == 0) self->Files.Add(default, 0);
        }
        self->LoopCount = ini.GetInt(section, "SoundLoopCount"u8, self->LoopCount);
        self->DropOffRadius = ini.GetFloat(section, "SoundDropOffRadius"u8, self->DropOffRadius);
        self->MaxVolumeRadius = ini.GetFloat(section, "SoundMaxVolRadius"u8, self->MaxVolumeRadius);
        self->Priority = ini.GetFloat(section, "SoundPriority"u8, self->Priority);
        self->Volume = ini.GetFloat(section, "SoundVolume"u8, self->Volume);
        self->MinVolumeShift = ini.GetFloat(section, "SoundMinVolumeShift"u8, self->MinVolumeShift);
        self->MaxVolumeShift = ini.GetFloat(section, "SoundMaxVolumeShift"u8, self->MaxVolumeShift);
        self->MinPitchShift = ini.GetFloat(section, "SoundMinPitchShift"u8, self->MinPitchShift);
        self->MaxPitchShift = ini.GetFloat(section, "SoundMaxPitchShift"u8, self->MaxPitchShift);
        self->MinDopplerShift = ini.GetFloat(section, "SoundMinDopplerShift"u8, self->MinDopplerShift);
        self->MaxDopplerShift = ini.GetFloat(section, "SoundMaxDopplerShift"u8, self->MaxDopplerShift);
        self->DopplerTweak = ini.GetFloat(section, "SoundDopplerTweak"u8, self->DopplerTweak);
        self->SoundType = ini.GetInt(section, "SoundType"u8, 1);
        self->MaxInstances = ini.GetInt(section, "SoundMaxInstances"u8, self->MaxInstances);
        self->Pitch = ini.GetFloat(section, "SoundPitch"u8, self->Pitch);
        self->Delay = (uint)EnbX87.Ftol(ini.GetFloat(section, "SoundSecsBetweenCalls"u8, self->Delay) * 1000f);   // one float: 0.7 is 700
        return self;
    }

    /// <summary>0043E160.</summary>
    public static void Destruct(EnbSoundDefinition* self)
    {
        self->Files.Destruct();
        self->Name.Destruct();
    }

    /// <summary>0043E230: a file by the weights, null for silence.</summary>
    public static byte* ChooseFile(EnbSoundDefinition* self)
    {
        EnbSoundFileChoice* f = self->Files.First;
        if (self->TotalWeight != 0)
        {
            int left = EnbGameRandom.Bdadc8.Pick(1, self->TotalWeight);
            for (left -= f->Weight; left > 0; left -= f->Weight)
            {
                if (++f != self->Files.Last) continue;
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, 0x00B6F598, 0x124);
                return null;
            }
        }
        byte* name = f->Name.CStr();
        return *name == 0 ? null : name;
    }

    // The client's x87 rounds each step to 24 bits, so these are float operations in the raw's order.
    // 008C1FC0: 0 .. 1 in 4096 steps, from the C library's rand.
    internal static float Random() => (EnbCrtRand.Shared.Next() & 0xFFF) * BitConverter.UInt32BitsToSingle(0x39800801);   // 00B0C620

    // 0043E3B3 .. 0043E3DB: the value and a random shift between the two.
    private static float Shifted(float value, float below, float above)
    {
        below = -below;
        return (above - below) * Random() + value + below;
    }

    /// <summary>0043E36E .. 0043E385: whether it may be made again yet. The time is asked only for one that has a delay.</summary>
    private static bool IsDue(EnbSoundDefinition* self)
    {
        if (self->Delay == 0) return true;
        uint now = EnbTimerOrigin.GetMilliseconds();
        if (now - self->NextTime >= 0x80000000) return false;
        self->NextTime = now + self->Delay;
        return true;
    }

    /// <summary>0043E360(mode): a 2D sound of it, counted for the caller. Mode 1 plays it; 2 plays it and keeps nothing, so the answer is null; any other only makes it.</summary>
    public static EnbAudibleSound* Create(EnbSoundDefinition* self, int mode)
    {
        if (!IsDue(self)) return null;
        byte* file = ChooseFile(self);
        if (file == null) return null;
        EnbAudibleSound* sound = EnbWWAudioClass.CreateSoundEffect(EnbWWAudio.Engine, file);
        if (sound == null) return null;
        sound->Vt->SetVolume(sound, Shifted(self->Volume, self->MinVolumeShift, self->MaxVolumeShift));
        sound->Vt->SetPitchFactor(sound, Shifted(self->Pitch, self->MinPitchShift, self->MaxPitchShift));
        sound->Vt->SetPriority(sound, self->Priority);
        sound->Vt->SetLoopCount(sound, self->LoopCount);
        sound->Vt->SetSoundType(sound, self->SoundType);
        sound->GroupLimit = self->MaxInstances;
        sound->Base.Vt->SetDropOffRadius(&sound->Base, self->DropOffRadius);
        sound->Group = (nint)self;
        if (mode is not (1 or 2)) return sound;
        sound->Vt->Play(sound, true);
        sound->Vt->UpdateVolume(sound);
        if (mode == 1) return sound;
        EnbHeapRefCountClass.ReleaseRef(&sound->Base.Counted);
        return null;
    }

    /// <summary>0043E530(transform, mode, scale): the same with a place; the scale is that of its two radii.</summary>
    public static EnbSound3D* Create(EnbSoundDefinition* self, EnbMatrix3D* transform, int mode, float scale)
    {
        if (!IsDue(self)) return null;
        byte* file = ChooseFile(self);
        if (file == null) return null;
        EnbSound3D* sound = EnbWWAudioClass.Create3DSound(EnbWWAudio.Engine, file, 2);
        if (sound == null) return null;
        EnbAudibleSound* audible = &sound->Base;
        EnbSoundSceneObj* placed = &audible->Base;
        audible->Vt->SetVolume(audible, Shifted(self->Volume, self->MinVolumeShift, self->MaxVolumeShift));
        float pitch = Shifted(self->Pitch, self->MinPitchShift, self->MaxPitchShift);
        audible->Vt->SetPitchFactor(audible, pitch);
        placed->Vt->SetTransform(placed, transform);
        audible->Vt->SetPriority(audible, self->Priority);
        audible->Vt->SetLoopCount(audible, self->LoopCount);
        placed->Vt->SetDropOffRadius(placed, scale * self->DropOffRadius);
        sound->Vt->SetMaxVolumeRadius(sound, scale * self->MaxVolumeRadius);
        sound->MinPitchFactor = pitch * self->MinDopplerShift;
        sound->MaxPitchFactor = pitch * self->MaxDopplerShift;   // [ESP + 0xC] is the pitch too: 0043E64F has pushed one more
        sound->DopplerFactor = self->DopplerTweak;
        sound->Vt->SetAutoVelocity(sound, true);
        if (self->MinDopplerShift == 1f && self->MaxDopplerShift == 1f) sound->Vt->SetAutoVelocity(sound, false);
        audible->Vt->SetSoundType(audible, self->SoundType);
        audible->GroupLimit = self->MaxInstances;
        audible->Group = (nint)self;
        if (mode is not (1 or 2)) return sound;
        placed->Vt->AddToScene(placed, true);
        audible->Vt->UpdateVolume(audible);
        if (mode == 1) return sound;
        EnbHeapRefCountClass.ReleaseRef(&placed->Counted);
        return null;
    }
}

/// <summary>The hash map of the definitions by name (0x18 bytes at 00BDAC48): chains of nodes of 0x18 bytes on the retail heap, the newest first.</summary>
public unsafe struct EnbSoundDefinitionMap
{
    /// <summary>A node: +0x00 the next, +0x04 the name, +0x14 the definition.</summary>
    public struct Node
    {
        public Node* Next;
        public EnbHeapString Name;
        public EnbSoundDefinition* Definition;
    }

    /// <summary>+0x08 .. +0x10, a vector.</summary>
    public Node** Buckets;
    public int BucketCount;
    /// <summary>+0x14.</summary>
    public int Count;

    // 00AE7444
    private static ReadOnlySpan<uint> Primes =>
    [
        53, 97, 193, 389, 769, 1543, 3079, 6151, 12289, 24593, 49157, 98317, 196613, 393241, 786433, 1572869, 3145739, 6291469, 12582917, 25165843, 50331653,
        100663319, 201326611, 402653189, 805306457, 1610612741, 3221225473, 4294967291,
    ];

    private static int PrimeFor(uint count)
    {
        foreach (uint p in Primes)
        {
            if (p >= count) return (int)p;
        }
        return (int)Primes[^1];
    }

    private static Node** NewBuckets(int count)
    {
        var b = (Node**)EnbRetailHeap.AllocateMemory((uint)(count * sizeof(Node*)));
        new Span<nint>(b, count).Clear();
        return b;
    }

    /// <summary>004402E0: 193 buckets, the first prime from 100 on.</summary>
    public void Construct()
    {
        BucketCount = PrimeFor(100);
        Buckets = NewBuckets(BucketCount);
        Count = 0;
    }

    private static int BucketOf(EnbHeapString* name, int count) => (int)((uint)name->HashTimesFive() % (uint)count);   // 00440CD0

    /// <summary>004405D0.</summary>
    public readonly EnbSoundDefinition* Find(EnbHeapString* name)
    {
        Node* n = Buckets[BucketOf(name, BucketCount)];
        while (n != null && n->Name.Compare(in *name) != 0) n = n->Next;
        return n == null ? null : n->Definition;
    }

    /// <summary>004410F0: the place of the name's definition, new when it is not there.</summary>
    public EnbSoundDefinition** Place(EnbHeapString* name)
    {
        Grow(Count + 1);
        Node** bucket = Buckets + BucketOf(name, BucketCount);
        for (Node* n = *bucket; n != null; n = n->Next) if (n->Name.Compare(in *name) == 0) return &n->Definition;
        var node = (Node*)EnbRetailHeap.AllocateMemory((uint)sizeof(Node));
        node->Name.ConstructCopy(in *name);
        node->Definition = null;
        node->Next = *bucket;
        *bucket = node;
        Count++;
        return &node->Definition;
    }

    // 004414F0
    private void Grow(int count)
    {
        if (count <= BucketCount) return;
        int room = PrimeFor((uint)count);
        if (room <= BucketCount) return;
        Node** buckets = NewBuckets(room);
        for (int i = 0; i < BucketCount; i++)
        {
            while (Buckets[i] != null)
            {
                Node* n = Buckets[i];
                Buckets[i] = n->Next;
                int b = BucketOf(&n->Name, room);
                n->Next = buckets[b];
                buckets[b] = n;
            }
        }
        EnbRetailHeap.FreeMemory(Buckets);
        Buckets = buckets;
        BucketCount = room;
    }

    /// <summary>0043EA10 .. 0043EAF5: the definitions and the nodes let go; the buckets stay.</summary>
    public void Clear()
    {
        for (int i = 0; i < BucketCount; i++)
        {
            for (Node* n = Buckets[i]; n != null;)
            {
                if (n->Definition != null)
                {
                    EnbSoundDefinition.Destruct(n->Definition);
                    EnbRetailHeap.FreeMemory(n->Definition);
                }
                Node* next = n->Next;
                n->Name.Destruct();
                EnbRetailHeap.FreeMemory(n);
                n = next;
            }
            Buckets[i] = null;
        }
        Count = 0;
    }
}

/// <summary>The game's sounds by name (soundlibrary.cpp): the engine made and ended, sounds.ini and footsteps.ini, the look-up.</summary>
public static unsafe partial class EnbSoundLibrary
{
    private static readonly EnbSoundDefinitionMap* s_definitions = MakeMap();   // 00BDAC48

    // 0043E780
    private static EnbSoundDefinitionMap* MakeMap()
    {
        var m = (EnbSoundDefinitionMap*)RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(EnbSoundLibrary), sizeof(EnbSoundDefinitionMap));
        m->Construct();
        return m;
    }

    /// <summary>How many definitions there are.</summary>
    public static int Count => s_definitions->Count;

    /// <summary>00BDAC78: a name that sounds.ini does not have is played as a file. Only the scripted movie view sets it (008000C0, 008008B0).</summary>
    public static bool PlaysFiles;

    // strncpy(.., 0x3F) and 00A41C70 (_strupr, the C locale), which stand before each look-up. The length.
    internal static uint CopyInCapitals(ReadOnlySpan<byte> name, byte* to)
    {
        uint n = 0;
        while (n < 0x3F && n < name.Length && name[(int)n] != 0)
        {
            byte c = name[(int)n];
            to[n++] = c is >= (byte)'a' and <= (byte)'z' ? (byte)(c - 0x20) : c;
        }
        to[n] = 0;
        return n;
    }

    /// <summary>0043ED5C .. 0043EE4F: the definition of a name, null without one.</summary>
    public static EnbSoundDefinition* Find(ReadOnlySpan<byte> name)
    {
        byte* text = stackalloc byte[0x40];
        uint length = CopyInCapitals(name, text);
        EnbHeapString key = default;
        key.Assign(text, length);
        EnbSoundDefinition* found = s_definitions->Find(&key);
        key.Destruct();
        return found;
    }

    /// <summary>0043E8D0: the engine, then the libraries.</summary>
    public static void Startup()
    {
        EnbWWAudioClass* engine = EnbWWAudioClass.Construct(EnbRetailHeap.AllocateMemory<EnbWWAudioClass>(), false);   // 00BDAC68
        EnbWWAudioClass.Initialize(engine, "Software\\Westwood Studios\\Earth and Beyond\\Sound");
        EnbSoundLibraryCalls.Install();
        LoadLibraries();
    }

    /// <summary>0043E9A0.</summary>
    public static void LoadLibraries()
    {
        LoadDefinitions("sounds.ini");
        EnbFootstepSounds.Load(EnbWWAudioClass.Files);
    }

    /// <summary>0043EB90: read again. EnbNext's own speeches are in it again when they were before.</summary>
    public static void ReloadLibraries()
    {
        bool hadOwn = EnbNextSounds.AreThere;
        FreeLibraries();
        LoadLibraries();
        if (hadOwn) EnbNextSounds.AddDefinitions();
    }

    /// <summary>0043E9E0.</summary>
    public static void Shutdown()
    {
        EnbWWAudioClass* engine = EnbWWAudio.Engine;
        if (engine != null)
        {
            EnbWWAudioClass.Destruct(engine);
            EnbRetailHeap.FreeMemory(engine);
        }
        FreeLibraries();
    }

    // 0043EA10, with 00442870.
    private static void FreeLibraries()
    {
        s_definitions->Clear();
        Array.Clear(EnbFootstepSounds.Running);
        Array.Clear(EnbFootstepSounds.Walking);
        ForgetDialog();
    }

    /// <summary>0043FE30(file name): SOUND_DEFAULTS changes the defaults for the sections behind it; every other section whose name has no "\Files" is a sound.
    /// The defaults stay changed when it is read again.</summary>
    public static void LoadDefinitions(string fileName)
    {
        IEnbFileFactory files = EnbWWAudioClass.Files;
        IEnbFileClass? file = files.GetFile(fileName);
        using var ini = new EnbIniClass();
        ini.LoadFromFile(file);
        for (var node = ini.FirstSection; node is { } section; node = section.Next)
        {
            var name = section.Name;
            if (name.SequenceEqual("SOUND_DEFAULTS"u8)) ReadDefaults(ini);
            else if (name.IndexOf("\\Files"u8) < 0) Add(EnbSoundDefinition.Construct(EnbRetailHeap.AllocateMemory<EnbSoundDefinition>(), ini, name));
        }
        if (file != null) files.ReturnFile(file);
    }

    private static void ReadDefaults(EnbIniClass ini)
    {
        ReadOnlySpan<byte> section = "SOUND_DEFAULTS"u8;
        EnbSoundDefinition.DefaultDropOffRadius = ini.GetFloat(section, "Default_DropOffRadius"u8, EnbSoundDefinition.DefaultDropOffRadius);
        EnbSoundDefinition.DefaultMaxVolumeRadius = ini.GetFloat(section, "Default_MaxVolRadius"u8, EnbSoundDefinition.DefaultMaxVolumeRadius);
        EnbSoundDefinition.DefaultPriority = ini.GetFloat(section, "Default_Priority"u8, EnbSoundDefinition.DefaultPriority);
        EnbSoundDefinition.DefaultVolume = ini.GetFloat(section, "Default_Volume"u8, EnbSoundDefinition.DefaultVolume);
        EnbSoundDefinition.DefaultMaxInstances = ini.GetInt(section, "Default_MaxInstances"u8, EnbSoundDefinition.DefaultMaxInstances);
        EnbSoundDefinition.DefaultDialogVolume = ini.GetFloat(section, "Default_Dialog_Volume"u8, EnbSoundDefinition.DefaultDialogVolume);
    }

    /// <summary>0044002B .. 0044019B: a definition into the library, which owns it from then on. One whose name is there already is let go.</summary>
    internal static void Add(EnbSoundDefinition* d)
    {
        if (Find(d->Name.Span) == null)
        {
            *s_definitions->Place(&d->Name) = d;
            return;
        }
        EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, 0x00B6F598, 0x346);
        EnbSoundDefinition.Destruct(d);
        EnbRetailHeap.FreeMemory(d);
    }
}
