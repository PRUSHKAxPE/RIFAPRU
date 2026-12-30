package app.rifapru.video;

import android.app.AlertDialog;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.net.Uri;
import android.provider.Settings;
import android.view.ViewGroup;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import android.widget.ScrollView;
import android.widget.TextView;
import org.json.JSONArray;
import org.json.JSONObject;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.util.Locale;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

final class Updater {
    static final String API = "https://api.github.com/repos/PRUSHKAxPE/RIFAPRU/releases/latest";
    static final String PREFIX = "https://github.com/PRUSHKAxPE/RIFAPRU/";
    static final long AUTO_INTERVAL_MS = 12L * 60L * 60L * 1000L;

    static final class Release {
        final String version, notes, htmlUrl, apkUrl;
        final long size;
        Release(String v, String n, String h, String a, long s) {
            version = v; notes = n; htmlUrl = h; apkUrl = a; size = s;
        }
    }

    static String currentVersion(Context ctx) {
        try {
            return ctx.getPackageManager().getPackageInfo(ctx.getPackageName(), 0).versionName;
        } catch (Exception e) {
            return "1.3.0";
        }
    }

    static int[] parseParts(String raw) {
        int[] out = new int[] { 0, 0, 0 };
        if (raw == null) return out;
        String s = raw.trim();
        if (s.startsWith("v") || s.startsWith("V")) s = s.substring(1);
        Matcher m = Pattern.compile("^(\\d+)(?:\\.(\\d+))?(?:\\.(\\d+))?").matcher(s);
        if (!m.find()) return out;
        out[0] = Integer.parseInt(m.group(1));
        if (m.group(2) != null) out[1] = Integer.parseInt(m.group(2));
        if (m.group(3) != null) out[2] = Integer.parseInt(m.group(3));
        return out;
    }

    static int compareVersion(String a, String b) {
        int[] pa = parseParts(a), pb = parseParts(b);
        for (int i = 0; i < 3; i++) {
            if (pa[i] != pb[i]) return pa[i] > pb[i] ? 1 : -1;
        }
        return 0;
    }

    static boolean trustedRepoUrl(String url) {
        return url != null && url.startsWith(PREFIX);
    }

    static boolean trustedDownloadHost(String urlStr) {
        try {
            URL u = new URL(urlStr);
            if (!"https".equalsIgnoreCase(u.getProtocol())) return false;
            String h = u.getHost().toLowerCase(Locale.ROOT);
            return h.equals("github.com") || h.endsWith(".github.com")
                || h.equals("githubusercontent.com") || h.endsWith(".githubusercontent.com");
        } catch (Exception e) {
            return false;
        }
    }

    static void checkAsync(MainActivity a, boolean manual) {
        SharedPreferences prefs = a.getSharedPreferences("rifapru", 0);
        if (!manual) {
            long last = prefs.getLong("last_update_check", 0L);
            if (System.currentTimeMillis() - last < AUTO_INTERVAL_MS) return;
        }
        prefs.edit().putLong("last_update_check", System.currentTimeMillis()).apply();
        if (manual) a.toast("Buscando actualizaciones…");
        new Thread(() -> {
            Release found = null;
            boolean failed = false;
            HttpURLConnection conn = null;
            try {
                conn = (HttpURLConnection) new URL(API).openConnection();
                conn.setConnectTimeout(7000);
                conn.setReadTimeout(7000);
                conn.setRequestProperty("User-Agent", "Rifapru/" + currentVersion(a));
                conn.setRequestProperty("Accept", "application/vnd.github+json");
                if (conn.getResponseCode() != 200) throw new Exception("HTTP " + conn.getResponseCode());
                ByteArrayOutputStream out = new ByteArrayOutputStream();
                try (InputStream in = conn.getInputStream()) {
                    byte[] buf = new byte[8192];
                    int n;
                    while ((n = in.read(buf)) != -1) out.write(buf, 0, n);
                }
                JSONObject json = new JSONObject(out.toString("UTF-8"));
                String tag = json.optString("tag_name", "");
                if (compareVersion(tag, currentVersion(a)) > 0) {
                    String html = json.optString("html_url", "");
                    if (!trustedRepoUrl(html)) html = PREFIX + "releases/latest";
                    String apkUrl = null;
                    long apkSize = 0;
                    JSONArray assets = json.optJSONArray("assets");
                    if (assets != null) {
                        for (int i = 0; i < assets.length(); i++) {
                            JSONObject item = assets.optJSONObject(i);
                            if (item == null) continue;
                            String name = item.optString("name", "");
                            String dl = item.optString("browser_download_url", "");
                            if (name.toLowerCase(Locale.ROOT).endsWith(".apk") && trustedRepoUrl(dl)) {
                                apkUrl = dl;
                                apkSize = item.optLong("size", 0);
                                break;
                            }
                        }
                    }
                    String clean = tag.replaceFirst("^[vV]", "");
                    found = new Release(clean, json.optString("body", "").trim(), html, apkUrl, apkSize);
                }
            } catch (Exception e) {
                failed = true;
            } finally {
                if (conn != null) conn.disconnect();
            }
            final Release rel = found;
            final boolean err = failed;
            a.runOnUiThread(() -> {
                if (a.isFinishing() || a.isDestroyed()) return;
                if (rel != null) {
                    showDialog(a, rel);
                } else if (manual) {
                    a.toast(err
                        ? "No se pudo comprobar actualizaciones. Revisa tu conexión."
                        : "Ya tienes la última versión (" + currentVersion(a) + ").");
                }
            });
        }).start();
    }

