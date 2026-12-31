using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What the rooms of a station tell a person who walks (avatar.cpp 00784F60, 00786B60..00788730, 0078A200).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAvatarWalkTests
{
    private static EnbClientAvatarObject Make()
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        return new EnbClientAvatarObject(data, 0, 1, null);
    }

    private static EnbMatrix3D At(float x, float y = 0f, float z = 0f) => new() { M11 = 1f, M22 = 1f, M33 = 1f, M14 = x, M24 = y, M34 = z };

    private static float[] Way(EnbClientAvatarObject person)
    {
        List<float> way = [];
        for (var node = person.Way318.First; node != person.Way318.Head; node = node->Next) way.Add(node->Value.At[3]);
        Assert.Equal(person.Way318.Count, way.Count);
        return [.. way];
    }

    // The state, and what the body does: +0x208, +0x20C, +0x214.
    private static (int, int, int, int) State(EnbClientAvatarObject o) => (o.F2F8, o.F208, o.F20C, o.F214);

    [Fact]
    public void ForwardAndBackAreAnOrderOrOneMore()
    {
        var person = Make();
        void Moving()
        {
            (person.F2F8, person.F208, person.F20C, person.F214) = (0x700FF, 5, 1, 0);
        }

        Moving();
        person.WalkForward(true);
        Assert.Equal((0x700FF, 5, 1, 0), State(person));
        person.WalkForward(false);
        Assert.Equal((0xFD, 0, 2, 1), State(person));
        Moving();
        person.WalkBack(false);
        Assert.Equal((0xFE, 0, 2, 1), State(person));
        Moving();
        person.F2F8 = 0x70001;
        person.WalkBack(true);
        Assert.Equal((0x70003, 5, 1, 0), State(person));
        Moving();
        person.StopWalking();
        Assert.Equal((0xFC, 0, 2, 1), State(person));
        Moving();
        person.F20C = 2;        // it stands
        person.WalkForward(false);
        Assert.Equal((0xFD, 5, 2, 0), State(person));
        Moving();
        person.F308 = 7f;
        person.StopAll();
        Assert.Equal((0, 0, 2, 1), State(person));
        Assert.Equal(0f, person.F308);
        person.ReleaseRef();
    }

    [Fact]
    public void EachTurnAndEachLookHasItsBitAndItsPart()
    {
        var person = Make();
        void Is(Action act, int from, int to, float turn, float up, float aside)
        {
            (person.F2F8, person.F2FC, person.F300, person.F304) = (from, 1f, 1f, 1f);
            act();
            Assert.Equal((to, turn, up, aside), (person.F2F8, person.F2FC, person.F300, person.F304));
        }

        Is(() => person.TurnLeft(0.25f), 0x700FF, 0xF7, 0.25f, 1f, 1f);
        Is(() => person.TurnRight(0.25f), 0x700FF, 0xFB, 0.25f, 1f, 1f);
        Is(() => person.StopTurning(), 0x700FF, 0xF3, 1f, 1f, 1f);
        Is(() => person.LookDown(0.25f), 0x700FF, 0xDF, 1f, 0.25f, 1f);
        Is(() => person.LookUp(0.25f), 0x700FF, 0xEF, 1f, 0.25f, 1f);
        Is(() => person.StopLooking(), 0x700FF, 0xCF, 1f, 1f, 1f);
        Is(() => person.LookAsideDown(0.25f), 0x700FF, 0x7F, 1f, 1f, 0.25f);
        Is(() => person.LookAsideUp(0.25f), 0x700FF, 0xBF, 1f, 1f, 0.25f);
        Is(() => person.StopLookingAside(), 0x700FF, 0x3F, 1f, 1f, 1f);
        person.F2F5 = 0;
        Is(() => person.LookAsideDown(0.25f), 0x700FF, 0x700FF, 1f, 1f, 1f);
        Is(() => person.LookAsideUp(0.25f), 0x700FF, 0x700FF, 1f, 1f, 1f);
        person.ReleaseRef();
    }

    [Theory]
    [InlineData(1, true, 1, 0, 5, 1, 0)]       // it runs already
    [InlineData(0, true, 2, 0, 5, 1, 0)]       // it does not go forward
    [InlineData(0, true, 1, 0, 2, 0, 1)]
    [InlineData(1, false, 1, 0, 2, 0, 1)]
    [InlineData(0, true, 1, 3, 0, 2, 1)]       // it sits
    public void ToRunIsAnotherMovement(byte was, bool runs, int bits, int sits, int state, int stands, byte anew)
    {
        var person = Make();
        (person.F2F4, person.F2F8, person.F208, person.F20C, person.F214, person.F210) = (was, bits, 5, 1, 0, sits);
        person.SetRuns(runs);
        Assert.Equal((runs ? 1 : 0, bits, state, stands, anew), (person.F2F4, person.F2F8, person.F208, person.F20C, person.F214));
        person.ReleaseRef();
    }

    [Fact]
    public void WhereItWasIsWhereItIsLessItsStep()
    {
        var person = Make();
        for (int i = 0; i < 12; i++) person.F330[i] = i + 1;
        (person.F360, person.F364, person.F368) = (0.5f, 0.25f, 100f);
        var m = person.GetPlaceBefore();
        Assert.Equal([1f, 2f, 3f, 3.5f, 5f, 6f, 7f, 7.75f, 9f, 10f, 11f, -88f], new ReadOnlySpan<float>(&m, 12).ToArray());
        person.ReleaseRef();
    }

    [Fact]
    public void AWayHasItsPlacesOnTheHeapAndGivesThemBack()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = heap->GetUsedBlocks();
        var person = Make();
        uint made = heap->GetUsedBlocks();
        for (int i = 1; i <= 6; i++) person.AddToWay(At(i), false);
        Assert.Equal([1f, 2f, 3f, 4f, 5f, 6f], Way(person));
        Assert.Equal(made + 12, heap->GetUsedBlocks());
        person.AddToWay(At(7f), true);
        Assert.Equal([4f, 5f, 6f, 7f], Way(person));       // four at the most
        person.AddToWay(At(8f), true);
        Assert.Equal([5f, 6f, 7f, 8f], Way(person));
        person.GoTo(At(9f, 10f, 11f));
        Assert.Equal([9f], Way(person));
        Assert.Equal((1f, 10f, 11f), (person.Way318.First->Value.At[0], person.Way318.First->Value.At[7], person.Way318.First->Value.At[11]));

        // Without a second way only the lines go.
        person.QueueLine(1, "hello\0"u8, 0);
        person.TakeSecondWay();
        Assert.Equal((1, 0), (person.Way318.Count, person.F2A4.Count));
        for (int i = 20; i < 23; i++)
        {
            var place = person.Way324.Append();
            place->At = (float*)EnbRetailHeap.AllocateMemory(0x30);
            place->At[3] = i;
        }

        person.TakeSecondWay();
        Assert.Equal([20f, 21f, 22f], Way(person));
        Assert.Equal((0, made + 6), (person.Way324.Count, heap->GetUsedBlocks()));
        person.AddToWay(At(1f), false);
        EnbAllocations.None(100, () =>
        {
            person.GoTo(At(3f));
            person.AddToWay(At(4f), true);
        });
        person.ReleaseRef();
        Assert.Equal(before, heap->GetUsedBlocks());
    }

    /// <summary>Through its frame, with the installed files: told to go it goes, and it follows its way to the last place and stands there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void APersonWalksItsWayAndStandsAtItsEnd() => EnbCharacterViewTests.With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        var person = new EnbClientAvatarObject(view.People3B8[10]!.AvatarData, 1, 0, null);
        person.SetF204(1);
        void Frame()
        {
            rig.Pass(33);
            EnbWW3D.FrameCount++;
            person.AnimateFrame();
        }

        person.SetTransform(At(0f));
        person.SetRuns(false);
        person.StopAll();
        for (int i = 0; i < 40; i++) Frame();
        Assert.Equal((0f, 0f), (person.F330[3], person.F330[7]));
        person.WalkForward(false);
        for (int i = 0; i < 40; i++) Frame();
        float walked = person.F330[3];
        Assert.InRange(walked, 1f, 14f);        // 10 in a second at the most
        Assert.True(person.GetPlaceBefore().M14 < walked);
        person.SetRuns(true);
        for (int i = 0; i < 40; i++) Frame();
        Assert.True(person.F330[3] - walked > 1.5f * walked);
        person.StopWalking();
        for (int i = 0; i < 60; i++) Frame();
        float stands = person.F330[3];
        Frame();
        Assert.Equal((stands, 0f), (person.F330[3], person.F308));

        // Round a corner.
        person.SetRuns(false);
        person.AddToWay(At(stands + 30f), true);
        person.AddToWay(At(stands + 30f, 40f), true);
        int frames = 0;
        while (person.Way318.Count != 0 && frames < 3000)
        {
            Frame();
            frames++;
        }

        Assert.InRange(frames, 200, 2000);
        for (int i = 0; i < 60; i++) Frame();
        Assert.InRange(person.F330[3], stands + 25f, stands + 35f);
        Assert.InRange(person.F330[7], 36f, 44f);
        Assert.Equal((0, 0f), (person.F2F8 & 0xF, person.F308));

        // Quiet frames of one who goes make nothing.
        person.WalkForward(false);
        for (int i = 0; i < 60; i++) Frame();
        EnbAllocations.None(20, Frame);
        person.ReleaseRef();
        EnbCharacterViewTests.Drop(view);
    });
}
