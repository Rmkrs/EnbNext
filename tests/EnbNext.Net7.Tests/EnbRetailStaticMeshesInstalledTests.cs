using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Rendering;
using EnbNext.RetailRender;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

// Real textured static meshes from the install, created through the host on the fake GL with the device create tail,
// the thumbnail packages and the texture loader thread running; the first that creates and the first with a sort level
// (drawn from the static-sort list) are drawn until each one's own texture uploads.
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRetailStaticMeshesInstalledTests(ITestOutputHelper output)
{
    private static List<(uint Type, int Offset, int Length)> Chunks(ReadOnlySpan<byte> bytes, int at)
    {
        var chunks = new List<(uint, int, int)>();
        int offset = 0;
        while (offset + 8 <= bytes.Length)
        {
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(bytes[offset..]);
            int length = (int)(BinaryPrimitives.ReadUInt32LittleEndian(bytes[(offset + 4)..]) & 0x7FFFFFFF);
            if (length > bytes.Length - offset - 8) return [];
            chunks.Add((type, at + offset + 8, length));
            offset += 8 + length;
        }
        return chunks;
    }

    private static string Text(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]);
    }

    // The installed .w3d files whose only top-level chunk is one mesh (0x00) holding a texture list (0x30): each file
    // name and render object name (container.mesh from the mesh header 0x1F), in the catalog's order.
    private static IEnumerable<(string File, string Name)> TexturedMeshes(EnbMixResourceCatalog catalog)
    {
        foreach (var location in catalog.Resources)
        {
            if (!location.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase)) continue;
            if (!catalog.TryReadResource(location, out byte[] bytes)) continue;
            var top = Chunks(bytes, 0);
            if (top.Count != 1 || top[0].Type != 0) continue;
            var inner = Chunks(bytes.AsSpan(top[0].Offset, top[0].Length), top[0].Offset);
            if (!inner.Any(c => c.Type == 0x30)) continue;
            var header = inner.FirstOrDefault(c => c.Type == 0x1F);
            if (header.Length < 40) continue;
            string mesh = Text(bytes.AsSpan(header.Offset + 8, 16)), container = Text(bytes.AsSpan(header.Offset + 24, 16));
            yield return (location.Name, container.Length == 0 ? mesh : container + "." + mesh);
        }
    }

    // The mesh's own texture (its first range's category, stage 0) has a surface other than the missing texture, and this
    // frame bound that surface's GL texture and uploaded a level to it.
    private static unsafe bool UploadedOwnTexture(EnbMeshClass mesh, EnbDX8Wrapper dx8)
    {
        if (!mesh.Model!.HasRangeRecords) return false;
        if (mesh.Model.FirstRange->Category->Texture(0) is not { } texture) return false;
        if (texture.Surface is not EnbOpenGlDX8Texture surface || ReferenceEquals(surface, dx8.MissingTexture)) return false;
        var calls = EnbOpenGlDX8DeviceTests.Calls;
        string bind = $"BindTexture DE1 {surface.Name}";
        for (int i = 0; i + 1 < calls.Count; i++)
            if (calls[i] == bind && (calls[i + 1].StartsWith("TexImage2D", StringComparison.Ordinal)
                || calls[i + 1].StartsWith("CompressedTexImage2D", StringComparison.Ordinal)))
                return true;
        return false;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ARealTexturedMeshUploadsItsTextureAndDraws()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            var paths = EnbInstalledAssetLocator.TryLocate()!;
            var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
            var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
            var savedMixfiles = EnbThumbnailManager.MixfileFiles;
            using var host = new EnbRetailStaticMeshes(new EnbRetailFileFactory(resolver), device);
            string temp = Directory.CreateTempSubdirectory("enbnext-th6-").FullName;
            try
            {
                // RegisterThumbnailPackages' steps over the client's own factory.
                EnbThumbnailManager.MixfileFiles = new EnbThumbnailFiles(paths.MixFilesDirectory, temp);
                Assert.True(EnbCurrentRetailPackageEnumeration.TryRead(paths.MixFilesDirectory, out var packages));
                foreach (string package in packages)
                    EnbThumbnailManager.RegisterPackage(string.Concat(package.AsSpan(0, package.Length - 3), "th6"), package);
                var d3d = new EnbOpenGlD3D8(gl, device);
                host.CreateDevice(d3d, 640, 480, EnbMissingTexture.Load(paths.ClientExecutablePath));

                // Every candidate is created; what stops a load is counted by its message (the RVA still waiting).
                var stops = new Dictionary<string, int>();
                int candidates = 0;
                (string File, string Name, EnbMeshClass Mesh)? first = null, firstSorted = null;
                foreach (var (file, name) in TexturedMeshes(catalog))
                {
                    candidates++;
                    var mesh = host.Create(name, file, out var diagnostic);
                    if (mesh is null)
                    {
                        string key = diagnostic ?? "null";
                        int colon = key.IndexOf(':');
                        if (colon > 0 && key.Contains("not ported", StringComparison.Ordinal)) key = key[..key.IndexOf("not ported", StringComparison.Ordinal)];
                        stops[key] = stops.GetValueOrDefault(key) + 1;
                    }
                    else if (mesh.Model!.SortLevel != 0) firstSorted ??= (file, name, mesh);
                    else first ??= (file, name, mesh);
                }
                output.WriteLine($"{candidates} single-mesh textured files; {candidates - stops.Values.Sum()} created");
                foreach (var (stop, count) in stops.OrderByDescending(s => s.Value)) output.WriteLine($"{count,5}  {stop}");
                Assert.True(first is not null, $"none of {candidates} files created; first stop: {stops.Keys.FirstOrDefault()}");
                Assert.True(firstSorted is not null, $"none of {candidates} created files has a sort level");

                var drawnMeshes = new[] { first!.Value, firstSorted!.Value };
                var uploaded = new bool[drawnMeshes.Length];
                int draws = 0;
                for (int frame = 0; frame < 200 && !(uploaded.All(u => u) && draws >= drawnMeshes.Length); frame++)
                {
                    EnbOpenGlDX8DeviceTests.Calls.Clear();
                    EnbRetailStaticMeshesTests.BeginFrame(host, far: 1_000_000);
                    host.Render(drawnMeshes[0].Mesh, Matrix4x4.CreateTranslation(1000, 0, 0));
                    host.Render(drawnMeshes[1].Mesh, Matrix4x4.CreateTranslation(1000, 50, 0));
                    host.Flush();
                    for (int i = 0; i < drawnMeshes.Length; i++) uploaded[i] |= UploadedOwnTexture(drawnMeshes[i].Mesh, host.Dx8);
                    draws = Math.Max(draws, EnbOpenGlDX8DeviceTests.Calls.Count(c => c.StartsWith("DrawElements", StringComparison.Ordinal)));
                    Thread.Sleep(5);
                }
                for (int i = 0; i < drawnMeshes.Length; i++)
                {
                    var (file, name, mesh) = drawnMeshes[i];
                    output.WriteLine($"drawn: {file} ({name}), sort level {mesh.Model!.SortLevel}, own texture uploaded {uploaded[i]}");
                    Assert.True(uploaded[i], $"{file} ({name}): its own texture did not upload in 200 frames");
                }
                Assert.True(draws >= drawnMeshes.Length, $"{draws} draws in a frame for {drawnMeshes.Length} meshes");
            }
            finally
            {
                EnbThumbnailManager.FreeAll();
                EnbThumbnailManager.MixfileFiles = savedMixfiles;
                Directory.Delete(temp, true);
            }
        }, glStrings: EnbOpenGlD3D8.S3tcExtension);
}
