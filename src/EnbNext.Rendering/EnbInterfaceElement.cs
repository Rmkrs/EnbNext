using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Rendering;

/// <summary>
/// An interface element (00976320): in retail a render object (default constructor 00941880, copy constructor
/// 00941970, size 0x8C: +0x18 bits, +0x1C transform, +0x7C scene, +0x80 container) with its own quad model at +0x8C
/// (009750B0(this, 2, 4): 2 triangles, 4 vertices). That base comes with the retail renderer; the old
/// world render object is not it. It is made once, when its window is built,
/// and its owner writes its values into it when they change (006D88F0 writes the screen bounds +0x430..+0x43C);
/// nothing about it is rebuilt per frame. Every write that changes a value counts in <see cref="Revision"/>, as the
/// element's own flag marks it changed for its draw.
/// </summary>
public abstract class EnbInterfaceElement
{
    private long _changes;
    /// <summary>Writes a value; a change counts.</summary>
    protected bool Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value; _changes++;
        return true;
    }
    /// <summary>Writes an object the element shows; another object (not an equal one) counts as a change.</summary>
    protected bool SetObject<T>(ref T field, T value) where T : class?
    {
        if (ReferenceEquals(field, value)) return false;
        field = value; _changes++;
        return true;
    }

    private EnbUiRect _bounds;
    /// <summary>+0x430..+0x43C: the element's screen bounds (006D88F0).</summary>
    public EnbUiRect Bounds { get => _bounds; set => Set(ref _bounds, value); }
    private object? _gadgetOwner;
    /// <summary>The input gadget the element belongs to: its flash and hover follow the gadget across layout changes.</summary>
    public virtual object? GadgetOwner { get => _gadgetOwner; set => SetObject(ref _gadgetOwner, value); }
}

/// <summary>
/// A text element (006D47C0, derived from the interface element): its text texture (+0xC of its text part, written in
/// place by 006D8DC0), place and look. Its owner makes it with its window and writes it when what it shows changes;
/// <see cref="Show"/> writes a new picture, place and colour at once and gives the rest their first values.
/// </summary>
public sealed class EnbInterfaceTextElement : EnbInterfaceElement
{
    /// <summary>An element made with its window, showing nothing until it is first written.</summary>
    public EnbInterfaceTextElement() { }
    /// <summary>An element made showing <paramref name="texture"/> at <paramref name="bounds"/>.</summary>
    public EnbInterfaceTextElement(EnbTextureImage texture, EnbUiRect bounds) { _texture = texture; Bounds = bounds; }

    private EnbTextureImage? _texture;
    private EnbUiRect? _clip;
    private EnbTextureImage? _highlight;
    private float _opacity = 1, _brightness = 1, _verticalScale = 1;
    private EnbRgb? _fill;
    /// <summary>The texture the element shows (its text texture, or a picture).</summary>
    public EnbTextureImage Texture { get => _texture!; set => SetObject(ref _texture, value); }
    /// <summary>The element shows a texture (an element made with its window shows none until it is written).</summary>
    public bool Shows => _texture is not null;
    public EnbUiRect? Clip { get => _clip; set => Set(ref _clip, value); }
    public EnbTextureImage? Highlight { get => _highlight; set => SetObject(ref _highlight, value); }
    /// <summary>The element's opacity (a blinking message fades).</summary>
    public float Opacity { get => _opacity; set => Set(ref _opacity, value); }
    public float Brightness { get => _brightness; set => Set(ref _brightness, value); }
    public float VerticalScale { get => _verticalScale; set => Set(ref _verticalScale, value); }
    /// <summary>The element's colour (+0xB8..): a glyph text is drawn in it in place of the colour its glyphs were laid
    /// out in, a flat element is the white texel in it, a tinted picture is drawn in its tint.</summary>
    public EnbRgb? Fill { get => _fill; set => Set(ref _fill, value); }

    private EnbModernTextSlot? _textStorage;
    /// <summary>The text the element shows, kept in the element (006D8DC0): a text laid out into it again unchanged is
    /// not laid out.</summary>
    public EnbModernTextSlot TextStorage => _textStorage ??= new();

    /// <summary>Writes the element for what it shows now, in one write: its picture and place, and its colour, fade,
    /// clip and the rest as given (a value not given is the one a new element has).</summary>
    public EnbInterfaceTextElement Show(EnbTextureImage texture, EnbUiRect bounds, EnbRgb? fill = null, float opacity = 1,
        EnbUiRect? clip = null, float brightness = 1, float verticalScale = 1, EnbTextureImage? highlight = null, object? owner = null)
    {
        Texture = texture; Bounds = bounds; Clip = clip; Highlight = highlight; GadgetOwner = owner;
        Opacity = opacity; Brightness = brightness; VerticalScale = verticalScale; Fill = fill;
        return this;
    }
}
