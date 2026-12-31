using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Rendering;

/// <summary>A window's text elements in the order a build shows them, kept and written in place (00976320): one is made only when the window shows more than it ever has.</summary>
public sealed class EnbTextElements
{
    private readonly List<EnbInterfaceTextElement> _texts = [];
    private int _text;

    public void Begin() => _text = 0;

    /// <summary>The storage of the text element the next text image is shown in (made now if the window has never shown
    /// that many): a text is laid out into the element that shows it.</summary>
    public EnbModernTextSlot UpcomingText()
    {
        // Made ahead of its first text: it shows nothing until it is written.
        if (_text == _texts.Count) _texts.Add(new());
        return _texts[_text].TextStorage;
    }

    /// <summary>The next text element, written for this showing (a window that shows texts on their own takes them here).</summary>
    public EnbInterfaceTextElement NextText(EnbTextureImage texture, EnbUiRect bounds) => NextElement().Show(texture, bounds);

    /// <summary>The next text element as it is, for the window to write (<see cref="EnbInterfaceTextElement.Show"/>).</summary>
    public EnbInterfaceTextElement NextElement()
    {
        if (_text == _texts.Count) _texts.Add(new());
        return _texts[_text++];
    }
}
