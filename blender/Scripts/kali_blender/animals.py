"""Low-poly kampung animals that wander the two village banks (11 Dec, JC: "ayam, anjing (1 aja), kambing, dan sapi, mereka
cmn muter-muter dan lebih dari 1"): SK_Ayam, SK_Anjing, SK_Kambing, SK_Sapi. Skinned mesh, small rig, three takes each:
Idle (breathing, looking round, tail swish), Walk, Graze (cow / goat graze, the dog sniffs, the chicken pecks).

Faces -Y (Blender) like the villagers and the cat; the Root stays on the ground (KaliAnimal moves it).

11 Dec v2 (JC: "low polynya kebangetan, ga keliatan kek hewan aslinya, bentuk tubuh base jangan sama persis ... belajar
anatomi sapi anjing dan kambing dlu"). Each quadruped is now built from its own landmarks instead of one shared tube:
  * trunk: one loft of rings with a flat or ridged back, the widest point set per ring (pear): the cow a deep boxy
    barrel with wide hooks (hip bones), a rump sloping to the pins and a dewlap under the neck; the goat a ridged spine,
    a narrow chest and a low, round rumen belly; the dog a deep narrow keel of a chest and a tucked-up waist;
  * head: its own loft from the poll to the nose. Cow: broad flat forehead, wide jowls, a narrow face and a wide dark
    muzzle, short upturned horns, ears out sideways. Goat: long narrow face, horns sweeping back, small side ears,
    beard. Dog: wide skull, a stop down to a narrow muzzle, black nose, upright triangular ears;
  * legs in three bones as the bones run: front = upper arm (shoulder -> elbow at the chest floor), forearm (elbow ->
    carpus, the "knee"), cannon (carpus -> ground); hind = thigh (hip -> stifle at the flank), gaskin / tibia
    (stifle -> hock, the point of the hock behind), cannon (hock -> ground). Knobbly knees, hocks and fetlocks, a
    sloped pastern, two toes per hoof on cow and goat, a round paw with toes on the dog;
  * Walk = lateral-sequence walk (LH, LF, RH, RF a quarter cycle apart, each foot down 65 % of the cycle); in the
    swing the carpus folds the front cannon back and the hock lifts the hind one, as they do;
  * Graze lowers the neck until the muzzle reaches the grass.
Colours from the breeds: Bali cattle (red-brown, white stockings and white rump patch, black tail switch), kambing
kacang (brown, pale belly, dark lower legs), anjing kampung (tan, cream belly, chest and paws). Sizes: Bali cattle
withers 1.20 m, kambing kacang 0.58 m, anjing kampung 0.48 m, ayam kampung 0.42 m to the comb.
The chicken walks on two legs, the hock (its backward "knee") behind, toes kept flat, the head nodding.
Legs are placed by a side-view IK so planted feet stay put; when a leg would over-reach at the end of its step the
whole body dips (the walk's natural bob).
"""
import math

from mathutils import Vector

from . import rigging_common as rc
from .cat import _tube

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
TRI_BUDGET = (150, 2000)
REACH = 0.985                 # fraction of a leg's full length the IK may use (never locked straight)
QUAD_PHASE = {"HL": 0.0, "FL": 0.25, "HR": 0.5, "FR": 0.75}
BIRD_PHASE = {"L": 0.0, "R": 0.5}


def _sp(**kw):
    return kw


def _tb(y, zt, zb, w, pear=0.0, p=2.3):
    """Trunk ring from its top (back line) and bottom (belly line) heights, in a vertical plane:
    (y, z, w, top, bottom, pear, p, weights, axis tilt)."""
    return (y, (zt + zb) / 2, w, (zt - zb) / 2, (zt - zb) / 2, pear, p, "T", 0.0)


# -------------------------------------------------------------- paint (face centre, face normal, part, current swatch)
def _paint_sapi(c, n, part, cur):
    if part == "body" and c.y > 0.56 and n.y > 0.3 and c.z < 1.12:
        return "white"                                   # Bali rump patch round the tail and down the buttocks
    if part == "body" and n.z < -0.75 and 0.25 < c.y < 0.62:
        return "white"                                   # between the thighs
    if part == "leg" and c.z < 0.36 and cur == "coat":
        return "white"                                   # stockings below the knees and hocks
    return None


def _paint_kambing(c, n, part, cur):
    if part == "body" and n.z < -0.55 and c.y > -0.27:
        return "light"
    if part == "leg" and c.z < 0.15 and cur == "coat":
        return "dark"
    return None


def _paint_anjing(c, n, part, cur):
    if part == "body" and (n.z < -0.55 or (c.y < -0.22 and n.y < -0.5 and c.z < 0.47)):
        return "cream"                                   # belly, chest bib and throat
    if part == "head" and c.y < -0.4 and n.z < -0.2:
        return "cream"                                   # lower jaw and chin
    if part == "leg" and c.z < 0.075 and cur == "coat":
        return "cream"                                   # socks
    return None


