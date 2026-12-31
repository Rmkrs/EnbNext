using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The interface element render object 00976320 (EnbInterfaceElementRenderObj): constructor, copy 00976590,
/// reset 0067E9A0, the sort level / material info helpers and Render 00975E30 through the model's Render
/// 00975480.</summary>
// The dynamic buffers, the asset manager and the static-sort globals are process globals, as in retail.
[Collection("RetailRenderStatics")]
public sealed class EnbInterfaceElementTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbStaticSortListClass? _savedList = EnbWW3D.StaticSortList;
    private readonly bool _savedAdmission = EnbWW3D.StaticSortAdmissionEnabled;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbInterfaceElementTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.GpuCapacity = 5000;
        EnbDynamicIBAccess.GpuCursor = 0;
        EnbDynamicIBAccess.GpuInUse = false;
        EnbDynamicIBAccess.StagingBuffer = null;
        EnbDynamicIBAccess.StagingCapacity = 0;
        EnbDynamicIBAccess.StagingCursor = 0;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbWW3D.StaticSortAdmissionEnabled = false;
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbWW3D.StaticSortList = _savedList;
        EnbWW3D.StaticSortAdmissionEnabled = _savedAdmission;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.StagingBuffer = null;
    }

    private static EnbInterfaceElementRenderObj Built()
    {
        var element = new EnbInterfaceElementRenderObj(4, 6);
        var model = element.Model!;
        for (int i = 0; i < 6; i++) model.Positions![i] = new Vector3(i * 0.1f, i * 0.2f, 0f);
        ushort[] tris = [0, 1, 2, 3, 4, 5];
        tris.CopyTo(model.PolygonIndices.Span);
        model.DynamicPolygonCount = 2;
        model.DynamicVertexCount = 6;
        model.Material!.PassCount = 1;
        element.NumPolys = 2;
        element.Transform = EnbMatrix3D.Identity;
        element.Transform.M14 = 1f;
        element.Transform.M24 = 2f;
        element.Transform.M34 = -10f;
        return element;
    }

    private string[] Draws() => _device.Calls.Where(call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).ToArray();

    [Fact]
    public void TheConstructorEmptiesTheSlotsAndWhitensTheColours()
    {
        var element = new EnbInterfaceElementRenderObj(4, 6);
        Assert.Equal([-1, -1, -1, -1], element.SlotIds90.ToArray());
        Assert.Equal([-1, -1, -1, -1], element.SlotIdsA4.ToArray());
        Assert.Equal(new byte[4], element.SlotBytesA0.ToArray());
        Assert.Equal(new byte[4], element.SlotBytesB4.ToArray());
        Assert.Equal([Vector4.One, Vector4.One], element.Colours.ToArray());
        Assert.Equal(new byte[4], element.ColourFlags.ToArray());
        Assert.Equal(0, element.NumPolys);
        Assert.Equal(0, element.GetStaticSortLevel());
        Assert.Equal(4, element.Model!.PolygonCount);
        Assert.Equal(6, element.Model.VertexCount);
        Assert.Equal(9, element.GetClassId());
    }

    [Fact]
    public void TheCopyCarriesEveryFieldAndCopiesTheModel()
    {
        var source = Built();
        source.SlotIds90[1] = 7;
        source.SlotIdsA4[2] = 9;
        source.SlotBytesA0[3] = 1;
        source.SlotBytesB4[0] = 2;
        source.Colours[1] = new Vector4(0.5f, 0.25f, 0.125f, 0.75f);
        source.ColourFlags[1] = 1;
        source.ColourFlags[3] = 4;
        source.FieldE0 = 3;
        source.FieldE4 = 4;
        source.FieldE8 = 5;
        source.FieldEC = 6;
        source.SetStaticSortLevel(-2);
        var copy = (EnbInterfaceElementRenderObj)source.Clone();
        Assert.Equal(source.SlotIds90.ToArray(), copy.SlotIds90.ToArray());
        Assert.Equal(source.SlotIdsA4.ToArray(), copy.SlotIdsA4.ToArray());
        Assert.Equal(source.SlotBytesA0.ToArray(), copy.SlotBytesA0.ToArray());
        Assert.Equal(source.SlotBytesB4.ToArray(), copy.SlotBytesB4.ToArray());
        Assert.Equal(source.Colours.ToArray(), copy.Colours.ToArray());
        Assert.Equal(source.ColourFlags.ToArray(), copy.ColourFlags.ToArray());
        Assert.Equal(2, copy.NumPolys);
        Assert.Equal((3, 4, 5, 6), (copy.FieldE0, copy.FieldE4, copy.FieldE8, copy.FieldEC));
        Assert.Equal(-2, copy.GetStaticSortLevel());
        Assert.Equal(source.Transform.M34, copy.Transform.M34);
        Assert.True(source.Model != copy.Model);
        Assert.Equal(2, copy.Model!.DynamicPolygonCount);
        Assert.Equal(6, copy.Model.DynamicVertexCount);
        Assert.True(source.Model!.MaterialInfo != copy.Model.MaterialInfo);
    }

    [Fact]
    public void TheResetEmptiesTheCountsAndTheIdSlotsButKeepsTheSecondBytes()
    {
        var element = Built();
        element.Model!.Bits |= (EnbMeshModelBits)0x10;
        element.FieldE0 = 3;
        element.SlotIds90[0] = 1;
        element.SlotIdsA4[3] = 2;
        element.SlotBytesA0[2] = 1;
        element.SlotBytesB4[1] = 5;
        element.ResetElement();
        var model = element.Model!;
        // The Bits 1 | 2 | 4 written first are wiped by the geometry reset inside 00975400 (+0x18 = 0), as in retail.
        Assert.Equal(0u, (uint)model.Bits & 0x17u);
        Assert.Equal(0, model.DynamicPolygonCount);
        Assert.Equal(0, model.DynamicVertexCount);
        Assert.Equal(4, model.PolygonCount);
        Assert.Equal(0, element.NumPolys);
        Assert.Equal(0, element.FieldE0);
        Assert.Equal([-1, -1, -1, -1], element.SlotIds90.ToArray());
        Assert.Equal([-1, -1, -1, -1], element.SlotIdsA4.ToArray());
        Assert.Equal(new byte[4], element.SlotBytesA0.ToArray());
        Assert.Equal(5, element.SlotBytesB4[1]);
    }

    [Fact]
    public void ANonZeroSortLevelClearsTheModelsSortingBit()
    {
        var element = new EnbInterfaceElementRenderObj(1, 3);
        element.Model!.Bits |= (EnbMeshModelBits)0x10;
        element.SetStaticSortLevel(0);
        Assert.NotEqual(0u, (uint)element.Model.Bits & 0x10u);
        element.SetStaticSortLevel(0x105);
        Assert.Equal(5, element.GetStaticSortLevel());
        Assert.Equal(0u, (uint)element.Model.Bits & 0x10u);
    }

    [Fact]
    public void TheMaterialInfoIsSwappedAndHandedOutWithAReference()
    {
        var element = new EnbInterfaceElementRenderObj(1, 3);
        var old = element.Model!.MaterialInfo!;
        old.AddRef();
        int oldCount = old.RefCount;
        var info = new EnbMaterialInfoClass();
        element.SetMaterialInfo(info);
        Assert.Equal(oldCount - 1, old.RefCount);
        Assert.True(info == element.Model.MaterialInfo);
        Assert.Equal(2, info.RefCount);
        Assert.True(info == element.GetMaterialInfo());
        Assert.Equal(3, info.RefCount);
    }

    [Fact]
    public void TheObjectBoundsComeFromTheModelOverTheCountsInUse()
    {
        var element = Built();
        element.Model!.Positions![5] = new Vector3(100f, 100f, 100f);
        element.Model.DynamicVertexCount = 5;
        var sphere = new EnbSphereClass();
        element.GetObjectSphere(ref sphere);
        Assert.Equal(new Vector3(0.4f, 0.8f, 0f), element.Model.BoxMax);
        Assert.Equal(element.Model.SphereRadius, sphere.Radius);
        var box = new EnbAABoxClass();
        element.GetObjectBox(ref box);
        Assert.Equal(new Vector3(0.2f, 0.4f, 0f), box.Center);
    }

    [Fact]
    public void AHiddenOrEmptyElementDrawsNothing()
    {
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        var element = Built();
        element.NumPolys = 0;
        element.Render(ref info);
        element = Built();
        element.SetHidden(true);
        element.Render(ref info);
        Assert.Empty(Draws());
    }

    [Fact]
    public void WithAdmissionASortLevelQueuesTheElementInsteadOfDrawing()
    {
        EnbWW3D.StaticSortList = new EnbStaticSortList();
        EnbWW3D.StaticSortAdmissionEnabled = true;
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        var element = Built();
        element.SetStaticSortLevel(3);
        element.Render(ref info);
        Assert.Equal([element], ((EnbStaticSortList)EnbWW3D.StaticSortList!).Buckets[3].Items());
        Assert.Empty(Draws());
    }

    [Fact]
    public void AVisibleElementWritesTheWorldAndDrawsItsModel()
    {
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        var element = Built();
        element.Transform.M12 = 0.5f;
        element.Render(ref info);
        Assert.Equal(["DrawIndexedPrimitive 4 0 6 0 2"], Draws());
        var w = _dx8.World;
        Assert.Equal(0.5f, w.M21);
        Assert.Equal(0f, w.M12);
        Assert.Equal(new Vector4(1f, 2f, -10f, 1f), new Vector4(w.M41, w.M42, w.M43, w.M44));
        Assert.Equal(0f, w.M14);
        var vertices = ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Bytes;
        Assert.Equal(0.2f, BinaryPrimitives.ReadSingleLittleEndian(vertices.AsSpan(EnbRender2DClass.Stride + 4)));
    }

    [Fact]
    public void TheWorldCopyQuietsASignallingNaNAsItsX87MovesDo()
    {
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        var element = Built();
        element.Transform.M12 = BitConverter.Int32BitsToSingle(0x7F800001);
        element.Transform.M33 = BitConverter.Int32BitsToSingle(unchecked((int)0xFF800002));
        element.Render(ref info);
        var w = _dx8.World;
        Assert.Equal(0x7FC00001, BitConverter.SingleToInt32Bits(w.M21));
        Assert.Equal(unchecked((int)0xFFC00002), BitConverter.SingleToInt32Bits(w.M33));
        Assert.Equal(1f, w.M41);
    }

    [Fact]
    public void AnElementOutsideTheFrustumDrawsNothing()
    {
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        var element = Built();
        element.Transform.M34 = 10f;
        element.Render(ref info);
        Assert.Empty(Draws());
    }
}
