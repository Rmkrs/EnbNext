using System.Globalization;

namespace EnbNext.Engine;

/// <summary>Not in the original client: how a page of the web looks in a window whose background lets show through. At 100 per cent it is as its maker made it. Below that it is dark with light letters and its grounds fade, so that it can be read over space as over a planet: what is light is turned dark, what is dark
/// already only fades, and pictures keep their colors. The ground of the page itself stops fading at 40 per cent. The page does not load anew for it.</summary>
internal static class EnbPageGround
{
    /// <summary>To be run in a page: how solid it is from now on. In a page that only begins nothing is seen of it before it is ready.</summary>
    public static string Of(double solid) => Code + "enbGround(" + Math.Clamp(solid, 0, 1).ToString("0.###", CultureInfo.InvariantCulture) + ");";

    private const string Code = """
        if (!window.enbGround) window.enbGround = (function () {
          const sheet = new CSSStyleSheet(), known = new Map();
          const sides = ['top', 'right', 'bottom', 'left'], most = 'important';
          const skipped = /^(HTML|HEAD|SCRIPT|STYLE|LINK|META|TITLE|IMG|PICTURE|SOURCE|VIDEO|CANVAS|IFRAME|OBJECT|EMBED|BR|TEMPLATE|NOSCRIPT)$/;
          let solid = 1, hides = false, watches = null, paper = null, moves = false;
          // Less than this would leave letters, and links most of all, hard to read over something bright.
          const page = () => Math.max(.4, solid);

          // Colors: [red, green, blue, opacity].
          const parse = t => { const m = /^rgba?\(([\d.]+)[, ]+([\d.]+)[, ]+([\d.]+)(?:[, \/]+([\d.]+))?\)$/.exec(t); return m ? [+m[1], +m[2], +m[3], m[4] === undefined ? 1 : +m[4]] : null; };
          const light = c => .2126 * c[0] + .7152 * c[1] + .0722 * c[2] > 140;
          const write = (c, a) => 'rgba(' + c[0].toFixed(0) + ',' + c[1].toFixed(0) + ',' + c[2].toFixed(0) + ',' + a.toFixed(3) + ')';
          const near = (a, b) => Math.abs(a[0] - b[0]) + Math.abs(a[1] - b[1]) + Math.abs(a[2] - b[2]) < 30;
          function relight(c, how) {
            const r = c[0] / 255, g = c[1] / 255, b = c[2] / 255, high = Math.max(r, g, b), low = Math.min(r, g, b), l = (high + low) / 2, d = high - low;
            let h = 0;
            const s = d ? d / (1 - Math.abs(2 * l - 1)) : 0;
            if (d) h = high === r ? ((g - b) / d + 6) % 6 : high === g ? (b - r) / d + 2 : (r - g) / d + 4;
            const to = how(l), k = (1 - Math.abs(2 * to - 1)) * Math.min(1, s), x = k * (1 - Math.abs(h % 2 - 1)), m = to - k / 2;
            const p = h < 1 ? [k, x, 0] : h < 2 ? [x, k, 0] : h < 3 ? [0, k, x] : h < 4 ? [0, x, k] : h < 5 ? [x, 0, k] : [k, 0, x];
            return [(p[0] + m) * 255, (p[1] + m) * 255, (p[2] + m) * 255, c[3]];
          }
          const darker = c => { const n = relight(c, l => (1 - l) * .8); return [n[0] + 9, n[1] + 13, n[2] + 24, c[3]]; };
          const lighter = c => relight(c, l => Math.max(1 - l, .66));

          function forget(e) {
            const was = known.get(e);
            if (!was) return;
            for (const name in was.own) was.own[name][0] ? e.style.setProperty(name, was.own[name][0], was.own[name][1]) : e.style.removeProperty(name);
            known.delete(e);
          }
          function put(e, its, name, value) {
            if (!(name in its.own)) its.own[name] = [e.style.getPropertyValue(name), e.style.getPropertyPriority(name)];
            e.style.setProperty(name, value, most);
          }

          // What stands behind it: of the nearest one that has a ground, else of the page.
          function behind(e) {
            for (let p = e.parentElement; p; p = p.parentElement) { const its = known.get(p); if (its) return its; }
            if (paper) return { onLight: paper.onLight, ground: paper.color };
            const body = document.body, letters = body && parse(getComputedStyle(body).color);
            return { onLight: !letters || !light(letters), ground: null };
          }
          function look(e) {
            if (e.namespaceURI !== 'http://www.w3.org/1999/xhtml' || skipped.test(e.tagName)) return;
            const style = getComputedStyle(e), from = behind(e), its = { own: {}, onLight: from.onLight, ground: from.ground };
            const ground = parse(style.backgroundColor), picture = style.backgroundImage;
            if (ground && ground[3] > 0) {
              its.onLight = ground[3] > .5 ? light(ground) : from.onLight;
              its.color = light(ground) ? darker(ground) : ground;
              const room = e.getBoundingClientRect(), small = /^(BUTTON|INPUT|SELECT|TEXTAREA|OPTION|KBD|CODE|MARK)$/.test(e.tagName) || room.height < 48 && room.width < 240;
              // One of the color of what it lies on would only make that more solid.
              its.part = small && !/^(TD|TH|TR|LI|P|DIV)$/.test(e.tagName) ? 'small' : !from.ground ? 'first' : near(its.color, from.ground) ? 'none' : 'other';
              if (ground[3] > .5) its.ground = its.color;
            }
            if (picture.includes('gradient(')) {
              const colors = picture.match(/rgba?\([^)]*\)/g) || [], first = colors.length && parse(colors[0]);
              if (first && !(ground && ground[3] > .5)) its.onLight = light(first);
              its.gradient = picture;
            } else if (picture.includes('url(') && from.onLight && style.backgroundRepeat !== 'no-repeat' && e.getBoundingClientRect().width > innerWidth * .5) its.tiles = true;
            const letters = parse(style.color);
            if (letters && its.onLight && !light(letters)) its.letters = lighter(letters);
            its.edges = [];
            for (const side of sides) {
              if (style.getPropertyValue('border-' + side + '-width') === '0px') continue;
              const edge = parse(style.getPropertyValue('border-' + side + '-color'));
              if (edge && edge[3] > 0 && from.onLight) its.edges.push(['border-' + side + '-color', light(edge) ? relight(edge, l => Math.max(.28, 1 - l)) : lighter(edge)]);
            }
            if (from.onLight !== its.onLight && !its.letters) its.same = style.color; // what it has from the one around it stays as it was
            known.set(e, its);
          }
          function dress(e) {
            const its = known.get(e);
            if (!its) return;
            show(e, its);
            if (its.letters) put(e, its, 'color', write(its.letters, its.letters[3]));
            else if (its.same) put(e, its, 'color', its.same);
            for (const [name, color] of its.edges) put(e, its, name, write(color, color[3]));
            if (its.tiles) put(e, its, 'background-image', 'none');
          }
          // What goes with the slider.
          function show(e, its) {
            if (its.color) put(e, its, 'background-color', write(its.color, its.color[3] * (its.part === 'small' ? Math.max(.85, solid) : its.part === 'first' ? page() : its.part === 'none' ? 0 : page() * .6)));
            if (its.gradient) put(e, its, 'background-image', its.gradient.replace(/rgba?\([^)]*\)/g, t => { const c = parse(t); return c ? write(light(c) ? darker(c) : c, c[3] * page()) : t; }));
          }

          // Those, with what is in them; without any: the whole page.
          function all(from) {
            const list = from ? [] : [...document.querySelectorAll('*')];
            for (const e of from || []) {
              let inside = false;
              for (let p = e.parentElement; p && !inside; p = p.parentElement) inside = from.has(p);
              if (!inside) { list.push(e); for (const each of e.querySelectorAll('*')) list.push(each); }
            }

            for (const e of list) forget(e);
            // All is read before anything is written: what one has from another would be read changed, and slowly.
            for (const e of list) look(e);
            for (const e of list) dress(e);
          }
          const waits = () => document.readyState === 'loading' || [...document.querySelectorAll('link[rel~=stylesheet]')].some(l => !l.sheet && !l.disabled && (!l.media || matchMedia(l.media).matches));
          function rules() {
            sheet.replaceSync(solid < 1 ? ':root{color-scheme:dark;background-color:' + (paper ? write(paper.color, page()) : 'transparent') + '!important;text-shadow:0 0 2px #000,0 0 4px rgba(0,0,0,.8)' + (hides ? ';opacity:0!important' : '') + '}*,*::before,*::after{transition:none!important}' : '');
            if (!document.adoptedStyleSheets.includes(sheet)) document.adoptedStyleSheets = [...document.adoptedStyleSheets, sheet];
          }
          function ready() {
            if (solid >= 1 || hides && waits()) return;
            turn();
          }
          function turn() {
            hides = false;
            // What the root has of its own is hidden by the rules.
            sheet.disabled = true;
            const own = document.documentElement && parse(getComputedStyle(document.documentElement).backgroundColor);
            sheet.disabled = false;
            paper = own && own[3] > .5 ? { onLight: light(own), color: light(own) ? darker(own) : own } : null;
            all();
            rules();
          }
          function begin() {
            watches = new MutationObserver(list => {
              if (hides) return;
              // Together: a long table that gets its rows one by one would be measured anew for each of them.
              const from = new Set();
              let gone = false;
              for (const one of list) {
                gone ||= one.removedNodes.length > 0;
                if (one.type === 'attributes') from.add(one.target);
                else for (const e of one.addedNodes) if (e.nodeType === 1) from.add(e);
              }
              for (const e of from) if (!e.isConnected) from.delete(e);
              if (from.has(document.documentElement)) turn();
              else if (from.size) all(from);
              if (gone) for (const e of known.keys()) if (!e.isConnected) known.delete(e);
            });
            watches.observe(document, { subtree: true, childList: true, attributes: true, attributeFilter: ['class'] });
          }
          document.addEventListener('DOMContentLoaded', ready);
          document.addEventListener('load', e => { if (e.target.tagName === 'LINK') ready(); }, true);
          addEventListener('load', ready);

          return function (now) {
            const was = solid;
            solid = now;
            if (now >= 1) {
              if (was >= 1) return;
              watches.disconnect();
              for (const e of [...known.keys()]) forget(e);
              hides = false;
              rules();
              return;
            }
            if (was < 1) {
              if (!moves) requestAnimationFrame(() => { moves = false; if (solid < 1) { rules(); for (const [e, its] of known) show(e, its); } });
              moves = true;
              return;
            }
            hides = waits();
            if (hides) setTimeout(() => { if (hides && solid < 1) turn(); }, 4000);
            rules();
            begin();
            ready();
          };
        })();

        """;
}
