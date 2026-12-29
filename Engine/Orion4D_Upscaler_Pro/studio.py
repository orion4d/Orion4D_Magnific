"""Orion Klein • single-image workflows, NHWC float CPU."""
import math
from pathlib import Path
import numpy as np
from PIL import Image
import torch
from scipy.ndimage import gaussian_filter, minimum_filter
import folder_paths


def blur(a, sigma):
    return gaussian_filter(a, sigma, axes=(0, 1))


def grid(w, h, tile, overlap):
    def starts(n):
        count = max(1, math.ceil((n-overlap)/(tile-overlap)))
        return np.rint(np.linspace(0, max(0, n-tile), count)).astype(int)
    return [(x,y,min(x+tile,w),min(y+tile,h)) for y in starts(h) for x in starts(w)]


class Slice:
    CATEGORY = "Orion4D_Upscaler_Pro"
    FUNCTION = "run"
    RETURN_TYPES = ("IMAGE","ORION_LAYOUT","INT")
    RETURN_NAMES = ("tiles","layout","tile_seed")
    OUTPUT_IS_LIST = (True,False,True)

    @classmethod
    def INPUT_TYPES(cls):
        return {"required":{"image":("IMAGE",),
            "stage":(["SeedVR2","Klein"],),
            "scale":("FLOAT",{"default":1.0,"min":1.0,"max":4.0,"step":0.25}),
            "tile":("INT",{"default":1024,"min":256,"max":4096,"step":64}),
            "overlap":("INT",{"default":204,"min":0,"max":1024}),
            "seed_base":("INT",{"default":1000,"min":0,"max":2**50})}}

    def run(self,image,stage,scale,tile,overlap,seed_base):
        if len(image)!=1 or overlap>tile//2:
            raise ValueError("Une image par rendu. Recouvrement maximal = moitié de la tuile.")
        _,h,w,_=image.shape
        w,h=[max(16,16*round(n*scale/16)) for n in (w,h)]
        if w*h>17_000_000:
            raise ValueError("Sortie supérieure à 17 Mpx. Réduire scale.")
        source=image.cpu()[...,:3]
        if (w,h)!=source.shape[1:3][::-1]:
            im=Image.fromarray((source[0].numpy().clip(0,1)*255).round().astype('uint8'))
            source=torch.from_numpy(np.array(im.resize((w,h),Image.Resampling.LANCZOS))).float()[None]/255
        direct=stage=="SeedVR2" and w*h<=8_000_000
        boxes=[(0,0,w,h)] if direct else grid(w,h,tile,overlap)
        chunks=[source[:,y:b,x:r].contiguous() for x,y,r,b in boxes]
        return chunks,(w,h,boxes,overlap,stage),list(range(seed_base,seed_base+len(boxes)))


class Color:
    CATEGORY="Orion4D_Upscaler_Pro"
    RETURN_TYPES=("IMAGE",)
    FUNCTION="run"

    @classmethod
    def INPUT_TYPES(cls):
        return {"required":{"generated":("IMAGE",),"reference":("IMAGE",),
            "strength":("FLOAT",{"default":1.0,"min":0.0,"max":1.0,"step":0.05})}}

    def run(self,generated,reference,strength):
        a=generated.cpu().numpy()[0]
        delta=reference.cpu().numpy()[0]-a
        for radius in (1,2,4,8,16):
            delta=blur(delta,radius)
        return (torch.from_numpy((a+strength*delta).clip(0,1))[None],)


def ramp(start,end,spans,feather):
    p=np.arange(start,end,dtype=np.float32)+.5
    mask=np.ones_like(p)
    for left,right in spans:
        if start<left<end and right>end:
            dist=end-left
            direction=(left+end)/2-p
        elif left<start<right and right<end:
            dist=right-start
            direction=p-(right+start)/2
        else:
            continue
        band=max(1,min(dist,feather))
        mask*=.5+.5*np.sin(np.pi*np.clip(direction/band,-.5,.5))
    return mask


