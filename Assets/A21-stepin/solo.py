"""Shared helpers for single-man studies (A21 step, A22 combat walk). Run in Blender 4.5.

Built on pair.py of A9: the same practice rig and the same guard pose as the opening frame of A9, with the second man removed.
Forward is -Y, the man's left is +X, Z is up. All positions are in metres.
"""
from pathlib import Path
import sys
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'A9-grab'))
sys.dont_write_bytecode = True
from pair import Pair, V, Q, rot, ease, ramp, bell, sin, cos, pi, b, Matrix
from math import radians

FLOOR = .09          # height of an ankle target resting on the ground
FREE_HAND = V((.225, -.31, 1.22))


class Solo:
    def __init__(self, folder, title, fps, start_travel=(0, 0, 0)):
        self.P = P = Pair(folder, title, fps)
        self.scene = s = P.scene
        keep, drop = P.rigs
        def belongs(o):
            while o:
                if o == drop:
                    return True
                o = o.parent
            return False
        gone = [o for o in s.objects if belongs(o)]      # decide first: removing a parent unparents its children
        for o in gone:
            b.data.objects.remove(o, do_unlink=True)
        P.rigs = [keep]
        self.rig = keep
        self.travel0 = V(start_travel)
        self.marks = []

    # ------------------------------------------------------------------ poses
    def feet_rest(self, side):
        return self.P.neutral[0]['Foot.' + side][0].copy()

    def guard(self, f, hips=(0, 0, 0), chest=None, head=None, grip=(0, 0, 0)):
        """The guard of A9's first frame. Offsets are added on top of it."""
        P = self.P
        pos, q = P.neutral[0]['Hips']
        P.put(0, 'Hips', f, pos + V((0, 0, .051)) + V(hips), q)
        c = P.neutral[0]['Chest'][1].slerp(rot(7, 0, -9), 1)
        P.put(0, 'Chest', f, None, c if chest is None else c @ chest)
        h = P.neutral[0]['Head'][1].slerp(rot(-8, 0, 7), 1)
        P.put(0, 'Head', f, None, h if head is None else h @ head)
        rest = P.rigs[0].data.bones['Grip.R'].head_local
        P.put(0, 'Grip.R', f, V((-.30, -.397, 1.18)) - rest + V(grip), rot(31, -18, 5))
        gl = P.rigs[0].data.bones['Grip.L'].head_local
        P.put(0, 'Grip.L', f, FREE_HAND - gl, P.neutral[0]['Grip.L'][1] @ rot(15, 0, -61))

    def foot(self, side, f, offset=(0, 0, 0), yaw=0):
        P = self.P
        loc = self.feet_rest(side) + V(offset)
        q = P.neutral[0]['Foot.' + side][1]
        P.put(0, 'Foot.' + side, f, loc, q @ rot(0, 0, yaw) if yaw else q)

    def travel(self, f, offset=(0, 0, 0)):
        self.P.put(0, 'Travel', f, self.travel0 + V(offset))

    # ----------------------------------------------------------------- checks
    def check(self, start, end, planted, ground=None, floor=True):
        """IK reach, rotation steps, floor contact and planted feet.

        planted(f, side) says whether that foot has to stand still at frame f.
        ground(f) is the displacement of the ground under the man, for in-place cycles; default none.
        """
        P, s = self.P, self.scene
        gap, angle, seam = P.check(start, end, [], (0,), False)
        slip = low = 0.0
        held = {}
        for f in range(start, end + 1):
            s.frame_set(f)
            p = self.rig.pose.bones
            shift = V((0, 0, 0)) if ground is None else V(ground(f))
            for side in 'LR':
                head = p['Foot.' + side].head.copy()
                if floor:
                    low = max(low, FLOOR - head.z)
                if planted(f, side):
                    assert abs(head.z - FLOOR) < .0001, (f, side, head.z)
                    here = head + shift
                    here.z = 0
                    if side in held:
                        slip = max(slip, (here - held[side]).length)
                    held[side] = here
                else:
                    held.pop(side, None)
        print('CHECK feet', self.scene.name, start, end, 'planted slip', slip, 'under floor', low, flush=True)
        assert slip < .0003 and low < .0003, (slip, low)
        return gap, angle

    def mark(self, f, text):
        self.P.mark(f, text)
