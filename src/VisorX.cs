using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

sealed class VisorX : Window {
    readonly DockPanel panel;
    readonly WebView2 web;
    readonly TextBlock message;
    readonly Button use, back, logout;
    readonly string targetUrl;
    readonly string post;
    readonly string id;
    readonly bool isX;
    readonly Action<VisorX> onPicked;
    readonly Dispatcher ownerDispatcher;
    readonly List<string> media = new List<string>();
    static bool loaderReady;
    static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    bool closed, picking, eventsAttached, picked;
    CoreWebView2 coreRef;

    EventHandler<CoreWebView2NewWindowRequestedEventArgs> newWindowHandler;
    EventHandler<CoreWebView2DownloadStartingEventArgs> downloadHandler;
    EventHandler<CoreWebView2NavigationStartingEventArgs> navStartHandler;
    EventHandler<CoreWebView2NavigationCompletedEventArgs> navDoneHandler;
    EventHandler<CoreWebView2WebResourceRequestedEventArgs> resourceHandler;

    public string Selected { get; private set; }
    public string Poster { get; private set; }
    public string CookieFile { get; private set; }
    public bool IsX { get { return isX; } }

    static bool IsHttpUrl(string address) {
        Uri u;
        return Uri.TryCreate(address, UriKind.Absolute, out u) && u.UserInfo == "" &&
            (u.Scheme == "https" || u.Scheme == "http");
    }
    static bool IsXHost(string address) {
        Uri u;
        return Uri.TryCreate(address, UriKind.Absolute, out u) && u.Scheme == "https" && u.UserInfo == "" &&
            u.IsDefaultPort && (u.Host == "x.com" || u.Host == "www.x.com" || u.Host == "twitter.com" || u.Host == "www.twitter.com");
    }
    static string MediaId(string url, bool poster) {
        Uri u;
        if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https" || !u.IsDefaultPort || u.UserInfo != "" ||
            u.Host != (poster ? "pbs.twimg.com" : "video.twimg.com")) return "";
        var path = u.AbsolutePath;
        if (!poster && !Regex.IsMatch(path, @"\.(m3u8|mp4)$", RegexOptions.IgnoreCase)) return "";
        return Regex.Match(path, poster
            ? @"^/(?:ext_tw_video_thumb|amplify_video_thumb|tweet_video_thumb)/([0-9]{5,20})/"
            : @"^/(?:ext_tw_video|amplify_video|tweet_video)/([0-9]{5,20})/").Groups[1].Value;
    }
    internal static string SelectVideo(IEnumerable<string> observed, string poster, string src) {
        string key = MediaId(poster, true);
        if (key == "") key = MediaId(src, false);
        if (key == "") return null;
        return observed.Concat(new string[] { src }).Where(s => MediaId(s, false) == key)
            .OrderBy(s => new Uri(s).AbsolutePath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(s => new Uri(s).Segments.Length).FirstOrDefault();
    }
    static async Task<T> WithTimeout<T>(Task<T> task, int ms) {
        var finished = await Task.WhenAny(task, Task.Delay(ms));
        if (finished != task) throw new TimeoutException();
        return await task;
    }
    static string SafeCookieField(string v) {
        if (string.IsNullOrEmpty(v)) return "";
        return v.Replace("\t", " ").Replace("\r", "").Replace("\n", "");
    }
    static long ToUnixSeconds(DateTime dt) {
        if (dt == DateTime.MinValue || dt.Year <= 1970) return 0;
        var utc = dt.Kind == DateTimeKind.Utc ? dt : dt.ToUniversalTime();
        long s = (long)(utc - UnixEpoch).TotalSeconds;
        return s > 0 ? s : 0;
    }
    static bool IsStoreOrAppRedirect(string address) {
        Uri u;
        if (!Uri.TryCreate(address, UriKind.Absolute, out u)) return false;
        string host = u.Host.ToLowerInvariant();
        if (host == "play.google.com" || host.EndsWith(".play.google.com")
            || host == "market.android.com" || host == "apps.apple.com"
            || host == "itunes.apple.com" || host == "onelink.me" || host.EndsWith(".onelink.me"))
            return true;
        string lp = u.AbsolutePath.ToLowerInvariant();
        if ((host == "tiktok.com" || host.EndsWith(".tiktok.com")) && (lp == "/download" || lp.StartsWith("/download/")))
            return true;
        return false;
    }
    static string[] CookieUrls(string url, bool xSite) {
        if (xSite) return new string[] { "https://x.com", "https://twitter.com" };
        string dom = Motor.DomainKey(url);
        if (dom == "tiktok.com")
            return new string[] { "https://www.tiktok.com", "https://tiktok.com" };
        if (dom == "instagram.com")
            return new string[] { "https://www.instagram.com", "https://instagram.com" };
        if (dom == "reddit.com")
            return new string[] { "https://www.reddit.com", "https://reddit.com" };
        if (dom == "youtube.com")
            return new string[] { "https://www.youtube.com", "https://youtube.com", "https://accounts.google.com" };
        return new string[] { url, "https://" + dom };
    }
    static async Task<string> ExportCookiesAsync(CoreWebView2 core, string url, bool xSite, int timeoutMs) {
        var seen = new Dictionary<string, CoreWebView2Cookie>(StringComparer.Ordinal);
        string domKey = Motor.DomainKey(url);
        foreach (string probe in CookieUrls(url, xSite)) {
            try {
                var list = await WithTimeout(core.CookieManager.GetCookiesAsync(probe), timeoutMs);
                if (list == null) continue;
                foreach (var c in list) {
                    string key = c.Domain + "\t" + c.Path + "\t" + c.Name;
                    if (!seen.ContainsKey(key)) seen[key] = c;
                }
            } catch {}
        }
        if (seen.Count == 0) return null;
        if (xSite) {
            bool hasAuth = seen.Values.Any(c => c.Name == "auth_token" || c.Name == "twid");
            if (!hasAuth) return null;
        } else if (domKey == "tiktok.com") {
            bool hasAuth = seen.Values.Any(c => c.Name == "sessionid" || c.Name == "sessionid_ss" || c.Name == "sid_tt");
            if (!hasAuth) return null;
        } else if (domKey == "instagram.com") {
            bool hasAuth = seen.Values.Any(c => c.Name == "sessionid" || c.Name == "ds_user_id");
            if (!hasAuth) return null;
        } else if (domKey == "reddit.com") {
            bool hasAuth = seen.Values.Any(c => c.Name == "reddit_session" || c.Name == "token_v2");
            if (!hasAuth) return null;
        }
        var sb = new StringBuilder();
        sb.AppendLine("# Netscape HTTP Cookie File");
        sb.AppendLine("# Generado por Rifapru desde la sesion integrada");
        foreach (var c in seen.Values) {
            string dom = SafeCookieField(c.Domain);
            if (dom.Length == 0) continue;
            string includeSub = dom.StartsWith(".") ? "TRUE" : "FALSE";
            string path = SafeCookieField(string.IsNullOrEmpty(c.Path) ? "/" : c.Path);
            string secure = c.IsSecure ? "TRUE" : "FALSE";
            long expires = c.IsSession ? 0 : ToUnixSeconds(c.Expires);
            string name = SafeCookieField(c.Name);
            string val = SafeCookieField(c.Value);
            sb.Append(dom).Append('\t').Append(includeSub).Append('\t').Append(path).Append('\t')
              .Append(secure).Append('\t').Append(expires).Append('\t').Append(name).Append('\t').Append(val).Append('\n');
        }
        Directory.CreateDirectory(Motor.CookieDir);
        string dest = Path.Combine(Motor.CookieDir, Motor.DomainKey(url) + ".txt");
        string tmp = dest + ".tmp";
        File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
        if (File.Exists(dest)) File.Delete(dest);
        File.Move(tmp, dest);
        return dest;
    }

    public VisorX(Window owner, string url) : this(owner, url, null) {}

    public VisorX(Window owner, string url, Action<VisorX> onPicked) {
        if (!Motor.Valid(url)) throw new ArgumentException("El enlace no es válido.");
        post = Motor.XPost(url);
        isX = post != null;
        targetUrl = isX ? post : url;
        id = isX ? Regex.Match(post, @"/status/([0-9]+)").Groups[1].Value : "";
        this.onPicked = onPicked;
        ownerDispatcher = owner != null ? owner.Dispatcher : Dispatcher.CurrentDispatcher;

        if (owner != null) Icon = owner.Icon;
        Title = isX ? "Rifapru  ·  Sesión de X" : "Rifapru  ·  Sesión del sitio";
        Width = Math.Min(980, SystemParameters.WorkArea.Width);
        Height = Math.Min(820, SystemParameters.WorkArea.Height);
        MinWidth = 590;
        MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(243, 245, 250));

        panel = new DockPanel();
        var top = new StackPanel { Margin = new Thickness(18, 12, 18, 12) };
        DockPanel.SetDock(top, Dock.Top);
        top.Children.Add(new TextBlock { Text = targetUrl, FontWeight = FontWeights.SemiBold, FontSize = 15, TextTrimming = TextTrimming.CharacterEllipsis });
        top.Children.Add(new TextBlock {
            Text = isX
                ? "Inicia sesión en X si te lo pide (se guardará en Rifapru para futuras descargas +18). Luego pulsa «Usar este video»."
                : "Inicia sesión en el sitio si te lo pide (se guardará en Rifapru para futuras descargas). Luego pulsa «Usar sesión y analizar».",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
            FontSize = 14
        });
        panel.Children.Add(top);

        var bottom = new DockPanel { Margin = new Thickness(14, 10, 14, 10) };
        DockPanel.SetDock(bottom, Dock.Bottom);
        use = new Button {
            Content = isX ? "Usar este video" : "Usar sesión y analizar",
            Padding = new Thickness(15, 9, 15, 9),
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(Color.FromRgb(69, 82, 205)),
            Foreground = Brushes.White,
            IsEnabled = false
        };
        DockPanel.SetDock(use, Dock.Right);
        bottom.Children.Add(use);

        back = new Button { Content = isX ? "Volver al post" : "Volver al enlace", Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(8, 0, 8, 0) };
        DockPanel.SetDock(back, Dock.Right);
        bottom.Children.Add(back);

        logout = new Button { Content = "Cerrar sesión", Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 10, 0), IsEnabled = false };
        DockPanel.SetDock(logout, Dock.Right);
        bottom.Children.Add(logout);

        message = new TextBlock { Text = "Abriendo " + Motor.DomainKey(targetUrl) + "…", TextWrapping = TextWrapping.Wrap, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
        bottom.Children.Add(message);
        panel.Children.Add(bottom);

        if (!loaderReady) { CoreWebView2Environment.SetLoaderDllFolderPath(Motor.Bin); loaderReady = true; }
        web = new WebView2 {
            CreationProperties = new CoreWebView2CreationProperties {
                UserDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rifapru", "Sesion"),
                IsInPrivateModeEnabled = false,
                ProfileName = "RifapruSesion"
            }
        };
        panel.Children.Add(web);
        Content = panel;

        Loaded += async (s, e) => await Start();
        Closing += (s, e) => DetachEvents();
        Closed += (s, e) => {
            closed = true;
            media.Clear();
            var w = web;
            panel.Children.Remove(w);
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => {
                try { w.Dispose(); } catch {}
            }));
            if (picked && onPicked != null) {
                var self = this;
                ownerDispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() => onPicked(self)));
            }
        };
        back.Click += (s, e) => { if (!closed && coreRef != null) coreRef.Navigate(targetUrl); };
        logout.Click += async (s, e) => await ClearSession();
        use.Click += async (s, e) => await Pick();
    }

    void DetachEvents() {
        if (!eventsAttached || coreRef == null) return;
        eventsAttached = false;
        try {
            coreRef.NewWindowRequested -= newWindowHandler;
            coreRef.DownloadStarting -= downloadHandler;
            coreRef.NavigationStarting -= navStartHandler;
            coreRef.NavigationCompleted -= navDoneHandler;
            if (resourceHandler != null) coreRef.WebResourceRequested -= resourceHandler;
        } catch {}
    }

    async Task Start() {
        try {
            await web.EnsureCoreWebView2Async();
            if (closed) return;
            var core = web.CoreWebView2;
            coreRef = core;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;

            newWindowHandler = (s, e) => {
                e.Handled = true;
                if (!closed && e.Uri != null && e.Uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    core.Navigate(e.Uri);
            };
            downloadHandler = (s, e) => { e.Cancel = true; };
            navStartHandler = (s, e) => {
                if (!IsHttpUrl(e.Uri)) {
                    e.Cancel = true;
                    message.Text = "Solo se permiten direcciones https:// o http://.";
                } else if (IsStoreOrAppRedirect(e.Uri)) {
                    e.Cancel = true;
                    message.Text = "Desvío a tienda bloqueado. Inicia sesión aquí en modo web.";
                } else {
                    message.Text = "Cargando " + new Uri(e.Uri).Host + "…";
                }
            };
            navDoneHandler = (s, e) => {
                if (closed) return;
                use.IsEnabled = !picking && IsHttpUrl(core.Source);
                logout.IsEnabled = !picking;
                if (e.IsSuccess && IsHttpUrl(core.Source)) {
                    message.Text = isX
                        ? new Uri(core.Source).Host + "   ·   Cuando cargue el video o inicies sesión, pulsa «Usar este video»."
                        : new Uri(core.Source).Host + "   ·   Cuando inicies sesión, pulsa «Usar sesión y analizar».";
                } else {
                    message.Text = "No se pudo cargar completamente. Pulsa «" + (isX ? "Volver al post" : "Volver al enlace") + "» para reintentar.";
                }
            };

            core.NewWindowRequested += newWindowHandler;
            core.DownloadStarting += downloadHandler;
            core.NavigationStarting += navStartHandler;
            core.NavigationCompleted += navDoneHandler;

            if (isX) {
                core.AddWebResourceRequestedFilter("https://video.twimg.com/*", CoreWebView2WebResourceContext.All);
                resourceHandler = (s, e) => {
                    string url = e.Request.Uri;
                    if (MediaId(url, false) != "" && media.Count < 150 && !media.Contains(url)) media.Add(url);
                };
                core.WebResourceRequested += resourceHandler;
            }
            eventsAttached = true;
            logout.IsEnabled = true;
            core.Navigate(targetUrl);
        } catch (Exception ex) {
            if (!closed) message.Text = "No se pudo iniciar el visor integrado. " + ex.Message;
        }
    }

    async Task ClearSession() {
        if (closed || coreRef == null || picking) return;
        logout.IsEnabled = false;
        use.IsEnabled = false;
        try {
            Motor.DeleteSavedCookies(targetUrl);
            if (isX) {
                foreach (string probe in new string[] { "https://x.com", "https://twitter.com" }) {
                    var list = await WithTimeout(coreRef.CookieManager.GetCookiesAsync(probe), 4000);
                    foreach (var c in list) coreRef.CookieManager.DeleteCookie(c);
                }
            } else {
                foreach (string probe in CookieUrls(targetUrl, false)) {
                    var list = await WithTimeout(coreRef.CookieManager.GetCookiesAsync(probe), 4000);
                    foreach (var c in list) coreRef.CookieManager.DeleteCookie(c);
                }
            }
            media.Clear();
            message.Text = "Sesión eliminada. Recargando…";
            coreRef.Navigate(targetUrl);
        } catch {
            if (!closed) message.Text = "No se pudo borrar la sesión actual.";
        } finally {
            if (!closed) { logout.IsEnabled = true; use.IsEnabled = true; }
        }
    }

    async Task Pick() {
        if (closed || picking || coreRef == null) return;
        picking = true;
        use.IsEnabled = false;
        logout.IsEnabled = false;
        message.Text = "Guardando sesión y detectando video…";
        try {
            var core = coreRef;
            string savedCookies = null;
            try {
                savedCookies = await ExportCookiesAsync(core, targetUrl, isX, 5000);
            } catch {}
            if (closed) return;

            string selectedUrl = null;
            string posterUrl = null;

            if (isX && IsXHost(core.Source) && Regex.IsMatch(new Uri(core.Source).AbsolutePath, @"/status/" + id + @"(?:/|$)")) {
                try {
                    string js = @"(() => {
                        const article = Array.from(document.querySelectorAll('article')).find(a =>
                            Array.from(a.querySelectorAll('time')).some(t => {
                                const anchor = t.closest('a');
                                return anchor && anchor.pathname && anchor.pathname.endsWith('/status/" + id + @"');
                            }));
                        const videos = Array.from((article || document).querySelectorAll('video')).filter(v => {
                            const r = v.getBoundingClientRect();
                            return r.width > 0 && r.height > 0 && r.bottom > 0 && r.top < innerHeight &&
                                (v.readyState >= 1 || v.currentTime > 0) && !v.mediaKeys && (article || !v.closest('article'));
                        });
                        const playing = videos.filter(v => !v.paused);
                        const v = playing.length >= 1 ? playing[0] : videos.length >= 1 ? videos[0] : null;
                        if (!v) return null;
                        const player = v.closest('[data-testid=videoPlayer]');
                        const img = player ? player.querySelector('img') : null;
                        const poster = v.poster || (img ? img.src : '') || '';
                        const played = performance.getEntriesByType('resource').filter(r =>
                            r.name && r.name.startsWith('https://video.twimg.com/') && /\.(m3u8|mp4)(\?|$)/i.test(r.name)
                        ).map(r => r.name).slice(-100);
                        return [poster, v.currentSrc || ''].concat(played);
                    })()";
                    string result = await WithTimeout(core.ExecuteScriptAsync(js), 4000);
                    if (!closed && !string.IsNullOrEmpty(result) && result != "null") {
                        var pair = new JavaScriptSerializer().Deserialize<string[]>(result);
                        if (pair != null && pair.Length >= 2) {
                            selectedUrl = SelectVideo(media.Concat(pair.Skip(2)), pair[0], pair[1]);
                            if (MediaId(pair[0], true) != "") posterUrl = pair[0];
                        }
                    }
                } catch {}
            }
            if (closed) return;

            if (savedCookies != null || selectedUrl != null) {
                CookieFile = savedCookies;
                Selected = selectedUrl;
                Poster = posterUrl;
                picked = true;
                Close();
                return;
            }

            message.Text = isX
                ? "Inicia sesión en X o deja visible el video de la publicación antes de pulsar «Usar este video»."
                : "Inicia sesión en el sitio antes de pulsar «Usar sesión y analizar».";
        } catch (Exception) {
            if (!closed) message.Text = "No se pudo leer la sesión del sitio. Inténtalo de nuevo.";
        } finally {
            picking = false;
            if (!closed) { use.IsEnabled = true; logout.IsEnabled = true; }
        }
    }
}
