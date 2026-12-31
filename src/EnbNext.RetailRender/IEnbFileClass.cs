namespace EnbNext.RetailRender;

/// <summary>The FileClass slots the loaders call (0091D220, 0091D270, 009D4310, 009D4370, 009D4540); only these. WWLib's
/// FileClass base slots are pure and RawFileClass (vtable 00B154C0) overrides every one, so every file type gives each.</summary>
public interface IEnbFileClass
{
    /// <summary>vt+0x14 Is_Available(forced) (0091D220 passes 0).</summary>
    bool IsAvailable(int forced);
    /// <summary>vt+0x18 Is_Open (RawFileClass 00683E40; the INI document's straw 009E56D0 and pipe 009E6510 ask it, and the sound buffers 009FBF90 and
    /// 009FC230 leave a file open that was).</summary>
    bool IsOpen { get; }
    /// <summary>vt+0x1C Open(mode) (0091D270 passes 1); 0 = failure.</summary>
    int Open(int mode);
    /// <summary>vt+0x24 Read(buffer, buffer.Length): the bytes read.</summary>
    int Read(Span<byte> buffer);
    /// <summary>vt+0x28 Seek(offset, origin): origin 0 start, 1 current (009D4370), 2 end (009D2980); the new position,
    /// -1 when it fails (RawFileClass 009E7B40 / 006846C0; ChunkSaveClass 009D3E40, 009D3ED0, 009D3F80, 009D4010 and the
    /// TGA reader 009D2980 use the value).</summary>
    int Seek(int offset, int origin);
    /// <summary>vt+0x34 Write(buffer, buffer.Length): the bytes written (ChunkSaveClass 009D3E40..009D4230; RawFileClass
    /// 009E7B20).</summary>
    int Write(ReadOnlySpan<byte> buffer);
    /// <summary>vt+0x2C Tell: the current position (009D44A0 reads it around its Seek).</summary>
    int Tell();
    /// <summary>vt+0x30 Size: 009A0B80 reads it after Open; 009A0870's call (vt+0x3C in the decompile, on an unresolved
    /// receiver) stores the same value as the DDS file size (RawFileClass 006848F0).</summary>
    int Size();
    /// <summary>vt+0x38 Close (0091D270 calls it at the end).</summary>
    void Close();
    /// <summary>vt+0x3C: the file's date and time, DOS packed (date high word, time low word); the raw file's is 00684A60.
    /// The thumbnail load 00919DD0 keeps the .th6 file's and compares a texture file's with its record's.</summary>
    uint GetDateTime();
    /// <summary>vt+4 File_Name: the name the lightmap load / save of 004691D0 hand to fopen (RawFileClass 00683DF0).</summary>
    string FileName();
    /// <summary>vt+0xC Create (RawFileClass 00684990): the file made empty (Close, Open(2), a biased file seeks to 0,
    /// Close); 1 when it opened, else 0. The thumbnail write 0091A220 calls it on the .th6 file.</summary>
    int Create();
    /// <summary>vt+0x10 Delete (RawFileClass 006849E0): the file deleted when it is available; 1 when DeleteFileA worked,
    /// else 0 (a failure goes to Error). 0091A220 calls it when the .th6 is available.</summary>
    int Delete();
    /// <summary>vt+0x40 Set_Date_Time(DOS date high word, time low word) (RawFileClass 00684B50): an open file's write and
    /// access times set to it; whether SetFileTime worked. 0091A220 stamps the .th6 with the package's date.</summary>
    bool SetDateTime(uint stamp);
    /// <summary>vt+0x4C Bias(start, length) (RawFileClass 00684BE0): MixFileFactoryClass::Get_File 009D8030 biases the
    /// package file to a member.</summary>
    void Bias(int start, int length);
}
