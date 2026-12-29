"""Orion4D_Upscaler_Pro — ComfyUI entry point. Includes compatibility IDs for both previous graphs."""
from pathlib import Path
import numpy as np
import torch
import torch.nn.functional as F
from scipy.ndimage import maximum_filter
import folder_paths
from . import studio, finish, psd

CATEGORY="Orion4D_Upscaler_Pro"
MODES=["Auto","Partout","Zone peinte","Proteger la zone peinte"]


def zone(mask,h,w,mode,softness=0):
    m=mask.detach().cpu().float().reshape(-1,*mask.shape[-2:])
    if len(m)!=1:
        raise ValueError("Un seul masque par rendu.")
    if mode=="Partout" or (mode=="Auto" and not m.any()):
        return torch.ones(1,h,w)
    if mode=="Proteger la zone peinte":
        m=1-m
    m=F.interpolate(m[None],size=(h,w),mode="bilinear",align_corners=False)[0].clamp(0,1)
    if softness:
        m=torch.from_numpy(studio.blur(m[0].numpy(),softness))[None].clamp(0,1)
    return m


class Repair(studio.Node):
    CATEGORY=CATEGORY
    RETURN_TYPES=("IMAGE","MASK")
    RETURN_NAMES=("source","defauts")
    @classmethod
    def INPUT_TYPES(cls):
        return {"required":{"source":("IMAGE",),"mask":("MASK",),
            "model":("MODEL",{"lazy":True}),"clip":("CLIP",{"lazy":True}),"vae":("VAE",{"lazy":True}),
            "repair":("BOOLEAN",{"default":False}),"region":(MODES[1:],),
            "strength":("FLOAT",{"min":0.,"max":1.,"step":.05,"default":1.}),
            "seed_repair":("INT",{"default":542,"min":0,"max":2**50})}}

    def check_lazy_status(self,repair,strength,**kw):
        if not repair or not strength:
            return []
        return [k for k in ("model","clip","vae") if kw.get(k) is None]

    @torch.inference_mode()
    def run(self,source,mask,repair,region,strength,seed_repair,model=None,clip=None,vae=None):
        if len(source)!=1:
            raise ValueError("Charger une seule photo.")
        src=source[...,:3].cpu().float()
        h,w=src.shape[1:3]
        if not repair or strength==0:
            return src,torch.zeros(1,h,w)
        import comfy.sample,comfy.samplers,node_helpers,cv2
        from comfy_extras.nodes_flux import get_schedule
        scale=min(1.,1536/max(h,w))
        sw,sh=[max(16,16*round(n*scale/16)) for n in (w,h)]
        latent=vae.encode(studio.resize(src,sw,sh))
        def reference(text):
            emb=clip.encode_from_tokens_scheduled(clip.tokenize(text))
            return node_helpers.conditioning_set_values(emb,{"reference_latents":[latent]},append=True)
        prompt=("Repair this old damaged photograph: remove every scratch, crack, crease, fold line, dust speck, hair, "
                "fiber, spot, stain and tear. Keep everything else exactly the same: same people, faces, expressions, "
                "hair, clothes, objects, composition, lighting and colors.")
        noise=comfy.sample.prepare_noise(latent,seed_repair)
        samples=comfy.sample.sample_custom(model,noise,1.,comfy.samplers.sampler_object("euler"),
            get_schedule(4,sw*sh//256),reference(prompt),reference(""),latent,seed=seed_repair)
        fixed=studio.resize(vae.decode(samples).cpu().float(),w,h)[0].numpy()
        a=src[0].numpy()
        median=cv2.medianBlur((a*255).clip(0,255).astype("uint8"),9).astype("float32")/255
        corrected=(fixed+studio.blur(median-fixed,12)).clip(0,1)
        delta=finish.y(a-corrected)
        defect=np.maximum(abs(delta-studio.blur(delta,3)),abs(studio.blur(delta,1)))
        weight=studio.blur(maximum_filter(((defect-.07)/.09).clip(0,1),9),2)
        alpha=torch.from_numpy(weight)[None]*zone(mask,h,w,region,1)*strength
        return torch.lerp(src,torch.from_numpy(corrected)[None],alpha[...,None]),alpha


class Paint(studio.Node):
    CATEGORY=CATEGORY
    RETURN_TYPES=("MASK",)
    @classmethod
    def INPUT_TYPES(cls):
        return {"required":{"mask":("MASK",),"source":("IMAGE",),"mode":(MODES,)}}
    def run(self,mask,source,mode):
        return (zone(mask,*source.shape[1:3],mode),)


class Global(studio.GlobalChoice):
    CATEGORY=CATEGORY
    @classmethod
    def INPUT_TYPES(cls):
        spec=super().INPUT_TYPES()
        spec["required"]["mask"]=("MASK",)
        return spec
    def check_lazy_status(self,plan,source,mask,generated=None):
        return super().check_lazy_status(plan,source,generated) if mask.any() else []
    def run(self,plan,source,mask,generated=None):
        if not plan["global_on"] or not mask.any():
            return (source,)
        edited=super().run(plan,source,generated)[0]
        return (torch.lerp(source,edited,mask[...,None]),)


class Layers(studio.Output):
    CATEGORY=CATEGORY
    RETURN_TYPES=("IMAGE","IMAGE","MASK","IMAGE")
    RETURN_NAMES=("base","creation","zone","rendu")
    @classmethod
    def INPUT_TYPES(cls):
        spec=super().INPUT_TYPES()
        spec["required"]["mask"]=("MASK",)
        spec["required"]["feather"]=("FLOAT",{"min":0.,"max":16.,"default":2.,"step":.5})
        return spec
    def run(self,plan,base,image,mask,hdr,style,grain,feather):
        h,w=base.shape[1:3]
        m=zone(mask,h,w,"Zone peinte",feather*w/mask.shape[-1])
        faithful=super().run(dict(plan,creative=False),base,base,hdr,style,grain)[0]
        creative=super().run(plan,base,image,hdr,style,grain)[0] if plan["creative"] else faithful
        # Compose using the same 8-bit values as Photoshop, including the painted mask.
        b,c,m=[torch.round(x.clamp(0,1)*255) for x in (faithful,creative,m)]
        final=torch.round(torch.lerp(b,c,m[...,None]/255))/255
        return b/255,c/255,m/255,final


class Export(studio.Node):
    CATEGORY=CATEGORY
    OUTPUT_NODE=True
    RETURN_TYPES=("IMAGE",)
    @classmethod
    def INPUT_TYPES(cls):
        return {"required":{"base":("IMAGE",),"creation":("IMAGE",),"zone":("MASK",),"rendu":("IMAGE",),
            "export_psd":("BOOLEAN",{"default":True}),
            "filename_prefix":("STRING",{"default":"Orion/UpscalerPro"})},
            "hidden":{"prompt":"PROMPT","extra_pnginfo":"EXTRA_PNGINFO"}}
    def run(self,base,creation,zone,rendu,export_psd,filename_prefix,prompt=None,extra_pnginfo=None):
        from nodes import SaveImage
        if any(len(x)!=1 for x in (base,creation,zone,rendu)):
            raise ValueError("Exporter une seule photo à la fois.")
        saved=SaveImage().save_images(rendu,filename_prefix,prompt,extra_pnginfo)
        if export_psd:
            info=saved["ui"]["images"][0]
            target=(Path(folder_paths.get_output_directory())/info["subfolder"]/info["filename"]).with_suffix(".psd")
            def u8(x):
                return np.rint(x[0].cpu().numpy().clip(0,1)*255).astype("uint8")
            psd.write(target,u8(base),u8(creation),u8(zone),u8(rendu))
            print("Orion4D_Upscaler_Pro PSD",target)
        return saved


class LegacyFaces(studio.Protect):
    @classmethod
    def INPUT_TYPES(cls):
        spec=super().INPUT_TYPES()
        spec["required"].pop("plan")
        return spec
    def run(self,**kwargs):
        return super().run({"creative":True,"trust":0.,"r":0},**kwargs)


NODE_CLASS_MAPPINGS={**studio.NODE_CLASS_MAPPINGS,
    "OrionKleinSlice":studio.Slice,"OrionKleinMerge":studio.Merge,
    "OrionKleinColor":studio.Color,"OrionKleinFaces":LegacyFaces,
    "OrionUpscalerProRepair":Repair,"OrionUpscalerProPaint":Paint,"OrionUpscalerProGlobal":Global,
    "OrionUpscalerProLayers":Layers,"OrionUpscalerProExport":Export}
NODE_DISPLAY_NAME_MAPPINGS={k:"Orion • "+v.__name__ for k,v in NODE_CLASS_MAPPINGS.items()}


# Older saved ComfyUI workflows still refer to these five class IDs.
for key, cls in tuple(NODE_CLASS_MAPPINGS.items()):
    if key.startswith("OrionUpscalerPro"):
        alias = key.replace("OrionUpscalerPro", "OrionMagnific", 1)
        NODE_CLASS_MAPPINGS[alias] = cls
        NODE_DISPLAY_NAME_MAPPINGS[alias] = NODE_DISPLAY_NAME_MAPPINGS[key] + " (legacy)"
