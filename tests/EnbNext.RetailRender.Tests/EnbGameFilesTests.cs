namespace EnbNext.RetailRender.Tests;

/// <summary>PTR_00BC77DC: set once, there without an asset manager.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbGameFilesTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;

    public void Dispose()
    {
        EnbGameFiles.StartOver();
        EnbW3DAssetManager.Instance = _saved;
    }

    [Fact]
    public void TheFirstFactoryStaysForTheWholeRun()
    {
        TestFileFactory first = new(), second = new(), managers = new();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { FileFactory = managers };
        Assert.Same(managers, EnbGameFiles.Factory);
        EnbGameFiles.Start(first);
        EnbGameFiles.Start(second);
        Assert.Same(first, EnbGameFiles.Factory);
        EnbW3DAssetManager.Instance.Destroy();
        Assert.Null(EnbW3DAssetManager.Instance);
        Assert.Same(first, EnbGameFiles.Factory);
        Assert.Throws<ArgumentNullException>(() => EnbGameFiles.Start(null!));
        Assert.Same(first, EnbGameFiles.Factory);
    }

    [Fact]
    public void ATextureIsCopiedWithoutAnAssetManager()
        => EnbTextureLoadTests.WithFiles((dx8, _, factory) =>
        {
            factory.Files["t.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
            EnbGameFiles.Start(factory);
            var texture = new EnbTextureClass(dx8, "t.tga", 0, 0, false);
            var task = new EnbTextureLoadTask();
            task.Setup(texture, 2, false);
            Assert.True(task.OpenAndCreate());
            EnbW3DAssetManager.Instance = null;
            factory.Asked.Clear();
            task.Copy();
            Assert.Equal((2, "t.tga"), (task.State, Assert.Single(factory.Asked)));
            task.Finish();
            task.Release();
            return 0;
        });

    [Fact]
    public void AnEffectPassIsReadWithoutAnAssetManager()
    {
        var files = new TestFileFactory();
        EnbW3DAssetManager.Instance = null;
        EnbGameFiles.Start(files);
        EnbRenderStateEffectPass.Load(null!, "pass.ini", 0, 0, 0);
        Assert.Equal(["pass.ini"], files.Asked);
    }
}
