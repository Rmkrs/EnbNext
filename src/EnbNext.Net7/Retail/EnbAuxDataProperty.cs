using EnbNext.RetailMath;

namespace EnbNext.Net7.Retail;

/// <summary>What a walk over a tree calls (app\shared\auxdata): +0 for a value, +4 for an object. The visitor's own fields follow in its
/// struct; it lies on the caller's stack.</summary>
public unsafe struct EnbAuxDataVisitorVt
{
    /// <summary>+0</summary>
    public delegate*<EnbAuxDataVisitor*, EnbAuxDataProperty*, void> VisitValue;
    /// <summary>+4</summary>
    public delegate*<EnbAuxDataVisitor*, EnbAuxDataObject*, void> VisitObject;
}

/// <summary>The first field of every visitor.</summary>
public unsafe struct EnbAuxDataVisitor
{
    /// <summary>+0</summary>
    public EnbAuxDataVisitorVt* Vt;
}

/// <summary>The vtable of a property (00AEAD70) and of an object (00AEAB88). Slot +0x00, the walk that writes the tree as key / value text (004A4E10,
/// 004A55D0 and one per value class, all through kv_*.cpp), is not ported.</summary>
public unsafe struct EnbAuxDataPropertyVt
{
    /// <summary>+4: the scalar deleting destructor.</summary>
    public delegate*<EnbAuxDataProperty*, byte, void*> Delete;
    /// <summary>+8</summary>
    public delegate*<EnbAuxDataProperty*, EnbAuxDataVisitor*, void> Accept;
    /// <summary>+0xC</summary>
    public delegate*<EnbAuxDataProperty*, EnbByteBuffer*, bool> Encode;
    /// <summary>+0x10: false stops the packet.</summary>
    public delegate*<EnbAuxDataProperty*, EnbByteBuffer*, long*, bool> Decode;
    /// <summary>+0x14</summary>
    public delegate*<EnbAuxDataProperty*, EnbAuxDataObject*, int, int*, void> Finish;
    /// <summary>+0x18: changed and valid, without data.</summary>
    public delegate*<EnbAuxDataProperty*, void> MarkValid;
    /// <summary>+0x1C</summary>
    public delegate*<EnbAuxDataProperty*, void> MarkInvalid;
    /// <summary>+0x20: changed goes back to valid.</summary>
    public delegate*<EnbAuxDataProperty*, void> NormalizeUpdatedState;
    /// <summary>+0x28: itself for an object, null for a value. (+0x24, the same for the base, is a plain cast.)</summary>
    public delegate*<EnbAuxDataProperty*, EnbAuxDataObject*> AsObject;
    /// <summary>+0x2C: its own data.</summary>
    public delegate*<EnbAuxDataProperty*, EnbByteBuffer*, long*, bool> DecodeOwn;
    /// <summary>+0x30</summary>
    public delegate*<EnbAuxDataProperty*, EnbByteBuffer*, bool> EncodeOwn;
    /// <summary>+0x34; the second argument is the property where it began.</summary>
    public delegate*<EnbAuxDataProperty*, EnbAuxDataProperty*, void> Changed;
    /// <summary>+0x38</summary>
    public delegate*<EnbAuxDataProperty*, EnbAuxDataProperty*, void> BeforeEncode;
    /// <summary>+0x3C</summary>
    public delegate*<EnbAuxDataProperty*, EnbAuxDataProperty*, void> FinalizeIncomingUpdate;
    /// <summary>+0x40</summary>
    public delegate*<EnbAuxDataProperty*, EnbAuxDataProperty*, void> BecameValid;
    /// <summary>+0x44</summary>
    public delegate*<EnbAuxDataProperty*, EnbAuxDataProperty*, void> BecameInvalid;
    /// <summary>+0x48, an object's only</summary>
    public delegate*<EnbAuxDataObject*, void> FinalizeConstruction;
}

