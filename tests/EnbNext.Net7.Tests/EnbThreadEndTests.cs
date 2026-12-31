using System.Buffers.Binary;
using EnbNext.App;
using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

/// <summary>A job that throws on a thread of ours is told and ends nothing: the thread does the next one. Without that these tests end the
/// test process.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbThreadEndTests
{
    // 0x200 with the header 0x201 of an animation: the smallest file that is a model and a prototype file.
    private static byte[] Animation()
    {
        var bytes = new byte[8 + 8 + 44];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 0x200);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 0x80000000u | 52);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 0x201);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), 44);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 0x40001);
        "MOVE"u8.CopyTo(bytes.AsSpan(20));
        "TREE"u8.CopyTo(bytes.AsSpan(36));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(52), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(56), 30);
        return bytes;
    }

    [Fact]
    public void AListenerThatThrowsEndsNothing()
    {
        var saved = EnbThreadFaults.Report;
        try
        {
            EnbThreadFaults.Report = (_, _) => throw new InvalidOperationException();
            EnbThreadFaults.Tell("something", new IOException());
        }
        finally { EnbThreadFaults.Report = saved; }
    }

    // A path that no file system takes gives another exception than a disk does.
    [Fact]
    public void TheLogKeepsWhatItCannotWriteToItself()
    {
        using var session = new SessionDiagnosticLog("no\0directory");
        session.Append("a line");
        session.Flush();
        Assert.NotNull(session.Error);
    }

    [Fact]
    public void AnExceptionNobodyCaughtIsOnTheDiskBeforeTheEnd()
    {
        string directory = Directory.CreateTempSubdirectory("enbnext-last-").FullName;
        try
        {
            using var log = new SessionDiagnosticLog(directory);
            int others = 0;
            UnhandledFaults.Write(new InvalidOperationException("the end"), log.Append, () => throw new IOException(), log.Flush, () => others++);
            string text = File.ReadAllText(log.Path!);
            Assert.Contains("UNHANDLED EXCEPTION", text);
            Assert.Contains("InvalidOperationException: the end", text);
            Assert.Equal(1, others);
            UnhandledFaults.Write("no exception at all", _ => throw new IOException(), () => others++);
            Assert.Equal(2, others);
        }
        finally { Directory.Delete(directory, true); }
    }
}
