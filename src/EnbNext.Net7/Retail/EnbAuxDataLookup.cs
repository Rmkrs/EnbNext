using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Retail;

/// <summary>A node of the tree in a look-up (0x18 bytes).</summary>
public unsafe struct EnbAuxDataLookupNode
{
    /// <summary>+0 / +4 / +8</summary>
    public EnbAuxDataLookupNode* Left, Parent, Right;
    /// <summary>+0xC: an interned name; the order is that of the addresses.</summary>
    public byte* Key;
    /// <summary>+0x10</summary>
    public EnbAuxDataProperty* Property;
    /// <summary>+0x14: 0 red, 1 black.</summary>
    public int Colour;
}

/// <summary>The look-up of a tree (0x20 bytes on the heap, made at its first use by 004A5510; app\shared\auxdata\lookup.cpp): the properties by
/// number and by name. The name is the full one without the root's part. (004AC250, 004AC3B0, 004AC560, 004AC850..004AD330). Not ported,
/// because nothing calls them: 004AC8D0, 004AC960, 004ACA90.</summary>
public unsafe struct EnbAuxDataLookup
{
    private const uint File = 0x00B73510, IndexText = 0x00B734F4, WildcardText = 0x00B73548;

    /// <summary>+4 / +8 / +0xC: the properties in the order of their numbers.</summary>
    public EnbAuxDataProperty** Begin, End, EndOfStorage;
    /// <summary>+0x14, of the C++ library's map at +0x10: its head node: +0 the first, +4 the root, +8 the last. (+0x18, equal keys
    /// allowed, is 0.)</summary>
    public EnbAuxDataLookupNode* Head;
    /// <summary>+0x1C</summary>
    public int Count;

    // 00BE3A84: the nil node every tree shares; 00BE3A80 counts the trees. The first one makes it, the last one frees it, both under a lock.
    private static EnbAuxDataLookupNode* s_nil;
    private static int s_trees;
    private static readonly Lock s_lock = new();

    private struct Filler
    {
        public EnbAuxDataVisitor Visitor;
        public EnbAuxDataLookup* Lookup;
    }

    // 00AEB318
    private static readonly EnbAuxDataVisitorVt* s_fillerTable = MakeFillerTable();