/// <summary>A property of an AuxData tree (0x84 bytes; constructor 004A4D40): the base of the values and the objects. A tree is one block of
/// the retail heap with the properties as fields in it; only the elements of an array have blocks of their own. (004A4D40..004A5510)</summary>
public unsafe struct EnbAuxDataProperty
{
    /// <summary>+0</summary>
    public EnbAuxDataPropertyVt* Vt;
    /// <summary>+4: which class it is; a reader compares it before it takes the value.</summary>
    public void* TypeTag;
    /// <summary>+8: the name it was made with.</summary>
    public EnbAuxDataName Name;
    /// <summary>+0x3C: with the parents' names before it.</summary>
    public EnbAuxDataName FullName;
    /// <summary>+0x70: 0 not valid, 1 valid, 2 or more changed by the last update.</summary>
    public uint State;
    /// <summary>+0x74</summary>
    public EnbAuxDataObject* Parent;
    /// <summary>+0x78: its place under the parent.</summary>
    public int Place;
    /// <summary>+0x7C: its number in the tree, depth first; the id in the packets.</summary>
    public int Index;
    /// <summary>+0x80: 0x3FF; only the key / value writer reads it.</summary>
    public uint AccessMask;

    /// <summary>00AEAD70.</summary>
    public static readonly EnbAuxDataPropertyVt* Table = MakeTable();
    /// <summary>00BE3A78.</summary>
    public static readonly void* Tag = EnbRetailHeap.StaticTable<int>(typeof(EnbAuxDataProperty));

    private static EnbAuxDataPropertyVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbAuxDataPropertyVt>(typeof(EnbAuxDataProperty));
        FillBase(t);
        return t;
    }

    /// <summary>The slots of 00AEAD70.</summary>
    internal static void FillBase(EnbAuxDataPropertyVt* t)
    {
        t->Delete = &DeleteBase;
        t->Accept = &AcceptBase;
        t->Encode = &EncodeBase;
        t->Decode = &DecodeBase;
        t->Finish = &FinishBase;
        t->MarkValid = &MarkValidBase;
        t->MarkInvalid = &MarkInvalidBase;
        t->NormalizeUpdatedState = &NormalizeBase;
        t->AsObject = &AsNoObject;
        t->DecodeOwn = &DecodeNothing;
        t->EncodeOwn = &EncodeNothing;
        t->Changed = &ChangedBase;
        t->BeforeEncode = &BeforeEncodeBase;
        t->FinalizeIncomingUpdate = &FinalizeIncomingUpdateBase;
        t->BecameValid = &BecameValidBase;
        t->BecameInvalid = &BecameInvalidBase;
        t->FinalizeConstruction = null;
    }

    /// <summary>ConstructAuxDataPropertyBase 004A4D40.</summary>
    public static void Construct(EnbAuxDataProperty* self, byte* name)
    {
        self->Name.Construct(name);
        self->FullName.Construct(name);
        self->AccessMask = 0x3FF;
        self->State = 0;
        self->Parent = null;
        self->Place = 0;
        self->Index = 0;
        self->Vt = Table;
        self->TypeTag = Tag;
    }

    // 004A4E50; the names own nothing.
    private static void* DeleteBase(EnbAuxDataProperty* self, byte flags)
    {
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    // 004A4FE0
    private static void AcceptBase(EnbAuxDataProperty* self, EnbAuxDataVisitor* visitor) => visitor->Vt->VisitValue(visitor, self);

    // 004A4EC0
    private static bool EncodeBase(EnbAuxDataProperty* self, EnbByteBuffer* buffer)
    {
        self->Vt->BeforeEncode(self, self);
        return self->Vt->EncodeOwn(self, buffer);
    }

    // 004A4E80
    private static bool DecodeBase(EnbAuxDataProperty* self, EnbByteBuffer* view, long* now)
    {
        if (!self->Vt->DecodeOwn(self, view, now)) return false;
        self->Vt->FinalizeIncomingUpdate(self, self);
        return true;
    }

    // 004A5000
    internal static void FinishBase(EnbAuxDataProperty* self, EnbAuxDataObject* parent, int place, int* counter)
    {
        self->Place = place;
        self->Parent = parent;
        self->Index = *counter;
        ++*counter;
        if (parent == null) return;
        self->FullName = parent->Property.FullName;
        self->FullName.Join(&self->Name);
    }

    // 004A4DB0
    private static void MarkValidBase(EnbAuxDataProperty* self)
    {
        self->State = 2;
        self->Vt->BecameValid(self, self);
    }

    // 004A4DD0
    private static void MarkInvalidBase(EnbAuxDataProperty* self)
    {
        self->State = 0;
        self->Vt->BecameInvalid(self, self);
    }

    // 004A4DF0
    private static void NormalizeBase(EnbAuxDataProperty* self)
    {
        if (self->State > 1) self->State = 1;
    }

    // 004A4E30
    private static EnbAuxDataObject* AsNoObject(EnbAuxDataProperty* self) => null;

    // 004A3C70, 004A3C90
    private static bool DecodeNothing(EnbAuxDataProperty* self, EnbByteBuffer* view, long* now) => true;

    private static bool EncodeNothing(EnbAuxDataProperty* self, EnbByteBuffer* buffer) => true;

    // 004A4EF0
    private static void ChangedBase(EnbAuxDataProperty* self, EnbAuxDataProperty* source)
    {
        self->State++;
        var parent = (EnbAuxDataProperty*)self->Parent;
        if (parent != null) parent->Vt->Changed(parent, source);
    }

    // 004A4FB0
    private static void BeforeEncodeBase(EnbAuxDataProperty* self, EnbAuxDataProperty* source)
    {
        var parent = (EnbAuxDataProperty*)self->Parent;
        if (parent != null) parent->Vt->BeforeEncode(parent, source);
    }

    /// <summary>AuxDataPropertyFinalizeIncomingUpdate 004A4F20: changed, and so are all its parents.</summary>
    internal static void FinalizeIncomingUpdateBase(EnbAuxDataProperty* self, EnbAuxDataProperty* source)
    {
        self->State = 2;
        var parent = (EnbAuxDataProperty*)self->Parent;
        if (parent != null) parent->Vt->FinalizeIncomingUpdate(parent, source);
    }

    // 004A4F50
    private static void BecameValidBase(EnbAuxDataProperty* self, EnbAuxDataProperty* source)
    {
        self->State = 2;
        var parent = (EnbAuxDataProperty*)self->Parent;
        if (parent != null) parent->Vt->BecameValid(parent, source);
    }

    // 004A4F80: the state of the parents stays.
    private static void BecameInvalidBase(EnbAuxDataProperty* self, EnbAuxDataProperty* source)
    {
        var parent = (EnbAuxDataProperty*)self->Parent;
        if (parent != null) parent->Vt->BecameInvalid(parent, source);
    }
}

/// <summary>An object of an AuxData tree: a property with properties under it (0xA0 bytes with the id; constructor 004A3BD0, vtable 00AEAB88). The
/// classes with fields have this as first field; they differ in their destructor only.</summary>
public unsafe struct EnbAuxDataObject
{
    /// <summary>+0</summary>
    public EnbAuxDataProperty Property;
    /// <summary>+0x88 / +0x8C / +0x90: the vector of the properties under it.</summary>
    public EnbAuxDataProperty** Begin, End, EndOfStorage;
    /// <summary>+0x94: the look-up, made at its first use.</summary>
    public EnbAuxDataLookup* Lookup;
    /// <summary>+0x98: how many properties there are from it down, itself too.</summary>
    public int SubtreeCount;
    /// <summary>+0x9C: the id of the game object. The part of an object under another one (0x9C bytes) does not have it.</summary>
    public uint ObjectId;

