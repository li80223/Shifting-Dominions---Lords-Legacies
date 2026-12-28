"""Shared helpers for two-man studies of the held fight (A11 push-off, A12 throw). Run in Blender 4.5.

Built on pair.py of A9, so both men start on the A10 seam: the hold pose, 1.20 m apart, A on +Y facing -Y, B on -Y facing +Y.
Man A is the one who does the move, man B the one it is done to. Offsets named "local" are in the man's own axes
(forward is -Y local, his left is +X local); "world" ones are in the scene's axes, so B's local is the world turned half a circle.
"""
from pathlib import Path
import sys
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'A9-grab'))
sys.dont_write_bytecode = True
from pair import Pair, V, Q, rot, ease, ramp, bell, sin, cos, pi, b, Matrix
from math import radians

FLOOR = .09
FREE_HAND = V((.225, -.31, 1.22))        # the free hand in the guard of A9, in the man's own axes
FREE_HAND_Q = rot(15, 0, -61)


def lerp(a, b_, t):
    return a + (b_ - a) * t


class Duo:
    def __init__(self, folder, title, fps):
        self.P = P = Pair(folder, title, fps)
        self.scene = P.scene
        self.rigs = P.rigs
        self.sign = [1, -1]
        self.last = {}

    # -------------------------------------------------------------- geometry
    def local(self, i, world, travel=(0, 0)):
        """A world point in the man's own Travel axes, with him moved by `travel` (world x, y) from his slot."""
        base = self.P.neutral[i]['Travel'][0]
        v = V(world) - (base + V((travel[0], travel[1], 0)))
        return V((v.x * self.sign[i], v.y * self.sign[i], v.z))

    def world(self, i, local, travel=(0, 0)):
        base = self.P.neutral[i]['Travel'][0]
        return base + V((travel[0], travel[1], 0)) + V((local.x * self.sign[i], local.y * self.sign[i], local.z))

    # ----------------------------------------------------------------- poses
    def man(self, i, f, ready=1.0, hips=(0, 0, 0), hips_rot=(0, 0, 0), chest=(0, 0, 0), head=(0, 0, 0), sword=None,
            travel=(0, 0), feet=None):
        """One man's body, sword hand and feet. `feet` maps 'L'/'R' to (ground x, ground y, air, yaw): how far the boot
        has gone over the ground, in world axes, how high it is lifted, and an extra turn in degrees."""
        P = self.P
        pos, q = P.neutral[i]['Hips']
        P.put(i, 'Hips', f, pos + V((0, 0, .051 * ready)) + V(hips), q @ rot(*hips_rot))
        c = P.neutral[i]['Chest'][1].slerp(rot(7, 0, -9), ready)
        P.put(i, 'Chest', f, None, c @ rot(*chest))
        h = P.neutral[i]['Head'][1].slerp(rot(-8, 0, 7), ready)
        P.put(i, 'Head', f, None, h @ rot(*head))
        if sword is None:
            P.mix(i, 'Grip.R', f, ready, (-.30, -.397, 1.18), rot(31, -18, 5))
        else:
            point, quat = sword
            rest = self.rigs[i].data.bones['Grip.R'].head_local
            P.put(i, 'Grip.R', f, V(point) - rest, quat)
        P.put(i, 'Travel', f, P.neutral[i]['Travel'][0] + V((travel[0], travel[1], 0)))
        for side in 'LR':
            gx, gy, air, yaw = (feet or {}).get(side, (0, 0, 0, 0))
            dx, dy = (gx - travel[0]) * self.sign[i], (gy - travel[1]) * self.sign[i]
            loc = P.neutral[i]['Foot.' + side][0] + V((dx, dy, air))
            nq = P.neutral[i]['Foot.' + side][1]
            P.put(i, 'Foot.' + side, f, loc, nq @ rot(0, 0, yaw) if yaw else nq)

    def free_hand(self, i, f, point, quat):
        """The off hand at a point (in the man's own axes)."""
        r = self.rigs[i]
        self.P.put(i, 'Grip.L', f, V(point) - r.data.bones['Grip.L'].head_local, quat)

    def bind(self, i, f, weight, point=FREE_HAND, quat=None):
        """Off hand on the other man's sword wrist (weight 1), or at `point` (weight 0). Needs the frame evaluated."""
        q = quat if quat is not None else self.P.neutral[i]['Grip.L'][1] @ FREE_HAND_Q
        self.P.bind(i, f, weight, point, q)

    # ---------------------------------------------------------------- checks
    def check(self, start, end, planted, ground=None, actors=(0, 1)):
        """IK reach and rotation steps for both, floor and planted boots. planted(f, i, side) says a boot must stand still."""
        P, s = self.P, self.scene
        gap, angle, _ = P.check(start, end, [], actors, False)
        slip = low = 0.0
        held = {}
        for f in range(start, end + 1):
            s.frame_set(f)
            for i in actors:
                for side in 'LR':
                    head = self.rigs[i].pose.bones['Foot.' + side].head.copy()
                    low = max(low, FLOOR - head.z)
                    key = (i, side)
                    if planted(f, i, side):
                        assert abs(head.z - FLOOR) < .0002, (f, i, side, head.z)
                        here = head.copy()
                        here.z = 0
                        if key in held:
                            slip = max(slip, (here - held[key]).length)
                        held[key] = here
                    else:
                        held.pop(key, None)
        print('CHECK feet', s.name, start, end, 'planted slip', slip, 'under floor', low, flush=True)
        assert slip < .0004 and low < .0004, (slip, low)
        return gap, angle

    def snapshot(self, f):
        self.scene.frame_set(f)
        return [x for r in self.rigs for bone in r.pose.bones for row in bone.matrix for x in row]
