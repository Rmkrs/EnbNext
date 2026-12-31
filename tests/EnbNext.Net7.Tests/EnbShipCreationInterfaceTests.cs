using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using W = EnbNext.Engine.EnbShipCreationInterface;

namespace EnbNext.Net7.Tests;

/// <summary>What a test looks at on a ship that is put together (<see cref="EnbShipModel"/>).</summary>
internal static class EnbShipProbe
{
    /// <summary>Every mesh with the part of the ship it belongs to, found as 0080F020 finds it.</summary>
    public static void Visit(EnbRenderObjClass obj, Action<EnbMeshClass, int> see, int region = 0)
    {
        if (obj.GetClassId() == 0)
        {
            see((EnbMeshClass)obj, region);
            return;
        }
        for (int bone = 0; bone < obj.GetNumBones(); bone++)
        {
            string name = obj.GetBoneName(bone)!;
            int here = name.Length > 2 && name[0] == '~' && char.IsAsciiDigit(name[1]) && char.IsAsciiDigit(name[2]) ? int.Parse(name[1..3]) : region;
            for (int i = 0; i < obj.GetNumSubObjectsOnBone(bone); i++)
            {
                var part = obj.GetSubObjectOnBone(i, bone)!;
                Visit(part, see, here);
                part.ReleaseRef();
            }
        }
    }

    /// <summary>What the material of each part of the ship is: "region.half colour mapper".</summary>
    public static string[] Paint(EnbRenderObjClass hull)
    {
        SortedSet<string> all = new(StringComparer.Ordinal);
        Visit(hull, (mesh, region) =>
        {
            var info = mesh.GetMaterialInfo();
            for (int i = 0; i < info.VertexMaterials.Count; i++)
            {
                var m = info.VertexMaterials[i]!;
                if (m.Name.Length < 3 || m.Name[0] != '~' || m.Name[1] is not ('S' or 's') || m.Name[2] is not ('1' or '2')) continue;
                var c = m.GetDiffuse();
                all.Add(FormattableString.Invariant($"{region}.{m.Name[2]} {c.X:0.00} {c.Y:0.00} {c.Z:0.00} {(m.Mappers[1] is EnbAxisGridClassicMapperClass ? "flat" : "grid")}"));
            }
            info.ReleaseRef();
        });
        return [.. all];
    }

    /// <summary>The textures on the places of a decal, "decal01 name".</summary>
    public static string[] Decals(EnbRenderObjClass hull)
    {
        SortedSet<string> all = new(StringComparer.Ordinal);
        Visit(hull, (mesh, _) =>
        {
            string name = mesh.GetName()!.Split('.')[^1].ToLowerInvariant();
            if (name.StartsWith("decal")) 
            {
                var material = mesh.Model!.CurrentMaterial;
                string texture = material.Textures[0]?.Name.ToLowerInvariant() ?? "none";
                all.Add(name[..7] + " " + texture + (texture == "none" || material.VertexMaterials[0]!.GetDiffuse() == Vector3.One ? "" : " coloured"));
            }
        });
        return [.. all];
    }

    /// <summary>What is on the bones of the engines' light, whether it is hidden.</summary>
    public static List<bool> Glows(EnbRenderObjClass obj)
    {
        List<bool> all = [];
        for (int bone = 0; bone < obj.GetNumBones(); bone++)
        {
            string name = obj.GetBoneName(bone)!;
            bool glows = name.StartsWith("exhaust", StringComparison.OrdinalIgnoreCase) || name.Length == 4 && name.StartsWith("eng", StringComparison.OrdinalIgnoreCase) && char.IsAsciiDigit(name[3]);
            for (int i = 0; i < obj.GetNumSubObjectsOnBone(bone); i++)
            {
                var part = obj.GetSubObjectOnBone(i, bone)!;
                if (glows) all.Add(part.IsHidden());
                else all.AddRange(Glows(part));
                part.ReleaseRef();
            }
        }
        return all;
    }

    public static Vector3[] NameColours(EnbRenderObjClass hull)
    {
        List<Vector3> all = [];
        Visit(hull, (mesh, _) =>
        {
            if (mesh.GetName()!.Split('.')[^1].StartsWith("namedecal", StringComparison.OrdinalIgnoreCase)) all.Add(mesh.Model!.CurrentMaterial.VertexMaterials[0]!.GetDiffuse());
        });
        return [.. all];
    }

    public static EnbTextureClass?[] NameTextures(EnbRenderObjClass hull)
    {
        List<EnbTextureClass?> all = [];
        Visit(hull, (mesh, _) =>
        {
            if (mesh.GetName()!.Split('.')[^1].StartsWith("namedecal", StringComparison.OrdinalIgnoreCase)) all.Add(mesh.Model!.CurrentMaterial.Textures[0]);
        });
        return [.. all];
    }

    /// <summary>What stands on the bones that begin so: "~03_01 STE01".</summary>
    public static string[] On(EnbRenderObjClass? obj, string places)
    {
        List<string> all = [];
        for (int bone = 0; obj is not null && bone < obj.GetNumBones(); bone++)
        {
            if (!obj.GetBoneName(bone)!.StartsWith(places, StringComparison.OrdinalIgnoreCase)) continue;
            for (int i = 0; i < obj.GetNumSubObjectsOnBone(bone); i++)
            {
                var part = obj.GetSubObjectOnBone(i, bone)!;
                all.Add(obj.GetBoneName(bone)! + " " + part.GetName()!.ToUpperInvariant());
                part.ReleaseRef();
            }
        }
        return [.. all];
    }
}

