using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Assets;

namespace EnbNext.Rendering.OpenGL;

/// <summary>Context-owned UI uploads and premultiplied GPU composition.</summary>
public sealed unsafe class EnbOpenGlUiCompositor
{
    public sealed class Image
    {
        internal object? Source;
        internal uint Texture;
        // The shown revision the texture holds (a text element rewritten in place moves it).
        internal int Revision;
    }
    // Textures given up where no context is current; deleted at the next draw that has one.
    private readonly List<uint> retired=[];
    private int program,vertices,array,rectangle,pixelRectangle,uvRectangle,clipRectangle,holeRectangle,tint,solid,targetHeight;
    private delegate* unmanaged<int,float,float,float,float,void> uniform4;
    private delegate* unmanaged<int,float,void> uniform1;
    private delegate* unmanaged<uint,void> activeTexture;
    private delegate* unmanaged<uint,uint,void> bindTexture,bindSampler;
    private delegate* unmanaged<int,uint*,void> genTextures,deleteTextures;
    private delegate* unmanaged<uint,uint,int,void> textureParameter;
    private delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void> textureImage;
    private delegate* unmanaged<int,int,int,int,void> blend;
    private uint white;
    public void Initialize(EnbGlApi gl)
    {
        if(program!=0)return;
        bool es=gl.ContextInfo.Version.Type==EnbGlProfileType.OpenGLES;
        string header=es?"#version 300 es\nprecision highp float;\n":"#version 150\n";
        int vs=gl.CreateShader(0x8b31),fs=gl.CreateShader(0x8b30);
        try
        {
            string? error=gl.CompileShaderAndGetError(vs,header+"in vec2 position;uniform vec4 rectangle;uniform vec4 uvRectangle;out vec2 uv;void main(){gl_Position=vec4(mix(rectangle.xy,rectangle.zw,position),0,1);uv=mix(uvRectangle.xy,uvRectangle.zw,position);}");
            if(!string.IsNullOrWhiteSpace(error))throw new InvalidOperationException(error);
            error=gl.CompileShaderAndGetError(fs,header+"uniform sampler2D image;uniform vec4 pixelRectangle;uniform vec4 uvRectangle;uniform vec4 tint;uniform vec4 clipRectangle;uniform vec4 holeRectangle;uniform float targetHeight;uniform int solid;in vec2 uv;out vec4 result;float coverage(vec4 r,vec2 p){vec2 c=clamp(min(p-r.xy,r.zw-p)+vec2(0.5),0.0,1.0);return min(c.x,c.y);}void main(){vec2 p=vec2(gl_FragCoord.x,targetHeight-gl_FragCoord.y);float c=coverage(clipRectangle,p);if(solid==2)c=max(0.0,c-coverage(holeRectangle,p));vec4 sampleColor=texture(image,mix(uvRectangle.xy,uvRectangle.zw,vec2((p.x-pixelRectangle.x)/(pixelRectangle.z-pixelRectangle.x),1.0-(p.y-pixelRectangle.y)/(pixelRectangle.w-pixelRectangle.y))));if(solid==0)sampleColor.rgb*=sampleColor.a;if(solid==1||solid==2)sampleColor=vec4(1);result=sampleColor*tint*c;}");
            if(!string.IsNullOrWhiteSpace(error))throw new InvalidOperationException(error);
            program=gl.CreateProgram();gl.AttachShader(program,vs);gl.AttachShader(program,fs);gl.BindAttribLocationString(program,0,"position");
            error=gl.LinkProgramAndGetError(program);if(!string.IsNullOrWhiteSpace(error))throw new InvalidOperationException(error);
            rectangle=gl.GetUniformLocationString(program,"rectangle");pixelRectangle=gl.GetUniformLocationString(program,"pixelRectangle");uvRectangle=gl.GetUniformLocationString(program,"uvRectangle");clipRectangle=gl.GetUniformLocationString(program,"clipRectangle");holeRectangle=gl.GetUniformLocationString(program,"holeRectangle");tint=gl.GetUniformLocationString(program,"tint");solid=gl.GetUniformLocationString(program,"solid");targetHeight=gl.GetUniformLocationString(program,"targetHeight");
            uniform4=(delegate* unmanaged<int,float,float,float,float,void>)gl.GetProcAddress("glUniform4f");uniform1=(delegate* unmanaged<int,float,void>)gl.GetProcAddress("glUniform1f");
            activeTexture=(delegate* unmanaged<uint,void>)gl.GetProcAddress("glActiveTexture");bindTexture=(delegate* unmanaged<uint,uint,void>)gl.GetProcAddress("glBindTexture");bindSampler=(delegate* unmanaged<uint,uint,void>)gl.GetProcAddress("glBindSampler");
            genTextures=(delegate* unmanaged<int,uint*,void>)gl.GetProcAddress("glGenTextures");deleteTextures=(delegate* unmanaged<int,uint*,void>)gl.GetProcAddress("glDeleteTextures");
            textureParameter=(delegate* unmanaged<uint,uint,int,void>)gl.GetProcAddress("glTexParameteri");textureImage=(delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.GetProcAddress("glTexImage2D");blend=(delegate* unmanaged<int,int,int,int,void>)gl.GetProcAddress("glBlendFuncSeparate");
            array=gl.GenVertexArray();gl.BindVertexArray(array);vertices=gl.GenBuffer();gl.BindBuffer(0x8892,vertices);
            ReadOnlySpan<float> points=[0,0,1,0,0,1,1,1];fixed(float* data=points)gl.BufferData(0x8892,(nint)(points.Length*sizeof(float)),(nint)data,0x88e4);
            gl.VertexAttribPointer(0,2,0x1406,0,8,0);gl.EnableVertexAttribArray(0);gl.BindVertexArray(0);gl.BindBuffer(0x8892,0);
            white=Upload(1,1,[255,255,255,255]);
        }
        catch{Deinitialize(gl);throw;}
        finally{gl.DeleteShader(vs);gl.DeleteShader(fs);}
    }
    private uint Upload(int width,int height,ReadOnlySpan<byte> rgba,uint into=0)
    {
        uint texture=into;if(texture==0)genTextures(1,&texture);activeTexture(0x84c0);bindTexture(0x0de1,texture);bindSampler(0,0);
        textureParameter(0x0de1,0x2801,0x2601);textureParameter(0x0de1,0x2800,0x2601);textureParameter(0x0de1,0x2802,0x812f);textureParameter(0x0de1,0x2803,0x812f);
        fixed(byte* data=rgba)textureImage(0x0de1,0,0x8058,width,height,0,0x1908,0x1401,data);
        return texture;
    }
    // Images showing the same texture share its one device texture, counted by users; it goes when its last image
    // releases or retires it. A surface written again in place (a text element's texture) is uploaded again into its
    // one device texture; the other images showing it see the new revision there and upload nothing.
    private readonly Dictionary<EnbTextureImage,(uint Texture,int Users,int Revision)> shared=new(ReferenceEqualityComparer.Instance);
    public void Use(EnbGlApi gl,Image image,EnbTextureImage texture)
    {
        Initialize(gl);
        if(ReferenceEquals(image.Source,texture))
        {
            if(image.Revision==texture.Revision)return;
            bool current;lock(retired)current=shared.TryGetValue(texture,out var entry)&&entry.Texture==image.Texture&&entry.Revision==texture.Revision;
            if(!current)
            {
                UploadTexture(texture,image.Texture);
                lock(retired)if(shared.TryGetValue(texture,out var entry)&&entry.Texture==image.Texture)shared[texture]=(entry.Texture,entry.Users,texture.Revision);
            }
            image.Revision=texture.Revision;return;
        }
        Release(gl,image);
        lock(retired)
            if(shared.TryGetValue(texture,out var kept)&&kept.Revision==texture.Revision)
            {shared[texture]=(kept.Texture,kept.Users+1,kept.Revision);image.Texture=kept.Texture;image.Source=texture;image.Revision=texture.Revision;return;}
            else if(shared.ContainsKey(texture))
            {
                // Shown before at an older revision: take its texture and write the new picture into it.
                shared[texture]=(kept.Texture,kept.Users+1,texture.Revision);image.Texture=kept.Texture;image.Source=texture;image.Revision=texture.Revision;
                UploadTexture(texture,kept.Texture);return;
            }
        image.Texture=UploadTexture(texture,0);image.Source=texture;image.Revision=texture.Revision;
        lock(retired)shared[texture]=(image.Texture,1,texture.Revision);
    }
    // Straight-alpha RGBA texels as the texture holds them; filtering precedes shader premultiplication (as Skia draws an
    // unpremultiplied image). A compressed file texture is decoded for the upload without keeping the decode.
    private uint UploadTexture(EnbTextureImage texture,uint into)
        =>Upload(texture.Width,texture.Height,MemoryMarshal.AsBytes(texture.MipLevels[0].PixelsWithoutKeeping().Span),into);
    /// <summary>Gives an image's texture up without a current context; it is deleted with the next draw.</summary>
    public void Retire(Image image)
    {
        uint texture=image.Texture;var source=image.Source;image.Texture=0;image.Source=null;
        if(texture!=0)lock(retired)if(!StillShared(source,texture))retired.Add(texture);
    }
    private void DeleteRetired()
    {
        lock(retired)
        {
            for(int i=0;i<retired.Count;i++){uint texture=retired[i];deleteTextures(1,&texture);}
            retired.Clear();
        }
    }
    /// <summary>Draws an image with its edges covered by the fraction of each pixel they cover, as an antialiased
    /// image draw does; <paramref name="color"/> is the premultiplied tint and opacity.</summary>
    public void DrawSmooth(EnbGlApi gl,int framebuffer,int width,int height,Image image,Vector4 bounds,Vector4 color,Vector4 clip)
        =>DrawTexture(gl,framebuffer,width,height,image.Texture,bounds,new(0,1,1,0),color,clip,0,default,smooth:true);
    public void Release(EnbGlApi? gl,Image image)
    {
        uint texture=image.Texture;var source=image.Source;image.Texture=0;image.Source=null;
        if(texture==0)return;
        bool kept;lock(retired)kept=StillShared(source,texture);
        if(gl is not null&&!kept)deleteTextures(1,&texture);
    }
    // Drops one user of a shared shown texture; true while other images still show it.
    private bool StillShared(object? source,uint texture)
    {
        if(source is not EnbTextureImage shown||!shared.TryGetValue(shown,out var entry)||entry.Texture!=texture)return false;
        if(entry.Users>1){shared[shown]=(texture,entry.Users-1,entry.Revision);return true;}
        shared.Remove(shown);return false;
    }
    /// <summary>Draws a texture another owner made and keeps (a web page's: premultiplied, top row first) as it is.</summary>
    public void DrawPremultiplied(EnbGlApi gl,int framebuffer,int width,int height,uint texture,Vector4 bounds,Vector4 clip)
        =>DrawTexture(gl,framebuffer,width,height,texture,bounds,new(0,1,1,0),Vector4.One,clip,3,default);
    public void Fill(EnbGlApi gl,int framebuffer,int width,int height,Vector4 bounds,uint argb,Vector4? hole=null)
    {
        Initialize(gl);uint alpha=argb>>24;float a=alpha/255f;
        float Premultiply(uint channel)=>((channel*alpha+127)/255)/255f;
        DrawTexture(gl,framebuffer,width,height,white,bounds,new(0,1,1,0),new(Premultiply((argb>>16)&255),Premultiply((argb>>8)&255),Premultiply(argb&255),a),bounds,hole.HasValue?2:1,hole??default);
    }
    private void DrawTexture(EnbGlApi gl,int framebuffer,int width,int height,uint texture,Vector4 bounds,Vector4 uv,Vector4 color,Vector4 clip,int mode,Vector4 hole,bool behind=false,bool smooth=false)
    {
        if(bounds.Z<=bounds.X||bounds.W<=bounds.Y||color.W<=0)return;Initialize(gl);
        if(retired.Count!=0)DeleteRetired();
        if(mode!=0)bounds=new(MathF.Floor(bounds.X),MathF.Floor(bounds.Y),MathF.Ceiling(bounds.Z),MathF.Ceiling(bounds.W));
        var quad=bounds;
        if(smooth)
        {
            // Every pixel the image touches is drawn; the clip coverage gives its edge pixels their part.
            quad=new(MathF.Floor(bounds.X),MathF.Floor(bounds.Y),MathF.Ceiling(bounds.Z),MathF.Ceiling(bounds.W));
            clip=new(MathF.Max(clip.X,bounds.X),MathF.Max(clip.Y,bounds.Y),MathF.Min(clip.Z,bounds.Z),MathF.Min(clip.W,bounds.W));
            if(clip.Z<=clip.X||clip.W<=clip.Y)return;
        }
        gl.BindFramebuffer(0x8d40,framebuffer);gl.Viewport(0,0,width,height);gl.Disable(0x0b71);gl.DepthMask(0);gl.Disable(0x0b44);gl.Disable(0x0c11);gl.UseProgram(program);gl.BindVertexArray(array);
        uniform4(pixelRectangle,bounds.X,bounds.Y,bounds.Z,bounds.W);uniform4(rectangle,quad.X*2/width-1,1-quad.W*2/height,quad.Z*2/width-1,1-quad.Y*2/height);uniform4(uvRectangle,uv.X,uv.Y,uv.Z,uv.W);uniform4(tint,color.X,color.Y,color.Z,color.W);uniform4(clipRectangle,clip.X,clip.Y,clip.Z,clip.W);uniform4(holeRectangle,hole.X,hole.Y,hole.Z,hole.W);uniform1(targetHeight,height);gl.Uniform1i(solid,mode);
        activeTexture(0x84c0);bindSampler(0,0);bindTexture(0x0de1,texture);gl.Enable(0x0be2);if(behind)blend(0x0305,1,0x0305,1);else blend(1,0x0303,1,0x0303);gl.DrawArrays(5,0,4);gl.Disable(0x0be2);gl.BindVertexArray(0);gl.UseProgram(0);gl.DepthMask(1);
    }
    public void Deinitialize(EnbGlApi? gl)
    {
        if(gl is not null&&program!=0)DeleteRetired();else lock(retired)retired.Clear();
        if(gl is not null){if(white!=0){uint texture=white;deleteTextures(1,&texture);}if(array!=0)gl.DeleteVertexArray(array);if(vertices!=0)gl.DeleteBuffer(vertices);if(program!=0)gl.DeleteProgram(program);}
        white=0;array=vertices=program=0;
        lock(retired)shared.Clear();
    }
}
