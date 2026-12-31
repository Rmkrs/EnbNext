using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The slots of SoundBufferClass's vtable 00B15B80 (17) in retail's order. StreamSoundBufferClass 00B15BC4 has one
/// more.</summary>
public unsafe struct EnbSoundBufferClassVt
{
    /// <summary>vt+0 0045CC10, vt+4 the scalar deleting destructor.</summary>
    public EnbHeapRefCountClassVt Counted;
    /// <summary>vt+8: from a file object, a managed one in the port.</summary>
    public delegate*<EnbSoundBufferClass*, IEnbFileClass, bool> LoadFromFileObject;
    /// <summary>vt+0xC: from a file by its name.</summary>
    public delegate*<EnbSoundBufferClass*, byte*, bool> LoadFromFile;
    /// <summary>vt+0x10: from memory.</summary>
    public delegate*<EnbSoundBufferClass*, void*, uint, bool> LoadFromMemory;
    /// <summary>vt+0x14: +8, the bytes of the file.</summary>
    public delegate*<EnbSoundBufferClass*, void*> GetRawBuffer;
    /// <summary>vt+0x18: +0xC, their number.</summary>
    public delegate*<EnbSoundBufferClass*, uint> GetRawLength;
    /// <summary>vt+0x1C: +0x10, the file name.</summary>
    public delegate*<EnbSoundBufferClass*, byte*> GetFileName;
    /// <summary>vt+0x20.</summary>
    public delegate*<EnbSoundBufferClass*, byte*, void> SetFileName;
    /// <summary>vt+0x24: +0x14, the length in milliseconds.</summary>
    public delegate*<EnbSoundBufferClass*, uint> GetDuration;
    /// <summary>vt+0x28: +0x18, samples a second.</summary>
    public delegate*<EnbSoundBufferClass*, uint> GetRate;
    /// <summary>vt+0x2C: +0x1C, bits a sample.</summary>
    public delegate*<EnbSoundBufferClass*, uint> GetBits;
    /// <summary>vt+0x30: +0x20.</summary>
    public delegate*<EnbSoundBufferClass*, uint> GetChannels;
    /// <summary>vt+0x34: +0x24, the WAVE format tag.</summary>
    public delegate*<EnbSoundBufferClass*, uint> GetFormat;
    /// <summary>vt+0x38: 1 for a streaming buffer.</summary>
    public delegate*<EnbSoundBufferClass*, bool> IsStreaming;
    /// <summary>vt+0x3C: the bytes freed.</summary>
    public delegate*<EnbSoundBufferClass*, void> FreeBuffer;
    /// <summary>vt+0x40 009FBE00: +0x14 .. +0x24 from the WAV header.</summary>
    public delegate*<EnbSoundBufferClass*, void*, void> DetermineStats;
}

/// <summary>SoundBufferClass (0x28 bytes in retail, constructor 009FBC70) on the retail heap: the file of a sound and what its
/// header says. The profiler scopes around the loads (00C40488, 009EA930) are not ported, as elsewhere.</summary>
public unsafe struct EnbSoundBufferClass
{
    /// <summary>+0x00 the vtable, +0x04 the count.</summary>
    public EnbHeapRefCountClass Counted;
    /// <summary>+0x08.</summary>
    public void* Buffer;
    /// <summary>+0x0C.</summary>
    public uint Length;
    /// <summary>+0x10: _strdup'd.</summary>
    public byte* FileName;
    /// <summary>+0x14.</summary>
    public uint Duration;
    /// <summary>+0x18.</summary>
    public uint Rate;
    /// <summary>+0x1C.</summary>
    public uint Bits;
    /// <summary>+0x20.</summary>
    public uint Channels;
    /// <summary>+0x24.</summary>
    public uint Format;

    /// <summary>The vtable with its own slots.</summary>
    public readonly EnbSoundBufferClassVt* Vt => (EnbSoundBufferClassVt*)Counted.Vt;

    /// <summary>00B15B80.</summary>
    public static readonly EnbSoundBufferClassVt* Table = MakeTable();

