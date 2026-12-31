using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The avatar object's Clone 0077C870 and its copy 0077C8F0, with 0078A890 / 0078A6B0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarObjectCloneTests
{
    private sealed class Part(string name) : EnbRenderObjClass
    {
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Clone() => new Part(name);
        public override string? GetName() => name;
    }

    private sealed class Sound : IEnbRslSound
    {
        public int Count = 1;
        public void SetTransform(in EnbMatrix3D transform) { }
        public void Slot6C(int value) { }
        public void Slot70() { }
        public void SlotA0(int value) { }
        public void SlotA4(int value) { }
        public void SlotAC(int value) { }
        public bool IsPlaying() => true;
        public void SlotE4(uint once) { }
        public void Release() => Count--;
        public void AddRef() => Count++;
    }

    private static EnbClientAvatarObject Avatar()
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        data.Bytes[0x40] = 0x5A;
        return new EnbClientAvatarObject(data, 0, 0, null);
    }

    [Fact]
    public void TheCopyReferencesTheSharedPointersAndCopiesTheValues()
    {
        var obj = Avatar();
        var body = new Part("BODY");
        var head = new Part("HEAD");
        var extra = new Part("EXTRA");
        var sound = new Sound();
        obj.F2B4 = body;
        obj.F2BC = head;
        obj.F370 = extra;
        obj.F2E8 = sound;
        obj.F218 = 0.5f;
        obj.F24C = 9;
        obj.F274[4] = 2.5f;
        obj.F330[11] = 3f;
        obj.F378 = -7f;
        obj.F2F5 = 0;
        obj.F2A0 = 7;
        obj.FE8.End();
        var clone = Assert.IsType<EnbClientAvatarObject>(obj.Clone());
        unsafe { Assert.True(clone.FE8.Size == obj.FE8.Size && clone.FE8.Size > 0 && clone.FE8.Buffer != obj.FE8.Buffer && clone.FE8.Buffer[0] == 8); }
        Assert.NotSame(obj, clone);
        Assert.Same(body, clone.F2B4);
        Assert.Same(head, clone.F2BC);
        Assert.Same(extra, clone.F370);
        Assert.Same(sound, clone.F2E8);
        Assert.Equal((2, 2, 2, 2), (body.RefCount, head.RefCount, extra.RefCount, sound.Count));
        Assert.Null(clone.F2B8);
        Assert.Same(obj.Nlp, clone.Nlp);
        Assert.NotSame(obj.AvatarData, clone.AvatarData);
        Assert.Equal(obj.AvatarData.Bytes, clone.AvatarData.Bytes);
        Assert.Equal((0.5f, 9, 2.5f, 3f, -7f, (byte)0, (byte)7), (clone.F218, clone.F24C, clone.F274[4], clone.F330[11],
            clone.F378, clone.F2F5, clone.F2A0));
        Assert.Equal(1, clone.RefCount);
        Assert.Equal(-1, clone.GetClassId());
    }

    [Fact]
    public void TheVectorIsCopiedToItsExactCount()
    {
        var obj = Avatar();
        obj.QueueLine(5, "a\0"u8, 0);
        obj.QueueLine(6, "b\0"u8, 0);
        obj.QueueLine(7, "c\0"u8, 0);
        Assert.Equal(4, obj.F2A4.Capacity);
        var clone = (EnbClientAvatarObject)obj.Clone();
        // The pointers are copied: the same lines.
        Assert.Equal(obj.F2A4.AsSpan().ToArray(), clone.F2A4.AsSpan().ToArray());
        Assert.Equal([5, 6, 7], clone.F2A4.AsSpan().ToArray().Select(l => (int)l!.Number));
        Assert.Equal(3, clone.F2A4.Capacity);
        var empty = (EnbClientAvatarObject)Avatar().Clone();
        Assert.Equal((0, 0), (empty.F2A4.Count, empty.F2A4.Capacity));
    }

    [Fact]
    public unsafe void TheWaysAreCopiedInTheirOrder()
    {
        static EnbMatrix3D At(float x) => new() { M11 = 1f, M22 = 1f, M33 = 1f, M14 = x };
        uint blocks = EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        var obj = Avatar();
        obj.AddToWay(At(1f), false);
        obj.AddToWay(At(2f), false);
        var second = obj.Way324.Append();
        second->At = (float*)EnbNext.RetailMath.EnbRetailHeap.AllocateMemory(0x30);
        second->At[3] = 3f;
        var clone = (EnbClientAvatarObject)obj.Clone();
        Assert.Equal((2, 1), (clone.Way318.Count, clone.Way324.Count));
        Assert.True(obj.Way318.Head != clone.Way318.Head && obj.Way318.First->Value.At != clone.Way318.First->Value.At);
        Assert.Equal((1f, 2f, 3f), (clone.Way318.First->Value.At[3], clone.Way318.First->Next->Value.At[3], clone.Way324.First->Value.At[3]));
        obj.ReleaseRef();
        Assert.Equal(2f, clone.Way318.First->Next->Value.At[3]);
        clone.ReleaseRef();
    }
}
