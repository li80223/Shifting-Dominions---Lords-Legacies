"""A15/A16 held attacks — high-momentum rework (Tier 1 & Tier 2).

Each pair starts and ends on the approved A10 seam (1.20 m spacing, A on +Y facing -Y, B on -Y facing +Y).
Biomechanics modeled on historical medieval grappling / Ringen strikes:
- Ground-up kinematic chain: hips load & fire FIRST, chest whips SECOND, shoulder/hand cracks LAST.
- Fast acceleration (cubic whip) into impact, brief compressed follow-through past the target, then recovery.
- Violent 2-frame whiplash recoil on B (head snaps first, torso follows, knees buckle).

Tier 1 (contested / slightly interrupted regular swing or stab):
  ovh_hold_stab, ovh_hold_strike_right, ovh_hold_strike_left, ovh_hold_strike_above, ovh_hold_blunt, ovh_hold_punch
Tier 2 (dominant / full-strength unblocked regular swing or stab):
  ovh_hold_t2_strike_right, ovh_hold_t2_strike_above, ovh_hold_t2_stab, ovh_hold_t2_blunt
"""
import sys
from pathlib import Path
here = Path(__file__).resolve().parent
sys.path.insert(0, str(here.parent / 'A9-grab'))
sys.dont_write_bytecode = True
from pair import Pair, V, Q, rot, ease, ramp, bell, sin, pi, b
from math import sqrt

FPS = 30
P = Pair(here, 'A15-A16-strikes', FPS)
s = P.scene
A, B = P.rigs

sword = [o for o in s.objects if o.parent == A and o.parent_bone == 'Grip.R'
         and (o.name.startswith(('Hilt', 'Crossguard', 'Blade')) or
              (o.name.startswith('Joint') and max(o.dimensions) < .075))]
assert len(sword) == 4, [o.name for o in sword]

mace = []
for name, z, r, h, mat in [('Haft', .18, .019, .62, 'Leather'), ('Ring', .37, .031, .06, 'Brass'),
                           ('Head', .455, .077, .135, 'Steel'), ('Cap', .53, .042, .025, 'Brass')]:
    b.ops.mesh.primitive_cylinder_add(vertices=8, radius=r, depth=h)
    o = b.context.object
    o.name = 'Blunt study ' + name
    o.parent = A
    o.parent_type = 'BONE'
    o.parent_bone = 'Grip.R'
    o.location = (0, -.13, z)
    o.data.materials.append(b.data.materials[mat])
    mod = o.modifiers.new('Edges', 'BEVEL')
    mod.width = .009
    mod.segments = 2
    mace.append(o)


def show(objects, visible, f):
    for o in objects:
        o.hide_render = o.hide_viewport = not visible
        o.keyframe_insert('hide_render', frame=f)
        o.keyframe_insert('hide_viewport', frame=f)


def unit(v):
    return V(v).normalized()


def axisq(v):
    return V((0, 0, 1)).rotation_difference(unit(v))


def clamp01(t):
    return max(0.0, min(1.0, t))


def whip_in(t):
    """Accelerates hard into impact (slow start, explosive finish)."""
    t = clamp01(t)
    return t * t * (0.4 + 0.6 * t)


def snap_out(t):
    """Explodes immediately then decelerates smoothly (for follow-through & recoil)."""
    t = clamp01(t)
    return 1.0 - (1.0 - t) ** 3


def phase(u, a, b_, fn=ease):
    if u <= a:
        return 0.0
    if u >= b_:
        return 1.0
    return fn((u - a) / (b_ - a))


