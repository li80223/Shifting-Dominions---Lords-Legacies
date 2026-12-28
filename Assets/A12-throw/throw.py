"""A12. Throw from the hold (0.40 s until decided), plus failed throw (0.60 s recovery). Run in Blender 4.5 (see sheet.md).

Both takes share the exact same first 0.40 s (frames 1-13 at 30 fps) starting on the A10 hold seam (1.20 m spacing, A on +Y facing -Y, B on -Y facing +Y).
- Take 1 (`ovh_throw_a` / `ovh_throw_b`): frames 1-13 (0.40 s). A steps in/twists and launches B backward off his feet; B is released on frame 13 losing his balance (game fall takes over).
- Take 2 (`ovh_throw_fail_a` / `ovh_throw_fail_b`): frames 25-55. Frames 25-37 repeat frames 1-13 identically; frames 37-55 (0.60 s) show A overcommitted and recovering back to guard while B breaks free to guard.

Numbers: Combat/DESIGN.md section 14 & ASSETS.md section 2 (0.40 s throw attempt, 0.60 s throw_fail open recovery, no extra travel during throw attempt; about a step apart on fail).
"""
from pathlib import Path
import sys
here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
sys.dont_write_bytecode = True
from duo import Duo, V, ease, ramp, bell, sin, pi, FREE_HAND, rot

FPS = 30
THROW_N = round(FPS * 0.40)        # 12 intervals, 13 frames (0.40 s)
FAIL_N = round(FPS * 0.60)         # 18 intervals, 19 frames (0.60 s)
GAP = 11                           # review pause between takes

D = Duo(here, 'A12-throw', FPS)
P, s = D.P, D.scene
A, B = D.rigs

t1_start, t1_end = 1, 1 + THROW_N
t2_start = t1_end + GAP + 1
t2_decide = t2_start + THROW_N
t2_end = t2_decide + FAIL_N

for f, title in [
    (t1_start, 'Throw | A10 seam'),
    (t1_start + 5, 'Throw | load & twist'),
    (t1_end, 'Throw | release / decided'),
    (t2_start, 'Fail take | A10 seam'),
    (t2_decide, 'Fail | grip breaks'),
    (t2_decide + 6, 'Fail | A overcommitted'),
    (t2_end, 'Fail | both guard'),
]:
    D.P.mark(f, title)


def sword_at(i, ready, shift=(0, 0, 0), extra_rot=(0, 0, 0)):
    rest = D.rigs[i].data.bones['Grip.R'].head_local
    hold = P.neutral[i]['Grip.R'][0] + rest
    q = P.neutral[i]['Grip.R'][1].slerp(rot(31, -18, 5), ready) @ rot(*extra_rot)
    return hold.lerp(V((-.30, -.397, 1.18)), ready) + V(shift), q


def swing(u, a, b_, d, lift=.06):
    if u <= a:
        return 0.0, 0.0
    if u >= b_:
        return d, 0.0
    t = (u - a) / (b_ - a)
    return d * ease(t), lift * sin(pi * t) ** 2


