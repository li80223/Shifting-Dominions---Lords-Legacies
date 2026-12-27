"""Original practice mannequins. Run from the project root in portable Blender."""
import bpy as b
import math
from mathutils import Vector as V, Matrix
from pathlib import Path

out = Path(__file__).resolve().parent / 'build'
out.mkdir(exist_ok=True)
b.ops.wm.read_factory_settings(use_empty=True)
scene = b.context.scene
scene.name = 'Footwork | paired studies'
scene.render.engine = 'BLENDER_WORKBENCH'
scene.render.fps = 30
scene.render.resolution_x, scene.render.resolution_y = 1440, 720
scene.render.resolution_percentage = 100
scene.frame_start, scene.frame_end = 1, 48
scene.display.render_aa = '8'
shade = scene.display.shading
shade.light = 'STUDIO'
shade.color_type = 'MATERIAL'
shade.show_cavity = True
shade.cavity_type = 'WORLD'
shade.show_specular_highlight = True
shade.show_object_outline = False
scene.world = b.data.worlds.new('Studio')
scene.world.color = (.035,.048,.065)
b.context.preferences.filepaths.save_version = 0

def mat(name, rgb):
    m = b.data.materials.new(name)
    m.diffuse_color = (*rgb,1)
    return m

iron = mat('Blued steel',(.07,.108,.15))
rim = mat('Steel',(.43,.56,.64))
light = mat('Ivory',(.84,.87,.82))
boots = mat('Leather',(.085,.045,.032))
gold = mat('Brass',(.93,.49,.12))
teal = mat('River',(.032,.46,.51))
red = mat('Ember',(.87,.19,.066))
floor = mat('Slate',(.044,.062,.09))
rule = mat('Chalk',(.13,.176,.22))
dark = mat('Shadow',(.012,.019,.03))

def group(name):
    global col
    col = b.data.collections.new(name)
    scene.collection.children.link(col)

def link(o):
    col.objects.link(o)
    return o

def attach(o, bone, material):
    o.data.materials.append(material)
    if bone:
        # Build geometry in rest space, then bind each rigid piece to its bone.
        world = o.matrix_basis.copy()
        o.parent, o.parent_type, o.parent_bone = rig, 'BONE', bone
        rb = rig.data.bones[bone]
        o.matrix_parent_inverse = (rb.matrix_local @ Matrix.Translation((0,rb.length,0))).inverted()
        o.matrix_basis = world
    return o

def loft(name, bone, a, z, sections, material, n=16):
    a,z = V(a),V(z)
    axis = (z-a).normalized()
    x = V((0,1,0)).cross(axis)
    if x.length < .001:
        x = V((1,0,0))
    x.normalize()
    y = axis.cross(x)
    verts, faces = [], []
    for t,w,d in sections:
        c = a.lerp(z,t)
        for j in range(n):
            angle = math.tau*(j+.5)/n
            verts.append(c + x*(w*math.cos(angle)) + y*(d*math.sin(angle)))
    for i in range(len(sections)-1):
        for j in range(n):
            u,v = i*n+j,i*n+(j+1)%n
            faces.append((u,v,v+n,u+n))
    faces.extend([tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))])
    mesh = b.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    return attach(link(b.data.objects.new(name,mesh)),bone,material)

def box(name,bone,c,size,m):
    x,y,z = c
    w,d,h = size
    return loft(name,bone,(x,y,z-h/2),(x,y,z+h/2),
                [(t,w*.707107,d*.707107) for t in (0,1)],m,4)

def ball(bone,c,r,m):
    x,y,z = c
    return loft('Joint',bone,(x,y,z-r),(x,y,z+r),
                [((1-math.cos(i*math.pi/10))/2,r*math.sin(i*math.pi/10),r*math.sin(i*math.pi/10)) for i in range(11)],m)

def segment(bone,r,m):
    rb = rig.data.bones[bone]
    loft(bone,bone,rb.head_local,rb.tail_local,
         [(0,r*.74,r*.78),(.18,r,r*1.06),(.8,r*.76,r*.82),(1,r*.69,r*.7)],m)
    loft('Binding',bone,rb.head_local,rb.tail_local,[(.73,r*.84,r*.9),(.8,r*.82,r*.88)],rim)

