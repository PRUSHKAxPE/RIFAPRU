using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Json = System.Collections.Generic.Dictionary<string,object>;

class Calidad {
    public int W, H, MaxHeight;
    public override string ToString() {
        return H == 0 ? "Mejor disponible" :
            (W == 0 ? H + "p" : Math.Min(W,H) + "p   ·   " + W + " × " + H);
    }
    public string Selector {
        get {
            if (H == 0) {
                if (MaxHeight > 0) return "b[protocol^=http][height>=" + MaxHeight + "]/bv*+ba/b/bv";
                return "bv*+ba/b/bv";
            }
            string f = (W > 0 ? "[width=" + W + "]" : "") + "[height=" + H + "]";
            return "b[protocol^=http]" + f + "/bv" + f + "+ba/b" + f + "/bv" + f;
        }
    }
}

partial class Motor {
    public static readonly string Bin = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "motor");
    public static readonly string CookieDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rifapru", "cookies");
    static readonly string CacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rifapru", "cache");
    static readonly string Node = FindNode();
    static readonly HttpClient apiHttp = CreateApiClient();

    static HttpClient CreateApiClient() {
        try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch {}
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(6), MaxResponseContentBufferSize = 4000000 };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Rifapru/1.2");
        return client;
    }

    static string FindNode() {
        string[] candidates = new string[] {
            Path.Combine(Bin, "node.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"nodejs\node.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"nodejs\node.exe")
        };
        foreach (string c in candidates) {
            if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c;
        }
        try {
            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string part in pathEnv.Split(';')) {
                string dir = part.Trim().Trim('"');
                if (dir.Length == 0) continue;
                string full = Path.Combine(dir, "node.exe");
                if (File.Exists(full)) return full;
            }
        } catch {}
        return "";
    }

    public static string Value(Json info, string key) {
        object o;
        return info != null && info.TryGetValue(key, out o) && o != null ? o.ToString() : "";
    }
    static int Integer(Json info, string key) {
        int n;
        return int.TryParse(Value(info,key),out n) ? n : 0;
    }
    public static List<Calidad> Choices(Json info) {
        var choices = new List<Calidad>();
        int maxH = 0;
        bool hasDirectMax = false;
        object raw;
        if (info.TryGetValue("formats",out raw) && raw is System.Collections.IEnumerable) {
            var rows = ((System.Collections.IEnumerable)raw).OfType<Json>().ToList();
            foreach (Json f in rows) {
                int h = Integer(f,"height"), w = Integer(f,"width");
                if (h <= 0 || Value(f,"vcodec") == "none" || Value(f,"has_drm") == "True") continue;
                if (h > maxH) maxH = h;
                if (!choices.Any(c => c.H == h && c.W == w)) choices.Add(new Calidad {H=h,W=w});
            }
            if (maxH > 0) {
                foreach (Json f in rows) {
                    int h = Integer(f,"height");
                    string vcodec = Value(f,"vcodec");
                    string acodec = Value(f,"acodec");
                    string proto = Value(f,"protocol");
                    if (h >= maxH && vcodec != "none" && acodec != "none" && Value(f,"has_drm") != "True"
                        && proto.StartsWith("http", StringComparison.OrdinalIgnoreCase)) {
                        hasDirectMax = true;
                        break;
                    }
                }
            }
        }
        choices = choices.OrderByDescending(c => (long)c.W*c.H).ThenByDescending(c=>c.H).ToList();
        choices.Insert(0, hasDirectMax ? new Calidad { MaxHeight = maxH } : new Calidad());
        return choices;
    }
    public static bool Valid(string url) {
        Uri u;
        return !string.IsNullOrEmpty(url) && !url.Any(char.IsWhiteSpace) && !url.Contains("\"") && Uri.TryCreate(url,UriKind.Absolute,out u)
            && (u.Scheme=="https" || u.Scheme=="http") && !string.IsNullOrEmpty(u.Host) && u.UserInfo=="";
    }
    public static string DomainKey(string url) {
        Uri u;
        if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return "sitio";
        string host = u.Host.ToLowerInvariant().TrimEnd('.');
        if (Regex.IsMatch(host, @"^(?:.+\.)?(?:twitter|x|fxtwitter|vxtwitter|fixupx|fixvx|twittpr)\.com$"))
            return "x.com";
        if (host == "youtu.be" || host == "youtube.com" || host.EndsWith(".youtube.com"))
            return "youtube.com";
        if (host == "redd.it" || host == "reddit.com" || host.EndsWith(".reddit.com"))
            return "reddit.com";
        if (host == "fb.watch" || host == "facebook.com" || host.EndsWith(".facebook.com"))
            return "facebook.com";
        string[] parts = host.Split('.');
        string key = host;
        if (parts.Length >= 3) {
            string lastTwo = parts[parts.Length - 2] + "." + parts[parts.Length - 1];
            string[] compound = new string[] { "co.uk", "com.mx", "com.br", "com.ar", "com.pe", "com.co", "com.es", "org.uk", "com.au" };
            if (compound.Contains(lastTwo))
                key = parts[parts.Length - 3] + "." + lastTwo;
            else
                key = lastTwo;
        }
        key = Regex.Replace(key, @"[^a-z0-9.-]+", "");
        return key.Length == 0 ? "sitio" : key;
    }
    public static string SavedCookieFile(string url) {
        try {
            string path = Path.Combine(CookieDir, DomainKey(url) + ".txt");
            if (File.Exists(path) && new FileInfo(path).Length > 30) return path;
        } catch {}
        return null;
    }
    public static void DeleteSavedCookies(string url) {
        try {
            string path = Path.Combine(CookieDir, DomainKey(url) + ".txt");
            if (File.Exists(path)) File.Delete(path);
        } catch {}
    }
    public static List<string> CookieArgs(string url, int sesion, string customCookieFile, string overrideCookieFile) {
        var args = new List<string>();
        if (!string.IsNullOrEmpty(overrideCookieFile) && File.Exists(overrideCookieFile)) {
            args.AddRange(new string[] { "--cookies", overrideCookieFile });
            return args;
        }
        if (sesion == 0) {
            string saved = SavedCookieFile(url);
            if (saved != null) args.AddRange(new string[] { "--cookies", saved });
            return args;
        }
        if (sesion >= 2 && sesion < Preferencias.Navegadores.Length && Preferencias.Navegadores[sesion] != "") {
            args.AddRange(new string[] { "--cookies-from-browser", Preferencias.Navegadores[sesion] });
            return args;
        }
        if (sesion == 6 && !string.IsNullOrEmpty(customCookieFile) && File.Exists(customCookieFile)) {
            args.AddRange(new string[] { "--cookies", customCookieFile });
            return args;
        }
        return args;
    }
    public static bool IsAuthOrAgeError(string msg) {
        if (string.IsNullOrEmpty(msg)) return false;
        string t = msg.ToLowerInvariant();
        string[] tokens = new string[] {
            "login", "sign in", "age", "nsfw", "sensitive", "cookies",
            "authentication", "confirm your age", "verify your", "inappropriate",
            "logged-in", "18+", "protected", "private", "no video could be found"
        };
        foreach (string k in tokens) {
            if (t.Contains(k)) return true;
        }
        return false;
    }
    public static bool IsBlockOr403Error(string msg) {
        if (string.IsNullOrEmpty(msg)) return false;
        string t = msg.ToLowerInvariant();
        string[] tokens = new string[] { "403", "forbidden", "impersonat", "cloudflare", "challenge", "bot", "tls" };
        foreach (string k in tokens) {
            if (t.Contains(k)) return true;
        }
        return false;
    }
    public static bool IsCookieDbError(string msg) {
        if (string.IsNullOrEmpty(msg)) return false;
        string t = msg.ToLowerInvariant();
        string[] tokens = new string[] { "could not copy", "failed to decrypt", "dpapi", "cookie database", "cookies-from-browser" };
        foreach (string k in tokens) {
            if (t.Contains(k)) return true;
        }
        return false;
    }
    static List<string> Base(string url, bool list = false) {
        if (!Valid(url)) throw new ArgumentException("Usa un enlace completo que empiece por https:// o http://.");
        foreach (string exe in new [] {"yt-dlp.exe","ffmpeg.exe","ffprobe.exe"})
            if (!File.Exists(Path.Combine(Bin,exe))) throw new FileNotFoundException(
                "Falta motor\\"+exe+". Reinstala Rifapru para poder "+(exe=="yt-dlp.exe"?"analizar los enlaces.":"convertir, combinar o recortar archivos."));
        var a = new List<string> {"--ignore-config","--no-plugin-dirs","--encoding","utf-8",
            "--ffmpeg-location", Bin, "--socket-timeout","22",
            "--retries","3","--extractor-retries","2","--no-colors","--no-js-runtimes"};
        try {
            Directory.CreateDirectory(CacheDir);
            a.AddRange(new string[] { "--cache-dir", CacheDir });
        } catch {
            a.Add("--no-cache-dir");
        }
        a.AddRange(list?new[]{"--yes-playlist","--flat-playlist"}:new[]{"--no-playlist","--playlist-items","1"});
        if (!string.IsNullOrEmpty(Node) && File.Exists(Node)) a.AddRange(new [] {"--js-runtimes","node:"+Node});
        if (url.StartsWith("https://video.twimg.com/", StringComparison.OrdinalIgnoreCase))
            a.AddRange(new string[] { "--add-header", "Referer:https://x.com/" });
        return a;
    }
    // Los argumentos van directamente a CreateProcess, sin intérprete de comandos.
    static string Quote(string arg) {
        if (arg.Contains("\"")) throw new ArgumentException("Carácter no admitido en la ruta.");
        return "\"" + arg + new string('\\',arg.Length-arg.TrimEnd('\\').Length)+"\"";
    }
    static void Stop(Process p) {
        try {
            if (p.HasExited) return;
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"taskkill.exe"),
                "/T /F /PID "+p.Id) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true };
            using (var kill = Process.Start(psi)) kill.WaitForExit(4000);
        } catch {}
        try { if (!p.HasExited) p.Kill(); } catch {}
    }
    static Task<string> Run(List<string> args, CancellationToken token, IProgress<string> progress) {
        return Task.Run(() => {
            token.ThrowIfCancellationRequested();
            using (var p = new Process()) {
                p.StartInfo = new ProcessStartInfo(Path.Combine(Bin,"yt-dlp.exe"),string.Join(" ",args.Select(Quote))) {
                    UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=Bin,
                    RedirectStandardOutput=true, RedirectStandardError=true, StandardOutputEncoding=Encoding.UTF8,
                    StandardErrorEncoding=Encoding.UTF8
                };
                string data = null;
                var errors = new StringBuilder();
                p.OutputDataReceived += (sender,e) => {
                    if (e.Data==null) return;
                    if (e.Data.StartsWith("{")) data=e.Data;
                    else if (progress!=null && e.Data.StartsWith("PROG|")) progress.Report(e.Data);
                };
                p.ErrorDataReceived += (sender,e) => {
                    if (e.Data==null) return;
                    if (e.Data.StartsWith("PROG|")) {
                        if (progress!=null) progress.Report(e.Data);
                        return;
                    }
                    if (errors.Length>6000) errors.Clear();
                    errors.AppendLine(e.Data);
                };
                p.Start();
                using (token.Register(() => Stop(p))) {
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    p.WaitForExit();
                }
                token.ThrowIfCancellationRequested();
                if (p.ExitCode!=0 || string.IsNullOrEmpty(data))
                    throw new InvalidOperationException(errors.Length>0 ? errors.ToString().Trim() : "El sitio no devolvió un video descargable.");
                return data;
            }
        },token);
    }
    static JavaScriptSerializer JsonReader() {
        return new JavaScriptSerializer { MaxJsonLength=64*1024*1024,RecursionLimit=150 };
    }
    public static string XPost(string url) {
        if (!Valid(url)) return null;
        var uri=new Uri(url);
        if (!uri.IsDefaultPort || !Regex.IsMatch(uri.Host,@"^(?:(?:www|mobile|m)\.)?(?:twitter|x|fxtwitter|vxtwitter|fixupx|fixvx|twittpr)\.com$",RegexOptions.IgnoreCase)) return null;
        var m=Regex.Match(uri.AbsolutePath,@"^/([A-Za-z0-9_]{1,30}|i/web)/status(?:es)?/([0-9]{5,20})(/(?:video|photo)/[1-4])?/?$",RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        string user = m.Groups[1].Value;
        if (string.Equals(user, "i/web", StringComparison.OrdinalIgnoreCase)) user = "i";
        string tail = m.Groups[3].Value;
        if (!tail.StartsWith("/video/", StringComparison.OrdinalIgnoreCase)) tail = "";
        else tail = tail.ToLowerInvariant();
        return "https://x.com/" + user + "/status/" + m.Groups[2].Value + tail;
    }

    static string FormatDuration(double secs) {
        if (secs <= 0) return "";
        int total = (int)Math.Round(secs);
        if (total >= 3600) return string.Format("{0}:{1:00}:{2:00}", total / 3600, total / 60 % 60, total % 60);
        return string.Format("{0}:{1:00}", total / 60, total % 60);
    }

    static async Task<string> GetStringWithToken(string url, CancellationToken token) {
        using (var req = new HttpRequestMessage(HttpMethod.Get, url))
        using (var resp = await apiHttp.SendAsync(req, token).ConfigureAwait(false)) {
            if (!resp.IsSuccessStatusCode) return null;
            return await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
        }
    }

    static Json BuildXApiResult(string videoUrl, string thumb, int width, int height, double durationSec,
        string id, string title, string uploader, string uploaderId, string description,
        object likes, object replies, object timestamp) {
        if (string.IsNullOrEmpty(videoUrl) || !videoUrl.StartsWith("https://video.twimg.com/", StringComparison.OrdinalIgnoreCase))
            return null;
        var format = new Json {
            { "format_id", "vx-mp4" },
            { "ext", "mp4" },
            { "width", width },
            { "height", height },
            { "vcodec", "h264" },
            { "acodec", "aac" },
            { "protocol", "https" }
        };
        var info = new Json {
            { "title", string.IsNullOrWhiteSpace(title) ? "Video de X · " + id : title },
            { "uploader", uploader ?? "" },
            { "uploader_id", uploaderId ?? "" },
            { "id", id ?? "" },
            { "extractor", "twitter" },
            { "thumbnail", thumb ?? "" },
            { "duration", durationSec },
            { "duration_string", FormatDuration(durationSec) },
            { "description", description ?? "" },
            { "like_count", likes },
            { "comment_count", replies },
            { "timestamp", timestamp },
            { "formats", new List<Json> { format } },
            { "_svDirectUrl", videoUrl },
            { "_svReferer", "https://x.com/" }
        };
        return info;
    }

    static async Task<Json> TryPublicXApi(string post, CancellationToken token) {
        var m = Regex.Match(post ?? "", @"^https://x\.com/([A-Za-z0-9_]+)/status/([0-9]+)(?:/video/([1-4]))?$", RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        string user = m.Groups[1].Value;
        string id = m.Groups[2].Value;
        int index = 0;
        if (m.Groups[3].Success) int.TryParse(m.Groups[3].Value, out index);
        if (index > 0) index--;

        // 1. VxTwitter
        try {
            string vxUrl = "https://api.vxtwitter.com/" + Uri.EscapeDataString(user) + "/status/" + id;
            string body = await GetStringWithToken(vxUrl, token).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(body) && body.TrimStart().StartsWith("{")) {
                var data = JsonReader().Deserialize<Json>(body);
                var videos = Rows(data, "media_extended").Where(r => {
                    string tp = Value(r, "type").ToLowerInvariant();
                    string u = Value(r, "url");
                    return (tp == "video" || tp == "gif") && u.StartsWith("https://video.twimg.com/", StringComparison.OrdinalIgnoreCase);
                }).ToList();
                if (videos.Count > 0) {
                    var picked = videos[index < videos.Count ? index : 0];
                    int w = 0, h = 0;
                    object sizeObj;
                    if (picked.TryGetValue("size", out sizeObj) && sizeObj is Json) {
                        var sz = (Json)sizeObj;
                        w = Integer(sz, "width");
                        h = Integer(sz, "height");
                    }
                    double dur = Number(picked, "duration_millis") / 1000.0;
                    string text = Value(data, "text");
                    string authorName = Value(data, "user_name");
                    string authorHandle = Value(data, "user_screen_name");
                    string title = string.IsNullOrEmpty(authorHandle) ? text : authorHandle + " - " + text;
                    if (title.Length > 110) title = title.Substring(0, 110).Trim();
                    object likes = data.ContainsKey("likes") ? data["likes"] : null;
                    object replies = data.ContainsKey("replies") ? data["replies"] : null;
                    object ts = data.ContainsKey("date_epoch") ? data["date_epoch"] : null;
                    var built = BuildXApiResult(Value(picked, "url"), Value(picked, "thumbnail_url"), w, h, dur,
                        id, title, authorName, authorHandle, text, likes, replies, ts);
                    if (built != null) return built;
                }
            }
        } catch (OperationCanceledException) { throw; }
          catch {}

        // 2. FxTwitter
        try {
            string fxUrl = "https://api.fxtwitter.com/" + Uri.EscapeDataString(user) + "/status/" + id;
            string body = await GetStringWithToken(fxUrl, token).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(body) && body.TrimStart().StartsWith("{")) {
                var root = JsonReader().Deserialize<Json>(body);
                object tweetObj;
                if (root.TryGetValue("tweet", out tweetObj) && tweetObj is Json) {
                    var tweet = (Json)tweetObj;
                    object mediaObj;
                    if (tweet.TryGetValue("media", out mediaObj) && mediaObj is Json) {
                        var media = (Json)mediaObj;
                        var videos = Rows(media, "videos").Where(r =>
                            Value(r, "url").StartsWith("https://video.twimg.com/", StringComparison.OrdinalIgnoreCase)).ToList();
                        if (videos.Count > 0) {
                            var picked = videos[index < videos.Count ? index : 0];
                            int w = Integer(picked, "width");
                            int h = Integer(picked, "height");
                            double dur = Number(picked, "duration");
                            string text = Value(tweet, "text");
                            string authorName = "", authorHandle = "";
                            object authorObj;
                            if (tweet.TryGetValue("author", out authorObj) && authorObj is Json) {
                                var author = (Json)authorObj;
                                authorName = Value(author, "name");
                                authorHandle = Value(author, "screen_name");
                            }
                            string title = string.IsNullOrEmpty(authorHandle) ? text : authorHandle + " - " + text;
                            if (title.Length > 110) title = title.Substring(0, 110).Trim();
                            object likes = tweet.ContainsKey("likes") ? tweet["likes"] : null;
                            object replies = tweet.ContainsKey("replies") ? tweet["replies"] : null;
                            object ts = tweet.ContainsKey("created_timestamp") ? tweet["created_timestamp"] : null;
                            var built = BuildXApiResult(Value(picked, "url"), Value(picked, "thumbnail_url"), w, h, dur,
                                id, title, authorName, authorHandle, text, likes, replies, ts);
                            if (built != null) return built;
                        }
                    }
                }
            }
        } catch (OperationCanceledException) { throw; }
          catch {}

        return null;
    }

    public static async Task<Json> Analyze(string url, CancellationToken token, IProgress<string> progress = null,
        int sesion = 0, string customCookieFile = null, string overrideCookieFile = null) {
        var post = XPost(url);
        url = post ?? url;
        var u = new Uri(url);
        bool list = (u.Host=="youtube.com" || u.Host.EndsWith(".youtube.com") || u.Host=="youtu.be")
            && (u.AbsolutePath.TrimEnd('/')=="/playlist" || Regex.IsMatch(u.Query,@"[?&]list=[^&]+"));
        var baseArgs = Base(url, list);
        var cookieArgs = CookieArgs(url, sesion, customCookieFile, overrideCookieFile);
        bool usedBrowserCookies = cookieArgs.Contains("--cookies-from-browser");
        bool usedAnyCookies = cookieArgs.Count > 0;
        bool usedImpersonate = false;

        var attempt = new List<string>(baseArgs);
        attempt.AddRange(cookieArgs);
        attempt.AddRange(new string[] { list?"--dump-single-json":"--dump-json", "--skip-download", "--", url });

        string line = null;
        InvalidOperationException firstError = null;
        bool cookieDbFailed = false;
        try {
            line = await Run(attempt, token, null).ConfigureAwait(false);
        } catch (InvalidOperationException first) {
            firstError = first;
            cookieDbFailed = IsCookieDbError(first.Message) && usedBrowserCookies;
        }

        if (line == null && cookieDbFailed) {
            var noCookies = new List<string>(baseArgs);
            noCookies.AddRange(new string[] { list?"--dump-single-json":"--dump-json", "--skip-download", "--", url });
            try {
                line = await Run(noCookies, token, null).ConfigureAwait(false);
                usedAnyCookies = false;
            } catch (InvalidOperationException second) {
                throw new InvalidOperationException(firstError.Message + "\n\nSin cookies del navegador:\n" + second.Message);
            }
        }

        if (line == null && firstError != null) {
            string errMsg = firstError.Message;
            bool isRateOrDrm = errMsg.Contains("429") || errMsg.Contains("DRM");

            if (post != null && !isRateOrDrm) {
                if (!usedAnyCookies && sesion != 1) {
                    string saved = SavedCookieFile(post);
                    if (saved != null) {
                        var withSaved = new List<string>(baseArgs);
                        withSaved.AddRange(new string[] { "--cookies", saved, list?"--dump-single-json":"--dump-json", "--skip-download", "--", url });
                        try {
                            line = await Run(withSaved, token, null).ConfigureAwait(false);
                        } catch (InvalidOperationException) {}
                    }
                }
                if (line == null) {
                    if (progress != null) progress.Report("Probando fuente pública alternativa de X…");
                    var apiInfo = await TryPublicXApi(post, token).ConfigureAwait(false);
                    if (apiInfo != null) return apiInfo;
                    throw firstError;
                }
            } else if (post == null && !isRateOrDrm) {
                if (!usedAnyCookies && sesion != 1 && IsAuthOrAgeError(errMsg)) {
                    string saved = SavedCookieFile(url);
                    if (saved != null) {
                        var withSaved = new List<string>(baseArgs);
                        withSaved.AddRange(new string[] { "--cookies", saved, list?"--dump-single-json":"--dump-json", "--skip-download", "--", url });
                        try {
                            line = await Run(withSaved, token, null).ConfigureAwait(false);
                        } catch (InvalidOperationException) {}
                    }
                }
                if (line == null && IsBlockOr403Error(errMsg)) {
                    if (progress != null) progress.Report("Reintentando con compatibilidad de navegador…");
                    var impArgs = new List<string>(baseArgs);
                    impArgs.AddRange(cookieArgs);
                    impArgs.AddRange(new string[] { "--impersonate", "chrome", list?"--dump-single-json":"--dump-json", "--skip-download", "--", url });
                    try {
                        line = await Run(impArgs, token, null).ConfigureAwait(false);
                        usedImpersonate = true;
                    } catch (InvalidOperationException) {
                        throw firstError;
                    }
                }
                if (line == null) throw firstError;
            } else {
                throw firstError;
            }
        }

        var info = JsonReader().Deserialize<Json>(line);
        if (usedImpersonate) info["_svImpersonate"] = true;
        if (!list && !info.ContainsKey("entries")) info["_svRawJson"] = line;
        if (Value(info,"is_live")=="True") throw new ArgumentException("Es una emisión en directo. Usa el enlace de una grabación.");
        if (info.ContainsKey("entries") && Tracks(info).Count==0)
            throw new ArgumentException("Esta lista está vacía o no contiene pistas accesibles.");
        return info;
    }
    public class Result {
        public string FilePath, Note;
    }
    static string SafeName(string value,int length){
        string name=Regex.Replace(value,@"[\x00-\x1f\\/:*?""<>|]+"," ").Trim();
        if(name.Length>length)name=name.Substring(0,length);
        if(name.Length>0 && char.IsHighSurrogate(name[name.Length-1]))name=name.Substring(0,name.Length-1);
        name=name.Trim(' ','.');
        if(name=="")return "Rifapru";
        return Regex.IsMatch(name,@"^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)",RegexOptions.IgnoreCase)?"_"+name:name;
    }
    public static async Task<Result> Save(string url,string folder,Pedido request,Json info,IProgress<string> progress,CancellationToken token,string post=null){
        string album=Value(info,"title");
        if(request.Pistas.Count==0)
            return await One(url,folder,request,info,progress,token,post,"",0).ConfigureAwait(false);
        if(request.Album)folder=Path.Combine(folder,SafeName(album,60));
        int done=0,index=0;
        var notes=new List<string>();
        foreach(var item in request.Pistas){
            token.ThrowIfCancellationRequested();
            string link="https://www.youtube.com/watch?v="+item.Id;
            progress.Report("ITEM|"+(++index)+" de "+request.Pistas.Count);
            try{
                var result=await One(link,folder,request,null,progress,token,null,album,item.Numero).ConfigureAwait(false);
                done++;
                if(result.Note!="")notes.Add(item+" · "+result.Note);
            }catch(InvalidOperationException ex){
                token.ThrowIfCancellationRequested();
                notes.Add(item+" · "+ex.Message);
            }catch(ArgumentException ex){notes.Add(item+" · "+ex.Message);}
        }
        if(done==0)throw new InvalidOperationException(string.Join("\n",notes.Take(5)));
        return new Result { FilePath=folder+(notes.Count==0?"":"\n\n"+string.Join("\n",notes)),
            Note=done+" de "+request.Pistas.Count+" archivos guardados."+(notes.Count>0?" Revisa los detalles.":"") };
    }
    static void AddSubs(List<string> args,string[] codes,bool auto){
        if(codes.Length==0)return;
        args.AddRange(new[]{auto?"--write-auto-subs":"--write-subs","--sub-langs",string.Join(",",codes),"--sub-format","vtt/srt/ass"});
    }
    static async Task<Result> One(string url,string folder,Pedido o,Json preview,IProgress<string> progress,
            CancellationToken token,string post,string album,int number){
        string directUrl = preview != null ? Value(preview, "_svDirectUrl") : "";
        string targetUrl = !string.IsNullOrEmpty(directUrl) ? directUrl : (XPost(url) ?? url);
        var a = Base(targetUrl);
        a.AddRange(CookieArgs(url, o.Sesion, o.Cookies, o.OverrideCookies));
        if (preview != null && Value(preview, "_svImpersonate") == "True")
            a.AddRange(new string[] { "--impersonate", "chrome" });
        if (!string.IsNullOrEmpty(directUrl) && !a.Contains("Referer:https://x.com/")) {
            string referer = Value(preview, "_svReferer");
            if (referer != "") a.AddRange(new string[] { "--add-header", "Referer:" + referer });
        }
        var langs = o.Idiomas;
        if (preview == null && langs.Count > 0) {
            preview = await Analyze(url, token, null, o.Sesion, o.Cookies, o.OverrideCookies).ConfigureAwait(false);
            langs = MatchLanguages(langs, Languages(preview).Keys);
        }
        var manual = langs.Where(c=>c.StartsWith("m:")).Select(c=>c.Substring(2)).ToArray();
        var auto = langs.Where(c=>c.StartsWith("a:")).Select(c=>c.Substring(2)).ToArray();
        var notes = new List<string>();
        Directory.CreateDirectory(folder);
        string uid = Guid.NewGuid().ToString("N");
        string dir = Path.GetFullPath(Path.Combine(folder,".rifapru-"+uid));
        Directory.CreateDirectory(dir);
        try {
            string path = dir.Replace("%","%%");
            if (manual.Length > 0 && auto.Length > 0) {
                var extra = new List<string>(a);
                AddSubs(extra, auto, true);
                extra.AddRange(new[]{"--skip-download","--no-simulate","--print","%(.{id})j","-P",path,"-o","auto.%(ext)s","--",targetUrl});
                try { await Run(extra, token, null).ConfigureAwait(false); }
                catch (InvalidOperationException) { notes.Add("No se pudieron obtener todos los subtítulos automáticos."); }
            }
            if (manual.Length > 0) AddSubs(a, manual, false); else AddSubs(a, auto, true);
            string selector = !string.IsNullOrEmpty(directUrl) ? (o.Audio ? "ba/b" : "b/bv*+ba/bv") : o.Selector;
            a.AddRange(new[]{"-N","8","--buffer-size","16K",
                "--no-simulate","--windows-filenames","--no-overwrites","--newline","--progress",
                "--progress-delta","0.3","--progress-template","download:PROG|%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s",
                "--progress-template","postprocess:PROG|post","--print",
                "after_move:%(.{filepath,width,height,ext,fps,vcodec,acodec,format_id,title,id,extractor,uploader,uploader_id,channel,channel_id,artist,creator,album,track,track_number,duration,description,upload_date,timestamp,view_count,like_count,comment_count,tags,categories,license,language})j",
                "-P",path,"-o","source.%(ext)s","-f",selector,"--match-filter","!is_live"});
            if (!o.Audio && o.Formato == 1) a.AddRange(new[]{"-S","res,ext:mp4:m4a,vcodec:h264,acodec:aac","--merge-output-format","mp4","--remux-video","mp4"});
            if (!o.Audio && o.Formato == 2) a.AddRange(new[]{"--merge-output-format","mkv","--remux-video","mkv"});
            if (o.Imagen || (o.Audio && o.Arte)) a.Add("--write-thumbnail");

            string rawJson = (preview != null && string.IsNullOrEmpty(directUrl) && manual.Length == 0 && auto.Length == 0)
                ? Value(preview, "_svRawJson") : "";
            string dlOutput = null;

            if (!string.IsNullOrEmpty(rawJson)) {
                string infoPath = Path.Combine(dir, "info.json");
                File.WriteAllText(infoPath, rawJson, new UTF8Encoding(false));
                var cachedArgs = new List<string>(a);
                cachedArgs.AddRange(new string[] { "--load-info-json", infoPath });
                try {
                    dlOutput = await Run(cachedArgs, token, progress).ConfigureAwait(false);
                } catch (InvalidOperationException) {
                    token.ThrowIfCancellationRequested();
                    foreach (string partial in Directory.GetFiles(dir, "source.*")) {
                        try { File.Delete(partial); } catch {}
                    }
                }
            }

            if (dlOutput == null) {
                var liveArgs = new List<string>(a);
                liveArgs.AddRange(new string[] { "--", targetUrl });
                bool usedImp = liveArgs.Contains("--impersonate");
                for (int attempt = 0; attempt < 3; attempt++) {
                    InvalidOperationException dlErr = null;
                    try {
                        dlOutput = await Run(liveArgs, token, progress).ConfigureAwait(false);
                        break;
                    } catch (InvalidOperationException ex) {
                        token.ThrowIfCancellationRequested();
                        dlErr = ex;
                    }
                    string low = dlErr.Message.ToLowerInvariant();
                    bool retryable = IsBlockOr403Error(dlErr.Message) || low.Contains("unable to download webpage");
                    if (!retryable || attempt == 2) throw dlErr;
                    foreach (string partial in Directory.GetFiles(dir, "source.*")) {
                        try { File.Delete(partial); } catch {}
                    }
                    if (!usedImp) {
                        liveArgs.InsertRange(0, new string[] { "--impersonate", "chrome" });
                        usedImp = true;
                    }
                    await Task.Delay(1500, token).ConfigureAwait(false);
                }
            }

            var json = JsonReader();
            var data = json.Deserialize<Json>(dlOutput);
            string source = Value(data,"filepath");
            if (!File.Exists(source) || !string.Equals(Path.GetDirectoryName(Path.GetFullPath(source)),dir,StringComparison.OrdinalIgnoreCase))
                throw new IOException("No se encontró el archivo descargado.");
            var actual = new Json();
            foreach (string key in "filepath width height ext fps vcodec acodec format_id".Split(' ')) {
                if (data.ContainsKey(key)) { actual[key] = data[key]; data.Remove(key); }
            }
            if (!string.IsNullOrEmpty(directUrl) && preview != null) {
                foreach (string key in new string[] { "title","uploader","uploader_id","description","id","like_count","comment_count","timestamp","extractor" }) {
                    object val;
                    if (preview.TryGetValue(key, out val) && val != null && val.ToString() != "") data[key] = val;
                }
            } else if (post != null) {
                data["title"] = "X " + Regex.Match(post, @"/status/([0-9]+)").Groups[1].Value;
            }
            progress.Report("PROG|post");
            string output = await Task.Run(()=>ProcessMedia(dir,Path.GetFileName(source),data,actual,o,album,number,notes,token),token).ConfigureAwait(false);
            string stem = (o.Album?number.ToString("D2")+" - ":"")+SafeName(Value(data,"title"),85)+" - "+uid.Substring(0,8);
            string final = Path.Combine(folder,stem+output.Substring(5));
            if (o.JSON) {
                Uri origin = new Uri(post ?? url);
                data["source"] = origin.Host.EndsWith(".youtube.com")||origin.Host=="youtube.com"||origin.Host=="youtu.be"
                    ?"https://www.youtube.com/watch?v="+Uri.EscapeDataString(Value(data,"id")):origin.GetLeftPart(UriPartial.Path);
                if (o.Album) { data["album"]=album; data["track_number"]=number; }
                if (o.Fin>0) { data["start"]=o.Inicio; data["end"]=o.Fin; }
                actual["filepath"] = Path.GetFileName(final);
                actual["bytes"] = new FileInfo(Path.Combine(dir,output)).Length;
                data["saved_utc"] = DateTime.UtcNow.ToString("o");
                data[o.Audio?"audio":"video"] = actual;
                File.WriteAllText(Path.Combine(dir,"video.json"),json.Serialize(data),new UTF8Encoding(false));
            }
            token.ThrowIfCancellationRequested();
            File.Move(Path.Combine(dir,output),final);
            foreach (var extra in Directory.GetFiles(dir,"video.*")) {
                try { File.Move(extra,Path.Combine(folder,stem+Path.GetFileName(extra).Substring(5))); }
                catch (IOException ex) { notes.Add("No se pudo guardar un extra. "+ex.Message); }
            }
            return new Result{FilePath=final,Note=string.Join(" ",notes)};
        } finally {
            // Solo los temporales de este trabajo. No se recorren subdirectorios.
            try { foreach (string f in Directory.GetFiles(dir)) File.Delete(f); Directory.Delete(dir,false); }
            catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
    }
}