    private static EnbAuxDataVisitorVt* MakeFillerTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbAuxDataVisitorVt>(typeof(EnbAuxDataLookup));
        t->VisitValue = &AddValue;
        t->VisitObject = &AddObject;
        return t;
    }

    /// <summary>GetOrCreateAuxDataLookup 004A5510.</summary>
    public static EnbAuxDataLookup* Of(EnbAuxDataObject* root)
    {
        if (root->Lookup == null) root->Lookup = Create(root);
        return root->Lookup;
    }

    // AuxDataLookupConstructor 004AC250
    private static EnbAuxDataLookup* Create(EnbAuxDataObject* root)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbAuxDataLookup>();
        self->Begin = self->End = self->EndOfStorage = null;
        lock (s_lock)
        {
            if (s_nil == null)
            {
                s_nil = EnbRetailHeap.AllocateMemory<EnbAuxDataLookupNode>();
                s_nil->Parent = null;
                s_nil->Colour = 1;
                s_nil->Left = null;
                s_nil->Right = null;
            }
            s_trees++;
        }
        var head = EnbRetailHeap.AllocateMemory<EnbAuxDataLookupNode>();
        head->Parent = s_nil;
        head->Colour = 0;
        self->Head = head;
        self->Count = 0;
        head->Left = head;
        head->Right = head;
        Filler filler;
        filler.Visitor.Vt = s_fillerTable;
        filler.Lookup = self;
        root->Property.Vt->Accept(&root->Property, &filler.Visitor);
        return self;
    }

    /// <summary>The part of 004A5070 that is about it: the tree (004A58F0), the vector, the look-up. Nothing for null.</summary>
    public static void Delete(EnbAuxDataLookup* self)
    {
        if (self == null) return;
        Erase(self->Head->Parent);
        EnbRetailHeap.FreeMemory(self->Head);
        lock (s_lock)
        {
            if (--s_trees == 0)
            {
                EnbRetailHeap.FreeMemory(s_nil);
                s_nil = null;
            }
        }
        EnbRetailHeap.FreeMemory(self->Begin);
        EnbRetailHeap.FreeMemory(self);
    }

    // 004A5F00
    private static void Erase(EnbAuxDataLookupNode* node)
    {
        while (node != s_nil)
        {
            Erase(node->Right);
            var left = node->Left;
            EnbRetailHeap.FreeMemory(node);
            node = left;
        }
    }

    // 004AC3B0
    private static void AddValue(EnbAuxDataVisitor* visitor, EnbAuxDataProperty* property)
    {
        var self = ((Filler*)visitor)->Lookup;
        self->Append(property);
        self->FindOrInsert(property->FullName.WithoutFirstPart())->Property = property;
    }

    // 004AC560: itself, then what is under it (004B0860).
    private static void AddObject(EnbAuxDataVisitor* visitor, EnbAuxDataObject* aggregate)
    {
        AddValue(visitor, &aggregate->Property);
        int count = aggregate->Count;
        for (int i = 0; i < count; i++) aggregate->Begin[i]->Vt->Accept(aggregate->Begin[i], visitor);
    }

    // 004ACC60 for one element at the end: a full vector doubles, from 1 on.
    private void Append(EnbAuxDataProperty* property)
    {
        if (End == EndOfStorage)
        {
            int count = (int)(End - Begin);
            int capacity = count + (count < 2 ? 1 : count);
            var fresh = (EnbAuxDataProperty**)EnbRetailHeap.AllocateMemory((uint)(capacity * sizeof(void*)));
            for (int i = 0; i < count; i++) fresh[i] = Begin[i];
            EnbRetailHeap.FreeMemory(Begin);
            Begin = fresh;
            End = fresh + count;
            EndOfStorage = fresh + capacity;
        }
        *End++ = property;
    }

    // The insert of the map, inline in 004AC3B0 and 004AC560: the node of the key, made when it is not there.
    private EnbAuxDataLookupNode* FindOrInsert(byte* key)
    {
        var parent = Head;
        var at = Head->Parent;
        bool less = true;
        while (at != s_nil)
        {
            parent = at;
            less = key < at->Key;
            at = less ? at->Left : at->Right;
        }
        var before = parent;
        if (less)
        {
            if (before == Head->Left) return Insert(at, parent, key);
            before = Predecessor(before);
        }
        return before->Key < key ? Insert(at, parent, key) : before;
    }

    // 004AD280
    private static EnbAuxDataLookupNode* Predecessor(EnbAuxDataLookupNode* node)
    {
        if (node->Colour == 0 && node->Parent->Parent == node) return node->Right;
        if (node->Left != s_nil)
        {
            node = node->Left;
            while (node->Right != s_nil) node = node->Right;
            return node;
        }
        var parent = node->Parent;
        while (node == parent->Left)
        {
            node = parent;
            parent = parent->Parent;
        }
        return parent;
    }

    private void RotateLeft(EnbAuxDataLookupNode* node)
    {
        var up = node->Right;
        node->Right = up->Left;
        if (up->Left != s_nil) up->Left->Parent = node;
        up->Parent = node->Parent;
        if (node == Head->Parent) Head->Parent = up;
        else if (node == node->Parent->Left) node->Parent->Left = up;
        else node->Parent->Right = up;
        up->Left = node;
        node->Parent = up;
    }

    private void RotateRight(EnbAuxDataLookupNode* node)
    {
        var up = node->Left;
        node->Left = up->Right;
        if (up->Right != s_nil) up->Right->Parent = node;
        up->Parent = node->Parent;
        if (node == Head->Parent) Head->Parent = up;
        else if (node == node->Parent->Right) node->Parent->Right = up;
        else node->Parent->Left = up;
        up->Right = node;
        node->Parent = up;
    }

    // 004ACF30
    private EnbAuxDataLookupNode* Insert(EnbAuxDataLookupNode* at, EnbAuxDataLookupNode* parent, byte* key)
    {
        var made = EnbRetailHeap.AllocateMemory<EnbAuxDataLookupNode>();
        made->Parent = parent;
        made->Colour = 0;
        made->Left = s_nil;
        made->Right = s_nil;
        made->Key = key;
        made->Property = null;
        Count++;
        if (parent == Head || at != s_nil || key < parent->Key)
        {
            parent->Left = made;
            if (parent == Head)
            {
                Head->Parent = made;
                Head->Right = made;
            }
            else if (parent == Head->Left) Head->Left = made;
        }
        else
        {
            parent->Right = made;
            if (parent == Head->Right) Head->Right = made;
        }
        for (var node = made; node != Head->Parent && node->Parent->Colour == 0;)
        {
            var above = node->Parent->Parent;
            if (node->Parent == above->Left)
            {
                if (above->Right->Colour == 0)
                {
                    node->Parent->Colour = 1;
                    above->Right->Colour = 1;
                    above->Colour = 0;
                    node = above;
                    continue;
                }
                if (node == node->Parent->Right)
                {
                    node = node->Parent;
                    RotateLeft(node);
                }
                node->Parent->Colour = 1;
                node->Parent->Parent->Colour = 0;
                RotateRight(node->Parent->Parent);
            }
            else
            {
                if (above->Left->Colour == 0)
                {
                    node->Parent->Colour = 1;
                    above->Left->Colour = 1;
                    above->Colour = 0;
                    node = above;
                    continue;
                }
                if (node == node->Parent->Left)
                {
                    node = node->Parent;
                    RotateRight(node);
                }
                node->Parent->Colour = 1;
                node->Parent->Parent->Colour = 0;
                RotateLeft(node->Parent->Parent);
            }
        }
        Head->Parent->Colour = 1;
        return made;
    }

    /// <summary>How many properties there are.</summary>
    public readonly int PropertyCount => Begin == null ? 0 : (int)(End - Begin);

    /// <summary>ResolveAuxDataPropertyById 004AC850: the property of the number; one that is not there is reported (0x43) and null.</summary>
    public readonly EnbAuxDataProperty* Resolve(int index)
    {
        if (index >= 0 && Begin != null && (uint)index < (uint)(End - Begin)) return Begin[index];
        EnbRetailReport.ReportAssertionFailure(IndexText, File, 0x43);
        return null;
    }

    // FindAuxDataTreeLowerBound 004AD240, and the test of the map's find.
    private readonly EnbAuxDataLookupNode* FindNode(byte* key)
    {
        var found = Head;
        for (var at = Head->Parent; at != s_nil;)
        {
            if (at->Key < key) at = at->Right;
            else
            {
                found = at;
                at = at->Left;
            }
        }
        return found == Head || key < found->Key ? null : found;
    }

    /// <summary>FindAuxDataByName 004AC9F0: the property of the name, or null. A name with a '*' is reported (0x68).</summary>
    public readonly EnbAuxDataProperty* Find(EnbAuxDataName* name)
    {
        if (name->HasWildcard) EnbRetailReport.ReportAssertionFailure(WildcardText, File, 0x68);
        var node = FindNode(name->Text);
        return node == null ? null : node->Property;
    }

    /// <summary>004ACB20: the property of the name was changed by the last update. A name with a '*' is reported (0x78).</summary>
    public readonly bool IsUpdated(EnbAuxDataName* name)
    {
        if (name->HasWildcard) EnbRetailReport.ReportAssertionFailure(WildcardText, File, 0x78);
        var node = FindNode(name->Text);
        return node != null && node->Property != null && node->Property->State > 1;
    }
}