class Merge:
    CATEGORY="Orion4D_Upscaler_Pro"
    INPUT_IS_LIST=True
    RETURN_TYPES=("IMAGE",)
    FUNCTION="run"

    @classmethod
    def INPUT_TYPES(cls):
        return {"required":{"tiles":("IMAGE",),"layout":("ORION_LAYOUT",)}}

    def run(self,tiles,layout):
        w,h,boxes,ov,stage=layout[0]
        if len(tiles)!=len(boxes):
            raise ValueError("Nombre de tuiles incohérent")
        if len(tiles)==1:
            return (tiles[0],)
        result=np.zeros((h,w,3),np.float32)
        weights=np.zeros((h,w,1),np.float32)
        xs={(x,r) for x,y,r,b in boxes}
        ys={(y,b) for x,y,r,b in boxes}
        feather=64 if stage=="Klein" else ov
        for tensor,(x,y,r,b) in zip(tiles,boxes):
            a=tensor[0].cpu().numpy()
            window=np.outer(ramp(y,b,ys,feather),ramp(x,r,xs,feather))[...,None]
            result[y:b,x:r]+=a*window
            weights[y:b,x:r]+=window
        if weights.min()<=0:
            raise ValueError("Grille de fusion incomplète")
        return (torch.from_numpy(result/weights)[None],)


class Protect:
    CATEGORY="Orion4D_Upscaler_Pro"
    RETURN_TYPES=("IMAGE","MASK")
    FUNCTION="run"

    @classmethod
    def INPUT_TYPES(cls):
        return {"required":{"plan":("ORION_PLAN",),"source":("IMAGE",),"faithful":("IMAGE",),"creative":("IMAGE",),
            "protect":("BOOLEAN",{"default":True}),
            "face_detail":("FLOAT",{"default":.8,"min":0.,"max":1.,"step":.05}),
            "skin_detail":("FLOAT",{"default":.5,"min":0.,"max":1.,"step":.05})}}

    @torch.inference_mode()
    def run(self,plan,source,faithful,creative,protect,face_detail,skin_detail):
        out=creative[0].cpu().numpy().copy()
        H,W=out.shape[:2]
        alpha=np.zeros((H,W),np.float32)
        if not protect or not plan["creative"]:
            return creative,torch.from_numpy(alpha)[None]
        from facexlib.detection import init_detection_model
        from facexlib.parsing import init_parsing_model
        root=Path(folder_paths.models_dir)/"facexlib"
        for name in ("detection_Resnet50_Final.pth","parsing_bisenet.pth"):
            if not (root/name).is_file():
                raise FileNotFoundError(str(root/name))
        src=np.rint(source[0,...,:3].cpu().numpy().clip(0,1)*255).astype('uint8')
        h,w=src.shape[:2]
        det=init_detection_model("retinaface_resnet50",device="cpu",model_rootpath=str(root))
        faces=det.detect_faces(src[:,:,::-1].copy(),conf_threshold=.95)
        del det
        parser=None
        for face in faces:
            x,y,r,b=map(float,face[:4])
            width=(r-x)*W/w
            if width<48:
                continue
            cx,cy=(x+r)/2,(y+b)/2+.08*(b-y)
            half=.85*max(r-x,b-y)
            l,t=max(0,round(cx-half)),max(0,round(cy-half))
            u,v=min(w,round(cx+half)),min(h,round(cy+half))
            if l>=u or t>=v:
                continue
            if parser is None:
                parser=init_parsing_model("bisenet",device="cpu",model_rootpath=str(root))
            crop=Image.fromarray(src[t:v,l:u]).resize((512,512),Image.Resampling.BICUBIC)
            z=torch.from_numpy(np.array(crop)).float()/255
            z=(z-torch.tensor([.485,.456,.406]))/torch.tensor([.229,.224,.225])
            labels=parser(z.permute(2,0,1)[None])[0].argmax(1)[0].numpy()
            if np.isin(labels,[1,2,3,4,5,10,11,12,13]).mean()<.05:
                continue
            i,j,k,m=round(l*W/w),round(t*H/h),round(u*W/w),round(v*H/h)
            def mask(ids):
                mat=Image.fromarray(np.isin(labels,ids).astype('float32'))
                arr=np.array(mat.resize((k-i,m-j),Image.Resampling.BILINEAR))
                eroded=minimum_filter(arr,2*max(1,round(4*width/1034))+1)
                return blur(eroded,max(2,10*width/1034))[...,None]
            blend=mask(list(range(1,15)))
            skin=mask([1,7,8,10,14])
            a=out[j:m,i:k]
            f=faithful[0,j:m,i:k].cpu().numpy()
            tr=plan["trust"]
            sigma=max(1,width/40*np.clip(1+.1*plan["r"],.4,2)*(1+3*tr))
            base=blur(f,sigma)
            high=a-blur(a,sigma)
            fine=f-base
            def energy(x):
                return blur(np.abs(x).mean(-1,keepdims=True),max(2,width/25))
            ratio=energy(fine)/(energy(high)+1e-5)
            def texture(amount,cap):
                return high*amount*np.minimum(1,cap*ratio)+fine*(1-amount)
            patch=base+texture(face_detail+(1-face_detail)*tr,1.5/max(.001,1-tr))*(1-skin)+texture(skin_detail,1.25)*skin
            a[:]=a*(1-blend)+patch.clip(0,1)*blend
            alpha[j:m,i:k]=np.maximum(alpha[j:m,i:k],blend[...,0])
        return torch.from_numpy(out)[None],torch.from_numpy(alpha)[None]


