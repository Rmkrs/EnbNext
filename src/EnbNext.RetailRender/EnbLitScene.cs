using System.Numerics;
using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender;

/// <summary>One 0xC-byte node of the lit scene's environment map (AllocateMemory(0xC) in 007621A0): +0 the next node of
/// the bucket, +4 the key (the render object), +8 the light environment.</summary>
public sealed class EnbLightEnvironmentMapNode
{
    /// <summary>+0</summary>
    public EnbLightEnvironmentMapNode? Next;
    /// <summary>+4</summary>
    public EnbRenderObjClass Key = null!;
    /// <summary>+8</summary>
    public EnbLightEnvironmentClass Value;
}

/// <summary>The SGI STL hash_map&lt;RenderObjClass *, LightEnvironmentClass *&gt; at the lit scene's +0xB0: +0 / +1 the hash
/// and equality bytes, +2 / +4 the allocator bytes, +8..+0x10 the bucket vector (begin, end, end of storage; every vector
/// retail builds for it has its end at the storage end), +0x14 the element count. A bucket is a singly linked chain, newest
/// first. The key hashes as the object's address modulo the bucket count (00762F60); the port has no addresses and takes the
/// runtime's identity hash of the object instead, which places the nodes in other buckets but changes no lookup, insert or
/// erase result. Bucket order checked against every walk retail has: the render 00762520 walks the scene's render list,
/// never the map, and only finds one key (00762B80); operator[] (007621A0) keeps one node per key, so a find or an erase
/// (00762410 / 00762800) reaches the same node whatever the chain order; the resize moves nodes between buckets and calls
/// nothing; the destructor 00761F70 walks the buckets only to free the values (009853E0 is empty, then FreeMemory) and clear
/// the nodes, which issues no device call, no object call and nothing visible. So no order in the map reaches the device, an
/// object or a result, and no retail-like address key is needed.</summary>
public sealed class EnbLightEnvironmentMap
{
    private EnbLightEnvironmentMapNode?[] _buckets;

    /// <summary>+0x14</summary>
    public int Count;

    /// <summary>00762C30: (end - begin) / 4, 0 without storage.</summary>
    public int BucketCount => _buckets.Length;

    /// <summary>007629B0(100) (the lit scene's map): the vector empty, the count 0; n = the first prime of 00B03DC4 not
    /// below the hint (lower_bound inline, 193 for 100); storage for n buckets reserved and n null buckets inserted at
    /// the end (00762C60); the count 0.</summary>
    public EnbLightEnvironmentMap(uint hint)
    {
        uint n = EnbStlHashPrimes.Installed.LitSceneBucketCount(hint);
        _buckets = new EnbLightEnvironmentMapNode?[n];
        Count = 0;
    }

    /// <summary>The key retail takes from the object's address (see the type).</summary>
    public static uint KeyOf(EnbRenderObjClass obj) => (uint)RuntimeHelpers.GetHashCode(obj);

    /// <summary>find 00762B80(key): the chain of bucket key % count walked to the first node with that key (pointer
    /// equality); null when none (the end iterator).</summary>
    public EnbLightEnvironmentMapNode? Find(EnbRenderObjClass key)
    {
        var node = _buckets[KeyOf(key) % (uint)BucketCount];
        while (node is not null && !ReferenceEquals(node.Key, key)) node = node.Next;
        return node;
    }

    /// <summary>00762790(key) (no caller in retail): the value of the first node with that key, 0 when none.</summary>
    public EnbLightEnvironmentClass FindValue(EnbRenderObjClass key)
    {
        var node = _buckets[KeyOf(key) % (uint)BucketCount];
        if (node is null) return default;
        while (!ReferenceEquals(node.Key, key))
        {
            node = node.Next;
            if (node is null) return default;
        }
        return node.Value;
    }

