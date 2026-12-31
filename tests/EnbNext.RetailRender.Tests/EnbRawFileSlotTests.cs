namespace EnbNext.RetailRender.Tests;

// The RawFileClass slots Create 00684990, Delete 006849E0, Error 00683E60 and Set_Date_Time 00684B50.
public sealed class EnbRawFileSlotTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "enb-rawslot-" + Guid.NewGuid().ToString("N"));

    public EnbRawFileSlotTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    private string Named(string name) => Path.Combine(_dir, name);

    [Fact]
    public void CreateEmptiesTheFileAndLeavesItClosed()
    {
        string path = Named("a.th6");
        File.WriteAllBytes(path, [1, 2, 3]);
        var file = new EnbRawFileClass(path);
        Assert.Equal(1, file.Open(1));
        Assert.Equal(1, file.Create());
        Assert.False(file.IsOpen);
        Assert.Equal(2, file.Rights);
        Assert.Empty(File.ReadAllBytes(path));
    }

    [Fact]
    public void CreateInAMissingDirectoryGivesZero()
    {
        var file = new EnbRawFileClass(Path.Combine(_dir, "none", "a.th6"));
        Assert.Equal(0, file.Create());
        Assert.False(file.IsOpen);
    }

    [Fact]
    public void DeleteRemovesAnAvailableFile()
    {
        string path = Named("b.th6");
        File.WriteAllBytes(path, [1]);
        var file = new EnbRawFileClass(path);
        Assert.Equal(1, file.Open(1));
        Assert.Equal(1, file.Delete());
        Assert.False(file.IsOpen);
        Assert.False(File.Exists(path));
    }

    /// <summary>The names in retail's texts are those of Windows: other letters than on the disk, and its separator. On Linux the file was not found, and the client did not start.</summary>
    [Fact]
    public void TheNamesOfWindowsFindTheFile()
    {
        Directory.CreateDirectory(Named("Data"));
        string path = Path.Combine(_dir, "Data", "FontSys.INI");
        File.WriteAllBytes(path, [1, 2, 3]);
        var file = new EnbRawFileClass(Path.Combine(_dir, "x") + "\\..\\data\\fontsys.ini");
        Directory.CreateDirectory(Named("x"));
        Assert.True(file.IsAvailable(0));
        Assert.Equal(1, file.Open(1));
        Assert.Equal(3, file.Size());
        file.Close();
        Assert.EndsWith("fontsys.ini", file.FileName());
        Assert.Equal(1, file.Delete());
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void DeleteOfAMissingOrUnnamedFileGivesZero()
    {
        Assert.Equal(0, new EnbRawFileClass(Named("missing.th6")).Delete());
        Assert.Equal(0, new EnbRawFileClass("").Delete());
    }

    [Fact]
    public void ErrorDoesNothing()
    {
        var file = new EnbRawFileClass(Named("c.th6"));
        file.Error(2, 0, null);
        file.Error(5, 1, "c.th6");
        Assert.False(file.IsOpen);
    }

    [Fact]
    public void SetDateTimeNeedsAnOpenHandle()
        => Assert.False(new EnbRawFileClass(Named("d.th6")).SetDateTime(0x3A2B5C21));

    [Fact]
    public void SetDateTimeStampsTheWrittenFileAsGetDateTimeReadsIt()
    {
        string path = Named("e.th6");
        var file = new EnbRawFileClass(path);
        Assert.Equal(1, file.Open(2));
        Assert.Equal(4, file.Write([9, 8, 7, 6]));
        // 2009-01-15 13:42:58: date (29 << 9 | 1 << 5 | 15), time (13 << 11 | 42 << 5 | 29).
        uint stamp = (uint)(29 << 9 | 1 << 5 | 15) << 16 | (uint)(13 << 11 | 42 << 5 | 29);
        Assert.True(file.SetDateTime(stamp));
        file.Close();
        Assert.Equal(new DateTime(2009, 1, 15, 13, 42, 58, DateTimeKind.Utc), File.GetLastWriteTimeUtc(path));
        Assert.Equal(new byte[] { 9, 8, 7, 6 }, File.ReadAllBytes(path));
        Assert.Equal(stamp, new EnbRawFileClass(path).GetDateTime());
    }

    [Fact]
    public void SetDateTimeOnAReadOnlyHandleFails()
    {
        string path = Named("f.th6");
        File.WriteAllBytes(path, [1]);
        var before = File.GetLastWriteTimeUtc(path);
        var file = new EnbRawFileClass(path);
        Assert.Equal(1, file.Open(1));
        Assert.False(file.SetDateTime((uint)(29 << 9 | 1 << 5 | 15) << 16));
        file.Close();
        Assert.Equal(before, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    public void AnInvalidDosDateFailsTheConversion()
    {
        Assert.False(EnbRawFileClass.DosDateTimeToFileTime(29 << 9 | 13 << 5 | 1, 0, out _));
        Assert.False(EnbRawFileClass.DosDateTimeToFileTime(29 << 9 | 2 << 5 | 30, 0, out _));
        Assert.False(EnbRawFileClass.DosDateTimeToFileTime(29 << 9 | 1 << 5 | 1, 24 << 11, out _));
        Assert.True(EnbRawFileClass.DosDateTimeToFileTime(28 << 9 | 2 << 5 | 29, 0, out var leap));
        Assert.Equal(new DateTime(2008, 2, 29, 0, 0, 0, DateTimeKind.Utc), leap);
        var file = new EnbRawFileClass(Named("g.th6"));
        Assert.Equal(1, file.Open(2));
        Assert.False(file.SetDateTime(0));
        file.Close();
    }
}
