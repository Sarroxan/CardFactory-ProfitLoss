using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CardFactory.ProfitLoss.ReportParsing.Models;

namespace CardFactory.ProfitLoss.App.Services;

/// <summary>
/// PeopleHub (owner, 3 Dec 2026, concepts X1 + S1): asks XD Roster for the Budget Sales of a day or
/// a range, with the sign-in the owner made in the PeopleHub window (Microsoft email, password,
/// authenticator code). The app never sees the Microsoft password. It borrows the short-lived
/// workspace token XD Roster itself uses, kept in memory only - nothing is written to disk and it is
/// gone when the app closes. The same questions XD Roster's own page asks (see XdRosterBudget).
/// </summary>
public sealed class PeopleHubClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private string? _token;
    private DateTime _tokenExpiresUtc;
    private string? _baseUrl;          // …/button/proxy/v1/backend/access.peoplexd.xdbff
    private string? _teamArea;
    private string? _gridCode;
    private string? _budgetRefCode;

    /// <summary>Asks the PeopleHub window (hidden) to load again so XD Roster asks for a fresh token.</summary>
    public Func<Task<bool>>? Refresh { get; set; }

    public event EventHandler? Changed;

    public bool IsSignedIn => _token is not null && _baseUrl is not null;

    public string? TeamArea => _teamArea;

    /// <summary>A token seen on a request to the workspace's backend proxy, e.g.
    /// https://api.workspace.accessacloud.com/prod/button/proxy/v1/backend/access.peoplexd.xdbff/roster/teamarea</summary>
    public bool OfferToken(string requestUri, string? authorization)
    {
        if (string.IsNullOrWhiteSpace(authorization) || !authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return false;
        const string marker = "/button/proxy/v1/backend";
        var at = requestUri.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (at < 0) return false;
        var token = authorization["Bearer ".Length..].Trim();
        if (token.Length < 20 || token == _token) return false;
        // Prefer XD Roster's own requests; another app's request only when there is nothing yet.
        var fromXdRoster = requestUri.Contains("access.peoplexd.xdbff", StringComparison.OrdinalIgnoreCase);
        if (!fromXdRoster && _token is not null && DateTime.UtcNow < _tokenExpiresUtc) return false;
        _baseUrl = requestUri[..(at + marker.Length)] + "/access.peoplexd.xdbff";
        _token = token;
        _tokenExpiresUtc = ExpiryOf(token) ?? DateTime.UtcNow.AddMinutes(30);
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void SignOut()
    {
        _token = null;
        _baseUrl = null;
        _teamArea = null;
        _gridCode = null;
        _budgetRefCode = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Checks the token works and learns the store's team area. Throws with a plain message.</summary>
    public async Task ConfirmAsync()
    {
        var settings = await GetAsync("/roster/agentic/settings");
        _teamArea = XdRosterBudget.TeamArea(settings);
        if (string.IsNullOrWhiteSpace(_teamArea))
            throw new InvalidOperationException("XD Roster didn't say which store this account is for.");
    }

    /// <summary>XD Roster's Budget Sales for the dates (both included); null if it has none.</summary>
    public async Task<decimal?> BudgetSalesAsync(DateTime from, DateTime to)
    {
        if (!IsSignedIn) return null;
        if (_teamArea is null) await ConfirmAsync();
        if (_gridCode is null || _budgetRefCode is null)
        {
            var template = await GetAsync("/roster/labourdash/template?" + Query(("teamarea", _teamArea!)));
            (_gridCode, _budgetRefCode) = XdRosterBudget.Template(template);
            if (_gridCode is null || _budgetRefCode is null)
                throw new InvalidOperationException("XD Roster's Labour Cost & Budget has no Budget Sales column.");
        }
        var data = await GetAsync("/roster/labourdash/data?" + Query(
            ("teamarea", _teamArea!), ("startdate", XdRosterBudget.ServerDate(from)),
            ("enddate", XdRosterBudget.ServerDate(to)), ("gridcode", _gridCode!)));
        return XdRosterBudget.BudgetSales(data, _budgetRefCode!);
    }

    private async Task<string> GetAsync(string path)
    {
        // A token about to run out: let the hidden PeopleHub page fetch a fresh one first.
        if (DateTime.UtcNow > _tokenExpiresUtc.AddMinutes(-2) && Refresh is not null)
            await Refresh();
        if (!IsSignedIn) throw new InvalidOperationException("Not signed in to PeopleHub.");

        for (var attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _baseUrl + path);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
            using var response = await Http.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if ((int)response.StatusCode == 401 && attempt == 0 && Refresh is not null && await Refresh()) continue;
            if ((int)response.StatusCode == 401)
            {
                SignOut();
                throw new InvalidOperationException("The PeopleHub sign-in has run out - sign in again.");
            }
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"XD Roster answered {(int)response.StatusCode} {response.ReasonPhrase} for {path.Split('?')[0]}.");
            return body;
        }
    }

    private static string Query(params (string Name, string Value)[] parts) =>
        string.Join("&", parts.Select(p => Uri.EscapeDataString(p.Name) + "=" + Uri.EscapeDataString(p.Value)));

    // The token is a JWT: its middle part says when it runs out ("exp", seconds since 1970).
    private static DateTime? ExpiryOf(string token)
    {
        try
        {
            var parts = token.Split('.');
            if (parts.Length < 2) return null;
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
            return doc.RootElement.TryGetProperty("exp", out var exp) && exp.TryGetInt64(out var seconds)
                ? DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime
                : null;
        }
        catch
        {
            return null;
        }
    }
}
