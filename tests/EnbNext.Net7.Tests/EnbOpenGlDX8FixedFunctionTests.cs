using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

// Hand-worked Direct3D 8 fixed-function lighting values.
public sealed class EnbOpenGlDX8FixedFunctionTests
{
    private static EnbOpenGlDX8Lighting.State State(bool lighting = true, uint diffuseSource = 0, bool colorVertex = true,
        bool specular = false, Vector4 globalAmbient = default, EnbDX8Material material = default, bool hasColor1 = false,
        bool hasColor2 = false, bool localViewer = true, params EnbDX8Light[] lights)
    {
        var set = new EnbOpenGlDX8Lighting.LightSet();
        foreach (var light in lights) set.Add(light);
        return new(lighting, colorVertex, localViewer, false, specular, diffuseSource, 2, 0, 0, globalAmbient, material, set,
            new Vector3(0, 0, 10), hasColor1, hasColor2);
    }

    private static void Near(Vector4 expected, Vector4 actual)
    {
        Assert.Equal(expected.X, actual.X, 1e-5f);
        Assert.Equal(expected.Y, actual.Y, 1e-5f);
        Assert.Equal(expected.Z, actual.Z, 1e-5f);
        Assert.Equal(expected.W, actual.W, 1e-5f);
    }

    private static readonly EnbDX8Light Down = new()
    {
        Type = 3, Direction = new Vector3(0, 0, -1), Diffuse = Vector4.One, Ambient = new Vector4(0.5f, 0.5f, 0.5f, 1f), Specular = Vector4.One,
    };

    [Fact]
    public void UnlitTakesTheVertexColourOrWhite()
    {
        var colour = new Vector4(0.2f, 0.4f, 0.6f, 0.8f);
        var (d, s) = EnbOpenGlDX8Lighting.Evaluate(State(lighting: false, hasColor1: true), Vector3.Zero, Vector3.UnitZ, colour, Vector4.One);
        Assert.Equal(colour, d);
        Assert.Equal(Vector4.Zero, s);
        (d, _) = EnbOpenGlDX8Lighting.Evaluate(State(lighting: false), Vector3.Zero, Vector3.UnitZ, colour, Vector4.One);
        Assert.Equal(Vector4.One, d);
    }

    [Fact]
    public void LitDirectional()
    {
        // Ma * (Ga + La) + Md * (N.L) = 0.1 * (0.2 + 0.5) + (1, 0.5, 0.25) * 1 = (1.07 -> 1, 0.57, 0.32); alpha Md.a.
        var material = new EnbDX8Material { Diffuse = new Vector4(1f, 0.5f, 0.25f, 0.9f), Ambient = new Vector4(0.1f, 0.1f, 0.1f, 1f) };
        var (d, s) = EnbOpenGlDX8Lighting.Evaluate(State(globalAmbient: new Vector4(0.2f, 0.2f, 0.2f, 1f), material: material, lights: Down),
            Vector3.Zero, Vector3.UnitZ, Vector4.Zero, Vector4.Zero);
        Near(new Vector4(1f, 0.57f, 0.32f, 0.9f), d);
        Assert.Equal(Vector4.Zero, s);
    }

    [Fact]
    public void LitPointWithAttenuationAndRange()
    {
        // d = 3: 1 / (1 + 0.5 * 3 + 0.25 * 9) = 1 / 4.75.
        var light = new EnbDX8Light
        {
            Type = 1, Position = new Vector3(0, 0, 3), Diffuse = Vector4.One, Range = 10,
            Attenuation0 = 1, Attenuation1 = 0.5f, Attenuation2 = 0.25f,
        };
        var material = new EnbDX8Material { Diffuse = Vector4.One };
        var (d, _) = EnbOpenGlDX8Lighting.Evaluate(State(material: material, lights: light), Vector3.Zero, Vector3.UnitZ, Vector4.Zero, Vector4.Zero);
        Near(new Vector4(1f / 4.75f, 1f / 4.75f, 1f / 4.75f, 1f), d);
        light.Range = 2.5f;
        (d, _) = EnbOpenGlDX8Lighting.Evaluate(State(material: material, lights: light), Vector3.Zero, Vector3.UnitZ, Vector4.Zero, Vector4.Zero);
        Near(new Vector4(0, 0, 0, 1f), d);
    }

