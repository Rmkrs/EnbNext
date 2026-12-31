using System.Runtime.CompilerServices;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What went wrong with one object: how often in a row for each of <see cref="EnbObjectFaults"/>'s kinds, and what was told of it.</summary>
public sealed class EnbObjectFault
{
    private readonly int[] _row = new int[4];
    private readonly HashSet<(int Kind, Type Fault)> _told = [];

    public bool Rests(int kind) => _row[kind] >= EnbObjectFaults.Most;
    public bool StepFailed => _row[EnbObjectFaults.Step] > 0;
    internal void Went(int kind) => _row[kind] = 0;

    // Once more in a row. True when nobody has heard of it yet.
    internal bool Add(int kind, Exception fault)
    {
        _row[kind]++;
        return _told.Add((kind, fault.GetType()));
    }

    /// <summary>It is tried again. One that does not rest goes on being counted: the server gives a place many times in a second.</summary>
    internal void Wake()
    {
        foreach (ref int row in _row.AsSpan())
            if (row >= EnbObjectFaults.Most) row = 0;
    }
}

/// <summary>Not in retail, which ends there (a small fault never interrupts play): an object of the client whose step or drawing throws goes alone. It is left out of that frame; the other objects, the camera and the view go on. After ten frames in a
/// row it rests, until a packet gives it a place or its parts anew; with the sector the object goes. The player's own ship is the exception, and a memory that is full: these go on to the host. The same for an element of the interface: it rests until it
/// is built anew or the next sector. The picture of the mouse has a scene of its own, which nobody watches.</summary>
public sealed class EnbObjectFaults(EnbSClient client)
{
    /// <summary>The kinds: its data, its step, its drawing; the last when it is drawn from the static-sort list, which is behind the scene's own walk.</summary>
    public const int Data = 0, Step = 1, Drawing = 2, Sorted = 3;

    /// <summary>After so many frames in a row it rests.</summary>
    public const int Most = 10;

    /// <summary>Told once for each object, kind and class of fault, without a name. The host writes it down.</summary>
    public static Action<string, Exception>? Failed;

    // What is drawn is known by its render object, which not everything in the scene has an object of the client for.
    private static readonly ConditionalWeakTable<EnbRenderObjClass, EnbObjectFault> s_drawn = [];
    // The faults of a model and of its parts, by the model: a packet that gives an object a place asks here, so nothing is made and nothing is walked for it.
    private static readonly ConditionalWeakTable<EnbRenderObjClass, List<EnbObjectFault>> s_under = [];
    private static bool s_any;
    private Func<EnbSimpleSceneClass, EnbRenderObjClass, Exception, bool, bool>? _takes;

    /// <summary>Something in the scene could not be drawn once: only then the others are asked for.</summary>
    public bool Any { get; private set; }

    /// <summary>The scene asks here from now on.</summary>
    public void Watch(EnbSimpleSceneClass scene)
    {
        scene.TakesFault ??= _takes ??= Takes;
        if (EnbWW3D.MeshRenderer is { } renderer) renderer.TakesFault ??= TakesMeshes;
    }

    // Whose meshes they were nobody knows by then: told once for each container and class of fault.
    private static readonly ConditionalWeakTable<object, EnbObjectFault> s_meshes = [];
    private static bool TakesMeshes(object container, Exception fault)
    {
        if (fault is OutOfMemoryException) return false;
        if (s_meshes.GetOrCreateValue(container).Add(Drawing, fault)) Tell(null, Drawing, fault, "Meshes of the picture");
        return true;
    }

    /// <summary>The interface of a view.</summary>
    public void Watch(EnbUiView? view)
    {
        if (view?.View1C?.Scene is { } scene) Watch(scene);
    }

    private static readonly string[] s_kinds = ["data", "step", "drawing", "drawing"];

    private bool GoesAlone(EnbClientGameObject? obj, Exception fault) => fault is not OutOfMemoryException && (obj is null || obj.ObjectId != client.PlayerObjectId);

    /// <summary>The data (<see cref="EnbClientGameObject.NormalizeAuxData"/>) or the step of one object.</summary>
    public void Run(EnbClientGameObject obj, int kind)
    {
        if (obj.Fault is { } known && known.Rests(kind)) return;
        try
        {
            if (kind == Data) obj.NormalizeAuxData();
            else obj.Process();
        }
        catch (Exception fault) when (GoesAlone(obj, fault))
        {
            obj.Fault ??= new EnbObjectFault();
            if (obj.Fault.Add(kind, fault)) Tell(obj, kind, fault, "");
            return;
        }

        obj.Fault?.Went(kind);
    }

    private static void Tell(EnbClientGameObject? obj, int kind, Exception fault, string nobody)
    {
        string who = obj is null ? nobody : $"The object {obj.ObjectId:X8} of the type {obj.ObjectType:X2}";
        Tell($"{who} is left out: its {s_kinds[kind]} failed.", fault);
    }

    /// <summary>To whoever writes it down.</summary>
    internal static void Tell(string text, Exception fault)
    {
        try { Failed?.Invoke(text, fault); }
        catch (Exception again) when (again is not OutOfMemoryException) { }        // the one who writes it down is no reason either
    }

    /// <summary>A packet has given the object a place or its parts anew.</summary>
    internal static void Wake(EnbClientGameObject obj)
    {
        obj.Fault?.Wake();
        if (!s_any || obj.RenderObject is not { } drawn || !s_under.TryGetValue(drawn, out var faults)) return;
        foreach (var fault in faults) fault.Wake();
    }

    /// <summary>Another sector: everything that was drawn is tried again.</summary>
    internal static void WakeAll()
    {
        if (!s_any) return;
        foreach (var (_, fault) in s_drawn) fault.Wake();
    }

    private static void BuiltAnew(EnbRenderObjClass element)
    {
        if (s_drawn.TryGetValue(element, out var fault)) fault.Wake();
    }

    private static EnbRenderObjClass Root(EnbRenderObjClass obj)
    {
        while (obj.GetContainer() is { } outer) obj = outer;
        return obj;
    }

    public bool Rests(EnbRenderObjClass obj, bool sorted) => s_drawn.TryGetValue(obj, out var fault) && fault.Rests(sorted ? Sorted : Drawing);

    public void Went(EnbRenderObjClass obj, bool sorted)
    {
        if (s_drawn.TryGetValue(obj, out var fault)) fault.Went(sorted ? Sorted : Drawing);
    }

    public bool Takes(EnbSimpleSceneClass scene, EnbRenderObjClass obj, Exception fault, bool sorted)
    {
        var root = Root(obj);       // what is sorted is often a part
        EnbClientGameObject? owner = null;
        for (var node = client.GameObjects.First; node != null && owner is null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
            if (ReferenceEquals(node.NodeObject!.RenderObject, root)) owner = node.NodeObject;
        if (!GoesAlone(owner, fault)) return false;
        Any = s_any = true;
        scene.RestsAfterFaults ??= Rests;
        scene.WasDrawn ??= Went;
        EnbInterfaceElementRenderObj.BuiltAnew ??= BuiltAnew;
        int kind = sorted ? Sorted : Drawing;
        var its = s_drawn.GetOrCreateValue(obj);
        var under = s_under.GetOrCreateValue(root);
        if (!under.Contains(its)) under.Add(its);
        if (its.Add(kind, fault)) Tell(owner, kind, fault, scene is EnbClientUiView ? "An element of the interface" : "Something in the scene");
        return true;
    }
}
