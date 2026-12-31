using System.Net;
using System.Text;
using System.Text.Json;
using EnbNext.Client.Models;
using EnbNext.Engine;

namespace EnbNext.App;

/// <summary>The accounts of the site of Net-7 for the list of the saved ones, behind the ported window (<see cref="EnbNextImportWindow"/>). The site is asked on another thread, one question after the other; what it answers is taken in a turn of the client, and nothing
/// of it any more once the window has gone. The password goes to the site and nowhere else; what is remembered are the name and the cookies, in the store of the secrets under its key. <para>There is no box for "remember" in the ported window: that stays as the earlier
/// client left it.</para></summary>
internal sealed class EnbHostImport : IEnbNextImport
{
    /// <summary>What it has of the login.</summary>
    internal sealed record Places
    {
        public required Func<string, string?> Secret { get; init; }
        public required Action<string, string?> KeepSecret { get; init; }
        public required Func<Net7SiteAccounts> Site { get; init; }
        /// <summary>The name of the server that is chosen.</summary>
        public required Func<string> Server { get; init; }
        /// <summary>Done in a turn of the client.</summary>
        public required Action<Action> Answer { get; init; }
        /// <summary>What came goes into the list and into its file; then what went wrong, or null.</summary>
        public required Action<SavedGameAccount[], Action<string?>> Save { get; init; }
        public required Action<string> Log { get; init; }
    }

    /// <summary>The site speaks of the server that everybody plays on, not of the two for tests.</summary>
    internal const string Sunrise = "sunrise.net-7.org";
    private const string Key = "site-login", Asks = "Use your Net-7.org website/forum credentials.", Which = "Select " + Sunrise + " before importing website accounts.";

    // The names are those of the secret.
    private sealed record RememberedSite(string Username, string Cookies);

    private static readonly Encoding s_letters = CodePagesEncodingProvider.Instance.GetEncoding(1252)!; // as the boxes have them
    private readonly Places _places;
    private Task _last = Task.CompletedTask;
    private CancellationTokenSource? _window;
    private SavedGameAccount[]? _roster;
    private bool _remembers, _prepared;
    // Of the thread that asks alone.
    private Net7SiteAccounts? _site;
    private string _siteUser = "";

    public EnbHostImport(Places places) => _places = places;

    public bool IsBusy { get; private set; }
    public string Status { get; private set; } = "";
    public string SiteUser { get; private set; } = "";
    public IReadOnlyList<string>? Found { get; private set; }
    public bool IsOver { get; private set; }

    /// <summary>With the first login: the window asks for the name as soon as it is there.</summary>
    public void Prepare()
    {
        if (_prepared) return;
        _prepared = true;
        Do(CancellationToken.None, _ =>
        {
            if (_places.Secret(Key) is not { } value) return Task.FromResult<Action>(static () => { });
            var kept = JsonSerializer.Deserialize<RememberedSite>(value) ?? throw new JsonException();
            var site = _places.Site();
            try { site.RestoreCookies(kept.Cookies); }
            catch
            {
                site.Dispose();
                throw;
            }
            (_site, _siteUser) = (site, kept.Username);
            return Task.FromResult<Action>(() => (SiteUser, _remembers) = (kept.Username, true));
        }, _ => _places.Log("LOGIN: what is remembered of the site could not be read.")); // he can write it himself
    }

    public void Begin()
    {
        End();
        _window = new CancellationTokenSource();
        IsOver = false;
        Status = _places.Server() == Sunrise ? Asks : Which;
    }

    public void Read(ReadOnlySpan<byte> user, ReadOnlySpan<byte> password)
    {
        if (IsBusy || _window is not { } window) return;
        if (_places.Server() != Sunrise)
        {
            Status = Which;
            return;
        }

        string name = s_letters.GetString(user).Trim(), secret = s_letters.GetString(password);
        if (name.Length == 0 || secret.Length == 0 && !SavedAccountStore.Same(SiteUser, name))
        {
            Status = "Enter your Net-7.org username and password.";
            return;
        }

        bool remembers = _remembers;
        IsBusy = true;
        Do(window.Token, async stop =>
        {
            try
            {
                if (secret.Length != 0)
                {
                    _site?.Dispose();
                    _site = null; // nothing of the one before, whatever comes
                    var site = _places.Site();
                    try { await site.SignInAsync(name, secret, remembers, stop).ConfigureAwait(false); }
                    catch
                    {
                        site.Dispose();
                        throw;
                    }
                    (_site, _siteUser) = (site, name);
                }
                else if (_site is null || !SavedAccountStore.Same(_siteUser, name)) throw new SiteSignedOutException();

                var roster = await _site.ReadAsync(stop).ConfigureAwait(false);
                stop.ThrowIfCancellationRequested();
                if (remembers) _places.KeepSecret(Key, JsonSerializer.Serialize(new RememberedSite(name, _site.ExportCookies())));
                string[] lines = [.. roster.Select(static a => a.Login + ": " + (a.Characters.Length == 0 ? "No characters" : string.Join(", ", a.Characters.Select(static c => c.Name))))];
                return () => (SiteUser, _roster, Found, Status) = (name, roster, lines, "");
            }
            catch (SiteSignedOutException)
            {
                _site?.Dispose();
                _site = null;
                throw;
            }
        }, why => Status = why);
    }

    public void Apply()
    {
        if (IsBusy || _window is not { } window || _roster is not { } roster) return;
        IsBusy = true;
        _places.Save(roster, why =>
        {
            if (_window != window) return; // it is saved, and nobody looks any more
            (IsBusy, IsOver, Status) = (false, why is null, why ?? "");
        });
    }

    public void End()
    {
        _window?.Cancel();
        _window = null;
        (IsBusy, Found, _roster) = (false, null, null);
    }

    /// <summary>The client ends; whether nobody asks any more.</summary>
    public bool Finish(TimeSpan limit)
    {
        End();
        _last = _last.ContinueWith(_ =>
        {
            _site?.Dispose();
            _site = null;
        }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        return _last.Wait(limit);
    }

    // What it gives back, or what went wrong, is done by the client's thread, unless the window has gone meanwhile.
    private void Do(CancellationToken stop, Func<CancellationToken, Task<Action>> work, Action<string> wrong)
    {
        _last = _last.ContinueWith(async _ =>
        {
            Action then;
            try
            {
                stop.ThrowIfCancellationRequested();
                then = await work(stop).ConfigureAwait(false);
            }
            catch (Exception fault)
            {
                string why = fault switch
                {
                    OperationCanceledException => "Request cancelled or timed out. Please try again.",
                    HttpRequestException => "Net-7.org could not be reached. Please try again later.",
                    JsonException or CookieException or FormatException => "The account data could not be read. Please try importing again.",
                    IOException or UnauthorizedAccessException => fault.Message,
                    _ => fault.GetType().Name,
                };
                then = () => wrong(why);
            }

            _places.Answer(() =>
            {
                if (stop.IsCancellationRequested) return;
                if (stop.CanBeCanceled) IsBusy = false;
                then();
            });
        }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
    }
}
