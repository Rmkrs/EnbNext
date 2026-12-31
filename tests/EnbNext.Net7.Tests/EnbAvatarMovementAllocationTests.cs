using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>A person who begins another movement makes nothing on the GC heap, once the movement was played before: the name of the animation, of its tag and of the head are made on the stack, as retail makes them.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarMovementAllocationTests
{
    private static EnbClientAvatarObject Person(byte gender, sbyte personality, string? skeleton = null)
    {
        var data = new EnbClientAvatarData { Text = skeleton == null ? null : Encoding.Latin1.GetBytes(skeleton) };
        data.Bytes[0x18] = gender;
        data.Bytes[0x20] = (byte)personality;
        return new EnbClientAvatarObject(data, 0, 0, null);
    }

    [Theory]
    [InlineData(0, 2, null, 5, "AMDEFAULTSKEL.ABANIM02-05")]
    [InlineData(1, -3, null, 100, "AFDEFAULTSKEL.ABANIM-3-100")]
    [InlineData(0, -128, null, -5, "AMDEFAULTSKEL.ABANIM-128--5")]
    [InlineData(0, 0, "", 0, "AMDEFAULTSKEL.ABANIM00-00")]
    [InlineData(0, 10, "S\u00E9", int.MinValue, "S\u00E9.ABANIM10--2147483648")]
    [InlineData(1, 1, "NPC", int.MaxValue, "NPC.ABANIM01-2147483647")]
    public void TheNameOfAnAnimationIsAsPrintfMakesIt(byte gender, sbyte personality, string? skeleton, int number, string name)
    {
        var person = Person(gender, personality, skeleton);
        Span<char> buffer = stackalloc char[EnbClientAvatarObject.AnimNameSize + 1];
        buffer.Fill('#');
        Assert.Equal(name, person.BodyAnimName(number, buffer).ToString());
        Assert.Equal('#', buffer[^1]);
    }

    [Fact]
    public void ANameThatIsTooLongIsCut()
    {
        string skeleton = new('x', 0xFF - 1 - 8);
        var person = Person(0, 2, skeleton);
        Assert.Equal(skeleton + ".ABANIM0", person.BodyAnimName(5, new char[EnbClientAvatarObject.AnimNameSize]).ToString());
        person.AvatarData.Text = Encoding.Latin1.GetBytes(new string('y', 400));
        Assert.Equal(new string('y', 0xFE), person.BodyAnimName(5, new char[EnbClientAvatarObject.AnimNameSize]).ToString());
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AMovementThatWasPlayedBeforeMakesNothing() => EnbCharacterViewTests.With(rig =>
    {
        // Which movement comes next is chance: always the same one here, whatever ran before.
        var random = EnbGameRandom.Bdbb84;
        EnbGameRandom.Bdbb84 = new EnbRandomClass(4);
        var view = new EnbCharacterView(null, 1);
        view.SetModel(1, "FE01C");
        view.SetModel(3, "comp00a");
        view.SetModel(4, "FE_NAR_AGG");
        view.ShowNarrator();
        view.ShowPair(1, 2);
        view.ShowPerson(view.Looks88, true);
        void Frame(uint time)
        {
            rig.Pass(time);
            view.Render(true);
        }
        for (int i = 0; i < 300; i++) Frame(50);
        EnbClientAvatarObject[] people = [view.Narrator198!, view.Pair1A4[0]!, view.Pair1A4[1]!, view.Person194!];
        // Each movement there is to pick, once.
        foreach (var person in people) for (int i = 0; i < 300; i++) person.PickIdleAnimation();
        // And each there is by its tag: an animation that is read for the first time makes some 2 KB (its names and the objects of the file).
        string[] tags = ["sit_breathe", "stand_still", "breathe1", "breathe2", "breathe3", "breathe4", "bored", "bored1", "bored2", "bored3", "bored4"];
        foreach (string tag in tags)
        {
            byte[] name = Encoding.ASCII.GetBytes(tag + "\0");
            foreach (var person in people) if (person.Nlp!.Personality!.FindBanim(name) >= 0) person.PlayAnimation(name, 1f, 0);
            for (int i = 0; i < 20; i++) Frame(50);
        }
        // One of these people has a tag whose animation is not installed, which is reported each time; the list of this test would make a text of it.
        var report = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = static (_, _, _, _, _, _) => { };
        try
        {
            Measure();
        }
        finally { EnbRetailReport.DiagnosticManager = report; }
        EnbCharacterViewTests.Drop(view);
        EnbGameRandom.Bdbb84 = random;

        void Measure()
        {
            foreach (var person in people)
            {
                EnbAllocations.None(200, person.PickIdleAnimation);
                EnbAllocations.None(50, () => person.PlayAnimation("breathe1\0"u8, 1f, 0));
            }
            // And in the frames, whoever begins or ends whatever: not one byte, but in a frame in which a texture comes late (its few objects).
            int began = 0;
            var first = new object?[people.Length];
            for (int i = 0; i < 6000; i++)
            {
                for (int k = 0; k < first.Length; k++) first[k] = people[k].FC0[0];
                int made = EnbNativeBlock.MadeByThread;
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                Frame(33);
                bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
                made = EnbNativeBlock.MadeByThread - made;
                for (int k = 0; k < first.Length; k++) if (!ReferenceEquals(first[k], people[k].FC0[0])) began++;
                if (made == 0) Assert.True(bytes == 0, $"frame {i}: {bytes} bytes");
            }
            Assert.True(began > 10, began + " movements began");
        }
    });
}