# -------------------------------------------------------------- species (side view: y forward-negative, z up; metres)
# trunk rows rear -> front (_tb); neck rows (y, z, w, crest, throat, pear, p, weights, tilt of the ring's axis above
# the horizontal in deg, so the rings turn up the neck gradually); head rows (y, z, w, face, jaw, p, swatch) from
# behind the poll to the muzzle; legs: pts = [shoulder | hip joint (inside the body), elbow | stifle, carpus | hock,
# foot on the ground], x out from the midline; rows = (segment, t along it, half width, front, back, swatch); the
# first row sits at the buried joint so the leg grows out of the body; fold = swing flexion of the cannon (deg)
SAPI = _sp(
    name="SK_Sapi", label="sapi", palette=[("coat", "#B5652B"), ("white", "#EDE6D6"), ("dark", "#2B2622"),
                                            ("horn", "#D8CFB8"), ("muzzle", "#3A2F2A"), ("eye", "#141414")],
    # Bali cow: square frame (withers 1.22, point of shoulder -> pin bone 1.35), flat back, hooks and pins showing,
    # a deep barrel sagging a little, the chest floor at elbow height, a deep neck running into the dewlap
    trunk=[_tb(0.73, 1.06, 0.84, 0.07), _tb(0.70, 1.12, 0.76, 0.15, 0.05), _tb(0.63, 1.16, 0.70, 0.21),
           _tb(0.48, 1.21, 0.64, 0.26, -0.05), _tb(0.30, 1.20, 0.58, 0.28, 0.10), _tb(0.08, 1.20, 0.54, 0.30, 0.18),
           _tb(-0.18, 1.21, 0.55, 0.29, 0.10), _tb(-0.40, 1.23, 0.58, 0.25, -0.05), _tb(-0.57, 1.20, 0.58, 0.21, -0.12),
           _tb(-0.67, 1.17, 0.62, 0.17, -0.10)],
    neck=[(-0.75, 0.93, 0.155, 0.24, 0.30, 0.0, 2.2, "CN", 12.0), (-0.84, 0.99, 0.13, 0.18, 0.22, 0.0, 2.2, "N", 25.0),
          (-0.92, 1.05, 0.105, 0.12, 0.13, 0.0, 2.2, "NH", 40.0)],
    head=[(-0.96, 1.13, 0.10, 0.07, 0.09, 2.3, "coat"), (-1.01, 1.07, 0.115, 0.075, 0.14, 2.5, "coat"),
          (-1.07, 0.99, 0.11, 0.07, 0.15, 2.5, "coat"), (-1.13, 0.91, 0.085, 0.062, 0.12, 2.4, "coat"),
          (-1.18, 0.84, 0.08, 0.055, 0.075, 2.4, "coat"), (-1.22, 0.785, 0.09, 0.05, 0.06, 2.6, "coat"),
          (-1.245, 0.75, 0.085, 0.04, 0.05, 2.6, "muzzle")],
    nose=(-1.265, 0.725), poll=(-0.95, 1.12), neck_root=(-0.62, 0.98), eye=(1.55, 32.0, 0.02),
    body_z=0.95, hip_y=0.48, chest_y=-0.57,
    ears=dict(rows=[((0.095, -0.99, 1.115), 0.035, 0.012), ((0.17, -0.99, 1.095), 0.05, 0.012)],
              tip=(0.25, -0.995, 1.07), col="coat"),
    horns=dict(rows=[((0.075, -0.975, 1.17), 0.024), ((0.105, -0.965, 1.235), 0.019), ((0.115, -0.975, 1.29), 0.013)],
               tip=(0.10, -0.995, 1.33)),
    tail=dict(pts=[(0.71, 1.12), (0.75, 0.80), (0.76, 0.45)],
              rows=[((0.70, 1.12), 0.032, "coat", "HT"), ((0.735, 0.95), 0.022, "coat", "T1"),
                    ((0.75, 0.80), 0.018, "coat", "TT"), ((0.755, 0.62), 0.014, "coat", "T2"),
                    ((0.76, 0.52), 0.03, "dark", "T2"), ((0.76, 0.44), 0.028, "dark", "T2")],
              tip=((0.76, 0.36), "dark")),
    front=_sp(x=0.15, pts=[(-0.58, 0.92), (-0.50, 0.62), (-0.53, 0.34), (-0.535, 0.0)], fold=70.0, end="hoof",
              rows=[(0, 0.0, 0.05, 0.06, 0.06, "coat"), (0, 0.6, 0.055, 0.075, 0.085, "coat"),
                    (1, 0.0, 0.075, 0.08, 0.10, "coat"), (1, 0.35, 0.065, 0.075, 0.065, "coat"),
                    (1, 0.8, 0.045, 0.045, 0.045, "coat"), (2, 0.0, 0.05, 0.05, 0.05, "coat"),
                    (2, 0.15, 0.038, 0.038, 0.04, "coat"), (2, 0.5, 0.034, 0.034, 0.036, "coat"),
                    (2, 0.66, 0.042, 0.045, 0.048, "coat"), (2, 0.76, 0.036, 0.042, 0.03, "coat"),
                    (2, 0.84, 0.042, 0.052, 0.036, "dark")],
              toe=dict(dx=0.022, w=0.022, f=0.03, b=0.03, gf=0.045, fwd=0.07)),
    hind=_sp(x=0.16, pts=[(0.48, 0.98), (0.36, 0.66), (0.60, 0.45), (0.57, 0.0)], fold=-35.0, end="hoof",
             rows=[(0, 0.0, 0.08, 0.08, 0.09, "coat"), (0, 0.45, 0.10, 0.09, 0.15, "coat"),
                   (0, 0.85, 0.085, 0.075, 0.12, "coat"), (1, 0.1, 0.07, 0.065, 0.10, "coat"),
                   (1, 0.5, 0.06, 0.05, 0.09, "coat"), (1, 0.9, 0.04, 0.04, 0.06, "coat"),
                   (2, 0.0, 0.045, 0.04, 0.07, "coat"), (2, 0.15, 0.036, 0.035, 0.04, "coat"),
                   (2, 0.5, 0.033, 0.033, 0.033, "coat"), (2, 0.70, 0.04, 0.044, 0.046, "coat"),
                   (2, 0.78, 0.035, 0.042, 0.03, "coat"), (2, 0.845, 0.04, 0.05, 0.036, "dark")],
             toe=dict(dx=0.022, w=0.022, f=0.03, b=0.03, gf=0.045, fwd=0.07)),
    paint=_paint_sapi,
    walk=_sp(speed=0.75, frames=30, lift=0.10), graze_reach=0.06, graze_chest=10.0,
)
KAMBING = _sp(
    name="SK_Kambing", label="kambing", palette=[("coat", "#6E4B33"), ("light", "#D9C7A8"), ("dark", "#1E1A17"),
                                                  ("horn", "#8C7A62"), ("eye", "#141414")],
    # kambing kacang: small (withers 0.6), a narrow wedge-shaped chest, a ridged back with the hip bones showing,
    # a big round rumen belly, a long neck, a long narrow face held low, horns sweeping back, a beard, an upright tail
    trunk=[_tb(0.33, 0.53, 0.42, 0.035), _tb(0.30, 0.56, 0.37, 0.07), _tb(0.24, 0.58, 0.32, 0.095, -0.05),
           _tb(0.16, 0.595, 0.30, 0.105, -0.1, 2.0), _tb(0.06, 0.585, 0.27, 0.13, 0.3), _tb(-0.04, 0.58, 0.27, 0.13, 0.25),
           _tb(-0.13, 0.59, 0.29, 0.11, 0.05), _tb(-0.21, 0.60, 0.32, 0.085, -0.2, 2.0), _tb(-0.27, 0.57, 0.35, 0.065, -0.2)],
    neck=[(-0.305, 0.53, 0.05, 0.07, 0.10, 0.0, 2.2, "CN", 25.0), (-0.35, 0.575, 0.042, 0.052, 0.06, 0.0, 2.2, "N", 35.0),
          (-0.385, 0.615, 0.037, 0.04, 0.045, 0.0, 2.2, "NH", 45.0)],
    head=[(-0.405, 0.65, 0.036, 0.03, 0.04, 2.2, "coat"), (-0.425, 0.63, 0.042, 0.034, 0.052, 2.3, "coat"),
          (-0.45, 0.60, 0.04, 0.031, 0.045, 2.3, "coat"), (-0.48, 0.565, 0.03, 0.026, 0.032, 2.2, "coat"),
          (-0.505, 0.535, 0.025, 0.022, 0.025, 2.2, "coat"), (-0.53, 0.507, 0.02, 0.016, 0.018, 2.2, "dark")],
    nose=(-0.54, 0.495), poll=(-0.40, 0.645), neck_root=(-0.26, 0.50), eye=(1.7, 38.0, 0.009),
    body_z=0.45, hip_y=0.19, chest_y=-0.25,
    ears=dict(rows=[((0.036, -0.42, 0.655), 0.012, 0.005), ((0.075, -0.425, 0.645), 0.018, 0.005)],
              tip=(0.115, -0.43, 0.63), col="coat"),
    horns=dict(rows=[((0.018, -0.41, 0.68), 0.011), ((0.025, -0.40, 0.725), 0.010), ((0.035, -0.375, 0.76), 0.008),
                     ((0.045, -0.34, 0.78), 0.006)], tip=(0.052, -0.305, 0.775)),
    beard=dict(rows=[((0, -0.49, 0.515), 0.009), ((0, -0.485, 0.485), 0.007)], tip=(0, -0.48, 0.455)),
    tail=dict(pts=[(0.31, 0.54), (0.325, 0.585), (0.335, 0.62)],
              rows=[((0.31, 0.54), 0.013, "coat", "HT"), ((0.32, 0.57), 0.012, "coat", "T1"),
                    ((0.325, 0.59), 0.011, "coat", "TT"), ((0.332, 0.612), 0.009, "dark", "T2")],
              tip=((0.338, 0.638), "dark")),
    front=_sp(x=0.052, pts=[(-0.24, 0.47), (-0.21, 0.32), (-0.235, 0.16), (-0.24, 0.0)], fold=70.0, end="hoof",
              rows=[(0, 0.0, 0.024, 0.026, 0.026, "coat"), (0, 0.6, 0.026, 0.034, 0.04, "coat"),
                    (1, 0.0, 0.033, 0.033, 0.042, "coat"), (1, 0.3, 0.028, 0.032, 0.028, "coat"),
                    (1, 0.8, 0.019, 0.02, 0.019, "coat"), (2, 0.0, 0.02, 0.021, 0.021, "coat"),
                    (2, 0.15, 0.015, 0.015, 0.016, "coat"), (2, 0.5, 0.014, 0.014, 0.014, "coat"),
                    (2, 0.66, 0.017, 0.018, 0.019, "coat"), (2, 0.76, 0.015, 0.018, 0.012, "coat"),
                    (2, 0.84, 0.016, 0.021, 0.014, "dark")],
              toe=dict(dx=0.009, w=0.009, f=0.012, b=0.012, gf=0.018, fwd=0.03)),
    hind=_sp(x=0.06, pts=[(0.19, 0.48), (0.12, 0.33), (0.25, 0.21), (0.23, 0.0)], fold=-35.0, end="hoof",
             rows=[(0, 0.0, 0.04, 0.04, 0.05, "coat"), (0, 0.45, 0.048, 0.045, 0.07, "coat"),
                   (0, 0.85, 0.04, 0.036, 0.058, "coat"), (1, 0.1, 0.034, 0.033, 0.055, "coat"),
                   (1, 0.45, 0.025, 0.024, 0.038, "coat"), (1, 0.85, 0.017, 0.016, 0.021, "coat"),
                   (2, 0.0, 0.018, 0.016, 0.03, "coat"), (2, 0.15, 0.015, 0.015, 0.017, "coat"),
                   (2, 0.5, 0.014, 0.014, 0.014, "coat"), (2, 0.74, 0.017, 0.018, 0.019, "coat"),
                   (2, 0.82, 0.015, 0.018, 0.012, "coat"), (2, 0.86, 0.016, 0.021, 0.014, "dark")],
             toe=dict(dx=0.009, w=0.009, f=0.012, b=0.012, gf=0.018, fwd=0.03)),
    paint=_paint_kambing,
    walk=_sp(speed=0.55, frames=24, lift=0.06), graze_reach=0.03, graze_chest=12.0,
)
ANJING = _sp(
    name="SK_Anjing", label="anjing", palette=[("coat", "#C98E4E"), ("cream", "#EAD9B8"), ("dark", "#1E1A17"),
                                                ("eye", "#141414")],
    # anjing kampung (pariah type): withers 0.48, body a little longer than tall, chest down to the elbows with a
    # light tuck-up, a strong neck held at 45 deg, a wedge head (wide skull, a stop, a medium muzzle), erect ears,
    # a sickle tail over the back, muscular thighs
    trunk=[_tb(0.25, 0.43, 0.35, 0.035), _tb(0.23, 0.45, 0.31, 0.06), _tb(0.17, 0.46, 0.29, 0.075, -0.05),
           _tb(0.09, 0.455, 0.31, 0.07), _tb(0.01, 0.455, 0.30, 0.072, 0.05), _tb(-0.07, 0.46, 0.26, 0.078, 0.1),
           _tb(-0.14, 0.47, 0.235, 0.08, -0.1), _tb(-0.20, 0.475, 0.245, 0.075, -0.2), _tb(-0.25, 0.455, 0.28, 0.062, -0.15)],
    neck=[(-0.285, 0.43, 0.06, 0.07, 0.09, 0.0, 2.2, "CN", 30.0), (-0.33, 0.48, 0.054, 0.06, 0.066, 0.0, 2.2, "N", 42.0),
          (-0.365, 0.53, 0.048, 0.05, 0.052, 0.0, 2.2, "NH", 50.0)],
    head=[(-0.375, 0.575, 0.04, 0.035, 0.04, 2.2, "coat"), (-0.405, 0.57, 0.052, 0.04, 0.045, 2.4, "coat"),
          (-0.435, 0.563, 0.046, 0.036, 0.04, 2.3, "coat"), (-0.46, 0.55, 0.03, 0.024, 0.033, 2.2, "coat"),
          (-0.50, 0.54, 0.026, 0.022, 0.027, 2.2, "coat"), (-0.54, 0.532, 0.02, 0.018, 0.02, 2.0, "dark")],
    nose=(-0.552, 0.531), poll=(-0.37, 0.565), neck_root=(-0.22, 0.44), eye=(2.3, 40.0, 0.0075),
    body_z=0.38, hip_y=0.17, chest_y=-0.20,
    ears=dict(rows=[((0.028, -0.39, 0.60), 0.022, 0.006), ((0.034, -0.388, 0.635), 0.014, 0.004)],
              tip=(0.04, -0.385, 0.67), col="coat"),
    tail=dict(pts=[(0.245, 0.43), (0.30, 0.52), (0.27, 0.58)],
              rows=[((0.245, 0.43), 0.02, "coat", "HT"), ((0.29, 0.48), 0.018, "coat", "T1"),
                    ((0.30, 0.52), 0.016, "coat", "TT"), ((0.295, 0.555), 0.014, "coat", "T2"),
                    ((0.27, 0.58), 0.012, "cream", "T2")],
              tip=((0.245, 0.585), "cream")),
    front=_sp(x=0.05, pts=[(-0.19, 0.40), (-0.17, 0.25), (-0.185, 0.075), (-0.19, 0.0)], fold=60.0, end="paw",
              rows=[(0, 0.0, 0.022, 0.024, 0.024, "coat"), (0, 0.6, 0.024, 0.03, 0.038, "coat"),
                    (1, 0.0, 0.03, 0.03, 0.04, "coat"), (1, 0.3, 0.025, 0.028, 0.026, "coat"),
                    (1, 0.85, 0.017, 0.018, 0.017, "coat"), (2, 0.05, 0.018, 0.018, 0.018, "coat"),
                    (2, 0.5, 0.016, 0.017, 0.015, "coat"), (2, 0.8, 0.021, 0.026, 0.017, "coat"),
                    (2, 0.93, 0.022, 0.032, 0.016, "coat")],
              paw=(-0.03, 0.006)),
    hind=_sp(x=0.05, pts=[(0.17, 0.40), (0.10, 0.26), (0.21, 0.11), (0.20, 0.0)], fold=-40.0, end="paw",
             rows=[(0, 0.0, 0.04, 0.04, 0.05, "coat"), (0, 0.45, 0.045, 0.042, 0.065, "coat"),
                   (0, 0.85, 0.034, 0.03, 0.048, "coat"), (1, 0.1, 0.03, 0.028, 0.045, "coat"),
                   (1, 0.5, 0.022, 0.02, 0.03, "coat"), (1, 0.9, 0.015, 0.014, 0.019, "coat"),
                   (2, 0.0, 0.015, 0.013, 0.022, "coat"), (2, 0.4, 0.013, 0.013, 0.013, "coat"),
                   (2, 0.76, 0.019, 0.023, 0.015, "coat"), (2, 0.92, 0.021, 0.03, 0.016, "coat")],
             paw=(-0.03, 0.006)),
    paint=_paint_anjing,
    walk=_sp(speed=0.6, frames=18, lift=0.05), graze_reach=0.04, graze_chest=10.0,
)
AYAM = _sp(
    name="SK_Ayam", label="ayam", palette=[("feather", "#8A3B1F"), ("dark", "#1F2A24"), ("gold", "#D08A2E"),
                                            ("comb", "#C8262A"), ("beak", "#E0B23A"), ("eye", "#141414")],
    walk=_sp(speed=0.40, frames=16, lift=0.035), graze_reach=0.01, graze_chest=0.0,
)
SPECIES = (SAPI, KAMBING, ANJING, AYAM)
TAKES = ("Idle", "Walk", "Graze")
FRAMES = {"Idle": 120, "Graze": 120, "Held": 60}
HOLDABLE = ("SK_Anjing", "SK_Ayam")   # JC 11 Dec: the dog and the chickens can be picked up (KaliAnimal): + Held


