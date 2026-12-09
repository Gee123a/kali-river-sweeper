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
RADII = {"finger": (0.0095, 0.0088, 0.0078), "Thumb": (0.0120, 0.0105, 0.0092)}   # skin radius along each bone
# joint blend half widths (m) for the skin weights: at each bone's head, then forearm / elbow
BLEND = {"finger": (0.010, 0.007, 0.006), "Thumb": (0.016, 0.010, 0.007)}
WRIST_BLEND, ELBOW_BLEND = 0.014, 0.035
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
        self.grip = {}
        for c in FINGERS:
            self.grip[c] = self._solve_finger(c)
        self.grip["Thumb"] = self._solve_thumb()
        self.rest = {c: self.fk(c, self.grip[c]) for c in CHAINS}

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
        for k, (q, r) in enumerate(self._points(c, ang)):
            gap = self.dist(q) - (GRIP_R + r)
            cost += gap * gap * (0.3 if k < 2 else 1.0) + (max(0.0, -gap - 0.001) ** 2) * 60
        return cost + max(0.0, -mcp) ** 2 * 1e-8          # a gripping knuckle flexes, it does not bend back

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
        idx = [h for h, _r in self.fk("Index", self.grip["Index"])[0]] + [self.fk("Index", self.grip["Index"])[1]]
        cost = 0.0
        pts = self._points("Thumb", ang)
        for k, (q, r) in enumerate(pts):
            gap = self.dist(q) - (GRIP_R + r)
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
    def bones(self):
        """[(name, head, tail, parent)] at rest (the grip)."""
        out = []
        for c in CHAINS:
            names = bone_names(self.side, c)
            (bs, tip) = self.rest[c]
            heads = [h for h, _r in bs] + [tip]
            for k in range(3):
                out.append((names[k], heads[k], heads[k + 1], names[k - 1] if k else f"{self.side}_Hand"))
        return out

    def deltas(self, pose):
        """{bone: world rotation from the rest grip} for pose = {chain: angles}."""
        out = {}
        for c in CHAINS:
            want, _t = self.fk(c, clamp(c, pose[c]))
            for name, (_h, R), (_h0, G) in zip(bone_names(self.side, c), want, self.rest[c][0]):
                out[name] = R @ G.inverted()
        return out

    # ------------------------------------------------------------ skin
    def skin(self, sh, el, fore_len):
        """(rest verts, faces, weights {bone: w}, nail face flags) of the forearm + hand, the forearm laid from the
        elbow el to the wrist (stretched to fore_len) and the upper-arm stub toward the shoulder sh."""
        s, hand, fore, upper = self.side, f"{self.side}_Hand", f"{self.side}_Forearm", f"{self.side}_Arm"
        f_dir = (self.wrist - self.elbow).normalized()
        segs = []                                  # (label, a, b, chain, k)
        for c in CHAINS:
            p = self.open[c]
            segs.append((hand, self.wrist, p[0], c, -1))
            for k, name in enumerate(bone_names(s, c)):
                segs.append((name, p[k], p[k + 1], c, k))

        def frame(origin, y, x0):
            x = (x0 - y * x0.dot(y)).normalized()
            return origin, Matrix((x, y, x.cross(y))).transposed()

        so, sr = frame(self.elbow, f_dir, self.a)
        to, tr = frame(el, (self.wrist - el).normalized(), self.a)
        stretch = fore_len / (self.wrist - self.elbow).length
        uo, ur = frame(self.elbow, (self.upper_c - self.elbow).normalized(), self.a)
        vo, vr = frame(el, (sh - el).normalized(), self.a)
        X = {}
        for c in CHAINS:
            for name, (h, R), p0 in zip(bone_names(s, c), self.rest[c][0], self.open[c]):
                X[name] = (h, R, p0)

        verts, weights = [], []
        for v in self.verts:
            along = (v - self.wrist).dot(f_dir)
            wh = _smooth((along + WRIST_BLEND) / (2 * WRIST_BLEND))
            we = _smooth(((v - self.elbow).dot(f_dir) + ELBOW_BLEND) / (2 * ELBOW_BLEND))
            w = {}
            if wh > 0.0:
                w.update({b: x * wh for b, x in self._hand_weights(v, segs).items()})
            if wh < 1.0:
                w[fore] = w.get(fore, 0.0) + (1 - wh) * we
                w[upper] = w.get(upper, 0.0) + (1 - wh) * (1 - we)
            top = sorted(((b, x) for b, x in w.items() if x > 1e-4), key=lambda bx: -bx[1])
            cut = top[4][1] if len(top) > 4 else 0.0           # Unity skins 4 bones: drop the 5th smoothly, no jump
            w = {b: x - cut for b, x in top[:4] if x - cut > 1e-6}
            tot = sum(w.values())
            w = {b: x / tot for b, x in w.items()}
            # rest position: hand bones turn the open fingers into the grip; forearm / upper arm frames are laid
            # onto the rest arm (forearm stretched to fore_len, the hand end shifted with it)
            out = Vector()
            for b, x in w.items():
                if b == fore:
                    loc = sr.transposed() @ (v - so)
                    loc.y = loc.y * stretch if loc.y <= (self.wrist - self.elbow).length else \
                        loc.y + (stretch - 1) * (self.wrist - self.elbow).length
                    out += (to + tr @ loc) * x
                elif b == upper:
                    out += (vo + vr @ (ur.transposed() @ (v - uo))) * x
                elif b == hand:
                    out += v * x
                else:
                    h, R, p0 = X[b]
                    out += (h + R @ (v - p0)) * x
            verts.append(out)
            weights.append(w)
        nails = [self._is_nail(f) for f in self.faces]
        return verts, self.faces, weights, nails

    def _hand_weights(self, v, segs):
        """Weights of the segments near v, mixed by how near (a hard nearest-segment choice tears the webs)."""
        ds = [_seg_dist(v, sg[1], sg[2]) for sg in segs]
        d0, out = min(ds), {}
        for sg, d in zip(segs, ds):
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
