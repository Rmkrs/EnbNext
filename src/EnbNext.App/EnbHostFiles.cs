using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.App;

/// <summary>The one file factory of the ported client (PTR_00BC77DC): the player's own file (data/client/output, shared with retail), then the texture pack's, else the game's, which is only read. What Next works out for itself goes to a folder of Next.</summary>
internal sealed class EnbHostFiles : IEnbFileFactory
{
    private readonly IEnbFileFactory _installation;
    private readonly string? _light;
    private readonly EnbHostTextures? _textures;

    public EnbPlayerFolder Player { get; }

    /// <param name="installation">The files of the game, in RunClient's order.</param>
    /// <param name="player">The folder of the player's files, retail's own: EnbInstalledAssetPaths.ClientOutputDirectory.</param>
    /// <param name="own">Next's folder for this installation (<see cref="OwnFolderFor(string)"/>); null: what goes there is worked out each time.</param>
    /// <param name="post">See <see cref="EnbPlayerFolder"/>.</param>
    /// <param name="failed">A file of the player that could not be read or written now.</param>
    /// <param name="later">See <see cref="EnbPlayerFolder"/>.</param>
    /// <param name="textures">The texture pack, asked before the installation.</param>
    public EnbHostFiles(EnbRetailFileResolver installation, string player, string? own, Action<Action>? post = null, Action<string, Exception>? failed = null, Action<Action>? later = null, EnbHostTextures? textures = null)
    {
        _textures = textures;
        _installation = new EnbRetailFileFactory(installation, readOnly: true);
        Player = new EnbPlayerFolder(player, _installation, post, later) { Failed = failed };
        _light = own is null ? null : Path.Combine(own, "Light");
    }

    /// <summary>EnbNext/Installations/(the name of the installation's folder)-(a number made of its whole path). Null for a user without such a folder.</summary>
    public static string? OwnFolderFor(string installationRoot) => OwnFolderFor(EnbNext.Installation.EnbOwnPlaces.Local, installationRoot);

    internal static string? OwnFolderFor(string userFiles, string installationRoot)
    {
        if (userFiles.Length == 0) return null;
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installationRoot)), name = Path.GetFileName(root);
        return Path.Combine(userFiles, "EnbNext", "Installations", (name.Length == 0 ? "game" : name) + "-" + EnbPlayerFolder.Hash(root));
    }

    public IEnbFileClass? GetFile(string name)
    {
        if (name.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)) return Player.Find(name) ?? _installation.GetFile(name);
        // The light of a planet's ground, which the client works out and keeps (0046ECF0, by the file's name): retail puts it beside the ground's own file.
        if (_light is not null && name.EndsWith(".pld", StringComparison.OrdinalIgnoreCase))
        {
            try { Directory.CreateDirectory(_light); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }        // then it is worked out each time
            return new EnbRawFileClass(Path.Combine(_light, name[(name.AsSpan().LastIndexOfAny('\\', '/') + 1)..])); // a name of Windows, on Linux too
        }
        return _textures?.Find(name) ?? _installation.GetFile(name);
    }

    public void ReturnFile(IEnbFileClass file)
    {
        if (file is EnbBytesFile or EnbRawFileClass) file.Close();
        else _installation.ReturnFile(file);
    }

    /// <summary>Every place where the port has a factory of its own gets this one, and those that write the player's folder. The thumbnails have theirs (EnbRetailHost.Start: EnbThumbnailFiles).</summary>
    public void Give()
    {
        EnbGameFiles.Start(this);
        EnbClientGameObject.Files = this;
        EnbEffectFactory.FileFactory = this;
        EnbWWAudioClass.OwnFiles = this;
        EnbIniClass.WritingFiles = Player;
        EnbCameraModes.PlayerFiles = Player;
        EnbThumbnailManager.Front = _textures is null ? null : _textures.Record;
    }
}
