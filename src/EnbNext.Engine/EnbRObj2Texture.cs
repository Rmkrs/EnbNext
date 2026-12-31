using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>RObj2Texture (0x2C; vtable 00AEA8A4, whose only slot is the destructor): the icon scene the star map's
/// StarMapObjectPresentationInitializeGraphics 007BEF50 builds on its stack to draw a model into a texture. +4 the
/// orthographic byte, +8 the texture format, +0xC / +0x10 the horizontal margins, +0x14 / +0x18 the vertical margins,
/// +0x1C / +0x20 the size, +0x24 the camera, +0x28 the light. A stack object in retail, so a struct here; the camera and
/// the light are heap objects with their reference counts.</summary>
public struct EnbRObj2Texture
{
    /// <summary>+4: 1 after the constructor; the pass 00497700 sets the camera up orthographic while it is set.</summary>
    public bool Orthographic;
    /// <summary>+8: the texture format, 2 after the constructor (007BEF50 writes 4 before the pass); the pass 00497700
    /// converts the copied surface to it (009689A0) unless it is 2.</summary>
    public int Format;
    /// <summary>+0xC (the second argument's first dword).</summary>
    public int MarginLeft;
    /// <summary>+0x10 (the second argument's second dword).</summary>
    public int MarginRight;
    /// <summary>+0x14 (the third argument's first dword).</summary>
    public int MarginTop;
    /// <summary>+0x18 (the third argument's second dword).</summary>
    public int MarginBottom;
    /// <summary>+0x1C (the first argument's first dword).</summary>
    public int Width;
    /// <summary>+0x20 (the first argument's second dword).</summary>
    public int Height;
    /// <summary>+0x24: the camera (AllocateMemory(900), CameraCtor 00943B70).</summary>
    public EnbCameraClass? Camera;
    /// <summary>+0x28: the light (AllocateMemory(0xE8), 00953600(0)).</summary>
    public EnbLightClass? Light;

    /// <summary>004973E0(size, horizontal, vertical) (thiscall, RET 0xC), in its order: +4 = 1, +8 = 2, the margins
    /// and the size copied as dwords, +0x24 / +0x28 = 0. The camera: a new CameraClass; clip planes 0.2f (0x3E4CCCCD)
    /// / 500.0f (0x43FA0000) (00945930); field of view 1.5707964f both ways (009447A0); the viewport read off the raw
    /// (004974A0..004974E9; each FILD exact, each FDIV / FSUBR rounded once to 24 bits): +0x9C = 1.0f (00AE7240) -
    /// FILD +0x18 / (float)FILD +0x20, +0x98 = 1.0f - FILD +0x10 / (float)FILD +0x1C, +0x90 = FILD +0xC / that width,
    /// +0x94 = FILD +0x14 / that height; +0xC4 = 0. The light: a new LightClass(0); +0x98 = 1.0f; Set_Force_Visible
    /// vt+0x194(1); +0xC8 / +0xCC = 1e6f (0x49742400); ambient +0x9C..+0xA4 = 0.3f (0x3E99999A); specular +0xB4..+0xBC
    /// = 1.0f; diffuse +0xA8..+0xB0 = 1.0f; Set_Transform vt+0x50 of the identity 00BF9330 (its static initializer
    /// 008C2000).</summary>
    public void Construct(int width, int height, int marginLeft, int marginRight, int marginTop, int marginBottom)
    {
        Orthographic = true;
        Format = 2;
        MarginLeft = marginLeft;
        MarginRight = marginRight;
        MarginTop = marginTop;
        MarginBottom = marginBottom;
        Width = width;
        Height = height;
        Camera = null;
        Light = null;
        var camera = new EnbCameraClass();
        Camera = camera;
        camera.SetClipPlanes(0.2f, 500f);
        Camera.SetFieldOfView(1.5707964f, 1.5707964f);
        float h = Height;
        float maxY = 1.0f - MarginBottom / h;
        float w = Width;
        float maxX = 1.0f - MarginRight / w;
        float minX = MarginLeft / w;
        float minY = MarginTop / h;
        camera.ViewportMin = new System.Numerics.Vector2(minX, minY);
        camera.ViewportMax = new System.Numerics.Vector2(maxX, maxY);
        camera.ProjectionValid = false;
        var light = new EnbLightClass(0);
        Light = light;
        light.Intensity = 1.0f;
        Light.SetForceVisible(true);
        Light.AttenuationStart = 1e6f;
        Light.AttenuationEnd = 1e6f;
        Light.Ambient = new System.Numerics.Vector3(0.3f, 0.3f, 0.3f);
        Light.Specular = new System.Numerics.Vector3(1.0f, 1.0f, 1.0f);
        Light.Diffuse = new System.Numerics.Vector3(1.0f, 1.0f, 1.0f);
        Light.SetTransform(EnbMatrix3D.Identity);
    }

