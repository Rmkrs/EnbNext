using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The vtable of data bound to a client object (ClientObjectBoundData; the navigation data's is 00B065C8).</summary>
public unsafe struct EnbClientObjectBoundDataVt
{
    /// <summary>+0: 0079D130, the object (+4).</summary>
    public delegate*<EnbNavigationData*, uint> GetClientObject;
    /// <summary>+4: the scalar deleting destructor (007BA8F0 for the navigation data).</summary>
    public delegate*<EnbNavigationData*, byte, void*> ScalarDeletingDestructor;
}

/// <summary>The navigation data of a client object (navigation_data.cpp; 0x18 bytes on the heap), made by the navigation
/// packet (0073A600) and found through <see cref="EnbSharedDataRegistry"/> by the radar, the star map, the route builder and
/// the target classes.</summary>
public unsafe struct EnbNavigationData
{
    /// <summary>+0: 00B065C8.</summary>
    public EnbClientObjectBoundDataVt* Vt;
    /// <summary>+4: the client object (<see cref="EnbClientGameObject.Address"/>).</summary>
    public uint ClientObject;
    /// <summary>+8: the packet's +0x10 (007BE3A0 reads it as a float and adds the scanner range to it); 0.</summary>
    public float Signature;
    /// <summary>+0xC: the packet's +0x14; 0.</summary>
    public byte ByteC;
    /// <summary>+0x10: the packet's +0x18; -1.</summary>
    public int Value10;
    /// <summary>+0x14: the packet's +0x1C; 0. Set: always targetable (007BE3A0), the large star map icon (007BEF50).</summary>
    public byte Byte14;

    /// <summary>The name of the type, retail's typeid name of ".PAVNavigationDataClass@@" (00B9E7F0) through 00A2AB3B.
    /// Only its equality and its bucket depend on the text.</summary>
    public static ReadOnlySpan<byte> TypeName => "class NavigationDataClass *"u8;

    /// <summary>00B065C8.</summary>
    private static readonly EnbClientObjectBoundDataVt* s_table = MakeTable();

    private static EnbClientObjectBoundDataVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbClientObjectBoundDataVt>(typeof(EnbNavigationData));
        table->GetClientObject = &GetClientObject;
        table->ScalarDeletingDestructor = &ScalarDeletingDestructor;
        return table;
    }

    /// <summary>NavigationDataClassConstructor 007BA8B0(object) over ClientObjectBoundDataConstructor 0079D0F0: a null object
    /// is reported (ReportAssertionFailure 00B9E6AC, 00B9E6B0, 0x2A) and kept.</summary>
    public static EnbNavigationData* Construct(EnbNavigationData* self, uint clientObject)
    {
        self->ClientObject = clientObject;
        if (clientObject == 0) EnbRetailReport.ReportAssertionFailure(0x00B9E6AC, 0x00B9E6B0, 0x2A);
        self->Value10 = -1;
        self->Signature = 0f;
        self->ByteC = 0;
        self->Byte14 = 0;
        self->Vt = s_table;
        return self;
    }

    private static uint GetClientObject(EnbNavigationData* self) => self->ClientObject;

    /// <summary>007BA8F0 over 007BA920 and 0079D180, which only set the vtables.</summary>
    private static void* ScalarDeletingDestructor(EnbNavigationData* self, byte flags)
    {
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>NavigationDataClassApplyPacket 007BA940: the packet's +0x10, +0x14, +0x18 and +0x1C. Its report of a null packet
    /// (00B8BD04, 00B9EFD4, 0x37) has no way here: the packet alone calls it, with itself.</summary>
    public static void ApplyPacket(EnbNavigationData* self, float signature, byte byteC, int value10, byte byte14)
    {
        self->Signature = signature;
        self->ByteC = byteC;
        self->Value10 = value10;
        self->Byte14 = byte14;
    }

    /// <summary>FindOrCreateNavigationData 0079F070 (0079DB20): the object's navigation data; without any, null, or with
    /// <paramref name="create"/> a new one (made before its map is) bound to the object.</summary>
    public static EnbNavigationData* FindOrCreate(uint clientObject, bool create)
    {
        if (EnbSharedDataRegistry.TryGet(TypeName, clientObject, out var found)) return (EnbNavigationData*)found;
        if (!create) return null;
        var data = Construct(EnbRetailHeap.AllocateMemory<EnbNavigationData>(), clientObject);
        EnbSharedDataRegistry.Bind(TypeName, clientObject, data);
        return data;
    }

    /// <summary>0079DB50 (and the fourth part of 0079D390): the object's navigation data taken out of the registry and deleted
    /// (vt+4(1), not for a null one). Whether there was any.</summary>
    public static bool Delete(uint clientObject)
    {
        if (!EnbSharedDataRegistry.TryGet(TypeName, clientObject, out var found)) return false;
        var data = (EnbNavigationData*)found;
        EnbSharedDataRegistry.Unbind(TypeName, clientObject);
        if (data != null) data->Vt->ScalarDeletingDestructor(data, 1);
        return true;
    }
}
