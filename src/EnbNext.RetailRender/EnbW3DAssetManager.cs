using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>WW3DAssetManager's prototype table ("WW3DAssetManager::Load_Prototype", "::Create_Render_Obj"): the
/// prototype vector at +0x1C (array +0x20, count +0x2C) and 4096 hash buckets at +0x34 chained through the prototype's
/// +0x04. One instance per client, made by its owner (the game's is EnbGameAssetManager, ENBAssetManager 00AEA5C8).</summary>
public class EnbW3DAssetManager
{
    private const int BucketMask = 0xFFF;
    private static readonly uint[] CrcTable = BuildCrcTable();

    /// <summary>The built-in prototype at 00BFAEA8, a retail global: that of a null object (00941580, by the static initializer 0091C290) with the name "NULL" (00B6F588).</summary>
    public static readonly EnbPrototypeClass NullPrototype = new EnbNullPrototype([.. new byte[0x10], .. "NULL"u8, .. new byte[0x1C]]);

    /// <summary>+0x34: 4096 bucket heads.</summary>
    public EnbPrototypeClass?[] Buckets = new EnbPrototypeClass?[4096];
    /// <summary>+0x20 / count +0x2C (the vector at +0x1C), in insertion order. Only the thread of the frame goes here; the loader's reads pictures.</summary>
    public readonly EnbHandleVector<EnbPrototypeClass> Prototypes = new();
    /// <summary>+0x04 (vtable 00B10B54, data +0x08, count +0x14): the prototype loaders, in list order, as the constructor
    /// 0091C2C0 adds them (0091F2F0 five times, then four inline adds): 00C011A4 mesh (0x0), 00C011A8 (vtable 00B1114C,
    /// 0x300), 00C0B74C (00B134D8, 0x420), 00C0BB44 (00B13F44, 0x740), 00C0B748 HLOD (00B13214, 0x700), 00C0BCC8 (00B13FEC,
    /// 0x400), 00C0BCC4 (00B13F50, 0x600), 00C011DC (00B11368, 0x750), 00C07520 (00B12380, 0x900). Each loader's chunk id
    /// is its own, so Load_Prototype's first match does not depend on the order; the ones not ported yet are added by
    /// their own ports.</summary>
    public readonly EnbDynamicVectorClass<IEnbPrototypeLoader?> PrototypeLoaders = new();

    /// <summary>0091C2C0: the loader vector +0x04 made with 0x20 slots (009200F0) and the step 0x10, the prototype vector
    /// +0x1C (vtable 00B10B3C) with 0x100 slots (00920140) and the step 0x20; then the loader list in retail's order without two that no installed file needs, the LOD models (0x400) and the shader meshes (0xB00) (the mesh loader 00C011A4, the hierarchy-model loader 00C011A8, the
    /// collection loader 00C0B74C, the box loader
    /// 00C0BB44, the HLOD loader 00C0B748, the LOD-model loader 00C0BCC8, the aggregate loader 00C0BCC4, the null-object
    /// loader 00C011DC and the dazzle loader 00C07520); last 00A07D30 (at 0091C4E3) registers the ShdMesh loader 00C406C8 (vt+0x58).</summary>
    public EnbW3DAssetManager()
    {
        PrototypeLoaders.Resize(0x20);
        Prototypes.Resize(0x100);
        PrototypeLoaders.GrowthStep = 0x10;
        Prototypes.GrowthStep = 0x20;
        PrototypeLoaders.Add(EnbMeshLoader.Instance);
        PrototypeLoaders.Add(EnbHModelPrototypeLoader.Instance);
        PrototypeLoaders.Add(EnbCollectionPrototypeLoader.Instance);
        PrototypeLoaders.Add(EnbBoxPrototypeLoader.Instance);
        PrototypeLoaders.Add(EnbHLodLoader.Instance);
        PrototypeLoaders.Add(EnbAggregatePrototypeLoader.Instance);
        PrototypeLoaders.Add(EnbNullPrototypeLoader.Instance);
        PrototypeLoaders.Add(EnbDazzlePrototypeLoader.Instance);
    }

    /// <summary>vt+0x58 Register_Prototype_Loader 0091EC00(loader): the loader vector's add (+0x04): appended when the
    /// count +0x14 is below the capacity +0x0C, else after the vector's vt+8 grows it by the growth step +0x18 (only when
    /// +0x11 is set or the vector is empty, and the step is above 0); otherwise nothing. The game adds three loaders this
    /// way after the manager is made (00442E55..00442E84, the manager at 00BDADC0): 00BFAE1C (vtable 00B10918, Chunk_Type
    /// 009142F0 = 0x500), 00BFA960 (00B10910, 009134E0 = 0x742), 00BFA954 (00B106D8, 0090E560 = 0x741).</summary>
    public void RegisterPrototypeLoader(IEnbPrototypeLoader? loader) => PrototypeLoaders.Add(loader);

