import numpy as np
from scipy.ndimage import gaussian_filter as g, uniform_filter, maximum_filter, sobel

def y(a):
    return a @ np.array([.2126,.7152,.0722],np.float32)

def guided(x,r,eps):
    def avg(v):
        return uniform_filter(v,2*r+1)
    mean=avg(x)
    variance=(avg(x*x)-mean*mean).clip(0)
    weight=variance/(variance+eps)
    return avg(weight)*x+avg(mean*(1-weight))

def tone(rgb,hdr):
    if not hdr:
        return rgb
    k=hdr/10
    l=y(rgb)
    base=guided(l,max(2,round(max(l.shape)/60)),.01)
    if k>0:
        shift=.3*(.45-base)*np.clip((base-.03)/.17,0,1)
        light=l+k*(shift+1.2*(l-base))
        sat=1+.15*k
    else:
        light=l+.5*k*(l-base)
        sat=1+.045*k
    hi=(light>.9)&(light>l)
    lo=(light<.04)&(light<l)
    light[hi]=.9+.1*np.tanh(10*(light[hi]-.9))
    light[lo]=.04*np.exp(25*light[lo]-1)
    rgb=(light[...,None]+sat*(rgb-l[...,None])).clip(0,1)
    if k<0:
        return rgb+.6*k*(rgb-g(rgb,(1,1,0)))
    l=y(rgb)
    fine=g(l,.7)
    band=fine-g(l,2.4)
    activity=g(abs(band),3)
    boost=k*(.54*(l-fine)+.36*band)*activity/(activity+.01)
    return (rgb+.06*np.tanh(boost/.06)[...,None]).clip(0,1)

def finish(rgb,style,grain,seed):
    if style=='Doux':
        r=max(2,round(max(rgb.shape[:2])/700))
        rgb=np.stack([guided(ch,r,.003) for ch in rgb.transpose(2,0,1)],-1)
    else:
        sharp=50 if style=='Net' else 18
        l=y(rgb)
        rgb=(rgb+.00128*sharp*np.tanh((l-g(l,1))/.08)[...,None]).clip(0,1)
    if grain<0:
        grain=22 if style=='Net' else 0
    if grain:
        l=y(rgb)
        n=g(np.random.default_rng(seed).standard_normal(l.shape).astype('float32'),.5)
        grain_map=.0018*grain*l*(1-l)*n/max(1e-6,n.std())
        rgb=(rgb+grain_map[...,None]).clip(0,1)
    return rgb

def edges(rgb,base,scale,trust):
    if trust>=1:
        return rgb
    l=g(y(base),2)
    slope=np.hypot(sobel(l,0),sobel(l,1))*scale/8
    band=g(maximum_filter((slope>.05).astype('float32'),41),12)
    diff=maximum_filter(abs(g(y(rgb)-y(base),1.5)),5)
    alpha=g(band*((diff-.02)/.04).clip(0,1),2)[...,None]*(1-trust)
    return rgb+(base-rgb)*alpha

def chroma(rgb,base,trust):
    l=y(rgb)[...,None]
    c=rgb-l
    low=lambda x:g(x,(1.5,1.5,0))
    fixed=(l+low(base-y(base)[...,None])+.5*(c-low(c))).clip(0,1)
    return fixed+(rgb-fixed)*trust