from . import finish,restore

def blockiness(x):
    vals=[]
    for axis in (0,1):
        a=np.abs(np.diff(x,axis=axis)).mean(axis=1-axis)
        phase=np.arange(a.size)%8
        vals.append(max(a[phase==k].mean()/(a[phase!=k].mean()+1e-6) for k in range(8)) if len(a)>=31 else 1)
    return float(np.mean(vals))

def resize(image,w,h):
    if image.shape[1:3]==(h,w):
        return image
    a=(image[0].cpu().numpy().clip(0,1)*255).round().astype('uint8')
    result=Image.fromarray(a).resize((w,h),Image.Resampling.LANCZOS)
    return torch.from_numpy(np.array(result))[None].float()/255

class Node:
    CATEGORY='Orion4D_Upscaler_Pro'
    FUNCTION='run'
    RETURN_TYPES=('IMAGE',)

class Plan(Node):
    RETURN_TYPES=('ORION_PLAN','IMAGE')
    RETURN_NAMES=('plan','source')
    @classmethod
    def INPUT_TYPES(cls):
        return {'required':{'image':('IMAGE',),'restorer':(['Auto','Kandinsky','SeedVR2'],),
            'scale':(['x2','x4'],),'creativity':('INT',{'default':0,'min':-10,'max':10}),
            'resemblance':('INT',{'default':0,'min':-10,'max':10}),
            'reimagine':(['Auto','On','Off'],),'kind':(['Photo','Illustration'],),
            'denoise_source':('BOOLEAN',{'default':False}),
            'seed_base':('INT',{'default':42,'min':0,'max':2**50})}}
    def run(self,image,restorer,scale,creativity,resemblance,reimagine,kind,denoise_source,seed_base):
        import json
        if len(image)!=1:
            raise ValueError('Charger une seule image.')
        x=image.cpu()[...,:3]
        _,h,w,_=x.shape
        factor=int(scale[1])
        W,H=[max(16,round(n*factor/16)*16) for n in (w,h)]
        if W*H>17000000:
            raise ValueError('Sortie supérieure à 17 Mpx. Réduire la source ou choisir x2.')
        if denoise_source:
            import cv2
            arr=(x[0].numpy()*255).round().astype('uint8')
            x=torch.from_numpy(cv2.fastNlMeansDenoisingColored(arr,None,3,3,5,15))[None].float()/255
        c,r=creativity,resemblance
        global_on=reimagine=='On' or (reimagine=='Auto' and c>=8)
        art=kind=='Illustration' and not global_on
        settings=json.loads(Path(__file__).with_name('prompts.json').read_text('utf8'))
        p=dict(factor=factor,size=(W,H),seed=seed_base,restorer=restorer,
            creative=c>-6,trust=np.clip((c-4)/4,0.,1.).item(),r=r,
            global_on=global_on,art=art,
            strength=round(float(np.clip(.6+.1*(max(c,8)-8)-.02*(r+4),.4,.9)),3),
            denoise=round(float(np.clip(.62+.03*c-.015*r,.35,.7 if art else .92)),3),
            local=settings['art' if art else 'detail' if c>=5 else 'photo'],wide=settings['wide'])
        return p,x

class Prepare(Node):
    @classmethod
    def INPUT_TYPES(cls):
        return {'required':{'source':('IMAGE',)}}
    def run(self,source):
        h,w=source.shape[1:3]
        scale=min(1,(2_000_000/(w*h))**.5)
        return (resize(source,*[max(16,round(n*scale/16)*16) for n in (w,h)]),)

class Conditions(Node):
    RETURN_TYPES=('CONDITIONING','SIGMAS','INT')
    RETURN_NAMES=('positive','sigmas','noise_seed')
    @classmethod
    def INPUT_TYPES(cls):
        return {'required':{'plan':('ORION_PLAN',),'clip':('CLIP',),'pass_type':(['Global','Tuiles'],)}}
    def run(self,plan,clip,pass_type):
        from comfy_extras.nodes_flux import get_schedule
        wide=pass_type=='Global'
        d=plan['strength' if wide else 'denoise']
        _,s,t=min((abs(i/j-d),i,j) for i in range(4,7) for j in range(i,13))
        tokens=clip.tokenize(plan['wide' if wide else 'local'])
        return clip.encode_from_tokens_scheduled(tokens),get_schedule(t,4096)[-s-1:],plan['seed']+(2000 if wide else 1000)

