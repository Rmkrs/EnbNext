using System.Numerics;
using System.Text.RegularExpressions;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

// 0046E670's shadow casters: the [SHADOWn] sections (Asset through Create_Render_Obj, Scale through vt+0x164, M through
// vt+0x50, the caster vector 004740E0) and the cast 0046E120 (00463E00 / 00463E70 / 00463D90, the ray through vt+0xD0).
[Collection("RetailRenderStatics")]
public sealed class EnbLandShadowCasterTests
{
    private sealed class StubCaster : EnbRenderObjClass
    {
        public EnbAABoxClass CasterBox;
        public readonly List<EnbRayCollisionTest> Tests = [];
        public delegate bool HitFn(ref EnbRayCollisionTest test);
        public HitFn? Hit;
        public bool Destructed;

        public override ref readonly EnbAABoxClass GetBoundingBox() => ref CasterBox;

        public override bool CastRay(ref EnbRayCollisionTest test)
        {
            bool hit = Hit?.Invoke(ref test) ?? false;
            Tests.Add(test);
            return hit;
        }

        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
        protected override void Destruct() => Destructed = true;
    }

    private static EnbLandClass Land(uint size, ushort height, bool wrapping = false)
    {
        int count = (int)(size * size);
        var field = new EnbLandHeightField
        {
            Size = size, Count = count, Mask = size - 1, LastIndex = count - 1, Shift = EnbLandHeightField.Log2(size),
            Half = size / 2, Heights = Enumerable.Repeat(height, count).ToArray(), MaxHeight = height,
            ScaleX = 1f, ScaleY = 1f, ScaleZ = 0.5f, Wrapping = wrapping,
        };
        return new EnbLandClass { HeightField = field };
    }

    [Fact]
    public void TheMatrixIsReadColumnByColumnIntoTheIdentity()
    {
        var m = EnbLandClass.ParseShadowMatrix("1,2,3,4,5,6,7");
        Assert.Equal((1f, 2f, 3f), (m.M11, m.M21, m.M31));
        Assert.Equal((4f, 5f, 6f), (m.M12, m.M22, m.M32));
        Assert.Equal((7f, 0f, 1f), (m.M13, m.M23, m.M33));
        Assert.Equal((0f, 0f, 0f), (m.M14, m.M24, m.M34));
        var identity = EnbLandClass.ParseShadowMatrix("");
        Assert.Equal((1f, 1f, 1f, 0f), (identity.M11, identity.M22, identity.M33, identity.M21));
        // strtok skips empty fields; atof takes the float prefix and gives 0.0 without one.
        var odd = EnbLandClass.ParseShadowMatrix(",,0.5x, abc ,1e1,");
        Assert.Equal((0.5f, 0f, 10f), (odd.M11, odd.M21, odd.M31));
        Assert.Equal(1f, odd.M22);
        var full = EnbLandClass.ParseShadowMatrix(string.Join(',', Enumerable.Range(1, 12)));
        Assert.Equal((10f, 11f, 12f), (full.M14, full.M24, full.M34));
    }

    [Fact]
    public void TheSamplePointAndTheHeightStoreFollowTheirAsm()
    {
        var land = Land(4, 0);
        var f = land.HeightField!;
        f.ScaleX = 2f;
        f.ScaleY = 3f;
        f.Heights[1 * 4 + 3] = 7;
        Assert.Equal(new Vector3(2f, -3f, 3.5f), f.SamplePoint(3, 1));
        // The indices are masked: x = 7 is column 3.
        Assert.Equal(3.5f, f.SamplePoint(7, 1).Z);
        f.SetHeight(1.95f, 3, 1);
        Assert.Equal(3, f.Heights[1 * 4 + 3]); // 3.9 truncated
        f.SetHeight(1e9f, 0, 0);
        Assert.Equal(65535, f.Heights[0]);
        f.SetHeight(-1f, 1, 0);
        Assert.Equal(unchecked((ushort)-2), f.Heights[1]);
    }

    [Fact]
    public void TheCasterVectorTakesAReferencePerSlotAndReleasesThemAll()
    {
        var a = new StubCaster();
        var b = new StubCaster();
        var v = new EnbRenderObjRefVector();
        v.Insert(0, 1, a);
        v.Insert(0, 2, b);
        v.Insert(v.Count, 1, null);
        Assert.Equal(4, v.Count);
        Assert.Same(b, v[0]);
        Assert.Same(a, v[2]);
        Assert.Null(v[3]);
        Assert.Equal((2, 3), (a.RefCount, b.RefCount));
        a.ReleaseRef();
        b.ReleaseRef();
        v.Clear();
        Assert.True(a.Destructed && a.Freed);
        Assert.True(b.Destructed && b.Freed);
        Assert.Equal(0, v.Count);
    }

