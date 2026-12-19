// SPDX-License-Identifier: MIT

using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace OpenAccountLauncher;

internal sealed class SignInForm : Form
{
    private readonly SessionClient _sessions;
    private readonly string _browserFolder;
    private readonly SignInAttempt _attempt = SignInAttempt.Create();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly WebView2 _browser = new() { Dock = DockStyle.Fill };
    private readonly Label _address = new() { Dock = DockStyle.Top, Height = 26, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 8, 0), AutoEllipsis = true };
    private readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 30, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 8, 0), AutoEllipsis = true };
    private SignInTokens? _tokens;
    private bool _working;

    public SignInForm(SessionClient sessions, string dataFolder)
    {
        _sessions = sessions;
        _browserFolder = Path.Combine(dataFolder, BrowserFolderPrefix + Guid.NewGuid().ToString("N"));
        Text = Strings.SignInTitle;
        Font = Brand.Body(10f);
        Icon = Brand.AppIcon(32);
        Brand.DarkTitleBar(this);
        BackColor = Brand.Ground;
        ForeColor = Brand.Ink;
        Size = new Size(1000, 760);
        MinimumSize = new Size(700, 560);
        StartPosition = FormStartPosition.CenterParent;
        _status.Text = Strings.SignInOpening;
        Controls.Add(_browser);
        Controls.Add(_address);
        Controls.Add(_status);
        Load += (_, _) => FitToScreen(Screen.FromControl(Owner ?? this).WorkingArea);
        Shown += async (_, _) => await OpenPageAsync(path => CoreWebView2Environment.CreateAsync(null, path));
        FormClosed += (_, _) => CleanUp();
    }

    internal const string BrowserFolderPrefix = "signin-";

    public Account? Account { get; private set; }
    public string Message { get; private set; } = Strings.SignInCancelled;

    public static SignInResult Run(IWin32Window owner, SessionClient sessions, string dataFolder)
    {
        using var form = new SignInForm(sessions, dataFolder);
        form.ShowDialog(owner);
        return new(form.Account, form.Message);
    }

    public static void RemoveLeftoverBrowserFolders(string dataFolder)
    {
        try
        {
            foreach (var path in Directory.GetDirectories(dataFolder, BrowserFolderPrefix + "*"))
                _ = DeleteFolderAsync(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    internal void FitToScreen(Rectangle area)
    {
        MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
        var width = Math.Min(Width, area.Width);
        var height = Math.Min(Height, area.Height);
        Bounds = new Rectangle(Math.Clamp(Left, area.Left, area.Right - width),
            Math.Clamp(Top, area.Top, area.Bottom - height), width, height);
    }

    internal void NavigationCompleted(bool success, CoreWebView2WebErrorStatus error)
    {
        if (!success && !_working && error is not (CoreWebView2WebErrorStatus.OperationCanceled or CoreWebView2WebErrorStatus.ConnectionAborted))
            _status.Text = Strings.NoConnection;
    }

    internal async Task OpenPageAsync(Func<string, Task<CoreWebView2Environment>> create)
    {
        try
        {
            Directory.CreateDirectory(_browserFolder);
            var environment = await create(_browserFolder);
            if (_lifetime.IsCancellationRequested) return;
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.IsInPrivateModeEnabled = true;
            await _browser.EnsureCoreWebView2Async(environment, options);
            if (_lifetime.IsCancellationRequested) return;
            var core = _browser.CoreWebView2;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.IsReputationCheckingRequired = false;
            core.NavigationStarting += OnNavigationStarting;
            core.NavigationCompleted += (_, e) => NavigationCompleted(e.IsSuccess, e.WebErrorStatus);
            core.NewWindowRequested += (_, e) => { e.Handled = true; _status.Text = Strings.SignInBlockedWindow; };
            core.SourceChanged += (_, _) => ShowAddress(core.Source);
            _status.Text = Strings.SignInHere;
            core.Navigate(SignInFlow.SignInPage(_attempt).AbsoluteUri);
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or NotImplementedException or DllNotFoundException)
        {
            Fail(Strings.BrowserMissing);
        }
        catch (Exception)
        {
            Fail(Strings.SignInFailed);
        }
    }

    private async void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        var address = e.Uri;
        var launcherRedirect = SignInFlow.IsLauncherRedirect(address);
        var consentRedirect = SignInFlow.IsConsentRedirect(address);
        if (launcherRedirect || consentRedirect)
        {
            e.Cancel = true;
            if (_working) return;
            _working = true;
            try
            {
                if (launcherRedirect && _tokens is null) await FinishSignInPageAsync(address);
                else if (consentRedirect && _tokens is not null) await FinishConsentAsync(address);
            }
            catch (SignInException ex)
            {
                Fail(ex.Message);
            }
            catch (SessionExpiredException)
            {
                Fail(Strings.SignInIncomplete);
            }
            catch (Exception)
            {
                Fail(Strings.SignInFailed);
            }
            finally
            {
                _working = false;
            }
            return;
        }
        if (address == "about:blank" || SignInFlow.IsOfficialPage(address)) return;
        e.Cancel = true;
        _status.Text = string.Format(Strings.SignInBlockedPage, Uri.TryCreate(address, UriKind.Absolute, out var blocked) ? blocked.Host : "?");
    }

    private async Task FinishSignInPageAsync(string address)
    {
        _status.Text = Strings.SignInChecking;
        var code = SignInFlow.ReadLauncherCode(address, _attempt);
        var tokens = await _sessions.ExchangeCodeAsync(_attempt, code, _lifetime.Token);
        if (tokens.LoginProvider.Equals("runescape", StringComparison.OrdinalIgnoreCase)) throw new SignInException(Strings.NotJagexAccount);
        _tokens = tokens;
        _status.Text = Strings.SignInConfirm;
        _browser.CoreWebView2.Navigate(SignInFlow.ConsentPage(_attempt, tokens.IdentityToken).AbsoluteUri);
    }

    private async Task FinishConsentAsync(string address)
    {
        _status.Text = Strings.SignInCharacters;
        var identityToken = SignInFlow.ReadConsentIdentityToken(address, _attempt, _tokens!.Subject);
        var sessionId = await _sessions.CreateSessionAsync(identityToken, _lifetime.Token);
        var characters = await _sessions.GetCharactersAsync(sessionId, _lifetime.Token);
        Account = new(Guid.NewGuid().ToString("N"), sessionId, characters, DateTimeOffset.UtcNow);
        Message = "";
        DialogResult = DialogResult.OK;
        Close();
    }

    private void ShowAddress(string source) =>
        _address.Text = string.Format(Strings.SignInAddress, Uri.TryCreate(source, UriKind.Absolute, out var uri) ? uri.Host : "");

    private void Fail(string message)
    {
        if (IsDisposed || _lifetime.IsCancellationRequested) return;
        Message = message;
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void CleanUp()
    {
        _lifetime.Cancel();
        _tokens = null;
        try { _browser.Dispose(); } catch (Exception) { }
        _ = DeleteFolderAsync(_browserFolder);
    }

    private static async Task DeleteFolderAsync(string path)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(300);
            }
        }
    }
}
