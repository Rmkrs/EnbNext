using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Class 8 SoundEffect (006EB850, vtable 00B000F0: 006E9360) over the source-object base, and the effect base's
/// vt+0x20 006E68E0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSoundEffectTests
{
    private const string Ini = "[EFFECT-92]\nEffectClass=SoundEffect\nDuration=1.5\n";

    [Fact]
    public void ClassEightBuildsTheSourceObjectFieldsWithTrackSource()
    {
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Ini);
        try
        {
            var e = Assert.IsType<EnbSoundEffect>(
                EnbEffectFactory.CreateEffectFromDefinition(92, 7, 0, 1000, null, 1f, [0f, 0f, 0f], 1f, -1, false));
            Assert.Equal((7u, 1500u), (e.Id, e.Duration));
            Assert.Equal(0x80u, e.Flags & 0x80u);
            Assert.Null(e.Source);
            Assert.Equal(EnbMatrix3D.Identity, e.SourceTransform);
            Assert.Equal(0, e.BoneNameChain.Count);
            Assert.Same(e, e.Slot10());
            Assert.Null(e.Slot14());
        }
        finally
        {
            EnbEffectFactory.FileFactory = null;
        }
    }

    [Fact]
    public void ThePositionIsTheSourceTranslationAndDeactivateDoesNothing()
    {
        var e = new EnbSoundEffect(null, 1, 0, 100, 0);
        var m = EnbMatrix3D.Identity;
        m.M14 = 1f;
        m.M24 = -2f;
        m.M34 = 3.5f;
        e.SourceTransform = m;
        // 006E9360: +0xA0, +0xB0, +0xC0.
        Assert.Equal(new Vector3(1f, -2f, 3.5f), e.GetPosition());
        // 006E68E0 is a bare RET.
        uint flags = e.Flags;
        e.Deactivate();
        Assert.Equal(flags, e.Flags);
    }
}