    [Fact]
    public void ColourSourceVertex()
    {
        var colour = new Vector4(0.5f, 0.25f, 1f, 0.5f);
        var light = Down with { Ambient = Vector4.Zero };
        var material = new EnbDX8Material { Diffuse = new Vector4(0.1f, 0.1f, 0.1f, 1f) };
        var (d, _) = EnbOpenGlDX8Lighting.Evaluate(State(diffuseSource: 1, material: material, hasColor1: true, lights: light),
            Vector3.Zero, Vector3.UnitZ, colour, Vector4.Zero);
        Near(colour, d);
        // COLORVERTEX off: the material, whatever the source says.
        (d, _) = EnbOpenGlDX8Lighting.Evaluate(State(diffuseSource: 1, colorVertex: false, material: material, hasColor1: true, lights: light),
            Vector3.Zero, Vector3.UnitZ, colour, Vector4.Zero);
        Near(new Vector4(0.1f, 0.1f, 0.1f, 1f), d);
    }

    [Fact]
    public void SpecularOnlyWithSpecularEnable()
    {
        // Camera on the normal, light along it: H = N, (N.H)^P = 1, specular = Ls * Ms.
        var material = new EnbDX8Material { Specular = new Vector4(0.5f, 0.5f, 0.5f, 1f), Power = 8 };
        var (_, s) = EnbOpenGlDX8Lighting.Evaluate(State(specular: true, material: material, lights: Down), Vector3.Zero, Vector3.UnitZ, Vector4.Zero, Vector4.Zero);
        Near(new Vector4(0.5f, 0.5f, 0.5f, 1f), s);
        (_, s) = EnbOpenGlDX8Lighting.Evaluate(State(material: material, lights: Down), Vector3.Zero, Vector3.UnitZ, Vector4.Zero, Vector4.Zero);
        Assert.Equal(Vector4.Zero, s);
        // Unlit: the FVF colour 2 passes through, for the stages may have it as an argument; whether it is added is said to the pixels (uPixel[5]).
        var colour2 = new Vector4(0.3f, 0.2f, 0.1f, 1f);
        (_, s) = EnbOpenGlDX8Lighting.Evaluate(State(lighting: false, hasColor2: true), Vector3.Zero, Vector3.UnitZ, Vector4.One, colour2);
        Assert.Equal(colour2, s);
        (_, s) = EnbOpenGlDX8Lighting.Evaluate(State(lighting: false, specular: true, hasColor2: true), Vector3.Zero, Vector3.UnitZ, Vector4.One, colour2);
        Assert.Equal(colour2, s);
    }

    [Fact]
    public void WithoutALocalViewerTheEyeLiesAgainstTheViewDirection()
    {
        // The camera turned 90 degrees about Y looks along world +X. A surface that faces it and a light from behind it: H = N = -X
        // and (N.H)^P = 1; with the other sign H has no direction at all.
        var view = Matrix4x4.CreateRotationY(-MathF.PI / 2);
        Matrix4x4.Invert(view, out var cameraWorld);
        var light = new EnbDX8Light { Type = 3, Direction = new Vector3(1, 0, 0), Specular = Vector4.One };
        var material = new EnbDX8Material { Specular = Vector4.One, Power = 50 };
        var state = State(specular: true, localViewer: false, material: material, lights: light)
            with { FarViewer = -new Vector3(cameraWorld.M31, cameraWorld.M32, cameraWorld.M33) };
        Assert.Equal(-1f, state.FarViewer.X, 1e-6f);
        var (_, s) = EnbOpenGlDX8Lighting.Evaluate(state, Vector3.Zero, -Vector3.UnitX, Vector4.Zero, Vector4.Zero);
        Near(Vector4.One, s);
        (_, s) = EnbOpenGlDX8Lighting.Evaluate(state with { FarViewer = -Vector3.UnitZ }, Vector3.Zero, -Vector3.UnitX, Vector4.Zero, Vector4.Zero);
        Assert.True(s.X < 1e-3f);
    }