    static void showDialog(MainActivity a, Release rel) {
        ScrollView scroll = new ScrollView(a);
        LinearLayout body = a.column();
        a.padded(body, 22, 12);
        String sizeInfo = rel.size > 0 ? String.format(Locale.ROOT, " · %.1f MB", rel.size / 1048576.0) : "";
        body.addView(a.text("Versión actual: " + currentVersion(a) + "  →  Nueva: " + rel.version + sizeInfo, 13, Design.LILAC, true));
        body.addView(a.text(rel.notes.isEmpty() ? "Actualización disponible en GitHub Releases." : rel.notes, 13, Design.PAPER, false),
            a.lp(-1, -2, 0, 0, 10));
        scroll.addView(body);

        AlertDialog.Builder builder = new AlertDialog.Builder(a)
            .setTitle("Rifapru " + rel.version + " disponible")
            .setView(scroll)
            .setNegativeButton("Más tarde", null)
            .setNeutralButton("Abrir en navegador", (d, w) -> {
                String target = rel.apkUrl != null ? rel.apkUrl : rel.htmlUrl;
                try { a.startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(target))); }
                catch (Exception e) { a.toast("No se pudo abrir el navegador."); }
            });
        if (rel.apkUrl != null) {
            builder.setPositiveButton("Descargar e instalar", (d, w) -> startInternalInstall(a, rel));
        }
        builder.show();
    }

    static void startInternalInstall(MainActivity a, Release rel) {
        if (!a.getPackageManager().canRequestPackageInstalls()) {
            new AlertDialog.Builder(a)
                .setTitle("Permiso necesario")
                .setMessage("Para instalar la actualización desde Rifapru, activa «Instalar apps desconocidas» para Rifapru y vuelve a intentarlo. También puedes elegir «Abrir en navegador».")
                .setPositiveButton("Abrir ajustes", (d, w) -> {
                    try {
                        a.startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                            Uri.parse("package:" + a.getPackageName())));
                    } catch (Exception e) {
                        a.toast("No se pudieron abrir los ajustes.");
                    }
                })
                .setNegativeButton("Abrir en navegador", (d, w) -> {
                    try { a.startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(rel.apkUrl))); }
                    catch (Exception ignored) {}
                })
                .show();
            return;
        }

        LinearLayout box = a.column();
        a.padded(box, 22, 16);
        TextView info = a.text("Conectando con GitHub…", 13, Design.PAPER, false);
        ProgressBar bar = new ProgressBar(a, null, android.R.attr.progressBarStyleHorizontal);
        bar.setMax(100);
        bar.setIndeterminate(true);
        box.addView(info);
        box.addView(bar, a.lp(-1, a.dp(10), 0, 0, 12));

        AtomicBoolean cancelled = new AtomicBoolean(false);
        AlertDialog progressDlg = new AlertDialog.Builder(a)
            .setTitle("Descargando Rifapru " + rel.version)
            .setView(box)
            .setCancelable(false)
            .setNegativeButton("Cancelar", (d, w) -> cancelled.set(true))
            .show();

        new Thread(() -> {
            File dest = UpdateProvider.apkFile(a);
            File part = new File(a.getCacheDir(), "update.apk.part");
            String error = null;
            HttpURLConnection conn = null;
            try {
                if (part.exists()) part.delete();
                String currentUrl = rel.apkUrl;
                for (int hop = 0; hop < 6; hop++) {
                    if (!trustedDownloadHost(currentUrl)) throw new Exception("Origen de descarga no válido.");
                    conn = (HttpURLConnection) new URL(currentUrl).openConnection();
                    conn.setInstanceFollowRedirects(false);
                    conn.setConnectTimeout(15000);
                    conn.setReadTimeout(30000);
                    conn.setRequestProperty("User-Agent", "Rifapru/" + currentVersion(a));
                    int code = conn.getResponseCode();
                    if (code >= 300 && code < 400) {
                        String loc = conn.getHeaderField("Location");
                        conn.disconnect();
                        conn = null;
                        if (loc == null || loc.isEmpty()) throw new Exception("Redirección inválida.");
                        currentUrl = loc;
                        continue;
                    }
                    if (code != 200) throw new Exception("HTTP " + code);
                    break;
                }
                if (conn == null) throw new Exception("Demasiadas redirecciones.");
                long total = conn.getContentLengthLong() > 0 ? conn.getContentLengthLong() : rel.size;
                long downloaded = 0;
                long lastUi = 0;
                try (InputStream in = conn.getInputStream(); FileOutputStream out = new FileOutputStream(part)) {
                    byte[] buf = new byte[65536];
                    int n;
                    while ((n = in.read(buf)) != -1) {
                        if (cancelled.get()) throw new Exception("cancelled");
                        out.write(buf, 0, n);
                        downloaded += n;
                        long now = System.currentTimeMillis();
                        if (now - lastUi >= 200) {
                            lastUi = now;
                            final long cur = downloaded;
                            final long tot = total;
                            a.runOnUiThread(() -> {
                                if (tot > 0) {
                                    int pct = (int) Math.min(100L, (cur * 100L) / tot);
                                    bar.setIndeterminate(false);
                                    bar.setProgress(pct);
                                    info.setText(String.format(Locale.ROOT, "Descargando %d%%  ·  %.1f / %.1f MB",
                                        pct, cur / 1048576.0, tot / 1048576.0));
                                } else {
                                    info.setText(String.format(Locale.ROOT, "Descargando %.1f MB…", cur / 1048576.0));
                                }
                            });
                        }
                    }
                }
                if (part.length() < 1048576L) throw new Exception("Archivo incompleto.");
                if (dest.exists()) dest.delete();
                if (!part.renameTo(dest)) throw new Exception("No se pudo preparar el APK.");
            } catch (Exception e) {
                error = "cancelled".equals(e.getMessage()) ? null : e.getMessage();
                if (part.exists()) part.delete();
            } finally {
                if (conn != null) conn.disconnect();
            }
            final String errMsg = error;
            final boolean wasCancelled = cancelled.get();
            a.runOnUiThread(() -> {
                if (progressDlg.isShowing()) progressDlg.dismiss();
                if (wasCancelled) {
                    a.toast("Descarga cancelada.");
                    return;
                }
                if (errMsg != null) {
                    a.toast("Error al descargar: " + errMsg);
                    return;
                }
                try {
                    Intent install = new Intent(Intent.ACTION_VIEW);
                    install.setDataAndType(UpdateProvider.APK_URI, "application/vnd.android.package-archive");
                    install.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_ACTIVITY_NEW_TASK);
                    a.startActivity(install);
                } catch (Exception ex) {
                    a.toast("No se pudo iniciar el instalador.");
                }
            });
        }).start();
    }
}
