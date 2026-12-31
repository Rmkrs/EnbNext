using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace EnbNext.Net7.Tests;

/// <summary>A hook that nobody in src sets, with an empty default and a ?.Invoke, which only tests fill. The ported client had no lights of a sector and no jets by two of them. Every settable object
/// (delegates and interfaces among them) of the code the ported client uses has somebody in src who gives it something, or stands in the list below with its reason.</summary>
public sealed class EnbUnsetHooksTests
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    private static readonly string[] s_ported = ["EnbNext.Engine", "EnbNext.RetailRender", "EnbNext.RetailMath", "EnbNext.Net7.Retail", "EnbNext.Net7.Transport"];
    private static readonly Dictionary<short, OpCode> s_codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static).Select(static f => (OpCode)f.GetValue(null)!).ToDictionary(static c => c.Value);

    /// <summary>Who has nobody, and why that is right. What begins with "Coming" is given by a chunk that is being made: there a name may stay when somebody gives it meanwhile.</summary>
    private static readonly (string Why, string[] Hooks)[] s_reasons =
    [
        ("Coming: who starts the client gives it (not yet)",
        [
            "EnbNetworkSession.Looking",
        ]),
        ("Coming: Next's own things beside the client: who starts it gives them; without them the client is as retail's",
        [
            "EnbSClient.ChatListener", "EnbSClient.HitListener", "EnbSClient.OwnCommands", "EnbSClient.OwnDeeds",
            "EnbSClient.NowBoard", "EnbSClient.OwnEars",
        ]),
        ("the scripted films are not ported: their view (007EFA40 for the ear) would give it",
        [
            "EnbSClient.FilmView", "EnbSClient.ScriptedFilmView", "EnbSClient.Listener",
        ]),
        ("retail's own browser in the window is not ported; IEnbBrowserLinks has the pages",
        [
            "EnbDX8Wrapper.BrowserHost",
        ]),
        ("retail has nobody either",
        [
            "EnbHLodClass.SnapPoints",
        ]),
        ("the profiler of retail: its tree is not made, only the root is there for the debug text",
        [
            "EnbProfileNode.Child", "EnbProfileNode.Sibling",
        ]),
        ("the windows with these choices have the arrows themselves",
        [
            "EnbLooksChoices.Arrow00", "EnbLooksChoices.Arrow04",
        ]),
        ("only for tests; without it the real thing is done",
        [
            "EnbProxy.Sleep", "EnbProxy.StartThread", "EnbSecureTicketFetch.TrustForTests", "EnbRenderObjClass.BoneIsMissing",
        ]),
    ];

    private readonly Dictionary<(Module, int), FieldInfo> _hooks = [];
    private readonly Dictionary<(Module, int), List<FieldInfo>> _setters = [];
    private readonly HashSet<FieldInfo> _given = [];

    private static (Module, int) Key(MemberInfo member) => (member.Module, member.MetadataToken);

    // Given in the text of the App, and by nothing that the client starts with.
    private string[] OnlyInTheApp { get; set; } = [];

    // Every object, not only delegates and interfaces: a prototype or a table that nobody makes is the same fault.
    private static bool IsHook(Type type) => !type.IsValueType && !type.IsPointer && !type.IsFunctionPointer && !type.IsByRef;

    [Fact]
    public void EveryHookHasSomebodyInSrcOrAReason()
    {
        var found = Find([.. Src(), .. typeof(EnbUnsetHooksTests).Assembly.GetTypes().Where(static t => t.Namespace == "EnbNext.App")]);
        string[] named = [.. s_reasons.SelectMany(static x => x.Hooks)];
        var unknown = found.Except(named).Order(StringComparer.Ordinal).ToArray();
        Assert.True(unknown.Length == 0, "nobody in src gives them anything (give them their real thing, make them an argument, or name them with a reason):\n" + string.Join('\n', unknown));
        Assert.True(OnlyInTheApp.Length == 0, "the text of the App gives them something, the start of the client (EnbClientStart and its host) does not:\n" + string.Join('\n', OnlyInTheApp));
        var old = s_reasons.Where(static x => !x.Why.StartsWith("Coming: ", StringComparison.Ordinal)).SelectMany(static x => x.Hooks).Except(found).Order(StringComparer.Ordinal).ToArray();
        Assert.True(old.Length == 0, "in the list, but somebody sets them or they are gone:\n" + string.Join('\n', old));
    }

    /// <summary>One that was found so: the built-in prototype at 00BFAEA8.</summary>
    [Fact]
    public void AModelNamedNullIsAnEmptyOne() => Assert.Equal("NULL", Assert.IsType<EnbNext.RetailRender.EnbNullRenderObjClass>(new EnbNext.RetailRender.EnbW3DAssetManager().CreateRenderObj("null")).GetName());

    private static IEnumerable<Type> Src()
    {
        foreach (string file in Directory.GetFiles(AppContext.BaseDirectory, "EnbNext.*.dll"))
            if (Path.GetFileNameWithoutExtension(file) is var name && !name.Contains("Test") && !name.Contains("DrawTrace"))
                foreach (var type in Assembly.Load(name).GetTypes()) yield return type;
    }

    private HashSet<string> Find(Type[] types)
    {
        foreach (var type in types)
        {
            if (!s_ported.Any(n => type.Namespace == n || type.Namespace?.StartsWith(n + ".", StringComparison.Ordinal) == true)) continue;
            foreach (var field in type.GetFields(All))
                if (!field.IsInitOnly && !field.IsLiteral && IsHook(field.FieldType) && !(type.IsDefined(typeof(CompilerGeneratedAttribute), false) || type.Name.Contains('<')) && !type.IsDefined(typeof(InlineArrayAttribute), false)) _hooks.Add(Key(field), field);
            foreach (var property in type.GetProperties(All))
                if (property.SetMethod is { } set && _hooks.GetValueOrDefault(Backing(type, property.Name)) is { } behind) AddSetter(type, set, behind);
            foreach (var e in type.GetEvents(All))
                if (e.AddMethod is { } add && type.GetField(e.Name, All) is { } behind && _hooks.ContainsKey(Key(behind))) AddSetter(type, add, behind);
        }

        foreach (var type in types)
            foreach (var method in type.GetMethods(All).Cast<MethodBase>().Concat(type.GetConstructors(All)))
                Read(type, method);
        var none = _hooks.Values.Where(f => !_given.Contains(f)).Select(NameOf).ToArray();
        OnlyInTheApp = [.. none.Where(IsSetInTheApp).Order(StringComparer.Ordinal)];
        return [.. none.Where(static name => !IsSetInTheApp(name))];
    }

    private static string NameOf(FieldInfo field) => field.DeclaringType!.Name + "." + Regex.Replace(field.Name, "^<(.*)>k__BackingField$", "$1");

    private static (Module, int) Backing(Type type, string name) => type.GetField($"<{name}>k__BackingField", All) is { } field ? Key(field) : default;

    private void AddSetter(Type type, MethodInfo set, FieldInfo behind)
    {
        Add(set);
        if (set.IsVirtual) Add(set.GetBaseDefinition());
        if (type.IsInterface || type.IsGenericTypeDefinition) return;
        foreach (var face in type.GetInterfaces())
        {
            var map = type.GetInterfaceMap(face);
            for (int i = 0; i < map.TargetMethods.Length; i++)
                if (map.TargetMethods[i] == set) Add(map.InterfaceMethods[i]);
        }

        void Add(MethodInfo method)
        {
            if (!_setters.TryGetValue(Key(method), out var list)) _setters.Add(Key(method), list = []);
            if (!list.Contains(behind)) list.Add(behind);
        }
    }

    // What is not compiled here (the window, the start) is read as text.
    private static readonly Lazy<string> s_app = new(static () =>
    {
        string? at = AppContext.BaseDirectory;
        while (at != null && !Directory.Exists(Path.Combine(at, "src", "EnbNext.App"))) at = Path.GetDirectoryName(at);
        return at == null ? "" : string.Join('\n', Directory.GetFiles(Path.Combine(at, "src", "EnbNext.App"), "*.cs", SearchOption.AllDirectories).Where(static f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)).Select(File.ReadAllText));
    });

    private static bool IsSetInTheApp(string name)
        => Regex.IsMatch(s_app.Value, Regex.Escape(name) + @"\s*(\+|\?\?)?=(?![=>])(?!\s*null)");

    /// <summary>A store that gives something: not null, and not a lambda that does nothing.</summary>
    private void Read(Type type, MethodBase method)
    {
        byte[]? il = (method.Attributes & (MethodAttributes.Abstract | MethodAttributes.PinvokeImpl)) == 0 ? method.GetMethodBody()?.GetILAsByteArray() : null;
        if (il == null) return;
        var typeArguments = type.IsGenericType ? type.GetGenericArguments() : null;
        var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        _setters.TryGetValue(Key(method), out var own);
        bool isNull = false, isEmpty = false;
        var joins = new HashSet<int>();                 // where two ways meet: one of them can bring something
        for (int i = 0; i < il.Length;)
        {
            if (joins.Contains(i)) (isNull, isEmpty) = (false, false);
            short value = il[i++];
            if (value == 0xFE) value = unchecked((short)(0xFE00 | il[i++]));
            var code = s_codes[value];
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
            if (code.FlowControl == FlowControl.Branch) joins.Add(i + (code.OperandType == OperandType.ShortInlineBrTarget ? (sbyte)il[operand] : BitConverter.ToInt32(il, operand)));
            if (code.OperandType == OperandType.InlineField)
            {
                var field = type.Module.ResolveField(BitConverter.ToInt32(il, operand), typeArguments, methodArguments)!;
                if (field.Name.StartsWith("<>9", StringComparison.Ordinal)) continue;           // the compiler keeps a lambda there: what it is stays known
                bool store = code == OpCodes.Stfld || code == OpCodes.Stsfld || code == OpCodes.Ldflda || code == OpCodes.Ldsflda;
                if (store && !isNull && !isEmpty && _hooks.TryGetValue(Key(field), out var hook) && own?.Contains(hook) != true) _given.Add(hook);
                (isNull, isEmpty) = (false, false);
            }
            else if (code.OperandType == OperandType.InlineMethod)
            {
                if (code == OpCodes.Ldftn)
                {
                    isNull = false;
                    isEmpty = DoesNothing(type.Module.ResolveMethod(BitConverter.ToInt32(il, operand), typeArguments, methodArguments)!);
                    continue;
                }

                var called = type.Module.ResolveMethod(BitConverter.ToInt32(il, operand), typeArguments, methodArguments)!;
                if (code == OpCodes.Newobj && called.DeclaringType is { } made && typeof(Delegate).IsAssignableFrom(made)) continue;
                if (!isNull && !isEmpty && _setters.TryGetValue(Key(called), out var hooks)) _given.UnionWith(hooks);
                (isNull, isEmpty) = (false, false);
            }
            else if (code == OpCodes.Ldnull) (isNull, isEmpty) = (true, false);
            else if (code != OpCodes.Dup && code != OpCodes.Nop) isNull = false;
        }
    }

    private static bool DoesNothing(MethodBase lambda)
    {
        if (!lambda.Name.Contains('<')) return false;
        byte[] il = lambda.GetMethodBody()?.GetILAsByteArray() ?? [];
        return il.Length <= 3 && il.All(static b => b is 0x00 or 0x14 or 0x15 or 0x16 or 0x17 or 0x2A);
    }
}
