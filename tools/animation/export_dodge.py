"""Bake evaluated IK into model-space tracks without copying the travel control."""
from pathlib import Path
import bpy
from mathutils import Quaternion, Vector
from math import pi

folder = Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(folder/'build'/'Wide.blend'))
scene = bpy.context.scene
rig = scene.objects['02 | Duck dodge']
assert scene.render.fps == 30
# Model coordinates: right, forward, up. The practice model faces -Y.
turn = Quaternion((0,0,1),pi)
bones = ['Hips','Chest','Head','Thigh.L','Shin.L','Foot.L','Thigh.R','Shin.R',
         'Foot.R','Arm.L','Forearm.L','Grip.L','Arm.R','Forearm.R','Grip.R']
pairs = {'Thigh':'Shin','Shin':'Foot','Arm':'Forearm','Forearm':'Grip'}
def values(v):
    return ' '.join(format(n,'.8g') for n in v)

lines = ['DODGE2 30 19 ' + ' '.join(bones)]
for frame in range(9,28):
    scene.frame_set(frame)
    p = rig.evaluated_get(bpy.context.evaluated_depsgraph_get()).pose.bones
    travel = p['Travel'].head
    if frame == 9:
        initial = {name:p[name].matrix.to_quaternion() for name in bones}
        pelvis = p['Hips'].head.copy()
    position = turn @ (p['Hips'].head-travel-pelvis)
    lines.append(values((*position,-travel.x)))
    for name in bones:
        delta = turn @ p[name].matrix.to_quaternion() @ initial[name].inverted() @ turn.inverted()
        delta.normalize()
        if delta.w < 0:
            delta.negate()
        joint = name.split('.')[0]
        axis = Vector((0,0,0))
        if joint in pairs:
            end = p[pairs[joint]+name[-2:]].head
            assert (end-p[name].tail).length < .005
            axis = turn @ (end-p[name].head).normalized()
        lines.append(values((delta.x,delta.y,delta.z,delta.w,*axis)))
target = folder.parent/'DodgeTest'/'src'/'Agile.pose'
target.write_bytes(('\n'.join(lines)+'\n').encode('ascii'))
print('Exported',len(bones),'tracks and',len(lines)-1,'rows')
