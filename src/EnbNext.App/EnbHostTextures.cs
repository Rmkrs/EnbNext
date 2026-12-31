using System.Collections.Concurrent;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.App;

/// <summary>The texture pack the player chose, in front of the installation's textures: its files (<see cref="EnbHostFiles"/>), and what the thumbnails of a package say of a texture before its file is read, its size and its format
/// (EnbThumbnailManager.Front). Only the heads of a pair are read when it is asked for, its pictures when the port loads them.</summary>
/// <param name="root">The folder with the packs, EnbTextureOverridePack.ConfiguredDirectory; null: none.</param>
internal sealed class EnbHostTextures(string? root)
{
    private sealed class Pack(EnbTextureOverridePack files)
    {
        public readonly EnbTextureOverridePack Files = files;
        /// <summary>On none of the port's lists: only its table is used.</summary>
        public readonly EnbThumbnailManager Records = new("", "");
        /// <summary>Pairs whose picture could not be read: they count as not there, so that size and picture never come from two places. The loader's thread asks too.</summary>
        public readonly ConcurrentDictionary<string, bool> Broken = new(StringComparer.OrdinalIgnoreCase);
    }

    private volatile Pack? _pack;

    /// <summary>The pack that is on: a folder's name, null for the files beside the folders, "" for none.</summary>
    public string? Selected { get; private set; } = "";

    /// <summary>What the player can choose, "" first.</summary>
    public string?[] Names() => EnbTextureOverridePack.NamesIn(root);

    /// <summary>What was wrong with the pack's files, for the log.</summary>
    public IReadOnlyList<string> Faults => _pack?.Files.Diagnostics ?? [];

    /// <summary>Another pack, on the device's thread, also in play: every texture of the asset manager is read again when it is next drawn. One that is not there is none. Files changed in a pack that is on are seen when it is chosen
    /// again; what the port made out of a texture (an item's picture, a line of text) stays until it is made again.</summary>
    public void Select(string? name)
    {
        string? folder = EnbTextureOverridePack.FolderOf(root, ref name);
        if (folder is null && _pack is null) return;
        // What is on its way has its size from the pack that goes.
        var assets = EnbW3DAssetManager.Instance;
        if (assets is not null) EnbTextureLoader.FlushPendingLoadTasks();
        _pack = folder is null ? null : new(new(folder));
        Selected = name;
        if (assets is not null) foreach (var texture in assets.WalkTextures()) texture.ReadThumbnail();
        assets?.Dx8?.InvalidateTextures();
    }

    /// <summary>The pack's file of that name, or null.</summary>
    internal IEnbFileClass? Find(string name)
    {
        if (_pack is not { } pack || pack.Files.Locate(name) is not { } path) return null;
        return !pack.Broken.IsEmpty && pack.Broken.ContainsKey(Path.GetFileNameWithoutExtension(path)) ? null : new EnbRawFileClass(path);
    }

    /// <summary>The record of a texture of the pack, made when it is first asked for as the port makes one of a loose file (00919300); null for any other.</summary>
    internal EnbThumbnailRecord? Record(string name)
    {
        if (_pack is not { } pack || pack.Files.Locate(name) is not { } path) return null;
        if (pack.Records.Find(EnbThumbnailManager.MakeKey(name)) is { } there) return there;
        string pair = Path.GetFileNameWithoutExtension(path);
        if (pack.Broken.ContainsKey(pair)) return null;
        EnbThumbnailRecord? made = null;
        try { made = EnbThumbnailManager.MakeRecord(pack.Records, name); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or IndexOutOfRangeException or InvalidDataException or OverflowException) { }
        if (made?.PixelBlock is not null) return made;
        pack.Broken[pair] = true;
        pack.Files.Refuse(pair);
        return null;
    }
}