def pose_throw(f, u):
    """Shared first 0.40 s: A drops hips, twists, wrenches B's wrist down and drives him off his feet."""
    load = bell(u, 0.0, 0.42, 0.90)
    drive = ease(ramp(u, 0.25, 1.0))
    # A: stays grounded on his slot (no travel during the attempt), drops low then explodes upward & twists
    D.man(0, f,
          ready=0.0,
          hips=(0.02 * load, -0.02 * drive, -0.09 * load + 0.02 * drive),
          hips_rot=(6 * load, 0, -12 * load + 18 * drive),
          chest=(10 * load + 6 * drive, -5 * load, -14 * load + 22 * drive),
          head=(-8 * load, 0, 10 * load - 14 * drive),
          sword=sword_at(0, 0.0, (-0.05 * load + 0.03 * drive, 0.04 * load - 0.03 * drive, -0.05 * load + 0.06 * drive),
                         (6 * drive, -8 * load, 14 * drive)),
          travel=(0, 0),
          feet={'L': (0, 0, 0, 0), 'R': (0, 0, 0, 0)})
    # B: pulled forward/down then tilted backward losing his feet by u=1.0
    fall = ease(ramp(u, 0.45, 1.0))
    rl, bl = swing(u, 0.55, 1.0, 0.0, lift=0.09)
    D.man(1, f,
          ready=0.0,
          hips=(-0.02 * load, 0.02 * load - 0.02 * fall, -0.05 * load - 0.06 * fall),
          hips_rot=(-12 * fall, 5 * fall, 8 * load - 10 * drive),
          chest=(8 * load - 16 * fall, 6 * fall, 10 * load - 12 * drive),
          head=(-8 * load + 12 * fall, 0, -8 * load + 10 * drive),
          sword=sword_at(1, 0.0, (0.02 * load + 0.04 * fall, -0.02 * load + 0.16 * fall, -0.03 * load - 0.08 * fall),
                         (-8 * fall, 12 * fall, 0)),
          travel=(0, 0),
          feet={'L': (0, 0, bl, 0), 'R': (0, 0, 0, 0)})
    s.frame_set(f)
    # Keep A's left hand on B's weapon wrist until right before release
    grip_a = 1.0 - ramp(u, 0.55, 1.0)
    grip_b = 1.0 - ramp(u, 0.40, 0.78)
    D.bind(0, f, grip_a, V((0.30, -0.38, 1.16)))
    D.bind(1, f, grip_b, V((0.36, -0.34, 1.20)))
    s.frame_set(f)


def pose_fail_recovery(f, v):
    """0.60 s recovery after the throw fails at v=0. They separate by a step while A stays open and recovers."""
    END_A, END_B = 0.20, 0.35
    sep_a = END_A * ease(ramp(v, 0.0, 0.65))      # A stumbles slightly back (+Y in world)
    sep_b = END_B * ease(ramp(v, 0.0, 0.65))      # B breaks free back (-Y in world)
    stumble = bell(v, 0.0, 0.25, 0.90)
    to_guard = ease(ramp(v, 0.20, 1.0))

    # A: overreaches, catches balance with a short step back, recovers to guard
    gl_a, al_a = swing(v, 0.0, 0.38, END_A, lift=0.06)
    gr_a, ar_a = swing(v, 0.34, 0.72, END_A, lift=0.05)
    D.man(0, f,
          ready=to_guard,
          hips=(0.0, -0.02 * (1 - to_guard) - 0.02 * stumble, 0.02 * (1 - to_guard) - 0.03 * stumble),
          hips_rot=(4 * stumble, 0, 6 * (1 - to_guard)),
          chest=(6 * (1 - to_guard) + 6 * stumble, 0, 8 * (1 - to_guard)),
          head=(-4 * stumble, 0, -4 * (1 - to_guard)),
          sword=sword_at(0, to_guard, (0.03 * (1 - to_guard), -0.03 * (1 - to_guard) - 0.02 * stumble, 0.01 * (1 - to_guard)),
                         (6 * (1 - to_guard), 0, 14 * (1 - to_guard))),
          travel=(0, sep_a),
          feet={'L': (0, gl_a, al_a, 0), 'R': (0, gr_a, ar_a, 0)})

    # B: breaks free backward a step and settles into guard
    rl_b, bl_b = swing(v, 0.28, 0.68, END_B, lift=0.06)
    rr_b, br_b = swing(v, 0.0, 0.38, END_B, lift=0.07)
    D.man(1, f,
          ready=to_guard,
          hips=(0.0, -0.02 * (1 - to_guard) + 0.03 * stumble, -0.11 * (1 - to_guard)),
          hips_rot=(-12 * (1 - to_guard), 5 * (1 - to_guard), -2 * (1 - to_guard)),
          chest=(-8 * (1 - to_guard), 6 * (1 - to_guard), -2 * (1 - to_guard)),
          head=(4 * (1 - to_guard), 0, 2 * (1 - to_guard)),
          sword=sword_at(1, to_guard, (0.04 * (1 - to_guard), 0.14 * (1 - to_guard), -0.07 * (1 - to_guard)),
                         (-8 * (1 - to_guard), 12 * (1 - to_guard), 0)),
          travel=(0, -sep_b),
          feet={'L': (0, -rl_b, bl_b, 0), 'R': (0, -rr_b, br_b, 0)})
    s.frame_set(f)
    back = ease(ramp(v, 0.0, 0.70))
    D.free_hand(0, f, V((0.30, -0.38, 1.16)).lerp(FREE_HAND, back),
                (P.neutral[0]['Grip.L'][1] @ rot(15, 0, -61)))
    D.free_hand(1, f, V((0.36, -0.34, 1.20)).lerp(FREE_HAND, back),
                (P.neutral[1]['Grip.L'][1] @ rot(15, 0, -61)))
    s.frame_set(f)


