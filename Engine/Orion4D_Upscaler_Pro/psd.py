"""RGB 8-bit PSD with planar, uncompressed channels and an editable layer mask."""
import os
import struct
from tempfile import NamedTemporaryFile
import numpy as np


def pack(fmt, *values):
    return struct.pack(">"+fmt, *values)


def block(payload):
    return pack("I",len(payload))+payload


def record(name,w,h,masked):
    bounds=pack("4i",0,0,h,w)
    channels=[-1,0,1,2]+([-2] if masked else [])
    meta=b"".join(pack("hI",i,2+w*h) for i in channels)
    mask=bounds+bytes(4) if masked else b""
    label=name.encode("ascii")
    pascal=(bytes([len(label)])+label)
    extra=block(mask)+block(b"")+pascal+bytes(-len(pascal)%4)
    return (bounds+pack("H",len(channels))+meta+b"8BIMnorm"+
            bytes([255,0,8,0])+block(extra))


def write(path,base,creative,mask,composite):
    h,w=mask.shape
    if max(h,w)>30000 or any(a.shape!=(h,w,3) for a in (base,creative,composite)):
        raise ValueError("PSD RVB limité à 30000 px par côté, calques de taille identique.")
    records=record("Base fidele",w,h,False)+record("Creation",w,h,True)
    size=2+len(records)+9*(2+w*h)
    padding=bytes(-size%4)
    size+=len(padding)
    opacity=np.full((h,w),255,np.uint8)
    tmp=NamedTemporaryFile(dir=path.parent,delete=False,suffix=".part")
    try:
        with tmp as f:
            f.write(b"8BPS"+pack("H6xHIIHH",1,3,h,w,8,3)+bytes(8))
            f.write(pack("IIh",8+size,size,2)+records)
            for pixels,alpha in ((base,None),(creative,mask)):
                for plane in [opacity,*pixels.transpose(2,0,1)]+([] if alpha is None else [alpha]):
                    f.write(bytes(2))
                    f.write(plane.tobytes())
            f.write(padding+bytes(6))
            for plane in composite.transpose(2,0,1):
                f.write(plane.tobytes())
        if path.exists():
            raise FileExistsError(path)
        os.rename(tmp.name,path)
    finally:
        if os.path.exists(tmp.name):
            os.unlink(tmp.name)

