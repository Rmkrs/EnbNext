using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Presentation;
using Xunit;

namespace EnbNext.Net7.Tests;

public sealed class EnbModernTooltipWrapTests
{
    private sealed class Widths : IEnbModernTextRenderer
    {
        public float Measure(string text, float pixelSize) { float w = 0; foreach (char c in text) w += c == 'W' ? pixelSize : c == ' ' ? pixelSize * .3f : pixelSize * .5f; return w; }
        public EnbTextureImage? Render(EnbNext.Rendering.EnbModernTextSlot slot, ReadOnlySpan<char> text, float pixelSize, EnbRgb color) => null;
        public float Padding(float pixelSize) => 0;
        public float InkCenterOffset(string text, float pixelSize) => 0;
    }

    // The wrap as it was written with strings: every candidate run made and measured as a string.
    private static List<string> StringWrap(IEnbModernTextRenderer renderer, string text, float px, double scale, double width)
    {
        var lines = new List<string>();
        foreach (string paragraph in text.Replace("\r", "", StringComparison.Ordinal).Replace("\\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            string current = "";
            foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = current.Length == 0 ? word : current + " " + word;
                if (current.Length > 0 && renderer.Measure(candidate, px) / scale > width) { lines.Add(current); current = word; }
                else current = candidate;
            }
            lines.Add(current);
        }
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    [Theory]
    [InlineData("Shield Booster")]
    [InlineData("A  plain   sentence with   several WWW spaces that runs on well past the width of one line, and then some more words.")]
    [InlineData("Title line\nsecond\\nthird paragraph\r\n\n  \nlast WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW word\n\n")]
    [InlineData("")]
    [InlineData("   ")]
    public void WrapsLikeTheStringWrap(string text)
    {
        var renderer = new Widths();
        var tooltip = new EnbModernTooltip();
        foreach (double width in new[] { 40.0, 120, 380 })
        foreach (double scale in new[] { 1.0, 1.5 })
            Assert.Equal(StringWrap(renderer, text, 14, scale, width), tooltip.Wrap(renderer, text, 14, scale, width));
    }
}
