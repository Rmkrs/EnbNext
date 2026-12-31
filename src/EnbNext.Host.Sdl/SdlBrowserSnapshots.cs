using EnbNext.Rendering.OpenGL;
namespace EnbNext.Host.Sdl;

internal interface ISdlBrowserLayer
{
    void Draw(EnbGlApi gl,EnbOpenGlUiCompositor compositor,int framebuffer,int width,int height,double scale);
    void ReleaseGpu(bool contextLost);
}
// The browser pages, in the order in which they are drawn.
internal sealed unsafe class SdlBrowserSnapshots : IDisposable
{
    private readonly List<ISdlBrowserLayer> layers=[];
    internal bool Empty=>layers.Count==0;
    internal void Add(ISdlBrowserLayer layer)=>layers.Add(layer);
    internal void Remove(ISdlBrowserLayer layer)=>layers.Remove(layer);
    // The pages are quads over the frame, as the interface's elements are, drawn by the interface compositor.
    private readonly EnbOpenGlUiCompositor compositor=new();
    private EnbGlApi? owningGl;
    /// <summary>The pages over the frame (above the authored terminal backdrop).</summary>
    internal void Render(EnbGlApi gl,int framebuffer,int width,int height,double scale)
    {
        if(layers.Count==0)return;
        owningGl=gl;compositor.Initialize(gl);
        for(int i=0;i<layers.Count;i++)layers[i].Draw(gl,compositor,framebuffer,width,height,scale);
    }
    internal void ReleaseGpu(bool contextLost=false)
    {
        foreach(var layer in layers)layer.ReleaseGpu(contextLost);
        compositor.Deinitialize(contextLost?null:owningGl);owningGl=null;
    }
    public void Dispose(){while(layers.Count>0){var layer=layers[^1];layers.RemoveAt(layers.Count-1);(layer as IDisposable)?.Dispose();}ReleaseGpu();}
}
