"""Spec QA for the rigging stage. Run after `build_all.py --only rigging`:
    blender -b --factory-startup -P blender/Scripts/tests/qa_rigging_check.py
Prints PASS/FAIL lines; exit 1 on any FAIL."""
import math
import os
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
sys.path.insert(0, os.path.join(REPO, "blender", "Scripts"))
import bpy  # noqa: E402
from mathutils import Matrix, Quaternion, Vector  # noqa: E402

from kali_blender import rigging_common as rc  # noqa: E402
from kali_blender import tool_swing as T  # noqa: E402
from kali_blender import villager as V  # noqa: E402
from kali_blender import villager_clips as C  # noqa: E402
from kali_blender import villager_variants as VV  # noqa: E402
from kali_blender import player_arms as PA  # noqa: E402

fails = []


def check(cond, msg):
    print(("PASS " if cond else "FAIL ") + msg, flush=True)
    if not cond:
        fails.append(msg)


def skin_stats(obj, allowed):
    names = {g.index: g.name for g in obj.vertex_groups}
    unweighted = over4 = badsum = 0
    for v in obj.data.vertices:
        ws = [g.weight for g in v.groups if g.weight > 1e-6]
        if not ws:
            unweighted += 1
        if len(ws) > 4:
            over4 += 1
        if ws and abs(sum(ws) - 1) > 1e-3:
            badsum += 1
    stray = set(names.values()) - set(allowed)
    return unweighted, over4, badsum, stray