    [Fact]
    public void ScaledNormalsUseInverseTranspose()
    {
        // World scale (2, 1, 1): the inverse transpose scales the normal (1, 1, 0)/sqrt 2 by (0.5, 1, 1); with
        // NORMALIZENORMALS off it stays that length, so a light along +X gives N.L = 0.5/sqrt 2.
        var normal = EnbOpenGlDX8Lighting.TransformNormal(Vector3.Normalize(new Vector3(1, 1, 0)), Matrix4x4.CreateScale(2, 1, 1));
        Assert.Equal(0.5f / MathF.Sqrt(2), normal.X, 1e-6f);
        Assert.Equal(1f / MathF.Sqrt(2), normal.Y, 1e-6f);
        var light = new EnbDX8Light { Type = 3, Direction = new Vector3(-1, 0, 0), Diffuse = Vector4.One };
        var (d, _) = EnbOpenGlDX8Lighting.Evaluate(State(material: new EnbDX8Material { Diffuse = Vector4.One }, lights: light),
            Vector3.Zero, normal, Vector4.Zero, Vector4.Zero);
        Near(new Vector4(0.5f / MathF.Sqrt(2), 0.5f / MathF.Sqrt(2), 0.5f / MathF.Sqrt(2), 1f), d);
    }

    [Fact]
    public void SpotConeAndPenumbra()
    {
        // Spot straight down from (0,0,5): inside theta -> 1; outside phi -> 0.
        var light = new EnbDX8Light
        {
            Type = 2, Position = new Vector3(0, 0, 5), Direction = new Vector3(0, 0, -1), Diffuse = Vector4.One, Range = 100,
            Attenuation0 = 1, Theta = 0.5f, Phi = 1f, Falloff = 1,
        };
        var material = new EnbDX8Material { Diffuse = Vector4.One };
        var (d, _) = EnbOpenGlDX8Lighting.Evaluate(State(material: material, lights: light), Vector3.Zero, Vector3.UnitZ, Vector4.Zero, Vector4.Zero);
        Near(Vector4.One, d);
        (d, _) = EnbOpenGlDX8Lighting.Evaluate(State(material: material, lights: light), new Vector3(10, 0, 0), Vector3.UnitZ, Vector4.Zero, Vector4.Zero);
        Near(new Vector4(0, 0, 0, 1), d);
    }

    [Fact]
    public void PackLaysOutTheUniforms()
    {
        var globals = new Vector4[EnbOpenGlDX8Lighting.GlobalVectors];
        var lights = new Vector4[EnbOpenGlDX8Lighting.MaxLights * EnbOpenGlDX8Lighting.LightVectors];
        Array.Fill(lights, new Vector4(9f)); // a light not there is 0, whatever the memory held
        EnbOpenGlDX8Lighting.Pack(State(material: new EnbDX8Material { Power = 4 }, lights: Down), globals, lights);
        Assert.Equal(new Vector4(1, 1, 1, 0), globals[0]);
        Assert.Equal(4f, globals[7].X);
        Assert.Equal(new Vector4(0, 0, 10, 1), globals[8]);
        Assert.Equal(new Vector4(0, 0, -1, 0), globals[9]);
        Assert.Equal(3f, lights[5].W);
        Assert.Equal(1f, lights[6].Z);
        Assert.Equal(0f, lights[13].Z);
    }
}
