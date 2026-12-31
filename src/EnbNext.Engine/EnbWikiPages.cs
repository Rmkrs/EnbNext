namespace EnbNext.Engine;

/// <summary>The addresses of the wiki, and the script that adds the buttons for a route to its pages.</summary>
internal static class EnbWikiPages
{
    internal const string WikiHome = "https://net7wiki.bmsite.net/", WikiAddress = WikiHome + "index.php?title=";

    /// <summary>The address a page's own request to the game goes to (never loaded: the route buttons' requests).</summary>
    internal const string PageRequestHost = "enbnext.invalid";
    private const string WikiRouteScript = @"(()=>{const places=@PLACES@;const norm=s=>(s||'').toLowerCase().replace(/_/g,' ').replace(/\(sic\)/g,' ').replace(/[‘’]/g,""'"").replace(/\s+/g,' ').trim();
const root=document.querySelector('#mw-content-text .mw-parser-output')||document.querySelector('.mw-parser-output');if(!root)return;
if(!document.getElementById('enbnext-route-style')){const st=document.createElement('style');st.id='enbnext-route-style';
st.textContent='.enbnext-route{display:inline-block;margin:0 2px 0 5px;padding:0 7px;border:0;border-radius:4px;background:#1f4fa8;color:#fff;font:600 11px/17px sans-serif;vertical-align:1px;cursor:pointer}.enbnext-route:hover{background:#2f68d8}.enbnext-route.done{background:#2f7d45}';
document.head.appendChild(st);}
for(const a of root.querySelectorAll('a[href]')){if(a.dataset.enbnextRoute)continue;let title='';
try{const u=new URL(a.href,location.href);if(u.hostname!==location.hostname)continue;title=u.searchParams.get('title')||(u.pathname.startsWith('/wiki/')?decodeURIComponent(u.pathname.substring(6)):'');}catch(e){continue;}
let sector=places[norm(title)];if(sector===undefined)sector=places[norm(a.textContent)];if(sector===undefined)continue;
a.dataset.enbnextRoute='1';const name=(a.textContent||title).trim();const b=document.createElement('button');b.type='button';b.className='enbnext-route';b.textContent='Route';b.title='Plan a route to '+name;
b.addEventListener('click',e=>{e.preventDefault();e.stopPropagation();for(const o of document.querySelectorAll('.enbnext-route.done')){o.classList.remove('done');o.textContent='Route';}b.classList.add('done');b.textContent='Route planned';
const f=document.createElement('iframe');f.style.display='none';f.src='https://@HOST@/route?sector='+sector+'&name='+encodeURIComponent(name);document.body.appendChild(f);setTimeout(()=>f.remove(),2000);});a.after(b);}})();";

    /// <summary>The page script that adds the Route buttons for these places (null: none known).</summary>
    internal static string? WikiRouteCode(IEnumerable<(string Name, uint Sector)> places)
    {
        var known = new Dictionary<string, uint>(StringComparer.Ordinal);
        foreach (var (name, sector) in places)
        {
            string key = string.Join(' ', name.Replace('\u2019', '\'').Replace('_', ' ').ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
            if (key.Length > 0) known.TryAdd(key, sector);
        }
        if (known.Count == 0) return null;
        return WikiRouteScript.Replace("@HOST@", PageRequestHost, StringComparison.Ordinal).Replace("@PLACES@", System.Text.Json.JsonSerializer.Serialize(known), StringComparison.Ordinal);
    }

    /// <summary>The wiki page named after a title, as Net7 Client Manager's first page for a mission: typographic
    /// quotes plain, [tags] as (tags), spaces as underscores (the wiki's page names).</summary>
    internal static Uri WikiPage(string title)
    {
        string name = string.Join('_', title.Replace('\u2019', '\'').Replace('\u2018', '\'').Replace('[', '(').Replace(']', ')')
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return new(WikiAddress + Uri.EscapeDataString(name));
    }
    /// <summary>The wiki's search for a name.</summary>
    internal static Uri WikiSearch(string text) => new(WikiAddress + "Special:Search&profile=default&search=" + Uri.EscapeDataString(text.Trim()));
}
