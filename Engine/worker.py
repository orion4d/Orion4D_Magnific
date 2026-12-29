"""Private stdio ComfyUI worker. No HTTP, custom node discovery or model downloads."""
import os,sys,json,asyncio,traceback,tempfile,uuid,copy,time
from pathlib import Path
here=Path(__file__).resolve().parent
comfy_root=here.parent/"Core"
model_root=Path(sys.argv[2]).resolve()
if not model_root.is_dir():raise FileNotFoundError(model_root)
sys.argv=[sys.argv[0],"--models-directory",str(model_root)]
cache=here.parent/"Data"/"cache"
for key in ("HF_HOME","TORCH_HOME","MPLCONFIGDIR","NUMBA_CACHE_DIR","XDG_CACHE_HOME","TORCHINDUCTOR_CACHE_DIR"):
    os.environ[key]=str(cache/key)
os.environ["HF_HUB_DISABLE_TELEMETRY"]="1"
sys.path[:0]=[str(comfy_root),str(here)]
os.chdir(comfy_root)
os.environ['HF_HUB_OFFLINE']='1'
os.environ['TRANSFORMERS_OFFLINE']='1'
channel=sys.stdout
sys.stdout=sys.stderr

def send(event,**fields):
    print(json.dumps(dict(event=event,**fields),ensure_ascii=True),file=channel,flush=True)

send('status',text='Chargement de ComfyUI…')
import comfy.options
comfy.options.enable_args_parsing()
import nodes,execution,folder_paths,torch,comfy.utils
if Path(folder_paths.models_dir).resolve()!=model_root:raise RuntimeError("Model folder mismatch")
print("Orion Portable",sys.executable,sys.path,folder_paths.models_dir,file=sys.stderr,flush=True)
from PIL import Image,ImageOps
import Orion4D_Upscaler_Pro as studio

async def init():
    await nodes.init_public_apis()
    for name in ('nodes_seedvr','nodes_flux','nodes_custom_sampler','nodes_edit_model'):
        if not await nodes.load_custom_node(str(comfy_root/'comfy_extras'/(name+'.py')),module_parent='comfy_extras'):
            raise RuntimeError(name)
asyncio.run(init())
nodes.NODE_CLASS_MAPPINGS.update(studio.NODE_CLASS_MAPPINGS)

class GuidedPlan(studio.studio.Plan):
    @classmethod
    def INPUT_TYPES(cls):
        spec=super().INPUT_TYPES()
        spec['required']['hint']=('STRING',{'default':''})
        return spec
    def run(self,hint,**kwargs):
        p,x=super().run(**kwargs)
        if hint.strip():
            p['wide']+=' The image shows: '+hint.strip()
            if len(hint.split())<=20:
                p['local']+=' '+hint.strip()
        return p,x
nodes.NODE_CLASS_MAPPINGS['OrionFullPlan']=GuidedPlan
graph=json.loads((here/'graph.json').read_text('utf8'))
stages={1:'Lecture de la photo',2:'Chargement de Qwen',3:'VAE de Klein',4:'Chargement de FLUX.2',7:'Masque',8:'Préparation et réparation',9:'Analyse du rendu',10:'Réinvention globale',21:'Analyse de la compression',22:'Kandinsky ImageSR',23:'Agrandissement SeedVR2',26:'Chargement de SeedVR2',29:'Restauration SeedVR2',31:'Correction LAB',34:'Découpage des tuiles',41:'Détails FLUX.2 Klein',44:'Fusion des tuiles',45:'Contours',46:'Protection des visages',47:'Finitions',48:'Écriture des fichiers'}
import qwen_edit,vram,local_edit,smart_mask
sam=smart_mask.SmartMask(folder_paths.models_dir)
nodes.NODE_CLASS_MAPPINGS.update(OrionRegion=local_edit.Region,OrionMaskedLatent=local_edit.MaskedLatent)
nodes.NODE_CLASS_MAPPINGS["OrionTiledEncoder"]=vram.TiledEncoder
nodes.NODE_CLASS_MAPPINGS['OrionEditComposite']=qwen_edit.Composite
stages.update(qwen_edit.STAGES)
async def init_qwen():
    if 'TextEncodeQwenImage21' not in nodes.NODE_CLASS_MAPPINGS:
        if not await nodes.load_custom_node(str(comfy_root/'comfy_extras/nodes_qwen.py'),module_parent='comfy_extras'):
            raise RuntimeError('Le module natif nodes_qwen.py est indisponible.')
