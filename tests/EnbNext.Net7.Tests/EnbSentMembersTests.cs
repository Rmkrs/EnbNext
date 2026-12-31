using System.Reflection;
using System.Text.RegularExpressions;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>A packet the client sends has one member. The interface of a window names it, EnbSClient fills it: a second member for the same packet, or one that sends nothing, is told here.</summary>
public sealed class EnbSentMembersTests
{
    // A packet that is not made in one place, and why: retail sends it from two functions, or its chunk is still open.
    private static readonly Dictionary<string, string> s_others = new()
    {
    };

    // An address that the texts of more than one member name, and what it is.
    private static readonly Dictionary<string, string> s_shared = new()
    {
        ["00728150"] = "SClientQueueOutgoingPacket",
        ["0074EDB0"] = "what the player answers to a question, with a packet for each kind of question",
    };

    private sealed record Source(string Name, string[] Lines);

    private static List<Source> Engine()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "EnbNext.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
        return [.. Directory.EnumerateFiles(Path.Combine(root.FullName, "src", "EnbNext.Engine"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(obj)).Select(f => new Source(Path.GetFileName(f), File.ReadAllLines(f)))];
    }

    private static bool IsComment(string line) => line.TrimStart().StartsWith("//", StringComparison.Ordinal);

    // The Send... members of the interfaces of the sclient, each with the text above it.
    private static Dictionary<string, string> Members(List<Source> sources)
    {
        var names = typeof(EnbSClient).GetInterfaces().ToHashSet();
        Dictionary<string, string> all = [];
        foreach (var source in sources)
        {
            Type? now = null;
            string text = "", last = "";
            foreach (string line in source.Lines)
            {
                if (Regex.Match(line, @"^(?:public |internal )?(?:unsafe |partial )*(interface|class|struct|enum|record)\b\s*(\w+)") is { Success: true } type)
                    now = type.Groups[1].Value == "interface" ? names.FirstOrDefault(n => n.Name == type.Groups[2].Value) : null;
                if (now is null) continue;
                if (line.TrimStart().StartsWith("///", StringComparison.Ordinal)) text += line;
                else
                {
                    if (text.Contains("<inheritdoc", StringComparison.Ordinal)) text = last;
                    if (Regex.Match(line, @"^    [\w?*<>]+ (Send\w+)\(") is { Success: true } member) all.Add(now.Name + "." + member.Groups[1].Value, text);
                    if (text.Length > 0) last = text;
                    text = "";
                }
            }
        }
        return all;
    }

    [Fact]
    public void EachMemberIsFilled()
    {
        var texts = Members(Engine());
        List<string> open = [];
        int members = 0;
        foreach (var type in typeof(EnbSClient).GetInterfaces())
        {
            var map = typeof(EnbSClient).GetInterfaceMap(type);
            for (int i = 0; i < map.InterfaceMethods.Length; i++)
            {
                string name = map.InterfaceMethods[i].Name;
                if (map.InterfaceMethods[i].DeclaringType != type || !name.StartsWith("Send", StringComparison.Ordinal)) continue;
                members++;
                Assert.True(texts.ContainsKey(type.Name + "." + name), type.Name + "." + name + " was not found in the sources");
                if (map.TargetMethods[i] is { } target && target.DeclaringType is { IsInterface: false }) continue;
                // Who needs one more member fills it.
                open.Add(type.Name + "." + name + " sends nothing; is there a member for this packet, or is it to be filled in EnbSClient.Sends.cs?");
            }
        }
        Assert.True(open.Count == 0, string.Join("\n", open));
        Assert.True(members > 40, members.ToString());
    }

