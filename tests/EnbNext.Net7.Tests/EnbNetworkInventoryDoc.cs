using System.Buffers.Binary;
using System.Security.Cryptography;
using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

/// <summary>This class checks its opcode table against the installed client.exe: the class vtable of every packet the
/// client handles and its Process_Packet (vt+8), and that the factory 00869790 has no class for opcode 0x39.</summary>
public sealed class EnbNetworkInventoryDoc
{
    private const string ClientSha256 = "249F852496F341C00361BE95B66E7C0BECC2C39E7CBA026F9227E38B602651C4";

    // opcode, class vtable, Process_Packet
    private static readonly (int Opcode, uint Vtable, uint Process)[] Handled =
    [
        (0x01, 0x00B0C300, 0x0076B8A0), (0x04, 0x00B0A140, 0x00733700), (0x05, 0x00B0BC00, 0x00733440), (0x07, 0x00B0B6E8, 0x007362F0),
        (0x08, 0x00B0C0E8, 0x00733DC0), (0x09, 0x00B0A3A0, 0x00734DF0), (0x0A, 0x00B0A408, 0x00735000), (0x0B, 0x00B0A438, 0x00735280),
        (0x0C, 0x00B0A46C, 0x00735520), (0x0D, 0x00B0A49C, 0x00735B00), (0x0E, 0x00B0A4CC, 0x00735880), (0x0F, 0x00B0A4FC, 0x00735D50),
        (0x10, 0x00B0A200, 0x00735DF0), (0x11, 0x00B0A110, 0x00735ED0), (0x19, 0x00B0BD50, 0x007363E0), (0x1B, 0x00B09CA4, 0x007364C0),
        (0x1C, 0x00B09CE0, 0x00736650), (0x1D, 0x00B0B444, 0x00736760), (0x1E, 0x00B0A734, 0x00736930), (0x1F, 0x00B0C018, 0x00739DE0),
        (0x20, 0x00B09760, 0x00736A20), (0x21, 0x00B09724, 0x00736AE0), (0x22, 0x00B096E8, 0x00736BA0), (0x23, 0x00B0B410, 0x00736C60),
        (0x24, 0x00B0B3E0, 0x00736D00), (0x25, 0x00B0AE94, 0x007371B0), (0x26, 0x00B0A050, 0x00737400), (0x2A, 0x00B0B9B8, 0x00737520),
        (0x2B, 0x00B0B9E8, 0x00737590), (0x2F, 0x00B0B718, 0x00737610), (0x30, 0x00B0B748, 0x007376F0), (0x31, 0x00B0B778, 0x007377C0),
        (0x32, 0x00B0B7A8, 0x00737890), (0x34, 0x00B0BFE8, 0x00737960), (0x36, 0x00B0B6B4, 0x00766FC0), (0x37, 0x00B09D1C, 0x00733590),
        (0x38, 0x00B0BB3C, 0x00737C10), (0x3A, 0x00B0ADD4, 0x00737CB0), (0x3C, 0x00B0A170, 0x00737E10), (0x3E, 0x00B0C11C, 0x00734130),
        (0x3F, 0x00B0C16C, 0x00734A40), (0x40, 0x00B0C0B4, 0x00733C80), (0x41, 0x00B0C1D4, 0x00734740), (0x42, 0x00B0BB6C, 0x00737F00),
        (0x46, 0x00B0C1A0, 0x00734BF0), (0x47, 0x00B0BA18, 0x00733660), (0x4A, 0x00B09C74, 0x00733BB0), (0x4C, 0x00B0B2E4, 0x00738100),
        (0x4F, 0x00B0B898, 0x007381C0), (0x50, 0x00B0B8C8, 0x00738330), (0x52, 0x00B0AFE4, 0x007385B0), (0x53, 0x00B0A58C, 0x00739500),
        (0x54, 0x00B0BC60, 0x00738670), (0x56, 0x00B0BC90, 0x00738730), (0x59, 0x00B0AE04, 0x007396C0), (0x5B, 0x00B0C268, 0x007387F0),
        (0x5C, 0x00B0C29C, 0x007388B0), (0x5F, 0x00B0B374, 0x00736F10), (0x60, 0x00B0B474, 0x00736800), (0x61, 0x00B09D4C, 0x00733B10),
        (0x62, 0x00B0A260, 0x00736DA0), (0x64, 0x00B0A1A0, 0x00738970), (0x66, 0x00B0B534, 0x007397D0), (0x67, 0x00B0A65C, 0x00739180),
        (0x69, 0x00B0A080, 0x007393D0), (0x6A, 0x00B0BAA8, 0x007383D0), (0x6B, 0x00B0BAD8, 0x007384A0), (0x6F, 0x00B09688, 0x0076B730),
        (0x70, 0x00B09368, 0x0076B520), (0x75, 0x00B09490, 0x0076B4A0), (0x76, 0x00B095C4, 0x0076B9C0), (0x78, 0x00B09628, 0x0076BB70),
        (0x7F, 0x00B0B224, 0x00739330), (0x81, 0x00B0B5C4, 0x0073F4B0), (0x83, 0x00B0B624, 0x0073F570), (0x85, 0x00B0B684, 0x0073F5F0),
        (0x89, 0x00B09B14, 0x007398E0), (0x8A, 0x00B09B44, 0x007399D0), (0x8B, 0x00B09B94, 0x00739AC0), (0x8C, 0x00B09AE4, 0x007396F0),
        (0x90, 0x00B09A84, 0x00739BB0), (0x91, 0x00B09AB4, 0x00739CD0), (0x92, 0x00B09DDC, 0x00739FF0), (0x93, 0x00B0AEF4, 0x0073A210),
        (0x94, 0x00B0AF24, 0x0073A330), (0x95, 0x00B0AF54, 0x0073A420), (0x96, 0x00B0AF84, 0x0073A510), (0x97, 0x00B0992C, 0x0073AC60),
        (0x99, 0x00B0B4A4, 0x0073A600), (0x9A, 0x00B0B4D4, 0x0073A710), (0x9C, 0x00B0C360, 0x0073A7F0), (0x9E, 0x00B0B928, 0x0073A9F0),
        (0xA0, 0x00B0B988, 0x0073AB50), (0xA2, 0x00B0A55C, 0x0073A8E0), (0xA4, 0x00B09EA0, 0x0073CC90), (0xA5, 0x00B09E70, 0x0073B150),
        (0xA6, 0x00B09ED0, 0x0073D170), (0xB2, 0x00B0A230, 0x00735FC0), (0xB4, 0x00B09BE4, 0x00733A50), (0xB7, 0x00B0A0B0, 0x0073AE40),
        (0xB8, 0x00B0A0E0, 0x0073AF80), (0xBA, 0x00B0B0A4, 0x007333B0), (0xBD, 0x00B0980C, 0x0073DAA0), (0xBE, 0x00B0989C, 0x0073DC60),
        (0xBF, 0x00B098CC, 0x0073DCB0), (0xC8, 0x00B0A914, 0x0073E720), (0xCC, 0x00B0A884, 0x0073DD00), (0xD0, 0x00B0A974, 0x0073E9E0),
        (0xD2, 0x00B0A9A4, 0x0073ED40), (0xD3, 0x00B0AA04, 0x0073EE20), (0xD8, 0x00B0AA34, 0x0073EEF0), (0xE9, 0x00B09DAC, 0x0073F3D0),
        (0xEA, 0x00B0983C, 0x0073F2E0), (0xEB, 0x00B0986C, 0x0073F1F0),
    ];

