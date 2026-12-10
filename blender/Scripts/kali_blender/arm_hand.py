"""Realistic hand + forearm skin for SK_PlayerArms (9 Dec, JC): the arm_source mesh placed on the tool grip, a bone per
phalanx (thumb: metacarpal too), the grip solved round the shaft, finger poses as joint angles inside human ranges,
and the skin weights.

Angles are degrees from the source pose (a relaxed, nearly flat hand): fingers (mcp, spread, pip, dip), thumb
(cmc, abd, mcp, ip). Flexion curls toward the palm; spread > 0 turns a finger toward the thumb; thumb cmc flexes it
across the palm, abd lifts it away from the palm (palmar abduction): together they oppose it.
Everything here works in Blender world space at the rig's rest (the hand in its grip).
"""
import math

from mathutils import Matrix, Vector

from . import arm_source as S

FINGERS = ("Index", "Middle", "Ring", "Pinky")
CHAINS = ("Thumb",) + FINGERS
GRIP_R = 0.016                    # shaft radius the grip is solved round (tool grips are 0.011 - 0.020)
MCP_W = 0.008                     # the shaft crosses the palm this far before the middle knuckle (power grip)
MCP_AXIS = 0.034                  # knuckle joint centres this far from the shaft axis (the proximal phalanges lie tangent on it)
LIMITS = {"finger": ((-20, 90), (-20, 20), (0, 105), (-5, 80)),      # mcp, spread, pip, dip
          "Thumb": ((-15, 55), (-10, 70), (-10, 60), (-15, 80))}     # cmc, abd, mcp, ip
RADII = {"finger": (0.0112, 0.0096, 0.0084), "Thumb": (0.0130, 0.0112, 0.0096)}   # skin radius along each bone (9 Dec v3: measured on the skinned mesh, the old ones sank 5 mm into handles)
# joint blend half widths (m) for the skin weights: at each bone's head, then forearm / elbow
BLEND = {"finger": (0.010, 0.007, 0.006), "Thumb": (0.016, 0.010, 0.007)}
WRIST_BLEND, ELBOW_BLEND = 0.028, 0.035          # a wide wrist band: the forearm twist spreads, no pinch
WRAP_DEG = 150.0                  # a closed finger reaches this far round the handle from its knuckle
WEB_SMOOTH = 6                    # surface smoothing passes over the hand weights
WEB_SOFT = 0.004                  # m: segments this much farther than the nearest still share the vertex


def limits(c):
    return LIMITS["Thumb" if c == "Thumb" else "finger"]


def clamp(c, ang):
    return tuple(min(max(a, lo), hi) for a, (lo, hi) in zip(ang, limits(c)))


def bone_names(side, c):
    return [f"{side}_{c}{k}" for k in (1, 2, 3)]


def _smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def _seg_dist(p, a, b):
    ab = b - a
    t = min(max((p - a).dot(ab) / ab.length_squared, 0.0), 1.0)
    return (p - (a + ab * t)).length


def source_axes(side, joints, wrist):
    """(thumb side, back, knuckles) of the source hand; the same hand rule as player_arms.knuckle_dir."""
    a = (joints["Index"][0] - joints["Pinky"][0]).normalized()
    w = joints["Middle"][0] - wrist
    w = (w - a * w.dot(a)).normalized()
    b = w.cross(a) if side == "R" else a.cross(w)
    return a, b, w


