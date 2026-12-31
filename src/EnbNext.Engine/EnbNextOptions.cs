using System.Numerics;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>Not in the original client: its options; the client's menu of the options has the buttons to their pages then.</summary>
    internal EnbNextOptions? OwnOptions { get; set; }
}

/// <summary>Not in the original client: what the player can choose of Next's own in the options: for all his characters, and the route planner, the autopilot and the multiboxing for the one who plays.</summary>
internal sealed record EnbNextChoices(EnbQualityOfLifeOptions Quality, EnbDiscordPresenceOptions Discord, EnbMultiboxOptions Multibox, bool RoutePlanner, bool AutoPilot);

/// <summary>Who keeps them: the host, in Next's files.</summary>
internal interface IEnbNextChoicesKeeper
{
    /// <summary>As they are kept now; <see cref="EnbNextChoices.Quality"/> is the same object while nothing of it is another.</summary>
    EnbNextChoices Kept { get; }
    /// <summary>The player has chosen: only what is another than before is written, and who lives by it hears of it.</summary>
    void Keep(EnbNextChoices now);
}

/// <summary>Not in the original client: the options as they hold now. While a page is open the quality of life options hold as they stand there; only "Ok" keeps them.</summary>
internal sealed class EnbNextOptions(IEnbNextChoicesKeeper keeper)
{
    private EnbQualityOfLifeOptions? _shown;

    public EnbNextChoices Kept => keeper.Kept;
    public EnbQualityOfLifeOptions Now => _shown ?? keeper.Kept.Quality;

    /// <summary>They hold without being kept; null: as they are kept.</summary>
    public void Show(EnbQualityOfLifeOptions? options) => _shown = options;

    public void Keep(EnbNextChoices now)
    {
        keeper.Keep(now);
        _shown = null;
    }
}

/// <summary>Not in the original client: more parts on a window of retail's model, made of those it has. The places are in the units of the model, to the right and up.</summary>
internal static unsafe class EnbOwnParts
{
    public static EnbAABoxClass BoxOf(EnbRenderObjClass model, string part)
    {
        if (model.GetSubObjectByName(part) is not { } its) throw new InvalidDataException($"The model of the window has no part \"{part}\".");
        var box = its.GetBoundingBox();
        its.ReleaseRef();
        return box;
    }

    public static float Left(in EnbAABoxClass box) => box.Center.X - box.Extent.X;
    public static float Right(in EnbAABoxClass box) => box.Center.X + box.Extent.X;
    public static float Top(in EnbAABoxClass box) => box.Center.Y + box.Extent.Y;
    public static float Bottom(in EnbAABoxClass box) => box.Center.Y - box.Extent.Y;

    /// <summary>A bone, with the part and the text on it, somewhere else.</summary>
    public static void Move(EnbRenderObjClass model, string bone, float x, float y) => Control(model, bone, 1f, 1f, x, y);

    /// <summary>The part becomes so much higher at its lower edge.</summary>
    public static void Lengthen(EnbRenderObjClass model, string part, float by)
    {
        var box = BoxOf(model, part);
        float high = 2 * box.Extent.Y, scale = (high + by) / high;
        Control(model, part, 1f, scale, 0f, (Top(box) - model.GetBoneTransform(model.GetBoneIndex(part)).M24) * (1f - scale));
    }

    /// <summary>The part becomes so much wider at its right edge.</summary>
    public static void Widen(EnbRenderObjClass model, string part, float by)
    {
        Control(model, part, 1f, 1f, 0f, 0f); // as it was made
        if (by == 0f) return;
        var box = BoxOf(model, part);
        float wide = 2 * box.Extent.X, scale = (wide + by) / wide;
        Control(model, part, scale, 1f, (Left(box) - model.GetBoneTransform(model.GetBoneIndex(part)).M14) * (1f - scale), 0f);
    }

    /// <summary>The part becomes so much shorter at its left edge, and goes up or down.</summary>
    public static void Shorten(EnbRenderObjClass model, string part, float by, float y)
    {
        var box = BoxOf(model, part);
        float wide = 2 * box.Extent.X, scale = (wide - by) / wide;
        Control(model, part, scale, 1f, (Right(box) - model.GetBoneTransform(model.GetBoneIndex(part)).M14) * (1f - scale), y);
    }

    private static void Control(EnbRenderObjClass model, string bone, float wide, float high, float x, float y)
    {
        var place = EnbMatrix3D.Identity;
        (place.M11, place.M22, place.M14, place.M24) = (wide, high, x, y);
        int index = model.GetBoneIndex(bone);
        model.CaptureBone(index);
        model.ControlBone(index, in place, true);
        model.UpdateSubObjectTransforms();
    }

