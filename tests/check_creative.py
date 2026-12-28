"""Run one small x2 job with the embedded engine and external model library."""
import json,sys,subprocess,time
from pathlib import Path
from PIL import Image,ImageDraw
base=Path(__file__).resolve().parents[1]
folder=base/'check_output'/time.strftime('Upscale_%Y%m%d_%H%M%S')
folder.mkdir(parents=True)
models=(base/(base/'Data/settings.txt').read_text('utf-8-sig').splitlines()[0]).resolve()
im=Image.new("RGB",(256,192),"#d9b795")
d=ImageDraw.Draw(im)
d.ellipse((35,32,158,156),fill='#ac2808')
d.rectangle((174,62,222,128),fill='#253c72')
im.save(folder/'source.png')
Image.new('L',im.size,0).save(folder/'mask.png')
req=dict(source=str(folder/'source.png'),mask=str(folder/'mask.png'),output=str(folder),preview=False,
         settings={'9.creativity':0,'9.restorer':'Kandinsky','34.tile':384,'9.hint':'fine natural details','48.export_psd':True})
proc=subprocess.Popen([sys.executable,'-s','-X','utf8','-B','-u',str(base/'Engine/worker.py'),str(base/'Core'),str(models)],
             stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=(folder/'engine.log').open('w'),text=True,encoding='utf8')
try:
 proc.stdin.write(json.dumps(req)+'\n');proc.stdin.flush()
 for line in proc.stdout:
    item=json.loads(line)
    if item['event']!='step':print(item,flush=True)
    if item['event']=='error':raise RuntimeError(item)
    if item['event']=='done':
        output=Path(item['path'])
        assert Image.open(output).size==(512,384) and output.with_suffix('.psd').exists()
        print('UPSCALE OK',flush=True)
        break
 else:raise RuntimeError('Worker stopped')
finally:
 proc.stdin.close();proc.wait()