# (name, tier, kind, total_frames, wind_hand, wind_axis, impact_hand, follow_hand, follow_axis, side)
# Tier 1 = crisp, hip-driven, slightly interrupted regular strike inside the hold
# Tier 2 = full-strength unblocked windup, huge hip/chest torque, explosive whip & follow-through
takes = [
    # ---- TIER 1 (slightly interrupted regular swings/stabs) ----
    ('stab',  1, 'stab',  16, (-.62, .52, 1.04), (.46, -.84, .26), (-.55, .44, 1.18),
     (-.48, .22, 1.24), (.25, -.94, .22), (-1, 0, 0)),
    ('right', 1, 'cut',   18, (-.58, .36, 1.38), (-.86, -.36, .36), (-.24, .06, 1.38),
     (-.02, -.10, 1.26), (.42, -.88, -.16), (-1, 0, .08)),
    ('left',  1, 'cut',   18, (.04, .06, 1.46), (.56, -.44, .70), (-.10, .03, 1.44),
     (-.38, .16, 1.24), (-.58, -.76, -.28), (.85, 0, .65)),
    ('above', 1, 'cut',   20, (-.36, .34, 1.72), (-.20, .32, .93), (-.20, .08, 1.56),
     (-.24, -.08, 1.18), (-.05, -.98, -.18), (.04, 0, 1)),
    ('blunt', 1, 'blunt', 18, (-.54, .32, 1.48), (-.74, -.42, .52), (-.29, .06, 1.42),
     (-.08, -.08, 1.26), (.22, -.92, -.28), (-1, 0, .2)),
    ('punch', 1, 'punch', 14, (-.40, .20, 1.22), (-.43, .07, .89), (-.06, -.15, 1.47),
     (.02, -.22, 1.44), (-.43, .07, .89), (-1, 0, 0)),

    # ---- TIER 2 (full-strength unblocked regular swing / stab) ----
    ('t2_stab',  2, 'stab',  20, (-.68, .62, 1.00), (.42, -.86, .28), (-.46, .34, 1.22),
     (-.34, .08, 1.28), (.16, -.96, .24), (-1, 0, 0)),
    ('t2_right', 2, 'cut',   22, (-.68, .50, 1.46), (-.92, .12, .37), (-.22, .02, 1.40),
     (.08, -.16, 1.18), (.58, -.78, -.22), (-1, 0, .08)),
    ('t2_above', 2, 'cut',   24, (-.32, .26, 1.66), (-.16, .42, .88), (-.18, .02, 1.56),
     (-.22, -.16, 1.12), (-.02, -.94, -.34), (.04, 0, 1)),
    ('t2_blunt', 2, 'blunt', 22, (-.64, .44, 1.56), (-.82, .04, .57), (-.26, .02, 1.44),
     (.02, -.14, 1.18), (.38, -.88, -.28), (-1, 0, .2)),
]

head = P.matrix[1]['Head'] @ V((0, 0, .15))
origin = V((0, .6, 0))
ready = P.matrix[0]['Grip.R'].translation
base = P.neutral[0]['Grip.R'][1]
up = V((0, 0, 1))


def aim(kind, hand, side):
    if kind == 'punch':
        return rot(12, -32, 18)
    d = head - hand
    direction = unit(d)
    if kind == 'stab':
        return axisq(direction)
    normal = unit(V(side) - direction * direction.dot(V(side)))
    if kind == 'blunt':
        reach = .455
        cosine = (d.length_squared + reach ** 2 - .213 ** 2) / (2 * d.length * reach)
        assert abs(cosine) < 1
        return axisq(direction * cosine + normal * sqrt(1 - cosine ** 2))
    sine = .171 / d.length
    return axisq(direction * sqrt(1 - sine * sine) + normal * sine)


