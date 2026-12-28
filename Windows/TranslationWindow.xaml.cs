using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using SnapAnchor.Services;

namespace SnapAnchor.Windows;

public partial class TranslationWindow : Window
{
    private readonly bool _localOnly;
    private readonly CancellationTokenSource _closed = new();
    private static readonly HttpClient Client = new(new HttpClientHandler
        { AllowAutoRedirect = false, UseCookies = false, UseProxy = false })
        { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = 1024 * 1024 };

    private readonly System.Windows.Media.Imaging.BitmapSource? _image;
    private readonly IReadOnlyList<Models.RecognizedWord> _words;
    private readonly string _initialText;
    internal TranslationWindow(string text, bool localOnly, System.Windows.Media.Imaging.BitmapSource? image = null,
        IReadOnlyList<Models.RecognizedWord>? words = null)
    {
        _localOnly = localOnly;
        ApplicationThemeService.EnsureResources(this);
        InitializeComponent();
        DpiLayoutService.Attach(this);
        _image = image;
        _words = words ?? [];
        _initialText = text;
        if (image != null && _words.Count > 0 && _words.Count <= 1500 &&
            string.Concat(_words.Select(w => string.Concat(w.Text.Where(c => !char.IsWhiteSpace(c))))) ==
                string.Concat(text.Where(c => !char.IsWhiteSpace(c))))
            Overlay.Visibility = Visibility.Visible;
        SourceText.TextChanged += (_, _) => Overlay.IsEnabled = SourceText.Text == _initialText;
        SourceText.Text = text;
        Server.Text = "http://127.0.0.1:5000/translate";
        Closed += (_, _) => { _closed.Cancel(); _closed.Dispose(); };
    }

    private static bool IsLocal(Uri uri) => uri.IsLoopback && uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6;

    internal static bool Allowed(Uri uri, bool localOnly)
    {
        if (!uri.IsAbsoluteUri || uri.UserInfo != "" || uri.Fragment != "" || uri.Query != "") return false;
        var local = IsLocal(uri);
        return (local && uri.Scheme == "http") || (uri.Scheme == "https" && (local || !localOnly));
    }

    internal static async Task<string> RequestAsync(HttpClient client, Uri server, string text, string target, string key, CancellationToken token)
    {
        var request = new Dictionary<string, string> { ["q"] = text, ["source"] = "auto", ["target"] = target, ["format"] = "text" };
        if (key.Length > 0) request["api_key"] = key;
        using var response = await client.PostAsJsonAsync(server, request, token);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(cancellationToken: token);
        return json.GetProperty("translatedText").GetString() ?? "";
    }

    private async void Translate_Click(object sender, RoutedEventArgs e) => await RunAsync(false);
    private async void Overlay_Click(object sender, RoutedEventArgs e) => await RunAsync(true);

    private async Task RunAsync(bool onImage)
    {
        if (!Uri.TryCreate(Server.Text.Trim(), UriKind.Absolute, out var uri) || !Allowed(uri, _localOnly))
        {
            Status.Text = LocalizationService.Current("Use a loopback IP or HTTPS. Private capture accepts only a loopback IP.");
            return;
        }
        if (string.IsNullOrWhiteSpace(SourceText.Text)) return;
        if (!IsLocal(uri) && MessageBox.Show(this, LocalizationService.Format("Send the displayed text and any API key to {0}?", uri.AbsoluteUri),
            Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        Overlay.IsEnabled = false;
        Translate.IsEnabled = Server.IsEnabled = SourceText.IsEnabled = Target.IsEnabled = false;
        Output.Clear();
        Status.Text = "…";
        try
        {
            if (onImage && _image != null)
            {
                var rows = RecognitionTools.Rows(_words).ToArray();
                var lines = rows.Select(row => string.Join(" ", row.Select(w => w.Text))).ToArray();
                var request = new Dictionary<string, object> { ["q"] = lines, ["source"] = "auto", ["target"] = (string)Target.SelectedValue, ["format"] = "text" };
                if (ApiKey.Password.Length > 0) request["api_key"] = ApiKey.Password;
                using var response = await Client.PostAsJsonAsync(uri, request, _closed.Token);
                response.EnsureSuccessStatusCode();
                var json = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(cancellationToken: _closed.Token);
                var translations = json.GetProperty("translatedText").EnumerateArray().Select(x => x.GetString() ?? "").ToArray();
                if (translations.Length != rows.Length) throw new InvalidOperationException(LocalizationService.Current("Translation rows do not match."));
                if (!IsLoaded) return;
                Output.Text = string.Join(Environment.NewLine, translations);
                var preview = PageRenderer.Overlay(_image, rows, translations);
                Status.Text = "";
                new ImageToolsWindow([preview], _localOnly) { Owner = this }.ShowDialog();
                return;
            }
            Output.Text = await RequestAsync(Client, uri, SourceText.Text, (string)Target.SelectedValue, ApiKey.Password, _closed.Token);
            Status.Text = "";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally { Overlay.IsEnabled = SourceText.Text == _initialText; Translate.IsEnabled = Server.IsEnabled = SourceText.IsEnabled = Target.IsEnabled = true; }
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (Output.Text.Length == 0) return;
        try { ClipboardWriter.SetText(Output.Text); Status.Text = LocalizationService.Current("Copied"); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}
