"""MaskPro-compatible normalised point prompts. No dependency on ComfyUI or WPF."""
from pathlib import Path
import numpy as np
from PIL import Image
import torch

MODEL="sam2.1_hiera_tiny-fp16.safetensors"

class SmartMask:
    def __init__(self,models):
        self.path=Path(models)/'sam2'/MODEL
        self.predictor=None
        self.key=None

    def clear(self):
        self.predictor=None
        self.key=None
        self.image=None

    @torch.inference_mode()
    def predict(self,image,selection,key,device=None):
        pts=np.asarray(selection["points"],dtype=np.float32)
        if pts.ndim!=2 or pts.shape[1]!=3 or not (pts[:,2]==1).any():
            raise ValueError("SAM requires a positive point.")
        if device is None:
            device='cuda' if torch.cuda.is_available() and torch.cuda.mem_get_info()[0]>5*1024**3 else 'cpu'
        try:
            return self._run(image,pts,key,device),device
        except RuntimeError as err:
            if device!='cuda' or not ('out of memory' in str(err).lower() or isinstance(err,torch.cuda.OutOfMemoryError)):raise
            self.clear()
        torch.cuda.empty_cache()
        return self._run(image,pts,key,'cpu'),'cpu'

    def _run(self,image,pts,key,device):
        from sam2.build_sam import build_sam2
        from sam2.sam2_image_predictor import SAM2ImagePredictor
        from safetensors.torch import load_file
        if self.predictor is None or self.device!=device:
            self.clear()
            model=build_sam2("configs/sam2.1/sam2.1_hiera_t.yaml",device="cpu",apply_postprocessing=False)
            model.load_state_dict(load_file(str(self.path)),strict=True)
            self.predictor=SAM2ImagePredictor(model.eval().to(device))
            self.device=device
        if key!=self.key or self.key is None:
            self.key=None
            self.predictor.set_image(image.convert("RGB"))
            self.image=image
            self.key=key
        coords=pts[:,:2].clip(0,1)*np.array(image.size,np.float32)
        masks,scores,_=self.predictor.predict(point_coords=coords,point_labels=pts[:,2].astype(np.int32),multimask_output=len(pts)==1)
        mask=Image.fromarray(masks[scores.argmax()].astype(np.uint8)*255)
        if not mask.getbbox():raise ValueError("SAM returned an empty mask.")
        return mask

