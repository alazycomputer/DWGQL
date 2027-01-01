"""Capture additional MLightCAD views for use in the offline comparison."""
import subprocess,sys,json
from pathlib import Path
sys.stdout.reconfigure(errors="backslashreplace")
root=Path(__file__).resolve().parents[2]
out=root/'tests/out/comparison'
for f in sorted((root/'tests/inputs').glob('*.dwg'),key=lambda p:p.stat().st_size):
    if len(sys.argv)>1 and f.stem not in sys.argv[1:]:continue
    result=out/(f.stem+'.ml.tabs')
    try:
        run=subprocess.run(['node','tests/benchmark/browser.cjs',f,result],cwd=root,timeout=360,capture_output=True)
        print(f.name,run.returncode,[(a['layout'],len(a.get('png',''))) for a in json.loads(result.read_text('utf8'))['views']] if result.exists() else run.stderr[-300:],flush=True)
    except subprocess.TimeoutExpired:
        print(f.name,'timed out',flush=True)