    [Fact]
    public void EveryHandledOpcodeHasTheVtableAndProcessFunctionOfTheInventory()
    {
        var exe = ClientImage.Open();
        Assert.Equal(114, Handled.Length);
        Assert.Equal(114, Handled.Select(row => row.Opcode).Distinct().Count());
        foreach (var (opcode, vtable, process) in Handled)
        {
            uint slot = exe.FollowJump(exe.ReadUInt32(vtable + 8));
            Assert.True(process == slot, $"opcode {opcode:X2}: vtable {vtable:X8} has {slot:X8} in vt+8, the inventory {process:X8}");
            Assert.False(slot is >= 0x00867AA0 and <= 0x00869660, $"opcode {opcode:X2} answers with a client stub");
        }
    }

    [Fact]
    public void TheFactoryHasNoClassForOpcode39AndOneForItsNeighbours()
    {
        const uint Table = 0x0086D1CC, Report = 0x0086D19F;
        var exe = ClientImage.Open();
        var none = Enumerable.Range(0, 0xEE).Where(op => exe.ReadUInt32(Table + (uint)op * 4) == Report);
        Assert.Equal([0x39], none);
    }

    internal sealed class ClientImage(byte[] bytes)
    {
        private const uint ImageBase = 0x00400000;

        internal static ClientImage Open()
        {
            var paths = EnbInstalledAssetLocator.TryLocate();
            Assert.NotNull(paths);
            byte[] bytes = File.ReadAllBytes(paths.ClientExecutablePath);
            Assert.Equal(ClientSha256, Convert.ToHexString(SHA256.HashData(bytes)));
            return new ClientImage(bytes);
        }

        internal uint ReadUInt32(uint address) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(Offset(address)));

        /// <summary>A text up to its 0; null at the address 0.</summary>
        internal string? ReadText(uint address)
        {
            if (address == 0) return null;
            var text = bytes.AsSpan(Offset(address));
            return System.Text.Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)]);
        }

        // an incremental-link thunk: E9 rel32
        internal uint FollowJump(uint address) =>
            bytes[Offset(address)] == 0xE9 ? address + 5 + ReadUInt32(address + 1) : address;

        private int Offset(uint address)
        {
            int header = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x3C));
            int sections = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 6));
            int table = header + 24 + BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 20));
            uint relative = address - ImageBase;
            for (int i = 0; i < sections; i++)
            {
                var section = bytes.AsSpan(table + i * 40, 40);
                uint start = BinaryPrimitives.ReadUInt32LittleEndian(section[12..]);
                uint size = BinaryPrimitives.ReadUInt32LittleEndian(section[16..]);
                if (relative >= start && relative < start + size)
                    return (int)(relative - start + BinaryPrimitives.ReadUInt32LittleEndian(section[20..]));
            }
            throw new InvalidDataException($"{address:X8} is not in client.exe");
        }
    }
}