    /// <summary>A copy of a part as it stands now, so far beside it; counted, and not yet in a scene.</summary>
    public static EnbRenderObjClass Copy(EnbRenderObjClass model, string part, float x, float y)
    {
        var like = model.GetSubObjectByName(part)!;
        var copy = like.Clone();
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(copy, false);
        like.ValidateTransform();
        var place = like.Transform;
        place.M14 += x;
        place.M24 += y;
        copy.SetTransform(in place);
        copy.SetHidden(false);
        like.ReleaseRef();
        return copy;
    }

    /// <summary>What it is made of is drawn at that level, from here on for it alone: a model's level is that of all that show it.</summary>
    public static void SetLevel(EnbRenderObjClass part, int level)
    {
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
        ToAll(part, level);

        static void ToAll(EnbRenderObjClass part, int level)
        {
            part.SetStaticSortLevel(level);
            for (int i = 0; i < part.GetNumSubObjects(); i++)
            {
                if (part.GetSubObject(i) is not { } its) continue;
                ToAll(its, level);
                its.ReleaseRef();
            }
        }
    }

    /// <summary>A copy of a part with its middle there, so large; counted, and not yet in a scene.</summary>
    public static EnbRenderObjClass CopyTo(EnbRenderObjClass model, string part, float x, float y, float wide, float high)
    {
        var copy = Copy(model, part, 0f, 0f);
        Place(model, part, copy, x, y, wide, high);
        return copy;
    }

    /// <summary>Such a copy somewhere else, or of another size.</summary>
    public static void Place(EnbRenderObjClass model, string part, EnbRenderObjClass copy, float x, float y, float wide, float high)
    {
        var like = model.GetSubObjectByName(part)!;
        like.ValidateTransform();
        var place = like.Transform;
        like.ReleaseRef();
        var box = BoxOf(model, part);
        float across = wide / (2 * box.Extent.X), up = high / (2 * box.Extent.Y);
        (place.M11, place.M22) = (place.M11 * across, place.M22 * up);
        (place.M14, place.M24) = (x + (place.M14 - box.Center.X) * across, y + (place.M24 - box.Center.Y) * up);
        copy.SetTransform(in place);
    }

    /// <summary>The text says that, in the middle there, and as small as it must be to have room.</summary>
    public static void Say(EnbInterfaceTextElementRenderObj word, string text, float x, float y, float room, Vector3? colour = null)
    {
        if (word.HasEffects) Array.Clear(word.Effects); // those of a button's text bring its size back
        if (colour is { } its) word.Colour4A4 = word.Colour494 = new(its, word.Colour494.W);
        var named = Named(text);
        var has = word.Text.Bytes;
        if (has.Length < named.Length || !has[..named.Length].SequenceEqual(named))
        {
            word.SetTextScale(1f);
            word.SetTextWidgetText(named, 0);
            var box = default(EnbAABoxClass);
            word.GetObjectBox(ref box);
            if (2 * box.Extent.X > room) word.SetTextScale(room / (2 * box.Extent.X));
        }

        Put(word, x, y, true);
    }

    /// <summary>A text in the style of one the model has; another colour: that of the style of this name. Counted, and not yet in a scene.</summary>
    public static EnbInterfaceTextElementRenderObj Word(EnbRenderObjClass model, ReadOnlySpan<byte> like, ReadOnlySpan<byte> colour, string text)
    {
        var texts = EnbAttachedTexts.Instance!;
        var style = new EnbTextStyle();
        style.CopyFrom(texts.Get(like, model).Style);
        if (!colour.IsEmpty) style.ColourNames[0].AssignCString(texts.Get(colour, model).Style.ColourNames[0].Bytes);
        style.String08.AssignCString(Named(text));
        return new EnbInterfaceTextElementRenderObj(style, null, null);
    }

    public static byte[] Named(string text) => System.Text.Encoding.Latin1.GetBytes(text + "\0");

    /// <summary>Its left edge there (or its middle), and its middle at that height.</summary>
    public static void Put(EnbInterfaceTextElementRenderObj word, float x, float y, bool middle = false)
    {
        var box = default(EnbAABoxClass);
        word.GetObjectBox(ref box);
        // The box is that of the text in its own size.
        x -= word.Field2F4 * (middle ? box.Center.X : box.Center.X - box.Extent.X);
        y -= word.Field2F4 * box.Center.Y;
        EnbPixelGrid.Snap(ref x, ref y);
        word.SetPosition(new(x, y, 0f));
    }
}
