namespace EnbNext.RetailRender.Tests;

/// <summary>The device seam has no member with a body, so an adapter that leaves a D3D8 call out does not build.</summary>
public sealed class EnbDX8SeamMemberTests
{
    [Theory]
    [InlineData(typeof(IEnbDX8Device))]
    [InlineData(typeof(IEnbDX8VertexBuffer))]
    [InlineData(typeof(IEnbDX8IndexBuffer))]
    [InlineData(typeof(IEnbDX8Surface))]
    [InlineData(typeof(IEnbDX8BaseTexture))]
    [InlineData(typeof(IEnbDX8Texture))]
    [InlineData(typeof(IEnbDX8CubeTexture))]
    public void Every_member_is_left_to_the_adapter(Type seam)
        => Assert.Empty(seam.GetMethods().Where(m => !m.IsAbstract).Select(m => m.Name));
}
