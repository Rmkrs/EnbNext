using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the radar and the star map each keep for an object of the client: its icon and its place on the map (radar_icon_data.cpp 00B9F220; vtable 00B067B4 over the bound data 0079D0F0). The
/// fields up to +0x18; the radar's data (007BB1D0) and <see cref="EnbStarMapObjectPresentation"/> go on behind them.</summary>
public abstract class EnbObjectIconData
{
    private const uint IconText = 0x00B9F214, File = 0x00B9F220;

    /// <summary>+4: the object; it does not count.</summary>
    private readonly EnbClientGameObject? _object04;

    /// <summary>+8 and +0xC: the place on the map.</summary>
    public float MapPositionX, MapPositionY;

    /// <summary>+0x10, counted: the icon (007BC6D0, thunk 004072F7, answers the address of this field).</summary>
    public EnbRenderObjClass? IconRenderObject;

    /// <summary>+0x14, counted: the first vertex material of the icon, whose colour is the icon's.</summary>
    public EnbVertexMaterialClass? IconMaterial { get; private set; }

    /// <summary>+0x18: the level the icon was made with.</summary>
    public int IconSortLevel { get; private set; }

    /// <summary>Without an object and an icon, and nothing said of it.</summary>
    protected EnbObjectIconData() { }

    /// <summary>007BC040(object, name) over 0079D0F0. Each class of the port sets its icon itself, for retail calls none of its own functions here yet. No object: reported (00B9E6AC, 00B9E6B0,
    /// line 0x2A).</summary>
    protected EnbObjectIconData(EnbClientGameObject? obj)
    {
        _object04 = obj;
        if (obj is null) EnbRetailReport.ReportAssertionFailure(0x00B9E6AC, 0x00B9E6B0, 0x2A);
    }

    /// <summary>vt+0, 0079D130: the object.</summary>
    public virtual EnbClientGameObject? GetGameObject() => _object04;

    /// <summary>vt+8, 007BC320(name) (RET 4; raw): another icon, by the name of its model, in the scene of the one before. No name: none. A name without a model is reported (line 0x71) and there is
    /// none, where retail goes on with a null pointer.</summary>
    public virtual void SetIcon(string? name) => ChangeIcon(name);

