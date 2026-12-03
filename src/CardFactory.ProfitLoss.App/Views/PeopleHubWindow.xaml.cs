using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CardFactory.ProfitLoss.App.Infrastructure;
using CardFactory.ProfitLoss.App.Services;
using Microsoft.Web.WebView2.Core;

namespace CardFactory.ProfitLoss.App.Views;

/// <summary>
/// The PeopleHub sign-in (owner, 3 Dec 2026, concepts X1 + S1). Opens PeopleHub (Access Evo) in a
/// private browser profile - nothing on disk - for the owner to sign in with Microsoft. XD Roster,
/// which PeopleHub shows, asks its server for figures with a short-lived workspace token; the window
/// hands the first one it sees to <see cref="PeopleHubClient"/> and then hides itself. It stays alive
/// (hidden) so the page can be loaded again for a fresh token without another sign-in, and is
/// closed with the app. Closing it by hand only hides it.
/// </summary>
public partial class PeopleHubWindow : Window
{
    public const string StartUrl = "https://go.accessacloud.com/o/carflp";
    private static readonly string[] ProxyHosts = { "https://api.workspace.accessacloud.com/*", "https://api.eu.access-evo.com/*" };

    private readonly PeopleHubClient _client;
    private bool _ready;
    private bool _allowClose;
    private TaskCompletionSource<bool>? _freshToken;
    private readonly DispatcherTimer _nudge = new() { Interval = TimeSpan.FromSeconds(25) };

    /// <summary>Raised (on the UI thread) when a token has been seen - the sign-in may be done.</summary>
    public event EventHandler? TokenSeen;

    public PeopleHubWindow(PeopleHubClient client)
    {
        InitializeComponent();
        _client = client;
        _client.Refresh = RefreshTokenAsync;
        _nudge.Tick += (_, _) =>
        {
            _nudge.Stop();
            if (IsVisible && !_client.IsSignedIn)
                HintText.Text = "Signed in? If PeopleHub is open but this window is still here, click XD Roster at the top of PeopleHub.";
        };
    }

    public async Task OpenAsync()
    {
        Show();
        Activate();
        await EnsureBrowserAsync();
        if (!_client.IsSignedIn) Browser.CoreWebView2.Navigate(StartUrl);
        _nudge.Start();
    }

    public void CloseForGood()
    {
        _allowClose = true;
        try { Close(); } catch { }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }

    private async Task EnsureBrowserAsync()
    {
        if (_ready) return;
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CardFactory", "ProfitLoss", "WebView2-Pdf");
        Directory.CreateDirectory(data);
        var environment = await CoreWebView2Environment.CreateAsync(null, data);
        var options = environment.CreateCoreWebView2ControllerOptions();
        options.ProfileName = "PeopleHub";
        options.IsInPrivateModeEnabled = true;   // cookies only in memory: gone when the app closes
        await Browser.EnsureCoreWebView2Async(environment, options);
        var core = Browser.CoreWebView2;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        foreach (var host in ProxyHosts)
            core.AddWebResourceRequestedFilter(host, CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        core.WebResourceRequested += (_, e) => Look(e.Request);
        core.WebResourceResponseReceived += (_, e) => Look(e.Request);
        // PeopleHub sometimes opens things in a new window: keep them in this one.
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            if (!string.IsNullOrWhiteSpace(e.Uri)) core.Navigate(e.Uri);
        };
        _ready = true;
    }

    private void Look(CoreWebView2WebResourceRequest request)
    {
        try
        {
            if (!request.Headers.Contains("Authorization")) return;
            if (!_client.OfferToken(request.Uri, request.Headers.GetHeader("Authorization"))) return;
            _freshToken?.TrySetResult(true);
            Dispatcher.BeginInvoke(() => TokenSeen?.Invoke(this, EventArgs.Empty));
        }
        catch
        {
            // Not the request we are looking for.
        }
    }

    /// <summary>Loads PeopleHub again, hidden, and waits for XD Roster's next token.</summary>
    private async Task<bool> RefreshTokenAsync()
    {
        if (!_ready) return false;
        _freshToken = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Dispatcher.InvokeAsync(() => Browser.CoreWebView2.Reload());
        var done = await Task.WhenAny(_freshToken.Task, Task.Delay(TimeSpan.FromSeconds(45)));
        var ok = done == _freshToken.Task;
        AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: fresh token {(ok ? "received" : "not received in 45 s")}{Environment.NewLine}");
        return ok;
    }
}
