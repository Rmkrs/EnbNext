using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Replays scripts of a tool that runs retail's own listing of the camera manager (00798D20, 00799E40 and all they call, x87 at 24 bits) and writes behind each "run" the state, a sum over the
/// place, the turn and the ship of every picture, the last place and turn, what was asked of the server and the lines reported. The numbers are retail's, not the port's.</summary>
internal sealed unsafe class EnbCameraTestWorld : IDisposable
{
    internal sealed class SClient(EnbCameraTestWorld world) : EnbSClient, IEnbInterfaceClient
    {
        void IEnbInterfaceClient.SendPlayerAction(int action, uint target, int value) => world.Acts.Add($"{action:x}.{target:x}.{value:x}");
    }

    private sealed class Map(EnbCameraTestWorld world) : IEnbSClientLoadingView
    {
        public void ResetLoadedMap() => throw new NotSupportedException();
        public void Begin(ReadOnlySpan<byte> fromSector, ReadOnlySpan<byte> fromSystem, ReadOnlySpan<byte> toSector, ReadOnlySpan<byte> toSystem) => throw new NotSupportedException();
        public void BeginWithoutNames() => world.Acts.Add("map");
        public int Render(bool flag) => 0;
        public bool Byte68 => false;
    }

    internal sealed class Picture(string name, Vector3 place, Quaternion turn) : EnbRenderObjClass
    {
        /// <summary>What it has in it, and the names that were asked for.</summary>
        public Picture? Part;
        public Action<bool>? WhenHidden;
        public readonly List<string> Asked = [];
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Picture(name, place, turn);
        public override string? GetName() => name;
        /// <summary>The names are not kept: for a test that counts bytes.</summary>
        public bool IsQuiet;
        public override EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> bone)
        {
            if (!IsQuiet) Asked.Add(bone.ToString());
            var m = EnbMatrix3D.FromQuaternion(turn);
            (m.M14, m.M24, m.M34) = (place.X, place.Y, place.Z);
            return m;
        }
        public override void SetHidden(bool hidden)
        {
            WhenHidden?.Invoke(hidden);
            base.SetHidden(hidden);
        }
        public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> part)
        {
            if (!IsQuiet) Asked.Add(part.ToString());
            if (Part is null || !part.SequenceEqual(Part.GetName())) return null;
            Part!.AddRef();
            return Part;
        }
        public override void GetObjectBox(ref EnbAABoxClass box) => box = new() { Center = new(1, 2, 3), Extent = new(4, 5, 6) };
    }

    /// <summary>It is in the way of every swept box, after the next of its parts; 1 is not at all. The box and the way go into the sum.</summary>
    internal sealed class Obstacle(EnbCameraTestWorld world, float[] parts) : EnbRenderObjClass
    {
        public int Casts;
        public EnbOBBoxClass Swept;
        public bool IsBig = true;
        /// <summary>Its own box, instead of all or nothing.</summary>
        public EnbAABoxClass? Own;
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override bool IntersectAABox(in EnbAABoxIntersectionTest test) => true;
        public override void GetObjectBox(ref EnbAABoxClass box) => box = Own ?? new() { Extent = IsBig ? new Vector3(float.PositiveInfinity) : default };
        public override bool CastOBBox(ref EnbOBBoxCollisionTest test)
        {
            float part = parts[Casts++ % parts.Length];
            Swept = test.Box;
            foreach (var v in new[] { Swept.Center, test.Move }) world._sum = Mix(Mix(Mix(world._sum, v.X), v.Y), v.Z);
            if (part >= 1f) return false;
            test.Result.Fraction = part;
            return true;
        }
    }

    private sealed class Disk(EnbCameraTestWorld world) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name)
        {
            world.Opened.Add(name);
            return Open(name);
        }

        private IEnbFileClass? Open(string name)
            => name == "effect.ini" && world.EffectText.Length > 0 ? new EnbRetailStaticMeshesTests.Files(name, Encoding.Latin1.GetBytes(world.EffectText)).GetFile(name)
            : name is "dock.ini" or "landingpattern.ini" ? new EnbRetailStaticMeshesTests.Files(name, Encoding.Latin1.GetBytes(world._ini.ToString())).GetFile(name) : _none.GetFile(name);
        public void ReturnFile(IEnbFileClass file) { }
        private readonly EnbRawFileFactory _none = new(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
    }

    private sealed class Mover
    {
        public required EnbClientGameObject Object;
        public char Kind;
        public EnbPositionState* State;
        public Vector3 Place, Speed;
        public Quaternion Turn;
        public float Angle, AngleSpeed;
    }

    private readonly EnbRetailReport.DiagnosticQueue? _savedReports = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly IEnbFileFactory? _savedEffectFiles = EnbEffectFactory.FileFactory;
    private readonly EnbIniClass _savedEffects = EnbEffectFactory.EffectDefinitionIni;
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly StringBuilder _ini = new();
    private readonly Dictionary<uint, Mover> _movers = [];
    private readonly EnbDX8Wrapper _dx8;
    private readonly EnbOptionsManager _options;
    private uint _word = 1, _sum;
    private string _section = "";
    private bool _isWhole;      // the turn of the ship is compared too
    private bool _leans;        // and how it leans (+0x144)

    /// <summary>The files that were asked for.</summary>
    public readonly List<string> Opened = [];
    /// <summary>The effects there are.</summary>
    public string EffectText = "";
    /// <summary>What "hits" has put into the world.</summary>
    public Obstacle? Wall;
    public readonly List<string> Acts = [];
    public readonly List<string> Reports = [];
    public readonly SClient Client;
    public readonly EnbCameraManager Camera;
    public readonly EnbMainView View;
    public readonly EnbRadarSystem Radar;

    public EnbCameraTestWorld()
    {
        _dx8 = EnbMainViewOptionsApplyTests.Dx8();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbClientGameObject.Files = new Disk(this);
        EnbEffectFactory.FileFactory = EnbClientGameObject.Files;
        EnbEffectFactory.EffectDefinitionIni = default;
        Client = new SClient(this) { FrameTime = 100000, PlayerObjectId = 9 };
        Client.LocalPlayer.Initialize(9);
        EnbRetailReport.DiagnosticManager = (_, _, file, line, _, _) =>
        {
            if (file is >= 0x00B9E200 and < 0x00B9E700) Reports.Add(line.ToString("x"));      // the files of the cameras: the tool answers for the others itself
        };
        View = new EnbMainView { Client = Client };
        Client.MainView1354 = View;
        var camera = new EnbCameraClass();
        View.SetCamera(camera);
        camera.ReleaseRef();
        Radar = new EnbRadarSystem(Client);
        View.Radar80 = Radar;
        Client.LoadingView = new Map(this);
        Client.Options = _options = EnbOptionsManager.Load(0, default, EnbClientGameObject.Files);
        SetOptions(0xFF);
        Camera = new EnbCameraManager(Client) { Random = new EnbRetailCameraRandomSource(() => _word = unchecked(_word * 1664525 + 1013904223)) };
        Client.Camera = Camera;
        using var none = new EnbIniClass();
        for (int i = 0; i < 2; i++) Client.CameraModes.Add(none, "Mode00"u8);
    }

    private void SetOptions(int bits)
    {
        string[] names = ["Camera_Warp", "Camera_Gate", "Camera_Land", "Camera_Dock", "Camera_Loot"];
        for (int i = 0; i < names.Length; i++) _options.FindBoolean(Encoding.ASCII.GetBytes(names[i]))->Value = (byte)(bits >> i & 1);
        _options.FindBoolean("Camera_Ship"u8)->Value = 0;
    }

    private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static uint U(string s) => unchecked((uint)long.Parse(s, CultureInfo.InvariantCulture));

    private static EnbMatrix3D At(Quaternion q, Vector3 v)
    {
        var m = EnbMatrix3D.FromQuaternion(q);
        (m.M14, m.M24, m.M34) = (v.X, v.Y, v.Z);
        return m;
    }

    private static Quaternion About(float angle) => new(0f, 0f, (float)Math.Sin(angle / 2.0), (float)Math.Cos(angle / 2.0));

    private void Give(Mover m, EnbPositionState* state)
    {
        EnbPositionState.Delete(m.Object.PositionState);
        m.Object.PositionState = m.State = state;
    }

    private void Do(string[] w)
    {
        switch (w[0])
        {
            case "obj":
                var obj = EnbClientGameObject.Create(Client, byte.Parse(w[2], CultureInfo.InvariantCulture), U(w[1]));
                obj.Radius = F(w[3]);
                obj.BoundingSphere.Center = new(F(w[4]), F(w[5]), F(w[6]));
                Client.AddGameObject(obj);
                _movers[U(w[1])] = new() { Object = obj };
                Reports.Clear();
                break;
            case "gone":
                Client.RemoveGameObject(U(w[1]))!.Destroy();
                _movers.Remove(U(w[1]));
                break;
            case "fixed":
            {
                var m = _movers[U(w[1])];
                (m.Place, m.Turn, m.Speed) = (new(F(w[2]), F(w[3]), F(w[4])), new(F(w[5]), F(w[6]), F(w[7]), F(w[8])), new(F(w[9]), F(w[10]), F(w[11])));
                var data = new EnbConstantPositionalData { Position = m.Place, Orientation = m.Turn };
                if (m.Kind == 'F') EnbFixedPositionState.Update(m.State, &data);
                else Give(m, EnbFixedPositionState.New(&data));
                m.Kind = 'F';
                break;
            }
            case "turns":
            {
                var m = _movers[U(w[1])];
                (m.Place, m.Speed, m.Angle, m.AngleSpeed) = (new(F(w[2]), F(w[3]), F(w[4])), new(F(w[5]), F(w[6]), F(w[7])), F(w[8]), F(w[9]));
                Give(m, &EnbHistoryPositionState.New(Client.FrameTime, At(About(m.Angle), m.Place), null)->Base);
                m.Kind = 'H';
                break;
            }
            case "line":
            {
                var m = _movers[U(w[1])];
                Give(m, EnbLinePositionState.New(new(F(w[2]), F(w[3]), F(w[4])), new(F(w[5]), F(w[6]), F(w[7])), F(w[8]), Client.FrameTime, null));
                m.Kind = 'L';
                break;
            }
            case "pic":
            {
                var o = _movers[U(w[1])].Object;
                var (radius, sphere) = (o.Radius, o.BoundingSphere);
                var picture = new Picture(w[2], new(F(w[3]), F(w[4]), F(w[5])), new(F(w[6]), F(w[7]), F(w[8]), F(w[9])));
                using (EnbTestJets.Make()) o.SetRenderObj(picture, 0, 1f);
                picture.ReleaseRef();
                picture.WhenHidden = hidden => Acts.Add($"{(hidden ? "hidden" : "seen")}.{w[1]}");
                (o.Radius, o.BoundingSphere) = (radius, sphere);
                Reports.Clear();
                break;
            }
            case "set":
                switch (w[1])
                {
                    case "player": Client.PlayerObjectId = U(w[2]); break;
                    case "dock": Client.DockTargetId13AC = U(w[2]); break;
                    case "loot": Client.TractorTargetId13B4 = U(w[2]); break;
                    case "land": ((IEnbInterfaceClient)Client).SetLandingTarget13B8(U(w[2])); break;
                    case "gate": Client.GateTargetId13BC = U(w[2]); break;
                    case "view": Client.CameraModes.Set(U(w[2])); break;
                    case "opt": SetOptions((int)U(w[2])); break;
                    case "seed": _word = U(w[2]); break;
                    case "moved": Camera.Moved28 = w[2] == "1"; break;
                    case "attacked":
                        var by = _movers[U(w[3])].Object;
                        by.SetRelationship(by.Relationship with { IsAttacking = byte.Parse(w[2], CultureInfo.InvariantCulture) });
                        break;
                    case "height":
                        View.Land = new EnbLandClass { HeightField = new EnbLandHeightField { Size = 1, Count = 1, ScaleX = 1f, ScaleY = 1f, ScaleZ = F(w[2]), Heights = [1] } };
                        break;
                    default: throw new ArgumentException(w[1]);
                }

                break;
            case "chase":
                (Camera.Heading08, Camera.Distance0C, Camera.Tilt10, Camera.Chase.ElevationOffset, Camera.Chase.Follows) = (F(w[1]), F(w[2]), F(w[3]), F(w[4]), w[5] == "1");
                break;
            case "whole": _isWhole = true; break;
            case "lean": _leans = true; break;
            case "bank": _movers[U(w[1])].Object.BankAngle = F(w[2]); break;
            case "limits": (Client.SectorZMin, Client.SectorZMax, Client.SectorXMin, Client.SectorYMin, Client.SectorXMax, Client.SectorYMax) = (F(w[1]), F(w[2]), F(w[3]), F(w[4]), F(w[5]), F(w[6])); break;
            case "hides": Camera.Chase.SetHides(w[1] == "1"); break;
            case "part":
                var whole = (Picture)_movers[U(w[1])].Object.RenderObject!;
                whole.Part?.ReleaseRef();
                whole.Part = new Picture(w[2], new(F(w[3]), F(w[4]), F(w[5])), new(F(w[6]), F(w[7]), F(w[8]), F(w[9])));
                break;
            case "route":
                Radar.Warp40.List.Clear();
                if (U(w[2]) != uint.MaxValue) Radar.Warp40.List.Ids.Append(U(w[2]));
                if (w[1] != "1") Radar.Warp40.List.Ids.Append(U(w[2]));
                Radar.Warp40.List.Current = 0;
                if (w[1] == "1" && U(w[2]) == uint.MaxValue) Radar.Warp40.List.Current = -1;
                break;
            case "ini":
                if (_section != w[1]) _ini.Append(CultureInfo.InvariantCulture, $"[{_section = w[1]}]\r\n");
                _ini.Append(CultureInfo.InvariantCulture, $"{w[2]}={w[3]}\r\n");
                break;
            case "hits":
                View.GetCamera()!.SetClipPlanes(6f, 600000f);
                View.GameScene = new EnbGameScene(false);
                View.GameScene.MeshList.AddTail(Wall = new Obstacle(this, [.. w[1..].Select(F)]));
                break;
            case "ev":
                Camera.QueueEvent((int)U(w[1]));
                break;
            default: throw new ArgumentException(w[0]);
        }
    }

    private void Move()
    {
        foreach (var m in _movers.Values)
        {
            if (m.Kind is not ('F' or 'H')) continue;
            m.Place = new(m.Place.X + m.Speed.X, m.Place.Y + m.Speed.Y, m.Place.Z + m.Speed.Z);
            if (m.Kind == 'F')
            {
                var data = new EnbConstantPositionalData { Position = m.Place, Orientation = m.Turn };
                EnbFixedPositionState.Update(m.State, &data);
            }
            else
            {
                m.Angle += m.AngleSpeed;
                ((EnbHistoryPositionState*)m.State)->Update(Client.FrameTime, At(About(m.Angle), m.Place));
            }
        }
    }

    private static uint Mix(uint sum, uint value)
    {
        for (int i = 0; i < 32; i += 8) sum = unchecked((sum ^ (value >> i & 0xFF)) * 0x01000193);
        return sum;
    }

    private static uint Mix(uint sum, float value) => Mix(sum, BitConverter.SingleToUInt32Bits(value));

    /// <summary>The turn of the camera, as retail keeps it (+0x38).</summary>
    public Quaternion Turn => Camera.Turn;

    private string Run(int count, uint step)
    {
        Acts.Clear();
        Reports.Clear();
        _sum = 0x811C9DC5;
        for (int i = 0; i < count; i++)
        {
            Client.FrameTime += step;
            (_dx8.PreviousTextureClock, _dx8.TextureClock) = (Client.FrameTime - step, Client.FrameTime);
            Move();
            Camera.Process();
            var (p, q) = (Camera.Place, Turn);
            _sum = Mix(_sum, (uint)Camera.Current);
            _sum = Mix(Mix(Mix(_sum, p.X), p.Y), p.Z);
            _sum = Mix(Mix(Mix(Mix(_sum, q.X), q.Y), q.Z), q.W);
            if (Client.GetPlayerObject() is { } ship)
            {
                var s = ship.GetPosition();
                _sum = Mix(Mix(Mix(_sum, s.X), s.Y), s.Z);
                if (_leans) _sum = Mix(_sum, ship.BankAngle);
                if (_isWhole)
                {
                    var m = ship.GetTransform28(false);
                    foreach (float f in new[] { m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34 }) _sum = Mix(_sum, f);
                }
            }
        }

        static string H(float f) => BitConverter.SingleToUInt32Bits(f).ToString("x8");
        var (a, b) = (Camera.Place, Turn);
        return $"= {(int)Camera.Current} {_sum:x8} {H(a.X)} {H(a.Y)} {H(a.Z)} {H(b.X)} {H(b.Y)} {H(b.Z)} {H(b.W)} {(Acts.Count > 0 ? string.Join(',', Acts) : "-")} {(Reports.Count > 0 ? string.Join(',', Reports) : "-")}";
    }

    /// <summary>Lines of a script; what a run gives is not compared.</summary>
    public void Play(params string[] lines)
    {
        foreach (string line in lines)
        {
            string[] w = line.Split(' ');
            if (w[0] == "run") Run((int)U(w[1]), U(w[2]));
            else Do(w);
        }
    }

    /// <summary>One script of a trace: every line that begins with = is what retail did.</summary>
    public static void Replay(string trace, string name)
    {
        ReplayOnce(trace, name);       // the tables are made
        ulong used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        ReplayOnce(trace, name);
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    }

    private static void ReplayOnce(string trace, string name)
    {
        string[] lines = trace.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        int at = Array.IndexOf(lines, "# " + name);
        Assert.True(at >= 0, name);
        using var world = new EnbCameraTestWorld();
        int runs = 0;
        for (int i = at + 1; i < lines.Length && lines[i][0] != '#'; i++)
        {
            string[] w = lines[i].Split(' ');
            if (w[0] != "run")
            {
                world.Do(w);
                continue;
            }

            string found = world.Run((int)U(w[1]), U(w[2]));
            string expected = lines[++i];
            runs++;
            if (expected != found) Assert.Fail($"{name}, run {runs} (line {i - at}):\n retail {expected}\n port   {found}");
        }

        Assert.True(runs > 1);
    }

    /// <summary>The names of the scripts.</summary>
    public static IEnumerable<object[]> Names(string trace) => trace.ReplaceLineEndings("\n").Split('\n').Where(l => l.StartsWith("# ", StringComparison.Ordinal)).Select(l => new object[] { l[2..] });

    public void Dispose()
    {
        foreach (var m in _movers.Values) (m.Object.RenderObject as Picture)?.Part?.ReleaseRef();
        Camera.Destroy();
        Client.CameraModes.Destroy();
        Client.Camera = null;
        Client.Destroy();
        Client.LocalPlayer.Destroy();
        _options.Destroy();
        Radar.Destroy();
        View.Radar80 = null;
        View.SetCamera(null);
        EnbCameraDock.ForgetFile();
        View.GameScene?.ReleaseRef();
        View.Land?.ReleaseRef();
        View.Land = null;
        View.GameScene = null;
        Wall?.ReleaseRef();
        EnbRetailReport.DiagnosticManager = _savedReports;
        EnbClientGameObject.Files = _savedFiles;
        EnbEffectFactory.FileFactory = _savedEffectFiles;
        EnbEffectFactory.EffectDefinitionIni.Dispose();
        EnbEffectFactory.EffectDefinitionIni = _savedEffects;
        EnbW3DAssetManager.Instance = _savedAssets;
    }
}
