"""A16 · Short-blade / dagger targeted stabs in a hold (chest, belly, throat, armpit, waist/groin, alternating).

Starts and ends on the approved A10 seam (1.20 m spacing, A on +Y facing -Y, B on -Y facing +Y).
Replaces A's long sword proxy with a 0.35 m rondel/dagger-length short blade for readability of close-quarter gap targeting.
Uses ground-up Ringen momentum: hips drop & drive FIRST, chest surges SECOND, elbow/point punches LAST (cubic whip),
plus localized B recoil matching the struck zone (arch back for chest, crunch/fold for belly & waist, snap back for throat,
twist away for armpit).
"""
import sys
from pathlib import Path
here = Path(__file__).resolve().parent
sys.path.insert(0, str(here.parent / 'A9-grab'))
sys.dont_write_bytecode = True
from pair import Pair, V, rot, ease, ramp, bell, b

FPS = 30
P = Pair(here, 'A16-gap-stabs', FPS)
s = P.scene
A, B = P.rigs

# Hide A's long sword proxy and mount a clean 0.35 m short blade / rondel dagger proxy
for o in list(s.objects):
    if o.parent == A and o.parent_bone == 'Grip.R' and (
        o.name.startswith(('Hilt', 'Crossguard', 'Blade')) or
        (o.name.startswith('Joint') and max(o.dimensions) < .075)
    ):
        o.hide_render = o.hide_viewport = True

dagger_parts = [
    ('Grip', 0.00, 0.018, 0.14, 'Leather'),
    ('Pommel', -0.075, 0.028, 0.022, 'Brass'),
    ('Guard', 0.075, 0.036, 0.018, 'Brass'),
    ('Blade', 0.245, 0.015, 0.33, 'Steel'),
]
for name, z, r, h, mat in dagger_parts:
    b.ops.mesh.primitive_cylinder_add(vertices=8, radius=r, depth=h)
    o = b.context.object
    o.name = 'Dagger ' + name
    o.parent = A
    o.parent_type = 'BONE'
    o.parent_bone = 'Grip.R'
    o.location = (0, -.13, z)
    o.data.materials.append(b.data.materials[mat])
    mod = o.modifiers.new('Edges', 'BEVEL')
    mod.width = .003
    mod.segments = 2

DAGGER_LEN = 0.41  # grip center (0) to tip (0.245 + 0.165)


def unit(v):
    return V(v).normalized()


def axisq(v):
    return V((0, 0, 1)).rotation_difference(unit(v))


def clamp01(t):
    return max(0.0, min(1.0, t))


def whip_in(t):
    t = clamp01(t)
    return t * t * (0.35 + 0.65 * t)


def snap_out(t):
    t = clamp01(t)
    return 1.0 - (1.0 - t) ** 3


def phase(u, a, b_, fn=ease):
    if u <= a:
        return 0.0
    if u >= b_:
        return 1.0
    return fn((u - a) / (b_ - a))


# Target points on B (world coordinates evaluated at A10 frame 1)
b_chest = P.matrix[1]['Chest'] @ V((0.0, -0.10, 0.28))
b_belly = P.matrix[1]['Chest'] @ V((0.0, -0.09, 0.06))
b_throat = P.matrix[1]['Head'] @ V((0.0, -0.08, 0.02))
b_armpit = P.matrix[1]['Chest'] @ V((-0.18, -0.06, 0.28))
b_waist = P.matrix[1]['Hips'] @ V((-0.06, -0.09, -0.04))

origin = V((0, .6, 0))
ready = P.matrix[0]['Grip.R'].translation
base = P.neutral[0]['Grip.R'][1]


