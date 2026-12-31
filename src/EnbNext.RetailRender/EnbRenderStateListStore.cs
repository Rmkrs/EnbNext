using EnbNext.Assets;
using EnbNext.RetailMath;
using System.Globalization;

namespace EnbNext.RetailRender;

/// <summary>The RSL definitions of the SClient resource context (SClient +0x18): a VectorClass of definition pointers
/// (+4 the array, +8 its length, vt+8 Resize(length, 0)). MClientCtor 007EC3E0 and
/// SClientInitializeGameplayPresentationSystems 00741180 load \"rs.ini\" (00B98614) into it.</summary>
public sealed class EnbRenderStateListStore
{
    /// <summary>+4: the slots (null for no definition); +8 is their length.</summary>
    public EnbRenderStateListClass?[] Slots = [];

    /// <summary>+8: the vector's length.</summary>
    public int Length => Slots.Length;

    /// <summary>vt+8 Resize(length, 0): a new array of the length, the old slots copied in.</summary>
    public void Resize(int length)
    {
        var slots = new EnbRenderStateListClass?[length];
        Array.Copy(Slots, slots, Math.Min(Slots.Length, length));
        Slots = slots;
    }

    /// <summary>The destructor 00763E30 of the vector, called by the end of the client (00726EC6 in 00726C60). Retail frees the array of
    /// pointers only: the process ends then. The port ends a client also when the graphics card changes, and nothing points at the
    /// definitions any more, so each is destructed first (0045C310): their states hold render objects.</summary>
    public void Destroy()
    {
        foreach (var definition in Slots) definition?.Destroy();
        Slots = [];
    }

    /// <summary>00764030(id): the slot, or null for an id at or past the length.</summary>
    public EnbRenderStateListClass? Get(int id) => Length <= id ? null : Slots[id];

    /// <summary>The ini document 009C7DA0 reads for IniDocumentLoadFile: the file from the factory (vt+4), read when
    /// available, given back (vt+8); null when there is none. Retail reads through a buffer on its stack (009C8380). Here the
    /// bytes lie in one block of the runtime's heap as long as they are read, and nothing is made for the GC but the document.</summary>
    public static unsafe EnbRetailIniDocument? ReadIni(IEnbFileFactory files, string name)
    {
        if (files.GetFile(name) is not { } file) return null;
        EnbRetailIniDocument? document = null;
        if (file.IsAvailable(0) && file.Open(1) != 0)
        {
            // Room for the characters, and behind them for the bytes; one more, so that a file that is as long as it says ends in the first block.
            int room = Math.Max(file.Size(), 0) + 1, length = 0;
            byte* block = (byte*)EnbRuntimeHeap.Malloc((uint)room * 3);
            try
            {
                for (int read; (read = file.Read(new Span<byte>(block + room * 2 + length, room - length))) > 0;)
                {
                    length += read;
                    if (length < room) continue;
                    // It says less than it has.
                    int more = room * 2 + 0x1000;
                    byte* larger = (byte*)EnbRuntimeHeap.Malloc((uint)more * 3);
                    new ReadOnlySpan<byte>(block + room * 2, length).CopyTo(new Span<byte>(larger + more * 2, length));
                    EnbRuntimeHeap.Free(block);
                    block = larger;
                    room = more;
                }

                file.Close();
                var text = new Span<char>(block, length);
                System.Text.Encoding.Latin1.GetChars(new ReadOnlySpan<byte>(block + room * 2, length), text);
                document = EnbRetailIniDocument.ParseRetail(text);
            }
            finally { EnbRuntimeHeap.Free(block); }
        }
        files.ReturnFile(file);
        return document;
    }

    /// <summary>LoadRenderSettingsIni 00763E70(file): the ini document loaded (009C7DA0 / IniDocumentLoadFile); for id = 0,
    /// 1, ... while the section \"&lt;id&gt;\STATE0\" (00B9B51C) exists: with the length at or below id the vector resized
    /// to id + 10 and the new slots zeroed; slot[id] = a new definition 0045BE40(ini, \"&lt;id&gt;\" (00B71A6C), the
    /// factory BDC0A0).</summary>
    public void LoadRenderSettingsIni(IEnbFileFactory files, string name)
        => LoadRenderSettingsIni(ReadIni(files, name) ?? EnbRetailIniDocument.Parse(""));

    /// <summary>LoadRenderSettingsIni 00763E70 over a loaded document.</summary>
    public void LoadRenderSettingsIni(EnbRetailIniDocument ini)
    {
        for (int id = 0; ; id++)
        {
            string number = id.ToString(CultureInfo.InvariantCulture);
            if (!ini.TryGetSection(number + "\\STATE0", out _)) break;
            if (Length <= id) Resize(id + 10);
            Slots[id] = new EnbRenderStateListClass(ini, number, EnbRenderStateFactory.Global);
        }
    }

    /// <summary>00764060(name): id = the length; an ad hoc document with the section \"&lt;id&gt;\STATE0\" holding ID (00B70F94)
    /// = \"0\" (00B6E944), TYPE (00B71250) = \"object\", OBJECT = name and FILE (00B70F98) = \"&lt;name&gt;.W3D\" (00B9B528)
    /// (009CAAF0 in that order); the vector resized to id + 1; slot[id] = a new definition 0045BE40(that document,
    /// \"&lt;id&gt;\", BDC0A0), returned.</summary>
    public EnbRenderStateListClass? CreateForObject(string name)
    {
        int id = Length;
        string number = id.ToString(CultureInfo.InvariantCulture);
        var ini = EnbRetailIniDocument.ParseRetail(
            $"[{number}\\STATE0]\nID=0\nTYPE=object\nOBJECT={name}\nFILE={name}.W3D\n");
        Resize(id + 1);
        Slots[id] = new EnbRenderStateListClass(ini, number, EnbRenderStateFactory.Global);
        return Slots[id];
    }
}
