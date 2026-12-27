"""Generate one paired hold study from a PRIVATE COPY of the project practice rig."""
from pathlib import Path
import sys
from math import sin, cos, pi, radians, tau
import bpy
from mathutils import Vector as V, Matrix, Quaternion

here = Path(__file__).resolve().parent
preview = here/'preview'
args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
bpy.ops.wm.read_factory_settings(use_empty=True)
empty=bpy.context.scene
with bpy.data.libraries.load(str(preview/'practice.blend'),link=False) as (src,dst):
    dst.scenes=src.scenes[:1]
bpy.context.window.scene=dst.scenes[0]
bpy.data.scenes.remove(empty)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.name = 'A10 | Two-point hold'
scene.frame_start, scene.frame_end = 1, 61
scene.render.fps = 30
scene.timeline_markers.clear()
for f, title in [(1,'Both wrists held'), (7,'A turns wrist / B unweights rear'),
                 (16,'B plants wide'), (22,'B recovers'), (31,'Square'),
                 (37,'B turns wrist / A unweights lead'), (46,'A plants wide'),
                 (52,'A recovers'), (61,'Loop seam')]:
    scene.timeline_markers.new(title,frame=f)
rigs = sorted([o for o in scene.objects if o.type=='ARMATURE'],key=lambda r:r.name)
assert len(rigs)==2
for o in list(scene.objects):
    if o.type in {'CAMERA','FONT'} or o.name.startswith('Lane'):
        bpy.data.objects.remove(o,do_unlink=True)
for i,r in enumerate(rigs):
    r.animation_data_clear()
    r.name=r.data.name='ovh_hold_'+'ab'[i]
    r.users_collection[0].name='AB'[i]+' | '+'River Ember'.split()[i]
    r['Study']='A10 | locked struggle | both grips live | 30 fps'
    r.location=(0,0,0)
    for p in r.pose.bones:
        p.matrix_basis=Matrix.Identity(4)
        p.rotation_mode='XYZ'
        p.bone.hide=False
        for c in p.constraints:
            if c.type=='IK':
                c.iterations=150
    r.pose.bones['Travel'].location=(0,.6 if i==0 else -.6,0)
    r.pose.bones['Travel'].rotation_euler.z=pi*i

def pose(r,name,f,loc,angles):
    p=r.pose.bones[name]
    p.location=loc
    p.rotation_euler=tuple(map(radians,angles))
    for path in ('location','rotation_euler'):
        p.keyframe_insert(path,frame=f,group=name)

def ease(t):
    t=max(0,min(1,t))
    return t*t*(3-2*t)

def brace(f,i):
    # B catches pressure on the rear foot. A responds on the lead foot.
    phase=f-1-(36 if i==0 else 6)
    out=ease(phase/9)
    back=ease((phase-15)/9)
    lift=sin(pi*phase/9)**2 if 0<phase<9 else (
         sin(pi*(phase-15)/9)**2 if 15<phase<24 else 0)
    return out-back,lift