def stab_pose(kind, target_pt, wind_hand, dir_hint, f, u, return_end=True, start_hand=None, start_q=None):
    """Single snappy dagger stab into target_pt with zone-specific recoil on B."""
    t_wind = 0.30
    t_hit = 0.56
    t_hold = 0.64
    t_end = 1.0

    h0 = ready if start_hand is None else start_hand
    q0 = base if start_q is None else start_q

    w_hip = phase(u, 0.0, t_wind - 0.05, ease)
    d_hip = phase(u, t_wind - 0.04, t_hit - 0.02, whip_in)
    w_chest = phase(u, 0.02, t_wind, ease)
    d_chest = phase(u, t_wind - 0.01, t_hit, whip_in)
    w_arm = phase(u, 0.03, t_wind, ease)
    d_arm = phase(u, t_wind, t_hit, whip_in)
    pull = phase(u, t_hold, t_end, ease) if return_end else 0.0
    env = 1.0 - pull

    thrust_dir = unit(dir_hint)
    # Position the hand so the dagger tip reaches just at/into the target gap surface
    impact_hand = target_pt - thrust_dir * (DAGGER_LEN - 0.04)
    q_wind = axisq(thrust_dir)
    q_hit = axisq(thrust_dir)

    if u <= t_wind:
        pos = h0.lerp(V(wind_hand), w_arm)
        q = q0.slerp(q_wind, w_arm)
    elif u <= t_hit:
        pos = V(wind_hand).lerp(impact_hand, d_arm)
        q = q_wind.slerp(q_hit, d_arm)
    elif u <= t_hold:
        pos = impact_hand.lerp(impact_hand + thrust_dir * 0.025, phase(u, t_hit, t_hold, snap_out))
        q = q_hit
    else:
        pos = (impact_hand + thrust_dir * 0.025).lerp(ready, pull)
        q = q_hit.slerp(base, pull)

    # Fixed A10 feet (zero travel in hold)
    for i in (0, 1):
        P.put(i, 'Travel', f)
        for foot in ('Foot.L', 'Foot.R'):
            P.put(i, foot, f)

    # ---- A: ground-up driving surge ----
    low = kind in ('belly', 'waist')
    high = kind in ('throat', 'armpit')
    hip_drop = (-0.065 if low else -0.028 if high else -0.040) * (w_hip * 0.6 + d_hip * 0.8) * env
    hip_fwd = -0.055 * d_hip * env
    hip_twist = (-8.0 * w_hip + 16.0 * d_hip) * env
    hip_pos, hip_q = P.neutral[0]['Hips']
    P.put(0, 'Hips', f,
          hip_pos + V(((-0.015 * w_hip + 0.012 * d_hip) * env, hip_fwd, hip_drop)),
          hip_q @ rot((6.0 if low else 3.0) * d_hip * env, 0, hip_twist))

    chest_pitch = (-6.0 * w_chest + (18.0 if low else 10.0 if high else 14.0) * d_chest) * env
    chest_twist = (-10.0 * w_chest + 20.0 * d_chest) * env
    P.put(0, 'Chest', f, None,
          P.neutral[0]['Chest'][1] @ rot(chest_pitch, 0, chest_twist))
    P.put(0, 'Head', f, None,
          P.neutral[0]['Head'][1] @ rot(-chest_pitch * 0.65, 0, -(hip_twist + chest_twist) * 0.55))

    # Keep hand safely within A's shoulder reach (~0.56 m from shoulder on current frame)
    s.frame_set(f)
    pos = V(pos)
    sh = A.pose.bones['Arm.R'].head
    delta = pos - sh
    if delta.length > 0.56:
        pos = sh + delta.normalized() * 0.56
    P.put(0, 'Grip.R', f, pos - origin - A.data.bones['Grip.R'].head_local, q)

    # ---- B: zone-specific 2-frame recoil ----
    snap = phase(u, t_hit, t_hit + 0.12, snap_out)
    drag = (1.0 - phase(u, t_hit + 0.14, 1.0, ease)) if return_end else 1.0
    r = snap * drag
    bh, bqh = P.neutral[1]['Hips']

    if kind == 'belly':
        # Classic gut-stab crunch: hips kick back, torso folds forward sharply, head dips
        P.put(1, 'Hips', f, bh + V((0, 0.055 * r, -0.055 * r)), bqh @ rot(8 * r, 0, -6 * r))
        P.put(1, 'Chest', f, None, P.neutral[1]['Chest'][1] @ rot(24 * r, 4 * r, -8 * r))
        P.put(1, 'Head', f, None, P.neutral[1]['Head'][1] @ rot(10 * r, 0, 4 * r))
    elif kind == 'waist':
        # Low fauld/groin gap: hips kick back and twist away
        P.put(1, 'Hips', f, bh + V((0.03 * r, 0.060 * r, -0.065 * r)), bqh @ rot(10 * r, -8 * r, -14 * r))
        P.put(1, 'Chest', f, None, P.neutral[1]['Chest'][1] @ rot(20 * r, 6 * r, -10 * r))
        P.put(1, 'Head', f, None, P.neutral[1]['Head'][1] @ rot(8 * r, 0, 6 * r))
    elif kind == 'throat':
        # Chin/gorget gap: head violently snaps straight back & shoulders flare
        P.put(1, 'Hips', f, bh + V((0, 0.048 * r, -0.025 * r)), bqh @ rot(-6 * r, 0, 4 * r))
        P.put(1, 'Chest', f, None, P.neutral[1]['Chest'][1] @ rot(-18 * r, 0, 6 * r))
        P.put(1, 'Head', f, None, P.neutral[1]['Head'][1] @ rot(-30 * r, 4 * r, 10 * r))
    elif kind == 'armpit':
        # High shoulder void: B twists away from the pinned right arm
        P.put(1, 'Hips', f, bh + V((0.035 * r, 0.035 * r, -0.030 * r)), bqh @ rot(-4 * r, -6 * r, 14 * r))
        P.put(1, 'Chest', f, None, P.neutral[1]['Chest'][1] @ rot(-10 * r, -8 * r, 20 * r))
        P.put(1, 'Head', f, None, P.neutral[1]['Head'][1] @ rot(-10 * r, -6 * r, 14 * r))
    else:
        # Chest / sternum: arched chest blow-back
        P.put(1, 'Hips', f, bh + V((0, 0.055 * r, -0.038 * r)), bqh @ rot(-6 * r, 0, 6 * r))
        P.put(1, 'Chest', f, None, P.neutral[1]['Chest'][1] @ rot(-18 * r, 0, 8 * r))
        P.put(1, 'Head', f, None, P.neutral[1]['Head'][1] @ rot(-14 * r, 0, 8 * r))

    release = ramp(u, 0.0, 0.22) * (1.0 - ramp(u, 0.72, 1.0)) if return_end else ramp(u, 0.0, 0.22)
    P.mix(1, 'Grip.R', f, release, (-.34, -.52, 1.12), rot(8, -58, 10))
    s.frame_set(f)
    P.bind(0, f)
    P.bind(1, f, 1.0 - release, (.34, -.34, 1.12), P.neutral[1]['Grip.L'][1] @ rot(3, 20, 52))
    return pos, q


