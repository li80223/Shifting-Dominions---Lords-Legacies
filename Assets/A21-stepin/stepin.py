"""A21. Step with a swing, legs only. Run in Blender 4.5 (see sheet.md).

The game carries the man (Travel) and plays only the legs. The arms, chest and head stay in the guard here so that the preview reads,
but nothing of them is meant to be exported as motion. Numbers follow Combat/DESIGN.md section 13 (the step with a blow):
0.25 s of step, up to 1.0 m, the body quick at first (Rules/Step.Travel: distance * u * (1.5 - 0.5 u)).
"""
from pathlib import Path
import sys
here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
sys.dont_write_bytecode = True
from solo import Solo, V, ease, ramp, bell, sin, pi, FLOOR

FPS = 60
SECONDS = .25
N = round(FPS * SECONDS)               # 15 intervals, 16 frames
# (clip name, metres, first frame of the take). The second take is a short step: DESIGN.md allows 0.1 to 1.0 m.
TAKES = [('ovh_stepin', 1.0, 1), ('ovh_stepin_short', .4, 41)]
LEAD, REAR = (0, .55), (.18, .85)      # swing windows as parts of the step; they overlap, so both boots are up for a moment
LIFT = .075


def travel(u, d):
    return d * u * (1.5 - .5 * u)       # Combat/src/Rules/Step.cs


def swing(u, window):
    return ease((u - window[0]) / (window[1] - window[0]))


S = Solo(here, 'A21-stepin', FPS)
P, s = S.P, S.scene
s.frame_start = 1
spans = []
for name, d, first in TAKES:
    last = first + N
    spans.append((name, d, first, last))
    S.mark(first, name + ' | guard')
    S.mark(first + round(N * .55), name + ' | lead boot down')
    S.mark(last, name + ' | rear boot down')
    for k in range(N + 1):
        f, u = first + k, k / N
        t = travel(u, d)
        S.travel(f, (0, -t, 0))
        S.guard(f, hips=(0, -.012 * min(1, d) * bell(u, 0, .4, 1), -.07 * min(1, d) * bell(u, 0, .45, 1)))
        for side, window in (('L', LEAD), ('R', REAR)):
            g = d * swing(u, window)                     # how far the boot has gone over the ground
            air = LIFT * sin(pi * max(0, min(1, (u - window[0]) / (window[1] - window[0])))) ** 2 * min(1, .5 + d)
            S.foot(side, f, (0, -(g - t), air))
    s.frame_set(first)


def planted(f, side):
    for name, d, first, last in spans:
        if first <= f <= last:
            u = (f - first) / N
            w = LEAD if side == 'L' else REAR
            return u <= w[0] or u >= w[1]
    return True


for name, d, first, last in spans:
    gap, angle = S.check(first, last, planted)
    assert gap < .001 and angle < .45, (name, gap, angle)
    # The end must stand exactly d metres ahead of the start with the feet where they began relative to the hips.
    s.frame_set(first)
    a = {n: p.head.copy() for n, p in S.rig.pose.bones.items()}
    s.frame_set(last)
    z = {n: p.head.copy() for n, p in S.rig.pose.bones.items()}
    for foot in ('Foot.L', 'Foot.R'):
        assert abs((z[foot] - a[foot]).y + d) < .0001 and abs((z[foot] - a[foot]).x) < .0001, foot
    hip = z['Hips'] - a['Hips']
    assert abs(hip.y + d) < .0001 and abs(hip.z) < .0001, hip
    # Furthest the boots go from under the hips, a limit of the leg.
    far = 0
    for f in range(first, last + 1):
        s.frame_set(f)
        for side in 'LR':
            q = S.rig.pose.bones['Foot.' + side].head - S.rig.pose.bones['Thigh.' + side].head
            far = max(far, q.length)
    print('STEP', name, d, 'm in', N / FPS, 's, longest leg stretch', round(far, 3), 'of 0.921 m', flush=True)
    assert far < .915

end = spans[-1][3]
P.finish(end, spans[0][2] + round(N * .5), center=(0, -.45, 1.0), width=4.1)
for name, d, first, last in spans:
    P.still('Side', first + round(N * .5), name + '-mid')
    P.still('Side', first, name + '-start')
    P.still('Side', last, name + '-end')
P.still('Review', spans[0][2] + round(N * .5), 'review')
if 'movies' in sys.argv:
    P.movie('Review', 1, end, 'full-speed', FPS)
    for cam in ['Review', 'Side', 'Front']:
        P.movie(cam, 1, end, cam.lower(), 15)
