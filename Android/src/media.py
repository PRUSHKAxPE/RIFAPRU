"""Puente local entre Rifapru y el yt-dlp incluido en el APK."""
import base64
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
from urllib.parse import urlsplit, parse_qs

sys.path.insert(0, sys.argv[1])
import yt_dlp

BIN = Path(sys.argv[2])
FF = BIN / ('libffmpeg.so' if os.name != 'nt' else 'ffmpeg.exe')
PROBE = BIN / ('libffprobe.so' if os.name != 'nt' else 'ffprobe.exe')
LANG = re.compile(r'[\w-]{1,48}')
FIELDS = ('title id extractor uploader uploader_id channel channel_id upload_date timestamp '
          'description duration duration_string view_count like_count comment_count tags categories '
          'license language artist track album thumbnail is_live vcodec acodec').split()


def subset(obj, fields):
    return {k: obj[k] for k in fields if obj.get(k) is not None}


def thumbnail(info):
    return info.get('thumbnail') or next((t['url'] for t in reversed(info.get('thumbnails') or [])
                                          if t.get('url')), None)


def single(info):
    if not info:
        raise ValueError('No hay elementos disponibles.')
    if info.get('_type') in ('playlist', 'multi_video'):
        info = next((entry for entry in info['entries'] if entry), None)
    if not info:
        raise ValueError('No hay elementos disponibles.')
    if info.get('is_live'):
        raise ValueError('El enlace es una emisión en directo.')
    return info


def preview(info, playlist):
    if playlist and info.get('_type') == 'playlist':
        rows = []
        for i, entry in enumerate(info['entries'], 1):
            if not entry or not re.fullmatch(r'[\w-]{11}', entry.get('id') or ''):
                continue
            row = subset(entry, ['id', 'title', 'duration', 'uploader'])
            row['number'] = entry.get('playlist_index') or i
            rows.append(row)
        if not rows:
            raise ValueError('La lista está vacía o no tiene pistas disponibles.')
        return dict(title=info.get('title') or 'Lista de reproducción', entries=rows,
                    uploader=info.get('uploader'), thumbnail=thumbnail(info) or
                    'https://i.ytimg.com/vi/%s/hqdefault.jpg' % rows[0]['id'])
    info = single(info)
    data = subset(info, FIELDS)
    data['formats'] = [subset(f, ('format_id', 'ext', 'vcodec', 'acodec', 'abr', 'tbr',
                                  'height', 'width', 'language', 'format_note', 'protocol'))
                       for f in info.get('formats') or [] if not f.get('has_drm')]
    data['languages'] = {prefix + key: formats[-1].get('name') or key
                         for source, prefix in [('subtitles', 'm:'), ('automatic_captions', 'a:')]
                         for key, formats in (info.get(source) or {}).items()
                         if formats and key != 'live_chat' and LANG.fullmatch(key)}
    return data


def choose_subs(subs, auto, keys):
    # Los códigos sin prefijo son preferencias reutilizables en distintas pistas.
    sources = {'m': subs or {}, 'a': auto or {}}
    found = {}
    for key in keys:
        explicit, _, lang = key.rpartition(':')
        for kind in ([explicit] if explicit else ['m', 'a']):
            source = sources[kind]
            code = lang if lang in source else None
            if not code and not explicit:
                code = next((k for k in source if k.startswith(lang + '-') and LANG.fullmatch(k)), None)
            if code and source[code] and LANG.fullmatch(code):
                found[code + ('-auto' if kind == 'a' else '')] = source[code]
                break
    return found


class Downloader(yt_dlp.YoutubeDL):
    def process_subtitles(self, video_id, normal_subtitles, automatic_captions):
        selected = choose_subs(normal_subtitles, automatic_captions, self.params.get('requested', []))
        return super().process_subtitles(video_id, selected, {})


def invoke(program, args, error):
    try:
        result = subprocess.run([str(program), '-v', 'error', *args], capture_output=True,
                                stdin=subprocess.DEVNULL, text=True, errors='replace')
    except OSError as exc:
        raise ValueError('FFmpeg no está disponible. Vuelve a instalar el APK completo.') from exc
    if result.returncode:
        raise ValueError(error + ' ' + result.stderr.strip()[-260:])
    return result.stdout


def ff(*args):
    invoke(FF, ['-nostdin', '-y', *args], 'FFmpeg no pudo procesar el formato o el recorte.')


def probe(path):
    raw = invoke(PROBE, ['-show_entries', 'stream=codec_type,codec_name,width,height,bit_rate:format=duration',
                         '-of', 'json', path], 'FFmpeg no pudo leer el archivo.')
    return json.loads(raw)


