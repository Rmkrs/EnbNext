using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using W = EnbNext.Engine.EnbAvatarCustomiseInterface;

namespace EnbNext.Net7.Tests;

/// <summary>The looks of a new character (ui_avatr.cpp 00553AF0) on the character view, with the installed model, texts, people and palettes.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAvatarCustomiseInterfaceTests(ITestOutputHelper output) : IDisposable
{
    private readonly EnbCharacterViewTests _globals = new(); // puts back the people, the tutorial and the sound

    public void Dispose()
    {
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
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
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore) => Window = mode == 4 ? new W(view, scene, this) : null;
        public int ModeBefore28 { get; set; } = 3;
        public void GoNext() => Said.Add("next");
        public void GoBack() => Said.Add("back");
    }

    /// <summary>A part of the person, empty, that counts who asks what it is: the colours do (0080FCE0).</summary>
    private sealed class Part : EnbRenderObjClass
    {
        public int Asked;
        public override int GetClassId()
        {
            Asked++;
            return 1;
        }
        public override EnbRenderObjClass Clone() => new Part();
        public override string? GetName() => "part";
    }

    private sealed class Stage : IDisposable
    {
        public readonly Rig Rig;
        public readonly Login Task = new();
        public readonly Question Question = new();
        public readonly List<string> Sounds = [];
        public readonly EnbCharacterView View;
        public W Window => Task.Window!;
        public EnbRenderObjClass Model => View.Models1B8[0]!;
        public EnbClientAvatarObject Person => View.Person194!;
        public byte[] Data => Person.AvatarData.Bytes;
        public EnbShipPip Pip => Window.Pip94!;

        public Stage(Rig rig, int race, int profession, int gender)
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
            View = new EnbCharacterView(Task, 3) { Object34 = Question };
            EnbClientAvatarData.CopyInto(EnbClientAvatarData.CreateDefault(race, profession, gender), View.Looks88);
            View.SetMode(4);
        }

        public void Dispose() => EnbCharacterViewTests.Drop(View);

        public void Frame(uint time = 50)
        {
            Rig.Pass(time);
            View.UpdateView();
            View.StopSpeech(); // there is no sound here to say it with
            View.Render(true);
        }

        public void Do(int action, string sound = "ButtonClick02.wav 2")
        {
            Sounds.Clear();
            Assert.True(Window.OnAction(action));
            Assert.Equal([sound], Sounds);
        }

        /// <summary>The player takes the puller of a field and holds it over a part of it, from the left and from below; it is shown in the next frame.</summary>
        public void Pull(in EnbLooksField field, float x, float y, bool press = true)
        {
            var gadget = (EnbMovingButtonGadget)field.Gadget00!;
            gadget.GetBox(out var box);
            float sx = box.Center.X + (x * 2 - 1) * box.Extent.X, sy = box.Center.Y + (y * 2 - 1) * box.Extent.Y;
            EnbInputHandlers.Mouse!.SetPosition((sx + 320f) / 640f, (240f - sy) / 480f);
            if (press) gadget.Pressed64 = true;
            else gadget.Held65 = true;
            Frame();
            Assert.False(gadget.Pressed64 || gadget.Held65);
        }

        /// <summary>Where a puller stands on its field, as parts of it.</summary>
        public Vector2 Of(in EnbLooksField field)
        {
            field.Gadget00!.GetBox(out var box);
            Model.ValidateTransform();
            Model.UpdateSubObjectTransforms();
            field.Puller04!.ValidateTransform();
            var at = field.Puller04.Transform;
            return new Vector2((at.M14 - box.Center.X + box.Extent.X) / (box.Extent.X * 2), (at.M24 - box.Center.Y + box.Extent.Y) / (box.Extent.Y * 2));
        }

        public string Words(string name) => Rig.TextOf(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), Model)).TrimEnd();
        public bool Hidden(string text) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(text + "\0"), Model).IsHidden();
        public Vector3 Colour(int at) => new(BitConverter.ToSingle(Data, at - 0xF8), BitConverter.ToSingle(Data, at - 0xF4), BitConverter.ToSingle(Data, at - 0xF0));
        public int Int(int at) => BitConverter.ToInt32(Data, at - 0xF8);
        public float[] Weights(int at) => [.. Enumerable.Range(0, 5).Select(i => BitConverter.ToSingle(Data, at - 0xF8 + i * 4))];
        /// <summary>What was reported, but for the line 0x87A: a movement picked at random that the installed files do not have.</summary>
        public IEnumerable<string> Told => Rig.Said.Where(x => x != "2170");
    }

    private static void With(Action<Stage> body, int race = 0, int profession = 0, int gender = 0) => EnbCharacterViewTests.With(rig =>
    {
        using var stage = new Stage(rig, race, profession, gender);
        body(stage);
    });

    private static void Near(Vector2 expected, Vector2 actual, float within = 2e-3f) => Assert.True((expected - actual).Length() <= within, $"{expected} expected, {actual}");

    // As client.exe has them (00B7AF84, 00B7B004, 00B7B09C).
    private static readonly string[] Parts = ("gender_tab head_tab body_tab random turn turn_left turn_right zoom_in zoom_out pan pan_up pan_down pan_left pan_right confirm exit "
        + "hair_left hair_right beard_left beard_right head_type_left head_type_right face_left face_right tattoo_left tattoo_right eye_left eye_right ear_left ear_right hair_color eye_color skin_color scale_in scale_out "
        + "shirt_style_lef shirt_style_rig pant_style_left pant_style_righ p_shirt_color s_shirt_color p_pant_color s_pant_color move_up move_down move_left move_right metal00 metal01 metal02").Split(' ');
    private static readonly string[] HeadTexts = "style hair_title beard face_title head_type acc_title face_type details glasses ear hair_color eye_color skin_color head_text".Split(' ');
    private static readonly string[] BodyTexts = "shirt_style body_title pant_style cloth_title p_shirt_color s_shirt_color p_pant_color s_pant_color height_text height_var weight_text weight_var metals body_text".Split(' ');

    private static EnbUiButtonGadget[] All(W w) => [.. w.Buttons98!, .. w.HeadD8!, .. w.Body124!];

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_part_and_every_text_is_in_the_installed_model() => With(s =>
    {
        var w = s.Window;
        Assert.Equal(["FE_AVATAR00", "FE01C"], s.View.Models1B8.Take(2).Select(m => m!.GetName()!.ToUpperInvariant()));
        var all = All(w);
        Assert.Equal(50, all.Length);
        for (int i = 0; i < 50; i++)
        {
            var part = s.Model.GetSubObjectByName(Parts[i])!;
            Assert.Same(part, all[i].Object30);
            part.ReleaseRef();
            Assert.Equal((0x55u, 3u), (all[i].EventMask10, all[i].Looks60));
        }
        foreach (string text in HeadTexts.Concat(BodyTexts).Append("male").Append("head").Append("physique").Append("random").Append("confirm").Append("exit"))
            Assert.NotNull(EnbAttachedTexts.Instance!.Peek(s.Model)!.Find(Encoding.ASCII.GetBytes(text + "_fe_avatar00\0")));
        foreach (string name in (string[])["turn_up", "turn_down"])
        {
            var part = s.Model.GetSubObjectByName(name)!;
            Assert.True(part.IsHidden());
            part.ReleaseRef();
        }
        foreach (var (field, area, puller) in new[] { (w.BodyField160, "BODY_AREA", "BODY_PULL"), (w.HeadField16C, "HEAD_AREA", "HEAD_PULL"), (w.ColourField180, "COLOR_PALETTE", "PULL_COLOR") })
        {
            var (a, p) = (s.Model.GetSubObjectByName(area)!, s.Model.GetSubObjectByName(puller)!);
            Assert.Same(a, ((EnbMovingButtonGadget)field.Gadget00!).Object30);
            Assert.Same(p, field.Puller04);
            Assert.Equal((0x400u, 0u), (field.Gadget00.Flags2C & 0x400, ((EnbMovingButtonGadget)field.Gadget00).Looks60));
            Assert.True(s.Model.GetSubObjectBoneIndex(p) > 0);
            a.ReleaseRef();
            p.ReleaseRef();
        }
        // The room seen from its marker, and the person whole.
        Assert.Equal((new Vector3(0f, -90f, -90f), Vector3.Zero, 60f), (s.View.CameraAngles58, s.View.CameraOffset4C, s.View.FieldOfView64));
        Assert.Equal((1f, 500f), (s.View.Camera68!.ZNear, s.View.Camera68.ZFar));
        Assert.Same(s.Person, s.Pip.Object54);
        Assert.Equal((new Vector2(640f, 480f), 0x1Cu, false, s.Window.Buttons98[0]!.Sort0C), (s.Pip.Size40, s.Pip.Level48, s.Pip.NearDC, s.Pip.Sort0C - 1));
        Assert.Equal((1, 0, 1, 1), (s.Person.F204, s.Person.F231, s.Person.F214, s.Person.F232));
        Assert.Equal(7, new[] { w.Heads2DC.Count20, w.Hair2E0.Count20, w.Beards2E4.Count20, w.Faces2E8.Count20, w.Tattoos2EC.Count20, w.Goggles2F0.Count20, w.Ears2F4.Count20 }.Count(c => c > 1));
        output.WriteLine($"heads {w.Heads2DC.Count20}, hair {w.Hair2E0.Count20}, beards {w.Beards2E4.Count20}, faces {w.Faces2E8.Count20}, tattoos {w.Tattoos2EC.Count20}, goggles {w.Goggles2F0.Count20}, ears {w.Ears2F4.Count20}");
        Assert.Empty(s.Told);
        // Every key and every button comes to the window.
        bool Key(int key)
        {
            var e = new EnbInputEvent { Key = (ushort)key };
            return s.View.Dispatcher04.Dispatch(in e);
        }
        Assert.True(Key((int)w.Buttons98[1]!.GetNumber()));
        Assert.Equal(W.PageHead, w.Page88);
        Assert.True(Key((int)w.HeadD8[15]!.GetNumber()));
        Assert.Equal(1, w.Colour1BC);
        Assert.True(Key((int)w.Body124[5]!.GetNumber()));
        Assert.Equal(4, w.Colour1BC);
        Assert.True(Key(0x1B));
        Assert.Equal(["YES_NO|Are you sure you want to quit?"], s.Question.Asked);
        s.Question.Answer = 2;
        s.Frame();
        Assert.True(Key(0xD));
        Assert.Equal(["next"], s.Task.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Each_page_shows_what_belongs_to_it() => With(s =>
    {
        var w = s.Window;
        static string Seen(EnbUiButtonGadget?[] all) => string.Concat(all.Select(g => g!.IsEnabled() != g.Object30!.IsHidden() ? g.IsEnabled() ? '1' : '0' : '?'));
        static bool Up(in EnbLooksField f) => f.Gadget00!.IsEnabled() && !f.Puller04!.IsHidden() && !((EnbMovingButtonGadget)f.Gadget00).Object30!.IsHidden() ? true
            : !f.Gadget00.IsEnabled() && f.Puller04!.IsHidden() && ((EnbMovingButtonGadget)f.Gadget00).Object30!.IsHidden() ? false : throw new InvalidOperationException("half");
        bool Frame()
        {
            var frame = s.Model.GetSubObjectByName("FRAME_COLOR")!;
            frame.ReleaseRef();
            return !frame.IsHidden();
        }
        string Lit()
        {
            Assert.All(All(w), g => Assert.Equal((g.Flags2C & 0x800) != 0, g.Flash20.Present));
            return string.Join(",", All(w).Select((g, i) => (g, i)).Where(x => x.g.Flash20.Present).Select(x => Parts[x.i]));
        }
        void Is(int page, string head, string body, bool colour, bool bodyField, bool headField, string lit)
        {
            Assert.Equal((page, head, body), (w.Page88, Seen(w.HeadD8), Seen(w.Body124)));
            Assert.Equal((colour, bodyField, headField, page != 0), (Up(w.ColourField180), Up(w.BodyField160), Up(w.HeadField16C), Frame()));
            Assert.Equal(lit, Lit());
            for (int i = 0; i < 14; i++)
            {
                Assert.Equal(page != 1 || i == 2 && head[2] == '0', s.Hidden(HeadTexts[i] + "_fe_avatar00"));
                Assert.Equal(page != 2, s.Hidden(BodyTexts[i] + "_fe_avatar00"));
            }
            Assert.Equal((page == 1, page == 1 ? s.Pip.NearestB0 : s.Pip.FarthestAC, page == 1 ? 1 : 0), (s.Pip.NearDC, s.Pip.DistanceB4, s.Person.F231));
        }
        string none19 = new('0', 19), none15 = new('0', 15), all15 = new('1', 15);
        Assert.All(w.Buttons98, b => Assert.True(b!.IsEnabled()));
        Is(0, none19, none15, false, false, false, "gender_tab,hair_color");
        Assert.Equal("Gender: Male", s.Words("male_fe_avatar00"));
        Assert.Equal(1, s.View.WaitingSpeeches);

        // A tattoo that can be moved but does not grow, one that does, and none.
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        Assert.Equal(3, s.View.WaitingSpeeches); // the one before is gone
        var (movable, scale) = s.Person.AvatarData.GetFacialFeature();
        Is(1, "11111111111111111" + (scale > 1 ? "11" : "00"), none15, true, false, movable, "head_tab,hair_color");
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        Is(2, none19, all15, true, true, false, "body_tab,p_shirt_color");
        Assert.Equal(3, s.View.WaitingSpeeches);
        // Once more: they are not said twice.
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        Assert.Equal((0, "head_tab,hair_color"), (w.Colour1BC, Lit()));
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        Assert.Equal(0, s.View.WaitingSpeeches);
        // Picked again, the first colour of the clothes begins its flash anew; another one goes on.
        s.Do(W.ActionBodyColour);
        var flash = w.Body124[4]!.Flash20.Object4;
        s.Do(W.ActionBodyColour);
        Assert.NotSame(flash, w.Body124[4]!.Flash20.Object4);
        s.Do(W.ActionBodyColour + 3);
        flash = w.Body124[7]!.Flash20.Object4;
        s.Do(W.ActionBodyColour + 3);
        Assert.Same(flash, w.Body124[7]!.Flash20.Object4);
        s.Do(W.ActionBody, "Login_Mouse_Click 2"); // the same page: the colour stays
        Assert.Equal((6, "body_tab,s_pant_color"), (w.Colour1BC, Lit()));

        s.Do(W.ActionGender, "Login_Mouse_Click 2");
        Is(0, none19, none15, false, false, false, "gender_tab,hair_color");
        Assert.Equal("Gender: Female", s.Words("male_fe_avatar00"));
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        Assert.Equal("1100111", Seen(w.HeadD8)[..7]);
        Assert.True(s.Hidden("beard_fe_avatar00"));
        Assert.Empty(s.Told);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    public void The_arrows_change_the_parts(int gender) => With(s =>
    {
        var w = s.Window;
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        void Round(int action, int at, int count, bool noNone = false, string? model = null)
        {
            sbyte Now() => (sbyte)s.Data[at - 0xF8];
            int first = Now();
            HashSet<int> seen = [];
            for (int i = 0; i <= count + 1; i++)
            {
                int before = Now();
                s.Do(action + 1);
                int expected = before == count ? noNone ? 1 : 0 : before + 1;
                Assert.Equal(expected, Now());
                Assert.Same(s.Person, s.Pip.Object54);
                seen.Add(Now());
            }
            Assert.Equal(count + (noNone ? 0 : 1), seen.Count);
            while (Now() != first) s.Do(action + 1);
            s.Do(action);
            Assert.Equal(first == (noNone ? 1 : 0) ? count : first - 1, Now());
        }
        Round(W.ActionHair, 0x11D, w.Hair2E0.Count20, gender == 1);
        if (gender == 0) Round(W.ActionBeard, 0x120, w.Beards2E4.Count20);
        Round(W.ActionHeadShape, 0x11C, w.Heads2DC.Count20);
        Round(W.ActionTattoo, 0x125, w.Tattoos2EC.Count20);
        Round(W.ActionGoggles, 0x11F, w.Goggles2F0.Count20);
        Round(W.ActionEars, 0x11E, w.Ears2F4.Count20);
        Round(W.ActionFace, 0x124, w.Faces2E8.Count20);
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        foreach (var (action, at) in ((int, int)[])[(W.ActionShirt, 0x11A), (W.ActionTrousers, 0x11B)])
        {
            int other = s.Data[(at ^ 1) - 0xF8];
            var body = s.Person.F2BC;
            Assert.Equal(0, s.Data[at - 0xF8]);
            List<int> seen = [];
            for (int i = 0; i < 3; i++)
            {
                s.Do(action + 1);
                seen.Add(s.Data[at - 0xF8]);
            }
            for (int i = 0; i < 3; i++)
            {
                s.Do(action);
                seen.Add(s.Data[at - 0xF8]);
            }
            Assert.Equal([1, 2, 0, 2, 1, 0], seen);
            Assert.Equal(other, s.Data[(at ^ 1) - 0xF8]);
            Assert.NotSame(body, s.Person.F2BC);
        }
        s.Frame();
        Assert.False(w.OnAction(0) || w.OnAction(6) || w.OnAction(0x11) || w.OnAction(0x23) || w.OnAction(0x25) || w.OnAction(0x35) || w.OnAction(0x36) || w.OnAction(0x39) || w.OnAction(0x3B));
        Assert.Empty(s.Told);
    }, 1, 1, gender);

    private static Vector3 ColourAt(string palette, float x, float y)
    {
        var texture = EnbW3DAssetManager.Instance!.GetTexture(palette, 0, 0, true)!;
        if (!texture.Loaded) texture.LoadForeground();
        var surface = texture.GetSurfaceLevel(0);
        var (_, width, height) = surface.GetDescription();
        var colour = surface.GetPixel((int)(width * x), (int)(height * y));
        surface.ReleaseRef();
        texture.ReleaseRef();
        return colour;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_colour_is_picked_on_its_palette() => With(s =>
    {
        var w = s.Window;
        int[] at = [0x134, 0x14C, 0x158, 0x164, 0x170, 0x17C, 0x188];
        EnbPaletteColour[] keys = [EnbPaletteColour.Hair, EnbPaletteColour.Eye, EnbPaletteColour.Skin, EnbPaletteColour.ShirtPrimary, EnbPaletteColour.ShirtSecondary, EnbPaletteColour.PantsPrimary, EnbPaletteColour.PantsSecondary];
        static string Palette(int i) => i == 2 ? "fa_skin_color.tga" : "fa_avatar_color.tga";
        string Shown() => ((EnbMovingButtonGadget)w.ColourField180.Gadget00!).GetTexture()!.Name.ToUpperInvariant();
        for (int i = 0; i < 7; i++)
        {
            var first = s.Person.AvatarData.GetPaletteOffset(keys[i]);
            Assert.NotEqual(new Vector2(0.5f), first);
            Assert.Equal(new Vector2(first.X, 1f - first.Y), w.Places184[i]);
            Assert.Equal(ColourAt(Palette(i), first.X, first.Y), s.Colour(at[i]));
        }
        Assert.Equal(7, w.Places184.Distinct().Count());
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        for (int i = 0; i < 7; i++)
        {
            if (i == 3) s.Do(W.ActionBody, "Login_Mouse_Click 2");
            int metal = i < 3 ? 0 : i - 2;
            if (metal > 0) s.Person.SetMetal(metal, i % 3);
            s.Do(i < 3 ? W.ActionHairColour + i : W.ActionBodyColour + i - 3);
            Assert.Equal(i, w.Colour1BC);
            if (metal > 0) Assert.Equal(i % 3, w.Metal1C0);
            Assert.Contains(Palette(i)[..^4].ToUpperInvariant(), Shown());
            Near(w.Places184[i], s.Of(in w.ColourField180));
            var before = Enumerable.Range(0, 7).Select(k => s.Colour(at[k])).ToArray();
            s.Pull(in w.ColourField180, 0.3f + i * 0.05f, 0.7f - i * 0.03f);
            var place = w.Places184[i];
            Near(new Vector2(0.3f + i * 0.05f, 0.7f - i * 0.03f), place);
            Near(place, s.Of(in w.ColourField180));
            Assert.Equal(ColourAt(Palette(i), place.X, 1f - place.Y), s.Colour(at[i]));
            for (int k = 0; k < 7; k++) if (k != i) Assert.Equal(before[k], s.Colour(at[k]));
            Assert.NotEqual(before[i], s.Colour(at[i]));
            if (metal > 0) Assert.Equal((-1, -1), (w.Metal1C0, s.Int(0x194 + (metal - 1) * 4)));
        }
        // Beside the palette: its edge, less a hundredth. Held on, and then not begun on it.
        s.Pull(in w.ColourField180, -3f, 9f, press: false);
        Assert.Equal(new Vector2(0.01f, 0.99f), w.Places184[6]);
        s.Pull(in w.ColourField180, 1.5f, -0.5f, press: false);
        Assert.Equal(new Vector2(0.99f, 0.01f), w.Places184[6]);
        s.Frame();
        Assert.False(w.ColourField180.Drags08);
        s.Pull(in w.ColourField180, 0.5f, 0.5f, press: false);
        Assert.Equal(new Vector2(0.99f, 0.01f), w.Places184[6]);
        // A metal is kept with the colour that is picked.
        s.Do(W.ActionBodyColour + 1);
        for (int m = 0; m < 3; m++)
        {
            s.Do(W.ActionMetal + m);
            Assert.Equal((m, m), (w.Metal1C0, s.Int(0x198)));
        }
        Assert.Equal((-1, -1, -1), (s.Int(0x194), s.Int(0x19C), s.Int(0x1A0)));
        Assert.Empty(s.Told);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0, 0, "150 lbs 5 ft, 4 inch", "250 lbs 6 ft, 10 inch", "200 lbs 6 ft, 1 inch")]
    [InlineData(0, 1, "110 lbs 5 ft, 0 inch", "180 lbs 6 ft, 4 inch", "145 lbs 5 ft, 8 inch")]
    [InlineData(1, 0, "150 lbs 5 ft, 8 inch", "250 lbs 7 ft, 0 inch", "200 lbs 6 ft, 4 inch")]
    [InlineData(1, 1, "110 lbs 5 ft, 4 inch", "160 lbs 6 ft, 6 inch", "135 lbs 5 ft, 11 inch")]
    [InlineData(2, 0, "200 lbs 6 ft, 0 inch", "320 lbs 7 ft, 6 inch", "260 lbs 6 ft, 9 inch")]
    [InlineData(2, 1, "160 lbs 5 ft, 8 inch", "220 lbs 7 ft, 0 inch", "190 lbs 6 ft, 4 inch")]
    public void The_body_is_as_heavy_and_tall_as_its_place(int race, int gender, string least, string most, string middle) => With(s =>
    {
        var w = s.Window;
        string Size() => s.Words("weight_var_fe_avatar00") + " " + s.Words("height_var_fe_avatar00");
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        s.Frame();
        Assert.Equal(middle, Size());
        var rest = s.Of(in w.BodyField160); // the puller of the model lies a hundredth beside the middle
        Near(new Vector2(0.5f), rest, 0.012f);
        rest -= new Vector2(0.5f);
        s.Pull(in w.BodyField160, -1f, -1f);
        Assert.Equal((Vector2.Zero, least), (w.Body164, Size()));
        Near(rest, s.Of(in w.BodyField160));
        Assert.Equal([0f, 0f, 0f, 0f, 1f], s.Weights(0x1A4).Order());
        var low = s.Weights(0x1A4);
        Assert.Equal(low, s.Weights(0x1B8));
        s.Pull(in w.BodyField160, 2f, 2f, press: false);
        Near(Vector2.One, w.Body164, 1e-6f);
        Assert.Equal(most, Size());
        Assert.NotEqual(low, s.Weights(0x1A4));
        Near(Vector2.One + rest, s.Of(in w.BodyField160));
        s.Pull(in w.BodyField160, 0.25f, 0.6f, press: false);
        Near(new Vector2(0.25f, 0.6f), w.Body164);
        Span<float> expected = stackalloc float[5];
        EnbClientAvatarObject.WeightsOf(expected, w.Body164.X, w.Body164.Y);
        float sum = expected[0] + expected[1] + expected[2] + expected[3] + expected[4];
        for (int i = 0; i < 5; i++) Assert.Equal(expected[i] / sum, s.Weights(0x1A4)[i], 5);
        // Both ways of the field add to the weight.
        s.Pull(in w.BodyField160, 0.25f, 0.62f, press: false);
        int Pounds(string text) => int.Parse(text.Split(' ')[0]);
        Assert.Equal((int)(Pounds(least) + (Pounds(most) - Pounds(least)) * 0.5f * (0.25f + 0.62f)), Pounds(Size()));
        // The four buttons go a twentieth, up to the edge.
        s.Frame();
        var at = w.Body164;
        s.Do(W.ActionTaller);
        Assert.Equal(new Vector2(at.X, at.Y + 0.05f), w.Body164);
        s.Do(W.ActionSmaller);
        s.Do(W.ActionSmaller);
        Near(new Vector2(at.X, at.Y - 0.05f), w.Body164, 1e-6f);
        s.Do(W.ActionHeavier);
        Assert.Equal(at.X + 0.05f, w.Body164.X);
        for (int i = 0; i < 9; i++) s.Do(W.ActionThinner);
        Assert.Equal(0f, w.Body164.X);
        Near(w.Body164 + rest, s.Of(in w.BodyField160));
        for (int i = 0; i < 21; i++) s.Do(W.ActionHeavier);
        for (int i = 0; i < 21; i++) s.Do(W.ActionTaller);
        Assert.Equal(Vector2.One, w.Body164);
        Assert.Empty(s.Told);
    }, race, 1, gender);

    [InstalledRetailFact(windowsOnly: true)]
    public void A_tattoo_is_moved_and_sized() => With(s =>
    {
        var w = s.Window;
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        Vector3 Place() => s.Colour(0x128);
        bool Up(int i) => w.HeadD8[i]!.IsEnabled() && !w.HeadD8[i]!.Object30!.IsHidden();
        int fixedOne = -1, grown = -1;
        for (int i = 0; i <= w.Tattoos2EC.Count20; i++)
        {
            s.Do(W.ActionTattoo + 1);
            var (movable, scale) = s.Person.AvatarData.GetFacialFeature();
            Assert.Equal(((float)scale, movable, scale > 1, scale > 1), (w.MostSize17C, w.HeadField16C.Gadget00!.IsEnabled(), Up(17), Up(18)));
            Assert.Equal(!movable, w.HeadField16C.Puller04!.IsHidden());
            if (!movable) fixedOne = s.Data[0x2D];
            else if (scale > 1) grown = s.Data[0x2D];
        }
        Assert.True(fixedOne >= 0 && grown >= 0);
        void To(int tattoo)
        {
            while (s.Data[0x2D] != tattoo) s.Do(W.ActionTattoo + 1);
        }
        To(grown);
        s.Pull(in w.HeadField16C, 0.8f, 0.3f);
        Near(new Vector2(0.8f, 0.3f), new Vector2(w.Tattoo170.X, w.Tattoo170.Y));
        Near(new Vector2(0.8f, 0.3f), s.Of(in w.HeadField16C), 0.012f);
        Assert.Equal(new Vector3(w.Tattoo170.X, 1f - w.Tattoo170.Y, w.Tattoo170.Z), Place());

        // The two buttons, held: a thirtieth in each frame, down to a half and up to the most.
        float size = w.Tattoo170.Z;
        EnbGadget.StickyLeft = w.HeadD8[18];
        s.Frame();
        Assert.Equal(size + size / 30f, w.Tattoo170.Z, 5);
        Assert.Equal(w.Tattoo170.Z, Place().Z);
        for (int i = 0; i < 200 && w.HeadD8[18]!.IsEnabled(); i++) s.Frame();
        Assert.Equal((w.MostSize17C, false, true, (EnbGadget?)null), (w.Tattoo170.Z, w.HeadD8[18]!.IsEnabled(), w.HeadD8[17]!.IsEnabled(), EnbGadget.StickyLeft));
        EnbGadget.StickyRight = w.HeadD8[17];
        s.Frame();
        Assert.Equal(w.MostSize17C - w.MostSize17C / 30f, w.Tattoo170.Z, 5);
        Assert.True(w.HeadD8[18]!.IsEnabled());
        for (int i = 0; i < 200 && w.HeadD8[17]!.IsEnabled(); i++) s.Frame();
        Assert.Equal((0.5f, true), (w.Tattoo170.Z, w.HeadD8[18]!.IsEnabled()));
        EnbGadget.StickyRight = null;

        // Another one that cannot be moved goes to the middle; a size that is too much is cut.
        To(fixedOne);
        Assert.Equal(new Vector2(0.5f), new Vector2(w.Tattoo170.X, w.Tattoo170.Y));
        w.Tattoo170.Z = 99f;
        s.Do(W.ActionTattoo + 1);
        Assert.Equal(w.MostSize17C > 1f ? w.MostSize17C : 1f, w.Tattoo170.Z);
        // On the page of the body its buttons do nothing.
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        size = w.Tattoo170.Z;
        EnbGadget.StickyLeft = w.HeadD8[17];
        s.Frame();
        Assert.Equal(size, w.Tattoo170.Z);
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_man_and_the_woman_each_keep_their_looks() => With(s =>
    {
        var w = s.Window;
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        s.Do(W.ActionShirt + 1);
        s.Pull(in w.BodyField160, 0.2f, 0.9f);
        s.Pull(in w.ColourField180, 0.4f, 0.4f);
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        s.Do(W.ActionHair + 1);
        w.Tattoo170 = new Vector3(0.3f, 0.6f, 0.75f);
        var (man, places, body, tattoo) = ((byte[])s.Data.Clone(), (Vector2[])w.Places184.Clone(), w.Body164, w.Tattoo170);
        var before = s.Person;

        s.Do(W.ActionGender, "Login_Mouse_Click 2");
        Assert.NotSame(before, s.Person);
        Assert.Same(s.Person, s.Pip.Object54);
        Assert.Equal((1, "Gender: Female", 1), (s.Int(0x110), s.Words("male_fe_avatar00"), s.View.WaitingSpeeches));
        // One of the same class, as it begins.
        var fresh = EnbClientAvatarData.CreateDefault(2, 0, 1).Bytes;
        Assert.Equal(fresh[0x20..0x2E], s.Data[0x20..0x2E]);
        Assert.Equal((2, 0), (s.Int(0x108), s.Int(0x10C)));
        Assert.Equal((new Vector2(0.5f), new Vector3(0.5f, 0.5f, 1f)), (w.Body164, w.Tattoo170));
        var offset = s.Person.AvatarData.GetPaletteOffset(EnbPaletteColour.ShirtPrimary);
        Assert.Equal(new Vector2(offset.X, 1f - offset.Y), w.Places184[3]);
        Assert.Equal(man[0x20..0x2E], w.Other1CC!.Bytes[0x20..0x2E]);
        Assert.Equal(1, s.View.Looks88.ReadInt32(0x18));
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        s.Do(W.ActionEars + 1);
        var woman = (byte[])s.Data.Clone();

        s.Do(W.ActionGender, "Login_Mouse_Click 2");
        Assert.Equal("Gender: Male", s.Words("male_fe_avatar00"));
        Assert.Equal(man[0x20..0x2E], s.Data[0x20..0x2E]);
        Assert.Equal(man[0x3C..0xAC], s.Data[0x3C..0xAC]); // the colours and the metals
        Assert.Equal((body, tattoo), (w.Body164, w.Tattoo170));
        Assert.Equal(places, w.Places184);
        Assert.Equal((sbyte)man[0x25], w.Hair2E0.Chosen18);
        s.Do(W.ActionGender, "Login_Mouse_Click 2");
        Assert.Equal(woman[0x20..0x2E], s.Data[0x20..0x2E]);
        Assert.Equal((sbyte)woman[0x26], w.Ears2F4.Chosen18);
        // In the room behind both nothing is left of the first.
        Assert.Equal(1, before.RefCount == 0 ? 1 : before.RefCount);
        Assert.Empty(s.Told);
    }, 2);

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    public void Chance_takes_what_is_there(int gender) => With(s =>
    {
        var w = s.Window;
        EnbGameRandom.Bdbb84 = new EnbRandomClass(275);
        int[] parts = [0x11C, 0x11D, 0x11E, 0x11F, 0x120, 0x124, 0x125], clothes = [0x11A, 0x11B];
        int[] most = [w.Heads2DC.Count20, w.Hair2E0.Count20, w.Ears2F4.Count20, w.Goggles2F0.Count20, w.Beards2E4.Count20, w.Faces2E8.Count20, w.Tattoos2EC.Count20];
        var seen = parts.Select(_ => new HashSet<int>()).ToArray();
        HashSet<int> metals = [], shirts = [], trousers = [];
        HashSet<Vector2> bodies = [];
        for (int i = 0; i < 60; i++)
        {
            var before = w.Places184.ToArray();
            s.Do(W.ActionRandom, "Login_Mouse_Click 2");
            for (int k = 0; k < parts.Length; k++) seen[k].Add((sbyte)s.Data[parts[k] - 0xF8]);
            for (int k = 0; k < 4; k++) metals.Add(s.Int(0x194 + k * 4));
            shirts.Add(s.Data[0x11A - 0xF8]);
            trousers.Add(s.Data[0x11B - 0xF8]);
            bodies.Add(w.Body164);
            Assert.True(w.Places184.Zip(before).Count(p => p.First == p.Second) < 3);
            Assert.InRange(w.Tattoo170.Z, 0.5f, w.MostSize17C);
            Assert.Equal(s.Data[0x20..0x2E], s.View.Looks88.Bytes[0x20..0x2E]);
            Assert.Equal(w.Places184[4], s.View.Palettes400[4 * 2 + gender]);
            Assert.Equal((w.Body164, w.Tattoo170), (s.View.BodyPlaces4A0[gender], s.View.TattooPlaces4B0[gender]));
            if (s.Data[0x125 - 0xF8] == 3) Assert.Equal(new Vector2(0.5f), new Vector2(w.Tattoo170.X, w.Tattoo170.Y));
            Assert.Equal(ColourAt("fa_skin_color.tga", w.Places184[2].X, 1f - w.Places184[2].Y), s.Colour(0x158));
        }
        for (int k = 0; k < parts.Length; k++)
        {
            int least = gender == 1 && k == 1 ? 1 : 0;
            if (gender == 1 && k == 4) Assert.Equal([0], seen[k]);
            else Assert.Equal((least, most[k] > 20 ? seen[k].Max() : most[k]), (seen[k].Min() is var m && most[k] > 20 ? 0 : m, seen[k].Max()));
            Assert.InRange(seen[k].Max(), 0, most[k]);
        }
        Assert.Equal([-1, 0, 1, 2], metals.Order());
        Assert.Equal([0, 1, 2], shirts.Order());
        Assert.Equal([0, 1, 2], trousers.Order());
        Assert.True(bodies.Count > 50 && bodies.All(b => b.X is >= 0f and <= 1f && b.Y is >= 0f and <= 1f && MathF.Abs(b.X * 100 - MathF.Round(b.X * 100)) < 1e-3f));

        // Only what the page is about.
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        var (clothesNow, bodyNow, shirtColour) = (s.Data[0x22..0x24], w.Body164, s.Colour(0x164));
        int kept = w.Hair2E0.Chosen18;
        s.Do(W.ActionRandom, "Login_Mouse_Click 2");
        Assert.Equal(clothesNow, s.Data[0x22..0x24]);
        Assert.Equal((bodyNow, shirtColour), (w.Body164, s.Colour(0x164)));
        Assert.Equal(kept, w.Hair2E0.Chosen18); // the arrows go on from there, as in retail
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        var (head, hair) = (s.Data[0x24..0x2E], s.Colour(0x134));
        s.Do(W.ActionRandom, "Login_Mouse_Click 2");
        Assert.Equal(head, s.Data[0x24..0x2E]);
        Assert.Equal(hair, s.Colour(0x134));
        Near(w.Body164, s.Of(in w.BodyField160), 0.012f);
        Assert.Contains("FA_AVATAR_COLOR", ((EnbMovingButtonGadget)w.ColourField180.Gadget00!).GetTexture()!.Name.ToUpperInvariant());
        s.Do(W.ActionSkinColour);
        s.Do(W.ActionRandom, "Login_Mouse_Click 2");
        Assert.Contains("FA_SKIN_COLOR", ((EnbMovingButtonGadget)w.ColourField180.Gadget00!).GetTexture()!.Name.ToUpperInvariant());
        Assert.Empty(s.Told);
    }, 0, 2, gender);

    [InstalledRetailFact(windowsOnly: true)]
    public void On_back_and_the_way_from_the_ship()
    {
        With(s =>
        {
            var w = s.Window;
            s.Do(W.ActionBody, "Login_Mouse_Click 2");
            s.Do(W.ActionTrousers + 1);
            s.Pull(in w.BodyField160, 0.7f, 0.2f);
            s.Pull(in w.ColourField180, 0.6f, 0.3f);
            w.Tattoo170 = new Vector3(0.3f, 0.6f, 0.75f);
            var (data, places, body, tattoo) = ((byte[])s.Data.Clone(), (Vector2[])w.Places184.Clone(), w.Body164, w.Tattoo170);
            Assert.True(s.View.SetPlay(1, "FE12A.FE12A-1"));
            s.Do(W.ActionContinue, "Login_Mouse_Click 2");
            Assert.Null(s.View.Plays1D4[1].Animation);
            Assert.Equal(["next"], s.Task.Said);
            Assert.Equal((null, 0, true), (s.View.Person194, s.View.WaitingSpeeches, s.View.Marked1CC[1]));
            Assert.Equal(data[0x20..0xAC], s.View.Looks88.Bytes[0x20..0xAC]);
            s.Frame(); // until the task drops it, it stands
            Assert.False(w.OnAction(W.ActionContinue));

            // As the task does it; the ship's screen before this one.
            s.View.DropScreen();
            Assert.Null(s.View.Models1B8[0]);
            s.Task.ModeBefore28 = 6;
            s.View.SetMode(4);
            Assert.NotSame(w, s.Window);
            Assert.Equal(data[0x20..0xAC], s.Data[0x20..0xAC]);
            Assert.Equal((body, tattoo), (s.Window.Body164, s.Window.Tattoo170));
            Assert.Equal(places, s.Window.Places184);
            Assert.Equal(0, s.View.WaitingSpeeches); // the beginning was said

            s.View.SetModel(4, "FE_NAR_AGG");
            s.View.ShowNarrator();
            Assert.True(s.View.SetPlay(1, "FE12A.FE12A-1") && s.View.SetPlay(4, "FE12A.FE12A-1"));
            s.Do(W.ActionBack, "Login_Mouse_Click 2");
            Assert.True(s.View.Plays1D4[1].Animation is null && s.View.Plays1D4[4].Animation is null);
            Assert.Equal(["next", "back"], s.Task.Said);
            Assert.Equal((null, null, true), (s.View.Person194, s.View.Narrator198, s.View.Marked1CC[1]));
            Assert.Empty(s.Told);
        }, 1, 2, 1);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Whether_to_leave_is_asked_first() => With(s =>
    {
        var w = s.Window;
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        s.Do(W.ActionQuit, "Login_Mouse_Click 2");
        Assert.Equal(["YES_NO|Are you sure you want to quit?"], s.Question.Asked);
        Assert.Equal(0, s.View.WaitingSpeeches);
        s.Frame();
        Assert.False(w.OnAction(W.ActionHead) || w.OnAction(W.ActionQuit));
        Assert.True(w.BodyField160.Gadget00!.IsEnabled() && s.Pip.IsEnabled());
        s.Question.Answer = 2;
        s.Frame();
        Assert.False(w.Asks1C5);
        Assert.True(w.BodyField160.Gadget00.IsEnabled());
        // A question of somebody else takes the fields and the person's gadget away; they do not come back by themselves, as in retail.
        s.Question.Open7C = true;
        s.Frame();
        Assert.True(w.Asks1C5);
        Assert.False(w.BodyField160.Gadget00.IsEnabled() || s.Pip.IsEnabled() || w.OnAction(W.ActionHead));
        s.Question.Open7C = false;
        s.Frame();
        Assert.False(w.Asks1C5 || w.BodyField160.Gadget00.IsEnabled());
        Assert.True(s.Pip.IsEnabled());
        s.Do(W.ActionQuit, "Login_Mouse_Click 2");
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
            (5, p => p.TurnB8.X, -2f), (6, p => p.TurnB8.X, 2f), (7, p => p.ZoomC8, -1f), (8, p => p.ZoomC8, 1f), (10, p => p.MoveC0.Y, -0.75f), (11, p => p.MoveC0.Y, 0.75f), (12, p => p.MoveC0.X, 0.75f),
            (13, p => p.MoveC0.X, -0.75f),
        ];
        foreach (var (button, of, value) in all)
        {
            bool right = button % 2 == 0;
            s.Do(W.ActionTurn);
            s.Do(W.ActionPan);
            if (button == 8) s.Pip.Zoom(-3f); // it was at the farthest
            if (right) EnbGadget.StickyRight = w.Buttons98[button];
            else EnbGadget.StickyLeft = w.Buttons98[button];
            var eye = Eye();
            s.Frame();
            Assert.Equal(value, of(s.Pip));
            Assert.NotEqual(eye, Eye());
            EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
            s.Frame();
            Assert.Equal((Vector2.Zero, Vector2.Zero, 0f), (s.Pip.TurnB8, s.Pip.MoveC0, s.Pip.ZoomC8));
        }
        s.Do(W.ActionTurn);
        s.Do(W.ActionPan);
        Assert.Equal((s.Pip.FarthestAC, new Vector2(0f, 2.5f)), (s.Pip.DistanceB4, s.Pip.OffsetCC));

        (Vector3 X, Vector3 Z) Sides(int i)
        {
            var m = w.Body124[12 + i]!.Object30!;
            m.ValidateTransform();
            return (new Vector3(m.Transform.M11, m.Transform.M21, m.Transform.M31), new Vector3(m.Transform.M13, m.Transform.M23, m.Transform.M33));
        }
        float Turned(int i, (Vector3 X, Vector3 Z) from) => MathF.Atan2(-Vector3.Dot(Sides(i).X, from.Z), Vector3.Dot(Sides(i).X, from.X));
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        s.Do(W.ActionMetal + 1);
        s.Frame(); // the first one after a puller was moved puts every part back where the model has it
        (Vector3, Vector3)[] from = [Sides(0), Sides(1), Sides(2)];
        s.Frame(100);
        for (int i = 0; i < 3; i++) Assert.Equal(i == 1 ? 0.2f : 0.03f, Turned(i, from[i]), 4);
        // One that flashes takes its light along.
        var lit = w.Body124[13]!;
        lit.StopFlash();
        lit.StartFlash(false, null);
        s.Frame(100);
        lit.Object30!.ValidateTransform();
        var (light, metal) = (lit.Flash20.Object4!.Transform, lit.Object30.Transform);
        Assert.Equal((metal.M11, metal.M13, metal.M31), (light.M11, light.M13, light.M31));
        lit.StopFlash();
        // A metal is given on the page of the body only, and is seen at once: the colours are given to both parts of the person (the second one here counts how often it is asked).
        var second = s.Person.F2B8;
        var asked = new Part();
        s.Person.F2B8 = asked;
        s.Do(W.ActionMetal + 2);
        Assert.Equal(1, asked.Asked);
        s.Person.F2B8 = second;
        Assert.Equal(2, w.Metal1C0);
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        w.OnAction(W.ActionMetal);
        Assert.Equal(2, w.Metal1C0);
        s.Frame();
        from = [Sides(0), Sides(1), Sides(2)];
        s.Frame(100);
        for (int i = 0; i < 3; i++) Assert.Equal(from[i], Sides(i));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_sound_when_the_mouse_comes_onto_a_button() => With(s =>
    {
        var w = s.Window;
        var all = All(w);
        for (int i = 0; i < 50; i++)
        {
            s.Sounds.Clear();
            all[i].StopFlash();
            all[i].Flags2C |= 4;
            all[i].StartFlash(false, null);
            Assert.True(all[i].Flash20.Present);
            Assert.Equal(i is <= 3 or 14 or 15 ? ["Login_Mouse_Over_Buttons 2"] : [], s.Sounds);
            all[i].StopFlash();
            all[i].Flags2C &= ~4u;
        }
        s.Sounds.Clear();
        w.Buttons98[0]!.StartFlash(false, null);
        Assert.Empty(s.Sounds); // the mouse is not on it
        var e = new EnbFlashingGadgetEvent();
        EnbSignalMap.Interface.Emit(0, null, ref e);
        Assert.Equal([$"{0x8A3}"], s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_person_moves_and_nothing_is_made_for_it() => With(s =>
    {
        var w = s.Window;
        for (int page = 1; page <= 2; page++)
        {
            s.Do(page + 1, "Login_Mouse_Click 2");
            for (int i = 0; i < 40; i++) s.Frame();
            HashSet<Vector3> head = [];
            long most = 0, quiet = 0;
            int zero = 0;
            for (int i = 0; i < 300; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                s.Frame();
                long made = GC.GetAllocatedBytesForCurrentThread() - before;
                most = Math.Max(most, made);
                if (made == 0) zero++;
                else quiet += made;
                var at = s.Person.F2BC!.GetBoneTransform("K_HEAD");
                head.Add(new Vector3(at.M14, at.M24, at.M34));
            }
            output.WriteLine($"page {page}: {zero} of 300 frames make nothing, the others {quiet} bytes, the most {most}; the head was at {head.Count} places");
            Assert.True(head.Count > 30, head.Count + " places");
            Assert.True(zero >= 270, zero + " frames without a byte"); // the others begin a movement of the person's own
        }
        // A puller that is dragged, and one change.
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        for (int i = 0; i < 5; i++) s.Pull(in w.BodyField160, 0.1f * i, 0.5f, i == 0);
        static long Of(Action a)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            a();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        output.WriteLine($"a drag of the body {Of(() => s.Pull(in s.Window.BodyField160, 0.3f, 0.4f, false))}, of a colour {Of(() => s.Pull(in s.Window.ColourField180, 0.3f, 0.4f))}, a metal {Of(() => s.Window.OnAction(W.ActionMetal))}, "
            + $"a shirt {Of(() => s.Window.OnAction(W.ActionShirt))}, hair {Of(() => s.Window.OnAction(W.ActionHair))}, a page {Of(() => s.Window.OnAction(W.ActionHead))}, chance {Of(() => s.Window.OnAction(W.ActionRandom))}, "
            + $"the other gender {Of(() => s.Window.OnAction(W.ActionGender))}");
        s.Window.OnAction(W.ActionContinue);
        s.View.DropScreen();
        output.WriteLine($"opened {Of(() => s.View.SetMode(4))}");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Opened_and_closed_a_hundred_times_it_leaves_nothing_behind() => With(s =>
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        void Round(int i)
        {
            // The way on, as the task goes it: the room is marked and goes with the next screen, which makes the person again.
            Assert.True(s.Window.OnAction(W.ActionContinue));
            s.View.DropScreen();
            s.View.SetMode(4);
            Assert.NotNull(s.Window.Pip94);
            if (i % 10 != 0) return;
            foreach (int action in (int[])[W.ActionHead, W.ActionHair, W.ActionTattoo, W.ActionGender, W.ActionRandom, W.ActionBody, W.ActionShirt, W.ActionGender, W.ActionQuit]) s.Window.OnAction(action);
            s.Frame();
            s.Question.Answer = 2;
            s.Frame();
        }
        // A movement or a texture that is met for the first time stays (a movement: 47 blocks), and what the two do is chance. What a round leaves behind it leaves in every hundred: one of them has to leave nothing.
        List<(long Blocks, int Handles)> left = [];
        for (int hundred = 0; hundred < 6 && !left.Contains((0, 0)); hundred++)
        {
            uint blocks = heap->GetUsedBlocks();
            int handles = EnbManagedHandles.Live;
            for (int i = 0; i < 100; i++) Round(i);
            s.View.StopSpeech();
            left.Add(((long)heap->GetUsedBlocks() - blocks, EnbManagedHandles.Live - handles));
        }
        output.WriteLine("a hundred left " + string.Join(", ", left));
        Assert.Contains((0L, 0), left);
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_a_drag_and_a_tattoo_leave() => With(s =>
    {
        var w = s.Window;
        float Depth(in EnbLooksField field)
        {
            s.Model.ValidateTransform();
            s.Model.UpdateSubObjectTransforms();
            field.Puller04!.ValidateTransform();
            return field.Puller04.Transform.M34;
        }
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        s.Pull(in w.BodyField160, 0.2f, 0.3f);
        float depth = Depth(in w.BodyField160), far = s.Pip.FarthestAC;
        for (int i = 0; i < 5; i++) s.Pull(in w.BodyField160, 0.9f, 0.9f, press: false);
        Assert.Equal(depth, Depth(in w.BodyField160));
        output.WriteLine($"the farthest place of the eye {far}, of a heavy and tall one {s.Pip.FarthestAC}");
        // A colour that is dragged is seen at once: it is given to every part of the person (one more part here counts how often it is asked).
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        s.Do(W.ActionEyeColour);
        var asked = new Part();
        s.Person.F2BC!.AddSubObjectToBone(asked, 0);
        s.Frame();
        asked.Asked = 0;
        s.Frame();
        int quiet = asked.Asked; // what a frame asks by itself
        asked.Asked = 0;
        s.Pull(in w.ColourField180, 0.4f, 0.4f);
        Assert.True(asked.Asked > quiet, $"{asked.Asked} times, {quiet} without a drag");
        s.Person.F2BC!.RemoveSubObject(asked);
        asked.ReleaseRef();

        // A tattoo that grows, and one that does not.
        int Find(bool grows)
        {
            for (int i = 1; i <= w.Tattoos2EC.Count20; i++)
            {
                s.Data[0x2D] = (byte)i;
                if (s.Person.AvatarData.GetFacialFeature().Item2 > 1 == grows) return i;
            }
            return -1;
        }
        void Open()
        {
            s.Do(W.ActionBody, "Login_Mouse_Click 2");
            w.Tattoo170.Z = 0.51f;
            s.Do(W.ActionHead, "Login_Mouse_Click 2");
        }
        Assert.True(Find(true) > 0);
        s.Pip.MoveOffset(1f, 1f);
        Assert.Equal(1f, s.Pip.OffsetCC.X);
        Open();
        Assert.Equal(new Vector2(0f, 4f + (float)(s.Person.F234 - 7.3f)), s.Pip.OffsetCC); // each page is seen from its first place, the head from its height
        Assert.Equal(0.51f, w.Tattoo170.Z);
        var (smaller, larger) = (w.HeadD8[17]!, w.HeadD8[18]!);
        Assert.True(smaller.IsEnabled() && larger.IsEnabled());
        EnbGadget.StickyLeft = smaller;
        s.Frame();
        Assert.Equal((0.5f, false, true), (w.Tattoo170.Z, smaller.IsEnabled(), larger.IsEnabled()));
        EnbGadget.StickyLeft = larger;
        s.Frame();
        Assert.True(smaller.IsEnabled() && w.Tattoo170.Z > 0.5f);
        EnbGadget.StickyLeft = null;
        Assert.True(Find(false) > 0);
        Open();
        Assert.Equal(1f, w.Tattoo170.Z);
        Assert.False(smaller.IsEnabled() || larger.IsEnabled());
    });

    /// <summary>The hair is made anew in the colour of the hair, and the beard in that of the beard (0077FC50, 0077FD30); a new colour of the hair is the beard's too.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void Hair_and_beard_each_have_their_colour() => With(s =>
    {
        void Give(int at, Vector3 colour)
        {
            for (int i = 0; i < 3; i++) BitConverter.TryWriteBytes(s.Data.AsSpan(at - 0xF8 + i * 4), colour[i]);
        }
        Vector3 red = new(1f, 0f, 0f), blue = new(0f, 0f, 1f);
        Give(0x134, red);
        Give(0x140, blue);
        s.Person.SetBeard(2, true);
        Assert.Equal((red, blue), (s.Colour(0x134), s.Colour(0x140)));
        s.Person.SetHair(3, true);
        Assert.Equal((red, red), (s.Colour(0x134), s.Colour(0x140)));
    });

    /// <summary>What a screen that is closed must let go of: a render object that nobody releases is never freed.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void Closed_it_lets_everything_go() => With(s =>
    {
        s.Do(W.ActionHead, "Login_Mouse_Click 2");
        s.Do(W.ActionHair);
        s.Do(W.ActionBody, "Login_Mouse_Click 2");
        s.Do(W.ActionMetal);
        s.Frame();
        var w = s.Window;
        var (model, person, pip) = (s.Model, s.Person, s.Pip);
        EnbRenderObjClass[] parts = [.. All(w).Select(g => g.Object30!), .. new[] { w.BodyField160, w.HeadField16C, w.ColourField180 }.SelectMany(f => new[] { ((EnbMovingButtonGadget)f.Gadget00!).Object30!, f.Puller04! })];
        foreach (var part in parts) part.AddRef();
        model.AddRef();
        person.AddRef();
        int texts = EnbAttachedTexts.Instance!.Count;
        int Uses() => EnbInterfaceLayoutMap.Instance!.Files.Find("fa_fe_avatar00.ini") is { } entry ? entry.UseCount : 0;
        int uses = Uses();
        Assert.True(uses > 0);
        s.View.DropScreen();
        Assert.Equal((texts - 1, uses - 1), (EnbAttachedTexts.Instance.Count, Uses()));
        Assert.Equal(1, model.RefCount);
        model.ReleaseRef();
        Assert.All(parts, part => Assert.Equal(1, part.RefCount));
        foreach (var part in parts) part.ReleaseRef();
        Assert.Equal((2, null), (person.RefCount, person.GetContainer())); // the view's and this test's
        Assert.True(pip.Object54 is null && pip.Scene3C is null && pip.Camera38 is null && pip.ParentD4 is null);
        Assert.True(w.Pip94 is null && w.BodyField160.Gadget00 is null && w.HeadField16C.Puller04 is null && w.ColourField180.Puller04 is null);
        foreach (var c in new[] { w.Heads2DC, w.Hair2E0, w.Beards2E4, w.Faces2E8, w.Tattoos2EC, w.Goggles2F0, w.Ears2F4 }) Assert.True(c.Picture08 is null && c.Model0C == null && c.Texture10 == null && c.Text14 == null);
        person.ReleaseRef();
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 0)]
    public void It_opens_for_each_race(int race, int axis) => With(s =>
    {
        // Each of the three pictures that the metals mirror lies on another axis here.
        s.View.Reflections3A4!.Ini = EnbNext.Assets.EnbRetailIniDocument.Parse("[BACK-100002]\nTexture=fa_avatar_color.tga\nAxis=X\n[BACK-100003]\nTexture=fa_avatar_color.tga\nAxis=Y\n[BACK-100004]\nTexture=fa_avatar_color.tga\nAxis=Z\n");
        // From another screen, with the platform and somebody who still speaks.
        s.Window.OnAction(W.ActionContinue);
        s.View.DropScreen();
        s.View.SetModel(4, "FE_NAR_AGG");
        s.View.ShowPlatform(true);
        s.View.Say("a.mp3"u8);
        s.View.Looks88.Bytes[0x11C - 0xF8] = 2;
        s.View.SetMode(4);
        // The faces are those of the head it opens with.
        Assert.Equal("AM" + "TJP"[race] + "head02", Encoding.Latin1.GetString(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(s.Window.Faces2E8.Model0C)));
        Assert.Equal(axis, s.View.Reflections3A4.Axis);
        Assert.Equal(0, s.View.WaitingSpeeches);
        var platform = s.View.Models1B8[4]!.GetSubObjectByName("platform")!;
        Assert.True(platform.IsHidden());
        platform.ReleaseRef();
        var expected = new EnbShipPip(EnbShipPip.Person);
        expected.SetLights(race);
        Assert.Equal((expected.Light4C!.Ambient, expected.Light4C.Diffuse, expected.Light50!.Diffuse), (s.Pip.Light4C!.Ambient, s.Pip.Light4C.Diffuse, s.Pip.Light50!.Diffuse));
        EnbGadget.Destroy(expected);
        Assert.True(s.Pip.IsEnabled());
        // The clothes have the metals of the class.
        var first = EnbClientAvatarData.CreateDefault(race, 1, 0);
        for (int i = 0; i < 4; i++) Assert.Equal(first.ReadInt32(0x194 - 0xF8 + i * 4), s.Int(0x194 + i * 4));
        // By chance they have any of the three, or none.
        HashSet<int> metals = [];
        for (int i = 0; i < 40; i++)
        {
            Assert.True(s.Window.OnAction(W.ActionRandom));
            Assert.False(s.Window.HeadField16C.Gadget00!.IsEnabled() || s.Window.HeadD8[17]!.IsEnabled()); // they belong to the page of the head
            Near(s.Window.Places184[s.Window.Colour1BC], s.Of(in s.Window.ColourField180), 0.03f);
            for (int k = 0; k < 4; k++) metals.Add(s.Int(0x194 + k * 4));
        }
        Assert.Equal([-1, 0, 1, 2], metals.Order());
        // The other gender has its own things to choose from.
        s.Do(W.ActionGender, "Login_Mouse_Click 2");
        foreach (var c in new[] { s.Window.Heads2DC, s.Window.Hair2E0, s.Window.Goggles2F0, s.Window.Ears2F4 }) Assert.Equal(("AF" + "TJP"[race])[..3], Encoding.Latin1.GetString(c.Model0C, 3));
    }, race, 1);
}