class Local:
    client_id=None
    error=''
    def send_sync(self,event,data,*args):
        if event=='executing':
            i=int(data['node'])
            if i in stages: send('status',text=stages[i])
        if event=='execution_error':
            self.error=data.get('exception_message') or 'Échec du calcul'
            if 'OutOfMemoryError' in data.get('exception_type',''):
                self.error='OutOfMemoryError '+self.error
server=Local()
executor=execution.PromptExecutor(server,cache_args={'ram':0,'ram_inactive':0,'lru':0})
def progress(value,total,preview,*args,**kw):
    if total: send('step',value=int(value),total=int(total))
comfy.utils.set_progress_bar_global_hook(progress)
def render(req):
    start=time.monotonic()
    job=uuid.uuid4().hex
    target=Path(req['output']).resolve()
    target.mkdir(exist_ok=True,parents=True)
    folder_paths.set_output_directory(str(target))
    edit=req.get('edit')
    g=copy.deepcopy(graph)
    def setnode(key,**args):g[str(key)]['inputs'].update(args)
    for k,v in req['settings'].items():
        i,name=k.split('.')
        if name!='hint' and (name not in g[i]['inputs'] or isinstance(g[i]['inputs'][name],list)):
            raise ValueError(k)
        setnode(i,**{name:v})
    p=g['9']['inputs']
    if p['restorer']=='Kandinsky':
        # Do not validate unused SeedVR2 loaders in a Kandinsky-only library.
        setnode(33,seedvr=['22',0])
        for i in range(23,33):g.pop(str(i),None)
    p.setdefault('hint','')
    seed=p['seed_base']
    setnode(8,seed_repair=seed+500)
    tile=g['34']['inputs']['tile']
    setnode(34,overlap=round(tile*req.get('overlap',20)/100))
    preview=req['preview']
    setnode(48,filename_prefix=('Apercu' if preview else 'Orion')+'_'+time.strftime('%Y%m%d_%H%M%S')+'_'+job[:6])
    if preview:setnode(48,export_psd=False)
    with tempfile.TemporaryDirectory(prefix='orion_') as inp:
        folder_paths.set_input_directory(inp)
        with Image.open(req['source']) as f: photo=f.convert('RGB')
        with Image.open(req['mask']) as f: mask=f.convert('L')
        if edit:
            import hashlib
            asyncio.run(init_qwen())
            ref=None
            if edit.get('reference'):
                with Image.open(edit['reference']) as f:second=ImageOps.exif_transpose(f).convert('RGB')
                second.thumbnail((2048,2048),Image.Resampling.LANCZOS)
                ref='ref_'+hashlib.sha256(second.tobytes()+str(second.size).encode()).hexdigest()+'.png'
                second.save(Path(inp)/ref)
            if edit['area'] in ('paint','outside') and not mask.getbbox():
                raise ValueError('Peignez une zone ou choisissez le mode Auto.')
            if preview:photo.thumbnail((1024,1024),Image.Resampling.LANCZOS)
            if photo.width*photo.height>17000000:raise ValueError('Limite de 17 Mpx pour la retouche.')
            export=g['48']['inputs']
            g=qwen_edit.make(edit,preview,seed,ref)
            setnode(48,filename_prefix=export['filename_prefix'].replace('Orion_','Edit_'),export_psd=export['export_psd'])
        elif preview: photo.thumbnail((1024//int(p['scale'][1]),)*2,Image.Resampling.LANCZOS)
        if mask.size!=photo.size: mask=mask.resize(photo.size,Image.Resampling.BILINEAR)
        photo.putalpha(ImageOps.invert(mask))
        # Content key lets ComfyUI reuse the expensive branches on finishing changes.
        import hashlib
        name=hashlib.sha256(photo.tobytes()+str(photo.size).encode()).hexdigest()+'.png'
        photo.save(Path(inp)/name)
        setnode(1,image=name)
        valid=asyncio.run(execution.validate_prompt(job,g,None))
        if not valid[0]:raise ValueError(str(valid[3] or valid[1])[:900])
        server.error=''
        executor.execute(g,job,{'client_id':'local'},valid[2])
        if not executor.success:raise RuntimeError(server.error or 'Rendu interrompu')
        info=executor.history_result['outputs']['48']['images'][0]
        path=target/info['subfolder']/info['filename']
        if not path.is_file():raise RuntimeError('Fichier de sortie introuvable')
        return dict(path=str(path),preview=preview,seconds=round(time.monotonic()-start,1))

def dispatch(req):
    global executor
    edit=req.get('edit')
    if not edit or not torch.cuda.is_available():
        send('done',**render(req))
        return
    start=time.monotonic()
    wanted=min(640,edit['resolution']) if req['preview'] else edit['resolution']
    refs=2 if edit.get('reference') else 1
    allow=edit.get('allow_reduce',True)
    reason=''
    try:
        for index,(size,forced) in enumerate(vram.attempts(wanted,allow)):
            if index:
                send('status',text=f'Mémoire insuffisante • nouvelle tentative à {size} px')
                executor=execution.PromptExecutor(server,cache_args={'ram':0,'ram_inactive':0,'lru':0})
            free,total=vram.memory_info()
            if index or free<10*1024**3:
                vram.cleanup()
                free,total=vram.memory_info()
            available=free//vram.MIB
            if available<4096:
                raise RuntimeError(f'Seulement {available} Mio libres. Fermez une application GPU et relancez.')
            plan=vram.policy(size,available,refs,edit.get('cache','default'),forced)
            vram.mm.EXTRA_RESERVED_VRAM=max(vram.BASE,plan['reserve']*vram.MIB)
            send('vram',resolution=size,requested=wanted,free=available,total=total//vram.MIB,attempt=index+1,**plan)
            config=dict(edit,**plan,resolution=size)
            try:
                with vram.Monitor() as monitor:
                    result=render(dict(req,edit=config))
            except Exception as exc:
                if not vram.oom(exc):raise
                reason=str(exc)[:200]
                send('oom',resolution=size,reason=reason,**monitor.stats)
                continue
            send('done',**result,resolution=size,requested=wanted,attempts=index+1,
                 elapsed=round(time.monotonic()-start,1),**monitor.stats)
            return
        executor=execution.PromptExecutor(server,cache_args={'ram':0,'ram_inactive':0,'lru':0})
        vram.cleanup()
        raise RuntimeError('VRAM insuffisante après les essais. '+reason)
    finally:
        vram.mm.EXTRA_RESERVED_VRAM=vram.BASE

def handle(req):
    if req.get("action")=="sam":
        send("status",text="SAM • Sélection intelligente")
        preferred='cuda' if torch.cuda.is_available() and vram.memory_info()[0]>=3*1024**3 else 'cpu'
        if sam.key==req["key"] and sam.predictor is not None:
            preferred=sam.device
            img=sam.image
        else:
            with Image.open(req["source"]) as src:
                src.draft('RGB',(2048,2048))
                img=src.convert("RGB")
            img.thumbnail((2048,2048),Image.Resampling.LANCZOS)
        mask,device=sam.predict(img,req["selection"],req["key"],preferred)
        mask.resize(tuple(req["size"]),Image.Resampling.NEAREST).save(req["target"])
        send("sam",path=req["target"],device=device)
        return
    if sam.predictor is not None:
        sam.clear()
        if torch.cuda.is_available():torch.cuda.empty_cache()
    dispatch(req)

send('ready',text=torch.cuda.get_device_name(0) if torch.cuda.is_available() else 'CPU')
for line in sys.stdin:
    try:handle(json.loads(line))
    except Exception as exc:
        traceback.print_exc()
        send('error',text=str(exc)[:900])

