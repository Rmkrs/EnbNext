using System.Runtime.CompilerServices;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>A colour of a ship's part (0x20 bytes in retail, constructor 00618500; its table 00AEC91C has the destructor alone and is left out).</summary>
public unsafe struct EnbShipPaint
{
    public fixed float Colour[3];       // +0x04
    /// <summary>+0x10: where the colour lies on the palette. It is no part of a packet.</summary>
    public float U, V;
    public byte Field18;                // +0x18
    public int Field1C;                 // +0x1C

    internal EnbShipPaint(float r, float g, float b, float u, float v, int last)
    {
        Colour[0] = r;
        Colour[1] = g;
        Colour[2] = b;
        U = u;
        V = v;
        Field18 = 0;
        Field1C = last;
    }
}

/// <summary>ShipData (0x160 bytes in retail, tables 00AF78A0 and 00AF789C) inside an object on the retail heap: the looks of a ship, as packet
/// 0x81 brings them and the creation of a character makes them. (the constructor, inline in 0089FB50).</summary>
public unsafe struct EnbShipData
{
    /// <summary>+0x00. (+0x04 is a second table with the destructor.)</summary>
    public EnbPacketPartVt* Vt;
    public int Field08;                 // +0x08: 0, and no part of a packet
    public int Hull;                    // +0x0C
    public int Wing;                    // +0x10
    public fixed byte Name[0x1A];       // +0x14: only the first byte is set
    public fixed float NameColour[3];   // +0x30: 1
    /// <summary>+0x3C: 0.5, and no part of a packet.</summary>
    public float NameU, NameV;
    public int Field44;                 // +0x44: 0x07FFFFFF
    public Paints Parts;                // +0x48: four parts of 0x44 bytes with two colours each
    public int Race;                    // +0x158
    public int Profession;              // +0x15C

    public const int PartCount = 4, WireSize = 0xC2;

    /// <summary>Colour 0 and 1 of part 0, then those of part 1, ...</summary>
    [InlineArray(PartCount * 2)]
    public struct Paints
    {
        private EnbShipPaint _first;
    }

    public static readonly EnbPacketPartVt* Table = MakeTable();

    private static EnbPacketPartVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketPartVt>(typeof(EnbShipData));
        table->Write = &Write;
        table->Read = &Read;
        table->Size = &Size;
        return table;
    }

    // 00BE56D8, made by 004F5FB0: two colours for each race.
    private static readonly EnbShipPaint[] s_racePaints =
    [
        new(0f, 0f, 0f, 0.5f, 0.5f, 0), new(Bits(0x3D6147AE), Bits(0x3E449BA6), Bits(0x3EF126E9), Bits(0x3EE147AE), Bits(0x3F0DD2F2), -1),
        new(0f, Bits(0x3E851EB8), Bits(0x3DB020C5), Bits(0x3E1DB22D), Bits(0x3E77CED9), -1), new(0f, 0f, 0f, 0.5f, 0.5f, 0),
        new(Bits(0x3EF0A3D7), Bits(0x3CCCCCCD), Bits(0x3CCCCCCD), Bits(0x3F13B646), Bits(0x3F06A7F0), -1), new(0f, 0f, 0f, 0.5f, 0.5f, 0),
    ];

    private static float Bits(uint bits) => BitConverter.UInt32BitsToSingle(bits);

    // 00B75D28 and 00B75D4C hold the same: the hull and the wing of a profession, for each race alike.
    private static ReadOnlySpan<int> Styles => [1, 0, 2];

    /// <summary>The constructor: a Terran warrior's ship. What a race and a profession change comes from <see cref="SetRace"/>,
    /// <see cref="SetProfession"/> and <see cref="ResetPaints"/>. The name behind its first byte keeps what the block held.</summary>
    public static void Construct(EnbShipData* self)
    {
        self->Vt = Table;
        self->Field08 = 0;
        for (int i = 0; i < 3; i++) self->NameColour[i] = 1f;
        self->NameU = 0.5f;
        self->NameV = 0.5f;
        self->Field44 = 0x07FFFFFF;
        self->Name[0] = 0;
        self->SetRace(0);
        self->SetProfession(0);
        self->ResetPaints();
    }

    /// <summary>004F6210.</summary>
    public void SetRace(int race) => Race = race;

    /// <summary>004F62F0. A race or a profession past the third throws; retail reads what lies behind the table.</summary>
    public void SetProfession(int profession)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)Race, 2u);
        Hull = Styles[profession];
        Wing = Styles[profession];
        Profession = profession;
    }

    /// <summary>004F6230: the race's two colours for every part.</summary>
    public void ResetPaints()
    {
        for (int i = 0; i < PartCount * 2; i++) Parts[i] = s_racePaints[Race * 2 + (i & 1)];
    }

    /// <summary>004F6330 (table +0).</summary>
    private static void Write(void* part, EnbByteBuffer* to)
    {
        var self = (EnbShipData*)part;
        to->Append(&self->Race, 4);
        to->Append(&self->Profession, 4);
        to->Append(&self->Hull, 4);
        to->Append(&self->Wing, 4);
        to->Append(&self->Field44, 4);
        to->Append(self->Name, 0x1A);
        to->Append(self->NameColour, 0xC);
        var paint = (EnbShipPaint*)&self->Parts;
        for (int i = 0; i < PartCount * 2; i++, paint++)
        {
            to->Append(paint->Colour, 0xC);
            to->Append(&paint->Field18, 1);
            to->Append(&paint->Field1C, 4);
        }
    }

    /// <summary>004F6420 (table +4).</summary>
    private static void Read(void* part, EnbByteBuffer* from)
    {
        var self = (EnbShipData*)part;
        from->Read(&self->Race, 4);
        from->Read(&self->Profession, 4);
        from->Read(&self->Hull, 4);
        from->Read(&self->Wing, 4);
        from->Read(&self->Field44, 4);
        from->Read(self->Name, 0x1A);
        from->Read(self->NameColour, 0xC);
        var paint = (EnbShipPaint*)&self->Parts;
        for (int i = 0; i < PartCount * 2; i++, paint++)
        {
            from->Read(paint->Colour, 0xC);
            from->Read(&paint->Field18, 1);
            from->Read(&paint->Field1C, 4);
        }
    }

    private static int Size(void* part) => WireSize;        // 004F6510
}
