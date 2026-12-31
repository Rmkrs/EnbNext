using System.Net;
using System.Text;
using System.Text.Json;
using EnbNext.App;
using EnbNext.Client.Models;
using EnbNext.Engine;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The accounts of the site of Net-7 on the ported login, as the program plugs the import in. The site is a made-up one in this process; no request leaves the PC, and the store of its secrets is not touched.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostImportTests : IDisposable
{
    private const string Sunrise = "sunrise.net-7.org", Key = "site-login";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-import-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    internal sealed class Site : HttpMessageHandler
    {
        public string Accounts = """{"result":{"accounts":[{"id":1,"username":"MadeUp"},{"id":2,"username":"empty"}],"avatars":[{"id":9,"account_id":1,"slot":2,"avatar":{"name":"Someone","race":"Terran","prof":"Trader"}}]}}""";
        public string Password = "right one";
        public readonly List<string> Asked = [];
        public Exception? Fault;
        /// <summary>So many questions nobody waited for any more.</summary>
        public int GivenUp;
        /// <summary>The list of the accounts comes when this has.</summary>
        public Task Goes = Task.CompletedTask;
        private bool _in;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            string body = request.Content is { } content ? await content.ReadAsStringAsync(token) : "";
            lock (Asked) Asked.Add(request.Method + " " + request.RequestUri!.AbsolutePath + (body.Contains("remember=1", StringComparison.Ordinal) ? " remembers" : ""));
            if (Fault is { } fault) throw fault;
            if (request.Method == HttpMethod.Post)
            {
                _in = body.Contains("pwd=" + Password.Replace(' ', '+'), StringComparison.Ordinal);
                return new(HttpStatusCode.Redirect) { Headers = { Location = new("/", UriKind.Relative) } };
            }

            if (request.RequestUri.AbsolutePath != "/api/account") return new(HttpStatusCode.OK);
            try { await Goes.WaitAsync(token); }
            catch (OperationCanceledException)
            {
                Interlocked.Increment(ref GivenUp);
                throw;
            }

            return _in ? new(HttpStatusCode.OK) { Content = new StringContent(Accounts) } : new(HttpStatusCode.Forbidden);
        }

        protected override void Dispose(bool disposing) { } // the client makes a new one for each sign-in, the test has one
    }

    private static readonly SavedGameAccount s_mine = new(Guid.NewGuid(), Sunrise, "madeup", [new(2, "Someone", null, null, 150)]), s_other = new(Guid.NewGuid(), Sunrise, "other", []), s_test = new(Guid.NewGuid(), "ptr.net-7.org", "madeup", []);
    private static string FileOf(Whole client) => Path.Combine(client.Folder, "accounts.json");
    private static void Write(Whole client, params SavedGameAccount[] all) => File.WriteAllText(FileOf(client), JsonSerializer.Serialize(all));

    private static IEnbNextImport Ready(Whole client)
    {
        client.Login();
        client.Until(() => client.Host.Login!.IsRead && !client.Host.Login.IsBusy, "the accounts");
        return client.Host.Login!.Import!;
    }

    private static void Read(IEnbNextImport import, string user, string password) => import.Read(Encoding.Latin1.GetBytes(user), Encoding.Latin1.GetBytes(password));

    /// <summary>From the name and the password to the list of the login; what another client wrote meanwhile stays, and so does what the site does not know of a character.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheAccountsOfTheSiteComeIntoTheList() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, before: client => { Write(client, s_mine); client.Secrets[Key] = null; });
        var import = Ready(client);
        import.Begin();
        Assert.Equal(("", "Use your Net-7.org website/forum credentials.", false, false), (import.SiteUser, import.Status, import.IsBusy, import.IsOver));
        Read(import, " ", "x");
        Read(import, "forum", "");
        Assert.Equal((false, "Enter your Net-7.org username and password."), (import.IsBusy, import.Status));
        import.Apply(); // there is nothing
        Assert.False(import.IsBusy);

        Read(import, "forum", "wrong one");
        Assert.True(import.IsBusy);
        Read(import, "forum", "twice"); // one question at a time
        client.Until(() => !import.IsBusy, "the answer");
        Assert.Contains("expired or was not accepted", import.Status);
        Assert.Null(import.Found);

        Read(import, " forum ", client.Site.Password);
        client.Until(() => !import.IsBusy, "the accounts of the site");
        Assert.Equal(["MadeUp: Someone", "empty: No characters"], import.Found);
        Assert.Equal(2, client.Site.Asked.Count(static line => line.StartsWith("POST", StringComparison.Ordinal))); // not the one between
        Assert.Equal(("forum", ""), (import.SiteUser, import.Status));
        Assert.Equal([s_mine], JsonSerializer.Deserialize<SavedGameAccount[]>(File.ReadAllText(FileOf(client)))!, static (a, b) => a.Id == b.Id); // nothing is saved yet
        Write(client, s_mine, s_other, s_test);
        import.Apply();
        Assert.True(import.IsBusy);
        client.Until(() => import.IsOver, "it is saved");
        var saved = JsonSerializer.Deserialize<SavedGameAccount[]>(File.ReadAllText(FileOf(client)))!;
        Assert.Equal([s_mine.Id, s_other.Id, s_test.Id], saved.Take(3).Select(static a => a.Id));
        Assert.Equal(new SavedGameCharacter(2, "Someone", "Terran", "Trader", 150), Assert.Single(saved[0].Characters));
        Assert.Equal((Sunrise, "empty"), (saved[3].Server, saved[3].Login));
        Assert.Equal(["MadeUp", "other", "empty"], Enumerable.Range(0, client.Host.Login!.Count).Select(client.Host.Login.GetName));
        import.End();
        Assert.Null(client.Secrets[Key]); // nobody has asked to remember it
        Assert.DoesNotContain(client.Site.Asked, static line => line.Contains("remembers", StringComparison.Ordinal));
        client.Host.End();
        // The password is in no file and in no line, and neither is the name.
        foreach (string word in new[] { client.Site.Password, "wrong one", "forum" })
        {
            foreach (string file in Directory.GetFiles(client.Folder, "*", SearchOption.AllDirectories)) Assert.False(File.ReadAllText(file, Encoding.Latin1).Contains(word, StringComparison.Ordinal), Path.GetFileName(file));
            Assert.DoesNotContain(client.Told, line => line.Contains(word, StringComparison.Ordinal));
        }
    });

    /// <summary>Who is remembered needs no password, and stays remembered; a login that is over asks for one again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoIsRememberedNeedsNoPassword() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, before: static client => client.Secrets[Key] = """{"Username":"forum","Cookies":"[]"}""");
        var import = Ready(client);
        client.Until(() => import.SiteUser == "forum", "who is remembered");
        import.Begin();
        Read(import, "forum", ""); // the made-up site does not know the cookies
        client.Until(() => !import.IsBusy, "the answer");
        Assert.Contains("expired or was not accepted", import.Status);
        Assert.Equal(["GET /api/account"], client.Site.Asked);
        Read(import, "forum", ""); // that login is over: the site is not asked with it again
        client.Until(() => !import.IsBusy, "the answer");
        Assert.Single(client.Site.Asked);
        client.Secrets[Key] = "x";
        Read(import, "forum", client.Site.Password);
        client.Until(() => !import.IsBusy, "the accounts of the site");
        Assert.NotNull(import.Found);
        Assert.Contains("POST / remembers", client.Site.Asked);
        Assert.Equal("""{"Username":"forum","Cookies":"[]"}""", client.Secrets[Key]);
        int asked = client.Site.Asked.Count;
        Read(import, "FORUM", ""); // now it does
        client.Until(() => !import.IsBusy, "once more");
        Assert.Equal(asked + 1, client.Site.Asked.Count);
        Assert.NotNull(import.Found);
        Read(import, "somebody else", "");
        Assert.False(import.IsBusy);
    });

    /// <summary>What goes wrong is said in the window, and what comes when the window has gone is nobody's.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatGoesWrongIsSaid() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, before: static client => client.Secrets[Key] = "none of ours");
        client.Other = _ => Whole.Nowhere;
        var import = Ready(client);
        client.Until(() => client.Told.Contains("LOGIN: what is remembered of the site could not be read."), "the secret");
        import.Begin();
        foreach (var (fault, says) in new (Exception, string)[] { (new HttpRequestException("made up"), "Net-7.org could not be reached. Please try again later."), (new TaskCanceledException(), "Request cancelled or timed out. Please try again."), (new IOException("made up"), "made up"), (new InvalidOperationException("secret"), "InvalidOperationException") })
        {
            client.Site.Fault = fault;
            Read(import, "forum", client.Site.Password);
            client.Until(() => !import.IsBusy, "the answer");
            Assert.Equal(says, import.Status);
        }

        client.Site.Fault = null;
        string accounts = client.Site.Accounts;
        client.Site.Accounts = "{}";
        Read(import, "forum", client.Site.Password);
        client.Until(() => !import.IsBusy, "the answer");
        Assert.NotEqual("", import.Status);
        Assert.Null(import.Found);

        // The window goes while the site is asked; the next one is a new one.
        client.Site.Accounts = accounts;
        var goes = new TaskCompletionSource();
        client.Site.Goes = goes.Task;
        Read(import, "forum", client.Site.Password);
        import.End();
        Assert.False(import.IsBusy);
        import.Begin();
        goes.SetResult();
        Read(import, "forum", client.Site.Password);
        client.Until(() => !import.IsBusy, "the accounts of the site");
        Assert.Equal(2, import.Found!.Count);
        // A file that cannot be read stays as it is.
        File.WriteAllText(FileOf(client), "[{]");
        import.Apply();
        client.Until(() => !import.IsBusy, "it is not saved");
        Assert.Equal((false, "The saved account list could not be read."), (import.IsOver, import.Status));
        Assert.Equal("[{]", File.ReadAllText(FileOf(client)));
        import.End();

        // The site knows only the server that everybody plays on.
        client.Host.Login!.ChooseNextServer();
        import.Begin();
        Assert.Equal("Select sunrise.net-7.org before importing website accounts.", import.Status);
        int asked = client.Site.Asked.Count;
        Read(import, "forum", client.Site.Password);
        Assert.False(import.IsBusy);
        Assert.Equal(asked, client.Site.Asked.Count);
        // The end does not wait for a site that says nothing.
        client.Host.Login.ChooseNextServer();
        client.Host.Login.ChooseNextServer();
        import.Begin();
        client.Site.Goes = new TaskCompletionSource().Task;
        Read(import, "forum", client.Site.Password);
        Assert.True(import.IsBusy);
        client.Until(() => client.Site.Asked.Count > asked + 2, "the question"); // the front page, the sign-in and where that leads
        int before = client.Site.GivenUp;
        var since = System.Diagnostics.Stopwatch.StartNew();
        client.Host.End();
        Assert.True(since.Elapsed < TimeSpan.FromSeconds(10), since.Elapsed.ToString());
        Assert.Equal(before + 1, client.Site.GivenUp);
        Assert.DoesNotContain(client.Told, static line => line.Contains("question to the site", StringComparison.Ordinal));
    });
}
