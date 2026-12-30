using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

class ReleaseInfo {
    public string Version, Notes, HtmlUrl, AssetUrl, AssetName;
    public long AssetSize;
}

static class Actualizador {
    const string ApiUrl = "https://api.github.com/repos/PRUSHKAxPE/RIFAPRU/releases/latest";
    const string RepoPrefix = "https://github.com/PRUSHKAxPE/RIFAPRU/";
    static readonly string StampPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Rifapru", "actualizacion.txt");
    static readonly HttpClient apiClient = CreateClient(TimeSpan.FromSeconds(8));

    static HttpClient CreateClient(TimeSpan timeout) {
        try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch {}
        var c = new HttpClient { Timeout = timeout };
        c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Rifapru/" + CurrentVersion());
        c.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/vnd.github+json");
        return c;
    }

    public static string CurrentVersion() {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return v.Major + "." + v.Minor + "." + v.Build;
    }

    static int[] ParseParts(string raw) {
        if (string.IsNullOrWhiteSpace(raw)) return new int[] { 0, 0, 0 };
        string s = raw.Trim();
        if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
        var m = Regex.Match(s, @"^(\d+)(?:\.(\d+))?(?:\.(\d+))?");
        if (!m.Success) return new int[] { 0, 0, 0 };
        int a = 0, b = 0, c = 0;
        int.TryParse(m.Groups[1].Value, out a);
        if (m.Groups[2].Success) int.TryParse(m.Groups[2].Value, out b);
        if (m.Groups[3].Success) int.TryParse(m.Groups[3].Value, out c);
        return new int[] { a, b, c };
    }

    public static int CompareVersion(string a, string b) {
        int[] pa = ParseParts(a);
        int[] pb = ParseParts(b);
        for (int i = 0; i < 3; i++) {
            if (pa[i] != pb[i]) return pa[i] > pb[i] ? 1 : -1;
        }
        return 0;
    }

    public static bool IsTrustedUrl(string url) {
        return !string.IsNullOrEmpty(url) && url.StartsWith(RepoPrefix, StringComparison.OrdinalIgnoreCase);
    }

    static bool IsTrustedDownloadHost(Uri uri) {
        if (uri == null || uri.Scheme != "https") return false;
        string h = uri.Host.ToLowerInvariant();
        return h == "github.com" || h.EndsWith(".github.com")
            || h == "githubusercontent.com" || h.EndsWith(".githubusercontent.com");
    }

    static bool ShouldSkipAutoCheck() {
        try {
            if (!File.Exists(StampPath)) return false;
            long ticks;
            if (!long.TryParse(File.ReadAllText(StampPath).Trim(), out ticks)) return false;
            var last = new DateTime(ticks, DateTimeKind.Utc);
            return (DateTime.UtcNow - last).TotalHours < 12.0;
        } catch { return false; }
    }

