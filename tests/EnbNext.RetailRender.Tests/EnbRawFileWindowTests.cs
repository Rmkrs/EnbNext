namespace EnbNext.RetailRender.Tests;

/// <summary>A raw file (vtable 00B154C0) that reads ahead gives the bytes and the places of one that does not.</summary>
public sealed class EnbRawFileWindowTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();
    private byte[] _bytes = Bytes(20011, 1);

    private static byte[] Bytes(int count, int seed)
    {
        byte[] bytes = new byte[count];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    public EnbRawFileWindowTests() => File.WriteAllBytes(_path, _bytes);

    public void Dispose() => File.Delete(_path);

    private void Reads(EnbRawFileClass file, int at, int count)
    {
        byte[] into = new byte[count];
        Assert.Equal(at, file.Seek(at, 0));
        int expected = Math.Clamp(_bytes.Length - at, 0, count);
        Assert.Equal(expected, file.Read(into));
        Assert.Equal(_bytes.AsSpan(at, expected), into.AsSpan(0, expected));
        Assert.Equal(at + expected, file.Tell());
    }

    [Fact]
    public void SmallReadsInAnyOrderGiveTheBytesOfTheFile()
    {
        var file = new EnbRawFileClass(_path);
        Assert.Equal(1, file.Open(1));
        // On, within what was read ahead; back before it; over its end; at the end of the file, and beyond.
        foreach (var (at, count) in new[] { (5000, 100), (5100, 100), (5050, 20), (4000, 100), (0, 16), (8190, 100), (16380, 40), (19990, 21), (19990, 100), (20011, 4), (100, 2048), (100, 2049), (150, 8), (0, 20011) }) Reads(file, at, count);
        var random = new Random(7);
        for (int i = 0; i < 2000; i++) Reads(file, random.Next(_bytes.Length), random.Next(1, 3000));
        // One after the other without a seek.
        file.Seek(0, 0);
        byte[] all = new byte[_bytes.Length];
        int done = 0;
        for (int n; done < all.Length && (n = file.Read(all.AsSpan(done, Math.Min(37, all.Length - done)))) > 0;) done += n;
        Assert.Equal(_bytes, all);
        file.Close();
    }

    [Fact]
    public void ANewOpenReadsTheFileAnew()
    {
        var file = new EnbRawFileClass(_path);
        file.Open(1);
        Reads(file, 10, 50);
        file.Close();
        _bytes = Bytes(20011, 2);
        File.WriteAllBytes(_path, _bytes);
        file.Open(1);
        Reads(file, 10, 50);
        file.Close();
    }

    [Fact]
    public void WhatWasJustWrittenIsRead()
    {
        var file = new EnbRawFileClass(_path);
        Assert.Equal(1, file.Open(3));
        Reads(file, 10, 50);
        byte[] other = [1, 2, 3, 4, 5, 6, 7, 8];
        file.Seek(20, 0);
        Assert.Equal(8, file.Write(other));
        other.CopyTo(_bytes, 20);
        Reads(file, 10, 50);
        Reads(file, 24, 9);
        file.Close();
        Assert.Equal(_bytes, File.ReadAllBytes(_path));
    }
}