    [Fact]
    public void EverySampleUnderTheBoxCastsDownFromItsTop()
    {
        var land = Land(8, 20); // z = 10
        var caster = new StubCaster
        {
            CasterBox = new EnbAABoxClass { Center = new Vector3(0f, 0f, 20f), Extent = new Vector3(1.5f, 1.5f, 5f) },
            Hit = (ref EnbRayCollisionTest t) =>
            {
                if (t.Ray.P1.X == -1f) { t.Result.Fraction = 0.5f; t.Result.ContactPoint = new Vector3(0f, 0f, 18f); return true; }
                if (t.Ray.P1.X == 0f) { t.Result.Fraction = 0.25f; t.Result.ContactPoint = new Vector3(0f, 0f, 5f); return true; }
                return false;
            },
        };
        var casters = new EnbRenderObjRefVector();
        casters.Insert(0, 1, caster);
        var marks = new byte[64];
        land.CastShadows(casters, marks);
        // u0 = -1.5 + 4 = 2.5 -> 2, u1 = 5.5 -> 6: 5 x 5 samples.
        Assert.Equal(25, caster.Tests.Count);
        var first = caster.Tests[0];
        Assert.Equal(new Vector3(-2f, -2f, 25f), first.Ray.P0);
        Assert.Equal(new Vector3(-2f, -2f, 10f), first.Ray.P1);
        Assert.Equal(new Vector3(0f, 0f, -15f), first.Ray.Delta);
        Assert.Equal(15f, first.Ray.Length);
        Assert.Equal((float)(EnbCollisionMath.InvSqrt(225f) * -15f), first.Ray.Direction.Z);
        Assert.Equal((0f, 0f), (first.Ray.Direction.X, first.Ray.Direction.Y));
        Assert.Equal(1, first.CollisionType);
        Assert.True(first.Result.ComputeContactPoint);
        Assert.Equal(1f, first.Result.Fraction);
        Assert.Equal((-2f, -1f), (caster.Tests[5].Ray.P1.X, caster.Tests[5].Ray.P1.Y)); // row by row
        var f = land.HeightField!;
        for (int y = 2; y <= 6; y++)
        {
            Assert.Equal(1, marks[y * 8 + 3]);
            Assert.Equal(36, f.Heights[y * 8 + 3]); // 18 / 0.5
            Assert.Equal(1, marks[y * 8 + 4]);
            Assert.Equal(20, f.Heights[y * 8 + 4]); // the contact below the sample keeps the sample
            Assert.Equal(0, marks[y * 8 + 2]);
            Assert.Equal(20, f.Heights[y * 8 + 2]);
        }
        Assert.Equal(10, marks.Count(b => b != 0));
    }

    [Fact]
    public void TheRangeIsClampedAndSamplesAtOrAboveTheTopAndWrappingFieldsAreSkipped()
    {
        var land = Land(8, 20);
        land.HeightField!.Heights[6 * 8 + 1] = 200; // z = 100, above the top
        var caster = new StubCaster { CasterBox = new EnbAABoxClass { Center = new Vector3(-4f, 3f, 20f), Extent = new Vector3(2f, 2f, 1f) } };
        var casters = new EnbRenderObjRefVector();
        casters.Insert(0, 1, caster);
        land.CastShadows(casters, new byte[64]);
        // u: -6 + 4 = -2 -> 0 .. -2 + 4 = 2; v: 1 + 4 = 5 .. 9 -> 7.
        Assert.Equal(3 * 3 - 1, caster.Tests.Count);
        Assert.Equal(-4f, caster.Tests.Min(t => t.Ray.P1.X));
        Assert.Equal(3f, caster.Tests.Max(t => t.Ray.P1.Y));
        Assert.DoesNotContain(caster.Tests, t => t.Ray.P1.X == -3f && t.Ray.P1.Y == 2f);
        // A box under the ground: top = max(0, low) then the high z; the samples are not below it.
        caster.Tests.Clear();
        caster.CasterBox = new EnbAABoxClass { Center = new Vector3(0f, 0f, -10f), Extent = new Vector3(1f, 1f, 1f) };
        land.CastShadows(casters, new byte[64]);
        Assert.Empty(caster.Tests);
        caster.CasterBox = new EnbAABoxClass { Center = Vector3.Zero, Extent = new Vector3(1f, 1f, 50f) };
        Land(8, 20, wrapping: true).CastShadows(casters, new byte[64]);
        Assert.Empty(caster.Tests);
    }