    [Fact]
    public void NoTwoMembersAreForTheSamePacket()
    {
        Dictionary<string, HashSet<string>> named = [];
        HashSet<string> shared = [];
        List<string> twice = [];
        foreach (var (member, text) in Members(Engine()))
        {
            bool says = false;
            foreach (Match packet in Regex.Matches(text, @"\b00[4-9A-F][0-9A-F]{5}\b|(?<=[Pp]ackets? )0x[0-9A-F]{2,4}\b"))
            {
                if (!named.TryGetValue(packet.Value, out var who)) named.Add(packet.Value, who = []);
                who.Add(text + "\n" + member); // members under one text are meant to be together
                says |= !s_shared.ContainsKey(packet.Value);
            }
            if (!says) twice.Add(member + ": its text does not say which packet it is, by number or by an address");
        }
        foreach (var (address, who) in named)
        {
            if (who.Select(w => w[..w.LastIndexOf('\n')]).Distinct().Count() < 2) continue;
            if (s_shared.ContainsKey(address)) shared.Add(address);
            else twice.Add(address + ": " + string.Join(", ", who.Select(w => w[(w.LastIndexOf('\n') + 1)..])));
        }
        Assert.True(twice.Count == 0, string.Join("\n", twice));
        Assert.Equal(s_shared.Keys.Order(StringComparer.Ordinal), shared.Order(StringComparer.Ordinal)); // the list says nothing that is no longer so
        Assert.True(named.Count > 30, named.Count.ToString());
    }

    [Fact]
    public void EachPacketIsMadeInOneMember()
    {
        var sources = Engine();
        // The classes that are sent, and their tables where there is more than one packet in a class.
        Dictionary<string, HashSet<string>> makers = [];
        Dictionary<string, string> opcodes = [];
        List<string> twice = [];
        foreach (var source in sources)
        {
            string type = "";
            foreach (string line in source.Lines)
            {
                if (IsComment(line)) continue;
                if (Regex.Match(line, @"^(?:public |internal |unsafe |static |partial )*(?:struct|class) (\w+)") is { Success: true } start) type = start.Groups[1].Value;
                if (Regex.Match(line, @"EnbPacketVt\* (\w+) = EnbSentPacket\.MakeTable\(typeof\((\w+)\)") is { Success: true } table) makers.Add(table.Groups[2].Value + "." + table.Groups[1].Value, []);
                // The packet's own function for the envelope: no two of them with the same number.
                if (Regex.Match(line, @"\((?:self|packet|&self->Base|\(EnbPacket\*\)self), (0x[0-9A-F]+)\)") is { Success: true } number && type.EndsWith("Packet", StringComparison.Ordinal) && !opcodes.TryAdd(number.Groups[1].Value, type))
                    twice.Add(number.Groups[1].Value + ": " + opcodes[number.Groups[1].Value] + " and " + type);
            }
        }
        var single = makers.Keys.GroupBy(k => k[..k.IndexOf('.')]).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
        foreach (var source in sources)
        {
            string type = "", member = "";
            foreach (string line in source.Lines)
            {
                if (IsComment(line)) continue;
                if (Regex.Match(line, @"^(?:public |internal |unsafe |static |partial )*(?:struct|class) (\w+)") is { Success: true } start) type = start.Groups[1].Value;
                if (Regex.Match(line, @"^    (?=\S)(?:[\w?*<>\[\],]+ )+([\w.]+)\(") is { Success: true } head) member = type + "." + head.Groups[1].Value;
                foreach (Match use in Regex.Matches(line, @"\b(Enb\w+Packet)\.(\w+)"))
                {
                    if (use.Groups[1].Value == type) continue; // its own functions
                    string key = use.Value;
                    if (use.Groups[2].Value == "Construct" && single.TryGetValue(use.Groups[1].Value, out string? only)) key = only;
                    if (makers.TryGetValue(key, out var who)) who.Add(member);
                }
            }
        }
        List<string> listed = [];
        foreach (var (packet, who) in makers)
        {
            if (who.Count == 1) continue;
            if (s_others.ContainsKey(packet)) listed.Add(packet);
            else twice.Add(packet + ": " + (who.Count == 0 ? "nobody makes it" : string.Join(", ", who.Order(StringComparer.Ordinal))));
        }
        Assert.True(twice.Count == 0, string.Join("\n", twice));
        Assert.Equal(s_others.Keys.Order(StringComparer.Ordinal), listed.Order(StringComparer.Ordinal));
        Assert.True(makers.Count > 50 && opcodes.Count > 50, makers.Count + " " + opcodes.Count);
    }
}
