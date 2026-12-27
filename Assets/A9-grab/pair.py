"""Shared preview helpers for paired grapple studies. Run in Blender 4.5."""
from pathlib import Path
from math import radians, pi, sin, cos
from mathutils import Vector as V, Quaternion as Q, Euler, Matrix
import bpy as b

def rot(x=0,y=0,z=0):
    return Euler(tuple(map(radians,(x,y,z)))).to_quaternion()

def ease(t):
    t=max(0,min(1,t))
    return t*t*(3-2*t)

def ramp(t,start,end):
    return ease((t-start)/(end-start))

def bell(t,start,peak,end):
    return ramp(t,start,peak)*(1-ramp(t,peak,end))

keys=['Travel','Hips','Chest','Head','Grip.L','Grip.R','Foot.L','Foot.R']

class Pair:
    def __init__(self,folder,title,fps):
        self.folder=folder
        self.prev=folder/'preview'
        # Load as a new scene so the review copy never overwrites A10.
        b.ops.wm.read_factory_settings(use_empty=True)
        empty=b.context.scene
        with b.data.libraries.load(str(self.prev/'hold.blend'),link=False) as (src,dst):
            dst.scenes=src.scenes[:1]
        s=dst.scenes[0]
        b.context.window.scene=s
        b.data.scenes.remove(empty)
        b.context.preferences.filepaths.save_version=0
        s.frame_set(1)
        s.timeline_markers.clear()
        s.name=title
        s.render.fps=fps
        s.render.resolution_x,s.render.resolution_y=1080,810
        s.display.render_aa='5'
        self.scene=s
        self.rigs=[s.objects['ovh_hold_'+k] for k in 'ab']
        self.neutral=[]
        self.matrix=[]
        for i,r in enumerate(self.rigs):
            self.neutral.append({n:(r.pose.bones[n].location.copy(),
                r.pose.bones[n].matrix_basis.to_quaternion()) for n in keys})
            self.matrix.append({p.name:p.matrix.copy() for p in r.pose.bones})
            r.animation_data_clear()
            r.name=r.data.name=title+'_'+'ab'[i]
            r['Study']=title+' | '+'AB'[i]
            for n in keys:
                r.pose.bones[n].rotation_mode='QUATERNION'
        self.last={}

    def mark(self,f,name):
        self.scene.timeline_markers.new(name,frame=f)

    def put(self,i,n,f,loc=None,q=None):
        r=self.rigs[i]
        p=r.pose.bones[n]
        pos,rest=self.neutral[i][n]
        p.location=pos if loc is None else loc
        q=(rest if q is None else q).copy()
        if self.last.get((i,n),q).dot(q)<0:
            q.negate()
        self.last[i,n]=q
        p.rotation_quaternion=q
        for channel in ('location','rotation_quaternion'):
            p.keyframe_insert(channel,frame=f,group=n)

    def mix(self,i,n,f,k,point=None,orientation=None):
        pos,q=self.neutral[i][n]
        v=pos if point is None else V(point)-self.rigs[i].data.bones[n].head_local
        self.put(i,n,f,pos.lerp(v,k),q if orientation is None else q.slerp(orientation,k))

    def point(self,i,n):
        return self.rigs[i].data.bones[n].head_local+self.neutral[i][n][0]

    def bind(self,i,f,weight=1,free=None,free_q=None):
        # Clamp the off hand onto the moving weapon forearm as in A10.
        r=self.rigs[i]
        arm=self.rigs[1-i].pose.bones['Forearm.R']
        axis=(arm.tail-arm.head).normalized()
        inward=V((2*i-1,0,.37))
        normal=(inward-axis*axis.dot(inward)).normalized()
        wrist=arm.tail-.066*axis+.101*normal
        root=r.pose.bones['Travel'].matrix.inverted()
        basis=Matrix((normal,-axis,axis.cross(normal))).transposed()
        target=(root.to_3x3()@basis).to_quaternion()
        pos=root@wrist
        if free is not None:
            pos=V(free).lerp(pos,weight)
            target=free_q.slerp(target,weight)
        self.put(i,'Grip.L',f,pos-r.data.bones['Grip.L'].head_local,target)

    def check(self,start,end,seams=(),actors=(0,1),locked=True):
        s=self.scene
        errors=[]
        angles=[]
        prev={}
        mismatch=0
        for f in range(start,end+1):
            s.frame_set(f)
            for i in actors:
                p=self.rigs[i].pose.bones
                for k in ['.L','.R']:
                    for src,dst in [('Shin','Foot'),('Forearm','Grip')]:
                        errors.append(((p[src+k].tail-p[dst+k].head).length,f,i,src+k))
                    if locked:
                        assert (p['Foot'+k].head-self.matrix[i]['Foot'+k].translation).length<.0001
                for bone in p:
                    q=bone.matrix.to_quaternion()
                    k=i,bone.name
                    if k in prev:
                        a=q.rotation_difference(prev[k]).angle
                        angles.append((min(a,2*pi-a),f,i,bone.name))
                    prev[k]=q
                    if f in seams:
                        mismatch=max(mismatch,max(abs(x-y) for row,ref in zip(bone.matrix,self.matrix[i][bone.name])
                            for x,y in zip(row,ref)))
        print('CHECK',s.name,start,end,'max IK',max(errors),'max angle',max(angles),'seam',mismatch,flush=True)
        return max(errors)[0],max(angles)[0],mismatch

    def finish(self,end,show,center=(0,0,1),width=3.8):
        s=self.scene
        s.frame_end=end
        for r in self.rigs:
            if r.animation_data:
                r.animation_data.action.name=r.name
                for fc in r.animation_data.action.fcurves:
                    for p in fc.keyframe_points:
                        p.interpolation='LINEAR'
        for name,offset in [('Side',(6,.08,.72)),('Front',(2.9,-6,2.36)),('Review',(6,-2.4,2.0))]:
            if width is None:
                continue
            cam=s.objects[name]
            cam.location=V(center)+V(offset)
            cam.rotation_euler=(-V(offset)).to_track_quat('-Z','Y').to_euler()
            cam.data.ortho_scale=width
        s.camera=s.objects['Review']
        s.frame_set(show)
        s.render.filepath='//preview/'
        b.ops.object.select_all(action='DESELECT')
        path=self.folder/(s.name+'.blend')
        b.ops.wm.save_as_mainfile(filepath=str(path),copy=True,compress=False)
        raw=path.read_bytes()
        directory=str(Path.home()/'Documents').encode()+b'\0'
        raw=raw.replace(directory,b'//'.ljust(len(directory),b'\0'))
        assert str(Path.home()).encode() not in raw
        path.write_bytes(raw)

    def still(self,cam,f,stem):
        s=self.scene
        s.camera=s.objects[cam]
        s.frame_set(f)
        s.render.image_settings.file_format='PNG'
        s.render.filepath=str(self.prev/(stem+'.png'))
        b.ops.render.render(write_still=True)

    def movie(self,cam,start,end,stem,fps):
        s=self.scene
        s.camera=s.objects[cam]
        s.frame_start,s.frame_end=start,end
        s.render.fps=fps
        s.render.image_settings.file_format='FFMPEG'
        s.render.ffmpeg.format='MPEG4'
        s.render.ffmpeg.codec='H264'
        s.render.ffmpeg.constant_rate_factor='HIGH'
        s.render.ffmpeg.audio_codec='NONE'
        s.render.use_file_extension=False
        path=self.prev/(stem+'.mp4')
        s.render.filepath=str(path)
        b.ops.render.render(animation=True)
        clip=b.data.movieclips.load(str(path))
        assert clip.frame_duration==end-start+1 and abs(clip.fps-fps)<.01
        print('MOVIE',stem,clip.frame_duration,clip.fps,flush=True)
