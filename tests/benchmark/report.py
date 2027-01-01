"""Create a portable, offline report without including the source DWGs."""
import base64, csv, json, statistics
from pathlib import Path

root=Path(__file__).resolve().parents[2]
src=root/'tests/out/comparison'
dist=root/'dist'
rows=[]
for f in src.glob('*.ml.json'):
    a=json.loads(f.read_text('utf-16'))
    n=a['name']
    if f.name != n+'.ml.json': raise ValueError('Drawing name mismatch')
    b=json.loads((src/(n+'.cad.json')).read_text('utf8'))
    batch=src/(n+'.ml.json.batch')
    if batch.exists():
        first=json.loads(batch.read_text('utf-16'))
        assert first['sha256']==a['sha256'] and first['layout']==a['layout']
        a['batch']=first
    prior=src/(n+'.prior.json')
    if not a['ok'] and prior.exists():
        ref=json.loads(prior.read_text('utf8'))
        assert ref['sha256']==a['sha256'] and ref['layout']==a['layout'] and ref['version']==a['version']
        a['prior']=ref
        a['image']='data:image/png;base64,'+base64.b64encode((src/(n+'.prior.png')).read_bytes()).decode()
    assert a['sha256']==b['sha256'] and a['layout'].casefold()==b['layout'].casefold(),n
    assert not b['ok'] or 'blank' in b,'Rerun the current CADImport helper'
    for engine,d in [('ml',a),('cad',b)]:
        tabs=src/(n+'.'+engine+'.tabs')
        if tabs.exists():
            content=json.loads(tabs.read_text('utf8'))
            assert content['sha256']==d['sha256']
            d['views']={}
            for view in content['views']:
                layout=view['layout']
                if layout==d['layout']:
                    d['views'][layout]={}
                    continue
                png=view.get('png')
                d['views'][layout]=dict(image='data:image/png;base64,'+png if png else None,
                    status=view.get('error') or ('No visible entities reported' if view.get('blank') and len(png or '')<11000
                    else 'Partial view' if view.get('partial') else ''))
        if d['ok'] or d.get('blank'):
            pic=(src/(n+'.'+engine+'.png')).read_bytes()
            assert pic.startswith(b'\x89PNG')
            d['image']='data:image/png;base64,'+base64.b64encode(pic).decode()
    rows.append([a,b])
if not rows: raise SystemExit('No results. Run measure-ml.ps1 and measure-cad.py first.')
dist.mkdir(exist_ok=True)
rows.sort(key=lambda row: row[0]['bytes'])
with (dist/'DWGQL-timings.csv').open('w',newline='',encoding='utf-8-sig') as f:
    out=csv.writer(f)
    out.writerow(['Drawing','Bytes','Layout','DWGQL ML build','MLightCAD batch ms','MLightCAD batch status','CADImport version','CADImport ms','CADImport status','Xrefs loaded by CADImport','SHA256','MLightCAD retry ms','MLightCAD retry status'])
    for a,b in rows:
        first=a.get('batch',a)
        out.writerow([a['name']+'.dwg',a['bytes'],a['layout'],a['version'],first['ms'],first['status'],b.get('version'),b['ms'],b.get('status','Snapshot'),b.get('xrefs'),a['sha256'],a['ms'] if 'batch' in a else '',a['status'] if 'batch' in a else ''])
good=[(a,b) for a,b in rows if a.get('batch',a)['ok'] and b['ok']]
for i,label in enumerate(['MLightCAD','CADImport']):
    times=[r[i]['ms'] for r in good]
    print(label, sum(r[i]['ok'] for r in rows),'captures, paired median',statistics.median(times) if times else None,'ms, faster',sum(r[i]['ms']<r[1-i]['ms'] for r in good))
data=json.dumps(rows,ensure_ascii=True,separators=(',',':')).replace('<',r'\u003c')
html=Path(__file__).with_name('report.html').read_text(encoding='utf8')
(dist/'DWGQL-comparison.html').write_text(html.replace('/*DATA*/[]',data),encoding='utf8')
