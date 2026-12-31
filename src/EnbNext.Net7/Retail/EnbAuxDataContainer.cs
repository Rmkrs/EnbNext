using EnbNext.RetailMath;

namespace EnbNext.Net7.Retail;

/// <summary>An AuxData object that can also be sent (0xAC bytes, constructor 004A3FF0, vtable 00AEAC40): the local player's data and the player
/// variables. It differs in how its tree is finished (vt+0x48, 004A40B0). <para>Server's sending side, not reachable: 004A40B0 also makes +0xA0
/// (the list of update policies), +0xA4 (which of them are on) and +0xA8 (0x28 bytes per property: what was sent when). They are read by the
/// writer of updates 004A3D50 (through 004A8CA0, 004A8E60, 004AF490, 004AF550, 004AB660, 004AB6F0, 004AB840, 004ABCD0) and by 004A4660, and
/// neither of those has a call, a jump, a thunk or an address in data in client.exe; 004A4590 deletes the three. Left out with them:
/// 004A4420..004A4570, 004A46F0, 004A4720, 004A4780, 004AE490, 004AE760, 004AEA50, 004AEC70, 004AEDD0, 004AEF40, 004AF190, 004AF3A0,
/// 004AF580..004AF720, 004AF890, 004AFAD0..004B05F0, 004AB910, 004ABA30, 004ABA70, 004ABB00, 004ABE40, 004AB780, 004AB7D0.</para></summary>
public static unsafe class EnbAuxDataContainer
{
    private static readonly byte* s_any = EnbInternedText.Intern("*"u8), s_hull = EnbInternedText.Intern("Hull"u8);

    /// <summary>00AEAC40.</summary>
    public static readonly EnbAuxDataPropertyVt* Table = MakeTable();

    private static EnbAuxDataPropertyVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbAuxDataPropertyVt>(typeof(EnbAuxDataContainer));
        EnbAuxDataObject.FillObject(t);
        t->FinalizeConstruction = &FinalizeConstruction;
        return t;
    }

    /// <summary>ConstructObjectAuxDataContainer 004A3FF0: every container is named "Hull" (00B72FFC).</summary>
    public static void Construct(EnbAuxDataObject* self, uint objectId)
    {
        EnbAuxDataObject.Construct(self, objectId, s_hull);
        self->Property.Vt = Table;
    }

    /// <summary>FinalizeAuxDataObjectRuntimeLookup 004A40B0, what it leaves in the tree: the tree finished (004A5170); the look-up made (in
    /// 004AE8D0); and each full name split into its parts, from the last property to the first, because 004AE8D0 compares it with the name "*"
    /// of the one policy there is.</summary>
    private static void FinalizeConstruction(EnbAuxDataObject* self)
    {
        EnbAuxDataObject.Table->FinalizeConstruction(self);
        EnbAuxDataName policy = default;
        policy.Construct(s_any);
        var lookup = EnbAuxDataLookup.Of(self);
        for (int i = self->SubtreeCount - 1; i >= 0; i--) policy.Matches(&lookup->Resolve(i)->FullName);
    }
}
