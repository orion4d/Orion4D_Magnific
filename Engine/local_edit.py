"""Qwen region and noise mask operations, independent of the desktop interface."""
import torch
from torch.nn import functional as F

def bounds(mask,context):
    # Mask is BHW. Keep the crop inside the source even near an edge.
    visible=mask[0]>0
    xs=torch.where(visible.any(dim=0))[0]
    ys=torch.where(visible.any(dim=1))[0]
    if not len(xs):raise ValueError("Select an area before local editing.")
    h,w=visible.shape
    x,y,r,b=int(xs[0]),int(ys[0]),int(xs[-1])+1,int(ys[-1])+1
    side=max(96,round(max(r-x,b-y)*(1+2*context/100)))
    cw,ch=min(side,w),min(side,h)
    left=max(0,min(w-cw,(x+r-cw)//2))
    top=max(0,min(h-ch,(y+b-ch)//2))
    return left,top,left+cw,top+ch

class Region:
    RETURN_TYPES=("IMAGE","MASK","ORION_REGION")
    FUNCTION="crop"
    @classmethod
    def INPUT_TYPES(cls):
        return {"required":{"image":("IMAGE",),"mask":("MASK",),"context":("INT",{"min":0,"max":100,"default":25})}}
    def crop(self,image,mask,context):
        x,y,r,b=bounds(mask,context)
        print("ORION_LOCAL",x,y,r,b,flush=True)
        return image[:,y:b,x:r,:],mask[:,y:b,x:r],(x,y,r,b)

class MaskedLatent:
    RETURN_TYPES=("LATENT",)
    FUNCTION="prepare"
    @classmethod
    def INPUT_TYPES(cls):
        return {"required":{"conditioning":("CONDITIONING",),"mask":("MASK",),"latent":("LATENT",)}}
    def prepare(self,conditioning,mask,latent):
        # Use the exact Qwen source latent already encoded at the target size.
        ref=conditioning[0][1]["reference_latents"][0]
        if ref.shape!=latent["samples"].shape:raise ValueError("Qwen reference shape mismatch")
        # Grow only the sampling mask by one latent cell. The output mask is unchanged.
        small=F.adaptive_max_pool2d(mask.float().unsqueeze(1),ref.shape[-2:])
        noise=F.max_pool2d(small,3,1,1).clamp(0,1)
        return (dict(latent,samples=ref.clone(),noise_mask=noise),)

def paste(original,patch,region,resize):
    x,y,r,b=region
    out=original.clone()
    out[:,y:b,x:r,:]=resize(patch,r-x,b-y)
    return out