def timestamp(ms):
    return '%02d:%02d:%02d,%03d' % (ms // 3600000, ms // 60000 % 60, ms // 1000 % 60, ms % 1000)


def clip_srt(text, start, end):
    def millis(s):
        h, m, sec, ms = map(int, re.split('[:,]', s))
        return ((h * 60 + m) * 60 + sec) * 1000 + ms
    cues = []
    for match in re.finditer(r'(?ms)^\d+\n([\d:,]+) --> ([\d:,]+)[^\n]*\n(.+?)(?:\n\n|\Z)', text):
        a = max(start, millis(match[1]))
        b = min(end, millis(match[2]))
        if b > a:
            cues.append(f'{len(cues)+1}\n{timestamp(a-start)} --> {timestamp(b-start)}\n{match[3].strip()}\n\n')
    return ''.join(cues)


def captions(options, notices):
    files = []
    for path in sorted(Path('.').glob('source.*.*')):
        parts = path.name.split('.')
        if len(parts) != 3 or not LANG.fullmatch(parts[1]) or parts[2] not in ('srt', 'vtt', 'ass', 'ttml'):
            continue
        lang = parts[1]
        output = Path(('embed.' if options['embed'] else 'video.') + lang + '.' + options['subtype'])
        try:
            if options['end']:
                ff('-i', path, '-map', '0:s:0', 'timed.srt')
                shifted = clip_srt(Path('timed.srt').read_text(encoding='utf-8-sig'),
                                   options['start']*1000, options['end']*1000)
                if not shifted:
                    continue
                path = Path('shifted.srt')
                path.write_text(shifted, encoding='utf-8')
            if path.suffix == output.suffix:
                path.replace(output)
            else:
                ff('-i', path, '-map', '0:s:0', output)
            files.append((lang, output))
        except ValueError:
            output.unlink(missing_ok=True)
            notices.append('No se pudo convertir el subtítulo ' + lang + '.')
    if len(files) < len(options['langs']):
        notices.append('Faltan subtítulos solicitados.')
    return files if options['embed'] else []


def picture(source, options, notices):
    if not (options['cover'] or options['art']):
        return None
    path = next((p for p in Path('.').glob('source.*') if p != source and
                 p.suffix.lower() in ('.jpg', '.jpeg', '.webp', '.avif', '.png', '.gif')), None)
    if path:
        try:
            ff('-i', path, '-frames:v', '1', '-vf', r'scale=min(1000\,iw):-2', '-q:v', '3', 'art.jpg')
            if options['cover']:
                Path('video.jpg').write_bytes(Path('art.jpg').read_bytes())
            return 'art.jpg'
        except ValueError:
            pass
    notices.append('Sin carátula disponible.')
    return None


def ogg_art(cover):
    # Vorbis comments usa un bloque PICTURE de FLAC, no una pista de video.
    image = Path(cover).read_bytes()
    size = probe(cover)['streams'][0]
    block = struct.pack('>II', 3, 10) + b'image/jpeg' + struct.pack(
        '>IIIIII', 0, size['width'], size['height'], 24, 0, len(image)) + image
    Path('art.txt').write_bytes(b';FFMETADATA1\nMETADATA_BLOCK_PICTURE=' + base64.b64encode(block) + b'\n')


def audio(source, codec, info, opt, cover):
    target = opt['audioType']
    native = {'opus': 'opus', 'aac': 'm4a', 'mp3': 'mp3', 'vorbis': 'ogg',
              'flac': 'flac', 'alac': 'm4a'}.get(codec, 'mka')
    ext = target or native
    copy = not target or (native == target and not opt['rate'] and not opt['end'])
    args = ['-i', source]
    attach = bool(cover and opt['art'])
    ogg = ext in ('opus', 'ogg', 'flac')
    if attach:
        if ogg:
            ogg_art(cover)
            args += ['-f', 'ffmetadata', '-i', 'art.txt']
        else:
            # La imagen también debe pasar el punto de inicio del corte de salida.
            if opt['end']:
                args += ['-itsoffset', str(opt['start'])]
            args += ['-i', cover]
    args += ['-map', '0:a:0', '-map_metadata', '-1']
    if opt['end']:
        args += ['-ss', str(opt['start']), '-t', str(opt['end'] - opt['start'])]
    if copy:
        args += ['-c:a', 'copy']
    else:
        encoder = {'mp3': 'libmp3lame', 'opus': 'libopus', 'm4a': 'aac'}[ext]
        rate = opt['rate'] or (192 if ext != 'opus' else 160)
        args += ['-c:a', encoder, '-b:a', f'{rate}k', '-ac', '2']
    if attach:
        if ogg:
            args += ['-map_metadata:s:a:0', '1:g']
        elif ext == 'mka':
            args += ['-attach', cover, '-metadata:s:t', 'mimetype=image/jpeg']
        else:
            args += ['-map', '1:v:0', '-c:v', 'copy', '-disposition:v:0', 'attached_pic']
    tags = {}
    if opt['tags'] or opt['album']:
        tags['title'] = info.get('track') or info.get('title')
        tags['artist'] = info.get('artist') or info.get('creator') or info.get('uploader') or info.get('channel')
        tags['album'] = opt['album'] or info.get('album')
        tags['track'] = opt['number'] or info.get('track_number')
    for k, v in tags.items():
        if v:
            args += ['-metadata', f'{k}={str(v)[:1024]}']
    out = Path('video.' + ext)
    ff(*args, out)
    return out


def video(source, opt, subtitles):
    ext = source.suffix[1:]
    if not subtitles and not opt['end']:
        return source.replace('video.' + ext)
    ext = 'mp4' if opt['format'] == 1 else 'mkv' if opt['format'] == 2 else ext if ext in ('mp4', 'mkv') else 'mkv'
    args = []
    if opt['end']:
        args += ['-ss', str(opt['start'])]
    args += ['-i', source]
    for _, path in subtitles:
        args += ['-i', path]
    args += ['-map', '0:v:0', '-map', '0:a?']
    if opt['end']:
        args += ['-t', str(opt['end']-opt['start']), '-c:v', 'libx264', '-threads', '3',
                 '-preset', 'veryfast', '-crf', '18', '-pix_fmt', 'yuv420p', '-c:a', 'aac', '-b:a', '192k']
    else:
        args += ['-c:v', 'copy', '-c:a', 'copy']
    if subtitles:
        args += ['-c:s', 'mov_text' if ext == 'mp4' else 'srt']
        for i, (lang, _) in enumerate(subtitles):
            code = lang.split('-')[0]
            iso = {'en':'eng','es':'spa','fr':'fra','de':'deu','ja':'jpn','pt':'por','it':'ita','ko':'kor','zh':'zho'}.get(code, code)
            args += ['-map', f'{i+1}:s:0', f'-metadata:s:s:{i}', 'language='+iso,
                     f'-metadata:s:s:{i}', 'title='+lang, f'-metadata:s:s:{i}', 'handler_name='+lang]
    out = Path('video.' + ext)
    ff(*args, out)
    return out

def download(ydl, url, opt, direct_meta=None, cached_info=None):
    if cached_info is not None:
        info = single(ydl.process_ie_result(cached_info, download=True))
    else:
        info = single(ydl.extract_info(url, download=True))
    media = (info.get('requested_downloads') or [info])[0]
    source = Path(media['filepath']).resolve()
    if source.parent != Path.cwd() or not source.is_file():
        raise ValueError('No se encontró el archivo descargado.')
    print('RFP|post', flush=True)
    notices = []
    subs = captions(opt, notices) if opt['langs'] else []
    cover = picture(source, opt, notices)
    if opt['audio']:
        stream = next((s for s in probe(source)['streams'] if s['codec_type'] == 'audio'), None)
        if not stream:
            raise ValueError('Esta fuente no tiene pista de audio.')
        out = audio(source, stream['codec_name'], info, opt, cover)
    else:
        out = video(source, opt, subs)
    result = subset(media, ['width','height','fps','vcodec','acodec','format_id'])
    if opt['audio'] or opt['end']:
        final = probe(out)
        for s in final['streams']:
            if s['codec_type'] == 'audio':
                result.update(acodec=s['codec_name'], bit_rate=s.get('bit_rate'))
            elif s['codec_type'] == 'video' and not opt['audio']:
                result.update(vcodec=s['codec_name'])
        result['duration'] = final['format'].get('duration')
        if opt['audio']:
            for key in ['width','height','fps','vcodec']:
                result.pop(key, None)
    details = subset(info, FIELDS)
    if direct_meta:
        for key in ('title', 'uploader', 'uploader_id', 'description', 'id',
                    'like_count', 'comment_count', 'timestamp', 'extractor'):
            val = direct_meta.get(key)
            if val is not None and val != '':
                details[key] = val
    result.update(filepath=str(out.resolve()), ext=out.suffix[1:], notices=' '.join(notices),
                  details=details)
    return result


def main(job):
    url = job['url']
    direct_url = job.get('direct_url')
    target_url = direct_url or url
    parsed = urlsplit(target_url)
    playlist = ('list' in parse_qs(parsed.query) or parsed.path.rstrip('/') == '/playlist') and (
        parsed.hostname in ('youtube.com', 'youtu.be') or (parsed.hostname or '').endswith('.youtube.com'))
    opt = job.get('options')
    cache_dir = Path(os.environ.get('HOME', '.')) / 'cache'
    cache_dir.mkdir(parents=True, exist_ok=True)
    args = ['--ignore-config', '--no-plugin-dirs', '--cache-dir', str(cache_dir), '--ffmpeg-location', str(FF),
            '--socket-timeout', '20', '--retries', '3', '--extractor-retries', '2', '--no-colors',
            '--encoding', 'utf-8', '--no-warnings', '--quiet', '--abort-on-error', '--no-simulate']
    if os.name != 'nt':
        args += ['--js-runtimes', 'quickjs:' + str(BIN / 'libqjs.so')]
    cookies = job.get('cookies')
    if cookies and Path(cookies).is_file():
        args += ['--cookies', cookies]
    if target_url.startswith('https://video.twimg.com/') or job.get('referer'):
        args += ['--add-header', 'Referer:' + (job.get('referer') or 'https://x.com/')]
    if job.get('alternate'):
        args += ['--extractor-args', 'twitter:api=syndication']
    if not opt and playlist:
        args += ['--yes-playlist', '--flat-playlist']
    else:
        args += ['--no-playlist', '--playlist-items', '1']
    if opt:
        if not all(os.access(path, os.X_OK) for path in (FF, PROBE)):
            raise ValueError('Falta FFmpeg para convertir, recortar o combinar. Reinstala el APK completo.')
        selector = ('ba/b' if opt['audio'] else 'b/bv*+ba/bv') if direct_url else opt['selector']
        args += ['-N', '8', '--buffer-size', '16K', '-o', 'source.%(ext)s', '-f', selector, '--no-overwrites', '--newline',
                 '--progress', '--progress-delta', '0.45', '--progress-template',
                 'download:RFP|%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s']
        if opt['cover'] or opt['art']:
            args += ['--write-thumbnail']
        if opt['langs']:
            args += ['--write-subs', '--write-auto-subs', '--sub-langs', 'all', '--sub-format', 'vtt/srt/ass']
        if not opt['audio'] and opt['format']:
            container = 'mp4' if opt['format'] == 1 else 'mkv'
            if container == 'mp4':
                args += ['-S', 'res,ext:mp4:m4a,vcodec:h264,acodec:aac']
            args += ['--merge-output-format', container, '--remux-video', container]
    else:
        args += ['--skip-download', '-f', 'bv*+ba/b/bv/ba']
    params = yt_dlp.parse_options(args).ydl_opts
    params['requested'] = opt['langs'] if opt else []
    def reject_live(info, *, incomplete=False):
        if info.get('is_live') and not (playlist and not opt):
            raise ValueError('El enlace es una emisión en directo.')
    params['match_filter'] = reject_live
    with Downloader(params) as ydl:
        if opt:
            info_json_path = job.get('info_json')
            if info_json_path and not opt['langs'] and not direct_url and Path(info_json_path).is_file():
                try:
                    cached = json.loads(Path(info_json_path).read_text(encoding='utf-8'))
                    return download(ydl, target_url, opt, job.get('direct_meta'), cached_info=cached)
                except Exception:
                    for p in Path('.').glob('source.*'):
                        try:
                            p.unlink()
                        except OSError:
                            pass
            return download(ydl, target_url, opt, job.get('direct_meta'))
        raw_info = ydl.extract_info(target_url, download=False)
        data = preview(raw_info, playlist)
        if not playlist and raw_info and raw_info.get('_type') != 'playlist':
            try:
                info_file = cache_dir / 'last_info.json'
                info_file.write_text(json.dumps(ydl.sanitize_info(raw_info), ensure_ascii=False), encoding='utf-8')
                data['_info_json'] = str(info_file)
            except Exception:
                pass
        return data


if __name__ == '__main__':
    try:
        print(json.dumps(main(json.load(sys.stdin)), ensure_ascii=False, allow_nan=False))
    except Exception as exc:
        print('ERROR: ' + str(exc).replace('\n', ' ')[:750], file=sys.stderr)
        sys.exit(1)
