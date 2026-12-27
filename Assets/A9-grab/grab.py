"""A9. Provisional guard to grab, catch and alternative miss."""
from pathlib import Path
import sys
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here))
sys.dont_write_bytecode=True
from pair import Pair,V,rot,ramp,bell,sin,pi

FPS=60
LUNGE=.60
REACH=round(FPS*min(.45,.30+.15*LUNGE))
CATCH=round(.25*FPS)
MISS=round(.60*FPS)
P=Pair(here,'A9-grab',FPS)
s=P.scene
hit=1+REACH
hold=hit+CATCH
second=hold+31
miss=second+REACH
end=miss+MISS
for f,title in [(1,'Guard'),(hit,'A catches wrist'),(hit+5,'B checks A'),(hold,'A10 entry'),
                (second,'Miss | alternate take'),(miss,'Empty grasp'),(miss+9,'Overreach'),(end,'Guard restored')]:
    P.mark(f,title)
# B remains visible only for the successful entry.
for o in list(s.objects):
    if o.parent==P.rigs[1]:
        for frame,hide in [(1,False),(second,True)]:
            o.hide_render=o.hide_viewport=hide
            o.keyframe_insert('hide_render',frame=frame)
            o.keyframe_insert('hide_viewport',frame=frame)

for f in range(1,end+1):
    fail=f>=second
    u=min(1,(f-(second if fail else 1))/REACH)
    v=max(0,min(1,(f-(miss if fail else hit))/(MISS if fail else CATCH)))
    advance=ramp(u,0,1)
    remaining=LUNGE*(1-advance)
    reach=ramp(u,.08,1)*(1-ramp(v,.27,1) if fail else 1)
    lunge=bell(u,.03,.55,1)
    spill=bell(v,0,.24,.82) if fail else 0
    jolt=0 if fail else bell(v,0,.33,1)
    for i in [0,1]:
        a=i==0
        P.put(i,'Travel',f,V((0,.6+remaining,0)) if a else None)
        for side in ['L','R']:
            offset=P.neutral[i]['Foot.'+side][0].copy()
            if a:
                phase=ramp(u,0,.54) if side=='L' else ramp(u,.44,1)
                offset.y+=LUNGE*(1-phase)-remaining
                offset.z+=.081*sin(pi*phase)
            P.put(i,'Foot.'+side,f,offset)
        ready=1-reach if a else 1-ramp(u,.46,1)
        dip=.062*lunge+.036*spill if a else .036*jolt
        pos,q=P.neutral[i]['Hips']
        P.put(i,'Hips',f,pos+V((0,-.065*spill if a else .02*jolt,.051*ready-dip)),q)
        lean=7*spill if a else -7*jolt
        chest=P.neutral[i]['Chest'][1].slerp(rot(7,0,-9),ready)
        P.put(i,'Chest',f,None,chest@rot(lean,0,0))
        P.mix(i,'Head',f,ready,orientation=rot(-8,0,7))
        if jolt and not a:
            P.put(i,'Head',f,None,P.neutral[i]['Head'][1]@rot(-8*jolt,0,0))
        P.mix(i,'Grip.R',f,ready,(-.30,-.397,1.18),rot(31,-18,5))
    s.frame_set(f)
    free=V((.225,-.31,1.22))
    P.bind(0,f,0 if fail else ramp(u,.85,1),
           free.lerp(P.point(0,'Grip.L'),reach)+V((.026*spill,-.045*spill,-.08*spill)),
           (P.neutral[0]['Grip.L'][1]@rot(15,0,-61)).slerp(P.neutral[0]['Grip.L'][1],reach))
    P.bind(1,f,0 if fail else ramp(v,0,.68),free,P.neutral[1]['Grip.L'][1]@rot(15,0,-61))

for a,b,seams,actors in [(1,hold,[hold],(0,1)),(second,end,[],(0,))]:
    gap,angle,seam=P.check(a,b,seams,actors,False)
    assert gap<.001 and angle<.40 and seam<.0001
for offset in (1,second):
    plants={}
    for j in range(REACH+1):
        s.frame_set(offset+j)
        for side,planted in [('R',j/REACH<=.44),('L',j/REACH>=.54)]:
            if planted:
                foot=P.rigs[0].pose.bones['Foot.'+side].head.copy()
                assert (plants.setdefault(side,foot)-foot).length<.0001
def frames(f):
    s.frame_set(f)
    return [x for bone in P.rigs[0].pose.bones for row in bone.matrix for x in row]
assert max(abs(a-b) for a,b in zip(frames(hit),frames(miss)))<.0001
print('SEAM grab matches miss, planted feet stable')
P.finish(end,hit,center=(0,.25,1.03),width=4.16)
P.still('Review',hit,'catch')
P.still('Side',1+REACH//2,'reach')
P.still('Side',miss+9,'miss')
if 'movies' in sys.argv:
    P.movie('Review',1,end,'full-speed',FPS)
    for cam in ['Review','Side','Front']:
        P.movie(cam,1,end,cam.lower(),30)