class Hand:
    """One side: the source skin rigidly placed so its palm lies on the shaft, open-pose joints, the solved grip."""

    def __init__(self, side, origin, across, back, wdir, shaft):
        self.side = side
        verts, self.faces, J, W, E = S.load(side)
        a_s, b_s, w_s = source_axes(side, J, W)
        rot = Matrix((across, back, wdir)).transposed() @ Matrix((a_s, b_s, w_s))     # source axes -> hand axes
        self.a, self.b, self.w, self.shaft, self.o = across, back, wdir, shaft, origin
        # wrist along the knuckle axis: the shaft crosses MCP_W before the middle knuckle
        wd = MCP_W - (rot @ (J["Middle"][0] - W)).dot(wdir)
        palm = [v for v in verts if (v - W).dot(w_s) > 0.015 and (v - J["Middle"][0]).dot(w_s) < -0.005][::3]
        mcps = [J[c][0] for c in FINGERS]

        def place(tilt, roll):
            """(cost, translation, rotation): the hand tilted about the knuckle row / rolled about the knuckle axis,
            lowered until the palm touches the shaft; cost = the knuckle row off MCP_AXIS from the shaft axis."""
            r = (Matrix.Rotation(math.radians(roll), 3, wdir) @ Matrix.Rotation(math.radians(tilt), 3, across)) @ rot
            lo, hi = 0.0, 0.12
            for _i in range(16):                   # binary search: how far over the shaft the wrist sits
                u = (lo + hi) / 2
                t = origin + back * u + wdir * wd - r @ W
                if min(self.dist(r @ v + t) for v in palm) < GRIP_R + 0.001:
                    lo = u
                else:
                    hi = u
            t = origin + back * hi + wdir * wd - r @ W
            return sum((self.dist(r @ m + t) - MCP_AXIS) ** 2 for m in mcps), t, r
        _c, t, rot = min((place(ti, ro) for ti in range(-40, 41, 4) for ro in range(-20, 21, 5)),
                         key=lambda x: x[0])
        self.H = Matrix.Translation(t) @ rot.to_4x4()                                   # source -> world (open hand)
        self.verts = [self.H @ v for v in verts]
        self.wrist, self.elbow = self.H @ W, self.H @ E
        # shaft axis -> knuckle row: a handle thicker / thinner than GRIP_R sits that much further from / nearer to
        # the knuckles (9 Dec v3: along the palm normal, 57 deg off, the index flipped straight past 23 mm)
        def across_shaft(p):
            return ((p - origin) - shaft * (p - origin).dot(shaft)).normalized()
        mc = sum((self.H @ J[c][0] for c in FINGERS), Vector()) / len(FINGERS)
        pc = sum((self.H @ v for v in palm), Vector()) / len(palm)
        self.knuckle_n = across_shaft(mc)
        self.thick_n = (across_shaft(mc) + across_shaft(pc)).normalized()   # a thick handle pushes the palm out too
        self.o0 = origin.copy()
        upper = [v for v in verts if 1.165 <= v.z < 1.195]
        self.upper_c = self.H @ (sum(upper, Vector()) / len(upper))
        self.open = {c: [self.H @ p for p in J[c]] for c in CHAINS}
        self.axes = {}
        for c in CHAINS:
            p = self.open[c]
            ys = [(p[k + 1] - p[k]).normalized() for k in range(3)]
            if c == "Thumb":                       # the thumb nail faces half way between the back and the radial side
                t0 = across + back
                tb = [(t0 - y * t0.dot(y)).normalized() for y in ys]
                flex = [tb[k].cross(ys[k]).normalized() for k in range(3)]
                second = ys[0].cross(-back).normalized()               # palmar abduction
            else:
                flex = [back.cross(y).normalized() for y in ys]
                second = ys[0].cross(across).normalized()              # spread toward the thumb
            self.axes[c] = (flex, second)
        self._grips = {}
        self.grip = self.solve_grip(GRIP_R)
        self.rest = {c: self.fk(c, self.grip[c]) for c in CHAINS}

    def grip_shift(self, radius):
        """Where the axis of a handle of this radius sits in the hand, from the GRIP_R axis the hand was placed on
        (9 Dec v3: a thin spoon handle lies deeper in the finger crease, not GRIP_R - r off it; a thick barrel sits out)."""
        d = GRIP_R - round(radius * 2000) / 2000
        return (self.knuckle_n if d > 0 else self.thick_n) * d

    def solve_grip(self, radius):
        """{chain: angles} closing the hand round a handle of this radius lying against the palm (grip_shift) (cached
        per 0.5 mm)."""
        key = round(radius * 2000)
        if key not in self._grips:
            self.radius, g = key / 2000, {}
            self.o = self.o0 + self.grip_shift(self.radius)
            for c in FINGERS:
                g[c] = self._solve_finger(c)
            self._index = g["Index"]
            g["Thumb"] = self._solve_thumb()
            self.o = self.o0
            self._grips[key] = g
        return self._grips[key]

    def solve_fit(self, shift_r, radii):
        """{chain: angles} round a handle whose axis sits where grip_shift(shift_r) puts it, each chain closing on its
        own radius (10 Dec: tool_grips.fit_fingers loosens one finger at a time until its skin clears the tool mesh)."""
        self.o, g = self.o0 + self.grip_shift(shift_r), {}
        for c in FINGERS:
            self.radius = radii[c]
            g[c] = self._solve_finger(c)
        self._index = g["Index"]
        self.radius = radii["Thumb"]
        g["Thumb"] = self._solve_thumb()
        self.o = self.o0
        return g

    def skin_depth(self, pose, depth):
        """{"palm" / finger bone: deepest depth(p) over its skin} with the fingers in pose: the bind skin moved by its
        finger bones (linear blend, as Unity skins it); each vertex counts for the bone that carries it most."""
        if not hasattr(self, "_groups"):
            _v, _f, weights, _n = self.skin(0.26)        # weights only: fore_len stretches forearm vertices alone
            own = {n: c for c in CHAINS for n in bone_names(self.side, c)}
            self._groups = {}
            for i, w in enumerate(weights):
                b = max(w, key=w.get)
                g = b if b in own else ("palm" if b == f"{self.side}_Hand" else None)
                if g:
                    self._groups.setdefault(g, []).append((self.verts[i], w))
        moved = {}
        for c in CHAINS:
            bones, _tip = self.fk(c, clamp(c, pose[c]))
            for name, (h, R), p0 in zip(bone_names(self.side, c), bones, self.open[c]):
                moved[name] = (p0, R, h)
        out = {}
        for g, items in self._groups.items():
            worst = 0.0
            for v, w in items:
                p = Vector()
                for b, x in w.items():
                    p0, R, h = moved.get(b, (v, None, v))
                    p += (h + R @ (v - p0) if R is not None else v) * x
                worst = max(worst, depth(p))
            out[g] = worst
        return out

    # ------------------------------------------------------------ kinematics
    def dist(self, p):
        d = p - self.o
        return (d - self.shaft * d.dot(self.shaft)).length

    def fk(self, c, ang):
        """([(head, R)] for the chain's 3 bones, tip); R = rotation from the open pose (world)."""
        p, (flex, second) = self.open[c], self.axes[c]
        R, head, out = Matrix.Identity(3), p[0].copy(), []
        for k in range(3):
            if k == 0:
                j = (Matrix.Rotation(math.radians(ang[1]), 3, second)
                     @ Matrix.Rotation(math.radians(ang[0]), 3, flex[0]))
            else:
                j = Matrix.Rotation(math.radians(ang[k + 1]), 3, flex[k])
            R = R @ j
            out.append((head, R.copy()))
            head = head + R @ (p[k + 1] - p[k])
        return out, head

    def _points(self, c, ang):
        """(point, skin radius) samples along the palm side of a posed chain."""
        bones, tip = self.fk(c, ang)
        heads = [h for h, _r in bones] + [tip]
        radii = RADII["Thumb" if c == "Thumb" else "finger"]
        pts = []
        for k in range(3):
            for t in ((0.5, 1.0) if k < 2 else (0.35, 0.7)):
                pts.append((heads[k].lerp(heads[k + 1], t), radii[k]))
        return pts

    def _finger_cost(self, c, mcp, pip):
        ang = (mcp, 0.0, pip, 0.7 * pip)
        cost = 0.0
        pts = self._points(c, ang)
        for k, (q, r) in enumerate(pts):
            gap = self.dist(q) - (self.radius + r)
            cost += gap * gap * (0.3 if k < 2 else 1.0) + (max(0.0, -gap - 0.001) ** 2) * 60
        wrap = self._around(self.open[c][0], pts[-1][0])   # the finger goes round the handle, not along it
        cost += max(0.0, WRAP_DEG - wrap) ** 2 * 2e-7
        # 11 Dec (JC: "jari masih distorsi"): the 1e-8 alone let every index bend back 9 - 20 deg at the knuckle, and a
        # finger with no handle in reach stuck out straight from a 90 deg knuckle (#13 / #20 left index). A gripping
        # knuckle flexes, and the middle joint curls with it.
        cost += max(0.0, -mcp) ** 2 * 1e-8 + max(0.0, -mcp - 6.0) ** 2 * 1e-5     # a few deg back is a flat index
        return cost + max(0.0, mcp - pip - 30.0) ** 2 * 1e-6

    def _around(self, a, b):
        """Degrees round the grip axis from point a to point b."""
        def flat(p):
            d = p - self.o
            return d - self.shaft * d.dot(self.shaft)
        fa, fb = flat(a), flat(b)
        return math.degrees(fa.angle(fb)) if fa.length > 1e-6 and fb.length > 1e-6 else 0.0

    def _solve_finger(self, c):
        best = min((self._finger_cost(c, m, p), m, p) for m in range(-10, 91, 4) for p in range(0, 106, 4))
        _c, m, p = best
        for step in (2.0, 1.0, 0.5):
            moved = True
            while moved:
                moved = False
                for dm, dp in ((step, 0), (-step, 0), (0, step), (0, -step)):
                    cand = (self._finger_cost(c, m + dm, p + dp), m + dm, p + dp)
                    if cand[0] < best[0] - 1e-12:
                        best, m, p, moved = cand, m + dm, p + dp, True
        return clamp(c, (m, 0.0, p, 0.7 * p))

    def _thumb_cost(self, ang):
        bs, tip = self.fk("Index", self._index)
        idx = [h for h, _r in bs] + [tip]
        cost = 0.0
        pts = self._points("Thumb", ang)
        for k, (q, r) in enumerate(pts):
            gap = self.dist(q) - (self.radius + r)
            if k >= 2:                                 # the far thumb rests on the shaft
                cost += gap * gap
            cost += (max(0.0, -gap - 0.001) ** 2) * 60
            for i in range(3):                         # and never sinks into the index finger
                d = _seg_dist(q, idx[i], idx[i + 1]) - (r + RADII["finger"][i])
                cost += (max(0.0, -d) ** 2) * 60
        tip = pts[-1][0]
        cost += (_seg_dist(tip, idx[1], idx[2]) - 0.019) ** 2 * 0.5    # tip over the index middle phalanx
        return cost

    def _solve_thumb(self):
        best = None
        for cmc in range(-15, 56, 10):
            for abd in range(-10, 71, 10):
                for mcp in range(-10, 61, 10):
                    for ip in range(-15, 81, 10):
                        c = self._thumb_cost((cmc, abd, mcp, ip))
                        if best is None or c < best[0]:
                            best = (c, [cmc, abd, mcp, ip])
        cost, q = best
        for step in (4.0, 2.0, 1.0, 0.5):
            moved = True
            while moved:
                moved = False
                for i in range(4):
                    for dv in (step, -step):
                        t = list(q)
                        t[i] += dv
                        t = list(clamp("Thumb", t))
                        ct = self._thumb_cost(t)
                        if ct < cost - 1e-12:
                            cost, q, moved = ct, t, True
        return tuple(q)

    # ------------------------------------------------------------ rig
    # 9 Dec v2 (JC): the bind pose is the source arm as it is (relaxed open hand, its own wrist and elbow); the grip is
    # animated like every other pose. Baking the grip into the bind mesh (v1) folded the skin, and every pose that
    # opened the hand tore it (edges stretched 5 - 17x).
    def bones(self):
        """[(name, head, tail, parent)] of the finger bones at bind (the open source hand)."""
        out = []
        for c in CHAINS:
            names, p = bone_names(self.side, c), self.open[c]
            for k in range(3):
                out.append((names[k], p[k], p[k + 1], names[k - 1] if k else f"{self.side}_Hand"))
        return out

    def deltas(self, pose):
        """{bone: world rotation from bind (open hand)} for pose = {chain: angles}."""
        out = {}
        for c in CHAINS:
            want, _t = self.fk(c, clamp(c, pose[c]))
            for name, (_h, R) in zip(bone_names(self.side, c), want):
                out[name] = R
        return out

    def arm_bind(self, upper_len, fore_len):
        """(shoulder, elbow, wrist) of the bind arm: the source arm with its forearm stretched to fore_len (the elbow moved
        back along it), the shoulder up its upper arm."""
        f = (self.wrist - self.elbow).normalized()
        el = self.wrist - f * fore_len
        return el + (self.upper_c - self.elbow).normalized() * upper_len, el, self.wrist.copy()

    def _stretched(self, v, fore_len):
        """v with the forearm stretched to fore_len: the hand stays, forearm points move back from the wrist in
        proportion, the upper arm moves back by the whole stretch (9 Dec v3: the source forearm is 0.2165 m, a real one
        0.26 m; too short an arm could not reach the holds)."""
        f = (self.wrist - self.elbow).normalized()
        length = (self.wrist - self.elbow).length
        along = (v - self.wrist).dot(f)                    # <= 0 on the forearm, -length at the elbow
        k = fore_len / length - 1.0
        return v + f * (max(along, -length) * k) if along < 0 else v.copy()

    # ------------------------------------------------------------ skin
    def skin(self, fore_len):
        """(bind verts, faces, weights {bone: w}, nail face flags) of the forearm + hand: the source mesh, its forearm
        stretched to fore_len."""
        s, fore, upper = self.side, f"{self.side}_Forearm", f"{self.side}_Arm"
        f_dir = (self.wrist - self.elbow).normalized()
        segs = []                                  # (label, a, b, chain, k)
        for c in CHAINS:
            p = self.open[c]
            segs.append((f"{s}_Hand", self.wrist, p[0], c, -1))
            for k, name in enumerate(bone_names(s, c)):
                segs.append((name, p[k], p[k + 1], c, k))
        raw = []
        for v in self.verts:
            wh = _smooth(((v - self.wrist).dot(f_dir) + WRIST_BLEND) / (2 * WRIST_BLEND))
            we = _smooth(((v - self.elbow).dot(f_dir) + ELBOW_BLEND) / (2 * ELBOW_BLEND))
            w = {}
            if wh > 0.0:
                w.update({b: x * wh for b, x in self._hand_weights(v, segs).items()})
            if wh < 1.0:
                w[fore] = w.get(fore, 0.0) + (1 - wh) * we
                w[upper] = w.get(upper, 0.0) + (1 - wh) * (1 - we)
            raw.append(w)
        # smooth along the surface: the skin joining two fingers (webs) shares them, so it stretches evenly instead of
        # tearing where one finger's weights meet the next
        nb = [set() for _v in self.verts]
        for f in self.faces:
            for i in f:
                nb[i].update(f)
        for _it in range(WEB_SMOOTH):
            nxt = []
            for i, w in enumerate(raw):
                if not any(b not in (fore, upper) for b in w):
                    nxt.append(w)
                    continue
                acc = {b: x * 0.5 for b, x in w.items()}
                k = 0.5 / max(1, len(nb[i]) - 1)
                for j in nb[i]:
                    if j != i:
                        for b, x in raw[j].items():
                            acc[b] = acc.get(b, 0.0) + x * k
                nxt.append(acc)
            raw = nxt
        weights = []
        for w in raw:
            top = sorted(((b, x) for b, x in w.items() if x > 1e-4), key=lambda bx: -bx[1])
            cut = top[4][1] if len(top) > 4 else 0.0           # Unity skins 4 bones: drop the 5th smoothly, no jump
            w = {b: x - cut for b, x in top[:4] if x - cut > 1e-6}
            tot = sum(w.values())
            weights.append({b: x / tot for b, x in w.items()})
        nails = [self._is_nail(f) for f in self.faces]
        return [self._stretched(v, fore_len) for v in self.verts], self.faces, weights, nails

    def _hand_weights(self, v, segs):
        """Weights of the segments near v, mixed by how near (a hard nearest-segment choice tears the webs)."""
        ds = [_seg_dist(v, sg[1], sg[2]) for sg in segs]
        d0, out = min(ds), {}
        near = segs[ds.index(d0)]
        for sg, d in zip(segs, ds):
            if sg[4] >= 0 and sg[3] != near[3]:    # never another finger: the source fingers touch, and a vertex shared
                continue                           # by two fingers stretches between them as soon as they move apart
            m = math.exp(-((d - d0) / WEB_SOFT) ** 2)
            if m > 0.02:
                for b, x in self._seg_weights(v, sg[3], sg[4]).items():
                    out[b] = out.get(b, 0.0) + x * m
        return out

    def _seg_weights(self, v, c, k):
        names = bone_names(self.side, c)
        p = self.open[c]
        bl = BLEND["Thumb" if c == "Thumb" else "finger"]
        hand = f"{self.side}_Hand"
        if k == -1:                                # palm next to this chain: blend into its first bone at the head
            y = (p[1] - p[0]).normalized()
            t = _smooth(((v - p[0]).dot(y) + bl[0]) / (2 * bl[0]))
            return {hand: 1 - t, names[0]: t}
        y = (p[k + 1] - p[k]).normalized()
        par = _smooth(1 - ((v - p[k]).dot(y) + bl[k]) / (2 * bl[k]))
        child = 0.0
        if k < 2:
            y2 = (p[k + 2] - p[k + 1]).normalized()
            child = _smooth(((v - p[k + 1]).dot(y2) + bl[k + 1]) / (2 * bl[k + 1]))
        w = {names[k]: max(0.0, 1 - par - child)}
        w[names[k - 1] if k else hand] = par
        if child:
            w[names[k + 1]] = child
        return w

    def _is_nail(self, face):
        cen = sum((self.verts[i] for i in face), Vector()) / len(face)
        for c in CHAINS:
            p = self.open[c]
            y = (p[3] - p[2]).normalized()
            if (cen - p[3]).length < 0.017 and (cen - p[3]).dot(y) > -0.016:
                n = (self.verts[face[1]] - self.verts[face[0]]).cross(self.verts[face[2]] - self.verts[face[0]])
                if n.length < 1e-12:
                    return False
                dors = (self.a + self.b) if c == "Thumb" else self.b
                dors = (dors - y * dors.dot(y)).normalized()
                lift = (cen - (p[2] + y * (cen - p[2]).dot(y))).dot(dors)
                return n.normalized().dot(dors) > 0.55 and lift > 0.004
        return False
