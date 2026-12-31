using System.Numerics;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Engine;

/// <summary>EnbNext's own label drawn over the frame as quads, the way the interface is drawn: the name over a small picture of the multibox focus. Its text is the Modern text renderer's glyph raster.</summary>
internal sealed class EnbToolsGpu
{
    private readonly EnbOpenGlUiCompositor compositor=new();
    private EnbGlApi? owningGl;
    // A tool text's lines, each its own text element and image.
    private sealed class ToolText
    {
        public readonly List<EnbModernTextSlot> Slots=[];
        public readonly List<EnbOpenGlUiCompositor.Image> Images=[];
        public readonly List<string> Lines=[];
        public string Value="";public float Available=-1,Px;public float Widest;
    }
    private ToolText? focusLabel;

    // Lines of value wrapped to available pixels (at a space where one is, else at the character), as the tools' text did.
    private static void Wrap(IEnbModernTextRenderer renderer,ToolText text,string value,float available,float px)
    {
        if(text.Value==value&&text.Available==available&&text.Px==px)return;
        text.Value=value;text.Available=available;text.Px=px;text.Lines.Clear();text.Widest=0;
        int start=0;
        while(start<value.Length)
        {
            int end=start,lastBreak=-1;
            while(end<value.Length&&value[end]!='\n')
            {
                int next=end+(char.IsHighSurrogate(value[end])&&end+1<value.Length?2:1);
                if(end>start&&renderer.Measure(value.AsSpan(start,next-start),px)>available)break;
                end=next;if(char.IsWhiteSpace(value[end-1]))lastBreak=end;
            }
            if(end<value.Length&&value[end]!='\n'&&lastBreak>start)end=lastBreak;
            var line=value[start..end];text.Lines.Add(line);text.Widest=Math.Max(text.Widest,renderer.Measure(line,px));
            start=end;if(start<value.Length&&value[start]=='\n')start++;
        }
    }
    private static float LineHeight(float px)=>MathF.Ceiling(px*1.25f);
    // The text's lines from (x, y) in pixels, cut to clip.
    private void DrawText(EnbGlApi gl,int framebuffer,int width,int height,IEnbModernTextRenderer renderer,ToolText text,float x,float y,EnbRgb color,Vector4 clip)
    {
        float pad=renderer.Padding(text.Px),step=LineHeight(text.Px);
        for(int i=0;i<text.Lines.Count;i++)
        {
            if(text.Slots.Count==i){text.Slots.Add(new());text.Images.Add(new());}
            float top=y+i*step;if(top>clip.W)break;if(top+step<clip.Y||text.Lines[i].Length==0)continue;
            if(renderer.Render(text.Slots[i],text.Lines[i],text.Px,color) is not {} texture)continue;
            var image=text.Images[i];compositor.Use(gl,image,texture);
            compositor.DrawSmooth(gl,framebuffer,width,height,image,new(x-pad,top-pad,x-pad+texture.Width,top-pad+texture.Height),Vector4.One,clip);
        }
    }

    /// <summary>
    /// Next multibox Focus mode: a thumbnail's character name, centred along its top edge over the game. It is sized in
    /// the window's own pixels (<paramref name="density"/> per point), not by the thumbnail's reduced UI scale, so it
    /// stays readable however small the thumbnail is; a name wider than the thumbnail is cut at its edges.
    /// </summary>
    internal void RenderFocusLabel(EnbGlApi gl,int width,int height,double density,string label,float size=24)
    {
        if(label.Length==0||width<=0||height<=0||density<=0||EnbModernText.Renderer is not {} renderer)return;
        owningGl=gl;compositor.Initialize(gl);
        float d=(float)density,px=size*d;
        var text=focusLabel??=new();Wrap(renderer,text,label,float.MaxValue,px);
        float pad=px/2,margin=4*d,top=6*d,lineHeight=LineHeight(px);
        float available=width-2*margin;
        float boxWidth=MathF.Min(text.Widest+2*pad,available),boxHeight=lineHeight+px/3;
        float x=(width-boxWidth)/2;
        compositor.Fill(gl,0,width,height,new(x,top,x+boxWidth,top+boxHeight),0xcd080e16);
        // The player frame's name colour.
        DrawText(gl,0,width,height,renderer,text,x+(boxWidth-MathF.Min(text.Widest,boxWidth-2*pad))/2,top+px/6,new(1,209/255f,89/255f),
            new(x+2*d,top,x+boxWidth-2*d,top+boxHeight));
    }

    internal void Deinitialize(bool contextLost=false)
    {
        if(focusLabel is not null)foreach(var image in focusLabel.Images)compositor.Retire(image);
        compositor.Deinitialize(contextLost?null:owningGl);owningGl=null;
    }
}