    private static EnbSoundBufferClassVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundBufferClassVt>(typeof(EnbSoundBufferClass));
        FillTable(t);
        return t;
    }

    internal static void FillTable(EnbSoundBufferClassVt* t)
    {
        t->Counted.DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        t->Counted.ScalarDeletingDestructor = &Delete;
        t->LoadFromFileObject = &LoadFromFileObjectBase;
        t->LoadFromFile = &LoadFromFileBase;
        t->LoadFromMemory = &LoadFromMemoryBase;
        t->GetRawBuffer = &RawBufferOf;
        t->GetRawLength = &RawLengthOf;
        t->GetFileName = &FileNameOf;
        t->SetFileName = &SetFileNameBase;
        t->GetDuration = &DurationOf;
        t->GetRate = &RateOf;
        t->GetBits = &BitsOf;
        t->GetChannels = &ChannelsOf;
        t->GetFormat = &FormatOf;
        t->IsStreaming = &No;
        t->FreeBuffer = &FreeBufferBase;
        t->DetermineStats = &DetermineStatsBase;
    }

    /// <summary>009FBC70: the count 1, all else 0, but the format 0x11.</summary>
    public static EnbSoundBufferClass* Construct(EnbSoundBufferClass* self)
    {
        self->Counted.RefCount = 1;
        self->Buffer = null;
        self->Length = 0;
        self->FileName = null;
        self->Duration = self->Rate = self->Bits = self->Channels = 0;
        self->Format = 0x11;
        self->Counted.Vt = (EnbHeapRefCountClassVt*)Table;
        return self;
    }

    /// <summary>009FBD30, and 009FC140 of the streaming class, which is the same: the name, then the bytes. It makes no call of the Miles
    /// library, so the delayed release may run it inside AIL_lock_mutex.</summary>
    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = (EnbSoundBufferClass*)counted;
        counted->Vt = (EnbHeapRefCountClassVt*)Table;
        if (self->FileName != null)
        {
            EnbRuntimeHeap.Free(self->FileName);
            self->FileName = null;
        }
        FreeBufferBase(self);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    private static void* RawBufferOf(EnbSoundBufferClass* self) => self->Buffer;      // 009FBCA0
    private static uint RawLengthOf(EnbSoundBufferClass* self) => self->Length;       // 009FBCB0
    private static byte* FileNameOf(EnbSoundBufferClass* self) => self->FileName;     // 009FBCC0
    private static uint DurationOf(EnbSoundBufferClass* self) => self->Duration;      // 009FBCD0
    private static uint RateOf(EnbSoundBufferClass* self) => self->Rate;              // 009FBCE0
    private static uint BitsOf(EnbSoundBufferClass* self) => self->Bits;              // 009FBCF0
    private static uint ChannelsOf(EnbSoundBufferClass* self) => self->Channels;      // 009FBD00
    private static uint FormatOf(EnbSoundBufferClass* self) => self->Format;          // 009FBD10
    private static bool No(EnbSoundBufferClass* self) => false;                       // 009FBD20

    /// <summary>009FBDD0.</summary>
    private static void FreeBufferBase(EnbSoundBufferClass* self)
    {
        if (self->Buffer != null)
        {
            EnbRetailHeap.FreeMemory(self->Buffer);
            self->Buffer = null;
        }
        self->Length = 0;
    }

    /// <summary>009FBEE0: the old copy goes before the new one is made.</summary>
    private static void SetFileNameBase(EnbSoundBufferClass* self, byte* name)
    {
        if (self->FileName != null)
        {
            EnbRuntimeHeap.Free(self->FileName);
            self->FileName = null;
        }
        if (name != null) self->FileName = EnbRuntimeHeap.StrDup(name);
    }

    /// <summary>vt+0x20 with the name a file object gives (its vt+4).</summary>
    internal static void TakeName(EnbSoundBufferClass* self, IEnbFileClass file)
    {
        string name = file.FileName();
        byte* text = stackalloc byte[name.Length + 1];
        text[Encoding.Latin1.GetBytes(name, new Span<byte>(text, name.Length))] = 0;
        self->Vt->SetFileName(self, text);
    }

    /// <summary>009FBE00(the head of the file). The length in ms is the whole file over the bytes a second its head names, chopped; 0 for a
    /// head that names none (an MP3 has none, or 0 bits: the division gives infinity, whose low 32 bits as an integer are 0).</summary>
    private static void DetermineStatsBase(EnbSoundBufferClass* self, void* head)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            EnbMilesSoundInfo info = default;
            self->Duration = 0;
            self->Rate = 0;
            self->Channels = 0;
            self->Bits = 0;
            self->Format = 0x11;
            if (head != null && EnbMiles.Device.AIL_WAV_info(head, &info) != 0)
            {
                self->Bits = (uint)info.Bits;
                self->Format = (uint)info.Format;
                self->Rate = info.Rate;
                self->Channels = (uint)info.Channels;
                uint second = (uint)info.Bits * (uint)info.Channels * info.Rate >> 3;
                self->Duration = second == 0 ? 0 : (uint)(long)((float)(self->Length / (double)second) * 1000f);
            }
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FBF20(name): through the file factory (00BC77DC).</summary>
    private static bool LoadFromFileBase(EnbSoundBufferClass* self, byte* name)
    {
        bool loaded = false;
        if (name != null)
        {
            IEnbFileFactory files = EnbGameFiles.Factory;
            if (files.GetFile(Encoding.Latin1.GetString(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name))) is { } file)
            {
                loaded = self->Vt->LoadFromFileObject(self, file);
                files.ReturnFile(file);
            }
        }
        return loaded;
    }

    /// <summary>009FBF90(file): the whole file. A file that gives less than its size leaves nothing. One that was not open is closed again.</summary>
    private static bool LoadFromFileObjectBase(EnbSoundBufferClass* self, IEnbFileClass file)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            bool whole = false;
            self->Vt->FreeBuffer(self);
            TakeName(self, file);
            bool opened = !file.IsOpen && file.Open(1) == 1;
            int size = file.Size();   // below 0 from 2 GB on: no sound is that long, and it is refused here (retail would take it)
            self->Length = size < 0 ? 0 : (uint)size;
            if (self->Length != 0)
            {
                self->Buffer = EnbRetailHeap.AllocateMemory(self->Length);
                whole = (uint)file.Read(new Span<byte>(self->Buffer, (int)self->Length)) == self->Length;
                if (!whole) self->Vt->FreeBuffer(self);
                self->Vt->DetermineStats(self, self->Buffer);
            }
            if (opened) file.Close();
            return whole;
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    private static readonly byte* s_unknown = (byte*)System.Runtime.InteropServices.Marshal.StringToHGlobalAnsi("unknown.wav");   // 00BCB714

    /// <summary>009FC070(bytes, count): a copy of them.</summary>
    private static bool LoadFromMemoryBase(EnbSoundBufferClass* self, void* bytes, uint count)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            bool loaded = false;
            self->Vt->FreeBuffer(self);
            self->Vt->SetFileName(self, s_unknown);
            if (bytes != null && count != 0)
            {
                self->Length = count;
                self->Buffer = EnbRetailHeap.AllocateMemory(count);
                System.Buffer.MemoryCopy(bytes, self->Buffer, count, count);
                loaded = true;
                self->Vt->DetermineStats(self, self->Buffer);
            }
            return loaded;
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }
}

