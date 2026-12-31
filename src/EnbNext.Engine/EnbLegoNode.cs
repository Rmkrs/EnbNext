using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A mount of a Lego definition (0x1C; 0072DE40(name, bone index), vtable 00B03000 over the counted base
/// 00AE7FB0): +8 its bone name (a shared string, +0xC its text), +0x18 the bone index 0072B000 hands to Get_Bone_Transform
/// and 0072D0E0 / 0072D2A0 capture and release. The definition's map keeps it for the program's life.</summary>
public sealed class EnbLegoDefinitionPart
{
    /// <summary>+8 / +0xC</summary>
    public string Name = "";
    /// <summary>+0x18</summary>
    public int BoneIndex;
}

/// <summary>The Lego definition a Lego node holds at +0x58 (0x24; 0072D5F0, vtable 00B02FF4): +8 the part map (0072F300(100);
/// 0072DDA0 finds by CompareSharedStrings 00412C1F, the same bytes and length) and +0x20 the radius 0072A7C0 copies to the
/// node's +0x60. 0072D3E0 keeps every definition it makes in the registry DAT_00BE7D28 (keyed by the base id), so one
/// definition per id lives until 00729BF0 / 00729D60 empty the registry (the shared resources of the sclient).</summary>
public sealed class EnbLegoDefinition
{
    /// <summary>The cbasset.ini document 0072D5F0 reads (DAT_00BE7D44); null: ReportFailIfTriggered(\"!_CBASSET_INI\"
    /// 00B951FC, 00B950AC, 0x311) and an empty definition.</summary>
    public static EnbRetailIniDocument? Ini;

    /// <summary>DAT_00BE7D28: the registry 0072D3E0 looks in (0072F510: the id modulo the bucket count, compared as an
    /// integer) and inserts into (007311A0); lookups only, so its bucket order is not observable.</summary>
    public static readonly Dictionary<int, EnbLegoDefinition> Registry = [];

    /// <summary>00729BF0(path) (cdecl, thunk 0040744B), from SClientAcquireSharedResources 00740F60 with the shared string
    /// \"cbasset.ini\" (00B93BCC). An ini already set: ReportFailIfTriggered (\"!_CBASSET_INI\" 00B9509C, 00B950AC, 0x45)
    /// and its destructor (vt+0(1)). Then DAT_00BE7D44 = a new ini document (0x10) read from the path (the path's text, null
    /// -> \"\" 00AE70A4; IniDocumentCtorFromFile: a missing file leaves the document empty). Then, when the registry's count
    /// (DAT_00BE7D3C) is not 0: ReportFailIfTriggered(\"Global Bone Maps empty\" 00B9507C, 00B950AC, 0x4B), each bucket's
    /// nodes freed with their definition's reference released (+8), the buckets cleared and the count 0.</summary>
    public static void LoadIni(IEnbFileFactory files, string? path)
    {
        if (Ini is not null)
        {
            EnbLegoNode.ReportFailIfTriggered?.Invoke(0x00B9509C, 0x00B950AC, 0x45);
            Ini = null;
        }
        Ini = EnbRenderStateListStore.ReadIni(files, path ?? "") ?? EnbRetailIniDocument.Parse("");
        if (Registry.Count != 0)
        {
            EnbLegoNode.ReportFailIfTriggered?.Invoke(0x00B9507C, 0x00B950AC, 0x4B);
            Registry.Clear();
        }
    }

    /// <summary>00729D60 (thunk 00413FBB), from SClientReleaseSharedResources 00741B70 when its count reaches 0: each registry
    /// bucket's nodes destroyed (0072E960 on the pair: the definition's reference released) and freed, the buckets cleared, the
    /// count (DAT_00BE7D3C) 0; then the ini's destructor (vt+0(1)) when set, DAT_00BE7D44 = 0.</summary>
    public static void ReleaseIni()
    {
        Registry.Clear();
        Ini = null;
    }

    /// <summary>+8: bone name -> part.</summary>
    public readonly Dictionary<string, EnbLegoDefinitionPart> Parts = new(StringComparer.Ordinal);
    /// <summary>+0x20</summary>
    public float Radius;

    /// <summary>0072DDA0(name): the part whose key equals name, or none.</summary>
    public EnbLegoDefinitionPart? Find(string name) => Parts.TryGetValue(name, out var part) ? part : null;

    /// <summary>0072D3E0(id) (cdecl): the registry's definition for id (a reference added), else a new one
    /// (0072D5F0) put in the registry and returned.</summary>
    public static EnbLegoDefinition Get(int id)
    {
        if (Registry.TryGetValue(id, out var found)) return found;
        var made = Load(id);
        Registry[id] = made;
        return made;
    }

    /// <summary>0072D5F0(id): +0x20 = 0; the section \"BASE-%d\" (00B93BC0); no ini: report 0x311. Else +0x20 = Radius
    /// (00B93BB8, 009CA770, 1.0) stored as a float, then RadiusAdjust (00B93BA8, 0.0) FADD +0x20, stored. Then for i = 0, 1,
    /// ... while the section \"%s/Mount%02d\" (00B951EC; FindIniSectionByName 009C8DD0) exists: BoneName (00B94360, 009CB020,
    /// default \"\" 00BDA908, the value as written), BoneIndex (00B951E0, ConfigGetInteger 009CA1C0, -1); an index below 1:
    /// ReportFailIfTriggered(\"bone index &lt;= 0\" 00B951A4, 00B950AC, 0x329) and the definition is returned as it stands;
    /// else a part (0072DE40) under its bone name (00731070; one of the same name replaced).</summary>
    public static EnbLegoDefinition Load(int id)
    {
        var d = new EnbLegoDefinition();
        string section = $"BASE-{id}";
        if (Ini is not { } ini)
        {
            EnbLegoNode.ReportFailIfTriggered?.Invoke(0x00B951FC, 0x00B950AC, 0x311);
            return d;
        }
        d.Radius = EnbRetailIni.GetFloat(ini, section, "Radius", 1f);
        float adjust = EnbRetailIni.GetFloat(ini, section, "RadiusAdjust", 0f);
        d.Radius = adjust + d.Radius;
        for (int i = 0; ; i++)
        {
            string mount = $"{section}/Mount{i:00}";
            if (!ini.TryGetSection(mount, out var values)) return d;
            string name = values.TryGetValue("BoneName", out string? raw) ? raw : "";
            int bone = EnbRetailIni.GetInt(ini, mount, "BoneIndex", -1);
            if (bone < 1)
            {
                EnbLegoNode.ReportFailIfTriggered?.Invoke(0x00B951A4, 0x00B950AC, 0x329);
                return d;
            }
            d.Parts[name] = new EnbLegoDefinitionPart { Name = name, BoneIndex = bone };
        }
    }
}

/// <summary>A child slot of a Lego node's +0xC map (the node's value, 0x14 past the key): +0x14 the child node (a counted
/// reference), +0x18 the definition part it is mounted on (null until 0072A7C0 finds one).</summary>
public sealed class EnbLegoChildEntry
{
    /// <summary>+0x14</summary>
    public EnbLegoNode? Child;
    /// <summary>+0x18</summary>
    public EnbLegoDefinitionPart? Part;
}

/// <summary>The value of a Lego node's +0x24 map entry: +0x14 the group (a counted object only the entry holds).</summary>
public sealed class EnbLegoOrphanEntry
{
    /// <summary>+0x14</summary>
    public EnbLegoOrphanGroup? Group;
}

/// <summary>The orphan group (0x18; vtable 00B02FE8 over 00AE7FB0, +4 the count): +8 the allocator byte, +0xC..+0x14
/// the vector of the nodes waiting for their parent, each holding a reference.</summary>
public sealed class EnbLegoOrphanGroup
{
    public readonly List<EnbLegoNode> Nodes = [];

    /// <summary>The last release: each node released, the vector freed.</summary>
    public void Destroy()
    {
        foreach (var node in Nodes) node.Release();
        Nodes.Clear();
    }
}

/// <summary>The result of 00844ED0(own path, chain) (0x3C bytes): +0 the status (0 = one name past the own path, 1 =
/// more than one, 2 = a mismatch or the chain is shorter, 3 = the chain is the own path), +8 the common prefix, +0x18
/// the head (the first name past the own path), +0x2C the names after it (status 1). Retail builds it on the caller's
/// stack and copies the names into its two vectors, which the caller only reads before freeing them; the port
/// reads those names where they are: +8 is the own path's first CommonCount names, +0x2C the chain from the name after
/// the head. No copy, no allocation.</summary>
public ref struct EnbLegoPathSplit
{
    public int Status;
    public string Head;
    /// <summary>+8: the count of the common prefix (the own path's first names).</summary>
    public int CommonCount;
    private ReadOnlySpan<string> _own;
    private EnbBoneChainView _rest;

    /// <summary>+8: the common prefix.</summary>
    public readonly ReadOnlySpan<string> Common => _own[..CommonCount];

    /// <summary>+0x2C: the names after the head (status 1; else none).</summary>
    public readonly EnbBoneChainView Rest => _rest;

    /// <summary>00844ED0: both chains walked from the front in step (0073F950 copies, 008444C0 takes the first name); a
    /// pair that differs (CompareSharedStrings 00412C1F non-zero) -> 2; equal names go to +8. Then: own path used up and
    /// the chain too -> 3; own path used up -> head = the chain's next name, with names left they go to +0x2C and 1,
    /// else 0; own path not used up -> 2.</summary>
    public static EnbLegoPathSplit Split(ReadOnlySpan<string> own, EnbBoneChainView chain)
    {
        var s = new EnbLegoPathSplit { Status = 2, Head = "", _own = own };
        int i = 0, j = 0;
        while (i < own.Length && j < chain.Count)
        {
            string a = own[i++], b = chain[j++];
            if (!string.Equals(a, b, StringComparison.Ordinal))
            {
                s.Status = 2;
                return s;
            }
            s.CommonCount++;
        }
        if (i < own.Length)
        {
            s.Status = 2;
            return s;
        }
        if (j >= chain.Count)
        {
            s.Status = 3;
            return s;
        }
        s.Head = chain[j++];
        if (j < chain.Count)
        {
            s._rest = chain.Slice(j);
            s.Status = 1;
        }
        else s.Status = 0;
        return s;
    }

    /// <summary>008451A0: a status other than 0 and 1.</summary>
    public readonly bool IsInvalid => Status != 0 && Status != 1;
}

/// <summary>The Lego node (base constructor 00729FC0, vtable 00B02F1C with the parent interface 00B02F10 at +8; the game
/// object's attachment controller ConstructClientObjectLegoAttachmentController 00401AFA derives from it, vtable 00B030A0
/// / 00B03094): +4 the reference count, +0xC the children by name (<see cref="EnbLegoHashMap{TValue}"/>), +0x24 the orphan
/// map, +0x3C its own path (00843B50 copies the constructor's), +0x50 the constructor's second argument, +0x54 the base id
/// (-1), +0x58 the Lego definition, +0x5C 1.0, +0x60 the radius (0), +0x64 / +0x65 two flags (1), +0x68 the render object,
/// +0x6C the ATTACH inverse (identity), +0x9C the parent. 00729FC0, 0072A7C0, 0072B000 (the 0072A7C0 closure, the
/// vtables).</summary>
public class EnbLegoNode
{
    /// <summary>ReportFailIfTriggered 00402C3E(message, file, line).</summary>
    public static Action<uint, uint, int>? ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;

    /// <summary>ReportAssertionFailure 0040AA51(expression, file, line).</summary>
    public static Action<uint, uint, int>? ReportAssertionFailure = EnbRetailReport.ReportAssertionFailure;

    /// <summary>0072A340 writes the node's own vtable 00B02F1C back first: from then on vt+0x48 is 0072CB90 also in
    /// a derived node.</summary>
    protected bool BaseVtable;

    /// <summary>+4 (00729FC0: 1).</summary>
    public int RefCount { get; private set; } = 1;

    /// <summary>+0xC: the children by name.</summary>
    public readonly EnbLegoHashMap<EnbLegoChildEntry> Children = new(0x64);

    /// <summary>+0x24 (0072FCC0(0x64)): the same string hash as +0xC (bucket 007302A0, grow 00731750, insert 0072E280 /
    /// 00730E80, erase 00730FB0), keyed by the name of the missing child, each entry holding the group of the nodes
    /// waiting for it; +0x38 its count.</summary>
    public readonly EnbLegoHashMap<EnbLegoOrphanEntry> Orphans = new(0x64);

    /// <summary>+0x3C: the node's own path.</summary>
    public readonly EnbStdVector<string> Path = new();

    /// <summary>+0x50: the constructor's second argument.</summary>
    public readonly int Value50;

    /// <summary>+0x54 (00729FC0: -1).</summary>
    public int BaseId = -1;

    /// <summary>+0x58</summary>
    public EnbLegoDefinition? Definition;

    /// <summary>+0x5C (00729FC0: 1.0f).</summary>
    public float Scale = 1f;

    /// <summary>+0x60</summary>
    public float Radius;

    /// <summary>+0x65 (00729FC0: 1): 0072D0E0 hands it to the child's vt+0x18.</summary>
    public bool Flag65 = true;

    /// <summary>+0x68</summary>
    public EnbRenderObjClass? RenderObject;

    /// <summary>+0x6C..+0x98: the ATTACH bone's inverse; 00729FC0 writes the identity (and 0072A7C0 copies DAT_00BF9330,
    /// which its static initializer 008C2000 makes the identity).</summary>
    public EnbMatrix3D AttachInverse = EnbMatrix3D.Identity;

    /// <summary>+0x9C: the parent (its interface at +8; vt+0x40 sets it, vt+0x44 clears it).</summary>
    public EnbLegoNode? Parent;

    /// <summary>00729FC0(path, value): the fields as listed.</summary>
    public EnbLegoNode(EnbBoneChainView path = default, int value50 = 0)
    {
        foreach (string name in path) Path.PushBack(name);
        Value50 = value50;
    }

    /// <summary>+4 += 1.</summary>
    public void AddRef() => RefCount++;

    /// <summary>The counted release: at 0 the destructor (vt+4(1)).</summary>
    public void Release()
    {
        if (--RefCount == 0) Destruct();
    }

    /// <summary>vt+4 0072A170 -> 0072A340: Children or the orphans not empty -> ReportAssertionFailure(\"Children.empty()
    /// &amp;&amp; Orphans.empty()\" 00B95100, 00B950AC, 0x7A); 0072C8B0 into a local vector, +0x9C = 0, each collected node
    /// released; +0x68 released (0); +0x58 released (the registry keeps it); the path, then the maps freed.</summary>
    protected virtual void Destruct()
    {
        BaseVtable = true;
        if (Children.Count != 0 || Orphans.Count != 0)
            ReportAssertionFailure?.Invoke(0x00B95100, 0x00B950AC, 0x7A);
        var collected = new List<EnbLegoNode>();
        Collect(collected);
        Parent = null;
        foreach (var node in collected) node.Release();
        if (RenderObject is { } robj)
        {
            robj.ReleaseRef();
            RenderObject = null;
        }
        Definition = null;
    }

    /// <summary>vt+8 0072A5A0: +0x3C.</summary>
    public EnbStdVector<string> GetPath() => Path;

    /// <summary>vt+0x14 0072A6C0: +0x60 (FLD).</summary>
    public virtual float GetRadius() => Radius;

    /// <summary>vt+0x18 0072A6E0: nothing.</summary>
    public virtual void SetFlag(bool value) { }

    /// <summary>vt+0x24 0072AB80: +0x68 with a reference added.</summary>
    public EnbRenderObjClass? GetRenderObject()
    {
        RenderObject?.AddRef();
        return RenderObject;
    }

    /// <summary>vt+0x40 0072CAE0(parent): null -> ReportAssertionFailure(\"parent\" 00B9515C, 00B950AC, 599); one already
    /// set -> (\"!_Parent\" 00B76B44, 0x25A); +0x9C = parent.</summary>
    public void SetParent(EnbLegoNode? parent)
    {
        if (parent is null) ReportAssertionFailure?.Invoke(0x00B9515C, 0x00B950AC, 599);
        if (Parent is not null) ReportAssertionFailure?.Invoke(0x00B76B44, 0x00B950AC, 0x25A);
        Parent = parent;
    }

    /// <summary>vt+0x44 0072CB50: none -> ReportAssertionFailure(\"_Parent\" 00B95164, 00B950AC, 0x262); +0x9C = 0.</summary>
    public void ClearParent()
    {
        if (Parent is null) ReportAssertionFailure?.Invoke(0x00B95164, 0x00B950AC, 0x262);
        Parent = null;
    }

    /// <summary>vt+0x48 0072CB90: with a parent, its interface's slot 4 (0072D0C0) with this vt+8 (the path): the
    /// parent's 0072CC10.</summary>
    protected virtual void OnRadiusChanged() => Parent?.ChildRadiusChanged(GetPath());

    /// <summary>vt+0x4C 0072CBD0(0): +0x6C.</summary>
    public EnbMatrix3D GetAttachInverse() => AttachInverse;

    /// <summary>Parent interface slot 4 0072D0C0(path): 0072CC10 on the node (the interface is at +8).</summary>
    public void ChildRadiusChanged(EnbBoneChainView childPath) => UpdateRadius();

    /// <summary>Parent interface slot 0 0072CE40(child path): s = 00844ED0(+0x3C, path); invalid (008451A0) ->
    /// ReportFailIfTriggered(\"split Is Invalid\" 00B9512C, 00B950AC, 0x2AB). Else the entry named by the head (0072EA00):
    /// none -> (00B95180, 0x2AE); no child -> (\"_child\" 00B76A1C, 0x2B3); no part -> (\"_knob\" 00B95178, 0x2B6); else
    /// on +0x68 (not tested for null): Release_Bone (vt+0xC0), Capture_Bone (vt+0xBC) and Control_Bone (vt+0xC8) of the
    /// part's bone with the child's vt+0x4C(0).</summary>
    public void ChildRenderObjectChanged(EnbBoneChainView childPath)
    {
        var split = EnbLegoPathSplit.Split(Path.AsSpan(), childPath);
        if (split.IsInvalid)
        {
            ReportFailIfTriggered?.Invoke(0x00B9512C, 0x00B950AC, 0x2AB);
            return;
        }
        var entry = Children.Find(split.Head);
        if (entry is null)
        {
            ReportFailIfTriggered?.Invoke(0x00B95180, 0x00B950AC, 0x2AE);
            return;
        }
        if (entry.Child is not { } child)
        {
            ReportFailIfTriggered?.Invoke(0x00B76A1C, 0x00B950AC, 0x2B3);
            return;
        }
        if (entry.Part is not { } part)
        {
            ReportFailIfTriggered?.Invoke(0x00B95178, 0x00B950AC, 0x2B6);
            return;
        }
        var robj = RenderObject!;
        int bone = part.BoneIndex;
        robj.ReleaseBone(bone);
        robj.CaptureBone(bone);
        robj.ControlBone(bone, child.GetAttachInverse(), false);
    }

    /// <summary>vt+0x20 0072A7C0(id, robj): +0x58 = 0072D3E0(id) (the old released), +0x54 = id, +0x60 = its +0x20
    /// (0.0f 00AE7244 without). Each +0xC entry in the map's order: with a part, 0072D2A0(child, the OLD +0x68, part);
    /// the part = 0072DDA0(+0x58, entry name) (+0x58 not tested for null); found -> 0072D0E0(entry, robj, part). Then
    /// robj referenced, the old +0x68 released, +0x68 = robj; +0x6C = robj ? the ATTACH (*00B95070) bone transform
    /// (vt+0xB8) inverted (008C2BC0 -> 008C2BD0): the identity DAT_00BF9330 (008C2000); 0072CC10; with a
    /// parent, its interface's slot 0 (0072CE40) with this vt+8 (the path).</summary>
    public void SetRenderObject(int id, EnbRenderObjClass? robj)
    {
        Definition = EnbLegoDefinition.Get(id);
        BaseId = id;
        Radius = Definition?.Radius ?? 0f;
        foreach (var (name, entry) in Children.Entries())
        {
            if (entry.Part is not null) DetachChild(entry, RenderObject, entry.Part);
            entry.Part = Definition!.Find(name);
            if (entry.Part is not null) AttachChild(entry, robj, entry.Part);
        }
        robj?.AddRef();
        RenderObject?.ReleaseRef();
        RenderObject = robj;
        AttachInverse = robj is null ? EnbMatrix3D.Identity : robj.GetBoneTransform("ATTACH").OrthonormalInverse();
        UpdateRadius();
        Parent?.ChildRenderObjectChanged(GetPath());
    }

    /// <summary>0072D0E0(entry, robj, part) (thiscall RET 0xC): no child -> ReportFailIfTriggered(\"_child\" 00B76A1C,
    /// 00B950AC, 0x2C9); no part -> (\"_knob\" 00B95178, 0x2CA). The child's vt+0x18(+0x65); with robj: the part's bone
    /// (+0x18) Capture_Bone (vt+0xBC), Control_Bone (vt+0xC8, two arguments pushed) with the child's vt+0x4C(0); the
    /// child's render object (vt+0x24, referenced): set -> robj vt+0x80(it, the part's name +0xC) and the child's
    /// vt+0x40(this); released.</summary>
    private void AttachChild(EnbLegoChildEntry entry, EnbRenderObjClass? robj, EnbLegoDefinitionPart? part)
    {
        if (entry.Child is not { } child)
        {
            ReportFailIfTriggered?.Invoke(0x00B76A1C, 0x00B950AC, 0x2C9);
            return;
        }
        if (part is null)
        {
            ReportFailIfTriggered?.Invoke(0x00B95178, 0x00B950AC, 0x2CA);
            return;
        }
        child.SetFlag(Flag65);
        if (robj is null) return;
        int bone = part.BoneIndex;
        robj.CaptureBone(bone);
        robj.ControlBone(bone, child.GetAttachInverse(), false);
        var childObject = child.GetRenderObject();
        if (childObject is not null)
        {
            robj.AddSubObjectToBone(childObject, part.Name);
            child.SetParent(this);
        }
        childObject?.ReleaseRef();
    }

    /// <summary>0072D2A0(entry, robj, part): no child -> ReportFailIfTriggered(\"_child\" 00B76A1C, 00B950AC, 0x2E9); no
    /// part -> (\"_knob\" 00B95178, 0x2EA). With robj: Release_Bone (vt+0xC0) of the part's bone, robj vt+0x6C(the child's
    /// vt+0x24 render object; null removes nothing, 0098E0F0), that reference released, the child's vt+0x44.</summary>
    private static void DetachChild(EnbLegoChildEntry entry, EnbRenderObjClass? robj, EnbLegoDefinitionPart? part)
    {
        if (entry.Child is not { } child)
        {
            ReportFailIfTriggered?.Invoke(0x00B76A1C, 0x00B950AC, 0x2E9);
            return;
        }
        if (part is null)
        {
            ReportFailIfTriggered?.Invoke(0x00B95178, 0x00B950AC, 0x2EA);
            return;
        }
        if (robj is null) return;
        robj.ReleaseBone(part.BoneIndex);
        var childObject = child.GetRenderObject();
        if (childObject is not null) robj.RemoveSubObject(childObject);
        childObject?.ReleaseRef();
        child.ClearParent();
    }

    /// <summary>0072CC10: no +0x58 -> ReportFailIfTriggered(\"_BoneMap\" 00B9516C, 00B950AC, 0x27B), and when +0x60 is not
    /// 0.0f (FCOMP, TEST AH,0x40) +0x60 = 0 and vt+0x48. Else c = the definition's +0x20, r = 0; no +0x68: +0x60 = c,
    /// vt+0x48. Else each +0xC entry with a part: the bone (vt+0xB8, the entry's name) translation b and the render
    /// object's (00941E60: Validate_Transform, +0x28 / +0x38 / +0x48) t; d = (dz*dz + dy*dy) + dx*dx (t - b) stored, FSQRT
    /// stored; v = the child's vt+0x14 + that; v above r (TEST AH,0x41) -> r = v. Last +0x60 = c above r ? c: r, then
    /// vt+0x48.</summary>
    public void UpdateRadius()
    {
        if (Definition is not { } definition)
        {
            ReportFailIfTriggered?.Invoke(0x00B9516C, 0x00B950AC, 0x27B);
            if (!(Radius == 0f || float.IsNaN(Radius)))
            {
                Radius = 0f;
                OnRadiusChanged();
            }
            return;
        }
        float c = definition.Radius;
        float r = 0f;
        if (RenderObject is not { } robj)
        {
            Radius = c;
            OnRadiusChanged();
            return;
        }
        foreach (var (name, entry) in Children.Entries())
        {
            if (entry.Part is null) continue;
            var bt = robj.GetBoneTransform(name);
            float bx = bt.M14, by = bt.M24, bz = bt.M34;
            robj.ValidateTransform();
            var t = robj.Transform;
            float dx = t.M14 - bx;
            float dy = t.M24 - by;
            float dz = t.M34 - bz;
            float d2 = dz * dz + dy * dy;
            d2 += dx * dx;
            float len = MathF.Sqrt(d2);
            float v = entry.Child!.GetRadius() + len;
            if (v > r) r = v;
        }
        Radius = c > r ? c : r;
        OnRadiusChanged();
    }

    /// <summary>vt+0x38 0072C8B0(out vector): each +0xC entry in the map's order: the child's vt+0x38(out); with
    /// a part 0072D2A0(child, +0x68, part); the child appended (0072F950, a reference). The map emptied (00730E00; each
    /// entry's part and child released, 0072E740). Each +0x24 entry's nodes appended; that map emptied (0072E820), +0x38 =
    /// 0. Last 0072CC10.</summary>
    public void Collect(List<EnbLegoNode> collected)
    {
        foreach (var (_, entry) in Children.Entries())
        {
            var child = entry.Child!;
            child.Collect(collected);
            if (entry.Part is not null) DetachChild(entry, RenderObject, entry.Part);
            child.AddRef();
            collected.Add(child);
        }
        Children.Clear(static e =>
        {
            e.Part = null;
            var child = e.Child;
            e.Child = null;
            child?.Release();
        });
        foreach (var (_, orphan) in Orphans.Entries())
            foreach (var node in orphan.Group!.Nodes)
            {
                node.AddRef();
                collected.Add(node);
            }
        Orphans.Clear(static e =>
        {
            var group = e.Group;
            e.Group = null;
            group?.Destroy();
        });
        UpdateRadius();
    }

    /// <summary>vt+0xC 0072A5C0: +0x5C (FLD).</summary>
    public virtual float GetScale() => Scale;

    /// <summary>vt+0x10 0072A5E0(s): s compared with +0x5C (FCOMP, TEST AH,0x40: equal or unordered does nothing); else
    /// each +0xC child in the map's order vt+0x10(s), then 0072CC10. +0x5C itself is not written.</summary>
    public virtual void SetScale(float scale)
    {
        if (!(scale < Scale || scale > Scale)) return;
        foreach (var (_, entry) in Children.Entries())
            entry.Child!.SetScale(scale);
        UpdateRadius();
    }

    /// <summary>vt+0x3C 0072CBF0: nothing.</summary>
    public virtual unsafe void SetName(byte* name) { }

    /// <summary>vt+0x1C 0072A700: each +0xC entry in the map's order, its child's vt+0x1C.</summary>
    public virtual void Update()
    {
        foreach (var (_, entry) in Children.Entries())
            entry.Child!.Update();
    }

    /// <summary>vt+0x28 0072ABB0(out, chain): an empty chain (00407F31) -> none. s = 00844ED0(+0x3C, chain): invalid ->
    /// ReportFailIfTriggered("split Is Invalid" 00B9512C, 00B950AC, 0x102), none. The child c named by the head
    /// (0072EAD0). Status 0: c, referenced, or none. Status 1: c -> c's vt+0x28(out, chain); no c: the +0x24 entry of the
    /// head (0072F0D0), none -> none; else the first node of its group whose path (vt+8) equals the chain (00844210: same
    /// count, each name the same bytes and length), referenced, or none.</summary>
    public virtual EnbLegoNode? FindChild(EnbBoneChainView chain)
    {
        if (chain.Count == 0) return null;
        var split = EnbLegoPathSplit.Split(Path.AsSpan(), chain);
        if (split.IsInvalid)
        {
            ReportFailIfTriggered?.Invoke(0x00B9512C, 0x00B950AC, 0x102);
            return null;
        }
        var entry = Children.Find(split.Head);
        if (split.Status == 0)
        {
            entry?.Child?.AddRef();
            return entry?.Child;
        }
        if (entry is not null) return entry.Child!.FindChild(chain);
        if (Orphans.Find(split.Head) is not { } orphan) return null;
        var group = orphan.Group!;
        foreach (var node in group.Nodes)
            if (SameChain(node.GetPath(), chain))
            {
                node.AddRef();
                return node;
            }
        return null;
    }

    /// <summary>vt+0x30 0072B7F0(child): s = 00844ED0(+0x3C, the child's vt+8 path); invalid ->
    /// ReportFailIfTriggered(00B9512C, 00B950AC, 0x16F). The +0xC entry e of the head (0072EA00). Status 0 without e: the
    /// part 0072DDA0(+0x58, head) (none without +0x58), a new entry (0072EBA0 / 00730C10) holding the child (a reference)
    /// and the part; with the part 0072D0E0 and 0072CC10; then the +0x24 entry of the head (0072F000): with one, no group
    /// -> ReportFailIfTriggered("child_orphan_data" 00B95144, 00B950AC, 0x1B0); else the entry erased (00730FB0) and each
    /// node of the group handed to the child's vt+0x30, the group released. Status 0 with e: the old child's vt+0x38 into a
    /// local vector; a part -> 0072D2A0 (on the old child); e's child = the new one (the old released); a part -> 0072D0E0
    /// and 0072CC10 (the part is kept, not re-found); each collected node to the new child's vt+0x30, the vector released.
    /// Status 1 with e: e's child vt+0x30(child). Status 1 without e: the +0x24 entry of the head (0072E280, a new group
    /// 0x18 (vtable 00B02FE8, an empty node vector) when it has none) and the child appended to its group (0072ED40, a
    /// reference).</summary>
    public virtual void AddChild(EnbLegoNode child)
    {
        var split = EnbLegoPathSplit.Split(Path.AsSpan(), child.GetPath());
        if (split.IsInvalid)
        {
            ReportFailIfTriggered?.Invoke(0x00B9512C, 0x00B950AC, 0x16F);
            return;
        }
        var entry = Children.Find(split.Head);
        if (split.Status == 0)
        {
            if (entry is null)
            {
                var part = Definition?.Find(split.Head);
                var added = Children.GetOrAdd(split.Head, static () => new EnbLegoChildEntry());
                child.AddRef();
                added.Child = child;
                added.Part = part;
                if (part is not null)
                {
                    AttachChild(added, RenderObject, part);
                    UpdateRadius();
                }
                if (Orphans.Find(split.Head) is { } orphan)
                {
                    if (orphan.Group is not { } group)
                    {
                        ReportFailIfTriggered?.Invoke(0x00B95144, 0x00B950AC, 0x1B0);
                        return;
                    }
                    Orphans.Remove(split.Head);
                    orphan.Group = null;
                    foreach (var node in group.Nodes)
                        child.AddChild(node);
                    group.Destroy();
                }
                return;
            }
            var collected = new List<EnbLegoNode>();
            var old = entry.Child!;
            old.Collect(collected);
            if (entry.Part is not null) DetachChild(entry, RenderObject, entry.Part);
            child.AddRef();
            entry.Child = child;
            old.Release();
            if (entry.Part is not null)
            {
                AttachChild(entry, RenderObject, entry.Part);
                UpdateRadius();
            }
            foreach (var node in collected)
                child.AddChild(node);
            foreach (var node in collected)
                node.Release();
            return;
        }
        if (entry is not null)
        {
            entry.Child!.AddChild(child);
            return;
        }
        var slot = Orphans.GetOrAdd(split.Head, static () => new EnbLegoOrphanEntry());
        slot.Group ??= new EnbLegoOrphanGroup();
        child.AddRef();
        slot.Group.Nodes.Add(child);
    }

    /// <summary>vt+0x34 0072C1D0(out, chain): s = 00844ED0(+0x3C, chain); invalid -> ReportFailIfTriggered(00B9512C,
    /// 00B950AC, 0x1E1), none. The +0xC entry e of the head (0072EA00). Status 0 without e: none. Status 0 with e: a new
    /// group; the old child's vt+0x38 into its vector; a group that is not empty (0072ED10) becomes the +0x24 entry of
    /// the head (00730E80; a group already there is released); a part -> 0072D2A0 and 0072CC10; e erased (00730D40); the
    /// old child returned (the reference the entry held). Status 1 with e: e's child vt+0x34(out, chain). Status 1
    /// without e: the +0x24 entry of the head (0072F000), none -> none; else the first node of its group whose path
    /// equals the chain (00844210) is taken out (00731270 / 0072EF40), the entry erased (00730FB0) when the group is left
    /// empty, and returned; no such node -> none.</summary>
    public virtual EnbLegoNode? RemoveChild(EnbBoneChainView chain)
    {
        var split = EnbLegoPathSplit.Split(Path.AsSpan(), chain);
        if (split.IsInvalid)
        {
            ReportFailIfTriggered?.Invoke(0x00B9512C, 0x00B950AC, 0x1E1);
            return null;
        }
        var entry = Children.Find(split.Head);
        if (split.Status == 0)
        {
            if (entry is null) return null;
            var old = entry.Child!;
            var group = new EnbLegoOrphanGroup();
            old.Collect(group.Nodes);
            if (group.Nodes.Count != 0)
            {
                var slot = Orphans.GetOrAdd(split.Head, static () => new EnbLegoOrphanEntry());
                var previous = slot.Group;
                slot.Group = group;
                previous?.Destroy();
            }
            if (entry.Part is not null)
            {
                DetachChild(entry, RenderObject, entry.Part);
                UpdateRadius();
            }
            entry.Child = null;
            entry.Part = null;
            Children.Remove(split.Head);
            return old;
        }
        if (entry is not null) return entry.Child!.RemoveChild(chain);
        if (Orphans.Find(split.Head) is not { } orphan) return null;
        var nodes = (orphan.Group!).Nodes;
        for (int i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            if (!SameChain(node.GetPath(), chain)) continue;
            nodes.RemoveAt(i);
            if (nodes.Count == 0)
            {
                Orphans.Remove(split.Head);
                orphan.Group = null;
            }
            return node;
        }
        return null;
    }

    /// <summary>00844210: the same count and each name the same bytes and length.</summary>
    internal static bool SameChain(EnbBoneChainView a, EnbBoneChainView b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
        return true;
    }

    /// <summary>vt+0x2C 0072B000(out, chain) (thiscall RET 8; thunk 004026B7). An empty chain (00407F31): the render
    /// object's (+0x68) Validate_Transform (vt+0x4C) and its +0x1C; none: ReportFailIfTriggered(\"_RenderObject\" 00B76D58,
    /// 00B950AC, 0x13A) and the identity DAT_00BF9330. Else s = 00844ED0(+0x3C, chain): invalid (008451A0) ->
    /// ReportFailIfTriggered(\"split Is Invalid\" 00B9512C, 00B950AC, 0x141), then the +0x68 transform (none: 0x142 and the
    /// identity). Valid: the child c named by the head (0072EAD0 on +0xC); status 1 with c: c's vt+0x2C(out, the whole
    /// chain). Otherwise: no +0x68 -> 0x153 and the identity; no +0x58 -> the +0x68 transform; else the part 0072DDA0(+0x58,
    /// head): found -> +0x68 vt+0xB4(part +0x18), none -> +0x68 vt+0xB8(head).</summary>
    public virtual EnbMatrix3D GetChainTransform(EnbBoneChainView chain)
    {
        if (chain.Count == 0)
            return OwnTransform(0x13A);
        var split = EnbLegoPathSplit.Split(Path.AsSpan(), chain);
        if (split.IsInvalid)
        {
            ReportFailIfTriggered?.Invoke(0x00B9512C, 0x00B950AC, 0x141);
            return OwnTransform(0x142);
        }
        var child = Children.Find(split.Head)?.Child;
        if (split.Status != 0 && child is not null)
            return child.GetChainTransform(chain);
        if (RenderObject is not { } robj)
        {
            ReportFailIfTriggered?.Invoke(0x00B76D58, 0x00B950AC, 0x153);
            return EnbMatrix3D.Identity;
        }
        if (Definition is not { } definition)
        {
            robj.ValidateTransform();
            return robj.Transform;
        }
        var part = definition.Find(split.Head);
        return part is not null ? robj.GetBoneTransform(part.BoneIndex) : robj.GetBoneTransform(split.Head);
    }

    private EnbMatrix3D OwnTransform(int line)
    {
        if (RenderObject is { } robj)
        {
            robj.ValidateTransform();
            return robj.Transform;
        }
        ReportFailIfTriggered?.Invoke(0x00B76D58, 0x00B950AC, line);
        return EnbMatrix3D.Identity;
    }
}