    /// <summary>RObj2Texture::Render_TextureMap 00497700(robj, sphere or null) (thiscall, RET 8; the
    /// decompile being garbled), in its order. The profiler scope (00C40488, 009EA930 / 009EAA50) is not ported, as
    /// everywhere else. (1) The LOD (vt+0x124) kept and set to vt+0x128 - 1 (vt+0x120); Is_Hidden (vt+0x180) kept and
    /// Set_Hidden (vt+0x184(0)). (2) The sphere: the argument, else the model's bounding sphere (vt+0xF0), copied. (3) The
    /// camera's +0xC4 = 0. Orthographic (+4): +0x8C = 1 and CameraSetProjectionBounds 00944750((-r, -r), (r, r)) (-r by
    /// FCHS); else +0x8C = 0 and the field of view 1.5707964f both ways (009447A0). (4) The camera's Set_Transform
    /// (vt+0x50) of the identity rows with the translation (0 + cx, 0 + cy, r + cz) (FADD of a 0.0f stack slot,
    /// 004978A8..004978CC); the light's Set_Transform of that matrix with h = r * 0.5f (00AE7930): each row's translation
    /// (m0 * h + m3) + m1 * h (004978D8..004979C8). (5) zf = r * 10.0f (00AEA8A8); when |camera +0xB8 - zf| (FSUB, FABS,
    /// each a float) is above the double 1e-4 (00AE7850; FCOMP, TEST AH,0x41 clear) the clip planes 00945930(r * 0.01f
    /// (00AE72F8), zf). (6) A new SimpleScene (0x98, 009659B0); a new proxy (0xC4, 0047FA70(0)); the model's
    /// Validate_Transform (vt+0x4C); the proxy's Set_Transform (vt+0x50) of the model's +0x1C; SetWrapped 0047FF70(model);
    /// the scene's Add_Render_Object (vt+0xC) of the proxy, then of the light; its ambient (vt+0x1C) 0.2f (0x3E4CCCCD)
    /// each. (7) 00918260(+0x1C, +0x20) gives fx / fy; the camera's viewport becomes (min.x * fx, min.y * fy, max.x * fx,
    /// max.y * fy) and +0xC4 = 0. (8) WW3DBeginRender 00917AC0(1, 1, black, 0); WW3DRenderScene 00917C80(scene, camera, 0,
    /// 0, zero); WW3DEndRender 00918120(0). Then the viewport written back: retail reads the four floats from the camera's
    /// own +0x90..+0x9C (EDI still points there, 00497BB9..00497BDE), so it stays the scaled one, and +0xC4 = 0. The
    /// scene, then the proxy released (reference - 1, vt+0 at zero); the LOD (vt+0x120) and the hidden state (vt+0x184)
    /// restored. (9) The back buffer 00926720(0); its description (0094D720); a +0x1C x +0x20 SurfaceClass (0094D590) in
    /// its format; the device's CopyRects (vt+0x70) of (0, 0, +0x1C, +0x20) from it, one rect, no points, EnbDX8CallCount
    /// + 1; a format-2 SurfaceClass of that size copied from that one (0094DD30(0, 0, 0, 0, w, h)); locked (0094D780): for
    /// each of the h rows and w pixels the alpha byte (+3) = 0 when the three colour bytes are all 0, else 0xFF; the rows
    /// advanced by the pitch; unlocked (0094D7E0). A TextureClass over it (0x6C, 0094B5B0(surface, 0)); the back buffer,
    /// the copy and the format-2 surface released. With a texture and a format (+8) other than 2: its level 0 (0094BB50),
    /// the texture released, a w x h SurfaceClass in 009689A0(+8, 0) copied from the level (0094DD30), a TextureClass over
    /// it (0094B5B0(surface, 0)), the level and the surface released. With a texture: +0x64 = +0x68 = 1 (clamp),
    /// 0094CA20(0). The texture returned (null when the first one was not made).</summary>
    public readonly EnbTextureClass? RenderTextureMap(EnbRenderObjClass robj, EnbSphereClass? sphereArgument)
    {
        int lod = robj.GetLodLevel();
        robj.SetLodLevel(robj.GetLodCount() - 1);
        bool hidden = robj.IsHidden();
        robj.SetHidden(false);
        EnbSphereClass sphere = sphereArgument ?? robj.GetBoundingSphere();
        float cx = sphere.Center.X, cy = sphere.Center.Y, cz = sphere.Center.Z, r = sphere.Radius;
        var camera = Camera!;
        camera.ProjectionValid = false;
        if (Orthographic)
        {
            float minusR = -r;
            camera.ProjectionType = 1;
            camera.SetProjectionBounds(new Vector2(minusR, minusR), new Vector2(r, r));
        }
        else
        {
            camera.ProjectionType = 0;
            camera.SetFieldOfView(1.5707964f, 1.5707964f);
        }
        float zero = 0f;
        var view = new EnbMatrix3D
        {
            M11 = 1f, M12 = 0f, M13 = 0f, M14 = zero + cx,
            M21 = 0f, M22 = 1f, M23 = 0f, M24 = zero + cy,
            M31 = 0f, M32 = 0f, M33 = 1f, M34 = r + cz,
        };
        camera.SetTransform(view);
        float h = r * 0.5f;
        var lit = view;
        lit.M14 = view.M11 * h + view.M14;
        lit.M24 = view.M21 * h + view.M24;
        lit.M34 = view.M31 * h + view.M34;
        lit.M14 = view.M12 * h + lit.M14;
        lit.M24 = view.M22 * h + lit.M24;
        lit.M34 = view.M32 * h + lit.M34;
        Light!.SetTransform(lit);
        float zf = r * 10.0f;
        float zfarDelta = MathF.Abs(camera.ZFar - zf);
        if (zfarDelta > 1e-4) camera.SetClipPlanes(r * 0.01f, zf);
        var scene = new EnbSimpleSceneClass();
        var proxy = new EnbProxyRenderObj(false);
        robj.ValidateTransform();
        proxy.SetTransform(robj.Transform);
        proxy.SetWrapped(robj);
        scene.AddRenderObject(proxy);
        scene.AddRenderObject(Light);
        scene.SetAmbient(new Vector3(0.2f, 0.2f, 0.2f));
        var dx8 = EnbWW3D.MeshRenderer!.Dx8;
        EnbWW3D.ResolutionFractions(dx8, Width, Height, out float fx, out float fy);
        var min = camera.ViewportMin;
        var max = camera.ViewportMax;
        camera.ViewportMin = new Vector2(min.X * fx, min.Y * fy);
        camera.ViewportMax = new Vector2(max.X * fx, max.Y * fy);
        camera.ProjectionValid = false;
        EnbWW3D.BeginRender(true, true, Vector3.Zero, null);
        EnbWW3D.RenderScene(scene, camera, false, false, Vector3.Zero);
        EnbWW3D.EndRender(false);
        // 00497BB9..00497BDE: the "restore" reads the camera's own (already scaled) viewport back into it.
        var scaledMin = camera.ViewportMin;
        var scaledMax = camera.ViewportMax;
        camera.ViewportMin = scaledMin;
        camera.ViewportMax = scaledMax;
        camera.ProjectionValid = false;
        scene.ReleaseRef();
        proxy.ReleaseRef();
        robj.SetLodLevel(lod);
        robj.SetHidden(hidden);
        var backBuffer = dx8.GetBackBuffer(0);
        var description = backBuffer.GetDescription();
        var copy = EnbSurfaceClass.Create(dx8, Width, Height, description.Format);
        dx8.CopyRects(backBuffer.D3DSurface!, new EnbD3DXRect(0, 0, Width, Height), copy.D3DSurface!, 0, 0);
        var argb = EnbSurfaceClass.Create(dx8, Width, Height, 2);
        argb.Copy(dx8, 0, 0, 0, 0, Width, Height, copy);
        var bits = argb.Lock(out int pitch).Span;
        int row = 0;
        if (Height > 0)
        {
            for (int rows = Height; rows != 0; rows--)
            {
                if (Width > 0)
                {
                    int at = row + 3;
                    for (int n = Width; n != 0; n--)
                    {
                        bits[at] = bits[at - 3] == 0 && bits[at - 2] == 0 && bits[at - 1] == 0 ? (byte)0 : (byte)0xFF;
                        at += 4;
                    }
                }
                row += pitch;
            }
        }
        argb.Unlock();
        var texture = EnbTextureClass.CreateFromSurface(dx8, argb, 0);
        var result = texture;
        backBuffer.ReleaseRef();
        copy.ReleaseRef();
        argb.ReleaseRef();
        if (Format != 2)
        {
            var level = texture.GetSurfaceLevel(0);
            texture.ReleaseRef();
            int format = dx8.ChooseTextureFormat(Format, false);
            var converted = EnbSurfaceClass.Create(dx8, Width, Height, format);
            converted.Copy(dx8, 0, 0, 0, 0, Width, Height, level);
            result = EnbTextureClass.CreateFromSurface(dx8, converted, 0);
            level.ReleaseRef();
            converted.ReleaseRef();
        }
        result.AddressU = 1;
        result.AddressV = 1;
        result.SetMipFilter(0);
        return result;
    }

    /// <summary>004976B0 (fastcall): the vtable 00AEA8A4 written back; the light (+0x28) released when set (reference
    /// -1, vt+0 at zero) and +0x28 = 0; then the camera (+0x24) the same way and +0x24 = 0.</summary>
    public void Destruct()
    {
        if (Light is { } light) light.ReleaseRef();
        Light = null;
        if (Camera is { } camera) camera.ReleaseRef();
        Camera = null;
    }
}
