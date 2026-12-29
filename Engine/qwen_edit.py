"""Qwen Image 2.1 Turbo. The edit branch keeps output geometry and has no upscaler."""
import torch,local_edit
import numpy as np
from scipy.ndimage import gaussian_filter
import Orion4D_Upscaler_Pro as studio

SIGMAS="1.0, 0.978453, 0.95418, 0.926626, 0.89508, 0.845148, 0.704534, 0.414568, 0"
STAGES={60:"Qwen • Modèle Turbo",61:"Qwen • Encodeur visuel 8B",62:"Qwen • VAE",63:"Qwen • Mémoire",64:"Qwen • Analyse de la consigne",69:"Qwen • Retouche en 8 étapes",70:"Qwen • Décodage",71:"Qwen • Fusion du masque"}

class Composite:
    RETURN_TYPES=("IMAGE","IMAGE","MASK","IMAGE")
    FUNCTION="apply"
    @classmethod
    def INPUT_TYPES(cls):
        return {"required":{"photo":("IMAGE",),"edit":("IMAGE",),"mask":("MASK",),
            "area":(["auto","all","paint","outside"],),
            "amount":("FLOAT",{"min":0.0,"max":1.0,"default":1.0}),
            "feather":("FLOAT",{"min":0.0,"max":64.0,"default":4.0})},"optional":{"region":("ORION_REGION",)}}
    def apply(self,photo,edit,mask,area,amount,feather,region=None):
        h,w=photo.shape[1:3]
        print("ORION_AI_SIZE",*edit.shape[1:3],flush=True)
        orig=photo.cpu().float()[...,:3]
        patch=edit.cpu().float()[...,:3]
        result=local_edit.paste(orig,patch,region,studio.studio.resize) if region else studio.studio.resize(patch,w,h)
        m=mask.cpu().float().clamp(0,1)
        if area=="all" or (area=="auto" and not m.any()):
            m=torch.ones((1,h,w))
        else:
            if area=="outside":m=1-m
            if feather:
                # Interior feather so that every protected pixel remains identical.
                smooth=gaussian_filter(m.numpy(),sigma=(0,feather,feather))
                m=m*torch.from_numpy(np.clip(2*smooth-1,0,1))
        alpha=(m*amount*255).round()/255
        return orig,result,alpha,torch.lerp(orig,result,alpha[...,None]).mul(255).round()/255

def make(edit,preview,seed,ref):
    prompt=edit["prompt"].strip()
    if not prompt: raise ValueError("Écrivez une consigne de retouche.")
    if "<image_1>" not in prompt:prompt="Edit <image_1>. "+prompt
    if ref and "<image_2>" not in prompt:prompt+=" Use <image_2> as a visual reference."
    resolution=int(edit["resolution"])
    if preview: resolution=min(resolution,640)
    g={}
    def add(i,t,**inputs):
        g[str(i)]={"class_type":t,"inputs":inputs}
        return [str(i),0]
    photo=add(1,"LoadImage",image="")
    model=add(60,"UNETLoader",unet_name="qwen_image_2.1_turbo_int8_convrot.safetensors",weight_dtype="default")
    clip=add(61,"CLIPLoader",clip_name="qwen3vl_8b_int8_convrot.safetensors",type="qwen_image",device="default")
    vae=add(62,"VAELoader",vae_name="qwen_image_2.1_vae_bf16.safetensors")
    model=add(63,"QwenImage21Cache",model=model,device=edit.get("storage","auto"),dtype=edit.get("cache","default"))
    local=edit.get('local',False)
    images={"images.image_1":photo}
    if local:
        if edit["area"]!="paint":raise ValueError("Local edit requires a selection.")
        images["images.image_1"]=add(74,"OrionRegion",image=photo,mask=["1",1],context=int(edit.get("context",25)))
    if ref:images["images.image_2"]=add(72,"LoadImage",image=ref)
    tile=edit.get("tile",0)
    encoder=add(73,"OrionTiledEncoder",vae=vae,tile=tile) if tile else vae
    pos=add(64,"TextEncodeQwenImage21",clip=clip,vae=encoder,prompt=prompt,negative_prompt="",resolution=resolution,**images)
    noise=add(65,"RandomNoise",noise_seed=seed)
    schedule=add(66,"ManualSigmas",sigmas=SIGMAS)
    sampler=add(67,"KSamplerSelect",sampler_name="euler")
    guider=add(68,"CFGGuider",model=model,positive=pos,negative=["64",1],cfg=1.)
    start=add(75,"OrionMaskedLatent",conditioning=pos,mask=["74",1],latent=["64",2]) if local else ["64",2]
    latent=add(69,"SamplerCustomAdvanced",noise=noise,guider=guider,sampler=sampler,sigmas=schedule,latent_image=start)
    image=(add(70,"VAEDecodeTiled",samples=latent,vae=vae,tile_size=tile,overlap=64,temporal_size=64,temporal_overlap=8)
           if tile else add(70,"VAEDecode",samples=latent,vae=vae))
    add(71,"OrionEditComposite",photo=photo,edit=image,mask=["1",1],area=edit["area"],amount=edit["amount"],feather=edit["feather"])
    if local:g["71"]["inputs"]["region"]=["74",2]
    add(48,"OrionUpscalerProExport",base=["71",0],creation=["71",1],zone=["71",2],rendu=["71",3],export_psd=False,filename_prefix="Edit")
    return g