/// <summary>The slots of StreamSoundBufferClass's vtable 00B15BC4 (18).</summary>
public unsafe struct EnbStreamSoundBufferClassVt
{
    public EnbSoundBufferClassVt Base;
    /// <summary>vt+0x44 009FC1F0: three arguments, does nothing and answers true.</summary>
    public delegate*<EnbSoundBufferClass*, nint, nint, nint, bool> Slot44;
}

/// <summary>StreamSoundBufferClass (0x28 bytes, constructor 009FC0F0): the same fields, but only the name, the size and what the head says of a
/// file that is read while it plays (00A03290).</summary>
public static unsafe class EnbStreamSoundBufferClass
{
    /// <summary>00B15BC4.</summary>
    public static readonly EnbStreamSoundBufferClassVt* Table = MakeTable();

    private static EnbStreamSoundBufferClassVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbStreamSoundBufferClassVt>(typeof(EnbStreamSoundBufferClass));
        EnbSoundBufferClass.FillTable(&t->Base);
        t->Base.LoadFromFileObject = &LoadFromFileObject;
        t->Base.LoadFromFile = &LoadFromFile;
        t->Base.LoadFromMemory = &LoadFromMemory;
        t->Base.IsStreaming = &Yes;
        t->Base.FreeBuffer = &FreeBuffer;
        t->Slot44 = &Slot44;
        return t;
    }

    /// <summary>009FC0F0: the base's fields with this table.</summary>
    public static EnbSoundBufferClass* Construct(EnbSoundBufferClass* self)
    {
        EnbSoundBufferClass.Construct(self);
        self->Counted.Vt = (EnbHeapRefCountClassVt*)Table;
        return self;
    }

    private static bool Yes(EnbSoundBufferClass* self) => true;                                       // 009FC130
    private static void FreeBuffer(EnbSoundBufferClass* self) { }                                     // 009FC1E0
    private static bool LoadFromMemory(EnbSoundBufferClass* self, void* bytes, uint count) => false;  // 009FC120
    /// <summary>009FC210(name): true, and nothing is done, not even the name taken.</summary>
    private static bool LoadFromFile(EnbSoundBufferClass* self, byte* name) => true;
    private static bool Slot44(EnbSoundBufferClass* self, nint a, nint b, nint c) => true;

    /// <summary>009FC230(file): the first 0x1000 bytes are looked at (on the stack, zeroed); true whatever the file gives. Retail searches a head that is
    /// longer than that on behind them; here nothing is known of such a file, so it does not play. Of the 1567 WAVE files of the installation the latest
    /// data chunk starts at byte 1016.</summary>
    private static bool LoadFromFileObject(EnbSoundBufferClass* self, IEnbFileClass file)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            self->Vt->FreeBuffer(self);
            EnbSoundBufferClass.TakeName(self, file);
            bool opened = !file.IsOpen && file.Open(1) == 1;
            self->Length = (uint)file.Size();
            byte* head = stackalloc byte[0x1000];   // .NET clears it
            file.Read(new Span<byte>(head, 0x1000));
            EnbMilesSoundInfo info;
            self->Vt->DetermineStats(self, EnbMilesMixer.WavInfo(head, &info, 0x1000) != 0 ? head : null);
            if (opened) file.Close();
            return true;
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }
}
