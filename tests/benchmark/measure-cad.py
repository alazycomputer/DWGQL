"""Run after measure-ml.ps1, using its hashes and actual selected layout."""
import base64, hashlib, json, pathlib, subprocess, time, sys
root = pathlib.Path(__file__).resolve().parents[2]
out = root / 'tests/out/comparison'
host = root / 'bin/Release/net48/DwgqlCadHost.exe'
inputs = pathlib.Path(sys.argv[1]) if len(sys.argv)>1 else root / 'tests/inputs'
for path in sorted(inputs.glob('*.dwg'), key=lambda p:p.stat().st_size):
    name=path.stem
    ml=json.loads((out/(name+'.ml.json')).read_text(encoding='utf-16'))
    digest=hashlib.sha256(path.read_bytes()).hexdigest().upper()
    assert digest==ml['sha256']
    layout=ml['layout'] or 'Model'
    data=dict(name=name,sha256=digest,ok=False,layout=layout)
    start=time.perf_counter()
    try:
        r=subprocess.run([host,path.resolve(),base64.b64encode(layout.encode()).decode(),"212830"],
                         capture_output=True,timeout=90,creationflags=subprocess.CREATE_NO_WINDOW)
        if r.returncode:
            raise RuntimeError(r.stderr.decode(errors='replace')[:250])
        capture=json.loads(r.stdout)
        if capture.get('missing'):
            raise ValueError('Layout unavailable in CADImport')
        png=base64.b64decode(capture.pop('png'),validate=True)
        assert capture['layout'].casefold()==layout.casefold()
        assert png.startswith(b'\x89PNG')
        data.update(capture,ok=not capture['blank'],ms=round((time.perf_counter()-start)*1000))
        if capture['blank']:
            data['status']='Blank render'
        (out/(name+'.cad.png')).write_bytes(png)
    except Exception as ex:
        data.update(status=str(ex),ms=round((time.perf_counter()-start)*1000))
    (out/(name+'.cad.json')).write_text(json.dumps(data),encoding='utf-8')
    print(name,data['ms'],layout,data.get('status','OK'),flush=True)
