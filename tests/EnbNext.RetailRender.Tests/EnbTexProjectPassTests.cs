using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The projector pass's matrix mapper (vtable 00B12EAC): Apply 0097FA50, the matrix 00980960, Clone 0097F6A0.
[Collection("RetailRenderStatics")]
public sealed class EnbTexProjectPassTests
{
    private static readonly Matrix4x4 Vsp = new(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16);

    private static (EnbDX8Wrapper, RecordingDX8Device) Dx8()
    {
        var device = new RecordingDX8Device();
        return (new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }, device);
    }

    [Fact]
    public void TheOrthographicTypeSetsTheViewSpaceProjectionWithCameraSpacePositions()
    {
        var (dx8, device) = Dx8();
        var mapper = new EnbMatrixMapperClass(1) { ViewSpaceProjection = Vsp, Type = 0 };
        Assert.Equal(Vsp, mapper.ComputeTextureMatrix(dx8));
        mapper.Apply(dx8, 5);
        Assert.Contains("SetTransform 11", device.Calls);
        Assert.Equal(Matrix4x4.Transpose(Vsp), device.Transforms[^1]);
        Assert.Contains("SetTextureStageState 1 B 20000", device.Calls);
        Assert.Contains("SetTextureStageState 1 18 2", device.Calls);
        Assert.DoesNotContain("SetTextureStageState 1 B 5", device.Calls);
    }

    // The slots retail leaves unset (004012CB) are 0f; they reach only unused output columns.
    [Theory]
    [InlineData(1, 0x20000, 0x103)]
    [InlineData(2, 0x20000, 2)]
    [InlineData(3, 0x10000, 2)]
    public void TheTypesWithUnsetRowsUseZeroThere(int type, int tci, int ttf)
    {
        var (dx8, device) = Dx8();
        var dir = new Vector3(0.25f, 0.5f, 0.75f);
        var mapper = new EnbMatrixMapperClass(0) { ViewSpaceProjection = Vsp, Type = type, GradientUCoord = 0.375f, ViewSpaceDirection = dir };
        mapper.Apply(dx8, 0);
        var expected = type switch
        {
            1 => new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 8, 13, 14, 15, 16, 0, 0, 0, 0),
            2 => new Matrix4x4(0, 0, 0, 0.375f, 9, 10, 11, 12, 0, 0, 0, 0, 0, 0, 0, 0),
            _ => new Matrix4x4(0, 0, 0, 0.375f, dir.X, dir.Y, dir.Z, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        };
        Assert.Equal(Matrix4x4.Transpose(expected), device.Transforms[^1]);
        Assert.Contains($"SetTextureStageState 0 B {tci:X}", device.Calls);
        Assert.Contains($"SetTextureStageState 0 18 {ttf:X}", device.Calls);
    }

    [Fact]
    public void AnOtherTypeDoesNothingAndCloneReturnsNull()
    {
        var (dx8, device) = Dx8();
        var mapper = new EnbMatrixMapperClass(0) { Type = 7 };
        mapper.Apply(dx8, 0);
        Assert.Empty(device.Calls);
        Assert.Null(mapper.Clone());
        Assert.False(mapper.IsTimeVariant());
        Assert.Equal(0, mapper.GetMapperId());
    }

    [Fact]
    public void TheProjectorsPassCarriesItsMapperAndBox()
    {
        var projector = new EnbTexProjectClass();
        var pass = projector.PeekMaterialPass()!;
        Assert.Same(projector.ProjectionBox, pass.Projector);
        Assert.Equal(0, projector.Mapper!.Type);
    }
}