    /// <summary>resize(count + 1) as 007621A0 inlines it: when the bucket count is below the needed count, n =
    /// __stl_next_prime 004334D0(needed); when n is above the bucket count, a new vector of n null buckets (00762F90),
    /// every old bucket emptied from its head with each node pushed onto the head of new bucket key % n (00762F60), the
    /// vectors swapped (00763010) and the old storage freed (00762BF0).</summary>
    public void Resize(uint needed)
    {
        uint old = (uint)BucketCount;
        if (old >= needed) return;
        uint n = EnbStlHashPrimes.Installed.NextPrime(needed);
        if (old >= n) return;
        var buckets = new EnbLightEnvironmentMapNode?[n];
        for (uint b = 0; b < old; b++)
        {
            var node = _buckets[b];
            while (node is not null)
            {
                uint index = KeyOf(node.Key) % n;
                _buckets[b] = node.Next;
                node.Next = buckets[index];
                buckets[index] = node;
                node = _buckets[b];
            }
        }
        _buckets = buckets;
    }

    /// <summary>operator[](key) = value as 007621A0 inlines it after the resize: bucket key % count; the first node with the key takes the
    /// value (retail drops the old one unfreed; nothing points at it any more once the object is drawn again, so the port frees it); else a
    /// new node (next = the bucket head, the key, value 0) becomes the head, the count + 1, and it takes the value.</summary>
    public void Set(EnbRenderObjClass key, EnbLightEnvironmentClass value)
    {
        uint index = KeyOf(key) % (uint)BucketCount;
        var first = _buckets[index];
        for (var node = first; node is not null; node = node.Next)
        {
            if (ReferenceEquals(node.Key, key))
            {
                node.Value.Free();
                node.Value = value;
                return;
            }
        }
        var created = new EnbLightEnvironmentMapNode { Next = first, Key = key };
        _buckets[index] = created;
        Count++;
        created.Value = value;
    }

    /// <summary>The erase 00762410 / 00762800 share after their find: with a node whose value is set, the value freed
    /// (009853E0 does nothing; then FreeMemory) and every node with the key unlinked from bucket key % count: the nodes
    /// after the head first (each unlinked one freed, the count - 1), then the head when it has the key (the bucket =
    /// its next, freed, the count - 1). A missing key or a node without a value erases nothing.</summary>
    public void EraseWithValue(EnbRenderObjClass key)
    {
        var found = Find(key);
        if (found is null || found.Value.IsNull) return;
        found.Value.Free();
        found.Value = default;
        uint index = KeyOf(key) % (uint)BucketCount;
        var head = _buckets[index];
        if (head is null) return;
        var before = head;
        var node = head.Next;
        while (node is not null)
        {
            if (ReferenceEquals(node.Key, key))
            {
                before.Next = node.Next;
                node = before.Next;
                Count--;
            }
            else
            {
                before = node;
                node = node.Next;
            }
        }
        if (ReferenceEquals(head.Key, key))
        {
            _buckets[index] = head.Next;
            Count--;
        }
    }

    /// <summary>The value walk of 00761F70: from the first non-empty bucket, each chain's nodes with a value have it
    /// freed (009853E0, FreeMemory), then the next non-empty bucket (key % count + 1 on).</summary>
    public void FreeValues()
    {
        for (int b = 0; b < BucketCount; b++)
        {
            for (var node = _buckets[b]; node is not null; node = node.Next)
            {
                node.Value.Free();
                node.Value = default;
            }
        }
    }

    /// <summary>clear 00761EE0 (inline twice in 00761F70, then the vector freed): each bucket's chain freed and the
    /// bucket set to 0, the count 0.</summary>
    public void Clear()
    {
        for (int b = 0; b < BucketCount; b++) _buckets[b] = null;
        Count = 0;
    }

    /// <summary>The vector's storage freed (begin = end = end of storage = 0).</summary>
    public void FreeBuckets() => _buckets = [];
}

