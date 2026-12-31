using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

/// <summary>
/// Test-side conveniences for wrappers the client no longer needs. Each one only
/// composes production code that the client itself calls, so the tests that use
/// them still exercise the real parsers, selectors and compilers.
/// </summary>
internal static class RetailTestShims
{

    extension(EnbRetailMusicCatalog catalog)
    {
        public IReadOnlyList<EnbRetailMusicTheme> WanderPlaylist(int race, int level, int? previousId, Random random)
            => catalog.Playlist("Wander", race, level, previousId, random);
    }
}
