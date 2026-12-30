"""Pruebas locales con medios sintéticos y sin conexiones de red."""
import importlib.util
import os
from pathlib import Path
import json
import sys
import tempfile
from contextlib import chdir

root = Path(__file__).resolve().parent
sys.argv[1:] = [str(Path(os.environ['LOCALAPPDATA'])/'Rifapru-Android'/'yt-dlp'),
                str(root.parent/'motor'), str(root/'src'/'media.py')]
spec=importlib.util.spec_from_file_location('media',sys.argv[3])
m=importlib.util.module_from_spec(spec)
spec.loader.exec_module(m)
def read(file):
    return json.loads(m.invoke(m.PROBE,['-show_format','-show_streams','-of','json', file],'Error'))
with tempfile.TemporaryDirectory() as tmp, chdir(tmp):
    m.ff('-f','lavfi','-i','color=c=navy:s=320x180','-frames:v','1','source.jpg')
    m.ff('-f','lavfi','-i','anullsrc=r=48000:cl=stereo','-t','4','-c:a','libopus','original.opus')
    o=dict(cover=True,art=True,tags=True,album="Test",number=4,start=0,end=0,rate=0)
    cover=m.picture(None,o,[])
    for codec in ('','mp3','m4a','opus'):
        o.update(audioType=codec,rate=192 if codec else 0)
        f=m.audio('original.opus','opus',{'title':'Titulo','artist':'Artista'},o,cover)
        data=read(f)
        print(f,[(s['codec_name'],s.get('tags',{}).get('title')) for s in data['streams']],data['format'].get('tags'))
        assert any(s['codec_name']=='mjpeg' for s in data['streams'])
        assert all(any(str(v) in str(tags) for tags in [data['streams'][0].get('tags'), data['format'].get('tags')]) for v in ['Titulo','Artista','Test'])
    
    for codec in ('','mp3','m4a'):
        o.update(audioType=codec,rate=0,start=1,end=3)
        f=m.audio('original.opus','opus',{'title':'Titulo','artist':'Artista'},o,cover)
        data=read(f)
        print(f, data['format'].get('duration'), [s['codec_name'] for s in data['streams']])
        assert any(s['codec_name']=='mjpeg' for s in data['streams'])
        assert abs(float(data['format']['duration'])-2)<0.1
    m.ff('-f','lavfi','-i','color=c=navy:s=320x180:r=15:d=4','-i','original.opus','-c:v','libx264','-c:a','aac','source.mp4')
    Path('source.es.vtt').write_text("WEBVTT\n\n00:00:00.500 --> 00:00:02.000\nHola\n\n00:00:02.500 --> 00:00:03.900\nAdios\n\n",encoding='utf8')
    o.update(langs=['m:es'],subtype='srt',start=1,end=3,embed=False,format=1)
    m.captions(o,[])
    srt=Path('video.es.srt').read_text()
    assert '00:00:00,000 --> 00:00:01,000' in srt and '00:00:01,500 --> 00:00:02,000' in srt, srt
    for container,sub in [(1,'mov_text'),(2,'subrip')]:
        o.update(format=container,embed=True)
        subs=m.captions(o,[])
        f=m.video(Path('source.mp4'),o,subs)
        data=read(f)
        print(f, data['format']['duration'], [s['codec_name'] for s in data['streams']])
        assert any(s['codec_name']==sub for s in data['streams'])
        assert abs(float(data['format']['duration'])-2)<0.1
    assert m.choose_subs({'es':[1]},{'es':[2],'en-US':[3]},['m:es','a:es','en'])=={'es':[1],'es-auto':[2],'en-US-auto':[3]}
    fake={'_type':'playlist','title':'Album','entries':[{'id':'AbCdEfg1234','playlist_index':4},None,{'id':'ABCDEF12345'}]}
    p=m.preview(fake,True)
    assert p['entries'][0]['number']==4 and p['entries'][1]['number']==3
    print('OK')