    /// <summary>The tail of 00442AC0 (00442E56..00442E83): Register_Prototype_Loader (vt+0x58) on the manager 00BDADC0
    /// with the emitter loader 00BFAE1C, the ring loader 00BFA960 and the sphere loader 00BFA954, in that order.</summary>
    public void RegisterGamePrototypeLoaders()
    {
        RegisterPrototypeLoader(EnbParticleEmitterPrototypeLoader.Instance);
        RegisterPrototypeLoader(EnbRingPrototypeLoader.Instance);
        RegisterPrototypeLoader(EnbSpherePrototypeLoader.Instance);
    }

    /// <summary>Load_Prototype 0091D370: the first loader (in list order, null entries skipped) whose Chunk_Type is the
    /// current chunk's id loads it, and only that one. False when there is none, when it returns no prototype, or when a
    /// prototype of that name exists already (vt+0x18), after destroying the new one (vt+0(1)). Otherwise the prototype is added (bucket head, then the vector) and true.</summary>
    public bool LoadPrototype(EnbChunkLoadClass loader)
    {
        uint id = loader.CurChunkId();
        IEnbPrototypeLoader? chosen = null;
        foreach (var candidate in PrototypeLoaders)
            if (candidate is not null && candidate.ChunkType() == id) { chosen = candidate; break; }
        if (chosen?.Load(loader) is not { } prototype) return false;
        if (RenderObjExists(prototype.GetName() ?? ""))
        {
            prototype.Destroy();
            return false;
        }
        AddPrototype(prototype);
        return true;
    }

    /// <summary>Render_Obj_Exists 0091D730 (vt+0x18): "NULL" (00B6F588, any case) always exists; else the bucket walk.</summary>
    public bool RenderObjExists(ReadOnlySpan<char> name)
        => EnbInfluenceRoom.AsciiEqualsIgnoreCase(name, "NULL") || FindPrototype(name) is not null;