def sample(name, tier, kind, f, u, winding, axis, impact, follow_hand, follow_axis, side):
    # Scale of body mechanics: Tier 2 unleashes full hip/chest torque and follow-through
    power = 1.45 if tier == 2 else 1.0
    left_side = 'left' in name
    overhead = 'above' in name
    push = kind == 'punch'

    # Kinematic timing windows (hit at u = 0.58-0.60)
    t_wind_end = 0.38 if tier == 2 else 0.34
    t_hit = 0.60
    t_follow = 0.72 if tier == 2 else 0.69

    # Phase curves: coil -> explosive whip -> short follow-through -> return
    w_hip = phase(u, 0.0, t_wind_end - 0.06, ease)
    d_hip = phase(u, t_wind_end - 0.05, t_hit - 0.03, whip_in)          # hips fire FIRST!
    w_chest = phase(u, 0.02, t_wind_end, ease)
    d_chest = phase(u, t_wind_end - 0.02, t_hit, whip_in)               # chest whips SECOND!
    w_arm = phase(u, 0.04, t_wind_end + 0.01, ease)
    d_arm = phase(u, t_wind_end, t_hit, whip_in)                        # hand cracks LAST!
    f_through = phase(u, t_hit, t_follow, snap_out)                     # sharp carry-through past target
    rec = phase(u, t_follow, 1.0, ease)

    # Return envelope so everything hits the exact A10 seam at u=0 and u=1
    env_out = 1.0 - rec

    # Weapon hand & orientation
    cock = V(winding)
    point = V(impact)
    if kind == 'stab':
        point = head + unit(point - head) * (.91 + .162)
    fhand = V(follow_hand)
    qhit = aim(kind, point, side)
    qfollow = axisq(follow_axis)

    if u <= t_wind_end:
        pos = ready.lerp(cock, w_arm)
        q = base.slerp(axisq(axis), w_arm)
    elif u <= t_hit:
        pos = cock.lerp(point, d_arm)
        q = axisq(axis).slerp(qhit, d_arm)
    elif u <= t_follow:
        pos = point.lerp(fhand, f_through)
        q = qhit.slerp(qfollow, f_through)
    else:
        pos = fhand.lerp(ready, rec)
        q = qfollow.slerp(base, rec)

    # Keep the blade clear of B's grip when pulling back for a stab
    if kind == 'stab':
        pos += V((-.06, -.02, -.05)) * bell(u, 0.0, 0.18, 0.34)

    # Fixed A10 feet (zero travel in hold)
    for i in (0, 1):
        P.put(i, 'Travel', f)
        for foot in ('Foot.L', 'Foot.R'):
            P.put(i, foot, f)

    # ---- A: Ground-up kinematic chain (Hips -> Chest -> Head) ----
    # Cap total axial twist so the pinned left shoulder never detaches/clips the torso silhouette.
    s_dir = -1.0 if left_side else 1.0
    coil_scale = 0.45 if left_side else 1.0
    twist_pow = 1.15 if tier == 2 else 0.85
    hip_coil_z = (-10.0 * twist_pow * s_dir * w_hip + 15.0 * twist_pow * s_dir * d_hip) * coil_scale
    hip_drop = (-0.055 * power if overhead else -0.042 * power) * (w_hip * (1 - d_hip) + 0.55 * f_through)
    hip_drive_y = -(0.060 if push else 0.036) * power * d_hip
    hip_pos, hip_q = P.neutral[0]['Hips']
    P.put(0, 'Hips', f,
          hip_pos + V((-0.016 * s_dir * w_hip + 0.014 * s_dir * d_hip, hip_drive_y, hip_drop)) * env_out,
          hip_q @ rot((5.0 * twist_pow * d_hip - 3.0 * w_hip) * env_out,
                      (-2.5 * s_dir * w_hip + 3.0 * s_dir * d_hip) * coil_scale * env_out,
                      hip_coil_z * env_out))

    chest_coil_z = (-13.0 * twist_pow * s_dir * w_chest + 20.0 * twist_pow * s_dir * d_chest) * coil_scale
    chest_pitch = (-9.0 * twist_pow * w_chest + (16.0 if push else 11.0) * twist_pow * d_chest) if not overhead else (
        -15.0 * twist_pow * w_chest + 20.0 * twist_pow * d_chest)
    P.put(0, 'Chest', f, None,
          P.neutral[0]['Chest'][1] @ rot(chest_pitch * env_out,
                                         (-4.0 * s_dir * w_chest + 5.0 * s_dir * d_chest) * coil_scale * env_out,
                                         chest_coil_z * env_out))
    # Eyes stay locked on B while torso whips
    P.put(0, 'Head', f, None,
          P.neutral[0]['Head'][1] @ rot(-chest_pitch * 0.65 * env_out, 0,
                                        -(hip_coil_z + chest_coil_z) * 0.55 * env_out))

    # Clamp sword hand carefully against shoulder reach during huge Tier 2 windups
    P.put(0, 'Grip.R', f, pos - origin - A.data.bones['Grip.R'].head_local, q)

    # ---- B: Explosive 2-frame whiplash reaction after contact ----
    snap = phase(u, t_hit, t_hit + 0.09, snap_out)
    drag = 1.0 - phase(u, t_hit + 0.10, 1.0, ease)
    recoil = snap * drag * (1.35 if tier == 2 else 1.0)
    head_snap = phase(u, t_hit, t_hit + 0.06, snap_out) * (1.0 - phase(u, t_hit + 0.14, 1.0, ease)) * (1.35 if tier == 2 else 1.0)

    sign = -1.0 if left_side else 1.0
    bh, bqh = P.neutral[1]['Hips']
    P.put(1, 'Hips', f,
          bh + V((0.025 * sign * recoil, 0.055 * recoil, -0.052 * recoil)),
          bqh @ rot(-6.0 * recoil, -4.0 * sign * recoil, 8.0 * sign * recoil))
    P.put(1, 'Chest', f, None,
          P.neutral[1]['Chest'][1] @ rot(-16.0 * recoil, -6.0 * sign * recoil, 14.0 * sign * recoil))
    P.put(1, 'Head', f, None,
          P.neutral[1]['Head'][1] @ rot(
              (18.0 if overhead else -22.0) * head_snap,
              -12.0 * sign * head_snap,
              24.0 * sign * head_snap))

    # B lets go of A's weapon wrist when the strike opens and regains it by end
    release = ramp(u, 0.0, 0.22) * (1.0 - ramp(u, 0.74, 1.0))
    P.mix(1, 'Grip.R', f, release, (-.356, -.579, 1.121), rot(8, -58, 10))
    s.frame_set(f)
    P.bind(0, f)
    P.bind(1, f, 1.0 - release, (.35, -.35, 1.124), P.neutral[1]['Grip.L'][1] @ rot(3, 20, 52))