/// <summary>The ship of a new character (ui_shipcust.cpp 00622180) on the character view, with the installed models, texts, ships, palettes and insignia.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbShipCreationInterfaceTests : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly EnbCharacterViewTests _globals = new(); // puts back the people, the tutorial and the sound
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;

    public EnbShipCreationInterfaceTests(ITestOutputHelper output)
    {
        _output = output;
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        EnbInputGadget.ActiveUI = null;
    }

    public void Dispose()
    {
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        EnbInputHandlers.Host = _host;
        EnbInputGadget.ActiveUI = null;
        _globals.Dispose();
    }

    private sealed class Pointer : EnbMouseHandler
    {
        private float _x, _y;
        public override void GetPosition(out float x, out float y) => (x, y) = (_x, _y);
        public override void SetPosition(float x, float y) => (_x, _y) = (x, y);
    }

    private sealed class Question : IEnbViewQuestion
    {
        public readonly List<string> Asked = [];
        public int Answer;
        public bool Open7C { get; set; }
        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width)
        {
            Asked.Add(Encoding.Latin1.GetString(kind[..^1]) + "|" + Encoding.Latin1.GetString(text[..^1]));
            Open7C = true;
        }
        public int TakeAnswer(ReadOnlySpan<byte> kind) => Answer;
        public void Close() => (Open7C, Answer) = (false, 0);
    }

    private sealed class Login : IEnbLooksTask
    {
        public readonly List<string> Said = [];
        public W? Window;
        public IEnbInterfaceMouse? Mouse18 => null;
        public void Quit() => Said.Add("quit");
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore) => Window = mode == 6 ? new W(view, scene, this, modeBefore == 5) : null;
        public int ModeBefore28 => 4;
        public void GoNext() => Said.Add("next");
        public void GoBack() => Said.Add("back");
    }

    private const string ClickSound = "Login_Mouse_Click 2", BeepSound = "ButtonClick02.wav 2";

    private sealed class Stage : IDisposable
    {
        public readonly Rig Rig;
        public readonly Login Task = new();
        public readonly Question Question = new();
        public readonly List<string> Sounds = [];
        public readonly EnbCharacterView View;
        public W Window => Task.Window!;
        public EnbRenderObjClass Model => View.Models1B8[0]!;
        public EnbShipModel Ship => Window.Ship84;
        public EnbShipData* Data => Ship.Data;
        public EnbRenderObjClass Hull => Ship.Hull160!;
        public EnbShipPip Pip => Window.Pip22C!;

        public Stage(Rig rig, int race, int profession)
        {
            Rig = rig;
            EnbInputHandlers.Mouse = new Pointer(); // the rig puts the old one back
            EnbRslSoundSystem.LoadAudioResource = (sound, priority) =>
            {
                int end = sound.IndexOf((byte)0);
                Sounds.Add(Encoding.Latin1.GetString(end < 0 ? sound : sound[..end]) + " " + priority);
                return null;
            };
            // As the login task does it (007675D0): it makes the view and tells it the mode; the view makes the window and steps it.
            View = new EnbCharacterView(Task, 4) { Object34 = Question };
            EnbClientAvatarData.CopyInto(EnbClientAvatarData.CreateDefault(race, profession, 0), View.Looks88);
            View.SetMode(6);
        }

        public void Dispose() => EnbCharacterViewTests.Drop(View);

        public void Frame(uint time = 50)
        {
            Rig.Pass(time);
            View.UpdateView();
            View.StopSpeech(); // there is no sound here to say it with
            View.Render(true);
        }

        public void Do(int action, string? sound = BeepSound)
        {
            Sounds.Clear();
            bool used = Window.OnAction(action);
            Assert.Equal(action is W.ActionContinue or W.ActionBack or W.ActionQuit, used);
            Assert.Equal(sound is null ? [] : [sound], Sounds);
        }

        /// <summary>The player clicks on a tab; the page is there in the next frame.</summary>
        public void Page(int tab)
        {
            Do(tab);
            Frame();
        }

        public EnbUiButtonGadget Button(int action) => Window.Buttons238[action].Gadget00!;

        public void Pull(float x, float y, bool press = true)
        {
            var gadget = (EnbMovingButtonGadget)Window.Palette24C.Gadget00!;
            gadget.GetBox(out var box);
            float sx = box.Center.X + (x * 2 - 1) * box.Extent.X, sy = box.Center.Y + (y * 2 - 1) * box.Extent.Y;
            EnbInputHandlers.Mouse!.SetPosition((sx + 320f) / 640f, (240f - sy) / 480f);
            if (press)
            {
                gadget.Pressed64 = true;
                Window.OnAction(W.ActionPalette); // the gadget says so when it is pressed
            }
            else gadget.Held65 = true;
            Frame();
            Assert.False(gadget.Pressed64 || gadget.Held65);
        }

        public Vector2 Puller()
        {
            var field = Window.Palette24C;
            field.Gadget00!.GetBox(out var box);
            Model.ValidateTransform();
            Model.UpdateSubObjectTransforms();
            field.Puller04!.ValidateTransform();
            var at = field.Puller04.Transform;
            return new Vector2((at.M14 - box.Center.X + box.Extent.X) / (box.Extent.X * 2), (at.M24 - box.Center.Y + box.Extent.Y) / (box.Extent.Y * 2));
        }

        /// <summary>The colour of the palette's picture at a part of it, from the left and from below.</summary>
        public Vector3 Picture(Vector2 at) => EnbLooksPicture.GetColour(((EnbMovingButtonGadget)Window.Palette24C.Gadget00!).Object30!, at.X, 1f - at.Y);

        public EnbInterfaceTextElementRenderObj Text(string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), Model);
        public ref EnbShipPaint Paint(int part, int colour) => ref Data->Parts[part * 2 + colour];
        public string Lit()
        {
            Assert.All(Window.Buttons238.Where(b => b.Gadget00 is not null), b => Assert.Equal((b.Gadget00!.Flash20.Present, b.Gadget00.Flash20.Present), ((b.Gadget00.Flags2C & 0x800) != 0, b.Chosen14)));
            return string.Join(",", Enumerable.Range(0, Window.Buttons238.Length).Where(i => Window.Buttons238[i].Gadget00?.Flash20.Present ?? false).Select(i => i.ToString("X")));
        }
        public string Name() => Encoding.Latin1.GetString(new ReadOnlySpan<byte>(Data->Name, 0x1A)).Split('\0')[0];
        public IEnumerable<string> Told => Rig.Said;
    }

    private static void With(Action<Stage> body, int race = 0, int profession = 0) => EnbCharacterViewTests.With(rig =>
    {
        using var stage = new Stage(rig, race, profession);
        body(stage);
    });

    private static void Near(Vector2 expected, Vector2 actual, float within = 2e-3f) => Assert.True((expected - actual).Length() <= within, $"{expected} expected, {actual}");
    private static Vector3 Rgb(in EnbShipPaint p) => new(p.Colour[0], p.Colour[1], p.Colour[2]);

    // As client.exe has them (00625A60): what a button does, its part, its text.
    private const string Turns = " C:TURN_UP D:TURN_DOWN E:TURN_LEFT F:TURN_RIGHT 2B:PAN_LEFT 2C:PAN_RIGHT 2D:PAN_UP 2E:PAN_DOWN 2F:ZOOM_IN 30:ZOOM_OUT 31:PAN 32:TURN",
        Tabs = "1:HULL_TAB:hull_tab_fa_ship 2:INSIGNIA_TAB:insignia_tab_fa_ship 3:NAME_TAB:name_tab_fa_ship 4:PAINT_TAB:paint_tab_fa_ship ";
    private static readonly string[] Pages =
    [
        Tabs + "5:CONFIRM:confirm_fa_ship01 6:EXIT:exit_fa_ship01 7:HULL_LEFT 8:HULL_RIGHT 9:WING_LEFT A:WING_RIGHT B:RANDOM:RANDOM_fa_ship01" + Turns,
        Tabs + "5:CONFIRM:confirm_fa_ship02 6:EXIT:exit_fa_ship02 11:GLOSSY:glossy_fa_ship02 10:FLAT:flat_fa_ship02 B:RANDOM:RANDOM_fa_ship02 12:METAL00 13:METAL01 14:METAL02 15:PRIMARY:primary_fa_ship02 "
            + "16:SECONDARY:secondary_fa_ship02 17:HULL:hull_fa_ship02 18:WING:wing_fa_ship02 19:PROFESSION:profession_fa_ship02 1A:ENGINE:engine_fa_ship02" + Turns,
        Tabs + "5:CONFIRM:confirm_fa_ship03 6:EXIT:exit_fa_ship03 B:RANDOM:RANDOM_fa_ship03 29:LEFT 2A:RIGHT 1D:D00:NONE_fa_ship03 1E:D01 1F:D02 20:D03 21:D04 22:D05 23:D06 24:D07 25:D08 26:D09" + Turns,
        Tabs + "5:CONFIRM:confirm_fa_ship04 6:EXIT:exit_fa_ship04 B:RANDOM:RANDOM_fa_ship04 1B:NAME:NAME_fa_ship04" + Turns,
    ];
    private static readonly int[] TabOf = [W.ActionHullTab, W.ActionPaintTab, W.ActionInsigniaTab, W.ActionNameTab];

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_part_and_every_text_is_in_the_four_installed_models() => With(s =>
    {
        var w = s.Window;
        string[] flash = ["1", "4,11,15,17", "2", "3"];
        foreach (int page in (int[])[0, 1, 2, 3, 1, 0, 3, 2, 0])
        {
            if (page != w.Page234) s.Page(TabOf[page]);
            Assert.Equal((page, "FA_SHIP0" + (page + 1)), (w.Page234, s.Model.GetName()!.ToUpperInvariant()));
            var all = Pages[page].Split(' ').Select(x => x.Split(':')).ToDictionary(x => Convert.ToInt32(x[0], 16));
            for (int i = 0; i < w.Buttons238.Length; i++)
            {
                var button = w.Buttons238[i];
                Assert.Equal(all.ContainsKey(i), button.Gadget00 is not null);
                if (button.Gadget00 is not { } gadget) continue;
                var part = s.Model.GetSubObjectByName(all[i][1])!;
                Assert.Same(part, gadget.Object30);
                part.ReleaseRef();
                Assert.Equal((0x55u, 3u, true), (gadget.EventMask10, gadget.Looks60, gadget.IsEnabled() || page == 2 && i == W.ActionInsigniaBack ));
                Assert.Equal(all[i].Length > 2 ? all[i][2] + "\0" : null, button.Text0C is null ? null : Encoding.ASCII.GetString(button.Text0C));
                if (button.Text0C is not null) Assert.NotNull(EnbAttachedTexts.Instance!.Peek(s.Model)!.Find(button.Text0C));
            }
            Assert.Equal(flash[page], s.Lit());
            // What flashes is marked as the chosen one, and nothing of the page before is in the list still.
            Assert.All(w.Buttons238.Where(b => b.Gadget00 is not null), b => Assert.Equal((b.Gadget00!.Flash20.Present, b.Gadget00.Flash20.Present), ((b.Gadget00.Flags2C & 0x800) != 0, b.Chosen14)));
            Assert.Equal(w.Buttons238.Count(b => b.Gadget00 is not null) + 1 + (page is 1 or 3 ? 1 : 0) + (page == 3 ? 1 : 0), w.Gadgets64.Count);
            Assert.Equal(page is 1 or 3, w.Palette24C.Gadget00 is not null);
            Assert.Equal((page == 3, page == 2), (w.Name254 is not null, w.Black21C is not null));
            Assert.Equal(page == 1 ? 3 : 0, w.Metals220.Count(m => m is not null));
            if (page == 0)
                foreach (string text in "HULL00 HULL01 HULL02 WING00 WING01 WING02".Split(' ')) Assert.NotNull(EnbAttachedTexts.Instance!.Peek(s.Model)!.Find(Encoding.ASCII.GetBytes(text + "_fa_ship01\0")));
            if (page is 1 or 3)
            {
                Assert.Equal((0x400u, 0u), (w.Palette24C.Gadget00!.Flags2C & 0x400, ((EnbMovingButtonGadget)w.Palette24C.Gadget00).Looks60));
                Assert.True(s.Model.GetSubObjectBoneIndex(w.Palette24C.Puller04!) > 0);
                Assert.Equal(page == 1 ? "fa_ship_color.tga" : "fa_name_color.tga", w.Picture250!.Name.ToLowerInvariant());
            }
        }
        Assert.Empty(s.Told);
        // Every key and every button comes to the window.
        bool Key(int key)
        {
            var e = new EnbInputEvent { Key = (ushort)key };
            return s.View.Dispatcher04.Dispatch(in e);
        }
        Key((int)s.Button(W.ActionPaintTab).GetNumber());
        Assert.True(w.Turns213);
        s.Frame();
        Assert.Equal(1, w.Page234);
        Key((int)s.Button(W.ActionSecondary).GetNumber());
        Assert.Equal(1, w.Colour25C);
        Key((int)w.Palette24C.Gadget00!.GetNumber());
        Assert.True(Key(0x1B));
        Assert.Equal(["YES_NO|Are you sure you want to quit?"], s.Question.Asked);
        s.Question.Answer = 2;
        s.Frame();
        Assert.True(Key(0xD));
        s.Frame();
        Assert.Equal("next", s.Task.Said[0]);
        Assert.Equal((new Vector2(640f, 480f), 0x1Cu, s.Hull), (s.Pip.Size40, s.Pip.Level48, s.Pip.Object54));
        Assert.Equal(s.Button(W.ActionHullTab).Sort0C + 1, s.Pip.Sort0C); // behind the buttons
        Assert.True(w.Slot78(null));
    }, 1);

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0, 0)]
    [InlineData(0, 1)]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 0)]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    public void Each_class_has_its_ship_with_every_hull_and_wing(int race, int profession) => With(s =>
    {
        char r = "TJP"[race];
        int style = profession switch { 0 => 1, 1 => 0, _ => 2 };
        Assert.Equal((race, profession, style, style), (s.Data->Race, s.Data->Profession, s.Data->Hull, s.Data->Wing));
        int glows = 0;
        void Is(int hull, int wing)
        {
            Assert.Equal((hull, wing), (s.Data->Hull, s.Data->Wing));
            Assert.Equal([$"S{r}H{hull + 1}1", $"S{r}W{wing + 1}1", $"S{r}P{(profession switch { 0 => 2, 1 => 1, _ => 3 })}1", $"S{r}E01"],
                new[] { s.Hull, s.Ship.Wing168, s.Ship.Profession16C, s.Ship.Engine164 }.Select(m => m!.GetName()!.ToUpperInvariant()));
            Assert.Equal([$"~01 {s.Ship.Profession16C!.GetName()!.ToUpperInvariant()}"], EnbShipProbe.On(s.Hull, "~01"));
            Assert.Equal([$"~02 {s.Ship.Wing168!.GetName()!.ToUpperInvariant()}"], EnbShipProbe.On(s.Hull, "~02"));
            int engines = 0;
            foreach (var part in new[] { s.Hull, s.Ship.Wing168, s.Ship.Profession16C })
            {
                var on = EnbShipProbe.On(part, "~03_");
                int places = Enumerable.Range(0, part!.GetNumBones()).Count(b => part.GetBoneName(b)!.StartsWith("~03_"));
                Assert.Equal(places, on.Length);
                Assert.All(on, e => Assert.EndsWith($" S{r}E01", e));
                engines += places;
            }
            Assert.True(engines > 0);
            var guns = EnbShipProbe.On(s.Ship.Profession16C, "~weap_");
            Assert.Equal(race == 2 && profession == 0, guns.Length > 0 && s.Ship.Weapon170 is not null);
            Assert.All(guns, g => Assert.EndsWith(" PU43", g));
            Assert.Same(s.Hull, s.Pip.Object54);
            for (int i = 0; i < 3; i++) Assert.Equal((i != hull, i != wing), (s.Text($"HULL0{i}_fa_ship01").IsHidden(), s.Text($"WING0{i}_fa_ship01").IsHidden()));
            Assert.All(EnbShipProbe.Glows(s.Hull), g => Assert.True(g)); // no engine glows
            glows += EnbShipProbe.Glows(s.Hull).Count;
        }
        Is(style, style);
        int h = style, g = style;
        for (int i = 0; i < 4; i++)
        {
            s.Do(W.ActionHullRight);
            Is(h = (h + 1) % 3, g);
        }
        for (int i = 0; i < 4; i++)
        {
            s.Do(W.ActionWingLeft);
            Is(h, g = (g + 2) % 3);
        }
        s.Do(W.ActionHullLeft);
        Is(h = (h + 2) % 3, g);
        s.Do(W.ActionWingRight);
        Is(h, (g + 1) % 3);
        s.Frame();
        Assert.True(glows > 0);
        Assert.Empty(s.Told);
    }, race, profession);

    [InstalledRetailFact(windowsOnly: true)]
    public void The_paint_of_each_part_and_colour() => With(s =>
    {
        var w = s.Window;
        // The race's own colours, on every part that has a place for them.
        var before = EnbShipProbe.Paint(s.Hull);
        _output.WriteLine(string.Join("; ", before));
        Assert.Equal([0, 1, 2, 3], before.Select(p => p[0] - '0').Distinct());
        s.Page(W.ActionPaintTab);
        Assert.Equal((0, 0, "4,11,15,17"), (w.Part258, w.Colour25C, s.Lit()));
        Near(new Vector2(s.Paint(0, 0).U, s.Paint(0, 0).V), s.Puller());
        (int Action, int Part)[] parts = [(W.ActionPaintProfession, 1), (W.ActionPaintWing, 2), (W.ActionPaintEngine, 3), (W.ActionPaintHull, 0)];
        foreach (var (action, part) in parts)
            for (int colour = 0; colour < 2; colour++)
            {
                s.Do(action);
                s.Do(W.ActionPrimary + colour);
                Assert.Equal((part, colour), (w.Part258, w.Colour25C));
                Near(new Vector2(s.Paint(part, colour).U, s.Paint(part, colour).V), s.Puller());
                var at = new Vector2(0.15f + part * 0.2f, 0.3f + colour * 0.4f);
                s.Pull(at.X, at.Y);
                Near(at, s.Puller());
                Near(at, new Vector2(s.Paint(part, colour).U, s.Paint(part, colour).V));
                Assert.Equal(s.Picture(new Vector2(s.Paint(part, colour).U, s.Paint(part, colour).V)), Rgb(in s.Paint(part, colour)));
                Assert.Equal(-1, s.Paint(part, colour).Field1C);
            }
        // Eight colours; what is on the ship is what each part has, glossy.
        string Of(int part, int colour)
        {
            ref var p = ref s.Paint(part, colour);
            return FormattableString.Invariant($"{part}.{colour + 1} {p.Colour[0]:0.00} {p.Colour[1]:0.00} {p.Colour[2]:0.00} {(p.Field1C == -1 && p.Field18 != 0 ? "flat" : "grid")}");
        }
        void Seen()
        {
            var now = EnbShipProbe.Paint(s.Hull);
            Assert.Equal(before.Length, now.Length);
            Assert.All(now, p => Assert.Contains(p, Enumerable.Range(0, 8).Select(i => s.Paint(i / 2, i % 2).Field1C == -1 ? Of(i / 2, i % 2) : $"{i / 2}.{i % 2 + 1} 0.25 0.25 0.25 grid")));
        }
        Seen();
        // Not dragged, nothing happens; held without a press neither. At the edge it stops.
        s.Frame();
        var was = Rgb(in s.Paint(0, 1));
        s.Pull(0.9f, 0.9f, press: false);
        Assert.Equal(was, Rgb(in s.Paint(0, 1)));
        s.Pull(0.5f, 0.5f);
        s.Pull(1.4f, -0.3f, press: false);
        Near(new Vector2(1f, 0f), new Vector2(s.Paint(0, 1).U, s.Paint(0, 1).V));
        Near(new Vector2(1f, 0f), s.Puller());
        s.Pull(-1.4f, 1.3f, press: false);
        Near(new Vector2(0f, 1f), new Vector2(s.Paint(0, 1).U, s.Paint(0, 1).V));

        // Flat and glossy, one part and one colour.
        s.Do(W.ActionPaintWing);
        s.Do(W.ActionPrimary);
        s.Do(W.ActionFlat);
        Assert.Equal((1, 0, "4,10,15,18"), (s.Paint(2, 0).Field18, s.Paint(2, 1).Field18, s.Lit()));
        Assert.Contains(EnbShipProbe.Paint(s.Hull), p => p.EndsWith("flat"));
        Seen();
        s.Do(W.ActionSecondary);
        Assert.Equal("4,11,16,18", s.Lit());
        s.Do(W.ActionPrimary);
        s.Do(W.ActionGlossy);
        Assert.Equal((0, "4,11,15,18"), (s.Paint(2, 0).Field18, s.Lit()));
        Assert.DoesNotContain(EnbShipProbe.Paint(s.Hull), p => p.EndsWith("flat"));

        // A metal: neither flat nor glossy, no puller; a click on the palette takes it away.
        for (int metal = 2; metal >= 0; metal--)
        {
            s.Do(W.ActionMetal + metal);
            Assert.Equal((metal, true, false, false), (s.Paint(2, 0).Field1C, w.Palette24C.Puller04!.IsHidden(), s.Button(W.ActionFlat).IsEnabled(), s.Button(W.ActionGlossy).IsEnabled()));
            Seen();
        }
        Assert.Contains("2.1 0.25 0.25 0.25 grid", EnbShipProbe.Paint(s.Hull));
        s.Do(W.ActionSecondary); // the other colour has none
        Assert.False(w.Palette24C.Puller04!.IsHidden());
        Assert.True(s.Button(W.ActionFlat).IsEnabled() && s.Button(W.ActionGlossy).IsEnabled());
        s.Do(W.ActionPrimary);
        s.Do(W.ActionPalette, null);
        Assert.Equal((-1, false), (s.Paint(2, 0).Field1C, w.Palette24C.Puller04.IsHidden()));
        s.Pull(0.4f, 0.6f);
        Seen();
        // On the page of the name a click on the palette leaves the paint alone.
        s.Do(W.ActionMetal + 1);
        s.Page(W.ActionNameTab);
        s.Do(W.ActionPalette, null);
        Assert.Equal(1, s.Paint(2, 0).Field1C);
        s.Page(W.ActionPaintTab);
        Assert.Equal((2, 0, true), (w.Part258, w.Colour25C, w.Palette24C.Puller04!.IsHidden())); // what was chosen is still
        // A ship that is made anew has its paint and its name.
        s.Data->NameColour[1] = 0.25f;
        s.Page(W.ActionHullTab);
        s.Do(W.ActionHullRight);
        var anew = EnbShipProbe.Paint(s.Hull);
        Assert.Contains("2.1 0.25 0.25 0.25 grid", anew);
        Assert.Contains(Of(2, 1), anew);
        Assert.Contains(Of(1, 0), anew);
        Assert.All(EnbShipProbe.NameColours(s.Hull), c => Assert.Equal(new Vector3(1f, 0.25f, 1f), c));
        Assert.Empty(s.Told);
    }, 1, 1);

    [InstalledRetailFact(windowsOnly: true)]
    public void An_insignia_is_chosen_from_ten() => With(s =>
    {
        var w = s.Window;
        int count = w.Decals268!.TextureCount;
        _output.WriteLine($"{count} insignia, on the ship {string.Join("; ", EnbShipProbe.Decals(s.Hull))}");
        Assert.True(count > 20);
        Assert.Equal((0, EnbShipModel.NoDecal), (w.Insignia264, s.Data->Field44));
        var none = EnbShipProbe.Decals(s.Hull);
        Assert.NotEmpty(none);
        Assert.All(none, d => Assert.EndsWith(" none", d));
        s.Page(W.ActionInsigniaTab);
        string Shown(int i)
        {
            var part = (EnbMeshClass)s.Model.GetSubObjectByName($"D{i:00}")!;
            part.ReleaseRef();
            return part.Model!.CurrentMaterial.Textures[0]!.Name.ToLowerInvariant();
        }
        string NameOf(int number)
        {
            var texture = w.Decals268!.GetTexture(number)!;
            texture.ReleaseRef();
            return texture.Name.ToLowerInvariant();
        }
        void Is(int first, int chosen)
        {
            Assert.Equal((first, chosen), (w.First260, w.Insignia264));
            for (int i = 0; i < 10; i++) Assert.Equal(first + i == 0 ? "black.tga" : NameOf(first + i - 1), Shown(i));
            Assert.Equal(first != 0, s.Text("NONE_fa_ship03").IsHidden());
            Assert.Equal((first != 0, first < count - 9), (s.Button(W.ActionInsigniaBack).IsEnabled(), s.Button(W.ActionInsigniaOn).IsEnabled()));
            Assert.Equal(chosen > 0 && chosen >= first && chosen < first + 10 ? "2," + (W.ActionInsignia + chosen - first).ToString("X") : "2", s.Lit());
            Assert.Equal(chosen == 0 ? none : none.Select(d => d[..7] is "decal01" or "decal02" ? d[..8] + NameOf(chosen - 1) : d), EnbShipProbe.Decals(s.Hull));
        }
        Is(0, 0);
        var later = w.Decals268!.GetTexture(12)!; // not shown yet
        later.ReleaseRef();
        int refs = later.RefCount;
        s.Do(W.ActionInsignia + 3);
        Is(0, 3);
        s.Do(W.ActionInsigniaBack, null); // there is none before
        Is(0, 3);
        for (int i = 1; i <= 5; i++)
        {
            s.Do(W.ActionInsigniaOn, null);
            Is(i, 3);
        }
        s.Do(W.ActionInsignia + 9);
        Is(5, 14);
        s.Do(W.ActionInsigniaBack, null);
        Is(4, 14);
        for (int i = 0; i < count; i++) s.Do(W.ActionInsigniaOn, null);
        Is(count - 9, 14);
        s.Do(W.ActionInsignia + 9);
        Is(count - 9, count);
        // Another page and back: the chosen one is the first that is shown, or as many as there are.
        s.Page(W.ActionHullTab);
        s.Do(W.ActionHullLeft); // a ship made anew has it too
        s.Page(W.ActionInsigniaTab);
        Is(count - 9, count);
        while (w.First260 > 7) s.Do(W.ActionInsigniaBack, null);
        s.Do(W.ActionInsignia + 1);
        s.Page(W.ActionHullTab);
        s.Page(W.ActionInsigniaTab);
        Is(8, 8);
        while (w.First260 > 0) s.Do(W.ActionInsigniaBack, null);
        s.Do(W.ActionInsignia);
        Is(0, 0);
        s.Page(W.ActionHullTab); // the model of the page keeps what was on it
        Assert.Equal(refs, later.RefCount);
        s.Page(W.ActionInsigniaTab);
        Is(0, 0);
        // By chance never none.
        for (int i = 0; i < 40; i++)
        {
            s.Do(W.ActionRandom);
            Assert.InRange(w.Insignia264, 1, count);
            Is(Math.Min(w.Insignia264, count - 10), w.Insignia264);
        }
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_name_is_written_on_the_ship() => With(s =>
    {
        var w = s.Window;
        s.Page(W.ActionNameTab);
        var box = w.Name254!;
        Assert.Equal((10f, 25, false), (box.Left78, W.MostCharacters, s.Text("NAME_fa_ship04").IsHidden()));
        Assert.Equal(0x6C0u, box.Flags7C);
        Near(new Vector2(0.5f, 0.5f), s.Puller());
        s.Do(W.ActionName, ClickSound);
        Assert.True(box.Active3C && s.Text("NAME_fa_ship04").IsHidden());
        foreach (char c in "Rusty Nail")
        {
            var e = new EnbInputEvent { Key = char.ToUpperInvariant(c), Flags = (ushort)(char.IsUpper(c) ? 0x100 : 0) };
            box.OnEvent(ref e, 0f, 0f, 0x100);
        }
        var before = EnbShipProbe.NameTextures(s.Hull);
        Assert.NotEmpty(before);
        s.Frame();
        Assert.NotNull(box.Caret4C!.PeekScene());
        Assert.Equal("Rusty Nail", s.Name());
        Assert.NotSame(before[0], EnbShipProbe.NameTextures(s.Hull)[0]);
        Assert.Equal("Rusty Nail", Rig.TextOf(box.Text44!).TrimEnd());
        before = EnbShipProbe.NameTextures(s.Hull);
        s.Frame();
        Assert.Same(before[0], EnbShipProbe.NameTextures(s.Hull)[0]); // it did not change
        // Its colour.
        s.Pull(0.8f, 0.35f);
        Near(new Vector2(0.8f, 0.35f), new Vector2(s.Data->NameU, s.Data->NameV));
        var colour = new Vector3(s.Data->NameColour[0], s.Data->NameColour[1], s.Data->NameColour[2]);
        Assert.Equal(s.Picture(new Vector2(s.Data->NameU, s.Data->NameV)), colour);
        Assert.NotEqual(Vector3.One, colour);
        Assert.All(EnbShipProbe.NameColours(s.Hull), c => Assert.Equal(colour, c));
        for (int i = 0; i < 20; i++)
        {
            var e = new EnbInputEvent { Key = (ushort)('A' + i) };
            box.OnEvent(ref e, 0f, 0f, 0x100);
        }
        s.Frame();
        Assert.Equal("Rusty Nailabcdefghijklmno", s.Name()); // as long as it can be
        for (int i = 0; i < 15; i++)
        {
            var e = new EnbInputEvent { Key = 8 };
            box.OnEvent(ref e, 0f, 0f, 0x100);
        }
        s.Frame();
        Assert.Equal("Rusty Nail", s.Name());
        // Clicked again the text is chosen anew; the page left and come back to, it stands there.
        s.Do(W.ActionName, ClickSound);
        s.Page(W.ActionPaintTab);
        s.Page(W.ActionNameTab);
        Assert.NotSame(box, w.Name254);
        Assert.True(s.Text("NAME_fa_ship04").IsHidden());
        s.Frame(); // the box shows it in the next one
        Assert.Equal("Rusty Nail", Rig.TextOf(w.Name254!.Text44!).TrimEnd());
        Near(new Vector2(0.8f, 0.35f), s.Puller());
        HashSet<Vector3> seen = [];
        for (int i = 0; i < 12; i++)
        {
            s.Do(W.ActionRandom);
            seen.Add(EnbShipProbe.NameColours(s.Hull)[0]);
            Near(new Vector2(s.Data->NameU, s.Data->NameV), s.Puller());
            Assert.Equal(s.Picture(new Vector2(s.Data->NameU, s.Data->NameV)), EnbShipProbe.NameColours(s.Hull)[0]);
        }
        Assert.True(seen.Count > 5);
        // As long as it can be.
        s.Do(W.ActionName, ClickSound);
        box = w.Name254!;
        for (int i = 0; i < 30; i++)
        {
            var e = new EnbInputEvent { Key = (ushort)('A' + i % 26) };
            box.OnEvent(ref e, 0f, 0f, 0x100);
        }
        s.Frame();
        Assert.Equal("abcdefghijklmnopqrstuvwxy", s.Name());
        s.Page(W.ActionPaintTab);
        s.Page(W.ActionNameTab);
        s.Frame();
        // The box is left with the window.
        s.Do(W.ActionName, ClickSound);
        s.Do(W.ActionContinue, ClickSound);
        Assert.False(w.Name254.Active3C);
        s.Frame();
        Assert.Equal(("", 0), (s.Name(), s.View.Ship244->Name[0])); // the box begins empty when it is clicked on, so a name that is not typed again is gone
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Chance_takes_what_is_there() => With(s =>
    {
        var w = s.Window;
        HashSet<(int, int)> ships = [];
        for (int i = 0; i < 400; i++) // with 60 one of the nine is missing from one row of draws in 140, and which row it is goes by the tests before
        {
            s.Do(W.ActionRandom);
            ships.Add((s.Data->Hull, s.Data->Wing));
            Assert.Equal($"SPH{s.Data->Hull + 1}1", s.Hull.GetName()!.ToUpperInvariant());
            Assert.Same(s.Hull, s.Pip.Object54);
            Assert.False(s.Text($"HULL0{s.Data->Hull}_fa_ship01").IsHidden() || s.Text($"WING0{s.Data->Wing}_fa_ship01").IsHidden());
        }
        Assert.Equal(9, ships.Count);
        s.Page(W.ActionPaintTab);
        s.Do(W.ActionPaintEngine);
        s.Do(W.ActionSecondary);
        HashSet<string> seen = [];
        for (int i = 0; i < 200; i++)
        {
            s.Do(W.ActionRandom);
            Assert.Equal((3, 1), (w.Part258, w.Colour25C));
            for (int colour = 0; colour < 2; colour++)
            {
                ref var first = ref s.Paint(0, colour);
                for (int part = 1; part < 4; part++)
                {
                    ref var p = ref s.Paint(part, colour);
                    Assert.Equal(first.Field1C, p.Field1C);
                    if (first.Field1C == -1) Assert.Equal((Rgb(in first), first.U, first.V, first.Field18), (Rgb(in p), p.U, p.V, p.Field18));
                }
                if (first.Field1C == -1) Assert.Equal(s.Picture(new Vector2(first.U, first.V)), Rgb(in first));
                seen.Add(colour + (first.Field1C == -1 ? first.Field18 == 1 ? "flat" : "glossy" : "metal" + first.Field1C));
            }
            Near(new Vector2(s.Paint(3, 1).U, s.Paint(3, 1).V), s.Puller());
            // It is on the ship at once.
            Assert.All(EnbShipProbe.Paint(s.Hull), p => Assert.Contains(p[1..], Enumerable.Range(0, 2).Select(colour =>
            {
                ref var first = ref s.Paint(0, colour);
                return first.Field1C != -1 ? $".{colour + 1} 0.25 0.25 0.25 grid"
                    : FormattableString.Invariant($".{colour + 1} {first.Colour[0]:0.00} {first.Colour[1]:0.00} {first.Colour[2]:0.00} {(first.Field18 != 0 ? "flat" : "grid")}");
            })));
            Assert.Equal(s.Paint(3, 1).Field1C != -1, w.Palette24C.Puller04!.IsHidden());
        }
        Assert.Equal(10, seen.Count);
        Assert.Empty(s.Told);
    }, 2, 2);

    [InstalledRetailFact(windowsOnly: true)]
    public void On_back_and_the_way_from_the_name() => With(s =>
    {
        var w = s.Window;
        Assert.Equal(4, s.View.WaitingSpeeches);
        s.Do(W.ActionHullRight);
        s.Page(W.ActionPaintTab);
        s.Do(W.ActionMetal + 2);
        s.Page(W.ActionInsigniaTab);
        s.Do(W.ActionInsignia + 6);
        int hull = s.Data->Hull;
        s.Do(W.ActionContinue, ClickSound);
        Assert.Equal(0, s.View.WaitingSpeeches);
        Assert.Empty(s.Task.Said); // in the next frame
        Assert.NotEqual(hull, s.View.Ship244->Hull);
        s.Frame();
        Assert.Equal(["next"], s.Task.Said);
        Assert.Equal((hull, 2, 5), (s.View.Ship244->Hull, s.View.Ship244->Parts[0].Field1C, s.View.Ship244->Field44));

        // As the task does it: the name of the character and his galaxy, and back.
        s.View.DropScreen();
        Assert.Null(s.View.Models1B8[0]);
        s.View.SetMode(5);
        s.View.SetMode(6);
        Assert.NotSame(w, s.Window);
        Assert.Equal((hull, 2, 6, 0), (s.Data->Hull, s.Paint(0, 0).Field1C, s.Window.Insignia264, s.View.WaitingSpeeches));
        Assert.Contains("0.1 0.25 0.25 0.25 grid", EnbShipProbe.Paint(s.Hull));
        Assert.All(EnbShipProbe.Decals(s.Hull).Where(d => d[..7] is "decal01" or "decal02"), d => Assert.False(d.EndsWith("none")));
        s.Do(W.ActionHullRight);
        s.Do(W.ActionBack, ClickSound);
        s.Frame();
        Assert.Equal(["next", "back"], s.Task.Said);
        Assert.Equal(hull, s.View.Ship244->Hull); // it is not kept

        // From the looks, another person: the ship begins anew, but for its insignia and its name. The beginning is not said again.
        s.View.DropScreen();
        EnbClientAvatarData.CopyInto(EnbClientAvatarData.CreateDefault(2, 1, 0), s.View.Looks88);
        s.View.Say("a.mp3"u8);
        s.View.SetMode(4);
        s.View.SetMode(6);
        Assert.Equal((2, 1, 0, 0, -1, 6, 0), (s.Data->Race, s.Data->Profession, s.Data->Hull, s.Data->Wing, s.Paint(0, 1).Field1C == 0 ? -1 : 0, s.Window.Insignia264, s.View.WaitingSpeeches));
        Assert.Equal("SPH11", s.Hull.GetName()!.ToUpperInvariant());

        // None is told as none.
        s.Page(W.ActionInsigniaTab);
        while (s.Window.First260 > 0) s.Do(W.ActionInsigniaBack, null);
        s.Do(W.ActionInsignia);
        s.Do(W.ActionContinue, ClickSound);
        s.Frame();
        Assert.Equal(EnbShipModel.NoDecal, s.View.Ship244->Field44);
        Assert.Empty(s.Told);
    }, 1, 0);

    /// <summary>A ship whose parts are better ones (the station's): the last digit of each name.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void The_level_of_each_part_is_the_last_digit() => With(s =>
    {
        s.Ship.HullLevel174 = 1;
        s.Ship.WingLevel178 = 2;
        s.Ship.ProfessionLevel17C = 1;
        s.Ship.Build(s.View.Reflections3A4, 0, s.Window.Decals268);
        Assert.Equal(["SJH22", "SJW23", "SJP22", "SJE01"], new[] { s.Hull, s.Ship.Wing168, s.Ship.Profession16C, s.Ship.Engine164 }.Select(m => m!.GetName()!.ToUpperInvariant()));
        Assert.Equal("SPE04", EnbShipModel.NameOf(2, 3, 0, 3));
        Assert.Empty(s.Told);
    }, 1, 0);

    [InstalledRetailFact(windowsOnly: true)]
    public void The_metals_mirror_the_picture_of_this_screen() => With(s =>
    {
        s.View.DropScreen();
        s.View.Reflections3A4!.Ini = EnbNext.Assets.EnbRetailIniDocument.Parse("[BACK-DEFAULT]\nTexture=fa_ship_color.tga\n[BACK-100005]\nTexture=fa_ship_color.tga\nAxis=Y\n");
        s.View.Reflections3A4.Axis = 0;
        s.View.SetMode(6);
        Assert.Equal(1, s.View.Reflections3A4.Axis);
        Assert.Equal(["129", "129"], s.Told);      // the picture has not half the size of the grids (00B9B27C), which has no matter here
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_narrator_goes_when_the_ship_is_made() => With(s =>
    {
        s.View.DropScreen();
        s.View.StopSpeech();
        s.View.SetModel(4, "FE_NAR_AGG");
        s.View.ShowNarrator();
        for (int i = 0; i < 10 && s.View.NarratorAway19C; i++)
        {
            s.Rig.Pass(50);
            s.View.Render(true);
        }
        Assert.Equal((false, false), (s.View.NarratorAway19C, s.View.NarratorLeaves19D));
        s.View.SetMode(6);
        Assert.True(s.View.NarratorLeaves19D);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Each_page_is_said_once() => With(s =>
    {
        int Said(int tab)
        {
            s.Do(tab);
            Assert.Equal(0, s.View.WaitingSpeeches);
            s.View.Say("a.mp3"u8); // whoever speaks when the page comes is silent, but for that of the hull
            s.Rig.Pass(50);
            s.View.UpdateView();
            return s.View.WaitingSpeeches;
        }
        Assert.Equal((3, 1, 1, 0, 0, 0, 1), (Said(W.ActionPaintTab), Said(W.ActionInsigniaTab), Said(W.ActionNameTab), Said(W.ActionPaintTab), Said(W.ActionInsigniaTab), Said(W.ActionNameTab), Said(W.ActionHullTab)));
        // Whoever speaks is silent when the player goes, or asks to.
        foreach (int action in (int[])[W.ActionQuit, W.ActionContinue, W.ActionBack])
        {
            s.View.Say("a.mp3"u8);
            Assert.True(s.View.WaitingSpeeches > 0);
            s.Window.OnAction(action);
            Assert.Equal(0, s.View.WaitingSpeeches);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Whether_to_leave_is_asked_first() => With(s =>
    {
        var w = s.Window;
        s.Page(W.ActionPaintTab);
        s.Do(W.ActionMetal);
        s.Do(W.ActionQuit, ClickSound);
        Assert.Equal(["YES_NO|Are you sure you want to quit?"], s.Question.Asked);
        s.Text("hull_tab_fa_ship").Byte4C5 = 1; // it was drawn
        w.Step();
        Assert.Equal(0, s.Text("hull_tab_fa_ship").Byte4C5);
        s.Frame();
        bool Any() => w.Buttons238.Any(b => b.Gadget00?.IsEnabled() ?? false) || w.Palette24C.Gadget00!.IsEnabled() || s.Pip.IsEnabled();
        float[] Bright() => [.. w.Buttons238.Where(b => b.Text0C is not null).Select(b => EnbAttachedTexts.Instance!.Get(b.Text0C, s.Model).Field2FC).Distinct()];
        Assert.False(Any() || w.OnAction(W.ActionHullTab) || w.OnAction(W.ActionQuit));
        Assert.Equal([0.33f], Bright());
        s.Question.Answer = 2;
        s.Frame();
        Assert.False(w.Asked211);
        Assert.True(s.Button(W.ActionHullTab).IsEnabled() && s.Pip.IsEnabled() && w.Palette24C.Gadget00!.IsEnabled());
        Assert.Equal((false, false), (s.Button(W.ActionFlat).IsEnabled(), s.Button(W.ActionGlossy).IsEnabled())); // it is a metal
        Assert.Equal([1f], Bright());
        // A question of somebody else does the same.
        s.Question.Open7C = true;
        s.Frame();
        Assert.False(Any());
        s.Question.Open7C = false;
        s.Frame();
        Assert.True(s.Button(W.ActionHullTab).IsEnabled() && !s.Button(W.ActionFlat).IsEnabled());
        s.Do(W.ActionQuit, ClickSound);
        s.Question.Answer = 1;
        s.Frame();
        Assert.Equal(["quit"], s.Task.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_buttons_turn_the_eye_and_the_metals_turn_themselves() => With(s =>
    {
        var w = s.Window;
        Vector3 Eye() => new(s.Pip.Camera38!.Transform.M14, s.Pip.Camera38.Transform.M24, s.Pip.Camera38.Transform.M34);
        (int Button, Func<EnbShipPip, float> Of, float Value)[] all =
        [
            (W.ActionTurnRight, p => p.TurnB8.X, 1f), (W.ActionTurnLeft, p => p.TurnB8.X, -1f), (W.ActionTurnUp, p => p.TurnB8.Y, 1f), (W.ActionTurnDown, p => p.TurnB8.Y, -1f),
            (W.ActionPanRight, p => p.MoveC0.X, -1f), (W.ActionPanLeft, p => p.MoveC0.X, 1f), (W.ActionPanUp, p => p.MoveC0.Y, -1f), (W.ActionPanDown, p => p.MoveC0.Y, 1f),
            (W.ActionZoomIn, p => p.ZoomC8, -1f), (W.ActionZoomOut, p => p.ZoomC8, 1f),
        ];
        foreach (var (button, of, value) in all)
        {
            s.Do(W.ActionTurn);
            s.Do(W.ActionPan);
            if (button == W.ActionZoomOut) {
                s.Pip.Zoom(-3f); // it was at the farthest
                s.Pip.Update();
            }
            if (button % 2 == 0) EnbGadget.StickyRight = s.Button(button);
            else EnbGadget.StickyLeft = s.Button(button);
            var eye = Eye();
            s.Frame();
            Assert.Equal(value, of(s.Pip));
            Assert.NotEqual(eye, Eye());
            EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
            s.Frame();
            Assert.Equal((Vector2.Zero, Vector2.Zero, 0f), (s.Pip.TurnB8, s.Pip.MoveC0, s.Pip.ZoomC8));
        }
        s.Pip.OffsetCC = new Vector2(9f, 9f);
        s.Pip.Zoom(-3f);
        s.Do(W.ActionPan);
        Assert.Equal(new Vector2(0f, -3f), s.Pip.OffsetCC);
        s.Do(W.ActionTurn);
        Assert.Equal(s.Pip.FarthestAC, s.Pip.DistanceB4);

        s.Page(W.ActionPaintTab);
        (Vector3 X, Vector3 Z) Sides(int i)
        {
            var m = w.Metals220[i]!;
            m.ValidateTransform();
            return (new Vector3(m.Transform.M11, m.Transform.M21, m.Transform.M31), new Vector3(m.Transform.M13, m.Transform.M23, m.Transform.M33));
        }
        float Turned(int i, (Vector3 X, Vector3 Z) from) => MathF.Atan2(-Vector3.Dot(Sides(i).X, from.Z), Vector3.Dot(Sides(i).X, from.X));
        for (int chosen = -1; chosen < 3; chosen++)
        {
            if (chosen >= 0) s.Do(W.ActionMetal + chosen);
            s.Frame(); // the first one after a puller was moved puts every part back where the model has it
            (Vector3, Vector3)[] from = [Sides(0), Sides(1), Sides(2)];
            s.Frame(100);
            for (int i = 0; i < 3; i++) Assert.Equal(i == chosen ? 0.2f : 0.03f, Turned(i, from[i]), 4);
        }
        // One that flashes takes its light along.
        var lit = s.Button(W.ActionMetal + 1);
        lit.StartFlash(false, null);
        s.Frame(100);
        lit.Object30!.ValidateTransform();
        var (light, metal) = (lit.Flash20.Object4!.Transform, lit.Object30.Transform);
        Assert.Equal((metal.M11, metal.M13, metal.M31), (light.M11, light.M13, light.M31));
        lit.StopFlash();
    }, 1);

    [InstalledRetailFact(windowsOnly: true)]
    public void A_sound_when_the_mouse_comes_onto_a_button() => With(s =>
    {
        var w = s.Window;
        for (int page = 0; page < 4; page++)
        {
            if (page != 0) s.Page(TabOf[page]);
            for (int i = 0; i < w.Buttons238.Length; i++)
            {
                if (w.Buttons238[i].Gadget00 is not { } gadget) continue;
                s.Sounds.Clear();
                gadget.StopFlash();
                gadget.StartFlash(false, null);
                Assert.Empty(s.Sounds); // the mouse is not on it
                gadget.StopFlash();
                gadget.Flags2C |= 4;
                gadget.StartFlash(false, null);
                Assert.Equal(i is 5 or 6 or 0xB or 0x1B or 0x29 or 0x2A ? ["Login_Mouse_Over_Buttons 2"] : [], s.Sounds);
                gadget.StopFlash();
                gadget.Flags2C &= ~4u;
            }
        }
        var e = new EnbFlashingGadgetEvent();
        EnbSignalMap.Interface.Emit(0, null, ref e);
        Assert.Equal([$"{0x9E6}"], s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_makes_nothing_and_what_a_change_makes() => With(s =>
    {
        static long Of(Action a)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            a();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        for (int page = 0; page < 4; page++)
        {
            if (page != 0) s.Page(TabOf[page]);
            for (int i = 0; i < 60; i++)
            {
                s.Frame();
                EnbTextureLoader.FlushPendingLoadTasks(); // what is still being read comes now, not in a frame that is counted
            }
            for (int i = 0; i < 300; i++)
            {
                long blocks = EnbNativeBlock.MadeByThread;
                long made = Of(() => s.Frame());
                Assert.True(made <= 600 * (EnbNativeBlock.MadeByThread - blocks), $"page {page}: {made} bytes in a frame"); // a texture may come late
            }
        }
        long Again(int action)
        {
            s.Window.OnAction(action);
            s.Window.OnAction(action);
            return Of(() => s.Window.OnAction(action));
        }
        long PageOf(int tab)
        {
            s.Window.OnAction(tab);
            return Of(() => s.Frame());
        }
        string text = "";
        text += $"hull {(s.Window.Page234, PageOf(W.ActionHullTab)).Item2}, a hull {Again(W.ActionHullLeft)}, ";
        text += $"paint {PageOf(W.ActionPaintTab)}, a metal {Again(W.ActionMetal)}, chance {Again(W.ActionRandom)}, a drag ";
        s.Pull(0.2f, 0.2f);
        s.Pull(0.3f, 0.2f, false);
        text += Of(() => s.Pull(0.4f, 0.3f, false)) + ", ";
        text += $"insignia {PageOf(W.ActionInsigniaTab)}, one {Again(W.ActionInsignia + 2)}, name {PageOf(W.ActionNameTab)}, its colour ";
        s.Pull(0.2f, 0.2f);
        s.Pull(0.3f, 0.2f, false);
        text += Of(() => s.Pull(0.4f, 0.3f, false));
        s.Window.OnAction(W.ActionContinue);
        for (int i = 0; i < 3; i++)
        {
            s.View.DropScreen();
            text += $", opened {Of(() => s.View.SetMode(6))}";
        }
        _output.WriteLine(text);
    }, 2, 0);

    [InstalledRetailFact(windowsOnly: true)]
    public void Opened_and_closed_a_hundred_times_it_leaves_nothing_behind() => With(s =>
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        void Round(int i)
        {
            s.View.DropScreen();
            s.View.SetMode(6);
            Assert.True(s.Pip.Object54 == s.Hull && s.Hull.GetName() is not null);
            if (i % 10 != 0) return;
            foreach (int page in (int[])[1, 2, 3, 0])
            {
                s.Page(TabOf[page]);
                Assert.Equal(page, s.Window.Page234);
                foreach (int action in (int[])[W.ActionRandom, W.ActionHullLeft, W.ActionInsignia + 4, W.ActionMetal, W.ActionFlat, W.ActionName])
                    if (s.Window.Buttons238[action].Gadget00 is not null || action == W.ActionHullLeft) s.Window.OnAction(action);
                s.Frame();
            }
            s.Window.OnAction(W.ActionQuit);
            s.Frame();
            s.Question.Answer = 2;
            s.Frame();
        }
        // What is loaded once stays: every hull and wing, every insignia.
        for (int i = 0; i < 9; i++)
        {
            s.Window.OnAction(W.ActionHullRight);
            if (i % 3 == 2) s.Window.OnAction(W.ActionWingRight);
            s.Frame();
        }
        for (int i = 0; i < 30; i++) Round(i);
        for (int n = 0; n < s.Window.Decals268!.TextureCount; n++) s.Ship.SetDecal(n + 1, s.Window.Decals268);
        Round(0);
        // Chance leaves another ship each time, and each is of other parts: counted is with the same one.
        var one = *s.Data;
        void Count()
        {
            *s.Data = one;
            Round(1);
            s.View.StopSpeech();
            Settle();
        }
        // What chance shows for the first time stays too. What a round leaves behind it leaves in every hundred: one of them has to leave nothing.
        // What the loader's thread is still at is let through first.
        void Settle()
        {
            var (last, same) = ((heap->GetUsedBlocks(), EnbManagedHandles.Live), 0);
            for (int i = 0; i < 400 && same < 12; i++)
            {
                Thread.Sleep(5);
                s.Frame();
                var now = (heap->GetUsedBlocks(), EnbManagedHandles.Live);
                same = now == last ? same + 1 : 0;
                last = now;
            }
        }
        List<(long Blocks, int Handles)> left = [];
        for (int hundred = 0; hundred < 6 && !left.Contains((0, 0)); hundred++)
        {
            Count();
            uint blocks = heap->GetUsedBlocks();
            int handles = EnbManagedHandles.Live;
            for (int i = 1; i <= 100; i++) Round(i);
            Count();
            left.Add(((long)heap->GetUsedBlocks() - blocks, EnbManagedHandles.Live - handles));
        }
        _output.WriteLine("a hundred left " + string.Join(", ", left));
        Assert.Contains((0L, 0), left);
        Assert.Empty(s.Told);
    }, 2, 0);

    /// <summary>What a screen that is closed must let go of: a render object that nobody releases is never freed.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Closed_it_lets_everything_go(int page) => With(s =>
    {
        if (page != 0) s.Page(TabOf[page]);
        var w = s.Window;
        var (model, pip, hull) = (s.Model, s.Pip, s.Hull);
        EnbRenderObjClass[] ship = [s.Hull, s.Ship.Wing168!, s.Ship.Profession16C!, s.Ship.Engine164!, s.Ship.Weapon170!];
        List<EnbRenderObjClass> parts = [.. w.Buttons238.Where(b => b.Gadget00 is not null).Select(b => b.Gadget00!.Object30!)];
        if (page is 1 or 3) parts.Add(w.Palette24C.Puller04!);
        foreach (var part in parts.Concat(ship)) part.AddRef();
        model.AddRef();
        var (picture, black) = (w.Picture250, w.Black21C);
        picture?.AddRef();
        black?.AddRef();
        int pictures = picture?.RefCount ?? 0, blacks = black?.RefCount ?? 0;
        int texts = EnbAttachedTexts.Instance!.Count;
        string file = $"fa_ship0{page + 1}.ini";
        int Uses() => EnbInterfaceLayoutMap.Instance!.Files.Find(file) is { } entry ? entry.UseCount : 0;
        int uses = Uses();
        Assert.True(uses > 0);
        int slots = EnbSignalMap.Interface.SlotCount(0);
        s.View.DropScreen();
        Assert.Equal(slots - 1, EnbSignalMap.Interface.SlotCount(0));
        Assert.Equal((texts - 1, uses - 1), (EnbAttachedTexts.Instance.Count, Uses()));
        Assert.Equal(1, model.RefCount);
        model.ReleaseRef();
        Assert.All(parts, part => Assert.Equal(1, part.RefCount));
        foreach (var part in parts) part.ReleaseRef();
        Assert.Equal(1, hull.RefCount);
        foreach (var part in ship.Reverse()) part.ReleaseRef();
        if (picture is not null) Assert.True(picture.RefCount < pictures);
        if (black is not null) Assert.True(black.RefCount < blacks);
        picture?.ReleaseRef();
        black?.ReleaseRef();
        Assert.True(pip.Object54 is null && pip.Scene3C is null && pip.Camera38 is null && pip.ParentD4 is null);
        Assert.True(w.Picture250 is null && w.Black21C is null);
        Assert.True(w.Pip22C is null && w.Palette24C.Puller04 is null && w.Name254 is null && w.Decals268 is null && w.Ship84.Data == null);
    }, 2, 0);
}
