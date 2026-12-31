using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender.Tests;

/// <summary>Finds the test classes of an assembly whose tests reach a watched static field: the code of the test methods, the
/// constructors and the fixtures, and from there every method of the test assembly they call, make a delegate of or make an object
/// for. What the product's own code writes on their behalf is not followed. Linked into EnbNext.Net7.Tests.</summary>
internal static class SharedStaticsScan
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!).ToDictionary(c => c.Value);

    // Readonly fields whose object does not change once it is there: loaders without a field of their own, tables, an empty argument
    // list, the one exception object. A new name is added only after a look at who writes the object.
    private static readonly HashSet<string> Unchanging =
    [
        "EnbAggregatePrototypeLoader.Instance", "EnbBoxPrototypeLoader.Instance", "EnbCollectionPrototypeLoader.Instance",
        "EnbDazzlePrototypeLoader.Instance", "EnbHLodLoader.Instance", "EnbHModelPrototypeLoader.Instance",
        "EnbMeshLoader.Instance", "EnbNullPrototypeLoader.Instance", "EnbShdMeshLoader.Instance",
        "EnbAdaptiveDeltaMotionChannelClass.FixedScales", "EnbFastSineTable.Sines", "EnbQuaternionSlerp.Acos",
        "EnbMapperArgs.Empty",
    ];

    /// <summary>A static field any test can change under another, one for all threads: written after its type's constructor, or readonly
    /// with an object behind it (an array, a list, a random generator) that can change.</summary>
    public static bool IsShared(FieldInfo field)
        => field is { IsStatic: true, IsLiteral: false, DeclaringType: not null }
            && (!field.IsInitOnly || !field.FieldType.IsValueType && field.FieldType != typeof(string) && !typeof(Delegate).IsAssignableFrom(field.FieldType)
                && !Unchanging.Contains(field.DeclaringType.Name + "." + field.Name))
            && !field.IsDefined(typeof(ThreadStaticAttribute), false)
            && !(field.Name.Contains('<') && field.DeclaringType.Name.Contains('<')); // the compiler's lambda caches

    /// <summary>The test classes that reach a watched field, each with the first one found.</summary>
    public static Dictionary<Type, string> Users(Assembly tests, Func<FieldInfo, bool> watched)
    {
        var known = new Dictionary<MethodBase, (List<MethodBase> Next, string? Field)>();
        var users = new Dictionary<Type, string>();
        foreach (var type in tests.GetTypes())
        {
            if (type.IsAbstract && type.IsSealed || type.IsInterface) continue;
            var roots = new List<MethodBase>();
            bool hasTests = false;
            for (var t = type; t is not null && t.Assembly == tests; t = t.BaseType)
                foreach (var m in t.GetMethods(All))
                    if (m.GetCustomAttributesData().Any(a => typeof(FactAttribute).IsAssignableFrom(a.AttributeType))) hasTests = true;
            if (!hasTests || type.IsAbstract) continue;
            AddType(type, tests, roots);
            foreach (var fixture in type.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IClassFixture<>)))
                AddType(fixture.GetGenericArguments()[0], tests, roots);
            var seen = new HashSet<MethodBase>(roots);
            var todo = new Stack<MethodBase>(roots);
            while (todo.TryPop(out var method))
            {
                if (!known.TryGetValue(method, out var node)) known[method] = node = Read(method, tests, watched);
                if (node.Field is { } field)
                {
                    users[type] = field + " in " + method.DeclaringType!.Name + "." + method.Name;
                    break;
                }
                foreach (var next in node.Next)
                    if (seen.Add(next)) todo.Push(next);
            }
        }
        return users;
    }

    public static string? CollectionOf(Type type)
        => type.GetCustomAttributesData().FirstOrDefault(a => a.AttributeType == typeof(CollectionAttribute)
            && a.ConstructorArguments.Count == 1)?.ConstructorArguments[0].Value as string;

    /// <summary>The names of the collections the assembly defines; with <paramref name="solo"/> only those that run alone.</summary>
    public static HashSet<string> Defined(Assembly tests, bool solo) => tests.GetTypes()
        .SelectMany(t => t.GetCustomAttributesData().Where(d => d.AttributeType == typeof(CollectionDefinitionAttribute)))
        .Where(d => !solo || d.NamedArguments.Any(a => a.MemberName == nameof(CollectionDefinitionAttribute.DisableParallelization) && a.TypedValue.Value is true))
        .Select(d => (string)d.ConstructorArguments[0].Value!).ToHashSet();

    /// <summary>The classes in a collection that only another assembly defines, or none: such a collection runs beside the others.</summary>
    public static string[] InUndefinedCollections(Assembly tests)
    {
        var defined = Defined(tests, solo: false);
        return tests.GetTypes().Where(t => CollectionOf(t) is { } c && !defined.Contains(c)).Select(t => t.Name).Order(StringComparer.Ordinal).ToArray();
    }

    private static void AddType(Type type, Assembly tests, List<MethodBase> to)
    {
        for (var t = type; t is not null && t.Assembly == tests; t = t.BaseType)
        {
            var open = t.IsGenericType ? t.GetGenericTypeDefinition() : t;
            to.AddRange(open.GetMethods(All));
            to.AddRange(open.GetConstructors(All));
        }
    }

    private static (List<MethodBase>, string?) Read(MethodBase method, Assembly tests, Func<FieldInfo, bool> watched)
    {
        var next = new List<MethodBase>();
        if (method.GetCustomAttribute<StateMachineAttribute>() is { } machine) AddType(machine.StateMachineType, tests, next);
        byte[]? il = null;
        if ((method.Attributes & (MethodAttributes.Abstract | MethodAttributes.PinvokeImpl)) == 0) il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null) return (next, null);
        Type[]? typeArguments = method.DeclaringType is { IsGenericType: true } d ? d.GetGenericArguments() : null;
        Type[]? methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        for (int i = 0; i < il.Length;)
        {
            short value = il[i++];
            if (value == 0xFE) value = unchecked((short)(0xFE00 | il[i++]));
            var code = Codes[value];
            int operand = i;
            i += code.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, operand),
                _ => 4,
            };
            if (code.OperandType == OperandType.InlineField)
            {
                var field = method.Module.ResolveField(BitConverter.ToInt32(il, operand), typeArguments, methodArguments)!;
                if (!field.IsStatic) continue;
                if (IsShared(field) && watched(field)) return (next, field.DeclaringType!.Name + "." + field.Name);
                if (field.DeclaringType!.Assembly == tests && field.DeclaringType.TypeInitializer is { } first) next.Add(first);
            }
            else if (code.OperandType == OperandType.InlineMethod)
            {
                var target = method.Module.ResolveMethod(BitConverter.ToInt32(il, operand), typeArguments, methodArguments)!;
                if (target.DeclaringType is not { } owner) continue;
                if (owner.Assembly == tests)
                {
                    if (code.Value == OpCodes.Newobj.Value) AddType(owner, tests, next);
                    else next.Add(Open(target, owner));
                }
                else if (target.IsStatic && target.Name.StartsWith("set_", StringComparison.Ordinal)
                    && owner.GetField("<" + target.Name[4..] + ">k__BackingField", All) is { } backing && IsShared(backing) && watched(backing))
                    return (next, owner.Name + "." + target.Name[4..]);
            }
        }
        return (next, null);
    }

    /// <summary>The method as its type declares it: a body can only be read of the open form.</summary>
    private static MethodBase Open(MethodBase method, Type owner)
        => owner.IsGenericType || method.IsGenericMethod
            ? owner.Module.ResolveMethod(method.MetadataToken)!
            : method;
}