    private static byte[] ReadAll(IEnbFileClass file)
    {
        file.Open(1);
        var bytes = new byte[file.Size()];
        int read = file.Read(bytes);
        file.Close();
        return bytes[..read];
    }

    [InstalledRetailFact]
    public void TheInstalledLand1493ComputesItsLightmapWithItsCasterThroughSetup()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            var paths = EnbInstalledAssetLocator.TryLocate()!;
            var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
            var retail = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
            var ini = ReadAll(retail.GetFile("LAND1493.INI")!);
            string text = System.Text.Encoding.Latin1.GetString(ini);
            Assert.Contains("[SHADOW0]", text, StringComparison.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(text, @"=\s*([^\r\n=]+\.(?:pgm|tga|dds))", RegexOptions.IgnoreCase))
            {
                string name = m.Groups[1].Value.Trim();
                var file = retail.GetFile(name);
                if (file is not null && file.IsAvailable(0)) factory.Files[name] = new ByteFile(ReadAll(file));
            }
            string heightMap = Regex.Match(text, @"HEIGHT_MAP\s*=\s*([^\r\n]+)", RegexOptions.IgnoreCase).Groups[1].Value.Trim();
            // The .pld name follows the height map's, with the downsampled size appended when 004637C0 shrinks it.
            string stem = heightMap.ToLowerInvariant()[..^4];
            string[] pldKeys = [stem + ".pld", .. Enumerable.Range(6, 7).Select(s => stem + "_" + (1 << s) + ".pld")];
            string dir = Path.Combine(Path.GetTempPath(), "enb-pld-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            // The casters come through the global asset manager (DAT_00BFAEE0): the sector's assets are loaded from the
            // installed files by a manager of their own (the HLOD makes its members through the global one) and their
            // prototypes handed to the test's manager, which keeps loading the land's textures from the copies.
            var testManager = EnbW3DAssetManager.Instance!;
            var installed = new EnbW3DAssetManager { FileFactory = retail, AutoLoad = true, Dx8 = dx8 };
            EnbW3DAssetManager.Instance = installed;
            try
            {
                foreach (Match m in Regex.Matches(text, @"Asset\s*=\s*([^\r\n;]+)", RegexOptions.IgnoreCase))
                    Assert.NotNull(installed.CreateRenderObj(m.Groups[1].Value.Trim()));
            }
            finally { EnbW3DAssetManager.Instance = testManager; }
            foreach (var prototype in installed.Prototypes) testManager.AddPrototype(prototype);
            try
            {
                string withCasters = Path.Combine(dir, "with.pld"), without = Path.Combine(dir, "without.pld");
                factory.Files["land.ini"] = new ByteFile(ini);
            dx8.MissingTexture = new RecordingDX8Device.Texture(); // the detail map lies in the packages as a DDS, which is no TGA
                foreach (var key in pldKeys) factory.Files[key] = new ByteFile([]) { Available = false, Name = withCasters };
                var land = new EnbLandClass();
                Assert.True(land.Setup(dx8, factory, "land.ini", false));
                int count = land.HeightField!.Count;
                Assert.Equal(4 + count * 8 + 0xC00, new FileInfo(withCasters).Length);
                int shadowed = Enumerable.Range(0, count).Count(i => land.Field1E8![i * 2] == 0xFF && land.Field1E8[i * 2 + 1] == 0xFF
                    && land.Field1EC![i * 2] == 0xFF && land.Field1EC[i * 2 + 1] == 0xFF);
                // The same sector with its [SHADOWn] sections renamed away.
                string stripped = Regex.Replace(text, @"\[SHADOW(\d+)\]", "[NOSHADOW$1]", RegexOptions.IgnoreCase);
                factory.Files["land.ini"] = new ByteFile(System.Text.Encoding.Latin1.GetBytes(stripped));
                foreach (var key in pldKeys) factory.Files[key] = new ByteFile([]) { Available = false, Name = without };
                var bare = new EnbLandClass();
                Assert.True(bare.Setup(dx8, factory, "land.ini", false));
                int bareShadowed = Enumerable.Range(0, count).Count(i => bare.Field1E8![i * 2] == 0xFF && bare.Field1E8[i * 2 + 1] == 0xFF
                    && bare.Field1EC![i * 2] == 0xFF && bare.Field1EC[i * 2 + 1] == 0xFF);
                Assert.True(shadowed > bareShadowed, $"shadowed {shadowed}, without casters {bareShadowed}");
                // The heights are restored after the compute.
                Assert.Equal(bare.HeightField!.Heights, land.HeightField.Heights);
            }
            finally { Directory.Delete(dir, true); }
            return 0;
        });
}
