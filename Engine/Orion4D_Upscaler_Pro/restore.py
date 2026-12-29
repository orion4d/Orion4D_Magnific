import torch
import folder_paths
from . import ksr_torch as K

K.RELEASE_CONFIG.update(baked_visual_modulation=True,
    baked_timesteps=[.005,.01,.015,.02,.025,.035,.05]+K.RELEASE_CONFIG["baked_timesteps"])
DIT="kandinsky_imagesr_2_0_bf16.safetensors"
VAE="kandinsky_imagesr_2_0_vae.safetensors"

def paths():
    return folder_paths.get_full_path("diffusion_models",DIT),folder_paths.get_full_path("vae",VAE)

@torch.inference_mode()
def restore(image,factor,level):
    from diffusers import AutoencoderKL
    from safetensors.torch import load_file
    import comfy.model_management as mm
    from comfy.utils import ProgressBar
    dit,ae=paths()
    if not (dit and ae):
        raise FileNotFoundError(f"Vérifier diffusion_models/{DIT} et vae/{VAE}")
    device=mm.get_torch_device()
    if device.type!='cuda' or not torch.cuda.is_bf16_supported():
        raise RuntimeError("Kandinsky BF16 nécessite ici un GPU CUDA BF16. Choisir SeedVR2.")
    mm.free_memory(12*1024**3,device)
    mm.soft_empty_cache()
    vae=model=None
    try:
        vae=AutoencoderKL(in_channels=3,out_channels=3,latent_channels=16,
            down_block_types=('DownEncoderBlock2D',)*4,up_block_types=('UpDecoderBlock2D',)*4,
            block_out_channels=(128,256,512,512),layers_per_block=2,
            use_quant_conv=False,use_post_quant_conv=False,scaling_factor=.3611)
        vae.load_state_dict(load_file(ae),strict=True)
        vae.eval().to(device,torch.bfloat16)
        model=K.load_transformer(dit).to(device)
        t=K.resolve_t(factor,level,model.baked)
        idx=torch.tensor([K.t_index(t,model.baked)],device=device)
        def encode(x):
            z=vae.encode(x.movedim(-1,1).to(device,torch.bfloat16)*2-1).latent_dist.mean
            return z.float()*K.VAE_SCALE
        def step(z):
            mm.throw_exception_if_processing_interrupted()
            return model(z.to(device),idx).float()
        def decode(z):
            decoded=vae.decode((z/K.VAE_SCALE).to(device,torch.bfloat16)).sample
            return decoded.float().movedim(1,-1)*.5+.5
        bar=ProgressBar(K.count_tiles(image.shape[1],image.shape[2],factor))
        return K.upscale_image(image[0,...,:3],factor,t,step,encode,decode,on_tile=lambda:bar.update(1))[None]
    finally:
        del model,vae
        mm.soft_empty_cache()