    /// <summary>007BC320 itself.</summary>
    protected void ChangeIcon(string? name)
    {
        IEnbSceneClass? scene = null;
        if (IconRenderObject is { } before)
        {
            scene = before.PeekScene();
            RemoveFromScene();
            before.ReleaseRef();
            IconRenderObject = null;
            IconMaterial?.ReleaseRef();
            IconMaterial = null;
        }
        if (string.IsNullOrEmpty(name)) return;
        var icon = EnbW3DAssetManager.Instance!.CreateRenderObj(name);
        IconRenderObject = icon;
        if (icon is null)
        {
            EnbRetailReport.ReportFailIfTriggered(IconText, File, 0x71);
            return;
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(icon, false);
        IconSortLevel = icon.GetStaticSortLevel();
        var info = icon.GetMaterialInfo();
        if (!info.IsNull)
        {
            if (info.VertexMaterials.Count > 0) IconMaterial = info.VertexMaterials[0];
            IconMaterial?.AddRef();
            info.ReleaseRef();
        }
        if (scene is not null) icon.AddToScene(scene);
    }

    /// <summary>vt+0xC, 007BC1F0(scene) (RET 4): the icon into the scene; false when it is in one. No icon: reported (line 0x40).</summary>
    public bool AddToScene(IEnbSceneClass scene)
    {
        if (IconRenderObject is not { } icon)
        {
            EnbRetailReport.ReportFailIfTriggered(IconText, File, 0x40);
            return false;
        }
        if (icon.PeekScene() is not null) return false;
        icon.AddToScene(scene);
        return true;
    }

    /// <summary>vt+0x10, 007BC260: the icon out of its scene; false when it is in none. No icon: reported (line 0x4B).</summary>
    public virtual bool RemoveFromScene() => RemoveIcon();

    /// <summary>007BC260 itself.</summary>
    protected bool RemoveIcon()
    {
        if (IconRenderObject is not { } icon)
        {
            EnbRetailReport.ReportFailIfTriggered(IconText, File, 0x4B);
            return false;
        }
        if (icon.PeekScene() is null) return false;
        icon.RemoveFromScene();
        return true;
    }

    /// <summary>vt+0x14, 007BC2B0: the picture beside the icon, counted for the caller; there is none here.</summary>
    public virtual EnbRenderObjClass? GetElement() => null;

    /// <summary>007BC2E0 (thunk 0040875B): the scene of the icon, not counted. No icon: reported (line 0x5C).</summary>
    public IEnbSceneClass? IconScene()
    {
        if (IconRenderObject is { } icon) return icon.PeekScene();
        EnbRetailReport.ReportFailIfTriggered(IconText, File, 0x5C);
        return null;
    }

    /// <summary>007BC5E0: the icon takes the colour the radar has for its object now, as what its material sends out (0092EFA0), and that is answered. Without data of the radar or without a material:
    /// reported (00B9F258, line 0x8A), and black.</summary>
    public System.Numerics.Vector3 ShowColour()
    {
        if (GetGameObject() is { } obj && EnbRadarData.FindOrCreate(obj, false) is { } radar && IconMaterial is { } material)
        {
            var colour = radar.Colour;
            material.SetEmissive(colour);
            return colour;
        }
        EnbRetailReport.ReportFailIfTriggered(0x00B9F258, File, 0x8A);
        return default;
    }

    /// <summary>vt+4 (1), 007BC0D0 over 007BC100: the icon out of its scene, it and its material let go.</summary>
    public virtual void Destroy()
    {
        RemoveIcon();
        IconMaterial?.ReleaseRef();
        IconMaterial = null;
        IconRenderObject?.ReleaseRef();
        IconRenderObject = null;
    }
}

/// <summary>What the client binds to its objects when it is a managed object (shared/data_binder.h; see <see cref="EnbSharedDataRegistry"/>, which holds the plain ones): the type's own hash_map from the
/// object to its data (0x18 bytes, 007A2580 and its like). A bucket is a chain, newest first; the bucket is the key % the number of buckets, a prime. The map is made with its first data and
/// goes with its last, as retail takes it out of the registry then.</summary>
public sealed class EnbObjectDataMap<T> where T : class
{
    /// <summary>+0 the next, +4 the key, +8 the data.</summary>
    private sealed class Node
    {
        public Node? Next;
        public uint Key;
        public T? Data;
    }

    private Node?[]? _buckets;

    /// <summary>+0x14.</summary>
    public int Count { get; private set; }

    /// <summary>The number of buckets, 0 without a map.</summary>
    internal int BucketCount => _buckets?.Length ?? 0;

    /// <summary>The look-up half of 0079EC90: the data of the object, or null.</summary>
    public T? Find(uint obj)
    {
        if (_buckets is null) return null;
        var node = _buckets[obj % (uint)_buckets.Length];
        while (node is not null && node.Key != obj) node = node.Next;
        return node?.Data;
    }

    /// <summary>The binding half of 0079EC90: the data made before is stored under the object, at the head of its bucket, or instead of what is there.</summary>
    public void Bind(uint obj, T data)
    {
        _buckets ??= new Node?[EnbStlHashPrimes.Installed.NextPrime(100)];
        Grow((uint)(Count + 1));
        ref var head = ref _buckets[obj % (uint)_buckets.Length];
        for (var node = head; node is not null; node = node.Next)
            if (node.Key == obj)
            {
                node.Data = data;
                return;
            }
        head = new Node { Key = obj, Data = data, Next = head };
        Count++;
    }

    // As 007A40C0: every chain goes over from its head.
    private void Grow(uint needed)
    {
        if (_buckets!.Length >= needed) return;
        uint count = EnbStlHashPrimes.Installed.NextPrime(needed);
        if (_buckets.Length >= count) return;
        var buckets = new Node?[count];
        foreach (var head in _buckets)
            for (var node = head; node is not null;)
            {
                var next = node.Next;
                ref var to = ref buckets[node.Key % count];
                node.Next = to;
                to = node;
                node = next;
            }
        _buckets = buckets;
    }

    /// <summary>0079FF00 and its like up to the data's own end: the data of the object out of the map, for the caller to delete; null when there is none.</summary>
    public T? Take(uint obj)
    {
        if (_buckets is null) return null;
        ref var from = ref _buckets[obj % (uint)_buckets.Length];
        while (from is not null && from.Key != obj) from = ref from.Next;
        if (from is null) return null;
        var data = from.Data;
        from = from.Next;
        if (--Count == 0) _buckets = null;
        return data;
    }
}
