namespace EnbNext.App;

/// <summary>Where a page is in its history. The browser says nothing of it, so a script in the page writes one line whenever another entry of the history is shown, with the key the browser gave that entry and whether there are others.
/// Any other line is not ours, and nothing of it is kept.</summary>
internal sealed class BrowserPageSteps
{
    private const string Mark = "enbnext-step ";

    internal const string Code = "(()=>{const n=self.navigation;if(!n)return;const say=()=>{const e=n.currentEntry;if(e&&e.key)console.error('" + Mark + "'+(history.length>1?1:0)+' '+e.key);};" +
        "n.addEventListener('currententrychange',say);addEventListener('pageshow',say);say();})()";

    // By the order in which they were first seen: the place of a key stays what it is.
    private readonly List<Guid> _seen = [];

    /// <summary>The one that is shown; 0 is the first.</summary>
    internal int Now { get; private set; }

    /// <summary>The line of the script; null: another one.</summary>
    internal static (Guid Key, bool Others)? Read(ReadOnlySpan<char> line) =>
        line.Length == Mark.Length + 38 && line.StartsWith(Mark, StringComparison.Ordinal) && line[Mark.Length] is '0' or '1' && line[Mark.Length + 1] == ' ' && Guid.TryParseExact(line[(Mark.Length + 2)..], "D", out var key)
            ? (key, line[Mark.Length] == '1') : null;

    internal void Hear(Guid key, bool others)
    {
        // Alone in the history, it is the first, also when it took the place of one that was seen before.
        if (!others) _seen.Clear();
        Now = _seen.IndexOf(key);
        if (Now >= 0) return;
        Now = _seen.Count;
        _seen.Add(key);
    }
}