def character(agile):
    global rig
    title,cloth = ('02 | Duck dodge',red) if agile else ('01 | Standard step',teal)
    group(title)
    arm = b.data.armatures.new(title)
    rig = link(b.data.objects.new(title,arm))
    b.context.view_layer.objects.active = rig
    rig.select_set(True)
    arm.display_type = 'OCTAHEDRAL'
    rig.show_in_front = False
    b.ops.object.mode_set(mode='EDIT')
    def bone(name,a,z=None,parent='Travel',connected=False):
        eb = arm.edit_bones.new(name)
        eb.head = a
        eb.tail = z if z is not None else V(a)+V((0,.13,0))
        if parent:
            eb.parent = arm.edit_bones[parent]
            eb.use_connect = connected
        return eb
    bone('Travel',(0,0,0),(0,.35,0),None)
    bone('Hips',(0,0,.92))
    bone('Chest',(0,0,1.06),parent='Hips')
    bone('Head',(0,0,1.52),parent='Chest')
    for s,k in [(1,'.L'),(-1,'.R')]:
        bone('Thigh'+k,(s*.10,0,.92),(s*.20,-.14,.49),'Hips')
        bone('Shin'+k,(s*.20,-.14,.49),(s*.16,0,.09),'Thigh'+k,True)
        bone('Foot'+k,(s*.16,0,.09))
        bone('Arm'+k,(s*.211,0,1.405),(s*.29,.025,1.11),'Chest')
        bone('Forearm'+k,(s*.29,.025,1.11),(s*.30,-.26,1.075),'Arm'+k,True)
        bone('Grip'+k,(s*.30,-.26,1.075))
    b.ops.object.mode_set(mode='OBJECT')
    p = rig.pose.bones
    for pb in p:
        pb.rotation_mode = 'XYZ'
        if pb.name.startswith(('Arm','Forearm','Thigh','Shin')):
            pb.bone.hide = True
        else:
            pb.bone.color.palette = 'THEME04' if not agile else 'THEME02'
    for s,k in [(1,'.L'),(-1,'.R')]:
        for end,target in [('Shin','Foot'),('Forearm','Grip')]:
            ik = p[end+k].constraints.new('IK')
            ik.target,ik.subtarget,ik.chain_count,ik.use_stretch = rig,target+k,2,False
        for name,r,m in [('Thigh',.096,cloth),('Shin',.079,iron),('Arm',.076,cloth),('Forearm',.067,iron)]:
            segment(name+k,r,m)
            ball(name+k,arm.bones[name+k].head_local,r*.84,iron)
        box('Boot', 'Foot'+k,(s*.16,-.056,.062),(.124,.274,.11),boots)
        box('Sole','Foot'+k,(s*.16,-.056,.014),(.13,.28,.028),dark)
        ball('Foot'+k,(s*.16,0,.09),.065,iron)
        ball('Grip'+k,(s*.30,-.26,1.075),.057,boots)
        ball('Arm'+k,(s*.211,0,1.405),.092,rim)
    loft('Tunic','Hips',(0,0,.839),(0,0,1.16),[(0,.205,.14),(.52,.166,.128),(1,.156,.108)],cloth)
    loft('Belt','Hips',(0,0,1.012),(0,0,1.074),[(0,.176,.14),(1,.174,.13)],boots)
    box('Buckle','Hips',(0,-.136,1.04),(.085,.016,.054),gold)
    loft('Breastplate','Chest',(0,0,1.044),(0,0,1.49),[(0,.158,.118),(.57,.217,.145),(.81,.223,.135),(1,.105,.09)],iron)
    loft('Tabard','Chest',(0,-.113,1.066),(0,-.105,1.46),[(0,.087,.021),(.65,.11,.048),(1,.074,.022)],cloth)
    box('Clasp','Chest',(0,-.161,1.35),(.04,.012,.074),gold)
    ball('Chest',(0,0,1.501),.078,boots)
    loft('Helm','Head',(0,0,1.517),(0,0,1.797),[(0,.077,.105),(.32,.105,.135),(.68,.113,.138),(.88,.084,.095),(1,.023,.026)],rim)
    box('Visor','Head',(0,-.127,1.669),(.165,.034,.039),dark)
    box('Nasal','Head',(0,-.15,1.646),(.022,.022,.103),gold)
    h = V((-.30,-.26,1.075))
    box('Hilt','Grip.R',h,(.029,.03,.23),boots)
    box('Crossguard','Grip.R',h+V((0,0,.109)),(.236,.036,.032),gold)
    ball('Grip.R',h-V((0,0,.121)),.029,gold)
    loft('Blade','Grip.R',h+V((0,0,.12)),h+V((0,0,.91)),[(0,.034,.012),(.81,.023,.009),(1,.001,.001)],light,6)
    rig.location.x = 2.27 if agile else -.80
    rig['Study'] = 'Visual blocking only. Travel is a preview control.'
    def key(name,loc,rot):
        pb = p[name]
        pb.location = loc
        pb.rotation_euler = [math.radians(x) for x in rot]
        pb.keyframe_insert('location',frame=f)
        pb.keyframe_insert('rotation_euler',frame=f)
    # Travel, pelvis offset, height, left/right foot world position and lift,
    # forward lean, lateral lean, sword preparation.
    rest = (0,0,.90,-.24,0,.24,0,7,0,0)
    if agile:
        poses = {1:rest,9:rest,12:(.055,-.045,.77,-.24,0,.255,.025,22,9,0),
            15:(.29,-.055,.644,-.24,0,.79,.125,34,16,.12),
            18:(.67,-.04,.60,.05,.147,1.253,.099,35,17,.25),
            21:(1.023,.018,.644,.51,.145,1.50,0,31,11,.52),
            24:(1.235,.032,.73,.91,.067,1.50,0,21,5,.8),
            27:(1.26,0,.815,1.02,0,1.50,0,15,1,1),
            34:(1.26,0,.85,1.02,0,1.50,0,12,0,.88)}
    else:
        poses = {1:rest,9:rest,12:(.025,-.035,.84,-.24,0,.25,.015,10,4,0),
            15:(.168,-.025,.811,-.24,0,.576,.081,12,7,.05),
            18:(.399,0,.827,-.045,.092,.902,.064,12,8,.08),
            21:(.635,.026,.791,.215,.09,1.06,0,13,5,.1),
            24:(.792,.012,.849,.51,.046,1.06,0,10,2,.06),
            27:(.82,0,.9,.58,0,1.06,0,7,0,0)}
    poses[48] = list(poses.values())[-1]
    for f,(travel,dx,height,lx,lz,rx,rz,lean,tilt,prep) in poses.items():
        key('Travel',(-travel,0,0),(0,0,0))
        key('Hips',(-dx,.05*(lean/35),height-.92),(0,0,0))
        key('Chest',(0,0,0),(lean,-tilt,-prep*22))
        key('Head',(0,0,0),(-lean*.86,tilt*.8,prep*22))
        for s,k,x,lift in [(1,'.L',lx,lz),(-1,'.R',rx,rz)]:
            key('Foot'+k,(travel-x-s*.16,-s*.074,lift),(lift*135 if s==1 else -lift*48,0,s*14))
        key('Grip.R',(-dx-tilt*.004-.12*prep,-.13+.19*prep,height-.92+.061+.20*prep),
            (35-42*prep,-20-12*prep,10))
        key('Grip.L',(-dx-tilt*.006-.064,-.16-.016*prep,height-.92+.213-.09*prep),(0,0,0))
    action = rig.animation_data.action
    action.name = title
    for curve in action.fcurves:
        for pt in curve.keyframe_points:
            pt.handle_left_type = pt.handle_right_type = 'AUTO_CLAMPED'
    # Compensate preview travel exactly throughout each planted interval.
    travel_curve = action.fcurves.find('pose.bones["Travel"].location',index=0)
    for side,start,end,plant in [('L',1,15,.24),('R',21,48,-poses[21][5])]:
        foot = p['Foot.'+side]
        for f in range(start,end+1):
            foot.location.x = plant-foot.bone.head_local.x-travel_curve.evaluate(f)
            foot.keyframe_insert('location',index=0,frame=f)
    rig.select_set(False)
    return rig