    /// <summary>00AEAB88: the fields are destructed, the last one made first.</summary>
    public static readonly EnbAuxDataPropertyVt* Table = MakeTable(&Delete);
    /// <summary>The table of the arrays: the elements are deleted, from the first on.</summary>
    public static readonly EnbAuxDataPropertyVt* ArrayTable = MakeTable(&DeleteArray);
    /// <summary>00BE3A74.</summary>
    public static readonly void* Tag = EnbRetailHeap.StaticTable<int>(typeof(EnbAuxDataObject));

    private static EnbAuxDataPropertyVt* MakeTable(delegate*<EnbAuxDataProperty*, byte, void*> delete)
    {
        var t = EnbRetailHeap.StaticTable<EnbAuxDataPropertyVt>(typeof(EnbAuxDataObject));
        FillObject(t);
        t->Delete = delete;
        return t;
    }

    /// <summary>The slots of 00AEAB88.</summary>
    internal static void FillObject(EnbAuxDataPropertyVt* t)
    {
        EnbAuxDataProperty.FillBase(t);
        t->Delete = &Delete;
        t->Accept = &AcceptObject;
        t->Encode = &EncodeObject;
        t->Decode = &DecodeObject;
        t->Finish = &FinishObject;
        t->MarkValid = &MarkValidObject;
        t->MarkInvalid = &MarkInvalidObject;
        t->NormalizeUpdatedState = &NormalizeObject;
        t->AsObject = &AsObject;
        t->FinalizeConstruction = &FinalizeConstruction;
    }

    /// <summary>ConstructDeltaItemArrayProperty 006F85F0 (and inline in every class): the property and an empty vector.</summary>
    public static void ConstructPart(EnbAuxDataObject* self, byte* name)
    {
        EnbAuxDataProperty.Construct(&self->Property, name);
        self->Begin = self->End = self->EndOfStorage = null;
        self->Lookup = null;
        self->SubtreeCount = 0;
        self->Property.Vt = Table;
        self->Property.TypeTag = Tag;
    }

    /// <summary>ConstructObjectAuxDataBase 004A3BD0.</summary>
    public static void Construct(EnbAuxDataObject* self, uint objectId, byte* name)
    {
        ConstructPart(self, name);
        self->ObjectId = objectId;
    }

    /// <summary>GetPointerVectorCount 004A58C0.</summary>
    public readonly int Count => Begin == null ? 0 : (int)(End - Begin);

    /// <summary>RegisterAuxDataChildProperty 004A5670: to the end of the vector; a full one doubles, from 1 on.</summary>
    public void Register(EnbAuxDataProperty* child)
    {
        if (End == EndOfStorage)
        {
            int count = Count;
            int capacity = count + (count < 2 ? 1 : count);
            var fresh = (EnbAuxDataProperty**)EnbRetailHeap.AllocateMemory((uint)(capacity * sizeof(void*)));
            for (int i = 0; i < count; i++) fresh[i] = Begin[i];
            EnbRetailHeap.FreeMemory(Begin);
            Begin = fresh;
            End = fresh + count;
            EndOfStorage = fresh + capacity;
        }
        *End++ = child;
    }

    // 004A5070: the look-up, then the vector.
    private void DestructBase()
    {
        EnbAuxDataLookup.Delete(Lookup);
        EnbRetailHeap.FreeMemory(Begin);
        Begin = End = EndOfStorage = null;
    }

