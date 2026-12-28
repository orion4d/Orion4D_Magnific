import time,sys,json,subprocess,os
from pathlib import Path
from PIL import Image,ImageDraw
import numpy as np
base=Path(__file__).resolve().parents[1]
out=base/'check_output'/time.strftime('Local_%Y%m%d_%H%M%S')
out.mkdir(parents=True)
log=(out/'events.jsonl').open('w',encoding='utf8')
def report(**data):
 print(json.dumps(dict(time=time.strftime('%H:%M:%S'),**data)),file=log,flush=True)
im=Image.new("RGB",(960,640),"#e0dbcf")
draw=ImageDraw.Draw(im)
draw.ellipse((140,120,520,510),fill='#c52821',outline='#692722',width=6)
draw.rectangle((650,210,840,400),fill='#24639b')
src=out/'source.png'
im.save(src)
comfy=base/'Core'
models=(base/(base/'Data/settings.txt').read_text('utf-8-sig').splitlines()[0]).resolve()
report(event='startup')
p=subprocess.Popen([sys.executable,'-s','-X','utf8','-B','-u',str(base/'Engine/worker.py'),str(comfy),str(models)],stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=(out/'engine.log').open('w'),text=True,encoding='utf8',env=dict(os.environ,PYTHONUTF8='1'))
def wait(kind):
 for line in p.stdout:
  d=json.loads(line)
  report(**d)
  if d['event']=='error':raise RuntimeError(d['text'])
  if d['event']==kind:return d
 raise RuntimeError('Worker stopped')
def send(req,kind):
 p.stdin.write(json.dumps(req)+'\n')
 p.stdin.flush()
 return wait(kind)
try:
 wait('ready')
 for n in map(int,sys.argv[1:] or [1536,2048]):
  report(event='start',size=n)
  mask=out/f'mask_{n}.png'
  start=time.monotonic()
  send(dict(action='sam',source=str(src),target=str(mask),size=list(im.size),selection=dict(points=[[.35,.5,1],[.8,.5,0]],boxes=[]),key=str(n)),'sam')
  sam=time.monotonic()-start
  m=np.array(Image.open(mask))>0
  assert m[320,330] and not m[320,740]
  req=dict(settings={'9.seed_base':42,'48.export_psd':True},preview=False,source=str(src),output=str(out),mask=str(mask),edit=dict(area='paint',cache='default',amount=1.,feather=3.,local=True,context=25,resolution=n,allow_reduce=False,prompt="Change the red disc into a textured blue velvet disc."))
  info=send(req,'done')
  total=time.monotonic()-start
  path=Path(info['path'])
  a=np.asarray(Image.open(path).convert('RGB'))
  b=np.asarray(im)
  changed=(a!=b).any(axis=2)
  report(event='verified',size=n,sam=round(sam,2),total=round(total,2),shape=list(a.shape),protected_changed=int(changed[~m].sum()),inside_changed=int(changed[m].sum()),mask_px=int(m.sum()),mean_rgb=a[m].mean(0).round(1).tolist(),psd=path.with_suffix('.psd').exists())
  assert info['resolution']==n and changed[m].any() and not changed[~m].any()
finally:
 p.stdin.close()
 p.wait()
