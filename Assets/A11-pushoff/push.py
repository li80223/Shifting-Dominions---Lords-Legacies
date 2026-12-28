"""A11/A14. Push off from the hold, 0.8 s, both men. Run in Blender 4.5 (see sheet.md).

A drives, B is driven. The hold opens on the A10 seam, both free hands let go of the other's sword wrist (B's first, then A's),
A steps through two paces and ends in the guard, B is shoved back two paces and ends in the guard. From frame 16 on, A's clip
makes no reference to B and B's none to A, so either can be played without the other. Travel is on the Travel bone.
Numbers: Combat/DESIGN.md section 14 (held for 0.8 s the push takes him off; both are free, he staggers); the stagger itself is the game's.
"""
from pathlib import Path
import sys
here = Path(__file__).resolve().parent
sys.path.insert(0, str(here.parent / 'A12-throw'))
sys.dont_write_bytecode = True
from duo import Duo, V, ease, ramp, bell, sin, pi, lerp, FREE_HAND, rot

FPS, N = 30, 24                      # 0.8 s
PUSH_A, PUSH_B = .30, .55           # metres each man travels
D = Duo(here, 'A11-pushoff', FPS)
P, s = D.P, D.scene
A, B = D.rigs
for f, t in [(1, 'hold seam'), (3, 'B lets go'), (9, 'A lets go'), (15, 'B off balance'), (25, 'both guard')]:
    D.P.mark(f, t)


def swing(u, a, b_, d, lift=.07):
    g = d * ease(ramp(u, a, b_))
    air = lift * sin(pi * max(0, min(1, (u - a) / (b_ - a)))) ** 2
    return g, air


def sword_at(i, ready, shift):
    """The sword hand between its place in the hold and in the guard, moved with the shoulder by `shift`."""
    rest = D.rigs[i].data.bones['Grip.R'].head_local
    hold = P.neutral[i]['Grip.R'][0] + rest
    q = P.neutral[i]['Grip.R'][1].slerp(rot(31, -18, 5), ready)
    return hold.lerp(V((-.30, -.397, 1.18)), ready) + V(shift), q


RELEASE_B, RELEASE_A = (.06, .26), (.36, .62)
for k in range(N + 1):
    f, u = 1 + k, k / N
    # ---- A: leans in, steps lead boot then rear boot, back to the guard
    ta = PUSH_A * ease(ramp(u, .04, .55))
    gl, al = swing(u, .06, .40, PUSH_A)
    gr, ar = swing(u, .36, .70, PUSH_A)
    push = bell(u, .04, .34, .85)
    D.man(0, f, ready=ramp(u, .25, 1), hips=(0, -.06 * push, -.03 * push), hips_rot=(4 * push, 0, 0), chest=(16 * push, 0, 0),
          head=(-9 * push, 0, 0), travel=(0, -ta), sword=sword_at(0, ramp(u, .25, 1), (0, -.07 * push, -.02 * push)),
          feet={'L': (0, -gl, al, 0), 'R': (0, -gr, ar, 0)})
    # ---- B: rocks back, rear boot then lead boot, back to the guard
    tb = PUSH_B * ease(ramp(u, .16, .78))
    sink = bell(u, .08, .38, .92)
    rl, bl = swing(u, .42, .78, PUSH_B)
    rr, br = swing(u, .15, .50, PUSH_B)
    D.man(1, f, ready=ramp(u, .3, 1), hips=(0, .07 * sink, -.04 * sink), hips_rot=(-8 * sink, 0, 0), chest=(-18 * sink, 0, 0),
          head=(-8 * sink, 0, 0), travel=(0, -tb), sword=sword_at(1, ramp(u, .3, 1), (0, .12 * sink, -.03 * sink)),
          feet={'L': (0, -rl, bl, 0), 'R': (0, -rr, br, 0)})
    s.frame_set(f)
    D.bind(0, f, 1 - ramp(u, *RELEASE_A), V((.225, -.31, 1.22)))
    D.bind(1, f, 1 - ramp(u, *RELEASE_B),
           V((.50, -.30, 1.30)).lerp(FREE_HAND, ramp(u, .3, .8)))
    s.frame_set(f)

end = 1 + N
seam = max(abs(x - y) for x, y in zip(D.snapshot(1), [x for r in range(2) for p in D.rigs[r].pose.bones
                                                        for row in D.P.matrix[r][p.name] for x in row]))
print('SEAM start against the A10 hold', seam, flush=True)
assert seam < .0002


def planted(f, i, side):
    u = (f - 1) / N
    wins = {(0, 'L'): (.06, .40), (0, 'R'): (.36, .70), (1, 'L'): (.42, .78), (1, 'R'): (.15, .50)}
    a, b_ = wins[i, side]
    return not (a < u < b_)


gap, angle = D.check(1, end, planted)
print('PUSH max IK gap', gap, 'max step', angle, flush=True)
assert gap < .001 and angle < .45, (gap, angle)
# After the hands let go the two clips don't touch.
for f in range(1 + round(N * .62), end + 1):
    s.frame_set(f)
    for i in (0, 1):
        o = D.rigs[1 - i].pose.bones
        hand = D.rigs[i].pose.bones['Grip.L'].head
        assert (hand - o['Grip.R'].head).length > .3, (f, i)
print('PUSH clear of each other from frame', 1 + round(N * .62))
dist = [(D.rigs[0].pose.bones['Hips'].head - D.rigs[1].pose.bones['Hips'].head).length for f in [end] if s.frame_set(f) is None]
print('PUSH hips apart at the end', dist[0])
P.finish(end, 8, center=(0, -.15, 1.0), width=4.6)
for f, name in [(1, 'start'), (6, 'drive'), (10, 'release'), (16, 'off-balance'), (end, 'end')]:
    P.still('Review', f, name)
P.still('Side', 10, 'side')
if 'movies' in sys.argv:
    P.movie('Review', 1, end, 'full-speed', FPS)
    for cam in ['Review', 'Side', 'Front']:
        P.movie(cam, 1, end, cam.lower(), 15)
