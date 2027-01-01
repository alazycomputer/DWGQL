"""Capture the installed engine's actual layouts once per trusted drawing."""
from pathlib import Path
import subprocess, json, hashlib, sys
root=Path(__file__).resolve().parents[2]
src=root/'tests/out/comparison'
inputs=root/'tests/inputs'
helper=root/'bin/Release/net48/DwgqlCadHost.exe'
for f in sorted(inputs.glob('*.dwg'),key=lambda p:p.stat().st_size):
    d=json.loads((src/(f.stem+'.cad.json')).read_text('utf8'))
    if len(d.get('layouts',[]))<=1 or (len(sys.argv)>1 and f.stem not in sys.argv[1:]):continue
    assert hashlib.sha256(f.read_bytes()).hexdigest().upper()==d['sha256']
    p=subprocess.run([helper,f,'*','212830'],creationflags=subprocess.CREATE_NO_WINDOW,capture_output=True,timeout=300)
    if p.returncode:print(f.name,p.stderr[:300]);continue
    result=[json.loads(x) for x in p.stdout.decode('utf8').splitlines()]
    print(f.name,[(r['layout'],len(r.get('png','')),r.get('error','')) for r in result],flush=True)
    (src/(f.stem+'.cad.tabs')).write_text(json.dumps({'sha256':d['sha256'],'views':result}),'utf8')