def controls(f,spacing=1.2):
    t=tau*(f-1)/60
    # Fast arm challenge, resisted peak and a softer release, twice per loop.
    def press(u):
        return ease(u/12)*(1-ease((u-16)/13))
    push=press(f-1)-press(f-31)
    sway=.018*sin(2*t-.45)
    for i,r in enumerate(rigs):
        k=1-2*i
        drive=push*k
        extension,lift=brace(f,i)
        # Shift onto the planted leg before lifting the other foot.
        balance=extension*.023-lift*.028
        bob=.010*sin(2*t+.5)-.014*extension+.008*lift
        pose(r,'Hips',f,(k*(sway+balance),-.014*drive,.795+bob-.009*drive-.92),
             (4+2*drive,2*k*sin(t+.25),-5+4*sin(t+k)))
        pose(r,'Chest',f,(0,0,0),(24+3*drive+2*cos(2*t),-3*k*sin(t+.15),
             4+6*k*sin(t+.18)))
        pose(r,'Head',f,(0,0,0),(-22-4*drive,-1.5*k*sin(t),2-5*k*sin(t)))
        # The left hand turns the opponent's sword wrist down and out.
        # The right hand fights back up the inside line, without striking.
        rise=max(0,drive)
        pin=max(0,-drive)
        grip=V((-.274+k*sway+.056*rise-.075*pin+.012*sin(2*t+k),
                -.58-.038*drive-(spacing-1.2)/2+.014*sin(2*t),
                1.226+.111*rise-.093*pin+.026*k*cos(t+.5)))
        pose(r,'Grip.R',f,grip-r.data.bones['Grip.R'].head_local,
             (9+13*sin(t+k)+8*pin,-31+12*rise-19*pin,14*cos(t)+12*drive))
        for sign,side in [(1,'L'),(-1,'R')]:
            planted=sign!=k
            reach=0 if planted else extension
            air=0 if planted else lift
            pose(r,'Foot.'+side,f,(sign*(.039+.103*reach),-sign*.184+.084*reach,.051*air),
                 (air*5,sign*air*3,sign*(17+13*reach)))
    # Evaluate the sword wrists before positioning the opponent's free hand.
    scene.frame_set(f)
    for i,r in enumerate(rigs):
        other=rigs[1-i].pose.bones
        arm=other['Forearm.R']
        axis=(arm.tail-arm.head).normalized()
        inward=V((2*i-1,0,.37))
        normal=(inward-axis*axis.dot(inward)).normalized()
        contact=arm.tail-.066*axis+.101*normal
        local=r.pose.bones['Travel'].matrix.inverted()@contact
        hand=r.pose.bones['Grip.L']
        hand.rotation_mode='QUATERNION'
        basis=Matrix((normal,-axis,axis.cross(normal))).transposed()
        hand.rotation_quaternion=(r.pose.bones['Travel'].matrix.to_3x3().inverted()@basis).to_quaternion()
        hand.location=local-r.data.bones['Grip.L'].head_local
        for prop in ('location','rotation_quaternion'):
            hand.keyframe_insert(prop,frame=f,group='Grip.L')
    scene.frame_set(f)

# Block out a mitten wrapping around the other wrist. No extra exported bones.
for r in rigs:
    for n,(x,z,angle) in enumerate([(-.036,.054,.68),(-.084,.074,0),(-.131,.055,-.86)]):
        bpy.ops.mesh.primitive_cube_add(size=1)
        o=bpy.context.object
        o.name='Grasp'
        o.parent=r
        o.parent_type='BONE'
        o.parent_bone='Grip.L'
        o.location=(x,-.13,z)
        o.rotation_euler.y=-angle
        o.scale=(.066,.071,.035)
        o.data.materials.append(bpy.data.materials['Leather'])
        bevel=o.modifiers.new('Round','BEVEL')
        bevel.width=.17
        bevel.segments=2

for f in range(1,62):
    controls(f)
for r in rigs:
    a=r.animation_data.action
    a.name=r.name
    for fc in a.fcurves:
        for key in fc.keyframe_points:
            key.interpolation='LINEAR'
    print('RIG',r.name,len(r.data.bones),len(a.fcurves))

