using EnbNext.App;

namespace EnbNext.Net7.Tests;

public sealed class SessionDiagnosticLogTests
{

    [Fact]
    public void FlushPreservesTranscript()
    {
        string directory = Path.Combine(Path.GetTempPath(), "EnbNext-session-" + Guid.NewGuid().ToString("N"));
        try
        {
            string path;
            using (var log = new SessionDiagnosticLog(directory))
            {
                path = log.Path!;
                log.Append("login failed\n"); log.Flush();
                log.Append("login accepted\n");
            }
            Assert.Equal("login failed\nlogin accepted\n", File.ReadAllText(path));
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    [Fact]
    public void WriteFailureRetainsPendingDiagnosticsForRetry()
    {
        string directory = Path.Combine(Path.GetTempPath(), "EnbNext-session-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(directory, "blocked");
        try
        {
            using var log = new SessionDiagnosticLog(directory);
            log.Append("important receipt\n"); log.Flush();
            Assert.NotNull(log.Error);
            File.Delete(directory); log.Flush();
            Assert.Null(log.Error);
            Assert.Equal("important receipt\n", File.ReadAllText(log.Path!));
        }
        finally
        {
            if (File.Exists(directory)) File.Delete(directory);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
