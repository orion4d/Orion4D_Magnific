"""Configuration and bounded recovery policy for Orion's private Qwen worker."""
import gc
import threading
import torch
import comfy.model_management as mm

MIB=1024**2
SIZES=(2048,1536,1280,1024,768,640,512)
BASE=mm.EXTRA_RESERVED_VRAM

def memory_info():
    free,total=torch.cuda.mem_get_info()
    # On Windows CUDA may include memory unavailable on the physical board.
    try:
        import pynvml as nv
        nv.nvmlInit()
        try:
            handle=nv.nvmlDeviceGetHandleByIndex(torch.cuda.current_device())
            free=min(free,nv.nvmlDeviceGetMemoryInfo(handle).free)
        finally:nv.nvmlShutdown()
    except Exception:pass
    return free,total

def cleanup():
    gc.collect()
    mm.unload_all_models()
    gc.collect()
    mm.soft_empty_cache(force=True)

def oom(error):
    s=str(error).lower()
    return isinstance(error,torch.cuda.OutOfMemoryError) or any(t in s for t in
        ('out of memory','outofmemoryerror','cuda_error_out_of_memory','cublas_status_alloc_failed',
         'allocation on device','mémoire insuffisante','cuda error: memory allocation'))

def policy(size,available,refs,requested,forced=False):
    # Direct 1024 peaked at 13,070 MiB reserved by PyTorch on the 4060 Ti.
    heavy=size>=1280 or refs>1 or available<14336 or forced
    extreme=forced or available<9216 or (refs>1 and size>=1536)
    dtype=requested if requested!='default' else ('int4' if extreme else 'int8' if heavy else 'default')
    if forced:dtype='int4'
    return dict(cache=dtype,storage='cpu' if heavy else 'auto',
                tile=512 if extreme else 768 if heavy else 0,
                reserve=2048 if extreme else 1536 if heavy else 1024)

def attempts(size,allow):
    yield size,False
    yield size,True
    if allow:
        yield from ((x,True) for x in SIZES if x<size)

class Monitor:
    def __init__(self):
        self.peak=0
        self.stop=threading.Event()
        self.thread=None
        self.nv=None
    def __enter__(self):
        torch.cuda.reset_peak_memory_stats()
        try:
            import pynvml as nv
            nv.nvmlInit()
            self.nv=nv
            handle=nv.nvmlDeviceGetHandleByIndex(torch.cuda.current_device())
            def sample():
                while not self.stop.is_set():
                    try:self.peak=max(self.peak,int(nv.nvmlDeviceGetMemoryInfo(handle).used/MIB))
                    except Exception:break
                    self.stop.wait(.1)
            self.thread=threading.Thread(target=sample,daemon=True)
            self.thread.start()
        except Exception:pass
        return self
    def __exit__(self,*args):
        self.stop.set()
        if self.thread:self.thread.join(1)
        if self.nv:
            try:self.nv.nvmlShutdown()
            except Exception:pass
        self.stats=dict(allocated=int(torch.cuda.max_memory_allocated()/MIB),
                        reserved=int(torch.cuda.max_memory_reserved()/MIB),board=self.peak)

class TiledEncoder:
    RETURN_TYPES=('VAE',)
    FUNCTION='wrap'
    @classmethod
    def INPUT_TYPES(cls):
        return {'required':{'vae':('VAE',),'tile':('INT',{'default':512,'min':256,'max':1024})}}
    def wrap(self,vae,tile):
        class Encoder:
            def encode(self,x):
                return vae.encode_tiled(x,tile_x=tile,tile_y=tile,overlap=64)
        return (Encoder(),)