def check():
    worst, feet, first, previous = [],{}, {}, {}
    excursions=[0.,0.]
    angular=[]
    for f in range(1,62):
        scene.frame_set(f)
        for i,r in enumerate(rigs):
            p=r.pose.bones
            for side in ('L','R'):
                for a,b in [('Shin','Foot'),('Forearm','Grip')]:
                    gap=(p[a+'.'+side].tail-p[b+'.'+side].head).length
                    worst.append((gap,f,i,a,side))
                foot=p['Foot.'+side].head.copy()
                key=(i,side)
                if f>1:
                    excursion=(foot-first[i,'Foot.'+side].translation).length
                    excursions[i]=max(excursions[i],excursion)
                for x in (-.065,.065):
                    for y in (-.196,.084):
                        assert (p['Foot.'+side].matrix@V((x,y,-.09))).z>-.0001
                assert (p['Travel'].head-V((0,(1-2*i)*.6,0))).length<.0001
                extent,air=brace(f,i)
                if side!=('L' if i==0 else 'R') or air==0:
                    assert abs(foot.z-.09)<.0001
                    if key in feet:
                        assert (feet[key]-foot).length<.0001
                    feet[key]=foot
                else:
                    feet.pop(key,None)
                    assert foot.z>.09
                    assert abs(p['Foot.'+('R' if i==0 else 'L')].head.z-.09)<.0001
            for b in p:
                mat=b.matrix.copy()
                key=(i,b.name)
                if f==1:
                    first[key]=mat
                else:
                    turn=previous[key].to_quaternion().rotation_difference(mat.to_quaternion()).angle
                    angular.append((min(turn,tau-turn),f,i,b.name))
                if f==61:
                    assert max(abs(x-y) for row,ref in zip(mat,first[key]) for x,y in zip(row,ref))<.0003,key
                previous[key]=mat

    print('Defensive steps',excursions)
    assert all(.132<d<.134 for d in excursions)
    print('IK MAX',max(worst),'ANGLE MAX',max(angular))
    assert max(worst)[0]<.001 and max(angular)[0]<.16

check()
scene.render.resolution_x, scene.render.resolution_y=1080,810
scene.render.resolution_percentage=100
scene.display.render_aa='8'
scene.display.shading.show_shadows=True
scene.display.shading.shadow_intensity=.28
scene.display.shading.show_cavity=True
scene.display.shading.cavity_type='BOTH'
scene.display.shading.curvature_ridge_factor=.65
scene.display.shading.curvature_valley_factor=1.1
scene.display.light_direction=(.45,.32,.83)
scene.display.shading.studio_light='paint.sl'
scene.display.shading.show_specular_highlight=False
scene.view_settings.view_transform='Standard'
scene.world.color=(.022,.032,.046)
def camera(title,pos,width):
    cam=bpy.data.objects.new(title,bpy.data.cameras.new(title))
    scene.collection.objects.link(cam)
    cam.location=pos
    cam.rotation_euler=(V((0,0,.98))-V(pos)).to_track_quat('-Z','Y').to_euler()
    cam.data.type='ORTHO'
    cam.data.ortho_scale=width
    return cam
views=[camera('Side',(6,.18,1.68),3.55),camera('Front',(2.35,-6,3.4),3.6),
       camera('Review',(6,-2.05,3.28),3.55)]
def still(cam,f):
    scene.camera=cam
    scene.frame_set(f)
    scene.render.filepath=str(preview/(cam.name+'.png'))
    scene.render.image_settings.file_format='PNG'
    bpy.ops.render.render(write_still=True)
for c,f in zip(views,[11,41,16]):
    still(c,f)

tracks=['Hips','Chest','Head','Thigh.L','Shin.L','Foot.L','Thigh.R','Shin.R','Foot.R',
        'Arm.L','Forearm.L','Grip.L','Arm.R','Forearm.R','Grip.R']
def bake(r):
    # Same row convention as the practice exporter, expressed in each fighter's basis.
    # The in-place hold has no character travel, irrespective of its starting slot.
    def row(values):
        return ' '.join(format(x,'.8g') for x in values)
    lines=['DODGE2 30 61 '+' '.join(tracks)]
    model=Quaternion((0,0,1),pi)
    poses=[]
    for f in range(1,62):
        scene.frame_set(f)
        p=r.pose.bones
        poses.append({b.name:b.matrix.copy() for b in p})
        turn=model@p['Travel'].matrix.to_quaternion().inverted()
        if f==1:
            initial={n:p[n].matrix.to_quaternion() for n in tracks}
            hip=p['Hips'].head.copy()
        lines.append(row((*(turn@(p['Hips'].head-hip)),0)))
        for name in tracks:
            q=turn@p[name].matrix.to_quaternion()@initial[name].inverted()@turn.inverted()
            q.normalize()
            if q.w<0:
                q.negate()
            axis=V((0,0,0))
            if name.startswith(('Arm.','Thigh.','Shin.','Forearm.')):
                axis=turn@(p[name].tail-p[name].head).normalized()
            lines.append(row((q.x,q.y,q.z,q.w,*axis)))
    (here/(r.name+'.pose')).write_bytes(('\n'.join(lines)+'\n').encode('ascii'))
    bpy.ops.object.select_all(action='DESELECT')
    r.select_set(True)
    bpy.context.view_layer.objects.active=r
    bpy.ops.export_scene.fbx(filepath=str(here/(r.name+'.fbx')),
        use_selection=True,object_types={'ARMATURE'},axis_forward='-Y',axis_up='Z',
        add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=False,bake_anim_use_all_bones=True,
        bake_anim_step=1,bake_anim_simplify_factor=0,use_custom_props=False)
    return poses

