namespace EnbNext.RetailRender;

/// <summary>The DX8 wrapper's dirty mask: which shadow slots EnbDX8ApplyDirtyState 009254A0 has still to send to the
/// device.</summary>
[Flags]
public enum EnbDX8DirtyMask : uint
{
    None = 0,
    World = 1,
    View = 2,
    Light0 = 4 << 0,
    Light1 = 4 << 1,
    Light2 = 4 << 2,
    Light3 = 4 << 3,
    Texture0 = 0x40u << 0,
    Texture1 = 0x40u << 1,
    Texture2 = 0x40u << 2,
    Texture3 = 0x40u << 3,
    Texture4 = 0x40u << 4,
    Texture5 = 0x40u << 5,
    Texture6 = 0x40u << 6,
    Texture7 = 0x40u << 7,
    Material = 0x4000,
    Shader = 0x8000,
    VertexBuffer = 0x10000,
    IndexBuffer = 0x20000,
    WorldIdentity = 0x40000,
    ViewIdentity = 0x80000,
}