class GlobalChoice(Node):
    @classmethod
    def INPUT_TYPES(cls):
        return {'required':{'plan':('ORION_PLAN',),'source':('IMAGE',),'generated':('IMAGE',{'lazy':True})}}
    def check_lazy_status(self,plan,source,generated=None):
        return ['generated'] if plan['global_on'] and generated is None else []
    def run(self,plan,source,generated=None):
        return (resize(generated,source.shape[2],source.shape[1]) if plan['global_on'] else source,)

class Routing(Node):
    RETURN_TYPES=('BOOLEAN',)
    @classmethod
    def INPUT_TYPES(cls):
        return {'required':{'plan':('ORION_PLAN',),'source':('IMAGE',)}}
    def run(self,plan,source):
        src=source[0].cpu().numpy()
        score=blockiness(src@np.array([.299,.587,.114],np.float32))
        auto=all(restore.paths()) and torch.cuda.is_available() and torch.cuda.is_bf16_supported() and score<1.35
        k=auto if plan['restorer']=='Auto' else plan['restorer']=='Kandinsky'
        print('OrionFull', 'Kandinsky' if k else 'SeedVR2','JPEG',round(score,3))
        return (k,)

class Kandinsky(Node):
    @classmethod
    def INPUT_TYPES(cls):
        return {'required':{'plan':('ORION_PLAN',),'source':('IMAGE',),'level':('INT',{'default':4,'min':0,'max':8})}}
    def run(self,plan,source,level):
        return (resize(restore.restore(source,plan['factor'],level),*plan['size']),)

class Choice(Node):
    @classmethod
    def INPUT_TYPES(cls):
        return {'required':{'use_ksr':('BOOLEAN',{'forceInput':True}),
            'kandinsky':('IMAGE',{'lazy':True}),'seedvr':('IMAGE',{'lazy':True})}}
    def check_lazy_status(self,use_ksr,kandinsky=None,seedvr=None):
        if use_ksr:
            return ['kandinsky'] if kandinsky is None else []
        return ['seedvr'] if seedvr is None else []
    def run(self,use_ksr,kandinsky=None,seedvr=None):
        return (kandinsky if use_ksr else seedvr,)

class Cut(Slice):
    @classmethod
    def INPUT_TYPES(cls):
        spec=super().INPUT_TYPES()['required']
        return {'required':{'plan':('ORION_PLAN',),**{k:spec[k] for k in ('image','stage','tile','overlap')}}}
    def run(self,plan,image,stage,tile,overlap):
        sv=stage=='SeedVR2'
        return super().run(image,stage,plan['factor'] if sv else 1,tile,overlap,plan['seed']+(0 if sv else 1000))

class Guard(Node):
    @classmethod
    def INPUT_TYPES(cls):
        return {'required':{'plan':('ORION_PLAN',),'base':('IMAGE',),'creative':('IMAGE',{'lazy':True})}}
    def check_lazy_status(self,plan,base,creative=None):
        return ['creative'] if plan['creative'] and creative is None else []
    def run(self,plan,base,creative=None):
        if not plan['creative']:
            return (base,)
        out=finish.edges(creative[0].cpu().numpy(),base[0].cpu().numpy(),plan['factor'],plan['trust'])
        return (torch.from_numpy(out)[None],)

class Output(Node):
    @classmethod
    def INPUT_TYPES(cls):
        return {'required':{'plan':('ORION_PLAN',),'base':('IMAGE',),'image':('IMAGE',),
            'hdr':('FLOAT',{'default':0.,'min':-10.,'max':10.,'step':.5}),
            'style':(['Auto','Doux','Equilibre','Net'],),'grain':('INT',{'min':-1,'max':100,'default':-1})}}
    def run(self,plan,base,image,hdr,style,grain):
        if style=='Auto':
            style='Doux' if plan['art'] else 'Equilibre'
        a=image[0].cpu().numpy()
        if plan['creative'] and plan['r']>=0 and plan['trust']<1:
            a=finish.chroma(a,base[0].cpu().numpy(),plan['trust'])
        rgb=finish.finish(finish.tone(a,hdr),style,grain,plan['seed'])
        return (torch.from_numpy(rgb.astype('float32'))[None],)

NODE_CLASS_MAPPINGS={'OrionFull'+cls.__name__:cls for cls in
 (Plan,Prepare,Conditions,GlobalChoice,Routing,Kandinsky,Choice,Cut,Color,Merge,Guard,Protect,Output)}


