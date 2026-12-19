# SPDX-License-Identifier: CC0-1.0
"""No writes to the project. Test two default exports and alternate stair dimensions.
blender --background --factory-startup --python-exit-code 1 --python verify_steps.py
"""
from pathlib import Path
import sys, json, math, tempfile, subprocess
sys.dont_write_bytecode = True
here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import stair_kit as sk
def need(ok, why):
    if not ok:
        raise RuntimeError(why)
def run():
    try:
        import bpy
        need(bpy.app.background, 'Run this test in a new background process')
        exe = [bpy.app.binary_path, '--background', '--factory-startup', '--python-exit-code', '1',
               '--python', str(here/'stair_kit.py'), '--']
    except ImportError:
        exe = [sys.executable, str(here/'stair_kit.py')]
    with tempfile.TemporaryDirectory(prefix='steps_repeat_') as temp:
        a,b = [Path(temp)/s for s in ('a','b')]
        for dest in (a,b):
            subprocess.run(exe + ['--config',str(here/'site.json'),'--out',str(dest)], check=True)
        files = ['StairFull.obj','StairBody.obj','RailPair.obj','RailPairFar.obj','Steps.mtl','Steps.png','Steps.json']
        changed = []
        for f in files:
            data = (a/f).read_bytes()
            need(len(data)>0 and data == (b/f).read_bytes(), 'DIFFERENT BETWEEN RUNS: '+f)
            reference = here/'Models'/f
            if not reference.is_file() or data != reference.read_bytes():
                changed.append(f)
        print('PASS: 7 files identical between fresh runs.')
        print('Diff vs packaged reference (input, platform or version):', changed)
    cfg = json.loads((here/'site.json').read_text(encoding='utf-8-sig'))
    for i in range(3,15):
        for w in (2.5,3.0,4.0):
            test = {**cfg,'risers':i,'origin':[0,0,0],'upper':[0,.15*i,.35*(i-1)],'clear_width':w,'side_margin':.2}
            body,metal,spec = sk.build(test)
            far = sk.build(test,True)
            for mesh,rad in ((metal,.081),(far,.030)):
                for x in (-w/2-.1,w/2+.1):
                    for target in [(x+rad,.175,.15),(x+rad,spec['run']-.175,spec['height']-.15)]:
                        need(min(math.dist(q,target) for q in mesh.v)<.000001, 'Foot off site')
            t = spec['marker']
            need(min(math.dist(sk.unity(q),(-t[0],t[1],t[2])) for q in metal.v)>.001, 'Mirror test ambiguous')
    print('PASS: 36 shape variants incl. near and far post tests.')
    for bad in [dict(units='cm'),dict(upper=[cfg['origin'][0]+1,1.4,57.9]),dict(risers=1),dict(side_margin=.05),dict(rail_px_per_m=32)]:
        try:
            sk.build({**cfg,**bad})
        except ValueError:
            continue
        raise RuntimeError('Invalid input accepted: '+repr(bad))
    print('PASS: 5 invalid cases rejected.')
if __name__=='__main__':
    run()
