using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewSceneSetTests
{
    private sealed class GameObject(EnbRenderObjClass? r, byte type) : IEnbMainViewGameObject
    {
        public System.Numerics.Vector3 GetPosition() => default;
        public float GetDistanceRadius() => 0f;
        public uint ObjectId => 0;
        public EnbRenderObjClass? RenderObject { get; } = r;
        public byte ObjectType { get; } = type;
    }

    [Fact]
    public void SceneSetBuildsTheScenesLightsAndInstallsTheHandler()
    {
        var view = new EnbMainView();
        view.InitializeRenderResources(EnbMainViewOptionsApplyTests.Dx8(), noProjectors: true, 0, new EnbTestMainViewOptions());
        try
        {
            Assert.NotNull(view.GameScene);
            Assert.Null(view.GameScene!.ProjectorManager);
            Assert.False(view.Scene110!.GetFogEnable());
            Assert.False(view.Scene114!.GetFogEnable());
            Assert.False(view.GameScene.GetFogEnable());
            Assert.False(view.Scene118!.GetFogEnable());
            Assert.Same(view.DazzleVisibility, EnbDazzleRenderObjClass.VisibilityHandler);
            for (int i = 0; i < 4; i++)
            {
                Assert.Equal(Vector3.Zero, view.Lights144[i]!.Ambient);
                Assert.Equal(Vector3.Zero, view.Lights154[i]!.Diffuse);
                Assert.Equal(Vector3.Zero, view.Lights154[i]!.Specular);
            }
            Assert.Equal(1, EnbClientDazzleVisibility.InstanceCount);
            Assert.Equal(16, EnbClientDazzleVisibility.SamplePoints!.Length);
        }
        finally { view.ReleaseRenderResources(); }
        Assert.Same(EnbDazzleVisibilityClass.Default, EnbDazzleRenderObjClass.VisibilityHandler);
        Assert.Null(EnbClientDazzleVisibility.SamplePoints);
        Assert.Equal(0, EnbClientDazzleVisibility.InstanceCount);
    }

    [Fact]
    public void ProjectorsAreBuiltWithoutTheSwitch()
    {
        var view = new EnbMainView();
        view.InitializeRenderResources(EnbMainViewOptionsApplyTests.Dx8(), noProjectors: false, 0, new EnbTestMainViewOptions());
        try { Assert.NotNull(view.GameScene!.ProjectorManager); }
        finally { view.ReleaseRenderResources(); }
    }

    [Fact]
    public void SamplePointsAreTheHaltonSphere()
    {
        var h = new EnbClientDazzleVisibility(null);
        try
        {
            Vector3[] p = EnbClientDazzleVisibility.SamplePoints!;
            Assert.Equal(new Vector3(0f, 0f, 1f), p[0]);
            // index 1: (u, v) = (0.5, 1/3): s = sqrt(2/3 * 1/3), a = pi.
            float v = 1f / 3f;
            float s = MathF.Sqrt((1f - v) * v);
            Assert.Equal(1f - (v + v), p[1].Z);
            Assert.Equal((float)Math.Cos(0.5f * 6.2831855f) * (s + s), p[1].X);
            foreach (var q in p) Assert.InRange(q.Length(), 0.9999f, 1.0001f);
        }
        finally { h.Destruct(); }
    }

    [Fact]
    public void HaltonRadicalInverse()
    {
        var seq = new EnbHaltonSequence(2);
        Span<float> uv = stackalloc float[2];
        float[] us = new float[5], vs = new float[5];
        for (int i = 0; i < 5; i++) { seq.Next(uv); us[i] = uv[0]; vs[i] = uv[1]; }
        Assert.Equal([0f, 0.5f, 0.25f, 0.75f, 0.125f], us);
        Assert.Equal(1f / 3f, vs[1]);
        Assert.Equal((1f / 3f) / 3f, vs[3]);
    }

    [Fact]
    public void GameObjectsReachTheWorldSceneExceptTypes1CAnd1D()
    {
        var view = new EnbMainView();
        view.InitializeRenderResources(EnbMainViewOptionsApplyTests.Dx8(), noProjectors: true, 0, new EnbTestMainViewOptions());
        try
        {
            var light = new EnbLightClass(0);
            var obj = new GameObject(light, 0x03);
            view.AddGameObject(obj);
            Assert.Same(view.GameScene, light.GetScene());
            Assert.Same(obj, light.GetUserData());
            Assert.Equal(EnbMatrix3D.Identity.M11, light.Transform.M11);

            var kept = new EnbLightClass(0);
            view.AddGameObject(new GameObject(kept, 0x1D));
            Assert.Null(kept.GetScene());

            view.RemoveGameObject(obj);
            Assert.Null(light.GetScene());
            view.AddGameObject(null);
            view.RemoveGameObject(null);
        }
        finally { view.ReleaseRenderResources(); }
    }
}
