using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>LandClass's Cast_Ray 0046C680 / 004647C0 and Cast_AABox 0046C6B0 / 00465030. A field of 4 x 4 samples, 10 apart,
/// whose sample 2 lies on the origin; the expected values by hand.</summary>
public sealed class EnbLandCastTests
{
    private static EnbLandHeightField Field(ushort everywhere, bool wrapping = false)
    {
        var heights = new ushort[16];
        Array.Fill(heights, everywhere);
        return new EnbLandHeightField
        {
            Heights = heights, ScaleX = 10f, ScaleY = 10f, ScaleZ = 1f, Size = 4, Count = 16, Mask = 3, LastIndex = 15, Shift = 2, Half = 2,
            Wrapping = wrapping,
        };
    }

    private static EnbRayCollisionTest Ray(Vector3 from, Vector3 to)
    {
        var delta = to - from;
        float length = delta.Length();
        return new EnbRayCollisionTest
        {
            CollisionType = 1, Result = new EnbCastResultStruct { Fraction = 1f },
            Ray = new EnbLineSegClass { P0 = from, P1 = to, Delta = delta, Direction = delta / length, Length = length },
        };
    }

    // The reciprocal root 00447C40 is an approximation, so the length is not exactly 1.
    private static void Up(Vector3 normal) => Assert.True(Vector3.Distance(Vector3.UnitZ, normal) < 1e-6f, normal.ToString());

    [Theory]
    [InlineData(5, 3)]    // the lower triangle of the cell
    [InlineData(3, 5)]    // the upper one
    [InlineData(-20, 3)]  // the border cells of the field
    [InlineData(5, -20)]
    public void A_ray_straight_down_stops_on_the_ground(float x, float y)
    {
        var test = Ray(new Vector3(x, y, 20), new Vector3(x, y, -10));
        Assert.True(Field(5).CastRay(ref test));
        Assert.Equal((0.5f, false), (test.Result.Fraction, test.Result.StartBad));
        Up(test.Result.Normal);
        Assert.Null(test.CollidedRenderObj);

        test = Ray(new Vector3(x, y, 20), new Vector3(x, y, 6));
        Assert.False(Field(5).CastRay(ref test)); // ends above it
        Assert.Equal(1f, test.Result.Fraction);
    }

    [Fact]
    public void A_start_under_the_ground_is_bad()
    {
        var test = Ray(new Vector3(5, 3, 4), new Vector3(5, 3, -10));
        Assert.False(Field(5).CastRay(ref test));
        Assert.True(test.Result.StartBad);
        test = Ray(new Vector3(5, 3, 5), new Vector3(5, 3, -5));
        Assert.True(Field(5).CastRay(ref test)); // on it is not under it
        Assert.Equal(0f, test.Result.Fraction);
    }

    [Theory]
    [InlineData(15, 3)]
    [InlineData(3, 15)]
    [InlineData(-25, 3)]
    [InlineData(3, -25)]
    public void Beside_the_field_there_is_ground_only_when_it_wraps(float x, float y)
    {
        var test = Ray(new Vector3(x, y, 20), new Vector3(x, y, -10));
        Assert.False(Field(5).CastRay(ref test));
        test = Ray(new Vector3(x, y, 20), new Vector3(x, y, -10));
        Assert.True(Field(5, wrapping: true).CastRay(ref test));
        Assert.Equal(0.5f, test.Result.Fraction);
    }

    [Fact]
    public void A_ray_from_outside_enters_the_field_at_its_border()
    {
        // From x = 40 down to the ground at x = 0; the field ends at x = 10, where the ray is 10 above the ground.
        var test = Ray(new Vector3(40, 3, 45), new Vector3(-40, 3, -35));
        Assert.True(Field(5).CastRay(ref test));
        Assert.Equal(0.5f, test.Result.Fraction, 5);
        // It meets the height of the ground at x = 30 and is below it where the field begins.
        test = Ray(new Vector3(40, 3, 15), new Vector3(-40, 3, -65));
        Assert.False(Field(5).CastRay(ref test));
        // As in retail the walk begins with the cell of the entry point, and floor(3.0) is the one behind the upper border, with the
        // samples of the other side: ground at x = 15, which a ray from above does not find there.
        test = Ray(new Vector3(40, 3, 30), new Vector3(-40, 3, -50));
        Assert.True(Field(5).CastRay(ref test));
        Assert.Equal(25 / 80f, test.Result.Fraction, 5);
        // Away from the field, and one that ends before it.
        test = Ray(new Vector3(40, 3, 45), new Vector3(80, 3, 0));
        Assert.False(Field(5).CastRay(ref test));
        test = Ray(new Vector3(40, 3, 45), new Vector3(12, 3, 0));
        Assert.False(Field(5).CastRay(ref test));
    }

    // One sample of 25 at the origin; level rays at z = 10 meet its slopes.
    [Theory]
    [InlineData(-15, 1, 9, 1, 10 / 24f)]   // the slope 2.5 * (x + 10 - y): x = -5
    [InlineData(9, 1, -15, 1, 3 / 24f)]    // 25 - 2.5 * x: x = 6
    [InlineData(1, -15, 1, 9, 10 / 24f)]
    [InlineData(1, 9, 1, -15, 3 / 24f)]
    public void A_level_ray_walks_the_cells_to_the_first_slope(float x0, float y0, float x1, float y1, float fraction)
    {
        var field = Field(0);
        field.Heights[2 * 4 + 2] = 25;
        var test = Ray(new Vector3(x0, y0, 10), new Vector3(x1, y1, 10));
        Assert.True(field.CastRay(ref test));
        Assert.Equal(fraction, test.Result.Fraction, 5);
        Assert.Equal(1f, test.Result.Normal.Length(), 5);
        if (x0 == -15 && y0 == 1)
            Assert.True(Vector3.Distance(new Vector3(-2.5f, 2.5f, 1) / MathF.Sqrt(13.5f), test.Result.Normal) < 1e-5f);
        test = Ray(new Vector3(x0, y0, 26), new Vector3(x1, y1, 26));
        Assert.False(field.CastRay(ref test)); // over the top
    }