def save(name):
    scene.frame_set(1)
    scene.camera=views[-1]
    scene.render.filepath='//preview/'
    bpy.ops.object.select_all(action='DESELECT')
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.overlay.show_overlays=False
    # Blender's file browser stores the local Documents directory in a fixed-size
    # C string even with relative scene paths. Clear only that field, preserving size.
    bpy.ops.wm.save_as_mainfile(filepath=str(name),copy=True,compress=False)
    raw=name.read_bytes()
    folder=str(Path.home()/'Documents').encode()+b'\0'
    raw=raw.replace(folder,b'//'.ljust(len(folder),b'\0'))
    assert str(Path.home()).encode() not in raw
    name.write_bytes(raw)

def reimport(name,poses):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.import_scene.fbx(filepath=str(here/(name+'.fbx')),anim_offset=0,
        use_manual_orientation=True,axis_forward='-Y',axis_up='Z')
    added=list(bpy.context.selected_objects)
    assert len(added)==1 and added[0].type=='ARMATURE'
    arm=added[0]
    assert set(arm.pose.bones.keys())==set(tracks+['Travel'])
    assert tuple(arm.animation_data.action.frame_range)==(1,61)
    errors=[]
    for f,frames in enumerate(poses,1):
        scene.frame_set(f)
        for key,mat in frames.items():
            actual=arm.matrix_world@arm.pose.bones[key].matrix
            errors.append((max(abs(x-y) for a,b in zip(mat,actual) for x,y in zip(a,b)),key,f))
    print('FBX',name,'max transform error',max(errors))
    assert max(errors)[0]<.0002
    bpy.data.objects.remove(arm,do_unlink=True)

if 'export' in args:
    save(here/'A10-hold.blend')
    samples={r.name:bake(r) for r in rigs}
    for name,data in samples.items():
        reimport(name,data)

def reel(cam,name,frames):
    scene.camera=cam
    scene.frame_start,scene.frame_end=1,frames
    scene.render.image_settings.file_format='FFMPEG'
    scene.render.ffmpeg.format='MPEG4'
    scene.render.ffmpeg.codec='H264'
    scene.render.ffmpeg.constant_rate_factor='HIGH'
    scene.render.ffmpeg.audio_codec='NONE'
    scene.render.use_file_extension=False
    scene.render.filepath=str(preview/(name+'.mp4'))
    bpy.ops.render.render(animation=True)

if 'movies' in args:
    for r in rigs:
        for fc in r.animation_data.action.fcurves:
            fc.modifiers.new('CYCLES')
    for cam in views:
        reel(cam,cam.name.lower(),120)
    for r in rigs:
        for fc in r.animation_data.action.fcurves:
            fc.modifiers.remove(fc.modifiers[0])
    scene.frame_end=61
    scene.render.use_file_extension=True
    scene.render.image_settings.file_format='PNG'