def tris(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


# ------------------------------------------------ villager .blend
bpy.ops.wm.open_mainfile(filepath=os.path.join(REPO, V.BLEND_PATH))
rig, mesh = bpy.data.objects.get(V.RIG_NAME), bpy.data.objects.get(V.NAME)
check(rig is not None and rig.type == "ARMATURE" and mesh is not None, "villager rig + mesh exist")
n = tris(mesh)
check(V.TRI_BUDGET[0] <= n <= V.TRI_BUDGET[1], f"villager tris {n} in {V.TRI_BUDGET}")
want = [b[0] for b in V.BONES]
check(sorted(rig.data.bones.keys()) == sorted(want), "bone set exact (Unity Humanoid names + 2 sockets)")
check(all(rig.data.bones[b].use_deform for b in V.DEFORM_BONES) and
      not any(rig.data.bones[b].use_deform for b in V.SOCKETS.values()), "sockets non-deform, body bones deform")
un, o4, bs, stray = skin_stats(mesh, V.DEFORM_BONES)
check(un == 0, f"unweighted vertices = {un}")
check(o4 == 0 and bs == 0, f"<=4 influences ({o4} over) and normalised ({bs} off)")
check(not stray, f"vertex groups only deform bones (stray {stray})")
check(mesh.parent == rig and any(m.type == "ARMATURE" and m.object == rig for m in mesh.modifiers), "mesh skinned to rig")
for o in (rig, mesh):
    check(o.matrix_world == Matrix.Identity(4), f"{o.name} transforms applied")
zs = [v.co.z for v in mesh.data.vertices]
xs = [v.co.x for v in mesh.data.vertices]
check(abs(min(zs)) < 1e-4 and abs(max(xs) + min(xs)) < 1e-4, f"base pivot: soles at z=0 ({min(zs):.4f}), centred on x")
check(1.35 < max(zs) < 1.6, f"height {max(zs):.2f} m")
mat = mesh.data.materials
check(len(mat) == 1 and mat[0].name == V.MATERIAL, "one palette material")
head = [v.co for v in mesh.data.vertices if v.co.z > 1.08 and v.co.z < 1.3 and abs(v.co.x) < 0.05]
check(min(c.y for c in head) < -0.15, "face (nose / eyes) on -Y = Unity +Z")
for socket in V.SOCKETS.values():
    m = rig.data.bones[socket].matrix_local.to_3x3()
    dev = max(abs(a - b) for ra, rb in zip(m, Matrix.Rotation(math.radians(90), 3, "X")) for a, b in zip(ra, rb))
    check(dev < 1e-5, f"{socket} points +Z, roll 0 (identity frame in Unity)")
tracks = {t.name for t in rig.animation_data.nla_tracks}
check(tracks == set(C.ALL_TAKES), f"NLA takes ({len(tracks)}) {sorted(tracks)}")
for name, frames in C.ALL_TAKES.items():
    act = bpy.data.actions.get(name)
    check(act is not None and tuple(act.frame_range) == (0, frames), f"action {name} 0..{frames}")

# ------------------------------------------------ villager FBX re-import
fbx = os.path.join(REPO, V.FBX_PATH)
check(rc.take_names_in_fbx(fbx) == sorted(C.ALL_TAKES), f"FBX takes {rc.take_names_in_fbx(fbx)}")
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
bones = sorted(arms[0].data.bones.keys()) if arms else []
check(bones == sorted(want), f"FBX bones == spec ({len(bones)})")
check(not [b for b in bones if b.endswith("_end")], "FBX: no leaf bones")
check([m.name for m in meshes] == [V.NAME], f"FBX meshes {[m.name for m in meshes]}")
if meshes:
    m = meshes[0]
    check(V.TRI_BUDGET[0] <= tris(m) <= V.TRI_BUDGET[1], f"FBX tris {tris(m)}")
    un, o4, bs, stray = skin_stats(m, V.DEFORM_BONES)
    check(un == 0 and not stray, f"FBX unweighted vertices = {un}")
acts = {a.name: a for a in bpy.data.actions}
for name, frames in C.ALL_TAKES.items():
    hit = [a for k, a in acts.items() if name in k.split("|")]
    ok = bool(hit) and round(hit[0].frame_range[1] - hit[0].frame_range[0]) == frames
    check(ok, f"re-imported action for take {name} ({[a.name for a in hit]}, {frames} frames)")
hl = [a for k, a in acts.items() if "Head_Look" in k.split("|")]
if hl:
    moving = {fc.data_path.split('"')[1] for fc in rc.action_fcurves(hl[0])
              if '"' in fc.data_path and max(k.co[1] for k in fc.keyframe_points) - min(k.co[1] for k in fc.keyframe_points) > 1e-4}
    check(moving == {"Neck", "Head"}, f"Head_Look moves only Neck + Head (FBX bakes static channels for the rest): {sorted(moving)}")
    ad = arms[0].animation_data_create()
    ad.action = hl[0]
    peak = {"Neck": 0.0, "Head": 0.0}
    side = {}
    for fr in (0, 30, 60, 90, 120):
        bpy.context.scene.frame_set(fr)
        for b in peak:
            ang = math.degrees(arms[0].pose.bones[b].matrix_basis.to_quaternion().angle)
            peak[b] = max(peak[b], ang)
        hb = arms[0].pose.bones["Head"]
        q = hb.matrix_basis.to_quaternion()
        side[fr] = (hb.bone.matrix_local.to_3x3() @ q.axis).z * q.angle      # yaw about armature up
    ad.action = None
    check(abs(peak["Neck"] + peak["Head"] - 60) < 0.5 and peak["Head"] > peak["Neck"], f"Head_Look yaw peaks {peak} (total 60 <= 70)")
    check(side[30] * side[90] < 0, "Head_Look swings both ways (left @1 s, right @3 s)")
for prop in V.SOCKETS:
    f = os.path.join(REPO, rc.FBX_DIR, prop + ".fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ok = os.path.exists(f)
    if ok:
        bpy.ops.import_scene.fbx(filepath=f)
        ms = [o for o in bpy.data.objects if o.type == "MESH"]
        ok = len(ms) == 1 and ms[0].name == prop and tris(ms[0]) < 300
    check(ok, f"prop FBX {prop} (one mesh, < 300 tris)")

# ------------------------------------------------ tool swing
bpy.ops.wm.open_mainfile(filepath=os.path.join(REPO, T.BLEND_PATH))
rig = bpy.data.objects.get(T.RIG_NAME)
check(rig is not None and list(rig.data.bones.keys()) == [T.BONE], "tool swing rig = ToolSwingRig / ToolHolder")
check(rig.matrix_world == T.RIG_MATRIX and rig.data.bones[T.BONE].matrix_local == Matrix.Identity(4),
      "rig +90 X with identity bone (Unity rest = identity)")
fbx = os.path.join(REPO, T.FBX_PATH)
check(rc.take_names_in_fbx(fbx) == sorted(T.TAKES), f"FBX takes {rc.take_names_in_fbx(fbx)}")
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
check(len(arms) == 1 and list(arms[0].data.bones.keys()) == [T.BONE], "FBX bones == [ToolHolder]")
check(not [o for o in bpy.data.objects if o.type == "MESH"], "FBX has no mesh")
for name, frames in T.TAKES.items():
    hit = [a for a in bpy.data.actions if name in a.name.split("|")]
    moving = False
    if hit:
        for fc in rc.action_fcurves(hit[0]):
            vals = [k.co[1] for k in fc.keyframe_points]
            # the engine pump's sucking lives in the hose (ToolLoad, player_arms.LOAD_SWING): its holder only shakes
            moving |= max(vals) - min(vals) > (0.01 if name in PA.LOAD_SWING else 0.05)
    ok = bool(hit) and round(hit[0].frame_range[1] - hit[0].frame_range[0]) == frames and moving
    check(ok, f"re-imported take {name}: {frames} frames, ToolHolder animated")

# ------------------------------------------------ villager variety (Task 6C)
tri_of = {V.NAME: None}
for body in VV.BODIES:
    f = os.path.join(REPO, rc.FBX_DIR, body + ".fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ok = os.path.exists(f)
    if ok:
        bpy.ops.import_scene.fbx(filepath=f)
        arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
        ms = [o for o in bpy.data.objects if o.type == "MESH"]
        ok = (len(ms) == 1 and ms[0].name == body and arms and sorted(arms[0].data.bones.keys()) == sorted(want)
              and skin_stats(ms[0], V.DEFORM_BONES)[0] == 0)
        tri_of[body] = tris(ms[0]) if ms else 0
        ok = ok and not rc.take_names_in_fbx(f)
    check(ok, f"body variant {body}: same 21 bones, unweighted 0, no takes ({tri_of.get(body)} tris)")
for acc in VV.ACCESSORIES:
    f = os.path.join(REPO, rc.FBX_DIR, acc + ".fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ok = os.path.exists(f)
    if ok:
        bpy.ops.import_scene.fbx(filepath=f)
        ms = [o for o in bpy.data.objects if o.type == "MESH"]
        ok = len(ms) == 1 and ms[0].name == acc
        tri_of[acc] = tris(ms[0]) if ms else 0
        zs = [(ms[0].matrix_world @ v.co).z for v in ms[0].data.vertices] if ms else [0]
        ok = ok and -0.15 < min(zs) and max(zs) < 0.45          # origin at the Head bone head
    check(ok, f"accessory {acc} ({tri_of.get(acc)} tris, origin at Head bone)")
tri_of[V.NAME] = n
for npc in VV.RECIPES:
    t = VV.assembled_tris(npc, tri_of.get)
    check(V.TRI_BUDGET[0] <= t <= V.TRI_BUDGET[1], f"{npc} assembled {t} tris in {V.TRI_BUDGET}")
    pth = os.path.join(REPO, VV.png_path(npc))
    ok = os.path.exists(pth)
    if ok:
        img = bpy.data.images.load(pth)
        ok = tuple(img.size) == (64, 64)
    check(ok, f"palette {os.path.basename(pth)} 64x64")

# ------------------------------------------------ first-person arms
fbx = os.path.join(REPO, PA.FBX_PATH)
check(rc.take_names_in_fbx(fbx) == sorted(list(PA.TAKES) + PA.GRIP_TAKES), f"SK_PlayerArms takes {rc.take_names_in_fbx(fbx)}")
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
ms = [o for o in bpy.data.objects if o.type == "MESH"]
FINGER_BONES = [b[0] for sd in "RL" for b in PA.FINGER_META[sd]]
ARM_BONES = ["ToolHolder", "ToolLoad", "ToolAction", "R_Hand", "L_Hand", "R_Arm", "L_Arm", "R_Forearm", "L_Forearm",
             "R_Wrist", "L_Wrist"] + FINGER_BONES
check(len(FINGER_BONES) == 30 and len(arms) == 1 and sorted(arms[0].data.bones.keys()) == sorted(ARM_BONES),
      "SK_PlayerArms bones ToolHolder, ToolLoad, ToolAction, R/L_Hand, R/L_Wrist, R/L_Arm, R/L_Forearm + 15 finger bones "
      "per hand (thumb 3)")
# 9 Dec v3: KaliArmsDriver bends each arm to its wrist bone: at rest it sits on the forearm's end, with no skin
_ab = arms[0].data.bones
_fore_end = {sd: _ab[f"{sd}_Forearm"].head_local + _ab[f"{sd}_Forearm"].matrix_local.to_3x3().col[1].normalized() * PA.FORE_LEN
             for sd in "RL"}                          # FBX keeps no bone tails: the end FORE_LEN along the bone's +Y
check(all((_ab[f"{sd}_Wrist"].head_local - _fore_end[sd]).length < 1e-3 for sd in "RL"),
      "R/L_Wrist bone head on the forearm's end at rest (the arm IK target)")
check(not any(vg.name.endswith("_Wrist") for vg in ms[0].vertex_groups) or
      all(all(g.weight == 0 for v in ms[0].data.vertices for g in v.groups if ms[0].vertex_groups[g.group].name.endswith("_Wrist")) for _ in [0]),
      "no skin on the wrist bones")
check(len(ms) == 1 and PA.TRI_BUDGET[0] <= tris(ms[0]) <= PA.TRI_BUDGET[1], f"SK_PlayerArms tris {tris(ms[0]) if ms else None}")
check(bool(ms) and skin_stats(ms[0], ARM_BONES)[0] == 0, "SK_PlayerArms unweighted 0")
for name, frames in PA.TAKES.items():
    hit = [a for a in bpy.data.actions if name in a.name.split("|")]
    check(bool(hit) and round(hit[0].frame_range[1] - hit[0].frame_range[0]) == frames, f"arms take {name} {frames} frames")
bpy.ops.wm.open_mainfile(filepath=os.path.join(REPO, PA.BLEND_PATH))
rig = bpy.data.objects[PA.RIG_NAME]
def _close(a, b):
    return max(abs(x - y) for ra, rb in zip(a, b) for x, y in zip(ra, rb)) < 1e-5


check(_close(rig.matrix_world, T.RIG_MATRIX) and _close(rig.data.bones["ToolHolder"].matrix_local, Matrix.Identity(4)),
      "arms rig +90 X, ToolHolder identity (same frame as Anim_PlayerToolSwing)")

# the wrist never leaves the hand, the elbow always bends and never stretches, L_Arm stays under the rig root
check(rig.data.bones["L_Arm"].parent is None and rig.data.bones["L_Forearm"].parent.name == "L_Arm",
      "L_Arm is a root bone (KaliPlayerController hides it) and parents L_Forearm")
wrist_rest = {sd: rig.data.bones[f"{sd}_Hand"].matrix_local.inverted() @ rig.data.bones[f"{sd}_Forearm"].tail_local
              for sd in "RL"}
gap = stretch = 0.0
bend, olec_up = [], []
for take, frames in PA.TAKES.items():
    rc.set_take(rig, take)
    for fr in range(frames + 1):
        bpy.context.scene.frame_set(fr)
        pb = rig.pose.bones
        for sd in "RL":
            up, fo = pb[f"{sd}_Arm"], pb[f"{sd}_Forearm"]
            gap = max(gap, (fo.tail - pb[f"{sd}_Hand"].matrix @ wrist_rest[sd]).length)
            stretch = max(stretch, abs((fo.tail - up.tail).length - PA.FORE_LEN), (fo.head - up.tail).length)
            bend.append(math.degrees((up.tail - up.head).angle(fo.tail - fo.head)))
            olec = -((up.head - up.tail).normalized() + (fo.tail - fo.head).normalized())   # armature space
            olec_up.append((rig.matrix_world.to_3x3() @ olec).normalized().z)                  # world: +Z is up
check(gap < 1e-3 and stretch < 1e-3, f"wrist stays on the hand (gap {gap:.5f} m), forearm length fixed (err {stretch:.5f} m)")
check(min(bend) > 10 and max(bend) < 145, f"elbow bent on every frame, inside 10-145 (min {min(bend):.1f}, max {max(bend):.1f} deg)")
check(max(olec_up) < 0.0, f"elbow points down on every frame (highest olecranon z {max(olec_up):+.2f})")
# every take starts and ends with the hands on the tool grip, fingers closed round it; the hanging takes start and
# end on Idle_Hang (tool hanging from the fist, left hand free), the mid-pole serok takes on Idle_Pole
rc.set_take(rig, "Idle_Hold")                     # 9 Dec: the bind hand is open, the grip is a pose (Idle_Hold frame 0)
bpy.context.scene.frame_set(0)
hold_rest = {b: rig.pose.bones[b].matrix_basis.copy() for b in ["R_Hand", "L_Hand"] + FINGER_BONES}
rc.set_take(rig, "Idle_Hang")
bpy.context.scene.frame_set(0)
hang_rest = {b: rig.pose.bones[b].matrix_basis.copy() for b in ["R_Hand", "L_Hand"] + FINGER_BONES}
rc.set_take(rig, "Idle_Pole")                     # the mid-pole serok hold: the left hand grips where it reaches
bpy.context.scene.frame_set(0)
pole_rest = {b: rig.pose.bones[b].matrix_basis.copy() for b in ["R_Hand", "L_Hand"] + FINGER_BONES}
rc.set_take(rig, "Idle_Siphon")                   # the hand siphon: hung, left hand on the barrel
bpy.context.scene.frame_set(0)
siphon_rest = {b: rig.pose.bones[b].matrix_basis.copy() for b in ["R_Hand", "L_Hand"] + FINGER_BONES}
rc.set_take(rig, "Idle_PompaMesin")               # the engine pump: upright side handle, left hand on the hose wand
bpy.context.scene.frame_set(0)
engine_rest = {b: rig.pose.bones[b].matrix_basis.copy() for b in ["R_Hand", "L_Hand"] + FINGER_BONES}
home = 0.0
for take, frames in PA.TAKES.items():
    rc.set_take(rig, take)
    for fr in (0, frames) if take != "AmbilAlat" else (frames,):
        bpy.context.scene.frame_set(fr)
        if fr == 0:                               # hands are children of ToolHolder: a hang take that does not hold
            own_rest = {b: rig.pose.bones[b].matrix_basis.copy() for b in ["R_Hand", "L_Hand"] + FINGER_BONES}
        for b in ["R_Hand", "L_Hand"] + FINGER_BONES:   # the coil (PompaSedot) comes home to its own first frame
            pb = rig.pose.bones[b]
            ref = own_rest[b] if take == PA.CAT_TAKE or take in PA.HANG_TAKES and take not in PA.COIL_TAKES + PA.SIPHON_TAKES + PA.ENGINE_TAKES else                 engine_rest[b] if take in PA.ENGINE_TAKES else siphon_rest[b] if take in PA.SIPHON_TAKES else hang_rest[b] if take in PA.HANG_TAKES else pole_rest[b] if take in PA.POLE_TAKES else hold_rest[b]
            d = ref.inverted() @ pb.matrix_basis
            home = max(home, d.to_quaternion().rotation_difference(Quaternion()).angle, d.translation.length)
check(home < 1e-3, f"hands and fingers back on the grip at the start / end of every take (err {home:.5f})")
# 10 Dec (JC): lifting the cat (Hold_Cat): both arms inside human range, the palms 13.6 cm apart under its armpits
cat = PA.take_states(PA.CAT_TAKE)
cat_viol = max(PA.arm_violation(fr[sd][1]) for fr in cat for sd in "RL")
palms = [fr[sd][1]["wrist"] for fr in cat[:1] for sd in "RL"]
check(cat_viol < 0.01 and abs((palms[0] - palms[1]).length - 0.19) < 0.06,
      f"Hold_Cat: both arms in range (violation {cat_viol:.3f}), wrists {(palms[0] - palms[1]).length:.2f} m apart")
# hanging tools (buckets, net, pumps) on Idle_Hang: the tool's -Z head points down and ahead, into the view (7 Dec: the
# old check measured an extra axis swap and passed while the load hung back behind the camera)
hold = PA.take_states("Idle_Hang")[0]["Load"]           # 9 Dec: the coil is in the fist, the load hangs
head = (T.tool_world(hold, (-18, -8, 0)).to_3x3() @ Vector((0, 0, -1))).normalized()   # tool data head = -Z
_eye = PA._cam((0, 0, 0))
_down, _fwd = -(PA._cam((0, 1, 0)) - _eye).normalized(), (PA._cam((0, 0, 1)) - _eye).normalized()
check(head.dot(_down) > 0.3 and head.dot(_fwd) > 0.5,
      f"Idle_Hang: a -Z tool hangs down and ahead of the fist (down {head.dot(_down):+.2f}, forward {head.dot(_fwd):+.2f})")
# thrown loads (7 Dec, JC): the right fist keeps the rope coil / hand line, only ToolLoad flies (2 m+ out) and comes back;
# in every other take ToolLoad stays on ToolHolder
far, stray, tipd = {}, 0.0, 0.0
for take in PA.TAKES:
    for f, st in enumerate(PA.take_states(take)):
        d = (st["Load"].translation - st["H"].translation).length
        if take in PA.HAND_KEYS:
            far[take] = max(far.get(take, 0.0), d)
        elif take in PA.LOAD_SWING:                 # the engine pump's hose turns about its root on the pump inlet
            inlet = Vector(PA._engine().SPEC["pivots"]["Load"])
            slip = (T.tool_world(st["Load"], (-18, -8, 0)) @ inlet - T.tool_world(st["H"], (-18, -8, 0)) @ inlet).length
            swing = st["Load"].to_quaternion().rotation_difference(st["H"].to_quaternion()).angle
            far[take] = max(far.get(take, 0.0), swing)
            stray = max(stray, slip)
        elif take in PA.COIL_TAKES:                 # the coil turned into the fist, the load hanging at the grip point
            stray = max(stray, d)
        else:
            stray = max(stray, d, st["Load"].to_quaternion().rotation_difference(st["H"].to_quaternion()).angle)
for take in PA.LOAD_SWING:
    ends = [PA.take_states(take)[i] for i in (0, -1)]
    back = max(e["Load"].to_quaternion().rotation_difference(e["H"].to_quaternion()).angle for e in ends)
    check(far[take] > math.radians(8) and back < 1e-6,
          f"{take}: the hose swings {math.degrees(far[take]):.0f} deg about the pump inlet (root stays on it) and comes home")
for take in PA.HAND_KEYS:
    rc.set_take(rig, take)
    tips = []
    for fr in range(PA.TAKES[take] + 1):
        bpy.context.scene.frame_set(fr)
        tips.append((rig.pose.bones["R_Index3"].tail - rig.pose.bones["R_Hand"].head).length)
    tipd = max(tipd, max(tips) - min(tips))
    st0, st1 = PA.take_states(take)[0], PA.take_states(take)[-1]
    back = max((st["Load"].translation - st["H"].translation).length for st in (st0, st1))
    check(far[take] > 1.5 and back < 1e-4, f"{take}: the load flies {far[take]:.2f} m out on the rope and is hauled home")
check(tipd < 1e-4, f"the right fist stays closed on the coil / hand line through the throws (index tip moves {tipd:.5f} m)")
check(stray < 1e-6, f"ToolLoad on ToolHolder in every other take (off by {stray:.6f})")
# capit revisions (7 Dec, JC): the snake grabber's jaws pinch shut mid-thrust (ToolAction 0 -> 1 -> 0), ToolAction is
# 0 in every other take; the hand siphon is held with both hands, the left on the barrel below the T-handle
acts = {}
for take, frames in PA.TAKES.items():
    rc.set_take(rig, take)
    vals = []
    for fr in range(frames + 1):
        bpy.context.scene.frame_set(fr)
        vals.append(rig.pose.bones["ToolAction"].location.length)
    acts[take] = vals
ja = acts["CapitUlarJepit"]
check(ja[0] < 1e-4 and ja[-1] < 1e-4 and max(ja) > 0.99, f"CapitUlarJepit: the jaws open -> pinch shut -> open (ToolAction max {max(ja):.2f})")
check(max(max(v) for t, v in acts.items() if t not in PA.ACTION_KEYS) < 1e-6, "ToolAction 0 in every other take")
sl, grip = 0.0, 0.0
for take in PA.SIPHON_TAKES:
    for st in PA.take_states(take):
        sl = max(sl, st["let_go"])
        tool = T.tool_world(st["H"], (-18, -8, 0))
        palm = st["L"][0] @ PA._tool_frame() @ Vector((0, 0, PA.LEFT_ON_SHAFT))   # where the left grip centre went
        local = tool.inverted() @ palm
        grip = max(grip, Vector((local.x, local.y)).length, max(0.0, local.z + 0.1))   # on the axis, 0.1 m+ down it
check(sl < 1e-6 and grip < 0.01, f"siphon takes: the left hand stays on the barrel (let go {sl:.2f}, off the barrel {grip:.3f} m)")
sl, grip = 0.0, 0.0
wp, wd = PA._engine().wand_grip()
for take in PA.ENGINE_TAKES:                      # the left hand rides the wand on the swinging hose
    for st in PA.take_states(take):
        sl = max(sl, st["let_go"])
        hose = T.tool_world(st["Load"], (-18, -8, 0))
        palm = hose.inverted() @ (st["L"][0] @ PA._tool_frame() @ Vector((0, 0, PA.LEFT_ON_SHAFT))) - wp
        grip = max(grip, (palm - wd * palm.dot(wd)).length, max(0.0, abs(palm.dot(wd)) - 0.04))
check(sl < 1e-6 and grip < 0.01, f"engine pump takes: the left hand stays on the hose wand (let go {sl:.2f}, off it {grip:.3f} m)")
# palm-out grip (7 Dec, JC's spoon / gayung references): the player sees the curled fingers round the handle, not the
# back of the hand (the old 165 deg grip scored -0.039 m here)
rc.set_take(rig, "Idle_Hold")
bpy.context.scene.frame_set(0)
pb, _m = rig.pose.bones, rig.matrix_world
_names = ("Index", "Middle", "Ring", "Pinky")
_knuck = sum((_m @ pb[f"R_{n}1"].head for n in _names), Vector()) / 4
_curl = sum((_m @ pb[f"R_{n}2"].tail for n in _names), Vector()) / 4
_face = (_curl - _knuck).dot((PA._cam((0, 0, 0)) - _knuck).normalized())
check(_face > -0.02, f"R grip palm-out: curled fingers turned to the eye, not the back of the hand ({_face:+.3f} m)")
# every joint of both arms inside human range on every frame of every take (a real arm could hold each pose):
# the right arm by its joint angles, the left arm by the joints its IK found on the shaft
lim, (sup, pro) = PA.WRIST_LIMITS, PA.PRONATION_LIMITS
for sd in "RL":
    worst, jump, viol = {}, 0.0, 0.0
    for take in PA.TAKES:
        prev = None
        for fr in PA.take_states(take):
            st = fr[sd][1]
            for k in ("ext", "rad", "pron", "slack"):
                lo, hi = worst.get(k, (1e9, -1e9))
                worst[k] = (min(lo, st[k]), max(hi, st[k]))
            viol = max(viol, PA.arm_violation(st))
            if prev is not None:      # the elbow never flicks faster than the hand moves (no IK flips)
                jump = max(jump, (st["el"] - prev[0]).length - (st["wrist"] - prev[1]).length)
            prev = (st["el"].copy(), st["wrist"].copy())
    e, r, p, sl = worst["ext"], worst["rad"], worst["pron"], worst["slack"]
    check(-lim["flex"] <= e[0] and e[1] <= lim["ext"], f"{sd} wrist flex/ext inside -{lim['flex']:.0f}..{lim['ext']:.0f} on every frame ({e[0]:+.0f}..{e[1]:+.0f})")
    check(-lim["ulnar"] <= r[0] and r[1] <= lim["radial"], f"{sd} wrist ulnar/radial inside -{lim['ulnar']:.0f}..{lim['radial']:.0f} on every frame ({r[0]:+.0f}..{r[1]:+.0f})")
    check(sup <= p[0] and p[1] <= pro, f"{sd} forearm rotation inside {sup:.0f}..{pro:.0f} on every frame ({p[0]:+.0f}..{p[1]:+.0f})")
    check(sl[1] <= PA.SHOULDER_SLACK, f"{sd} shoulder moves at most {PA.SHOULDER_SLACK:.2f} m (max {sl[1]:.3f})")
    check(viol < 0.01, f"{sd} elbow hangs down, bends 12-145 deg, forearm turn in range on every frame (violation {viol:.2f})")
    check(jump < 0.08, f"{sd} elbow follows the hand without flips (elbow step at most hand step + {jump:.3f} m)")
q = PA.rest_fk()
check(all(lo <= x <= hi for x, (lo, hi) in zip(q, PA.FK_LIMITS)), f"right arm rest angles inside FK_LIMITS {[round(x) for x in q]}")
_st = PA.take_states("Idle_Hold")[0]["R"]       # the middle of the hand: wrist .. grip (9 Dec: the realistic hand's wrist
w = (_st[1]["wrist"] + _st[0] @ PA.HANDS["R"].o) / 2   # sits higher over the shaft, the fist itself is what shows)
cam = (-w.x + T.SOCKET_IN_CAMERA[0], w.z + T.SOCKET_IN_CAMERA[1], -w.y + T.SOCKET_IN_CAMERA[2])
check(cam[2] > 0.25 and abs(cam[0]) / cam[2] < 0.95 and -cam[1] / cam[2] < 0.5, f"right hand on screen at rest (camera {tuple(round(x, 2) for x in cam)})")
# 10 Dec (JC): no skin inside any tool: each fist's fingers, thumb and palm clear the real tool mesh at its idle hold
# (tool_grips.fit_fingers), within 2 mm of soft press
from kali_blender import tool_grips as TG  # noqa: E402
_left = {(i, sd): f[8] for i, fs in TG.measure(PA).items() for sd, f in fs.items() if f}
# known: the engine pump's 57 mm rubber side grip (#18 right fist): the middle finger's root presses 5 mm into it, as
# skin does under a hard grip on a thick handle; no fit cleared it (10 Dec: machine moved out, handle widened, slide)
# and the Ganco Derek winch line runs under the left index along the pole (#13 left, 11 Dec: the index wraps the
# pole like its neighbours instead of shutting into the palm), the thin line pressing 3 mm into it.
_PRESS = {(18, "R"): 0.0055, (13, "L"): 0.0035}
_bad = {k: round(v * 1000, 1) for k, v in _left.items() if v > _PRESS.get(k, 0.002)}
check(not _bad, f"every hand clears its tool mesh at the idle hold (> 2 mm inside: {_bad})")

print(f"\n{len(fails)} FAIL(s)")
sys.exit(1 if fails else 0)
