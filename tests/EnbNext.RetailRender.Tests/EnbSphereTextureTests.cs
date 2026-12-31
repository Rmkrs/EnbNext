using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbSphereTextureTests : IDisposable
{
    private readonly bool _savedInit = EnbBoxRenderObjClass.DrawInitialized;

    public EnbSphereTextureTests() => EnbBoxRenderObjClass.DrawInitialized = true;

    public void Dispose() => EnbBoxRenderObjClass.DrawInitialized = _savedInit;

    private static EnbW3dBox Bytes(bool oriented, Vector3 center, Vector3 extent)
    {
        var bytes = new byte[0x44];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), oriented ? 0x11u : 0x10u);
        void V(int at, Vector3 v)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at), v.X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 4), v.Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 8), v.Z);
        }
        V(0x2C, center);
        V(0x38, extent);
        return new EnbW3dBox(bytes);
    }

    private static EnbMatrix3D Rotated(Vector3 at)
    {
        var m = EnbMatrix3D.Identity;
        m.M11 = 0f; m.M12 = -1f; m.M21 = 1f; m.M22 = 0f;
        m.M14 = at.X; m.M24 = at.Y; m.M34 = at.Z;
        return m;
    }

    [Fact]
    public void A_sphere_that_goes_gives_its_texture_back()
    {
        var texture = TestTextures.Make();
        var sphere = new EnbSphereRenderObjClass(new EnbW3dSphereHeader { Name = "S", Extent = Vector3.One, TextureName = "" }) { Texture = texture };
        texture.AddRef();
        var clone = sphere.Clone();
        Assert.Equal(3, texture.RefCount);
        sphere.ReleaseRef();
        clone.ReleaseRef();
        Assert.Equal(1, texture.RefCount);
    }
}
