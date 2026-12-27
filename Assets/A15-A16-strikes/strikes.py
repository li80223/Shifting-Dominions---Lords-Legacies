"""A15/A16 held attacks. Each pair starts and ends on the approved A10 seam."""
import sys
from pathlib import Path
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here.parent/'A9-grab'))
sys.dont_write_bytecode=True
from pair import Pair,V,Q,rot,ease,ramp,bell,sin,pi,b
from math import sqrt

P=Pair(here,'A15-A16-strikes',30)
s=P.scene
A,B=P.rigs
# One-handed sword master. A short blunt proxy and unarmed take test reach.
sword=[o for o in s.objects if o.parent==A and o.parent_bone=='Grip.R'
       and (o.name.startswith(('Hilt','Crossguard','Blade')) or
            (o.name.startswith('Joint') and max(o.dimensions)<.075))]
assert len(sword)==4,[o.name for o in sword]
mace=[]
for name,z,r,h,mat in [('Haft',.18,.019,.62,'Leather'),('Ring',.37,.031,.06,'Brass'),
                       ('Head',.455,.077,.135,'Steel'),('Cap',.53,.042,.025,'Brass')]:
    b.ops.mesh.primitive_cylinder_add(vertices=8,radius=r,depth=h)
    o=b.context.object
    o.name='Blunt study '+name
    o.parent=A
    o.parent_type='BONE'
    o.parent_bone='Grip.R'
    o.location=(0,-.13,z)
    o.data.materials.append(b.data.materials[mat])
    mod=o.modifiers.new('Edges','BEVEL')
    mod.width=.009
    mod.segments=2
    mace.append(o)

def show(objects,visible,f):
    for o in objects:
        o.hide_render=o.hide_viewport=not visible
        o.keyframe_insert('hide_render',frame=f)
        o.keyframe_insert('hide_viewport',frame=f)

def unit(v):
    return V(v).normalized()

def axisq(v):
    return V((0,0,1)).rotation_difference(unit(v))

# World-space winding hand, blade direction, striking hand and approach side.
# A and B keep the A10 ground slots. Only B's left grip lets go.
takes=[
 ('stab',16,(-.661,.501,1.081),(.53,-.794,.298),(-.605,.49,1.179),(-1,0,0)),
 ('right',18,(-.51,.29,1.352),(-.80,-.48,.39),(-.256,.095,1.36),(-1,0,.08)),
 ('left',18,(-.018,.071,1.46),(.55,-.46,.7),(-.088,.042,1.447),(.85,0,.65)),
 ('above',20,(-.334,.29,1.666),(-.24,.09,.97),(-.197,.117,1.55),(.04,0,1)),
 ('blunt',18,(-.48,.26,1.449),(-.65,-.52,.56),(-.31,.083,1.41),(-1,0,.2)),
 ('punch',14,(-.31,.021,1.28),(-.43,.07,.89),(-.062,-.154,1.474),(-1,0,0))
]
head=P.matrix[1]['Head']@V((0,0,.15))
origin=V((0,.6,0))
ready=P.matrix[0]['Grip.R'].translation
base=P.neutral[0]['Grip.R'][1]
up=V((0,0,1))
def aim(kind,hand,side):
    # Set the point on the visor for a thrust. Present a tangent edge on a cut.
    if kind=='punch':
        return rot(7,-25,14)
    d=head-hand
    direction=unit(d)
    if kind=='stab':
        return axisq(direction)
    normal=unit(V(side)-direction*direction.dot(V(side)))
    if kind=='blunt':
        reach=.455
        cosine=(d.length_squared+reach**2-.213**2)/(2*d.length*reach)
        assert abs(cosine)<1
        return axisq(direction*cosine+normal*sqrt(1-cosine**2))
    sine=.171/d.length
    return axisq(direction*sqrt(1-sine*sine)+normal*sine)

