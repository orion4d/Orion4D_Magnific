"""Run with the included interpreter from any working directory."""
import sys,os,io,runpy,asyncio
from pathlib import Path
base=Path(__file__).resolve().parents[1]
def library():
    return (base/(base/'Data/settings.txt').read_text('utf-8-sig').splitlines()[0]).resolve()
model_dir=library()
sys.argv=[str(base/'Engine/worker.py'),str(base/'Core'),str(model_dir)]
sys.stdin=io.StringIO('')
g=runpy.run_path(sys.argv[0])
asyncio.run(g['init_qwen']())
import torch,cv2,transformers,folder_paths
from sam2.build_sam import build_sam2
from sam2.sam2_image_predictor import SAM2ImagePredictor
from facexlib.detection import init_detection_model
from facexlib.parsing import init_parsing_model
from diffusers import AutoencoderKL
from transformers import Qwen2Tokenizer
import win32file,pywintypes
assert Path(folder_paths.models_dir).resolve()==model_dir
external=set()
for name,mod in list(sys.modules.items()):
    f=getattr(mod,'__file__',None)
    if f and not f.startswith('<') and not Path(f).absolute().is_relative_to(base):external.add(f)
if external:raise RuntimeError('External imports: '+str(sorted(external)[:30]))
print('Python',sys.version,'Torch',torch.__version__,'CUDA',torch.version.cuda,flush=True)
print('GPU',torch.cuda.get_device_name(0))
for item in (base/'Engine/models.txt').read_text('utf8').splitlines():
    print('OK' if (model_dir/item).is_file() else 'MISSING',item)
print('PORTABLE IMPORTS OK',flush=True)