/// <summary>The lit scene (00761C80, 200 bytes, vtable 00B03E4C over SimpleSceneClass; StarbaseViewInitialize 0069B5E0
/// builds it for the station view): +0x98 the default light, +0x9C the default light environment, +0xA0..+0xA8 the
/// ambient each object's environment is reset with, +0xAC the fill intensity it gets, +0xB0 the per-object environment
/// map. Its own slots: vt+4 00761EB0, vt+8 00761E90, vt+0xC 007623D0, vt+0x10 00762410, vt+0x50 00762520; the rest
/// are SimpleSceneClass's.</summary>
public sealed class EnbLitScene : EnbSimpleSceneClass
{
    /// <summary>+0x98</summary>
    public EnbLightClass? DefaultLight;
    /// <summary>+0x9C</summary>
    public EnbLightEnvironmentClass DefaultEnvironment;
    /// <summary>+0xA0..+0xA8</summary>
    public Vector3 ObjectAmbient;
    /// <summary>+0xAC</summary>
    public float FillIntensity;
    /// <summary>+0xB0</summary>
    public readonly EnbLightEnvironmentMap Environments;

    /// <summary>00761C80, in its order: SimpleScene's constructor 009659B0; +0x98 = +0x9C = 0; +0xAC = 0.5f; the map
    /// 007629B0(100); the default light (AllocateMemory(0xE8), 00953600(0)) with attenuation +0xC8 / +0xCC = 1e6f
    /// (0x49742400), ambient (1, 1, 1), diffuse 0 and specular 0; the default environment (AllocateMemory(0x148),
    /// 009853B0) reset (009853F0) at position 0 with ambient (1, 1, 1) and the default light added (00985430); +0xA0..
    /// +0xA8 = 0.</summary>
    public EnbLitScene()
    {
        DefaultLight = null;
        DefaultEnvironment = default;
        FillIntensity = 0.5f;
        Environments = new EnbLightEnvironmentMap(100);
        var light = new EnbLightClass(0);
        DefaultLight = light;
        light.AttenuationStart = 1000000f;
        light.AttenuationEnd = 1000000f;
        light.Ambient = new Vector3(1f, 1f, 1f);
        light.Diffuse = Vector3.Zero;
        light.Specular = Vector3.Zero;
        var environment = new EnbLightEnvironmentClass();
        DefaultEnvironment = environment;
        environment.Reset(Vector3.Zero, new Vector3(1f, 1f, 1f));
        DefaultEnvironment.AddLight(DefaultLight);
        ObjectAmbient = Vector3.Zero;
    }

    /// <summary>vt+8 00761E90.</summary>
    public int GetClassId() => 0x10001;

    /// <summary>00762940(colour): +0xA0..+0xA8.</summary>
    public void SetObjectAmbient(in Vector3 ambient) => ObjectAmbient = ambient;

    /// <summary>00762920(value): +0xAC.</summary>
    public void SetFillIntensity(float value) => FillIntensity = value;

    /// <summary>007621A0(obj): a new environment (AllocateMemory(0x148), 009853B0) with the fill intensity +0x144 =
    /// 0.66f (0x3F28F5C3); the map resized for count + 1; then map[obj] = it.</summary>
    public void CreateEnvironment(EnbRenderObjClass obj)
    {
        var environment = new EnbLightEnvironmentClass();
        environment.FillIntensity = BitConverter.UInt32BitsToSingle(0x3F28F5C3u);
        Environments.Resize((uint)Environments.Count + 1);
        Environments.Set(obj, environment);
    }

    /// <summary>00762800(obj) (no caller in retail): the erase of the map (see EraseWithValue). Its return value is
    /// whatever its scratch slot last held, which no caller reads.</summary>
    public void EraseEnvironment(EnbRenderObjClass obj) => Environments.EraseWithValue(obj);

