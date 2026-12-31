using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What a person's looks take from the player (0077E830..00780790), and what avatardef.ini says of the choices (004C1AC0..004C2240).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAvatarLooksTests : IDisposable
{
    private readonly EnbReadFiles _read = new();
    private readonly EnbPersonalityManager? _personalities = EnbPersonalityManager.Current;
    private readonly EnbTutorialManager? _tutorial = EnbTutorialManager.Current;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _load = EnbRslSoundSystem.LoadAudioResource;
    private readonly EnbRetailReport.DiagnosticQueue? _report = EnbRetailReport.DiagnosticManager;

    public void Dispose()
    {
        _read.Dispose();
        EnbPersonalityManager.Current = _personalities;
        EnbTutorialManager.Current = _tutorial;
        EnbRslSoundSystem.LoadAudioResource = _load;
        EnbRetailReport.DiagnosticManager = _report;
    }

    private static readonly EnbPaletteColour[] Colours = Enum.GetValues<EnbPaletteColour>();
    private static readonly string[] Keys = ["HairOffset", "SkinOffset", "EyeOffset", "ShirtPrimaryOffset", "ShirtSecondaryOffset", "PantsPrimaryOffset", "PantsSecondaryOffset"];

    private static float At(EnbClientAvatarObject who, int offset) => BinaryPrimitives.ReadSingleLittleEndian(who.AvatarData.Bytes.AsSpan(offset - 0xF8));
    private static Vector3 ColourAt(EnbClientAvatarObject who, int offset) => new(At(who, offset), At(who, offset + 4), At(who, offset + 8));

    [Fact]
    public void Each_colour_has_its_own_place_on_the_palette_for_each_kind_of_person()
    {
        EnbReadFiles.Looks = null;
        var someone = new EnbClientAvatarData();
        Assert.All(Colours, c => Assert.Equal(new Vector2(0.5f, 0.5f), someone.GetPaletteOffset(c)));     // no file yet: it is not read here
        string[] genders = ["male_", "female_"], races = ["terran_", "jenquai_", "progen_"], professions = ["warrior", "tradesman", "explorer"];
        var text = new System.Text.StringBuilder();
        for (int i = 0; i < 18; i++)
        {
            text.Append($"[{genders[i / 9]}{races[i / 3 % 3]}{professions[i % 3]}]\n");
            for (int k = 0; k < 7; k++)
                if ((i, k) != (4, 2)) text.Append($"{Keys[k]}={i}.{k},{k}.5\n");
        }
        EnbReadFiles.Looks = EnbRetailIniDocument.ParseRetail(text.ToString());
        for (int i = 0; i < 18; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(someone.Bytes.AsSpan(0x18), i / 9);
            BinaryPrimitives.WriteInt32LittleEndian(someone.Bytes.AsSpan(0x10), i / 3 % 3);
            BinaryPrimitives.WriteInt32LittleEndian(someone.Bytes.AsSpan(0x14), i % 3);
            for (int k = 0; k < 7; k++)
                Assert.Equal((i, k) == (4, 2) ? new Vector2(0.5f, 0.5f) : new Vector2(float.Parse($"{i}.{k}", System.Globalization.CultureInfo.InvariantCulture), k + 0.5f), someone.GetPaletteOffset((EnbPaletteColour)k));
        }
    }

    [Fact]
    public void A_tattoo_can_be_moved_and_has_a_size()
    {
        EnbReadFiles.Looks = null;
        var someone = new EnbClientAvatarData();
        Assert.Equal((false, 1), someone.GetFacialFeature());
        EnbReadFiles.Looks = EnbRetailIniDocument.ParseRetail("[FacialFeature-07]\nMovable=1\nScale=3\n[FacialFeature-12]\nScale=2\n[FacialFeature--1]\nMovable=yes\n");
        (bool, int) Of(sbyte number)
        {
            someone.Bytes[0x2D] = (byte)number;
            return someone.GetFacialFeature();
        }
        Assert.Equal((true, 3), Of(7));
        Assert.Equal((false, 2), Of(12));
        Assert.Equal((false, 1), Of(3));
        Assert.Equal((true, 1), Of(-1));
    }

    /// <summary>The names in the code against the installed file: each of the eighteen has the seven places, and there are tattoos that can be moved.</summary>
    [Fact]
    public void The_installed_file_has_all_the_names() => EnbCharacterViewTests.With(rig =>
    {
        var ini = EnbRenderStateListStore.ReadIni(rig.Files, "avatardef.ini")!;
        EnbReadFiles.Looks = ini;
        foreach (string who in EnbAvatarSections())
        {
            Assert.True(ini.TryGetSection(who, out var values), who);
            Assert.All(Keys, k => Assert.True(values.ContainsKey(k), who + " " + k));
        }
        var someone = new EnbClientAvatarData();
        int movable = 0, sized = 0;
        for (int i = 0; i < 100; i++)
        {
            someone.Bytes[0x2D] = (byte)i;
            var (moves, scale) = someone.GetFacialFeature();
            if (moves) movable++;
            if (scale != 1) sized++;
        }
        Assert.True(movable > 0 && sized > 0, $"{movable} can be moved, {sized} have a size");

        static IEnumerable<string> EnbAvatarSections() => from g in (string[])["male_", "female_"] from r in (string[])["terran_", "jenquai_", "progen_"] from p in (string[])["warrior", "tradesman", "explorer"] select g + r + p;
    });

    private static EnbClientAvatarObject Person(int race, int profession, int gender) => new(EnbClientAvatarData.CreateDefault(race, profession, gender), 1, 1, null);

    [Fact]
    public void The_weights_of_the_forms_are_kept_as_parts_of_their_sum()
    {
        EnbReadFiles.Looks = null;
        var who = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 0, 1, null);
        List<int> lines = [];
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => lines.Add(line);
        float[] Body() => [.. Enumerable.Range(0, 5).Select(i => At(who, 0x1A4 + i * 4))];
        float[] Head() => [.. Enumerable.Range(0, 5).Select(i => At(who, 0x1B8 + i * 4))];
        float[] head = Head();
        who.SetBodyWeights([0.5f, 0.25f, 0f, 0.5f, 0.75f]);
        Assert.Equal([0.25f, 0.125f, 0f, 0.25f, 0.375f], Body());
        Assert.Equal(head, Head());
        Assert.Equal((1, 0), (who.F29C, who.F29D));
        float[] body = Body();
        who.F29C = 0;
        who.SetHeadWeights([1f, 1f, 1f, 1f, 0f]);
        Assert.Equal([0.25f, 0.25f, 0.25f, 0.25f, 0f], Head());
        Assert.Equal(body, Body());
        Assert.Equal((0, 1), (who.F29C, who.F29D));
        Assert.Empty(lines);
        who.SetBodyWeights([0f, 0f, 0f, 0f, 0f]);                 // nothing to divide by: they stay
        Assert.Equal(body, Body());
        Assert.Equal(1, who.F29C);
        who.SetBodyWeights([2f, -0.5f, 0f, 0f, 0.5f]);            // told, and taken
        Assert.Equal([1f, -0.25f, 0f, 0f, 0.25f], Body());
        who.SetHeadWeights([float.NaN, 0f, 0f, 0f, 1f]);
        Assert.Equal([0.25f, 0.25f, 0.25f, 0.25f, 0f], Head());
        Assert.Equal([0x2D5, 0x2D5, 0x2EC], lines);
        who.ReleaseRef();
    }

    [Theory]
    [InlineData(0.5f, 0.5f, 0.5f, 0f, 0f, 0f, 0f)]
    [InlineData(0f, 0f, 0f, 1f, 0f, 0f, 0f)]
    [InlineData(1f, 0f, 0f, 0f, 1f, 0f, 0f)]
    [InlineData(1f, 1f, 0f, 0f, 0f, 1f, 0f)]
    [InlineData(0f, 1f, 0f, 0f, 0f, 0f, 1f)]
    [InlineData(0.25f, 0.5f, 0.25f, 0.25f, 0f, 0f, 0.25f)]
    [InlineData(0.75f, 0.5f, 0.25f, 0f, 0.25f, 0.25f, 0f)]
    [InlineData(0.5f, 0.125f, 0.125f, 0.375f, 0.375f, 0f, 0f)]
    [InlineData(0.5f, 0.875f, 0.125f, 0f, 0f, 0.375f, 0.375f)]
    [InlineData(0.125f, 0.25f, 0.125f, 0.625f, 0f, 0f, 0.125f)]
    [InlineData(-0.5f, 0.5f, 0f, 1f, 0f, 0f, 1f)]                 // beside the field: the middle has -0.5
    public void A_place_in_a_field_gives_five_weights(float x, float y, float a, float b, float c, float d, float e)
    {
        Span<float> weights = stackalloc float[5];
        weights.Fill(9f);
        EnbClientAvatarObject.WeightsOf(weights, x, y);
        Assert.Equal([a, b, c, d, e], weights.ToArray());
    }

    [Fact]
    public void Colours_and_metals_are_kept_in_their_places()
    {
        EnbReadFiles.Looks = null;
        var who = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(1, 2, 1), 0, 1, null);
        byte[] before = [.. who.AvatarData.Bytes];
        who.SetColour(5, Vector3.One);
        who.SetColour(-1, Vector3.One);
        who.SetMetal(0, 9);
        who.SetMetal(5, 9);
        Assert.Equal(before, who.AvatarData.Bytes);
        for (int i = 0; i < 5; i++) who.SetColour(i, new Vector3(i, i + 0.25f, i + 0.5f));
        for (int i = 1; i < 5; i++) who.SetMetal(i, i * 1000);
        int[] places = [0x158, 0x164, 0x170, 0x17C, 0x188];
        for (int i = 0; i < 5; i++) Assert.Equal(new Vector3(i, i + 0.25f, i + 0.5f), ColourAt(who, places[i]));
        for (int i = 1; i < 5; i++) Assert.Equal(i * 1000, BinaryPrimitives.ReadInt32LittleEndian(who.AvatarData.Bytes.AsSpan(0x190 + i * 4 - 0xF8)));
        Assert.Equal(before[..0x60], who.AvatarData.Bytes[..0x60]);
        Assert.Equal(before[0xAC..], who.AvatarData.Bytes[0xAC..]);
        who.ReleaseRef();
    }

    private static Vector3? ColourOf(EnbClientAvatarObject who, string part)
    {
        var sub = who.F2B0!.GetSubObjectByName(part);
        if (sub is null) return null;
        var info = sub.GetMaterialInfo();
        var colour = info.VertexMaterials[0]!.GetDiffuse();
        info.ReleaseRef();
        sub.ReleaseRef();
        return colour;
    }

    [Fact]
    public void A_part_is_changed_on_the_installed_head() => EnbCharacterViewTests.With(rig =>
    {
        var who = Person(0, 0, 0);
        var red = new Vector3(1f, 0f, 0f);
        Span<byte> bytes = stackalloc byte[12];
        BinaryPrimitives.WriteSingleLittleEndian(bytes, 1f);
        who.SetHairColour(bytes, 0);
        EnbRenderObjClass head = who.F2B8!, source = who.F2B0!;
        foreach (var (at, set, part, name) in ((int, Action<int, bool>, Func<EnbRenderObjClass?>, string)[])[(0x11D, who.SetHair, () => who.F2C8, "HAIR"), (0x120, who.SetBeard, () => who.F2D4, "BEARD"),
            (0x11E, who.SetEars, () => who.F2CC, "EAR"), (0x11F, who.SetGoggles, () => who.F2D0, "GOGGLE")])
        {
            set(1, false);
            Assert.Equal(1, who.AvatarData.Bytes[at - 0xF8]);
            var one = part();
            Assert.True(one is not null, name);
            Assert.Contains(name + "01", one!.GetName(), StringComparison.OrdinalIgnoreCase);
            Assert.Same(head, who.F2B8);                          // not without the last argument
            if (name is "HAIR" or "BEARD") Assert.Equal(red, ColourOf(who, name + "0"));
            else Assert.NotNull(ColourOf(who, name + "0"));
            set(2, true);
            Assert.Equal(2, who.AvatarData.Bytes[at - 0xF8]);
            Assert.True(part() is { } two && !ReferenceEquals(two, one), name);
            Assert.Contains(name + "02", part()!.GetName(), StringComparison.OrdinalIgnoreCase);
            Assert.NotSame(head, who.F2B8);
            head = who.F2B8!;
            set(0x101, false);                                    // no such part (its low byte alone would be one): it is gone, and the low byte kept
            Assert.Equal((1, null, null), (who.AvatarData.Bytes[at - 0xF8], part(), ColourOf(who, name + "0")));
            Assert.Same(source, who.F2B0);
        }
        who.ReleaseRef();
    });

    [Fact]
    public void A_hundred_changes_leave_nothing_behind() => EnbCharacterViewTests.With(rig =>
    {
        var who = Person(1, 1, 0);
        void Change(int i)
        {
            who.SetHair(i % 5, false);
            who.SetEars(i % 3, false);
            who.SetGoggles(i % 4, false);
            who.SetBeard(i % 2, true);
            who.BuildHead((sbyte)(i % 3));
            who.BuildBody((sbyte)(i % 3), 0, 1);
        }
        for (int i = 0; i < 60; i++) Change(i);
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        int handles = EnbManagedHandles.Live;
        for (int i = 0; i < 120; i++) Change(i);
        Assert.Equal((blocks, handles), (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live));
        who.SetHair(2, true);
        long a = GC.GetAllocatedBytesForCurrentThread();
        who.SetHair(3, true);
        long hair = GC.GetAllocatedBytesForCurrentThread() - a;
        Assert.InRange(hair, 1, 200_000);
        float[] weights = new float[5];
        a = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++)
        {
            EnbClientAvatarObject.WeightsOf(weights, i / 300f, 0.3f);
            who.SetBodyWeights(weights);
            who.SetHeadWeights(weights);
            who.SetColour(i % 5, Vector3.One);
            who.SetMetal(i % 5, i);
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - a);
        who.ReleaseRef();
    });
}
