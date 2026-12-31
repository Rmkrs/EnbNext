using EnbNext.Net7.Retail;

namespace EnbNext.Engine.Packets;

// The parameters of a sector, the client's mode, the starbase, the camera and the end of a logoff: 0x42, 0x4C, 0x4F, 0x50, 0x92, 0xBA. The names of the fields
// are those of retail's log texts (vt+0x10). A field the frame has no bytes for is 0 (retail: what the heap block had, except in 0x92).

/// <summary>0x42 Server Parameters (constructor 008A5C10, table 00B0BB6C).</summary>
public unsafe struct EnbServerParametersPacket
{
    public EnbPacket Base;
    public float ZBandMin;              // +0x0C
    public float ZBandMax;              // +0x10
    public float XMin, YMin;            // +0x14, +0x18: read as one piece
    public float XMax, YMax;            // +0x1C, +0x20: read as one piece
    public float FogNear;               // +0x24
    public float FogFar;                // +0x28
    public int DebrisMode;              // +0x2C
    public byte LightBackdrop;          // +0x30
    public byte FogBackdrop;            // +0x31
    public byte SwapBackdrop;           // +0x32
    public float BackdropFogNear;       // +0x34
    public float BackdropFogFar;        // +0x38
    public float MaxTilt;               // +0x3C
    public byte AutoLevel;              // +0x40
    public float ImpulseRate;           // +0x44
    public float DecayVelocity;         // +0x48
    public float DecaySpin;             // +0x4C
    public short BackdropBaseAsset;     // +0x50
    public uint SectorNum;              // +0x54

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbServerParametersPacket), &EnbSectorProcess.ServerParameters, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbServerParametersPacket>(Table);
        EnbPacketReader.Bytes(from, &self->ZBandMin, 4);
        EnbPacketReader.Bytes(from, &self->ZBandMax, 4);
        EnbPacketReader.Bytes(from, &self->XMin, 8);
        EnbPacketReader.Bytes(from, &self->XMax, 8);
        EnbPacketReader.Bytes(from, &self->FogNear, 4);
        EnbPacketReader.Bytes(from, &self->FogFar, 4);
        EnbPacketReader.Bytes(from, &self->DebrisMode, 4);
        EnbPacketReader.Bytes(from, &self->LightBackdrop, 1);
        EnbPacketReader.Bytes(from, &self->FogBackdrop, 1);
        EnbPacketReader.Bytes(from, &self->SwapBackdrop, 1);
        EnbPacketReader.Bytes(from, &self->BackdropFogNear, 4);
        EnbPacketReader.Bytes(from, &self->BackdropFogFar, 4);
        EnbPacketReader.Bytes(from, &self->MaxTilt, 4);
        EnbPacketReader.Bytes(from, &self->AutoLevel, 1);
        EnbPacketReader.Bytes(from, &self->ImpulseRate, 4);
        EnbPacketReader.Bytes(from, &self->DecayVelocity, 4);
        EnbPacketReader.Bytes(from, &self->DecaySpin, 4);
        EnbPacketReader.Bytes(from, &self->BackdropBaseAsset, 2);
        EnbPacketReader.Bytes(from, &self->SectorNum, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x46;   // 008A5FB0
}

/// <summary>0x4C Mode Request (constructor 0089CBB0, table 00B0B2E4).</summary>
public unsafe struct EnbModeChangePacket
{
    public EnbPacket Base;
    public int Field0C;                 // +0x0C
    public int Mode;                    // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbModeChangePacket), &EnbModeProcess.ModeChange, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbModeChangePacket>(Table);
        EnbPacketReader.Bytes(from, &self->Field0C, 4);
        EnbPacketReader.Bytes(from, &self->Mode, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 0089CD20
}

/// <summary>0x4F Starbase Set (constructor 008A3090, table 00B0B898).</summary>
public unsafe struct EnbStarbaseSetPacket
{
    public EnbPacket Base;
    public int StarbaseId;              // +0x0C
    public byte Action;                 // +0x10
    public byte ExitMode;               // +0x11: a sector type

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbStarbaseSetPacket), &EnbModeProcess.StarbaseSet, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbStarbaseSetPacket>(Table);
        EnbPacketReader.Bytes(from, &self->StarbaseId, 4);
        EnbPacketReader.Bytes(from, &self->Action, 1);
        EnbPacketReader.Bytes(from, &self->ExitMode, 1);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 6;      // 008A3230
}

/// <summary>0x50 Starbase Tow (constructor 008A3370, table 00B0B8C8).</summary>
public unsafe struct EnbStarbaseTowPacket
{
    public EnbPacket Base;
    public fixed int StarbaseIds[3];    // +0x0C
    public fixed int TowCosts[3];       // +0x18

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbStarbaseTowPacket), &EnbModeProcess.StarbaseTow, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbStarbaseTowPacket>(Table);
        for (int i = 0; i < 3; i++) EnbPacketReader.Bytes(from, &self->StarbaseIds[i], 4);
        for (int i = 0; i < 3; i++) EnbPacketReader.Bytes(from, &self->TowCosts[i], 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x18;   // 008A3560
}

/// <summary>0x92 CameraControl (constructor 00878390, table 00B09DDC): both numbers in network order. +0x14 is -1 and is read only by its own
/// vt+0x18 (00878320), which only the UDP connection asks (<see cref="EnbPacketBase"/>): left out.</summary>
public unsafe struct EnbCameraControlPacket
{
    public EnbPacket Base;
    public uint Message;                // +0x0C: -1 before it is read
    public uint GameId;                 // +0x10: 0 before it is read

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbCameraControlPacket), &EnbModeProcess.CameraControl, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbCameraControlPacket>(Table);
        self->GameId = 0;
        self->Message = uint.MaxValue;
        EnbPacketReader.Network32(from, &self->Message);
        EnbPacketReader.Network32(from, &self->GameId);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 00878540
}

/// <summary>0xBA Logoff Confirmation (constructor 0089B020, table 00B0B0A4): nothing is read.</summary>
public unsafe struct EnbLogoffConfirmationPacket
{
    public EnbPacket Base;

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbLogoffConfirmationPacket), &EnbModeProcess.Logoff, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from) => &EnbPacketBase.Create<EnbLogoffConfirmationPacket>(Table)->Base;

    private static int BodySize(EnbPacket* self) => 0;      // 0089B0F0
}
