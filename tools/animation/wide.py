"""Non-destructive 2 m variation. Correct stance feet in world space."""
import bpy
from pathlib import Path
out = Path(__file__).resolve().parent/'build'
bpy.ops.wm.open_mainfile(filepath=str(out/'Dodge.blend'))
s = bpy.context.scene
r = s.objects['02 | Duck dodge']
a = r.animation_data.action
def curve(name):
    return a.fcurves.find('pose.bones["'+name+'"].location',index=0)
extra = 2.0-1.26
def ramp(t):
    t = min(1,max(0,t))
    return t*t*(3-2*t)
samples = {n:[curve(n).evaluate(i) for i in range(49)] for n in ('Travel','Foot.L','Foot.R')}
for f in range(1,49):
    s.frame_set(f)
    stretch = -extra*samples['Travel'][f]/1.26
    # Push off before the peak, gather under the hips, then reach into the catch.
    for n,shift in [('Travel',-stretch),('Foot.L',stretch*(1-ramp((f-14)/5))),
                    ('Foot.R',-(extra-stretch)*ramp((f-17)/4))]:
        pb = r.pose.bones[n]
        pb.location.x = samples[n][f]+shift
        pb.keyframe_insert('location',frame=f,index=0)
for n in samples:
    curve(n).update()
drift,gaps = [],[]
for f in range(1,49):
    s.frame_set(f)
    p = r.evaluated_get(bpy.context.evaluated_depsgraph_get()).pose.bones
    for k in ('.L','.R'):
        gaps.append(((p['Shin'+k].tail-p['Foot'+k].head).length,f,k))
    if f<=14: drift.append(abs(p['Foot.L'].head.x-.24))
    if f>=21: drift.append(abs(p['Foot.R'].head.x+2.24))
print('Max leg gap',max(gaps),'foot drift',max(drift))
assert max(gaps)[0]<.005 and max(drift)<.001
for o in list(s.objects):
    if '01 | Standard step' in [c.name for c in o.users_collection] or o.type=='FONT' or o.name.startswith('Lane'):
        o.hide_render = True
        o.hide_set(True)
s.camera.location.x = 1.17
s.camera.data.ortho_scale = 4.9
s.frame_set(18)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Wide.blend'))
s.render.filepath = str(out/'pose-wide.png')
bpy.ops.render.render(write_still=True)
s.render.image_settings.file_format = 'FFMPEG'
s.render.ffmpeg.format = 'MPEG4'
s.render.ffmpeg.codec = 'H264'
s.render.ffmpeg.audio_codec = 'NONE'
s.render.use_file_extension = False
s.render.filepath = str(out/'Wide.mp4')
bpy.ops.render.render(animation=True)
