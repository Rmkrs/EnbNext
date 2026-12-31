using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the client reads while there is no graphics host goes through 00BC77DC (EnbGameFiles), not through the asset manager.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGameFilesUserTests : IDisposable
{
    private sealed class Asked : IEnbFileFactory
    {
        internal readonly List<string> Names = [];
        public IEnbFileClass? GetFile(string name) { Names.Add(name); return null; }
        public void ReturnFile(IEnbFileClass file) { }
    }

    private readonly Asked _files = new();
    private readonly EnbW3DAssetManager? _savedManager = EnbW3DAssetManager.Instance;
    private readonly IEnbFileFactory? _savedEffects = EnbEffectFactory.FileFactory;

    public EnbGameFilesUserTests()
    {
        EnbW3DAssetManager.Instance = null;
        EnbEffectFactory.FileFactory = null;
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(_files);
    }

    public void Dispose()
    {
        EnbGameFiles.StartOver();
        EnbW3DAssetManager.Instance = _savedManager;
        EnbEffectFactory.FileFactory = _savedEffects;
    }

    [Fact]
    public void TheBloodOfAShip()
    {
        var (ini, report) = (EnbShipUtils.BloodIni, EnbClientGameObject.ReportFailIfTriggered);
        try
        {
            EnbShipUtils.BloodIni = default;
            EnbClientGameObject.ReportFailIfTriggered = null;
            EnbShipUtils.ApplyDamageVisualEffects(null, 1, 1, 1, false, false, null, 0);
            Assert.Equal(["blood.ini"], _files.Names);
        }
        finally { (EnbShipUtils.BloodIni, EnbClientGameObject.ReportFailIfTriggered) = (ini, report); }
    }

    [Fact]
    public void ASoundBuffer()
    {
        EnbSoundBufferClass* buffer = EnbSoundBufferClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>());
        try
        {
            fixed (byte* name = "click.wav\0"u8) Assert.False(buffer->Vt->LoadFromFile(buffer, name));
            Assert.Equal(["click.wav"], _files.Names);
        }
        finally { EnbHeapRefCountClass.ReleaseRef((EnbHeapRefCountClass*)buffer); }
    }
}