group('00 | Stage')
box('Floor',None,(0,0,-.06),(100,100,.1),floor)
for i in range(-18,19):
    box('Grid',None,(i*.25,0,-.007),(.005,12,.003),rule)
for i in range(-16,17):
    box('Grid',None,(0,i*.25,-.007),(12,.005,.003),rule)
for x,m in [(-1.43,teal),(1.43,red)]:
    box('Lane',None,(x,-.49,-.002),(2.61,.018,.002),m)
def camera(name,at,target,width):
    c = link(b.data.objects.new(name,b.data.cameras.new(name)))
    c.location = at
    c.rotation_euler = (V(target)-V(at)).to_track_quat('-Z','Y').to_euler()
    c.data.type = 'ORTHO'
    c.data.ortho_scale = width
    return c
front = camera('Front',(0,-10,3.36),(0,0,.91),5.94)
scene.camera = front
for x,m,t in [(-1.43,teal,'01    STANDARD'),(1.43,red,'02    AGILE')]:
    font = b.data.curves.new(t,'FONT')
    font.body,font.align_x,font.size = t,'CENTER',.116
    label = link(b.data.objects.new(t,font))
    label.location = (x,0,2.146)
    label.rotation_euler = front.rotation_euler
    label.data.materials.append(m)
for x,t in [(-1.2,'Standard'),(1.64,'Agile')]:
    profile = camera(t+' | Profile',(x+2.0,-.1,1.05),(x,0,.95),4.6)
    profile.data.clip_start = .65
    profile.data.clip_end = 3.42
rigs = [character(False),character(True)]
for f,t in [(9,'Ready'),(12,'Load'),(15,'Drive'),(18,'Pass'),(21,'Plant'),(27,'Exit')]:
    scene.timeline_markers.new(t,frame=f)
for area in b.context.screen.areas:
    if area.type == 'VIEW_3D':
        area.spaces.active.region_3d.view_perspective = 'CAMERA'
        area.spaces.active.overlay.show_overlays = False
        area.spaces.active.shading.color_type = 'MATERIAL'
scene.frame_set(18)
b.ops.wm.save_as_mainfile(filepath=str(out/'Dodge.blend'))
for f in [9,18,27]:
    scene.frame_set(f)
    scene.render.filepath = str(out/f'pose-{f}.png')
    b.ops.render.render(write_still=True)
# Preserve travel as a muted curve for the handoff copy.
for rig in rigs:
    rig.animation_data.action.fcurves.find('pose.bones["Travel"].location',index=0).mute = True
    rig.pose.bones['Travel'].location.x = 0
    rig.location.x = 1.43 if rig == rigs[1] else -1.43
scene.frame_set(18)
scene.render.filepath = '//'
b.ops.wm.save_as_mainfile(filepath=str(out/'Dodge-in-place.blend'))