    // 004A3D00 and the destructor of each class (006F8D30, 006FA5E0, 006F8770 ...), down the offsets (raw 006F8D30): a class makes its fields up them.
    // Two are registered later than made (TradeMoney of a ship, the ID of a category).
    private static void* Delete(EnbAuxDataProperty* property, byte flags)
    {
        var self = (EnbAuxDataObject*)property;
        int count = self->Count;
        var fields = stackalloc EnbAuxDataProperty*[count];
        for (int i = 0; i < count; i++)
        {
            var field = self->Begin[i];
            int at = i;
            for (; at > 0 && fields[at - 1] > field; at--) fields[at] = fields[at - 1];
            fields[at] = field;
        }
        for (int i = count - 1; i >= 0; i--) fields[i]->Vt->Delete(fields[i], 0);
        self->DestructBase();
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    // 00703950, 00701860 and the others of delta_array.h
    private static void* DeleteArray(EnbAuxDataProperty* property, byte flags)
    {
        var self = (EnbAuxDataObject*)property;
        for (int i = 0; i < self->Count; i++)
            if (self->Begin[i] != null) self->Begin[i]->Vt->Delete(self->Begin[i], 1);
        self->DestructBase();
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    // 004A5650
    private static void AcceptObject(EnbAuxDataProperty* self, EnbAuxDataVisitor* visitor) => visitor->Vt->VisitObject(visitor, (EnbAuxDataObject*)self);

    // 004A5270
    private static bool EncodeObject(EnbAuxDataProperty* property, EnbByteBuffer* buffer)
    {
        property->Vt->BeforeEncode(property, property);
        if (!property->Vt->EncodeOwn(property, buffer)) return false;
        var self = (EnbAuxDataObject*)property;
        int count = self->Count;
        for (int i = 0; i < count; i++)
            if (!self->Begin[i]->Vt->Encode(self->Begin[i], buffer)) return false;
        return true;
    }

    // 004A5300: every property under it, whether the data has it or not.
    private static bool DecodeObject(EnbAuxDataProperty* property, EnbByteBuffer* view, long* now)
    {
        if (!property->Vt->DecodeOwn(property, view, now)) return false;
        property->Vt->FinalizeIncomingUpdate(property, property);
        var self = (EnbAuxDataObject*)property;
        int count = self->Count;
        for (int i = 0; i < count; i++)
            if (!self->Begin[i]->Vt->Decode(self->Begin[i], view, now)) return false;
        return true;
    }

    // 004A51A0
    private static void FinishObject(EnbAuxDataProperty* property, EnbAuxDataObject* parent, int place, int* counter)
    {
        int first = *counter;
        EnbAuxDataProperty.FinishBase(property, parent, place, counter);
        var self = (EnbAuxDataObject*)property;
        int count = self->Count;
        for (int i = 0; i < count; i++) self->Begin[i]->Vt->Finish(self->Begin[i], self, i, counter);
        self->SubtreeCount = *counter - first;
    }

    // 004A5410: an object that was not valid makes all under it valid.
    private static void MarkValidObject(EnbAuxDataProperty* property)
    {
        if (property->State == 0)
        {
            var self = (EnbAuxDataObject*)property;
            int count = self->Count;
            for (int i = 0; i < count; i++) self->Begin[i]->Vt->MarkValid(self->Begin[i]);
        }
        property->State = 2;
        property->Vt->BecameValid(property, property);
    }

    // 004A5490
    private static void MarkInvalidObject(EnbAuxDataProperty* property)
    {
        if (property->State != 0)
        {
            var self = (EnbAuxDataObject*)property;
            int count = self->Count;
            for (int i = 0; i < count; i++) self->Begin[i]->Vt->MarkInvalid(self->Begin[i]);
        }
        property->State = 0;
        property->Vt->BecameInvalid(property, property);
    }

    // AuxDataAggregateNormalizeUpdatedState 004A53A0: only down a changed object.
    private static void NormalizeObject(EnbAuxDataProperty* property)
    {
        if (property->State <= 1) return;
        var self = (EnbAuxDataObject*)property;
        int count = self->Count;
        for (int i = 0; i < count; i++) self->Begin[i]->Vt->NormalizeUpdatedState(self->Begin[i]);
        if (property->State > 1) property->State = 1;
    }

    // 004A3CB0
    private static EnbAuxDataObject* AsObject(EnbAuxDataProperty* self) => (EnbAuxDataObject*)self;

    // FinalizeObjectAuxDataConstruction 004A5170: names, places and numbers from the root down.
    private static void FinalizeConstruction(EnbAuxDataObject* self)
    {
        int counter = 0;
        self->Property.Vt->Finish(&self->Property, null, 0, &counter);
    }
}