    [Fact]
    public void A_slanting_ray_goes_through_every_cell_on_its_way()
    {
        // From cell (0, 0) to cell (2, 1): the peak's slope in cell (1, 1) is in its way, reached over (1, 0).
        var field = Field(0);
        field.Heights[2 * 4 + 2] = 25;
        var test = Ray(new Vector3(-18, -12, 10), new Vector3(9, 1, 10));
        Assert.True(field.CastRay(ref test));
        var at = test.Ray.P0 + test.Ray.Delta * test.Result.Fraction;
        Assert.Equal(10f, field.HeightAt(at.X, at.Y), 3);
    }

    [Fact]
    public void A_ray_that_is_longer_along_x_crosses_the_columns_first()
    {
        // From cell (0, 0) to cell (2, 0), seven times as far along x as along y: the slope below the sample (3, 0) is only in the last.
        var field = Field(0);
        field.Heights[3] = 100;
        var test = Ray(new Vector3(-19, -19, 10), new Vector3(9, -15, 10));
        Assert.True(field.CastRay(ref test));
        var at = test.Ray.P0 + test.Ray.Delta * test.Result.Fraction;
        Assert.InRange(at.X, 0f, 9f);
        Assert.Equal(10f, field.HeightAt(at.X, at.Y), 3);
    }

    [Fact]
    public void A_ray_down_the_rows_steps_down()
    {
        // The slope of the sample (2, 1) begins at y = 0, one row below the cell of the start.
        var field = Field(0);
        field.Heights[1 * 4 + 2] = 25;
        var test = Ray(new Vector3(1, 9, 10), new Vector3(1, -15, 10));
        Assert.True(field.CastRay(ref test));
        var at = test.Ray.P0 + test.Ray.Delta * test.Result.Fraction;
        Assert.InRange(at.Y, -10f, 0f);
        Assert.Equal(10f, field.HeightAt(at.X, at.Y), 3);
    }

    [Fact]
    public void A_ray_that_has_left_the_field_finds_no_ground()
    {
        // It begins beside the field and goes away from it, over cells that hold the samples of the other side.
        var test = Ray(new Vector3(15, 3, 6), new Vector3(25, 3, -10));
        Assert.False(Field(5).CastRay(ref test));
        Assert.Equal((1f, false), (test.Result.Fraction, test.Result.StartBad));
        Assert.True(Field(5, wrapping: true).CastRay(ref test));
        // In on the left at a quarter of the way, out on the right (x = 10) 5 above the ground, which it would meet at x = 20.
        test = Ray(new Vector3(-40, 3, 30), new Vector3(40, 3, -10));
        Assert.False(Field(0).CastRay(ref test));
        Assert.True(Field(0, wrapping: true).CastRay(ref test));
        Assert.Equal(0.75f, test.Result.Fraction, 5);
    }

    private static EnbAABoxCollisionTest Box(Vector3 centre, Vector3 move) => new()
    {
        Box = new EnbAABoxClass { Center = centre, Extent = Vector3.One }, Move = move,
        SweepMin = Vector3.Min(centre, centre + move) - Vector3.One, SweepMax = Vector3.Max(centre, centre + move) + Vector3.One,
        Result = new EnbCastResultStruct { Fraction = 1f }, CollisionType = 1,
    };

    [Fact]
    public void A_box_stops_with_its_underside_on_the_ground()
    {
        var test = Box(new Vector3(5, 3, 21), new Vector3(0, 0, -30));
        Assert.True(Field(5).CastAABox(ref test));
        Assert.Equal(0.5f, test.Result.Fraction, 5); // 15 of 30
        Up(test.Result.Normal);
        // The box finds the ground beside the field: only the ray asks whether it wraps.
        test = Box(new Vector3(35, 3, 21), new Vector3(0, 0, -30));
        Assert.True(Field(5).CastAABox(ref test));
        test = Box(new Vector3(5, 3, 21), new Vector3(0, 0, -5));
        Assert.False(Field(5).CastAABox(ref test));
        // The nearest of all cells counts, not the first.
        var field = Field(5);
        field.Heights[2 * 4 + 3] = 11;
        test = Box(new Vector3(9.5f, 1, 21), new Vector3(0, 0, -30));
        Assert.True(field.CastAABox(ref test));
        Assert.Equal(0.3f, test.Result.Fraction, 5); // the peak of 11 at (10, 0) lies under the box: 9 of 30
    }

    [Fact]
    public void The_land_asks_its_height_field()
    {
        var land = new EnbLandClass { HeightField = Field(5) };
        var ray = Ray(new Vector3(5, 3, 20), new Vector3(5, 3, -10)) with { CollisionType = 0 };
        Assert.True(land.CastRay(ref ray));
        Assert.Null(ray.CollidedRenderObj);
        var box = Box(new Vector3(5, 3, 21), new Vector3(0, 0, -30)) with { CollisionType = 0 };
        Assert.True(land.CastAABox(ref box));
        Assert.Equal((0.5f, 0.5f), (ray.Result.Fraction, MathF.Round(box.Result.Fraction, 5)));
    }
}
