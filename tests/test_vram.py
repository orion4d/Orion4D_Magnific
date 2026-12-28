"""Exercise the production dispatch loop with simulated GPU events, no model required."""
import ast, sys, time, unittest, runpy
from pathlib import Path
from types import SimpleNamespace as NS
from unittest.mock import Mock, patch
from contextlib import nullcontext

engine = Path(__file__).resolve().parents[1] / 'Engine'
cuda = NS(is_available=lambda:True, OutOfMemoryError=MemoryError)
torch = NS(cuda=cuda)
mm = NS(EXTRA_RESERVED_VRAM=123)
with patch.dict(sys.modules, {'torch':torch, 'comfy':NS(model_management=mm), 'comfy.model_management':mm}):
    vram = NS(**runpy.run_path(str(engine/'vram.py')))
vram.Monitor=lambda:nullcontext(NS(stats={}))
execution=NS(PromptExecutor=Mock())
server=None
source=(engine/'worker.py').read_text('utf-8-sig')
node=next(n for n in ast.parse(source).body if getattr(n,'name',None)=='dispatch')
exec(compile(ast.Module(body=[node],type_ignores=[]),'worker.py','exec'))

class Recovery(unittest.TestCase):
    def setUp(self):
        global render, send
        render=Mock(return_value={})
        send=Mock()
        vram.cleanup=Mock()
        cuda.mem_get_info=lambda:(15<<30,16<<30)
        self.req=dict(preview=False,edit=dict(resolution=2048))

    def tearDown(self):
        self.assertEqual(mm.EXTRA_RESERVED_VRAM,123)

    def test_retry(self):
        render.side_effect=[RuntimeError('CUDA out of memory'),MemoryError(),{}]
        dispatch(self.req)
        plans=[c.args[0]['edit'] for c in render.call_args_list]
        self.assertEqual([p['resolution'] for p in plans],[2048,2048,1536])
        self.assertEqual([p['cache'] for p in plans],['int8','int4','int4'])
        self.assertEqual(plans[1]['tile'],512)
        self.assertEqual(send.call_args.kwargs['requested'],2048)
        self.assertEqual(send.call_args.kwargs['resolution'],1536)
        self.assertEqual(self.req['edit']['resolution'],2048)

    def test_strict(self):
        self.req['edit']['allow_reduce']=False
        render.side_effect=RuntimeError('Allocation on device')
        with self.assertRaisesRegex(RuntimeError,'VRAM'):dispatch(self.req)
        self.assertEqual(render.call_count,2)
        self.assertEqual(vram.cleanup.call_count,2)

    def test_other_error(self):
        render.side_effect=ValueError('bad input')
        with self.assertRaises(ValueError):dispatch(self.req)
        self.assertEqual(render.call_count,1)

    def test_minimum(self):
        cuda.mem_get_info=lambda:(3<<30,16<<30)
        with self.assertRaisesRegex(RuntimeError,'3072'):dispatch(self.req)
        render.assert_not_called()

    def test_preview(self):
        dispatch(dict(self.req,preview=True))
        self.assertEqual(render.call_args.args[0]['edit']['resolution'],640)

    def test_reference(self):
        self.assertEqual(vram.policy(1536,15000,2,'default')['cache'],'int4')

    def test_pressure(self):
        for free,cache,tile in [(15235,'default',0),(13500,'int8',768),(8000,'int4',512)]:
            p=vram.policy(1024,free,1,'default')
            self.assertEqual((p['cache'],p['tile']),(cache,tile))

if __name__=='__main__':unittest.main()
