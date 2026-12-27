"""Reopen the saved rig, validate contacts, then make silent comparison reels."""
import bpy as b
from pathlib import Path
from mathutils import Vector

out = Path(__file__).resolve().parent / 'build'
b.ops.wm.open_mainfile(filepath=str(out/'Dodge.blend'))
s = b.context.scene
for r in [obj for obj in s.objects if obj.type == 'ARMATURE']:
    feet, errors, heads, blade = {}, [], [], []
    for f in range(1,49):
        s.frame_set(f)
        p = r.pose.bones
        heads.append(p['Head'].head.z)
        for side in ('.L','.R'):
            for a,c in [('Shin','Foot'),('Forearm','Grip')]:
                errors.append(((p[a+side].tail-p[c+side].head).length,f,a+side))
            if (side=='.L' and f<=15) or (side=='.R' and f>=21):
                pt = p['Foot'+side].head.copy()
                assert (feet.setdefault(side,pt)-pt).length < .001
        blade.append((r.matrix_world @ p['Grip.R'].matrix @ Vector((0,0,.91))).x)
    print(r.name,'largest IK gap',max(errors),'head drop',heads[0]-min(heads),'blade x bounds',min(blade),max(blade))
    assert max(errors)[0] < .005
s.render.image_settings.file_format = 'FFMPEG'
s.render.ffmpeg.format = 'MPEG4'
s.render.ffmpeg.codec = 'H264'
s.render.ffmpeg.constant_rate_factor = 'HIGH'
s.render.ffmpeg.audio_codec = 'NONE'
s.render.use_file_extension = False
for camera,name in [('Front','Dodge'),('Standard | Profile','Standard-side'),('Agile | Profile','Agile-side')]:
    s.camera = s.objects[camera]
    s.render.filepath = str(out/(name+'.mp4'))
    b.ops.render.render(animation=True)
s.camera = s.objects['Front']
s.render.frame_map_old = 1
s.render.frame_map_new = 3
s.frame_start,s.frame_end = 3,108
s.render.filepath = str(out/'Dodge-slow.mp4')
b.ops.render.render(animation=True)