    /// <summary>vt+0xC 007623D0: obj vt+0x58 (00965440: the scene field); the head insert 009D1040 into the render list
    /// with onlyOnce 1, and the reference + 1 when it linked anew.</summary>
    public override void AddRenderObject(EnbRenderObjClass obj)
    {
        obj.SetSceneField(this);
        if (RenderList.AddHead(obj, true)) obj.RefCount++;
    }

    /// <summary>vt+0x10 00762410: SimpleScene's remove 00965DC0, then the map's erase for the object.</summary>
    public override void RemoveRenderObject(EnbRenderObjClass obj)
    {
        base.RemoveRenderObject(obj);
        Environments.EraseWithValue(obj);
    }

    /// <summary>vt+0x50 00762520(rinfo): Visibility_Check (vt+0x64, the camera) when the checked byte +0x34 is 0, then
    /// +0x34 = 0; On_Frame_Update (vt+0x2C) over the update list +0x50 (no scene lights: the 00BFFE48 slots are left
    /// alone). Then per render-list object that is really visible (vt+0x170): its node in the map (00762B80); without
    /// one or with a null value, the camera validated (vt+0x4C), the default environment's Pre_Render_Update 00985660 with
    /// the camera transform (+0x1C) and RenderInfo +0x10 = the default environment; else the object validated (vt+0x4C),
    /// the environment reset (009853F0) at the object's translation (+0x28 / +0x38 / +0x48) with the ambient +0xA0, its
    /// fill intensity +0x144 = +0xAC, every light of the light list (+0x6C sentinel, from +0x70) added (00985430), the
    /// camera validated, Pre_Render_Update with its transform and RenderInfo +0x10 = it. Then the object renders
    /// (vt+0x24), through its hook +0x88 (vt+4 before, vt+8 after) when it has one.</summary>
    public override void CustomizedRender(ref EnbRenderInfoClass rinfo, EnbDX8Wrapper dx8)
    {
        if (!VisibilityChecked) CheckVisibility(rinfo.Camera);
        VisibilityChecked = false;
        foreach (var obj in UpdateList) obj.OnFrameUpdate();
        foreach (var obj in RenderList)
        {
            if (!obj.IsReallyVisible()) continue;
            var node = Environments.Find(obj);
            if (node is null || node.Value.IsNull)
            {
                var camera = rinfo.Camera;
                camera.ValidateTransform();
                DefaultEnvironment.PreRenderUpdate(camera.Transform);
                rinfo.LightEnvironment = DefaultEnvironment;
            }
            else
            {
                var environment = node.Value;
                obj.ValidateTransform();
                var position = new Vector3(obj.Transform.M14, obj.Transform.M24, obj.Transform.M34);
                environment.Reset(position, ObjectAmbient);
                environment.FillIntensity = FillIntensity;
                foreach (var light in LightList) environment.AddLight(light);
                var camera = rinfo.Camera;
                camera.ValidateTransform();
                environment.PreRenderUpdate(camera.Transform);
                rinfo.LightEnvironment = environment;
            }
            if (obj.Hook is { } hook)
            {
                if (hook.PreRender(obj, ref rinfo)) obj.Render(ref rinfo);
                hook.PostRender(obj, ref rinfo);
            }
            else obj.Render(ref rinfo);
        }
    }

    /// <summary>vt+4 00761EB0 over 00761F70, in its order: the default light released (+4 - 1, vt+0 at 0) and +0x98 = 0;
    /// the default environment freed (009853E0, FreeMemory) and +0x9C = 0; every map value freed; the map cleared (twice:
    /// once inline, once by its destructor) and its bucket storage freed; then SimpleScene's 00965BF0.</summary>
    protected override void Destruct()
    {
        if (DefaultLight is not null)
        {
            DefaultLight.ReleaseRef();
            DefaultLight = null;
        }
        DefaultEnvironment.Free();
        DefaultEnvironment = default;
        Environments.FreeValues();
        Environments.Clear();
        Environments.Clear();
        Environments.FreeBuckets();
        base.Destruct();
    }
}