def validate_pair(spacing):
    worst, error, clearance, drift=0,0,10,0
    for f in range(1,62):
        scene.frame_set(f)
        for i,r in enumerate(rigs):
            p=r.pose.bones
            other=rigs[1-i].pose.bones
            wrist=other['Forearm.R']
            axis=(wrist.tail-wrist.head).normalized()
            radial=p['Grip.L'].head-(wrist.tail-.066*axis)
            error=max(error,abs(radial.length-.101),abs(radial.dot(axis)))
            drift=max(drift,abs((p['Hips'].head-other['Hips'].head).length-spacing))
            for side in ['L','R']:
                worst=max(worst,(p['Forearm.'+side].tail-p['Grip.'+side].head).length)
            # Broad helmet and cuirass probes including a little padding.
            for j in range(25):
                pt=p['Grip.R'].matrix@V((0,0,.12+j*.79/24))
                for body in (p,other):
                    for part,h,radius in [('Head',.14,.20),('Chest',.29,.275),('Chest',.14,.24)]:
                        center=body[part].matrix@V((0,0,h))
                        clearance=min(clearance,(pt-center).length-radius-.035)
    print('CONTACT',spacing,'wrist error',error,'IK gap',worst,'blade margin',clearance,'hip deviation',drift)
    assert error<.0002 and worst<.005 and clearance>0 and drift<.003

def shuffle(speed):
    # Review overlay only. World velocity drives the feet. Both actors share the root delta.
    planted={}
    slip=gap=0
    for f in range(1,62):
        scene.frame_set(f)
        for i,r in enumerate(rigs):
            k=1-2*i
            p=r.pose.bones
            travel=p['Travel']
            travel.location.y=k*.60+speed*(f-1)/30
            travel.keyframe_insert('location',frame=f,group='Travel')
            for sign,side in [(1,'L'),(-1,'R')]:
                phase=(f-1+(0 if sign==1 else 10))%20
                swing=max(0,(phase-10)/10)
                step=swing*swing*(3-2*swing)
                offset=speed*(5-phase+20*step)/30
                foot=p['Foot.'+side]
                # The locomotion overlay replaces the locked phase foot targets.
                foot.location.x=sign*.039
                foot.rotation_euler=(0,0,radians(sign*17))
                foot.keyframe_insert('rotation_euler',frame=f)
                foot.location.y=-sign*.067+k*offset
                foot.location.z=.065*sin(pi*swing)**2
                foot.keyframe_insert('location',frame=f,group=foot.name)
        scene.frame_set(f)
        for i,r in enumerate(rigs):
            p=r.pose.bones
            for side in ('L','R'):
                phase=(f-1+(0 if side=='L' else 10))%20
                pt=p['Foot.'+side].head.copy()
                if phase==0 or f==1:
                    planted[i,side]=pt
                if phase<=10:
                    slip=max(slip,(planted[i,side]-pt).length)
                gap=max(gap,(p['Shin.'+side].tail-pt).length)
    print('TRAVEL',speed,'planted slip',slip,'ankle gap',gap)
    assert slip<.0002 and gap<.005
    validate_pair(1.2)

if 'test' in args:
    for spacing in (1.15,1.25,1.2):
        for i,r in enumerate(rigs):
            r.pose.bones['Travel'].location.y=(1-2*i)*spacing/2
        for f in range(1,62):
            controls(f,spacing)
        validate_pair(spacing)
    for speed in (1,-1,1.5,-1.5):
        shuffle(speed)
    for f in range(1,62):
        views[-1].location.y=-2.05-1.5*(f-1)/30
        views[-1].keyframe_insert('location',frame=f)
    save(preview/'A10-travel-review.blend')

    if 'movies' in args:
        reel(views[-1],'shuffle-check',60)

if 'export' in args:
    bpy.ops.wm.open_mainfile(filepath=str(here/'A10-hold.blend'))
    scene=bpy.context.scene
    rigs=sorted([o for o in scene.objects if o.type=='ARMATURE'],key=lambda r:r.name)
    assert len(rigs)==2
    check()
    validate_pair(1.2)
    if 'movies' in args:
        for name,frames in [('front',120),('side',120),('review',120),('shuffle-check',60)]:
            clip=bpy.data.movieclips.load(str(preview/(name+'.mp4')))
            print('MOVIE',name,clip.frame_duration,clip.fps,tuple(clip.size))
            assert clip.frame_duration==frames and abs(clip.fps-30)<.01