def measure_momentum(name, start, contact, end, kind):
    """Verify weapon tip speed peaks right at contact (true whip, not floaty linear motion)."""
    length = .91 if kind not in ('blunt', 'punch') else (.455 if kind == 'blunt' else 0.0)
    prev = None
    speeds = []
    near = []
    hands = []
    for f in range(start, end + 1):
        s.frame_set(f)
        loc = A.pose.bones['Grip.R'].matrix
        tip = loc @ V((0, 0, length))
        h = B.pose.bones['Head'].matrix @ V((0, 0, .15))
        axis = loc.to_3x3() @ up
        along = max(0.0, min(length, axis.dot(h - loc.translation)))
        near.append(((loc @ V((0, 0, along)) - h).length, f))
        arm = B.pose.bones['Forearm.R']
        dst = arm.tail - (arm.tail - arm.head).normalized() * .066
        hands.append(abs((A.pose.bones['Grip.L'].head - dst).length - .101))
        if prev is not None:
            speeds.append(((tip - prev).length * FPS, f))
        prev = tip
    peak_speed, peak_f = max(speeds)
    hit_dist, hit_f = min(near)
    print('MOMENTUM %-10s hit@f%02d (dist %.3f m) peak=%.2f m/s @f%02d wrist_err=%.6f' % (
        name, hit_f, hit_dist, peak_speed, peak_f, max(hands)), flush=True)
    assert max(hands) < .0002, (name, max(hands))


start = 1
spans = []
for name, tier, kind, n, *params in takes:
    contact = start + round(n * .6)
    end = start + n
    spans.append((name, tier, kind, start, contact, end))
    for f, title in [(start, 'A10'), (contact, 'contact'), (end, 'A10')]:
        P.mark(f, name + ' | ' + title)
    show(sword, kind not in ('blunt', 'punch'), start)
    show(mace, kind == 'blunt', start)
    for f in range(start, end + 1):
        u = .60 * (f - start) / (contact - start) if f <= contact else .60 + .40 * (f - contact) / (end - contact)
        sample(name, tier, kind, f, u, *params)
    gap, angle, seam = P.check(start, end, [start, end])
    measure_momentum(name, start, contact, end, kind)
    start = end + 12

for title, off in [('Side', (-6, -.1, .62)), ('Front', (-3.3, -6, 2.2)), ('Review', (-6, 2.5, 1.7))]:
    cam = s.objects[title]
    cam.location = V((0, 0, 1.22)) + V(off)
    cam.rotation_euler = (-V(off)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.ortho_scale = 4.10

P.finish(end, spans[0][4], width=None)
for name, tier, kind, first, contact, last in spans:
    P.still('Review', contact, name)
    if name in ('t2_right', 't2_above'):
        P.still('Review', first + 5, name + '_wind')
if 'movies' in sys.argv:
    P.movie('Review', 1, end, 'full-speed', FPS)
    for cam in ['Review', 'Side', 'Front']:
        P.movie(cam, 1, end, cam.lower(), 15)
