"""A22. Combat walk: guard up, eight directions, loops. Run in Blender 4.5 (see sheet.md).

Cycle of 1.0 s at 30 fps (frames 1-31, frame 31 repeats frame 1). The man shuffles: the foot that leads in the direction of travel
steps, the other follows, twice in one cycle, so the feet never cross. He stays in place; the distance one cycle covers is written
in the sheet and the game plays the clip faster or slower to match the speed it really gives him.

Ground covered in one cycle follows Combat/DESIGN.md section 11 (the combat walk): 60% of the full pace ahead, 50% to the side,
45% back, diagonals on that ellipse (Rules/GuardedPace.Share). The full pace itself is not set; 2.0 m/s is only the number that
turns those shares into metres here.
"""
from pathlib import Path
import sys
here = Path(__file__).resolve().parent
sys.path.insert(0, str(here.parent / 'A21-stepin'))
sys.dont_write_bytecode = True
from solo import Solo, V, rot, ease, ramp, sin, cos, pi, FLOOR

FPS, N = 30, 30
FULL = 2.0                                  # metres per second that 100% would be; see above
AHEAD, SIDE, BACK = .60, .50, .45


def ellipse(right, ahead):
    """Metres in one cycle for the way he goes, the way GuardedPace.Share shortens it."""
    length = (right * right + ahead * ahead) ** .5
    x = SIDE * right / length
    y = (BACK if ahead < 0 else AHEAD) * ahead / length
    return FULL * x, FULL * y


# name, input (right, ahead) as a stick would give it
DIRECTIONS = [('f', 0, 1), ('fl', 1, 1), ('l', 1, 0), ('bl', 1, -1), ('b', 0, -1), ('br', -1, -1), ('r', -1, 0), ('fr', -1, 1)]
GAP = 10
SWING_1, SWING_2 = [(0, .20), (.25, .45)], [(.50, .70), (.75, .95)]     # leader then follower, twice
LIFT = .05

S = Solo(here, 'A22-guardwalk', FPS)
P, s = S.P, S.scene
rig = S.rig
takes = []
for k, (name, right, ahead) in enumerate(DIRECTIONS):
    x, y = ellipse(right, ahead)
    takes.append(dict(name='ovh_guardwalk_' + name, key=name, left=x, ahead=y, first=1 + k * (N + 1 + GAP)))


def body(t, take):
    """World displacement of the ground under a man who stands still: opposite to where he walks."""
    return V((take['left'], -take['ahead'], 0)) * (t / (N / FPS)) * 1.0


def leader(take):
    d = V((take['left'], -take['ahead'], 0))
    dots = {}
    for side in 'LR':
        n = S.feet_rest(side)
        dots[side] = V((n.x, n.y, 0)).dot(d)
    return max(dots, key=dots.get)


def windows(take):
    lead = leader(take)
    follow = 'R' if lead == 'L' else 'L'
    return {lead: [SWING_1[0], SWING_2[0]], follow: [SWING_1[1], SWING_2[1]]}


def ground(u, take, side):
    done = 0
    for w in windows(take)[side]:
        done += .5 * ease((u - w[0]) / (w[1] - w[0]))
    return V((take['left'], -take['ahead'], 0)) * done


for take in takes:
    first = take['first']
    last = first + N
    take['last'] = last
    S.mark(first, take['name'])
    wins = windows(take)
    for i in range(N + 1):
        f, u = first + i, i / N
        t = u * N / FPS
        S.travel(f)
        dip = -.065 - .012 * cos(2 * pi * 4 * (u - .20))           # lowest as a boot lands, four times a cycle
        sway = .012 * sin(2 * pi * 2 * u)
        S.guard(f, hips=(sway * .5, 0, dip), chest=rot(1.5 * sin(2 * pi * 2 * u), 0, 2 * sin(2 * pi * 2 * u)),
                grip=(0, 0, .35 * (dip + .065)))
        for side in 'LR':
            rel = ground(u, take, side) - body(t, take)
            air = 0
            for w in wins[side]:
                if w[0] < u < w[1]:
                    air = LIFT * sin(pi * (u - w[0]) / (w[1] - w[0])) ** 2
            S.foot(side, f, (rel.x, rel.y, air))
    s.frame_set(first)

for take in takes:
    first, last, wins = take['first'], take['last'], windows(take)

    def planted(f, side, first=first, wins=wins):
        u = (f - first) / N
        return not any(w[0] < u < w[1] for w in wins[side])

    gap, angle = S.check(first, last, planted, ground=lambda f, first=first, take=take: body((f - first) / FPS, take))
    assert gap < .001 and angle < .30, (take['name'], gap, angle)
    # The loop: the last frame is the first again, in every bone.
    s.frame_set(first)
    a = {p.name: p.matrix.copy() for p in rig.pose.bones}
    s.frame_set(last)
    seam = max(abs(x - y) for p in rig.pose.bones for ra, rb in zip(a[p.name], p.matrix) for x, y in zip(ra, rb))
    far = 0
    for f in range(first, last + 1):
        s.frame_set(f)
        for side in 'LR':
            far = max(far, (rig.pose.bones['Foot.' + side].head - rig.pose.bones['Thigh.' + side].head).length)
    print('WALK', take['name'], 'right %.3f ahead %.3f m per cycle' % (take['left'], take['ahead']), 'leads with',
          leader(take), 'seam', round(seam, 6), 'longest leg stretch', round(far, 3), 'of 0.921', flush=True)
    assert seam < .0002 and far < .915

end = takes[-1]['last']
P.finish(end, takes[0]['first'] + 3, center=(0, 0, 1.0), width=3.4)
for take in takes:
    P.still('Review', take['first'] + 3, take['key'])
if 'movies' in sys.argv:
    P.movie('Review', 1, end, 'full-speed', FPS)
    for cam in ['Review', 'Side', 'Front']:
        P.movie(cam, 1, end, cam.lower(), 15)