    static void SaveCheckStamp() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(StampPath));
            File.WriteAllText(StampPath, DateTime.UtcNow.Ticks.ToString());
        } catch {}
    }

    static string Str(Dictionary<string, object> d, string key) {
        object v;
        return (d != null && d.TryGetValue(key, out v) && v != null) ? v.ToString() : "";
    }

    public static async Task<ReleaseInfo> CheckAsync(bool force) {
        if (!force && ShouldSkipAutoCheck()) return null;
        SaveCheckStamp();
        string body = await apiClient.GetStringAsync(ApiUrl).ConfigureAwait(false);
        if (string.IsNullOrEmpty(body)) return null;
        var serializer = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
        var data = serializer.Deserialize<Dictionary<string, object>>(body);
        if (data == null) return null;

        string tag = Str(data, "tag_name");
        if (CompareVersion(tag, CurrentVersion()) <= 0) return null;

        string htmlUrl = Str(data, "html_url");
        if (!IsTrustedUrl(htmlUrl)) htmlUrl = RepoPrefix + "releases/latest";

        string assetUrl = null, assetName = null;
        long assetSize = 0;
        object rawAssets;
        if (data.TryGetValue("assets", out rawAssets) && rawAssets is System.Collections.IEnumerable) {
            Dictionary<string, object> fallbackExe = null;
            Dictionary<string, object> setupExe = null;
            foreach (object obj in (System.Collections.IEnumerable)rawAssets) {
                var asset = obj as Dictionary<string, object>;
                if (asset == null) continue;
                string name = Str(asset, "name");
                string dl = Str(asset, "browser_download_url");
                if (!IsTrustedUrl(dl)) continue;
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) {
                    if (fallbackExe == null) fallbackExe = asset;
                    if (name.IndexOf("Setup", StringComparison.OrdinalIgnoreCase) >= 0) {
                        setupExe = asset;
                        break;
                    }
                }
            }
            var chosen = setupExe ?? fallbackExe;
            if (chosen != null) {
                assetName = Str(chosen, "name");
                assetUrl = Str(chosen, "browser_download_url");
                long sz;
                if (long.TryParse(Str(chosen, "size"), out sz)) assetSize = sz;
            }
        }

        string cleanVer = tag.TrimStart('v', 'V');
        return new ReleaseInfo {
            Version = cleanVer,
            Notes = Str(data, "body").Trim(),
            HtmlUrl = htmlUrl,
            AssetUrl = assetUrl,
            AssetName = assetName,
            AssetSize = assetSize
        };
    }

    static Brush BrushOf(string hex) {
        return (Brush)new BrushConverter().ConvertFromString(hex);
    }

    static string SafeExeName(string name, string version) {
        string clean = string.IsNullOrEmpty(name) ? ("Rifapru-Setup-" + version + "-x64.exe") : Path.GetFileName(name);
        clean = Regex.Replace(clean, @"[^A-Za-z0-9._-]+", "-");
        if (!clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) clean += ".exe";
        return clean;
    }

    public static void ShowUpdateDialog(Window owner, ReleaseInfo rel, Action closeApp) {
        var win = new Window {
            Owner = owner,
            Title = "Actualización disponible · Rifapru",
            Icon = owner != null ? owner.Icon : null,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = true,
            Width = Math.Min(560, SystemParameters.WorkArea.Width),
            MaxHeight = SystemParameters.WorkArea.Height - 40,
            SizeToContent = SizeToContent.Height,
            FontFamily = owner != null ? owner.FontFamily : new FontFamily("Segoe UI"),
            FontSize = 14,
            Background = BrushOf("#191B30"),
            Foreground = Brushes.White
        };
        if (owner != null) win.Resources.MergedDictionaries.Add(owner.Resources);

        var root = new DockPanel { Margin = new Thickness(24, 20, 24, 20) };
        var top = new StackPanel();
        DockPanel.SetDock(top, Dock.Top);
        top.Children.Add(new TextBlock {
            Text = "Nueva versión disponible · Rifapru " + rel.Version,
            FontSize = 21,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White
        });
        string sizeText = rel.AssetSize > 0 ? ("   ·   " + (rel.AssetSize / 1048576.0).ToString("0.0") + " MB") : "";
        top.Children.Add(new TextBlock {
            Text = "Versión actual: " + CurrentVersion() + "   →   Nueva: " + rel.Version + sizeText,
            Foreground = BrushOf("#C8B8FF"),
            Margin = new Thickness(0, 6, 0, 12)
        });
        root.Children.Add(top);

        var footer = new StackPanel();
        DockPanel.SetDock(footer, Dock.Bottom);
        var bar = new ProgressBar {
            Height = 8,
            Maximum = 100,
            Value = 0,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 12, 0, 6),
            Background = BrushOf("#2D2F48"),
            Foreground = BrushOf("#A799FF"),
            BorderThickness = new Thickness(0)
        };
        var state = new TextBlock {
            Text = "",
            Foreground = BrushOf("#CBD0E7"),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 0, 8)
        };
        footer.Children.Add(bar);
        footer.Children.Add(state);

        var buttons = new WrapPanel {
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0)
        };
        var later = new Button { Content = "Más tarde", Margin = new Thickness(0, 0, 8, 6), Padding = new Thickness(12, 8, 12, 8) };
        var browser = new Button { Content = "Abrir en navegador", Margin = new Thickness(0, 0, 8, 6), Padding = new Thickness(12, 8, 12, 8) };
        var install = new Button {
            Content = "Descargar e instalar aquí",
            Margin = new Thickness(0, 0, 0, 6),
            Padding = new Thickness(14, 8, 14, 8),
            IsEnabled = !string.IsNullOrEmpty(rel.AssetUrl)
        };
        if (owner != null && owner.Resources.Contains("primary"))
            install.Style = (Style)owner.Resources["primary"];

        buttons.Children.Add(later);
        buttons.Children.Add(browser);
        buttons.Children.Add(install);
        footer.Children.Add(buttons);
        root.Children.Add(footer);

        var notesBox = new Border {
            Background = BrushOf("#121425"),
            BorderBrush = BrushOf("#3D3B5E"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 12, 14, 12),
            MaxHeight = 220
        };
        notesBox.Child = new ScrollViewer {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new TextBlock {
                Text = string.IsNullOrWhiteSpace(rel.Notes) ? "Actualización disponible en GitHub Releases." : rel.Notes,
                TextWrapping = TextWrapping.Wrap,
                Foreground = BrushOf("#D6D9EF")
            }
        };
        root.Children.Add(notesBox);
        win.Content = root;

        CancellationTokenSource cts = null;
        bool closingForInstall = false;

        later.Click += (s, e) => {
            if (cts != null) {
                later.IsEnabled = false;
                state.Text = "Cancelando descarga…";
                try { cts.Cancel(); } catch {}
            } else {
                win.Close();
            }
        };
        browser.Click += (s, e) => {
            string url = !string.IsNullOrEmpty(rel.AssetUrl) ? rel.AssetUrl : rel.HtmlUrl;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch {}
            win.Close();
        };
        win.Closing += (s, e) => {
            if (cts != null && !closingForInstall) {
                try { cts.Cancel(); } catch {}
            }
        };
        install.Click += async (s, e) => {
            if (cts != null || string.IsNullOrEmpty(rel.AssetUrl)) return;
            cts = new CancellationTokenSource();
            var token = cts.Token;
            install.IsEnabled = false;
            browser.IsEnabled = false;
            later.Content = "Cancelar";
            bar.Visibility = Visibility.Visible;
            state.Visibility = Visibility.Visible;
            bar.IsIndeterminate = true;
            state.Foreground = BrushOf("#CBD0E7");
            state.Text = "Conectando con GitHub…";

            string dir = Path.Combine(Path.GetTempPath(), "Rifapru-Update");
            string dest = Path.Combine(dir, SafeExeName(rel.AssetName, rel.Version));
            string part = dest + ".part";
            string errMsg = null;
            bool ok = false;

            try {
                Directory.CreateDirectory(dir);
                if (File.Exists(part)) File.Delete(part);
                using (var dlClient = CreateClient(TimeSpan.FromMinutes(20)))
                using (var resp = await dlClient.GetAsync(rel.AssetUrl, HttpCompletionOption.ResponseHeadersRead, token)) {
                    resp.EnsureSuccessStatusCode();
                    if (!IsTrustedDownloadHost(resp.RequestMessage.RequestUri))
                        throw new InvalidOperationException("Origen de descarga no válido.");
                    long total = resp.Content.Headers.ContentLength.HasValue ? resp.Content.Headers.ContentLength.Value : rel.AssetSize;
                    using (var input = await resp.Content.ReadAsStreamAsync())
                    using (var output = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true)) {
                        byte[] buf = new byte[65536];
                        long readTotal = 0;
                        int n;
                        long lastTick = 0;
                        while ((n = await input.ReadAsync(buf, 0, buf.Length, token)) > 0) {
                            await output.WriteAsync(buf, 0, n, token);
                            readTotal += n;
                            long now = Environment.TickCount;
                            if (now - lastTick >= 150) {
                                lastTick = now;
                                if (total > 0) {
                                    double pct = Math.Min(100.0, (readTotal * 100.0) / total);
                                    bar.IsIndeterminate = false;
                                    bar.Value = pct;
                                    state.Text = string.Format("Descargando {0:0.0}%  ·  {1:0.0} / {2:0.0} MB",
                                        pct, readTotal / 1048576.0, total / 1048576.0);
                                } else {
                                    bar.IsIndeterminate = true;
                                    state.Text = string.Format("Descargando {0:0.0} MB…", readTotal / 1048576.0);
                                }
                            }
                        }
                    }
                }
                if (new FileInfo(part).Length < 1048576)
                    throw new IOException("El instalador descargado está incompleto.");
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(part, dest);
                ok = true;
            } catch (OperationCanceledException) {
                errMsg = "Descarga cancelada.";
            } catch (Exception ex) {
                errMsg = "No se pudo descargar: " + ex.Message;
            }

            if (!ok) {
                try { if (File.Exists(part)) File.Delete(part); } catch {}
                cts.Dispose();
                cts = null;
                bar.IsIndeterminate = false;
                bar.Value = 0;
                state.Foreground = BrushOf("#FFA3AA");
                state.Text = errMsg;
                install.IsEnabled = true;
                browser.IsEnabled = true;
                later.Content = "Más tarde";
                later.IsEnabled = true;
                return;
            }

            closingForInstall = true;
            bar.IsIndeterminate = false;
            bar.Value = 100;
            state.Text = "Abriendo instalador…";
            try {
                Process.Start(new ProcessStartInfo(dest) { UseShellExecute = true });
                cts.Dispose();
                cts = null;
                win.Close();
                if (closeApp != null) closeApp();
            } catch (Exception ex) {
                closingForInstall = false;
                cts.Dispose();
                cts = null;
                state.Foreground = BrushOf("#FFA3AA");
                state.Text = "No se pudo iniciar el instalador: " + ex.Message;
                install.IsEnabled = true;
                browser.IsEnabled = true;
                later.Content = "Más tarde";
                later.IsEnabled = true;
            }
        };

        win.ShowDialog();
    }
}