# (stem, kind, total_frames, target_pt, wind_hand, dir_hint)
single_takes = [
    ('chest',  'chest',  12, b_chest,  (-.44, .34, 1.08), (.30, -.92, .24)),
    ('belly',  'belly',  12, b_belly,  (-.42, .32, 0.88), (.30, -.93, .22)),
    ('throat', 'throat', 12, b_throat, (-.46, .30, 1.16), (.34, -.82, .46)),
    ('armpit', 'armpit', 14, b_armpit, (-.50, .28, 1.06), (.16, -.90, .40)),
    ('waist',  'waist',  12, b_waist,  (-.42, .32, 0.78), (.26, -.94, .22)),
]


def check_take(name, start, contact, end, target_pt):
    gap, angle, seam = P.check(start, end, [start, end])
    prev = None
    peak = 0.0
    peak_f = start
    min_tip = 99.0
    min_f = start
    hands = []
    for f in range(start, end + 1):
        s.frame_set(f)
        loc = A.pose.bones['Grip.R'].matrix
        tip = loc @ V((0, 0, DAGGER_LEN))
        d = (tip - target_pt).length
        if d < min_tip:
            min_tip, min_f = d, f
        if prev is not None:
            sp = (tip - prev).length * FPS
            if sp > peak:
                peak, peak_f = sp, f
        prev = tip
        arm = B.pose.bones['Forearm.R']
        dst = arm.tail - (arm.tail - arm.head).normalized() * .066
        hands.append(abs((A.pose.bones['Grip.L'].head - dst).length - .101))
    print('GAPSTAB %-8s hit@f%02d (tip_err %.3f m) peak=%.2f m/s @f%02d ik=%.6f seam=%.2e wrist=%.6f' % (
        name, min_f, min_tip, peak, peak_f, gap, seam, max(hands)), flush=True)
    assert gap < .002 and seam < .0002 and max(hands) < .0002, (name, gap, seam, max(hands))


