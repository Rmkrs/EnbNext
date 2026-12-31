using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What retail's reports of one channel say, for the tests: the line, and the address of the format with its argument.</summary>
internal static class EnbTestReports
{
    internal const uint Effects = 0x00B92FBC, BaseAsset = 0x00B93C60, None = 0x00BDA908;

    private sealed class Saved(EnbRetailReport.DiagnosticQueue? before) : IDisposable
    {
        public void Dispose() => EnbRetailReport.DiagnosticManager = before;
    }

    internal static IDisposable Hear(uint of, Action<int, string> say)
    {
        var saved = new Saved(EnbRetailReport.DiagnosticManager);
        EnbRetailReport.DiagnosticManager = (channel, _, _, line, format, argument) =>
        {
            if (channel == of) say(line, $"{format:X8} {(argument.Text is { } text ? System.Text.Encoding.Latin1.GetString(text) : argument.Address.ToString())}");
        };
        return saved;
    }
}
