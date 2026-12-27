# Fits the A10 hold (Assets/A10-hold, our own practice rig) to the skeleton that comes with the Modding Kit, for import in the kit's editor.
#   blender -b --factory-startup --python-exit-code 1 --python Combat/animations/fit_hold.py -- <human_skeleton.fbx> <Assets/A10-hold> <output folder>
# The skeleton and what comes out of here are TaleWorlds' bones: never commit them. See Combat/animations/README.md.
import bpy, math, sys, os
from mathutils import Matrix, Quaternion, Vector as V

SKELETON, HOLD, OUT = sys.argv[sys.argv.index('--') + 1:]
FRAMES = 61
UNIT = 100.0                      # the kit's skeleton comes in at 1/100 of a metre for each metre
TURN = Matrix.Rotation(math.pi, 3, 'Z')  # our rig faces -Y with its left at +X, the game's faces +Y with its left at -X


def bring(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return next(o for o in bpy.data.objects if o not in before and o.type == 'ARMATURE')


def look(aim, side):
    """Axes from a direction and a second one, square to it."""
    aim = aim.normalized()
    side = (side - aim * side.dot(aim)).normalized()
    return Matrix((aim, side, aim.cross(side))).transposed()


def bend(root, end, upper, lower, pole):
    """Where the elbow or knee goes. The end is pulled in when the limb is too short; how much is returned too."""
    way = end - root
    far = way.length
    most = (upper + lower) * 0.995
    reach = max(abs(upper - lower) * 1.01, min(far, most))
    way = way.normalized()
    pole = (pole - way * pole.dot(way)).normalized()
    along = (upper * upper - lower * lower + reach * reach) / (2 * reach)
    return root + way * along + pole * math.sqrt(max(0.0, upper * upper - along * along)), root + way * reach, far - reach


def read(name):
    """Every frame of the practice rig, in the man's own directions as the game has them, metres, his place on the ground = 0."""
    o = bring(os.path.join(HOLD, name + '.fbx'))
    first = int(o.animation_data.action.frame_range[0])
    frames = []
    for f in range(FRAMES):
        bpy.context.scene.frame_set(first + f)
        travel = o.matrix_world @ o.pose.bones['Travel'].matrix
        back = travel.inverted()
        frames.append({b.name: Matrix.Translation(TURN @ (back @ (o.matrix_world @ b.matrix)).translation)
                       @ (TURN @ (back @ (o.matrix_world @ b.matrix)).to_3x3().normalized()).to_4x4() for b in o.pose.bones})
    bpy.data.objects.remove(o, do_unlink=True)
    return frames


def fit(name, report):
    frames = read(name)
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    arm = bring(SKELETON)
    if arm.animation_data: arm.animation_data_clear()
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    world = Matrix.Scale(UNIT, 4) @ arm.matrix_world
    bones = {}
    for b in arm.data.bones:
        parts = b.name.split('_')
        bones['_'.join(parts[1:-1]) if parts[-1].isdigit() else b.name] = b
    rest = {k: world @ b.matrix_local for k, b in bones.items()}
    turn = {k: m.to_3x3().normalized() for k, m in rest.items()}
    at = {k: m.translation.copy() for k, m in rest.items()}
    order = [k for k, _ in sorted(bones.items(), key=lambda x: len(x[1].parent_recursive))]
    inverse = world.inverted()

    size = {}
    for s in 'lr':
        size['arm', s] = (at[s + '_foretwist'] - at[s + '_upperarm_twist']).length, (at[s + '_hand'] - at[s + '_foretwist']).length
        size['leg', s] = (at[s + '_calf'] - at[s + '_thigh']).length, (at[s + '_foot'] - at[s + '_calf']).length
    first = frames[0]
    ours = (first['Thigh.L'].translation - first['Shin.L'].translation).length + (first['Shin.L'].translation - first['Foot.L'].translation).length
    legs = sum(size['leg', 'l']) / ours
    ankle = at['l_foot'].z
    last = {}
    for b in arm.pose.bones: b.rotation_mode = 'QUATERNION'
    for f, src in enumerate(frames):
        bpy.context.scene.frame_set(f)
        want = {}                                   # rotation and place of each bone, in the man's directions
        move = lambda n: src[n].to_3x3() @ TURN.transposed()    # how far that part has turned from standing upright
        pelvis = src['Hips'].translation.copy()
        pelvis.z = ankle + (pelvis.z - 0.09) * legs
        thighs = (at['l_thigh'] + at['r_thigh']) / 2 - at['pelvis']
        hips = move('Hips')
        pelvis -= hips @ thighs
        spin = {'pelvis': hips}
        a, c, h = hips.to_quaternion(), move('Chest').to_quaternion(), move('Head').to_quaternion()
        spin['spine'], spin['spine1'], spin['spine2'] = (a.slerp(c, t).to_matrix() for t in (0.33, 0.67, 1.0))
        spin['neck'], spin['head'] = c.slerp(h, 0.5).to_matrix(), h.to_matrix()
        place = {'pelvis': pelvis}

        def put(k):
            p = bones[k].parent
            if p is None: return
            pk = next(n for n, b in bones.items() if b == p)
            place[k] = place[pk] + spin[pk] @ (at[k] - at[pk])

        for k in ('spine', 'spine1', 'spine2', 'neck', 'head', 'l_clavicle', 'r_clavicle', 'l_thigh', 'r_thigh'):
            put(k)
            spin.setdefault(k, spin.get('spine2') if 'clavicle' in k else hips)
        for s, S in (('l', 'L'), ('r', 'R')):
            # Hands stay where they are in the hold, so the two men still meet; both are raised alike for the taller body.
            up, low, hand = s + '_upperarm_twist', s + '_foretwist', s + '_hand'
            put(up)
            root = place[up]
            end = src['Grip.' + S].translation + V((0, 0, (at['l_upperarm_twist'].z - 1.45) + 0.12))
            # The wrist sits behind the grip, along the forearm.
            fore = (src['Grip.' + S].translation - src['Forearm.' + S].translation).normalized()
            end = end - fore * 0.07
            pole = src['Forearm.' + S].translation - (src['Arm.' + S].translation + src['Grip.' + S].translation) / 2
            elbow, wrist, short = bend(root, end, *size['arm', s], pole)
            report['arm'] = max(report['arm'], short)
            hinge = lambda a_, b_: a_.cross(b_)
            flat = hinge(at[low] - at[up], V((0, 1, 0)))                    # elbows bend forwards
            bent = hinge(elbow - root, wrist - elbow)
            spin[up] = look(elbow - root, bent) @ look(at[low] - at[up], flat).transposed()
            spin[low] = look(wrist - elbow, bent) @ look(at[hand] - at[low], flat).transposed()
            spin[s + '_upperarm_twist1'] = spin[up]
            spin[s + '_foretwist1'] = spin[low]
            place[low], place[hand] = elbow, wrist
            place[s + '_upperarm_twist1'] = root + spin[up] @ (at[s + '_upperarm_twist1'] - at[up])
            place[s + '_foretwist1'] = elbow + spin[low] @ (at[s + '_foretwist1'] - at[low])
            # The hand carries the forearm on and turns about it, until the thumb points along the blade.
            thumb = turn[hand].col[2] * (1 if s == 'l' else -1)
            blade = src['Grip.' + S].to_3x3().col[2]
            along = (wrist - elbow).normalized()
            now, to = spin[low] @ thumb, V(blade)
            now, to = now - along * now.dot(along), to - along * to.dot(along)
            angle = math.atan2(along.dot(now.cross(to)), now.dot(to)) if to.length > 0.2 else 0.0
            report['wrist'] = max(report['wrist'], abs(math.degrees(angle)))
            angle = max(-1.6, min(1.6, angle))
            spin[hand] = Matrix.Rotation(angle, 3, along) @ spin[low]
            spin[s + '_foretwist1'] = Matrix.Rotation(angle * 0.5, 3, along) @ spin[low]
            put(s + '_finger0')
            spin[s + '_finger0'] = spin[hand]
            # Legs: the feet stand where they stood.
            up, low, foot = s + '_thigh', s + '_calf', s + '_foot'
            end = src['Foot.' + S].translation.copy()
            end.z += ankle - 0.09
            root = place[up]
            pole = src['Shin.' + S].translation - (src['Thigh.' + S].translation + src['Foot.' + S].translation) / 2
            knee, heel, short = bend(root, end, *size['leg', s], pole)
            report['leg'] = max(report['leg'], short)
            flat = hinge(at[low] - at[up], V((0, -1, 0)))
            bent = hinge(knee - root, heel - knee)
            spin[up] = look(knee - root, bent) @ look(at[low] - at[up], flat).transposed()
            spin[low] = look(heel - knee, bent) @ look(at[foot] - at[low], flat).transposed()
            place[low], place[foot] = knee, heel
            spin[foot] = move('Foot.' + S)
            put(s + '_toe0')
            spin[s + '_toe0'] = spin[foot]
        for k in order:
            if k not in spin: continue
            m = Matrix.Translation(place[k]) @ (spin[k] @ turn[k]).to_4x4()
            m = inverse @ m
            m = Matrix.Translation(m.translation) @ m.to_3x3().normalized().to_4x4()
            pose = arm.pose.bones[bones[k].name]
            pose.matrix = m
            bpy.context.view_layer.update()
            pose.scale = (1, 1, 1)
            if k != 'pelvis': pose.location = (0, 0, 0)
            q = pose.rotation_quaternion.copy()
            if k in last and q.dot(last[k]) < 0: q.negate()
            pose.rotation_quaternion = last[k] = q
            pose.keyframe_insert('rotation_quaternion', frame=f)
            if k == 'pelvis': pose.keyframe_insert('location', frame=f)
            bpy.context.view_layer.update()
        for s in 'lr':
            report['off'] = max(report['off'], ((world @ arm.pose.bones[bones[s + '_hand'].name].matrix).translation - place[s + '_hand']).length,
                                ((world @ arm.pose.bones[bones[s + '_foot'].name].matrix).translation - place[s + '_foot']).length)
    scene = bpy.context.scene
    scene.render.fps, scene.frame_start, scene.frame_end = 30, 0, FRAMES - 1
    act = arm.animation_data.action
    act.name = name
    scene.name = name  # the kit goes by the name of the take, which Blender takes from the scene
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    path = os.path.join(OUT, name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=False,
                             bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0, bake_anim_force_startend_keying=True)
    return arm


os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
men = []
for n in ('ovh_hold_a', 'ovh_hold_b'):
    report = dict(arm=0.0, leg=0.0, wrist=0.0, off=0.0)
    men.append(fit(n, report))
    men[-1].name = n
    print('FITTED', n, 'arm too short by %.3f m, leg by %.3f m, hand turned up to %.0f degrees, bones off by %.4f m' % (report['arm'], report['leg'], report['wrist'], report['off']))
# Both men as they stand in the hold, to look at.
men[1].matrix_world = Matrix.Rotation(math.pi, 4, 'Z') @ men[1].matrix_world
men[0].matrix_world = Matrix.Translation((0, -0.6 / UNIT, 0)) @ men[0].matrix_world
men[1].matrix_world = Matrix.Translation((0, 0.6 / UNIT, 0)) @ men[1].matrix_world
far = []
for f in range(0, FRAMES, 5):
    bpy.context.scene.frame_set(f)
    def hand(o, end): return UNIT * (o.matrix_world @ next(b for b in o.pose.bones if b.name.startswith('bip01_' + end)).matrix).translation
    far.append(((hand(men[0], 'l_hand') - hand(men[1], 'r_hand')).length, (hand(men[1], 'l_hand') - hand(men[0], 'r_hand')).length))
print('WRISTS apart, his free hand to the other\'s weapon hand: %.2f to %.2f m' % (min(min(x) for x in far), max(max(x) for x in far)))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'hold-pair.blend'))