def takes(sp):
    return TAKES + ("Held",) if sp["name"] in HOLDABLE else TAKES


def paths(sp):
    n = sp["name"]
    return dict(fbx=rc.FBX_DIR + f"/{n}.fbx", blend=f"blender/Animation/Rigs/{n}.blend",
                png=rc.TEX_DIR + f"/T_{n[3:]}_Palette.png", material=f"M_{n[3:]}_Palette", rig=n[3:] + "Rig")


def palette(sp):
    return rc.Palette(sp["palette"])


def _v2(p):
    return Vector((p[1], p[2])) if len(p) == 3 else Vector(p)


def _ang(v):
    return math.degrees(math.atan2(v.y, v.x))


def _wrap(a):
    return (a + 180.0) % 360.0 - 180.0


def _rot(v, deg):
    a = math.radians(deg)
    return Vector((v.x * math.cos(a) - v.y * math.sin(a), v.x * math.sin(a) + v.y * math.cos(a)))


def _s(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


# ================================================================== rig
def _legs(sp):
    """[(leg id, spec, x, parent)]; front legs hang from the Chest, hind legs from the Hips"""
    if sp is AYAM:
        return []
    out = []
    for kind, part, parent in (("F", "front", "Chest"), ("H", "hind", "Hips")):
        for S, s in (("L", 1.0), ("R", -1.0)):
            out.append((kind + S, sp[part], s * sp[part]["x"], parent))
    return out


def _leg_names(leg):
    return (f"Upper_{leg}", f"Lower_{leg}", f"Cannon_{leg}")


def bones(sp):
    if sp is AYAM:
        return _bird_bones()
    bz = sp["body_z"]
    mid = (sp["chest_y"] + sp["hip_y"]) / 2
    tl = sp["tail"]["pts"]
    b = [("Root", (0, 0, 0), (0, -0.1, 0), None, False),
         ("Hips", (0, sp["hip_y"], bz), (0, mid, bz), "Root", True),
         ("Chest", (0, mid, bz), (0, sp["chest_y"], bz), "Hips", True),
         ("Neck", (0,) + sp["neck_root"], (0,) + sp["poll"], "Chest", True),
         ("Head", (0,) + sp["poll"], (0,) + sp["nose"], "Neck", True),
         ("Tail1", (0,) + tl[0], (0,) + tl[1], "Hips", True),
         ("Tail2", (0,) + tl[1], (0,) + tl[2], "Tail1", True)]
    for leg, L, x, parent in _legs(sp):
        P = [(x,) + p for p in L["pts"]]
        n = _leg_names(leg)
        b += [(n[0], P[0], P[1], parent, True), (n[1], P[1], P[2], n[0], True), (n[2], P[2], P[3], n[1], True)]
    if sp["name"] in HOLDABLE:                 # between the armpits, where the holder's hands meet (as cat.py)
        y, z = sp["chest_y"] + 0.06, sp["body_z"] - 0.03
        b.append(("Socket_Hold", (0, y, z), (0, y, z + 0.05), "Chest", False))
    return b


# chicken: Body runs from the hips (back) to the breast; the drumstick (Thigh) hangs from the hip to the hock, the
# shank from the hock to the ankle, the Foot (toes) forward along the ground
BIRD = {"hip": (0.012, 0.235), "hock": (0.045, 0.115), "ankle": (0.0, 0.016), "toe": (-0.06, 0.012), "x": 0.04}


def _bird_bones():
    b = [("Root", (0, 0, 0), (0, -0.05, 0), None, False),
         ("Body", (0, 0.06, 0.25), (0, -0.08, 0.26), "Root", True),
         ("Neck", (0, -0.08, 0.30), (0, -0.115, 0.39), "Body", True),
         ("Head", (0, -0.115, 0.39), (0, -0.19, 0.395), "Neck", True),
         ("Tail1", (0, 0.10, 0.29), (0, 0.17, 0.42), "Body", True)]
    for S, s in (("L", 1.0), ("R", -1.0)):
        x = s * BIRD["x"]
        b += [(f"Thigh_{S}", (x,) + BIRD["hip"], (x,) + BIRD["hock"], "Body", True),
              (f"Shank_{S}", (x,) + BIRD["hock"], (x,) + BIRD["ankle"], f"Thigh_{S}", True),
              (f"Foot_{S}", (x,) + BIRD["ankle"], (x,) + BIRD["toe"], f"Shank_{S}", True)]
    b.append(("Socket_Hold", (0, -0.01, 0.25), (0, -0.01, 0.30), "Body", False))   # mid body, inside the wings
    return b


def build_rig(sp):
    return rc.build_armature(paths(sp)["rig"], bones(sp))


def skin(mesh_obj, arm_obj):
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm_obj


# ================================================================== mesh
def _quad(mb, pts, w, col, out):
    """A flat polygon facing `out` (flipped if its winding faces the other way)."""
    pts = [Vector(p) for p in pts]
    n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
    if n.dot(Vector(out)) < 0:
        pts = pts[::-1]
    mb.face([mb.vert(p, w) for p in pts], col)


def _two_sided(mb, pts, w, col):
    ids = [mb.vert(Vector(p), w) for p in pts]
    mb.face(ids, col)
    mb.face(ids[::-1], col)


def _eyes(mb, e, w):
    x, y, z, r = e
    for s in (1.0, -1.0):
        _quad(mb, [(s * x, y, z - r), (s * x, y - r, z), (s * x, y, z + r), (s * x, y + r, z)], w, "eye", (s, 0, 0))


def _frame(ax):
    """Ring axes for a loft direction: side (x-ish) and up = ax x side, which turns smoothly with the path (dorsal for
    a part running forward or up, the front for a leg running down) and never flips; side x up = ax keeps the ring
    counter-clockwise seen from the axis tip."""
    ax = ax.normalized()
    side = X - ax * X.dot(ax)
    if side.length < 1e-4:
        side = Y - ax * Y.dot(ax)
    side.normalize()
    return side, ax.cross(side).normalized()


def _ring(c, ax, w, t, b, pear, p, n):
    """n points round c: half width w (wider below when pear > 0), t above / in front, b below / behind; p > 2 squarer."""
    side, up = _frame(ax)
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n
        sn, cs = math.sin(a), math.cos(a)
        u = (t if sn >= 0 else b) * rc._se(sn, p)
        x = w * rc._se(cs, p) * (1 - pear * rc._se(sn, p))
        pts.append(Vector(c) + side * x + up * u)
    return pts


def _loft(mb, rows, n, ws, cols, cap0=None, apex=None, apex_col=None, axes=None):
    """rows [(centre, w, t, b, pear, p)] lofted; the ring axis follows the path unless axes gives it per row.
    Returns the first face index."""
    cs = [Vector(r[0]) for r in rows]
    rings = []
    for i, (c, w, t, b, pear, p) in enumerate(rows):
        ax = axes[i] if axes else cs[min(i + 1, len(cs) - 1)] - cs[max(i - 1, 0)]
        rings.append(_ring(cs[i], ax, w, t, b, pear, p, n))
    first = len(mb.faces)
    ids = mb.loft(rings, ws, cols, cap0=cap0)
    if apex is not None:
        mb.fan(ids[-1], Vector(apex), ws[-1], apex_col or cols[-1])
    return first


def _paint(mb, first, fn, part):
    for fi in range(first, len(mb.faces)):
        vs = [mb.verts[i] for i in mb.faces[fi]]
        c = sum(vs, Vector()) / len(vs)
        nrm = (vs[1] - vs[0]).cross(vs[2] - vs[0])
        if nrm.length > 1e-12:
            nrm.normalize()
        k = fn(c, nrm, part, mb.fcol[fi])
        if k:
            mb.fcol[fi] = k


def _trunk_w(sp, y):
    t = min(max((y - sp["chest_y"]) / (sp["hip_y"] - sp["chest_y"]), 0.0), 1.0)
    t = min(max(0.5 + (t - 0.5) * 1.6, 0.0), 1.0)
    return {"Chest": 1 - t, "Hips": t} if 0 < t < 1 else ({"Chest": 1.0} if t <= 0 else {"Hips": 1.0})


_W = {"CN": {"Chest": 0.5, "Neck": 0.5}, "N": {"Neck": 1.0}, "NH": {"Neck": 0.6, "Head": 0.4},
      "HT": {"Hips": 0.5, "Tail1": 0.5}, "T1": {"Tail1": 1.0}, "TT": {"Tail1": 0.5, "Tail2": 0.5}, "T2": {"Tail2": 1.0}}


def _head_eyes(sp, mb, hr):
    """Eyes on the head surface (row f between two head rings, theta up from the side), slightly proud of it."""
    f, th, r = sp["eye"]
    i0 = min(int(f), len(hr) - 2)
    k = f - i0
    a, b = hr[i0], hr[i0 + 1]
    c = Vector(a[0]).lerp(Vector(b[0]), k)
    ax = (Vector(b[0]) - Vector(a[0])).normalized()
    lw, lt, p = (a[i] + (b[i] - a[i]) * k for i in (1, 2, 5))
    side, up = _frame(ax)
    if side.x < 0:
        side = -side
    tr = math.radians(th)
    pt = c + side * (lw * rc._se(math.cos(tr), p)) + up * (lt * rc._se(math.sin(tr), p))
    d = pt - c
    nrm = (d - ax * d.dot(ax)).normalized()
    u1 = nrm.cross(ax).normalized()
    u2 = nrm.cross(u1).normalized()
    for s in (1.0, -1.0):
        q = [pt + nrm * 0.003 + dd for dd in (u1 * r, u2 * r * 0.8, -u1 * r, -u2 * r * 0.8)]
        q = [Vector((v.x * s, v.y, v.z)) for v in q]
        _quad(mb, q, {"Head": 1.0}, "eye", Vector((nrm.x * s, nrm.y, nrm.z)))


def _quad_mesh(sp, mb):
    paint = sp["paint"]
    # trunk + neck, one loft rump -> withers -> neck
    rows = sp["trunk"] + sp["neck"]
    lr = [((0, y, z), w, t, b, pear, p) for y, z, w, t, b, pear, p, _k, _th in rows]
    ws = [_trunk_w(sp, y) if k == "T" else _W[k] for y, _z, _w, _t, _b, _pe, _p, k, _th in rows]
    axes = [Vector((0, -math.cos(math.radians(th)), math.sin(math.radians(th)))) for *_r, th in rows]
    first = _loft(mb, lr, 12, ws, ["coat"] * (len(lr) - 1), cap0="coat",
                  apex=Vector(lr[-1][0]) + axes[-1] * lr[-1][2] * 0.6, axes=axes)
    _paint(mb, first, paint, "body")
    # head: poll -> nose
    hd = sp["head"]
    hr = [((0, y, z), w, t, b, 0.0, p) for y, z, w, t, b, p, _c in hd]
    first = _loft(mb, hr, 10, [{"Head": 1.0}] * len(hr), [r[-1] for r in hd[1:]], cap0=hd[0][-1],
                  apex=(0,) + sp["nose"], apex_col=hd[-1][-1])
    _paint(mb, first, paint, "head")
    _head_eyes(sp, mb, hr)
    # ears, horns, beard
    if sp.get("ears"):
        e = sp["ears"]
        for s in (1.0, -1.0):
            er = [((s * c[0], c[1], c[2]), w, t, t, 0.0, 2.0) for c, w, t in e["rows"]]
            _loft(mb, er, 6, [{"Head": 1.0}] * len(er), [e["col"]] * (len(er) - 1), cap0=e["col"],
                  apex=(s * e["tip"][0], e["tip"][1], e["tip"][2]), apex_col=e["col"])
    if sp.get("horns"):
        h = sp["horns"]
        for s in (1.0, -1.0):
            rr = [((s * c[0], c[1], c[2]), r, r, r, 0.0, 2.0) for c, r in h["rows"]]
            _loft(mb, rr, 6, [{"Head": 1.0}] * len(rr), ["horn"] * (len(rr) - 1), cap0="horn",
                  apex=(s * h["tip"][0], h["tip"][1], h["tip"][2]), apex_col="horn")
    if sp.get("beard"):
        bd = sp["beard"]
        rr = [(c, r, r, r, 0.0, 2.0) for c, r in bd["rows"]]
        _loft(mb, rr, 5, [{"Head": 1.0}] * len(rr), ["dark"] * (len(rr) - 1), cap0="dark", apex=bd["tip"],
              apex_col="dark")
    # tail
    tl = sp["tail"]
    rr = [((0,) + c, r, r, r, 0.0, 2.0) for c, r, _col, _k in tl["rows"]]
    _loft(mb, rr, 6, [_W[k] for _c, _r, _col, k in tl["rows"]], [row[2] for row in tl["rows"][1:]],
          cap0=tl["rows"][0][2], apex=(0,) + tl["tip"][0], apex_col=tl["tip"][1])
    # legs
    for leg, L, x, parent in _legs(sp):
        names = _leg_names(leg)
        P = [Vector((x,) + p) for p in L["pts"]]
        lr, ws = [], []
        for seg, t, w, fr, bk, _col in L["rows"]:
            lr.append((P[seg].lerp(P[seg + 1], t), w, fr, bk, 0.0, 2.0))
            if seg == 0:
                ws.append({parent: 0.35, names[0]: 0.65} if t < 0.5 else {names[0]: 1.0})
            elif t < 0.08:
                ws.append({names[seg - 1]: 0.5, names[seg]: 0.5})
            else:
                ws.append({names[seg]: 1.0})
        cols = [row[5] for row in L["rows"][1:]]
        foot = P[3]
        if L["end"] == "paw":
            dy, dz = L["paw"]
            apex = foot + Vector((0, dy, dz))
        else:
            apex = lr[-1][0] + Vector((0, -0.2 * lr[-1][2], -lr[-1][2] * 0.6))
        first = _loft(mb, lr, 8, ws, cols, cap0=L["rows"][0][5], apex=apex, apex_col=L["rows"][-1][5])
        _paint(mb, first, paint, "leg")
        if L["end"] == "hoof":                         # cloven hoof: two toes from the coronet down to the ground
            tc = L["toe"]
            cor = lr[-1][0]
            for s in (1.0, -1.0):
                c0 = cor + Vector((s * tc["dx"], 0.0, 0.0))
                c1 = Vector((c0.x, foot.y - tc["gf"] * 0.4, 0.006))
                tip = Vector((c0.x, foot.y - tc["fwd"], 0.004))
                tr = [(c0, tc["w"], tc["f"], tc["b"], 0.0, 2.0), (c1, tc["w"] * 1.1, tc["gf"], tc["b"], 0.0, 2.0)]
                _loft(mb, tr, 5, [{names[2]: 1.0}] * 2, ["dark"], cap0="dark", apex=tip, apex_col="dark")


def _bird_mesh(mb):
    body = [((0, -0.125, 0.29), 0.035, 0.04), ((0, -0.09, 0.27), 0.07, 0.085), ((0, -0.01, 0.255), 0.08, 0.09),
            ((0, 0.07, 0.265), 0.065, 0.07), ((0, 0.11, 0.285), 0.035, 0.04)]
    _tube(mb, body, 8, [{"Body": 1.0}] * 4 + [{"Body": 0.6, "Tail1": 0.4}], ["gold", "feather", "feather", "feather"],
          cap0="gold", apex=(0, 0.125, 0.30), apex_col="feather")
    neck = [((0, -0.085, 0.29), 0.035, 0.04), ((0, -0.10, 0.34), 0.028, 0.03), ((0, -0.115, 0.38), 0.024, 0.026)]
    _tube(mb, neck, 6, [{"Body": 0.5, "Neck": 0.5}, {"Neck": 1.0}, {"Neck": 0.5, "Head": 0.5}], ["gold", "gold"],
          cap0="gold")
    head = [((0, -0.11, 0.395), 0.026, 0.028), ((0, -0.14, 0.40), 0.024, 0.026), ((0, -0.165, 0.395), 0.012, 0.012)]
    _tube(mb, head, 6, [{"Head": 1.0}] * 3, ["feather", "beak"], cap0="feather", apex=(0, -0.19, 0.39), apex_col="beak")
    comb = [((0, -0.105, 0.425), 0.005, 0.02), ((0, -0.13, 0.43), 0.005, 0.024), ((0, -0.155, 0.42), 0.004, 0.015)]
    _tube(mb, comb, 4, [{"Head": 1.0}] * 3, ["comb", "comb"], cap0="comb", apex=(0, -0.165, 0.41), apex_col="comb")
    wattle = [((0, -0.155, 0.38), 0.006, 0.01), ((0, -0.155, 0.36), 0.005, 0.008)]
    _tube(mb, wattle, 4, [{"Head": 1.0}] * 2, ["comb"], cap0="comb", apex=(0, -0.153, 0.345), apex_col="comb")
    _eyes(mb, (0.025, -0.135, 0.405, 0.006), {"Head": 1.0})
    tail = [((0, 0.10, 0.29), 0.02, 0.035), ((0, 0.14, 0.36), 0.016, 0.05), ((0, 0.165, 0.42), 0.01, 0.04)]
    _tube(mb, tail, 6, [{"Body": 0.5, "Tail1": 0.5}, {"Tail1": 1.0}, {"Tail1": 1.0}], ["dark", "dark"], cap0="dark",
          apex=(0, 0.17, 0.46), apex_col="dark")
    for s in (1.0, -1.0):
        wing = [((s * 0.072, -0.06, 0.28), 0.01, 0.03), ((s * 0.078, 0.0, 0.275), 0.014, 0.05),
                ((s * 0.07, 0.07, 0.28), 0.01, 0.035)]
        _tube(mb, wing, 6, [{"Body": 1.0}] * 3, ["feather", "dark"], cap0="feather", apex=(s * 0.06, 0.1, 0.29),
              apex_col="dark")
    for S, s in (("L", 1.0), ("R", -1.0)):
        x = s * BIRD["x"]
        hip, hock, ankle = (Vector((x,) + BIRD[k]) for k in ("hip", "hock", "ankle"))
        th, sh, ft = f"Thigh_{S}", f"Shank_{S}", f"Foot_{S}"
        rows = [(hip, 0.03, 0.035), (hip.lerp(hock, 0.6), 0.022, 0.025), (hock, 0.009, 0.009),
                (hock.lerp(ankle, 0.5), 0.007, 0.007), (ankle + Vector((0, 0, 0.006)), 0.007, 0.007)]
        _tube(mb, rows, 5, [{th: 1.0}, {th: 1.0}, {th: 0.5, sh: 0.5}, {sh: 1.0}, {sh: 0.5, ft: 0.5}],
              ["feather", "feather", "beak", "beak"], cap0="feather", apex=tuple(ankle), apex_col="beak", phase=0.0)
        for toe in ((0.0, -0.06), (0.025, -0.05), (-0.025, -0.05), (0.0, 0.035)):
            tip = Vector((x + toe[0], ankle.y + toe[1], 0.004))
            side = Vector((toe[1], -toe[0], 0)).normalized() * 0.004 if toe != (0.0, 0.0) else Vector((0.004, 0, 0))
            base = ankle + Vector((0, 0, 0.002))
            _two_sided(mb, [base + side, tip, base - side, base + Vector((0, 0, 0.008))], {ft: 1.0}, "beak")


def build_mesh(sp, material):
    mb = rc.MeshBuilder(palette(sp))
    if sp is AYAM:
        _bird_mesh(mb)
    else:
        _quad_mesh(sp, mb)
    names = [b[0] for b in bones(sp) if b[4]]
    return mb.build(sp["name"], material, names)


# ================================================================== side-view kinematics
def _ik2(a, w, l1, l2, sign):
    """Joint for a two-bone limb from a to w on the side `sign` (2D cross of a->w with a->joint) of the line."""
    d = w - a
    dist = min(d.length, (l1 + l2) * 0.9999)
    base = math.atan2(d.y, d.x)
    c = (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist)
    al = math.acos(min(max(c, -1.0), 1.0))
    best = None
    for k in (1, -1):
        t = base + k * al
        j = a + Vector((math.cos(t), math.sin(t))) * l1
        if best is None or (d.x * (j - a).y - d.y * (j - a).x) * sign > 0:
            best = j
    return best


class Limb:
    """Chicken leg: thigh + shank by two-bone IK, the foot kept flat by the caller."""

    def __init__(self, upper, lower, top, joint, foot):
        self.upper, self.lower = upper, lower
        self.top, self.joint, self.foot = _v2(top), _v2(joint), _v2(foot)
        self.l1, self.l2 = (self.joint - self.top).length, (self.foot - self.joint).length
        self.reach = self.l1 + self.l2
        d = self.foot - self.top
        self.sign = 1.0 if d.x * (self.joint - self.top).y - d.y * (self.joint - self.top).x > 0 else -1.0
        self.up0, self.lo0 = _ang(self.joint - self.top), _ang(self.foot - self.joint)

    def target(self, foot, k):
        return foot

    def rots(self, top, foot, parent_pitch, k=0.0):
        j = _ik2(top, foot, self.l1, self.l2, self.sign)
        up = _wrap(_ang(j - top) - self.up0)
        lo = _wrap(_ang(foot - j) - self.lo0)
        return {self.upper: up - parent_pitch, self.lower: lo - up}, lo


class Limb3:
    """Quadruped leg: the cannon (carpus / hock -> ground) is set first, at its rest slope plus the swing fold, then
    the upper two bones reach that joint by two-bone IK with the elbow / stifle on its rest side."""

    def __init__(self, names, pts, fold):
        self.names = names
        self.p = [_v2(q) for q in pts]
        self.top, self.foot = self.p[0], self.p[3]
        self.l = [(self.p[i + 1] - self.p[i]).length for i in range(3)]
        self.a0 = [_ang(self.p[i + 1] - self.p[i]) for i in range(3)]
        d, j = self.p[2] - self.p[0], self.p[1] - self.p[0]
        self.sign = 1.0 if d.x * j.y - d.y * j.x > 0 else -1.0
        self.fold = fold
        self.reach = self.l[0] + self.l[1]

    def target(self, foot, k):
        """Carpus / hock position for a foot at `foot` with the cannon folded by k (0..1) of the swing fold."""
        a = math.radians(self.a0[2] + self.fold * k)
        return foot - Vector((math.cos(a), math.sin(a))) * self.l[2]

    def rots(self, top, foot, parent_pitch, k=0.0):
        p2 = self.target(foot, k)
        p1 = _ik2(top, p2, self.l[0], self.l[1], self.sign)
        d1 = _wrap(_ang(p1 - top) - self.a0[0])
        d2 = _wrap(_ang(p2 - p1) - self.a0[1])
        d3 = self.fold * k
        n = self.names
        return {n[0]: d1 - parent_pitch, n[1]: d2 - d1, n[2]: d3 - d2}, d3


def limbs(sp):
    if sp is AYAM:
        out = {}
        for S, s in (("L", 1.0), ("R", -1.0)):
            out[S] = Limb(f"Thigh_{S}", f"Shank_{S}", BIRD["hip"], BIRD["hock"], BIRD["ankle"])
        return out
    return {leg: Limb3(_leg_names(leg), L["pts"], L["fold"]) for leg, L, _x, _p in _legs(sp)}


def _rest(sp):
    return {b[0]: (_v2(b[1]), _v2(b[2])) for b in bones(sp)}


def _chain(sp, p, chain, rel):
    """Side-view position of rest point p carried by the bones in chain (root first) turned by rel (deg)."""
    rest = _rest(sp)
    q = _v2(p)
    for b in reversed(chain):
        piv = rest[b][0]
        q = _rot(q - piv, rel.get(b, 0.0)) + piv
    return q


def _gait_foot(lb, u, duty, stride, lift):
    """Foot target (side view, body frame) at cycle fraction u: planted and drifting back, then swung forward."""
    if u < duty:
        t = u / duty
        return lb.foot + Vector((stride * (t - 0.5), 0.0))
    t = (u - duty) / (1 - duty)
    return lb.foot + Vector((stride * (0.5 - _s(t)), lift * math.sin(math.pi * t)))


def _gait_fold(u, duty):
    """How far the swinging cannon is folded (0 planted, 1 mid-swing)."""
    return 0.0 if u < duty else math.sin(math.pi * (u - duty) / (1 - duty))


def _leg_chain(sp, k):
    return ["Body"] if sp is AYAM else (["Hips", "Chest"] if k.startswith("F") else ["Hips"])


def _legs_pose(sp, feet, trunk, extra=0.0, folds=None):
    """Leg rotations putting every foot on its target with the trunk bones turned by trunk {bone: deg}; the body dips
    (dz < 0) when a leg would over-reach, then by extra (breathing, grazing)."""
    lbs = limbs(sp)
    folds = folds or {}
    tops = {k: _chain(sp, lb.top, _leg_chain(sp, k), trunk) for k, lb in lbs.items()}
    dz = 0.0
    for k, lb in lbs.items():
        tg = lb.target(feet[k], folds.get(k, 0.0))
        h = tg.x - tops[k].x
        room = lb.reach * REACH
        dz = min(dz, math.sqrt(max(room * room - h * h, 0.0)) - (tops[k].y - tg.y))
    dz += extra
    r = {}
    for k, lb in lbs.items():
        rr, lo = lb.rots(tops[k] + Vector((0.0, dz)), feet[k], sum(trunk.get(b, 0.0) for b in _leg_chain(sp, k)),
                         folds.get(k, 0.0))
        r.update(rr)
        if sp is AYAM:
            r[f"Foot_{k}"] = -lo                 # toes flat on the ground
    return r, dz


def _graze_neck(sp, target_z, head_bend, trunk):
    """Smallest neck bend (deg) that brings the muzzle / beak tip down to target_z, the head bent head_bend more and
    the trunk turned by trunk, with the tip kept out in front of the front feet (11 Dec: bending on past that tucked
    the head under the chest)."""
    chain = (["Body"] if sp is AYAM else ["Hips", "Chest"]) + ["Neck", "Head"]
    tip = (0, -0.19, 0.39) if sp is AYAM else (0,) + sp["nose"]
    front = min(lb.foot.x for lb in limbs(sp).values()) - 0.03
    best = (9.0, 0.0)
    for i in range(0, 241):
        m = i * 0.5
        q = _chain(sp, tip, chain, dict(trunk, Neck=m, Head=head_bend))
        if q.x > front:
            break
        if q.y <= target_z:
            return m
        best = min(best, (q.y, m))
    return best[1]


def _to_pose(arm, rots, off):
    pose = {}
    body = "Body" if "Body" in arm.pose.bones else "Hips"
    for pb in arm.pose.bones:
        b = pb.name
        r = rots.get(b, (0.0, 0.0, 0.0))
        if not isinstance(r, tuple):
            r = (r, 0.0, 0.0)
        loc = rc.local_offset(arm, b, (0.0, off[0], off[1])) if b == body else (0.0, 0.0, 0.0)
        pose[b] = (rc.local_quat(arm, b, r), loc)
    return pose


def walk_frames(sp):
    return sp["walk"]["frames"]


def stride(sp):
    w = sp["walk"]
    duty = 0.6 if sp is AYAM else 0.65
    return w["speed"] * duty * w["frames"] / rc.FPS, duty


def _held(sp, f):
    """JC 11 Dec ("bisa dipegang juga, tapi mereka ga ngapa-ngapain"): picked up, it just hangs there. The dog is lifted
    under the armpits like the cat: body hanging nose up, front legs over the holder's thumbs, hind legs and tail
    hanging, looking at the player. A chicken is held level round its wings: legs tucked back, toes curled, looking
    round."""
    w = 2 * math.pi * f / FRAMES["Held"]
    if sp is AYAM:
        r = {"Neck": (6 * math.sin(w), 0.0, 18 * math.sin(w)), "Head": (-4 * math.sin(w), 0.0, 12 * math.sin(w + 0.6)),
             "Tail1": (-10.0, 0.0, 0.0)}
        for S in ("L", "R"):
            r[f"Thigh_{S}"] = (25.0, 0.0, 0.0)
            r[f"Shank_{S}"] = (10.0, 0.0, 0.0)
            r[f"Foot_{S}"] = (70.0, 0.0, 0.0)
        return r
    r = {"Root": (-78.0, 0.0, 0.0), "Hips": (0.0, 0.0, 2 * math.sin(w)), "Chest": (0.0, 0.0, -2 * math.sin(w)),
         # head turned off to one side, looking round: kept out of the middle of the holder's view
         "Neck": (20.0, 0.0, 45.0 + 4 * math.sin(w)), "Head": (25.0, 0.0, 25.0 + 6 * math.sin(w + 1.0)),
         "Tail1": (60.0, 0.0, 6 * math.sin(w)), "Tail2": (10.0, 0.0, 6 * math.sin(w - 0.7))}
    for S, s in (("L", 1.0), ("R", -1.0)):
        r[f"Upper_F{S}"] = (35.0, 0.0, -s * 15.0)
        r[f"Lower_F{S}"] = (10.0, 0.0, 0.0)
        r[f"Cannon_F{S}"] = (25.0, 0.0, 0.0)
        r[f"Upper_H{S}"] = (62.0, 0.0, s * 4.0)
        r[f"Lower_H{S}"] = (-22.0, 0.0, 0.0)
        r[f"Cannon_H{S}"] = (14.0, 0.0, 0.0)
    return r


def pose(sp, arm, take, f):
    if take == "Held":
        return _to_pose(arm, _held(sp, f), (0.0, 0.0))
    lbs = limbs(sp)
    rest_feet = {k: lb.foot for k, lb in lbs.items()}
    bird = sp is AYAM
    if take == "Walk":
        n = walk_frames(sp)
        st, duty = stride(sp)
        ph = BIRD_PHASE if bird else QUAD_PHASE
        us = {k: (f / n + ph[k]) % 1.0 for k in lbs}
        feet = {k: _gait_foot(lbs[k], us[k], duty, st, sp["walk"]["lift"]) for k in lbs}
        folds = {k: _gait_fold(us[k], duty) for k in lbs}
        w = 2 * math.pi * f / n
        r, dz = _legs_pose(sp, feet, {}, folds=folds)
        if bird:
            r["Neck"] = (8 * math.sin(2 * w), 0.0, 0.0)          # the head nods with every step
            r["Head"] = (-8 * math.sin(2 * w), 0.0, 0.0)
            r["Body"] = (0.0, 0.0, 4 * math.sin(w))
            r["Tail1"] = (4 * math.sin(2 * w), 0.0, 0.0)
        else:
            r["Neck"] = (3 * math.sin(2 * w), 0.0, 2 * math.sin(w))
            r["Head"] = (-2 * math.sin(2 * w), 0.0, 0.0)
            r["Hips"] = (0.0, 0.0, 2 * math.sin(w))
            r["Chest"] = (0.0, 0.0, -3 * math.sin(w))
            r["Tail1"] = (6.0, 0.0, 10 * math.sin(w))
            r["Tail2"] = (0.0, 0.0, 8 * math.sin(w - 0.7))
        return _to_pose(arm, r, (0.0, dz))
    n = FRAMES[take]
    w = 2 * math.pi * f / n
    if take == "Idle":
        dz = -0.004 * (0.5 + 0.5 * math.sin(2 * w)) * (2.5 if not bird else 1.0)
        r, dz = _legs_pose(sp, rest_feet, {}, dz)
        look = 25 * math.sin(w) * _s(abs(math.sin(w)) * 3)
        r["Neck"] = (4 * math.sin(w * 2), 0.0, look * 0.5)
        r["Head"] = (0.0, 0.0, look * 0.6)
        r["Tail1"] = ((15.0 if bird else 4.0), 0.0, (3 if bird else 18) * math.sin(3 * w))
        r["Tail2"] = (0.0, 0.0, 14 * math.sin(3 * w - 0.8))
        return _to_pose(arm, r, (0.0, dz))
    # Graze: down over 0.6 s, graze / sniff / peck, up again in the last 0.6 s
    k = _s(f / 18.0) * (1 - _s((f - (n - 18)) / 18.0))
    pitch = 22.0 * k if bird else 0.0
    trunk = {"Body": pitch} if bird else {"Chest": sp["graze_chest"] * k}
    head_bend = (10.0 if bird else 30.0) * k
    reach = _graze_neck(sp, sp["graze_reach"], head_bend, trunk) if k > 1e-4 else 0.0
    if bird:
        peck = 0.5 - 0.5 * math.cos(w * 8)               # eight pecks
        neck = reach * k * (0.75 + 0.25 * peck)
    else:
        neck = reach * k
    dz = -0.01 * k * (0.03 if bird else 1.0)
    r, dz = _legs_pose(sp, rest_feet, trunk, dz)
    r["Neck"] = (neck, 0.0, (0 if bird else 6) * math.sin(w))
    r["Head"] = (head_bend + (0 if bird else 4 * math.sin(w * 6)) * k, 0.0, 0.0)
    if bird:
        r["Body"] = (pitch, 0.0, 0.0)
        r["Tail1"] = (-pitch * 0.6, 0.0, 0.0)
    else:
        r["Chest"] = (trunk["Chest"], 0.0, 0.0)
        r["Tail1"] = (4.0, 0.0, 20 * math.sin(2 * w))
        r["Tail2"] = (0.0, 0.0, 14 * math.sin(2 * w - 0.8))
    return _to_pose(arm, r, (0.0, dz))


def build_actions(sp, arm):
    for take in takes(sp):
        n = walk_frames(sp) if take == "Walk" else FRAMES[take]
        rc.key_action(arm, take, n, lambda f, t=take: pose(sp, arm, t, f))


def walk_speed(sp):
    return sp["walk"]["speed"]
