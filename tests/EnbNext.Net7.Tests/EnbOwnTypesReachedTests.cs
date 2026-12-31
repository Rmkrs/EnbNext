using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using EnbNext.App;
using EnbNext.Engine;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>Every type of Next's own is reached from the program of the ported client, by its code, or is named here with the reason. Beside EnbOwnThingsTests, which looks at the objects of a client that runs: a window can only be found there when it hangs on the client
/// or the desk; here is the rest, a static class, a store, a part of the login. It reads the code of the built assemblies; what a class overrides counts as reached as soon as somebody makes it.</summary>
public sealed class EnbOwnTypesReachedTests(ITestOutputHelper output)
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>Not reached, and why. A line whose type is reached is red too.</summary>
    private static readonly (string Name, string Why)[] NotReached =
    [
    ];

    private static bool IsOwn(Type type)
    {
        if (type.IsNested || type.IsInterface || type.IsEnum || type.IsSubclassOf(typeof(Delegate)) || type.IsDefined(typeof(CompilerGeneratedAttribute)) || type.Namespace is not { } space || space.EndsWith("Tests", StringComparison.Ordinal)) return false;
        string name = type.Name;
        bool own = name.StartsWith("EnbOwn", StringComparison.Ordinal) || name.StartsWith("EnbHost", StringComparison.Ordinal) || name.StartsWith("EnbModernChat", StringComparison.Ordinal) || name.StartsWith("EnbNext", StringComparison.Ordinal)
            || name.Length > 4 && name.StartsWith("Next", StringComparison.Ordinal) && char.IsUpper(name[4]);
        return own && type.GetMethods(All).Cast<MethodBase>().Concat(type.GetConstructors(All)).Any(static m => !m.IsAbstract);
    }

    [Fact]
    public void EveryTypeOfNextsOwnIsReachedFromTheProgram()
    {
        var walk = new Walk();
        walk.Go(typeof(EnbHostProgram).GetMethod(nameof(EnbHostProgram.Run))!);
        walk.All();
        var own = typeof(EnbHostProgram).Assembly.GetReferencedAssemblies().Where(static a => a.Name!.StartsWith("EnbNext", StringComparison.Ordinal)).Select(Assembly.Load).Append(typeof(EnbHostProgram).Assembly).SelectMany(static a => a.GetTypes()).Where(IsOwn).ToArray();
        output.WriteLine($"{own.Length} types of Next's own, {walk.Methods} methods reached");
        Assert.True(own.Length > 120 && walk.Methods > 5000, $"{own.Length} {walk.Methods}");
        string[] not = [.. own.Where(t => !walk.Types.Contains(t)).Select(static t => t.Name).Order(StringComparer.Ordinal)];
        output.WriteLine(string.Join("\n", not));
        string unnamed = string.Join("\n", not.Where(static n => !NotReached.Any(x => x.Name == n)));
        Assert.True(unnamed.Length == 0, "not reached from EnbHostProgram.Run:\n" + unnamed);
        string idle = string.Join("\n", NotReached.Select(static x => x.Name).Where(n => !not.Contains(n)));
        Assert.True(idle.Length == 0, "named here without need:\n" + idle);
    }

    // From method to method, through all assemblies of EnbNext.
    private sealed class Walk
    {
        private static readonly Dictionary<short, OpCode> s_codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static).Select(static f => (OpCode)f.GetValue(null)!).ToDictionary(static c => c.Value);
        private readonly HashSet<(Module, int)> _seen = [];
        private readonly HashSet<Type> _made = [];
        private readonly Stack<MethodBase> _waiting = new();
        public readonly HashSet<Type> Types = [];
        public int Methods => _seen.Count;

        private static Type Open(Type type)
        {
            while (type.HasElementType) type = type.GetElementType()!;
            return type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        }

        private static bool IsOurs(Type type) => !type.IsGenericParameter && !type.IsFunctionPointer && type.Assembly.GetName().Name!.StartsWith("EnbNext", StringComparison.Ordinal);

        // It is there, or something static of it is asked for.
        private void Touch(Type type)
        {
            type = Open(type);
            if (!IsOurs(type) || !Types.Add(type)) return;
            if (type.TypeInitializer is { } first) Go(first);
        }

        // Somebody makes one: what others can call without knowing it.
        private void Make(Type type)
        {
            for (type = Open(type); IsOurs(type) && _made.Add(type);)
            {
                Touch(type);
                foreach (var method in type.GetMethods(EnbOwnTypesReachedTests.All)) if (method.IsVirtual) Go(method);
                if (type.BaseType is not { } parent) return;
                type = Open(parent);
            }
        }

        public void Go(MethodBase method)
        {
            if (method.DeclaringType is not { } type || !IsOurs(Open(type)) || !_seen.Add((method.Module, method.MetadataToken))) return;
            Touch(type);
            _waiting.Push(type.IsGenericType || method.IsGenericMethod ? method.Module.ResolveMethod(method.MetadataToken)! : method);
        }

        public void All()
        {
            while (_waiting.TryPop(out var method)) Read(method);
        }

        private void Arguments(Type[] types)
        {
            foreach (var type in types)
            {
                if (type.IsGenericParameter) continue;
                Make(type);
                if (type.IsGenericType) Arguments(type.GetGenericArguments());
            }
        }

        private void Read(MethodBase method)
        {
            if (method.GetCustomAttribute<StateMachineAttribute>() is { } machine)
            {
                Make(machine.StateMachineType);
                foreach (var part in machine.StateMachineType.GetMethods(EnbOwnTypesReachedTests.All)) Go(part);
            }

            if ((method.Attributes & (MethodAttributes.Abstract | MethodAttributes.PinvokeImpl)) != 0 || method.GetMethodBody()?.GetILAsByteArray() is not { } code) return;
            Type[]? ofType = method.DeclaringType is { IsGenericType: true } d ? d.GetGenericArguments() : null, ofMethod = method.IsGenericMethod ? method.GetGenericArguments() : null;
            for (int i = 0; i < code.Length;)
            {
                short value = code[i++];
                if (value == 0xFE) value = unchecked((short)(0xFE00 | code[i++]));
                var op = s_codes[value];
                int at = i;
                i += op.OperandType switch
                {
                    OperandType.InlineNone => 0,
                    OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                    OperandType.InlineVar => 2,
                    OperandType.InlineI8 or OperandType.InlineR => 8,
                    OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(code, at),
                    _ => 4,
                };
                if (op.OperandType is not (OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok or OperandType.InlineMethod)) continue;
                switch (method.Module.ResolveMember(BitConverter.ToInt32(code, at), ofType, ofMethod))
                {
                    case FieldInfo field:
                        if (field.IsStatic) Touch(field.DeclaringType!);
                        break;
                    case Type type when op == OpCodes.Initobj || op == OpCodes.Newarr || op == OpCodes.Ldtoken:
                        Make(type);
                        break;
                    case MethodBase called:
                        if (called.DeclaringType is { IsGenericType: true } owner) Arguments(owner.GetGenericArguments());
                        if (called.IsGenericMethod) Arguments(called.GetGenericArguments());
                        if (op == OpCodes.Newobj) Make(called.DeclaringType!);
                        Go(called);
                        break;
                }
            }
        }
    }
}