    /// <summary>009E53A0(name, seed 0): reflected CRC-32 (polynomial 0xEDB88320, table 00BCAB9C) over each char's low byte
    /// upper-cased as the C locale does (toupper 00A2850B), register ~seed, result complemented.</summary>
    public static uint HashName(ReadOnlySpan<char> name)
    {
        uint crc = ~0u;
        foreach (char c in name)
        {
            byte b = (byte)c;
            if (b is >= (byte)'a' and <= (byte)'z') b -= 0x20;
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }
        return ~crc;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint value = i;
            for (int bit = 0; bit < 8; bit++) value = (value & 1) != 0 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
            table[i] = value;
        }
        return table;
    }

    /// <summary>The add part of 0091D370 (after its vt+0x18 check found the name new): head insertion in the bucket, then
    /// the vector (a prototype it cannot take is only in the bucket).</summary>
    public void AddPrototype(EnbPrototypeClass prototype)
    {
        int bucket = (int)(HashName(prototype.GetName() ?? "") & BucketMask);
        prototype.NextInBucket = Buckets[bucket];
        Buckets[bucket] = prototype;
        Prototypes.Add(prototype);
    }

    /// <summary>0091EDE0(name): none for null; "NULL" (00B6F588, any case) is the built-in prototype, any other name the
    /// first of its bucket's chain that matches case-insensitively (none: nothing); found -> 0091ED10, then its vt+0(1)
    /// (a .NET prototype is dropped).</summary>
    public void RemovePrototype(string? name)
    {
        if (name is null) return;
        EnbPrototypeClass? prototype;
        if (EnbInfluenceRoom.AsciiEqualsIgnoreCase(name, "NULL")) prototype = NullPrototype;
        else
        {
            prototype = FindPrototype(name);
            if (prototype is null) return;
        }
        if (prototype is not null) UnlinkPrototype(prototype);
    }

    /// <summary>0091ED10(prototype): its name's bucket walked with the previous entry; the first entry whose name matches
    /// is unlinked (the bucket head or the previous entry's chain), and the walk stops; then the vector's index of the
    /// prototype (vt+0x10 of +0x1C, by pointer) removed with the later entries moved down.</summary>
    public void UnlinkPrototype(EnbPrototypeClass prototype)
    {
        string name = prototype.GetName() ?? "";
        int bucket = (int)(HashName(name) & BucketMask);
        EnbPrototypeClass? previous = null;
        bool found = false;
        for (var current = Buckets[bucket]; current is not null && !found; current = current.NextInBucket)
        {
            if (EnbInfluenceRoom.AsciiEqualsIgnoreCase(current.GetName(), name))
            {
                if (previous is null) Buckets[bucket] = current.NextInBucket;
                else previous.NextInBucket = current.NextInBucket;
                found = true;
            }
            previous = current;
        }
        Prototypes.DeleteValue(prototype);
    }

    /// <summary>The bucket walk of 0091D4B0: the first prototype whose name (vt+0x04) matches case-insensitively.</summary>
    public EnbPrototypeClass? FindPrototype(ReadOnlySpan<char> name)
    {
        for (var prototype = Buckets[HashName(name) & BucketMask]; prototype is not null; prototype = prototype.NextInBucket)
            if (EnbInfluenceRoom.AsciiEqualsIgnoreCase(prototype.GetName(), name)) return prototype;
        return null;
    }

    /// <summary>DAT_00BFAEE0: the asset manager the loaders call through (set by its owner, as RunClient stores it).</summary>
    public static EnbW3DAssetManager? Instance;

    /// <summary>The device globals the texture code reads (set by the owner).</summary>
    public EnbDX8Wrapper? Dx8;

    /// <summary>+0x407C: the texture name table; a value is a counted pointer to the texture. A texture can stand in it more
    /// than once.</summary>
    public EnbHashTemplateClass<EnbManagedRef> TextureTable = new();

    /// <summary>0048E940 on a lowered name: shorter than 8 bytes h = b + h * 38 per byte; else v = the little-endian dword at
    /// length - 8 and h = (v &gt;&gt; 5) + (v &gt;&gt; 10) + v + (v &gt;&gt; 20). Case is not folded (uint wraparound).</summary>
    public static uint TextureNameHash(ReadOnlySpan<char> name)
    {
        int length = name.Length;
        if (length < 8)
        {
            uint h = 0;
            foreach (char c in name) h = (byte)c + h * 38;
            return h;
        }
        uint v = (uint)((byte)name[length - 8] | (byte)name[length - 7] << 8 | (byte)name[length - 6] << 16 | (byte)name[length - 5] << 24);
        return (v >> 5) + (v >> 10) + v + (v >> 20);
    }

    /// <summary>Get_Texture 0091DE00 (vt+0x30 of 00AEA5C8): format 0x11 forces one mip; a null or empty name returns null;
    /// the name lowered with _strlwr (C locale); with buckets, the chain of its bucket compared exactly; a miss makes a
    /// TextureClass with the lowered name (0x6C, 0094B3D0), grows the table (0048FA10) when no entry is unused, takes the
    /// first unused entry and links it at the head of its bucket; the texture's reference count + 1.</summary>
    public EnbTextureClass? GetTexture(ReadOnlySpan<char> name, int mipLevels, int format, bool allowCompression)
    {
        if (format == 0x11) mipLevels = 1;
        if (name.IsEmpty) return null;
        var dx8 = Dx8!;
        var key = EnbStringClass.LoweredCopy(name);
        var texture = FindTexture(in key);
        if (texture is null)
        {
            texture = new EnbTextureClass(dx8, EnbAssetStatistics.Lower(name), mipLevels, format, allowCompression);
            AddTexture(in key, texture);
        }
        texture.RefCount++;
        key.Free();
        return texture;
    }

    /// <summary>0048B7B0(name, hsv, mips) (thiscall on the manager) outside the 1.0 / 0.01 / 0.01 window (the caller tests
    /// it): a null or empty name gives null. Else the key of the name (RecolorKey: copied to local_30c, lowered by
    /// 00A27F25, "#%s!H%gS%gV%g" 00B71F54 of it and the three shifts as doubles into local_20c) looked up in the +0x407C
    /// table (0048F8D0); a hit gets reference + 1 and is returned. A miss: the name copied and lowered again, the table
    /// walked for it (bucket 0048E940 &amp; +0x4088 - 1, strcmp); not there: a TextureClass (0x6C) 0094B3D0(the lowered
    /// name, no full path, mips, format 0, compression 1) linked at the head of its name's bucket in the first unused entry
    /// (the table grown by 0048FA10 when there is none), its count left at 1 (the table's). Then 0048CB40(the plain
    /// texture, hsv): its result returned; null: the plain texture's reference + 1 and it returned. The profiler scope
    /// "ENBAssetManager::Get_Texture_with_HSV" (behind 00C40488) is not ported.</summary>
    public EnbTextureClass? GetTextureWithHsv(string? name, ReadOnlySpan<float> hsv, int mipLevels)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var shifted = FindRecoloredTexture(name, hsv);
        if (shifted is not null) return shifted;
        var lowered = EnbStringClass.LoweredCopy(name);
        var plain = FindTexture(in lowered);
        if (plain is null)
        {
            plain = new EnbTextureClass(Dx8!, EnbAssetStatistics.Lower(name), mipLevels, 0, true);
            AddTexture(in lowered, plain);
        }
        lowered.Free();
        shifted = RecolorTexture(plain, hsv);
        if (shifted is not null) return shifted;
        plain.RefCount++;
        return plain;
    }

    private unsafe EnbTextureClass? FindTexture(in EnbStringClass key)
    {
        int entry = TextureTable.Find(in key);
        return entry == -1 ? null : TextureTable.Entries[entry].Value.Get<EnbTextureClass>();
    }

    // 0091DE00, 0048B7B0 and 0048CB40 have it inline: an unused entry (0048FA10 when there is none) at the head of the key's bucket.
    // The count the texture has from its constructor is the table's.
    private void AddTexture(in EnbStringClass key, EnbTextureClass texture)
    {
        var value = default(EnbManagedRef);
        value.TakeOver(texture);
        TextureTable.Add(in key, value);
    }

    /// <summary>The textures as the table's walkers (0094B770, 00918CB0, 00918DA0) see them: bucket by bucket, each chain from its head.</summary>
    public TextureWalk WalkTextures() => new(this);

    /// <summary>The walk, for foreach. It reads the next link after the caller is done with a texture.</summary>
    public unsafe struct TextureWalk(EnbW3DAssetManager manager)
    {
        private int _bucket = -1, _entry = -1;

        public readonly TextureWalk GetEnumerator() => this;

        public readonly EnbTextureClass Current => manager.TextureTable.Entries[_entry].Value.Get<EnbTextureClass>()!;

        public bool MoveNext()
        {
            if (_entry != -1) _entry = manager.TextureTable.Entries[_entry].Next;
            while (_entry == -1)
            {
                if (++_bucket >= manager.TextureTable.Capacity) return false;
                _entry = manager.TextureTable.Buckets[_bucket];
            }
            return true;
        }
    }

    [System.Runtime.CompilerServices.InlineArray(0x100)]
    private struct TextureBatch
    {
        private EnbTextureClass? _first;
    }

    /// <summary>+0x4058: the reference-counted list WW3D's asset manager keeps its Font3D data in (vtable
    /// 00B10B08, the head +0x405C, the tail +0x4060), newest first. Add_Font3DData 0091E980 fills it.</summary>
    public readonly EnbSList<EnbRefCountClass> Font3DDatas = new();

    /// <summary>Free_Assets, vt+0x10 of 00AEA5C8 = 0048F2C0 (thunk 0040C7D9): the prototypes (+0x20, count +0x2C) from
    /// the last to the first, each removed from the vector (the later entries moved down) and then, when not null,
    /// destroyed (vt+0 with 1); the 0x1000 buckets (+0x34) zeroed; the animations freed (00964BE0 on +0x404C); the trees
    /// freed (00964090 on +0x38); then 0091D200: vt+0x38 (0048F1A0) and vt+0x70 (0091EA10).</summary>
    public void FreeAssets()
    {
        FreePrototypes();
        ReleaseUnusedTextures();
        ReleaseUnusedFont3DDatas();
    }

    // The part that 0048F2C0 and 0091D150 share: the prototypes, the buckets, the animations and the trees.
    private void FreePrototypes()
    {
        int i = Prototypes.Count;
        while (i-- > 0)
        {
            var prototype = Prototypes[i];
            Prototypes.DeleteAt(i);
            prototype?.Destroy();
        }
        Array.Clear(Buckets);
        HAnims.FreeAll();
        HTrees.FreeAll();
    }

    /// <summary>vt+0xC = 0091D150, which RunClient calls at 005278BA before the destructor and the destructor calls again: the prototypes,
    /// the animations and the trees as Free_Assets, then vt+0x34 0091E000, vt+0x6C 0091E9D0 and vt+0x74 0091EB80 (it releases the counted
    /// entries of the vector +0x4064, which the port does not have: nothing ported fills it).</summary>
    public void FreeAllAssets()
    {
        FreePrototypes();
        ReleaseAllTextures();
        while (Font3DDatas.RemoveHead() is { } data) data.ReleaseRef();
    }

    /// <summary>vt+0x34 = 0091E000: the texture of every entry released once, bucket by bucket in chain order; then every chain goes
    /// in front of the free list.</summary>
    public unsafe void ReleaseAllTextures()
    {
        for (int b = 0; b < TextureTable.Capacity; b++)
            for (int entry = TextureTable.Buckets[b]; entry != -1; entry = TextureTable.Entries[entry].Next)
                TextureTable.Entries[entry].Value.Release();
        TextureTable.Clear();
    }

    /// <summary>The destructor: vt+0 with 1, called by RunClient at 005278E2 -> 0048B0D0 -> 0091C530: the object +0x4078 (009A64B0; not ported),
    /// vt+0xC again, 00BFAEE0 = 0, the buckets, the texture table's two blocks with its names, the vector +0x4064, the nodes of the Font3D list,
    /// the animation manager 00964860, the tree manager 00963F00, the prototype and loader vectors.</summary>
    public void Destroy()
    {
        FreeAllAssets();
        if (ReferenceEquals(Instance, this)) Instance = null;
        TextureTable.Destruct();
        Font3DDatas.RemoveAll();
        HAnims.FreeAll();
        HTrees.Destroy();
        Prototypes.Clear();
        PrototypeLoaders.Clear();
        Statistics.Destroy(); // the port's own: 00C0C8D8 lives as long as retail's process
    }

    /// <summary>vt+0x38 of 00AEA5C8 = 0048F1A0 (thunk 0040F9F7): no non-empty bucket (+0x407C, capacity +0x4088) ends it;
    /// else the table is walked from the first non-empty bucket, bucket by bucket in chain order, collecting the textures
    /// (+8 of the entry) whose reference count is 1, at most 0x100 (a full batch stops the walk); none collected ends it;
    /// else 0048ECA0(batch, n) and the walk starts again.</summary>
    public unsafe void ReleaseUnusedTextures()
    {
        TextureBatch batch = default;
        while (true)
        {
            int capacity = TextureTable.Capacity;
            int b = 0;
            while (b < capacity && TextureTable.Buckets[b] == -1) b++;
            if (b == capacity) return;
            int entry = TextureTable.Buckets[b];
            int count = 0;
            do
            {
                var texture = TextureTable.Entries[entry].Value.Get<EnbTextureClass>()!;
                if (texture.RefCount == 1)
                {
                    batch[count++] = texture;
                    if (count == 0x100) break;
                }
                entry = TextureTable.Entries[entry].Next;
                if (entry == -1)
                {
                    b++;
                    while (b < capacity)
                    {
                        entry = TextureTable.Buckets[b];
                        if (entry != -1) break;
                        b++;
                    }
                }
            }
            while (b != capacity);
            if (count == 0) return;
            ReleaseTextures(((ReadOnlySpan<EnbTextureClass?>)batch)[..count]);
        }
    }

    /// <summary>0048ECA0(textures, n): per texture, its name (+0x38) copied and lowered (_strlwr 00A27F25), the key
    /// "#%s!H%gS%gV%g" (00B71F54, 00A266DA) of it and the HSV shift (+0x20, +0x24, +0x28 as doubles); the key found in
    /// the table: its entry unlinked (from its bucket head or the previous entry) and put at the head of the unused list;
    /// not found: the plain name looked up, and when found removed by 0048F720 the same way; then the texture released
    /// (+4 - 1, at 0 vt+0).</summary>
    public void ReleaseTextures(ReadOnlySpan<EnbTextureClass?> textures)
    {
        Span<char> frame = stackalloc char[KeyFrameSize];
        var name = new EnbStringClass();
        foreach (var item in textures)
        {
            var texture = item!;
            name.ConstructManaged(RecolorKey(frame, texture.Name, texture.HsvShift));
            bool found = RemoveTextureName(in name);
            name.Free();
            if (!found)
            {
                name.ConstructManaged(texture.Name);
                RemoveTextureName(in name);
                name.Free();
            }
            texture.ReleaseRef();
        }
    }

    /// <summary>0048F720(name), which 0048ECA0 also has inline: the key's first entry out of the table; the texture's count stays the caller's.
    /// False when the name is not there. (0048ECA0 looks a name up first and removes it after that.)</summary>
    public unsafe bool RemoveTextureName(in EnbStringClass name)
    {
        int entry = TextureTable.Remove(in name);
        if (entry == -1) return false;
        EnbCountedSlot.Forget(ref TextureTable.Entries[entry].Value);
        return true;
    }

    /// <summary>vt+0x68 = Get_Font3DData 0091E8E0(name) (RET 4): the list +0x405C walked from its head; a data whose name
    /// (+0x8) equals the name by _stricmp 00A2A9A0 gets a reference and is returned. Else a 0xD18 block made into a
    /// Font3DDataClass (00982340(name)), added by vt+0x60 and returned (its reference count 2: its own and the list's).
    /// The profiler scope "WW3DAssetManager::Get_Font3DData" (00BB9BB4, behind 00C40488) is not ported.</summary>
    public EnbFont3DDataClass GetFont3DData(string name)
    {
        for (var node = Font3DDatas.Head; node is not null; node = node.Next0)
        {
            var data = (EnbFont3DDataClass)EnbSList<EnbRefCountClass>.DataOf(node);
            if (!EnbInfluenceRoom.AsciiEqualsIgnoreCase(name, data.Name!)) continue;
            data.AddRef();
            return data;
        }
        var made = new EnbFont3DDataClass(Dx8!, FileFactory!, name);
        AddFont3DData(made);
        return made;
    }

    /// <summary>vt+0x60 = Add_Font3DData 0091E980(data) (RET 4): the data's reference + 1, then the list's vt+8 (0091F640): a
    /// node {next = the head, data} made the head (the tail too when there was none).</summary>
    public void AddFont3DData(EnbFont3DDataClass data)
    {
        data.AddRef();
        Font3DDatas.AddHead(data);
    }

    /// <summary>vt+0x70 = 0091EA10: the list +0x405C walked with the next fetched first; data whose reference count is 1 is
    /// removed (+0x4058 vt+0x1C) and released.</summary>
    public void ReleaseUnusedFont3DDatas()
    {
        for (var node = Font3DDatas.Head; node is not null;)
        {
            var data = EnbSList<EnbFont3DDataClass>.DataOf(node);
            node = node.Next0;
            if (data.RefCount != 1) continue;
            Font3DDatas.Remove(data);
            data.ReleaseRef();
        }
    }

    /// <summary>The recoloured texture key of 0048CF90 / 0048CB40 / 0048ECA0: the name lowered (_strlwr 00A27F25), then
    /// sprintf 00A266DA "#%s!H%gS%gV%g" (00B71F54) with the three shifts pushed as doubles (FLD float / FSTP double).</summary>
    /// <remarks>The key lies in <paramref name="frame"/>, <see cref="KeyFrameSize"/> characters of the caller's stack.</remarks>
    public static ReadOnlySpan<char> RecolorKey(Span<char> frame, scoped ReadOnlySpan<char> name, scoped ReadOnlySpan<float> hsv)
    {
        Span<char> suffix = stackalloc char[0x80];
        suffix[0] = '!';
        int n = 1 + WriteShift(suffix[1..], hsv);
        return FrameKey(frame, name, suffix[..n]);
    }

    /// <summary>The "H%gS%gV%g" the two key formats end in (00B71F54, 00B71F40).</summary>
    protected static int WriteShift(Span<char> text, ReadOnlySpan<float> hsv)
    {
        int n = 0;
        text[n++] = 'H';
        n += EnbCrtFloatFormat.FormatG(hsv[0], text[n..]);
        text[n++] = 'S';
        n += EnbCrtFloatFormat.FormatG(hsv[1], text[n..]);
        text[n++] = 'V';
        return n + EnbCrtFloatFormat.FormatG(hsv[2], text[n..]);
    }

    /// <summary>The two stack buffers of <see cref="FrameKey"/>: 0x100 and 0x200.</summary>
    public const int KeyFrameSize = 0x300;

    /// <summary>The "#%s" + suffix key of 0048B220 / 0048CF90 / 0048CB40 as retail builds it on its frame: the name copied
    /// (strcpy) into the 0x100-byte local_30c and lowered there (_strlwr), then sprintf into local_20c (0x200 bytes), which
    /// follows local_30c on the stack. A name of 0x100 bytes or more runs on into local_20c, and the sprintf then reads
    /// the bytes it writes (the CRT takes the %s length first, then copies it byte by byte); a copy or a key past
    /// local_20c runs into the frame (local_c), where retail faults (the index here).</summary>
    public static ReadOnlySpan<char> FrameKey(Span<char> frame, scoped ReadOnlySpan<char> name, scoped ReadOnlySpan<char> suffix)
    {
        for (int i = 0; i < name.Length; i++) frame[i] = name[i] is >= 'A' and <= 'Z' ? (char)(name[i] + 0x20) : name[i];
        frame[name.Length] = '\0';
        int at = 0x100;
        frame[at++] = '#';
        int length = frame.IndexOf('\0');
        for (int i = 0; i < length; i++) frame[at++] = frame[i];
        for (int i = 0; i < suffix.Length; i++) frame[at++] = suffix[i];
        frame[at] = '\0';
        return frame[0x100..at];
    }

    /// <summary>0048CF90(name, hsv) (thiscall): the key (RecolorKey); with buckets (+0x407C), its bucket (0048E940 &amp;
    /// +0x4088 - 1) walked comparing names byte for byte (strcmp); a hit's texture (+8 of the entry) gets reference + 1
    /// and is returned; else null.</summary>
    public EnbTextureClass? FindRecoloredTexture(ReadOnlySpan<char> name, ReadOnlySpan<float> hsv)
    {
        Span<char> frame = stackalloc char[KeyFrameSize];
        var key = new EnbStringClass();
        key.ConstructManaged(RecolorKey(frame, name, hsv));
        var texture = FindTexture(in key);
        key.Free();
        if (texture is not null) texture.RefCount++;
        return texture;
    }

    /// <summary>0048CB40(texture, hsv) (thiscall): null, or a name (+0x38) starting with '!', gives null. Else the key of
    /// the name (RecolorKey); a new TextureClass (0x6C) 0094B3D0(the name as it is, no full path, mip +8, format +0x54,
    /// compression +0xE); +0x5C and +0x58 copied, 0094CA20(+0x60), +0x64 and +0x68 copied, 0094C150(hsv); the table grown
    /// (0048FA10) when no entry is unused (+0x4084 -1); the first unused entry taken, the key's bucket (0048E940 &amp;
    /// +0x4088 - 1), the entry's name the key and its texture the new one, linked at the bucket head; the texture's
    /// reference + 1. The key is not looked up first. The profiler scope "Recolor Texture" (00B71F98, behind 00C40488) is
    /// not ported.</summary>
    public EnbTextureClass? RecolorTexture(EnbTextureClass? source, ReadOnlySpan<float> hsv)
    {
        if (source is null) return null;
        string name = source.Name;
        if (name.Length > 0 && name[0] == '!') return null;
        Span<char> frame = stackalloc char[KeyFrameSize];
        var keyText = RecolorKey(frame, name, hsv);
        var dx8 = Dx8!;
        var texture = new EnbTextureClass(dx8, name, source.MipLevels, source.Format, source.AllowCompression);
        texture.MagFilter = source.MagFilter;
        texture.MinFilter = source.MinFilter;
        texture.SetMipFilter(source.MipFilter);
        texture.AddressU = source.AddressU;
        texture.AddressV = source.AddressV;
        texture.SetHsvShift(hsv);
        var key = new EnbStringClass();
        key.ConstructManaged(keyText);
        AddTexture(in key, texture);
        key.Free();
        texture.RefCount++;
        return texture;
    }

    /// <summary>The statistics object, the global 00C0C8D8 (one per client; the owner may replace it).</summary>
    public EnbAssetStatistics Statistics = new();

    /// <summary>+0x4074: auto-load (0 after the constructor 0091C2C0).</summary>
    public bool AutoLoad;

    /// <summary>+0x404C: the animation manager (00964810).</summary>
    public EnbHAnimManager HAnims = new();

    /// <summary>+0x38: the hierarchy-tree table (00963EC0).</summary>
    public EnbHTreeManager HTrees = new();

    /// <summary>Get_HTree 0091DC30 (vt+0x54): the table's lookup 00964380; missing with AutoLoad: counted requested (009A7310),
    /// "%s.w3d" (00B84AE0) of the name loaded (vt+0x08), and when that fails "..\" (00BB9B04) in front of it (its result
    /// unused); the lookup again, a miss counted missing (009A78F0). Missing without AutoLoad: null.</summary>
    public EnbHTreeClass? GetHTree(ReadOnlySpan<char> name)
    {
        var tree = HTrees.Find(name);
        if (!AutoLoad || tree is not null) return tree;
        Statistics.CountHierarchyRequested(name);
        string file = string.Concat(name, ".w3d");
        if (!Load3DAssets(file)) Load3DAssets("..\\" + file);
        tree = HTrees.Find(name);
        if (tree is null) Statistics.CountHierarchyMissing(name);
        return tree;
    }

    /// <summary>Get_HAnim 0091DA00 (vt+0x28): the animation manager's lookup 00964BB0 (a found animation's reference + 1).
    /// Missing with AutoLoad and not in the missing-name table (00964DA0): counted requested (009A7110); a name without
    /// '.' gives null; else "%s.w3d" (00B84AE0) of the text after the first '.' is loaded (vt+0x08), and when that fails
    /// "..\" (00BB9B04) in front of it (its result unused); the lookup again, a miss adding the name to the missing-name
    /// table (00964C70) and counted missing (009A7700).</summary>
    public virtual EnbHAnimClass? GetHAnim(ReadOnlySpan<char> name)
    {
        var anim = HAnims.Get(name);
        if (!AutoLoad || anim is not null || HAnims.IsMissing(name)) return anim;
        Statistics.CountAnimationRequested(name);
        int dot = name.IndexOf('.');
        if (dot < 0) return null;
        string file = string.Concat(name[(dot + 1)..], ".w3d");
        if (!Load3DAssets(file)) Load3DAssets("..\\" + file);
        anim = HAnims.Get(name);
        if (anim is null)
        {
            HAnims.AddMissing(name);
            Statistics.CountAnimationMissing(name);
        }
        return anim;
    }

    /// <summary>Create_Render_Obj 0091D4B0: "NULL" (00B6F588, any case) takes the built-in prototype, any other name its
    /// table entry; found -> its Create (vt+0x0C). Missing with AutoLoad: the file is name + ".w3d" ("%s.w3d" 00B84AE0)
    /// when the name has no '.', else the text before the first '.' + ".w3d" (00BB9B08); Load_3D_Assets (vt+0x08), and
    /// when that fails once more with "..\" (00BB9B04) in front (its result unused); then the lookup again. Missing
    /// without AutoLoad -> null. With AutoLoad a missing name is counted requested (009A6F10) before the file name is
    /// built; every null return for a missing name counts it missing (009A7510).</summary>
    public virtual EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> name)
    {
        // "NULL" is the static prototype 00BFAEA8, always there: it never loads.
        if (EnbInfluenceRoom.AsciiEqualsIgnoreCase(name, "NULL")) return MakeObject(NullPrototype);
        if (FindPrototype(name) is { } found) return MakeObject(found);
        if (!AutoLoad)
        {
            Statistics.CountMissing(name);
            return null;
        }
        Statistics.CountRequested(name);
        int dot = name.IndexOf('.');
        string file = string.Concat(dot < 0 ? name : name[..dot], ".w3d");
        if (!Load3DAssets(file)) Load3DAssets("..\\" + file);
        if (FindPrototype(name) is { } loaded) return MakeObject(loaded);
        Statistics.CountMissing(name);
        return null;
    }

    /// <summary>How deep prototypes that are made of others may stand in each other. No installed model comes near it (EnbDamagedModelCountTests prints
    /// the greatest).</summary>
    public const int MostMakeDepth = 32;
    private int _makeDepth;
    /// <summary>The greatest depth so far.</summary>
    public int GreatestMakeDepth { get; private set; }

    /// <summary>A prototype's vt+0xC. An aggregate, HLOD, hierarchy model, collection or LOD model makes its parts through CreateRenderObj, so
    /// one of them that names itself, or two that name each other, end retail with a full stack (009A4540, 009A3AB0). Here a prototype that is
    /// being made already gives nothing, which ends a ring at its first turn, and so does a chain that is too long; both are told. The caller
    /// takes it as a part there is no prototype for.</summary>
    protected EnbRenderObjClass? MakeObject(EnbPrototypeClass prototype)
    {
        if (prototype.BeingMade || _makeDepth >= MostMakeDepth)
        {
            EnbRetailReport.LogErrorMessage(0x00BDA908, 0x00B750D4, 0x00BDA908, 0, 0x00B750E0,
                System.Text.Encoding.ASCII.GetBytes("W3D object " + prototype.GetName() + (prototype.BeingMade ? " is a part of itself" : " stands too deep in others")));
            return null;
        }
        prototype.BeingMade = true;
        if (++_makeDepth > GreatestMakeDepth) GreatestMakeDepth = _makeDepth;
        try { return prototype.Create(); }
        finally
        {
            _makeDepth--;
            prototype.BeingMade = false;
        }
    }

    /// <summary>The manager's own way to the files; retail reads the global PTR_00BC77DC (EnbGameFiles), and puts a package in its place
    /// while it makes that package's thumbnails (00919A50), which here changes this one only.</summary>
    public IEnbFileFactory? FileFactory;

    /// <summary>Load_3D_Assets 0091D220 (vt+0x08): the factory's file for the name; null -> false; an available file
    /// (Is_Available(0)) is loaded (vt+0x04), else false; the file goes back to the factory either way. Not in retail: a file that
    /// is being read further up (an animation in it names a tree, or a pose, that no file has, and Get_HTree and Get_HAnim look for that in
    /// this same file again) fills retail's stack. It is told and counts as read, so the one who asked looks once more, finds nothing and goes on;
    /// so does a chain of files that is too long.</summary>
    public bool Load3DAssets(string name)
    {
        var part = FilePart(name);
        bool twice = false;
        for (int i = 0; i < _loadDepth && !twice; i++) twice = part.Equals(FilePart(_loading[i]), StringComparison.OrdinalIgnoreCase);
        if (twice || _loadDepth == _loading.Length)
        {
            EnbRetailReport.LogErrorMessage(0x00BDA908, 0x00B750D4, 0x00BDA908, 0, 0x00B750E0,
                System.Text.Encoding.ASCII.GetBytes("W3D file " + name + (twice ? " asks for itself" : " is asked for too deep in others")));
            return true;
        }
        if (FileFactory?.GetFile(name) is not { } file) return false;
        _loading[_loadDepth++] = name;
        try { return file.IsAvailable(0) && Load3DAssetsFromFile(file); }
        finally
        {
            _loading[--_loadDepth] = "";
            FileFactory.ReturnFile(file);
        }
    }

    // The files being read, the outermost first.
    private readonly string[] _loading = new string[MostMakeDepth];
    private int _loadDepth;

    private static ReadOnlySpan<char> FilePart(string name) => name.AsSpan(name.AsSpan().LastIndexOfAny('\\', '/') + 1);

    /// <summary>0091D270 (vt+0x04): Open(1) (0 -> false), then every top chunk: 0x100 goes to the hierarchy-tree table
    /// 00964130 (+0x38) and 0x200/0x280/0x2C0 to the animation manager 00964930 (+0x404C); any other chunk
    /// to Load_Prototype; the results unused; each chunk closed. Then Close and true.</summary>
    public bool Load3DAssetsFromFile(IEnbFileClass file)
    {
        if (file.Open(1) == 0) return false;
        using var loader = new EnbChunkLoadClass(file);
        while (loader.OpenChunk())
        {
            uint id = loader.CurChunkId();
            int start = file.Tell();
            try
            {
                if (id == 0x100) HTrees.Load(loader);
                else if (id is 0x200 or 0x280 or 0x2C0) HAnims.Load(loader);
                else LoadPrototype(loader);
            }
            catch (Exception fault)
            {
                // Data that names what is not there (an id past its list, a part without its header): retail reads or writes past a
                // block there. The chunk is told and left out, and the file goes on behind it.
                loader.Report((fault is InvalidDataException ? fault.Message : fault.GetType().Name) + ", the chunk is left out");
                loader.LeaveTo(1, start);
            }
            loader.CloseChunk();
        }
        file.Close();
        return true;
    }
}