for k in range(THROW_N + 1):
    pose_throw(t1_start + k, k / THROW_N)

for k in range(THROW_N + 1):
    pose_throw(t2_start + k, k / THROW_N)

for k in range(1, FAIL_N + 1):
    pose_fail_recovery(t2_decide + k, k / FAIL_N)

# Verify start seam against A10 hold
seam_a10 = max(abs(x - y) for x, y in zip(
    D.snapshot(t1_start),
    [x for r in range(2) for p in D.rigs[r].pose.bones for row in D.P.matrix[r][p.name] for x in row]
))
print('SEAM start vs A10 hold', seam_a10, flush=True)
assert seam_a10 < .0002

# Verify throw_fail shares the exact same first 0.40 s
shared_err = max(
    max(abs(a - b) for a, b in zip(D.snapshot(t1_start + k), D.snapshot(t2_start + k)))
    for k in range(THROW_N + 1)
)
print('SEAM throw vs fail first 0.40 s', shared_err, flush=True)
assert shared_err < .0001


def planted_t1(f, i, side):
    u = (f - t1_start) / THROW_N
    return not (i == 1 and side == 'L' and u > 0.55)


def planted_t2(f, i, side):
    if f <= t2_decide:
        u = (f - t2_start) / THROW_N
        return not (i == 1 and side == 'L' and u > 0.55)
    v = (f - t2_decide) / FAIL_N
    wins = {(0, 'L'): (0.0, 0.38), (0, 'R'): (0.34, 0.72), (1, 'L'): (0.28, 0.68), (1, 'R'): (0.0, 0.38)}
    a, b_ = wins[i, side]
    return not (a < v < b_)


gap1, ang1 = D.check(t1_start, t1_end, planted_t1)
gap2, ang2 = D.check(t2_start, t2_end, planted_t2)
print('THROW max IK', gap1, 'max step', ang1, flush=True)
print('FAIL  max IK', gap2, 'max step', ang2, flush=True)
assert gap1 < .002 and ang1 < .70, (gap1, ang1)
assert gap2 < .002 and ang2 < .70, (gap2, ang2)

P.finish(t2_end, t1_end, center=(0, -0.05, 1.0), width=4.4)
for f, name in [(t1_start, 'start'), (t1_start + 5, 'load'), (t1_end, 'release'),
                (t2_decide + 6, 'fail-open'), (t2_end, 'fail-end')]:
    P.still('Review', f, name)
P.still('Side', t1_end, 'side-release')
P.still('Side', t2_decide + 6, 'side-fail')
if 'movies' in sys.argv:
    P.movie('Review', 1, t2_end, 'full-speed', FPS)
    for cam in ['Review', 'Side', 'Front']:
        P.movie(cam, 1, t2_end, cam.lower(), 15)