def sample(kind,f,u,winding,axis,impact,side):
    readying=ramp(u,.03,.34)
    blow=ramp(u,.34,.60)
    recovery=ramp(u,.63,1)
    open_arm=bell(u,0,.25,.96)
    release=ramp(u,0,.26)*(1-ramp(u,.72,1))
    reaction=bell(u,.60,.74,1)
    extension=bell(u,.28,.60,.96)
    push=kind=='punch'
    # Retract the weapon from the opponent's grip before changing its line.
    cock=V(winding)
    point=V(impact)
    if kind=='stab':
        point=head+unit(point-head)*(.91+.162)
    qhit=aim(kind,point,side)
    pos=ready.lerp(cock,readying).lerp(point,blow)
    if kind=='stab':
        pos+=V((-.067,-.03,-.052))*bell(u,0,.21,.34)
    q=base.slerp(axisq(axis),readying).slerp(qhit,blow)
    # Withdraw along the strike before rolling back into the grip.
    pull=bell(u,.60,.76,1)
    pos=pos.lerp(ready,recovery)+V((-.066,.112,.028))*pull
    if kind=='stab':
        pos+=V((-.084,-.057,-.157))*bell(u,.68,.851,1)
    if kind=='left':
        pos.y-=.071*pull
    q=q.slerp(base,recovery)
    if kind=='left':
        q=q.slerp(axisq((.06,-.26,.96)),bell(u,.60,.765,.96))
    # A keeps B's sword pinned with the free arm throughout.
    for i in (0,1):
        P.put(i,'Travel',f)
        for foot in ('Foot.L','Foot.R'):
            P.put(i,foot,f)
    hip,qhip=P.neutral[0]['Hips']
    P.put(0,'Hips',f,hip+V((-.017*open_arm,-(.075 if push else .014)*extension,-.015*open_arm)),qhip)
    turn=9*open_arm-16*extension
    if kind=='left':
        turn=-10*open_arm+10*extension
    lean=13*extension if push else -3*open_arm+3*extension
    P.put(0,'Chest',f,None,P.neutral[0]['Chest'][1]@rot(lean,0,turn))
    P.put(0,'Head',f,None,P.neutral[0]['Head'][1]@rot(-lean,0,-turn*.8))
    P.put(0,'Grip.R',f,pos-origin-A.data.bones['Grip.R'].head_local,q)
    sign=-1 if kind=='left' else 1
    h,qh=P.neutral[1]['Hips']
    P.put(1,'Hips',f,h+V((0,.022*reaction,-.032*reaction)),qh)
    P.put(1,'Chest',f,None,P.neutral[1]['Chest'][1]@rot(-9*reaction,-3*sign*reaction,6*sign*reaction))
    P.put(1,'Head',f,None,P.neutral[1]['Head'][1]@rot(
        (10 if kind=='above' else -12)*reaction,-7*sign*reaction,14*sign*reaction))
    P.mix(1,'Grip.R',f,release,(-.356,-.579,1.121),rot(8,-58,10))
    s.frame_set(f)
    P.bind(0,f)
    P.bind(1,f,1-release,(.35,-.405,1.124),P.neutral[1]['Grip.L'][1]@rot(3,20,52))

def test_line(name,start,contact,end):
    near=[]
    body=[]
    crossing=[]
    top=[]
    hands=[]
    for f in range(start,end+1):
        s.frame_set(f)
        loc=A.pose.bones['Grip.R'].matrix
        h=B.pose.bones['Head'].matrix@V((0,0,.15))
        length=.91 if name not in ('blunt','punch') else (.455 if name=='blunt' else 0)
        axis=loc.to_3x3()@up
        along=max(0,min(length,axis.dot(h-loc.translation)))
        for i,r in enumerate(P.rigs):
            p=r.pose.bones
            for bone,height,radius in [('Head',.15,.163),('Chest',.25,.185),('Chest',.37,.164)]:
                if i==1 and bone=='Head':
                    continue
                center=p[bone].matrix@V((0,0,height))
                dist=max(0,min(length,axis.dot(center-loc.translation)))
                pt=loc.translation+axis*dist
                body.append(((pt-center).length-radius,f,i,bone))
            for side in ['L','R']:
                for bone in ['Arm.','Forearm.']:
                    segment=p[bone+side]
                    for j in range(6):
                        center=segment.head.lerp(segment.tail,j/5)
                        dist=max(0,min(length,axis.dot(center-loc.translation)))
                        if dist>.115:
                            crossing.append(((loc.translation+axis*dist-center).length,f,i,bone+side))
            if i==0:
                top.append(((loc@V((0,0,length))).z,f))
        arm=B.pose.bones['Forearm.R']
        dst=arm.tail-(arm.tail-arm.head).normalized()*.066
        hands.append(abs((A.pose.bones['Grip.L'].head-dst).length-.101))
        near.append(((loc@V((0,0,along))-h).length,f,along))
    assert min(near)[1]==contact and min(body)[0]>.04 and max(hands)<.0001
    assert not crossing or min(crossing)[0]>.11
    print('CONTACT',name,contact,'closest',min(near),'torso',min(body),'arm',min(crossing,default=0),'wrist',max(hands),flush=True)

start=1
spans=[]
for kind,n,*params in takes:
    contact=start+round(n*.6)
    end=start+n
    spans.append((kind,start,contact,end))
    for f,title in [(start,'release'),(contact,'contact'),(end,'A10')]:
        P.mark(f,kind+' | '+title)
    show(sword,kind not in ['blunt','punch'],start)
    show(mace,kind=='blunt',start)
    for f in range(start,end+1):
        # Contact stays on a whole frame even if the length is changed.
        u=.60*(f-start)/(contact-start) if f<=contact else .6+.4*(f-contact)/(end-contact)
        sample(kind,f,u,*params)
    gap,angle,seam=P.check(start,end,[start,end])
    assert gap<.001 and angle<.7 and seam<.0001
    test_line(kind,start,contact,end)
    start=end+12
# Watch the attacking side so the blade is in front of the faces.
for title,off in [('Side',(-6,-.1,.62)),('Front',(-3.3,-6,2.2)),('Review',(-6,2.5,1.7))]:
    cam=s.objects[title]
    cam.location=V((0,0,1.22))+V(off)
    cam.rotation_euler=(-V(off)).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=3.96
P.finish(end,spans[0][2],width=None)
for kind,first,contact,last in spans:
    P.still('Review',contact,kind)
if 'movies' in sys.argv:
    P.movie('Review',1,end,'full-speed',30)
    for cam in ['Review','Side','Front']:
        P.movie(cam,1,end,cam.lower(),15)