start = 1
spans = []
for name, kind, n, target_pt, wind_hand, dir_hint in single_takes:
    contact = start + round(n * 0.56)
    end = start + n
    spans.append((name, start, contact, end))
    for f, lbl in [(start, 'A10'), (contact, 'contact'), (end, 'A10')]:
        P.mark(f, name + ' | ' + lbl)
    for f in range(start, end + 1):
        u = (f - start) / n
        stab_pose(kind, target_pt, wind_hand, dir_hint, f, u)
    check_take(name, start, contact, end, target_pt)
    start = end + 10

# Alternating combo: rapid belly -> throat double-stab (22 frames, 0.733 s)
alt_start = start
alt_mid = alt_start + 10
alt_end = alt_start + 22
spans.append(('alt', alt_start, alt_start + 6, alt_end))
P.mark(alt_start, 'alt | A10')
P.mark(alt_start + 6, 'alt | belly hit')
P.mark(alt_mid + 7, 'alt | throat hit')
P.mark(alt_end, 'alt | A10')
last_pos, last_q = ready, base
for f in range(alt_start, alt_mid + 1):
    u = (f - alt_start) / (alt_mid - alt_start)
    last_pos, last_q = stab_pose('belly', b_belly, (-.42, .32, 0.88), (.30, -.93, .22), f, u, return_end=False)
for f in range(alt_mid + 1, alt_end + 1):
    u = (f - alt_mid) / (alt_end - alt_mid)
    stab_pose('throat', b_throat, (-.42, .44, 1.18), (.34, -.82, .46), f, u,
              return_end=True, start_hand=last_pos, start_q=last_q)
gap_alt, ang_alt, seam_alt = P.check(alt_start, alt_end, [alt_start, alt_end])
print('GAPSTAB %-8s frames %d-%d ik=%.6f seam=%.2e' % ('alt', alt_start, alt_end, gap_alt, seam_alt), flush=True)
assert gap_alt < .002 and seam_alt < .0002

for title, off in [('Side', (-5.5, -.1, .55)), ('Front', (-3.0, -5.5, 2.0)), ('Review', (-5.5, 2.2, 1.55))]:
    cam = s.objects[title]
    cam.location = V((0, 0, 1.12)) + V(off)
    cam.rotation_euler = (-V(off)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.ortho_scale = 3.65

P.finish(alt_end, spans[0][2], width=None)
for name, first, contact, last in spans:
    P.still('Review', contact, name)
if 'movies' in sys.argv:
    P.movie('Review', 1, alt_end, 'full-speed', FPS)
    for cam in ['Review', 'Side', 'Front']:
        P.movie(cam, 1, alt_end, cam.lower(), 15)
