using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Rigging
{
    /// <summary>
    /// Feeds the first-person arms Animator (J2 / J3) from game events, so the player code stays as it is:
    /// - ToolFamily (int) follows the equipped tool; the controller's Scoop / Hook triggers then play that family's take
    ///   (scoop, rope bucket / magnet, cast net, grabber, pump, hook, harpoon),
    /// - PickUp when a tool is equipped, PutAway when waste leaves the cargo (station, Pengepul, drop box), Dump on Q,
    /// - arms and tool hidden in the excavator cab: the machine scoops, not the hand-held tool,
    /// - thrown loads (7 Dec): a tool with &lt;name&gt;_Load / _Rope children (rope buckets, magnet, cast net) keeps its root
    ///   (rope coil, hand line) in the fist; the load rides the ToolLoad bone, the rope stretches from its pivot to the
    ///   load's pivot, and a cast net's "Open" blend shape spreads it as the rope pays out.
    /// - capit revisions (7 Dec): the garden fork jabs (Stab), the snake grabber thrusts with both hands and its _Jaw
    ///   child's "Close" blend shape follows the ToolAction bone (SnakeGrab), the hand siphon is pumped with both hands
    ///   (Siphon: the left arm is shown again after KaliPlayerController hides it for -Z tools).
    /// - engine pump (7 Dec, v3): the right fist on its upright side handle, the left hand on the hose wand; the hose is
    ///   the tool's _Load child on ToolLoad, which swings it about the pump inlet so the nozzle dips and sucks (EnginePump).
    /// - per-tool grips (9 Dec): Grip_&lt;index&gt; clips hold both hands' fingers closed round what that tool puts in each
    ///   fist (player_arms / tool_grips measure every handle); the equipped tool's grip is laid over the fingers of every
    ///   take, fading out as a take opens the hand.
    /// - 9 Dec v3: each Grip_ clip also moves each hand onto that tool's handle (palm against a thicker / thinner
    ///   handle), the grip eases in over a few frames on a tool switch, and both arms reach their hand by two-bone IK
    ///   every frame (the hands ride ToolHolder, the arms are separate bones: a crossfade between two holds pulled the
    ///   wrist off the hand), the elbow kept in the plane the take gave it. The Hook family (short gancu) is held in
    ///   the right hand only.
    /// - 10 Dec: SetHoldingCat lifts the orange cat (KaliCat) with both hands (Hold_Cat take): the tool is hidden, its
    ///   grip and load are left alone, both arms show.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [DefaultExecutionOrder(100)]   // after KaliPlayerController's LateUpdate left-arm hide
    public class KaliArmsDriver : MonoBehaviour
    {
        public const string FamilyParam = "ToolFamily", PickUpTrigger = "PickUp", PutAwayTrigger = "PutAway", DumpTrigger = "Dump";
        public const string HoldCatParam = "HoldCat";
        // player_arms.CAT_SOCKET: where the held cat's Socket_Hold (armpits) sits in camera space, between both hands
        public static readonly Vector3 CatSocketInCamera = new Vector3(0f, -0.15f, 0.32f);
        public enum Family { Scoop = 0, RopeBucket = 1, CastNet = 2, Grabber = 3, Pump = 4, Hook = 5, Harpoon = 6, PoleScoop = 7, Stab = 8, SnakeGrab = 9, Siphon = 10, EnginePump = 11, Sweep = 12 }

        private static readonly int FamilyId = Animator.StringToHash(FamilyParam);
        private static readonly int PickUpId = Animator.StringToHash(PickUpTrigger);
        private static readonly int PutAwayId = Animator.StringToHash(PutAwayTrigger);
        private static readonly int DumpId = Animator.StringToHash(DumpTrigger);
        private static readonly int HoldCatId = Animator.StringToHash(HoldCatParam);
        private static readonly int PoleTakeId = Animator.StringToHash("SerokTombak");
        private static readonly int StabTakeId = Animator.StringToHash("GarpuTusuk");
        private static readonly int SnakeTakeId = Animator.StringToHash("CapitUlarJepit");
        private static readonly int SiphonTakeId = Animator.StringToHash("PompaSiphon");
        private static readonly int EngineTakeId = Animator.StringToHash("PompaMesinSedot");
        private static readonly int SweepTakeId = Animator.StringToHash("GergajiSweep");

        private Animator anim;
        private RiverGameManager gm;

        /// <summary>How each of the 20 tools is used in real life (ToolCatalog index).</summary>
        public static Family FamilyOf(int toolIndex)
        {
            switch (toolIndex)
            {
                case 5: case 9: case 16: return Family.RopeBucket;   // paint pails on a bail / rope, salvage magnet
                case 14: return Family.CastNet;                      // jala lempar
                case 3: return Family.Grabber;                       // rice paddle pinch
                case 4: return Family.Stab;                          // garden fork: quick jabs
                case 10: return Family.SnakeGrab;                    // snake grabber: two-hand thrust, jaws pinch
                case 15: return Family.Siphon;                       // hand siphon: two hands, shaken to suck
                case 18: return Family.EnginePump;                   // engine pump: two hands, the hose nozzle sucks
                case 8: return Family.Hook;                          // short hand gancu: swing into the handle, yank
                case 19: return Family.Sweep;                        // petrol twin-blade pole cutter (gergaji)
                case 11: case 13: case 17: return Family.Harpoon;    // pole tools: reach, hook / bite the rim, pull (TombakThrust)
                case 6: case 7: case 12: case 20: return Family.PoleScoop;   // pole scoops / nets / skimmer rake: held mid-pole
                default: return Family.Scoop;                        // spoon, dippers, hand nets, jumbo net
            }
        }

        private void Start()
        {
            anim = GetComponent<Animator>();
            holderBone = FindDeep(transform, "ToolHolder");
            loadBone = FindDeep(transform, "ToolLoad");     // missing on an arms prefab built before 7 Dec: no throw
            actionBone = FindDeep(transform, "ToolAction"); // missing before the capit revisions: jaws stay open
            leftArm = FindDeep(transform, "L_Arm");
            leftHand = FindDeep(transform, "L_Hand");
            hands = new[] { FindDeep(transform, "R_Hand"), leftHand };
            arms = new[] { MakeArm("R"), MakeArm("L") };
            BuildGrips();
            gm = RiverGameManager.Instance;
            if (gm == null) return;
            gm.OnEquippedToolChanged += OnEquip;
            gm.OnWasteDeposited += OnDeposit;
            gm.OnCargoDumped += OnDump;
            if (gm.EquippedTool != null) SetFamily(gm.EquippedTool.Index);
        }

        private readonly List<Renderer> hiddenInCab = new List<Renderer>();
        private readonly List<Renderer> rendererBuffer = new List<Renderer>();

        private bool holdingCat;
        private readonly List<Renderer> hiddenForCat = new List<Renderer>();

        /// <summary>KaliCat: both hands lift the cat (Hold_Cat) or let it go (back to the tool's idle).</summary>
        public void SetHoldingCat(bool held)
        {
            holdingCat = held;
            if (anim != null && anim.runtimeAnimatorController != null && anim.parameters.Any(p => p.nameHash == HoldCatId))
                anim.SetBool(HoldCatId, held);
            if (held) return;
            foreach (Renderer r in hiddenForCat) if (r != null) r.enabled = true;
            hiddenForCat.Clear();
        }

        private void LateUpdate()
        {
            if (holdingCat)
            {
                foreach (Transform bone in new[] { holderBone, loadBone })    // the tool waits out of sight
                {
                    if (bone == null) continue;
                    bone.GetComponentsInChildren(false, rendererBuffer);
                    foreach (Renderer r in rendererBuffer)
                        if (r.enabled) { r.enabled = false; hiddenForCat.Add(r); }
                }
                if (leftArm != null) leftArm.localScale = Vector3.one;
                if (leftHand != null) leftHand.localScale = Vector3.one;
                if (arms != null)
                    foreach (Arm a in arms) Reach(a);
                return;
            }
            ApplyGrip();
            FollowLoad();
            if (family == Family.Siphon || family == Family.EnginePump)   // both hands on it: undo the -Z tool left-arm hide
            {
                // 9 Dec v3: only once the take holds the barrel / hose wand: on the way in from Idle_Hold the left hand
                // would float open where a shaft tool's grip was (JC: "pas switch alat, tangan sempat distorsi")
                Vector3 shown = OnTwoHandState() ? Vector3.one : Vector3.zero;
                if (leftArm != null) leftArm.localScale = shown;
                if (leftHand != null) leftHand.localScale = shown;
            }
            else if (family == Family.Hook)                                // short hand gancu: one hand, like a hammer
            {
                if (leftArm != null) leftArm.localScale = Vector3.zero;
                if (leftHand != null) leftHand.localScale = Vector3.zero;
            }
            if (arms != null)
                foreach (Arm a in arms) Reach(a);
            if (gm != null && gm.isPlayerAboardExcavator)
            {
                GetComponentsInChildren(false, rendererBuffer);   // every frame: a tool swapped in the cab is hidden too
                foreach (Renderer r in rendererBuffer)
                    if (r.enabled) { r.enabled = false; hiddenInCab.Add(r); }
            }
            else if (hiddenInCab.Count > 0)
            {
                foreach (Renderer r in hiddenInCab) if (r != null) r.enabled = true;
                hiddenInCab.Clear();
            }
        }

        // ---------------------------------------------------------------- per-tool grips
        [Tooltip("Grip_<ToolCatalog index> clips of SK_PlayerArms (KaliToolSwingBuilder fills this).")]
        public AnimationClip[] gripClips;
        private const float GripFullBelow = 12f, GripGoneAbove = 40f;   // deg a take has turned a finger joint from rest
        private const float GripEase = 14f;                              // 1/s: a new tool's grip settles in ~0.2 s
        private static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
        private sealed class Grip { public Quaternion[] fingers; public Vector3[] handPos; public Quaternion[] handRot; }
        private readonly Dictionary<int, Grip> grips = new Dictionary<int, Grip>();
        private Transform[] fingerBones, hands;
        private Quaternion[] fingerRest;
        private Grip grip, eased;                                        // the equipped tool's grip, and the one shown

        /// <summary>Per tool: each finger joint's turn from the rest grip (bone local), sampled once from its clip.</summary>
        private void BuildGrips()
        {
            var bones = new List<Transform>();
            foreach (string side in new[] { "R_", "L_" })
                foreach (string f in Fingers)
                    for (int k = 1; k <= 3; k++)
                    {
                        Transform t = FindDeep(transform, side + f + k);
                        if (t != null) bones.Add(t);
                    }
            fingerBones = bones.ToArray();
            // sampling clips poses the whole rig: keep every bone's pose to put back, then rebind the Animator (9 Dec:
            // without it the Animator stopped writing bone positions and the shoulders hung at their bind in the view)
            Transform[] all = GetComponentsInChildren<Transform>(true);
            var pos = all.Select(t => t.localPosition).ToArray();
            var rot = all.Select(t => t.localRotation).ToArray();
            var bind = new Quaternion[fingerBones.Length];
            for (int i = 0; i < fingerBones.Length; i++) bind[i] = fingerBones[i].localRotation;
            // the take grip every Grip_ clip is measured from: Idle_Hold's first frame (the bind hand is open)
            fingerRest = (Quaternion[])bind.Clone();
            var handRestPos = new Vector3[hands.Length];
            var handRestRot = new Quaternion[hands.Length];
            AnimationClip hold = anim != null && anim.runtimeAnimatorController != null
                ? System.Array.Find(anim.runtimeAnimatorController.animationClips, c => c.name == "Idle_Hold") : null;
            if (hold != null)
            {
                hold.SampleAnimation(gameObject, 0f);
                for (int i = 0; i < fingerBones.Length; i++) fingerRest[i] = fingerBones[i].localRotation;
                for (int h = 0; h < hands.Length; h++)
                    if (hands[h] != null) { handRestPos[h] = hands[h].localPosition; handRestRot[h] = hands[h].localRotation; }
                foreach (Arm a in arms) Measure(a);    // a consistent pose: every wrist sits on its forearm
            }
            if (gripClips != null)
            foreach (AnimationClip clip in gripClips)
            {
                if (clip == null || !int.TryParse(clip.name.Substring(clip.name.LastIndexOf('_') + 1), out int index)) continue;
                clip.SampleAnimation(gameObject, 0f);
                var g = new Grip { fingers = new Quaternion[fingerBones.Length], handPos = new Vector3[hands.Length], handRot = new Quaternion[hands.Length] };
                for (int i = 0; i < fingerBones.Length; i++)
                    g.fingers[i] = Quaternion.Inverse(fingerRest[i]) * fingerBones[i].localRotation;
                for (int h = 0; h < hands.Length; h++)   // the hand's move in its own frame (Grip_ = Idle_Hold's hand moved)
                {
                    if (hands[h] == null) { g.handRot[h] = Quaternion.identity; continue; }
                    Quaternion inv = Quaternion.Inverse(handRestRot[h]);
                    g.handRot[h] = inv * hands[h].localRotation;
                    g.handPos[h] = inv * (hands[h].localPosition - handRestPos[h]);
                }
                grips[index] = g;
            }
            eased = Neutral();
            for (int i = 0; i < all.Length; i++) all[i].SetLocalPositionAndRotation(pos[i], rot[i]);
            if (anim != null) anim.Rebind();
        }

        private static readonly int[] TwoHandStates =
        {
            Animator.StringToHash("Idle_Siphon"), Animator.StringToHash("PompaSiphon"),
            Animator.StringToHash("Idle_PompaMesin"), Animator.StringToHash("PompaMesinSedot"),
        };

        /// <summary>The Animator is in a pump take (and, mid-transition, going to one): the left hand is on the tool.</summary>
        private bool OnTwoHandState()
        {
            if (anim == null) return true;
            if (System.Array.IndexOf(TwoHandStates, anim.GetCurrentAnimatorStateInfo(0).shortNameHash) < 0) return false;
            return !anim.IsInTransition(0) ||
                   System.Array.IndexOf(TwoHandStates, anim.GetNextAnimatorStateInfo(0).shortNameHash) >= 0;
        }

        /// <summary>No tool grip: fingers as the take has them, hands where it puts them.</summary>
        private Grip Neutral()
        {
            var g = new Grip { fingers = new Quaternion[fingerBones.Length], handPos = new Vector3[hands.Length], handRot = new Quaternion[hands.Length] };
            for (int i = 0; i < g.fingers.Length; i++) g.fingers[i] = Quaternion.identity;
            for (int h = 0; h < hands.Length; h++) g.handRot[h] = Quaternion.identity;
            return g;
        }

        private void ApplyGrip()
        {
            if (eased == null || fingerBones == null) return;
            Grip to = grip ?? Neutral();
            float k = 1f - Mathf.Exp(-GripEase * Time.deltaTime);      // ease toward the equipped tool's grip
            for (int i = 0; i < fingerBones.Length; i++)
            {
                eased.fingers[i] = Quaternion.Slerp(eased.fingers[i], to.fingers[i], k);
                Quaternion cur = fingerBones[i].localRotation;
                // a take that opens the hand (let go, throw) gets less of the tool's grip; the idle and swings all of it
                float w = 1f - Mathf.InverseLerp(GripFullBelow, GripGoneAbove, Quaternion.Angle(cur, fingerRest[i]));
                fingerBones[i].localRotation = cur * Quaternion.Slerp(Quaternion.identity, eased.fingers[i], w);
            }
            for (int h = 0; h < hands.Length; h++)
            {
                eased.handPos[h] = Vector3.Lerp(eased.handPos[h], to.handPos[h], k);
                eased.handRot[h] = Quaternion.Slerp(eased.handRot[h], to.handRot[h], k);
                if (hands[h] == null) continue;
                Quaternion r = hands[h].localRotation;
                hands[h].localPosition += r * eased.handPos[h];
                hands[h].localRotation = r * eased.handRot[h];
            }
        }

        // ---------------------------------------------------------------- arms reach the hands
        private sealed class Arm { public Transform upper, fore, wrist; public Vector3 tipLocal; }
        private Arm[] arms;

        private Arm MakeArm(string side)
        {
            var a = new Arm { upper = FindDeep(transform, side + "_Arm"), fore = FindDeep(transform, side + "_Forearm"),
                              wrist = FindDeep(transform, side + "_Wrist") };
            return a.upper != null && a.fore != null && a.wrist != null ? a : null;   // an arms FBX before 9 Dec v3: no IK
        }

        /// <summary>Where the forearm ends (the wrist joint) in the forearm's own space, from a pose that has it there.</summary>
        private static void Measure(Arm a)
        {
            if (a != null) a.tipLocal = a.fore.InverseTransformPoint(a.wrist.position);
        }

        /// <summary>Two-bone IK: bend the elbow so shoulder -> wrist is as long as shoulder -> hand's wrist, then turn the
        /// whole arm about the shoulder onto it. The elbow stays in the bend plane the take gave it.</summary>
        private static void Reach(Arm a)
        {
            if (a == null || a.tipLocal == Vector3.zero || a.upper.lossyScale.sqrMagnitude < 1e-6f) return;   // hidden arm
            Vector3 s = a.upper.position, e = a.fore.position, t = a.wrist.position;
            Vector3 w = a.fore.TransformPoint(a.tipLocal);
            float la = (e - s).magnitude, lb = (w - e).magnitude;
            if (la < 1e-5f || lb < 1e-5f) return;
            float c = Mathf.Clamp((t - s).magnitude, Mathf.Abs(la - lb) + 1e-4f, la + lb - 1e-4f);
            Vector3 u = s - e, v = w - e;
            Vector3 n = Vector3.Cross(v, u);                       // turning v about v x u closes the elbow
            if (n.sqrMagnitude < 1e-12f) n = Vector3.Cross(v, a.upper.right);
            float want = Mathf.Acos(Mathf.Clamp((la * la + lb * lb - c * c) / (2f * la * lb), -1f, 1f)) * Mathf.Rad2Deg;
            a.fore.rotation = Quaternion.AngleAxis(Vector3.Angle(u, v) - want, n.normalized) * a.fore.rotation;
            w = a.fore.TransformPoint(a.tipLocal);
            a.upper.rotation = Quaternion.FromToRotation(w - s, t - s) * a.upper.rotation;
        }

        // ---------------------------------------------------------------- thrown loads
        private const float NetGatheredAt = 1.5f, NetSpreadAt = 2.4f;   // metres of rope out
        private Transform holderBone, loadBone, actionBone, leftArm, leftHand, boundTool, load, rope;
        private Family family = Family.Scoop;
        private Matrix4x4 loadInHolder;
        private Vector3 ropePos, ropeScale, ropeDir;
        private Quaternion ropeRot;
        private float ropeLen;
        private int ropeAxis, netOpen = -1;
        private SkinnedMeshRenderer net, jaw;
        private int jawClose = -1;

        private void FollowLoad()
        {
            if (holderBone == null || loadBone == null) return;
            Transform tool = null;
            foreach (Transform c in holderBone)
                if (Piece(c, "_Load") != null || Piece(c, "_Jaw") != null) { tool = c; break; }
            if (tool != boundTool) Bind(tool);
            if (jaw != null && actionBone != null)          // ToolAction's offset 0..1 = how far the jaws are shut
                jaw.SetBlendShapeWeight(jawClose, 100f * Mathf.Clamp01(actionBone.localPosition.magnitude));
            if (load == null) return;
            Matrix4x4 m = loadBone.localToWorldMatrix * loadInHolder;
            load.SetPositionAndRotation(m.GetPosition(), m.rotation);
            if (rope == null) return;
            Vector3 d = boundTool.InverseTransformPoint(load.position) - ropePos;   // tool space: rope pivot -> load pivot
            if (d.sqrMagnitude < 1e-8f) return;
            rope.localRotation = Quaternion.FromToRotation(ropeDir, d) * ropeRot;
            Vector3 sc = ropeScale;
            sc[ropeAxis] *= d.magnitude / ropeLen;
            rope.localScale = sc;
            if (net != null) net.SetBlendShapeWeight(netOpen, 100f * Mathf.InverseLerp(NetGatheredAt, NetSpreadAt, d.magnitude));
        }

        /// <summary>Remember the rest pose of a newly equipped tool's load and rope (the tool is fresh: both at rest).</summary>
        private void Bind(Transform tool)
        {
            boundTool = tool;
            load = rope = null;
            net = jaw = null;
            netOpen = jawClose = -1;
            if (tool == null) return;
            jaw = BlendShapeOf(Piece(tool, "_Jaw"), "Close", out jawClose);
            load = Piece(tool, "_Load");
            if (load == null) return;
            rope = Piece(tool, "_Rope");
            loadInHolder = holderBone.worldToLocalMatrix * load.localToWorldMatrix;
            net = BlendShapeOf(load, "Open", out netOpen);
            if (net != null) net.updateWhenOffscreen = true;   // the spread net is far wider than the gathered bounds
            if (rope == null) return;
            ropePos = rope.localPosition;
            ropeRot = rope.localRotation;
            ropeScale = rope.localScale;
            ropeDir = tool.InverseTransformPoint(load.position) - ropePos;
            ropeLen = Mathf.Max(ropeDir.magnitude, 1e-4f);
            Vector3 a = Quaternion.Inverse(ropeRot) * ropeDir;      // which of the rope's own axes runs along it
            ropeAxis = Mathf.Abs(a.x) >= Mathf.Abs(a.y) && Mathf.Abs(a.x) >= Mathf.Abs(a.z) ? 0 : Mathf.Abs(a.y) >= Mathf.Abs(a.z) ? 1 : 2;
        }

        /// <summary>The piece's skinned renderer and the index of its blend shape named ...suffix, or null.</summary>
        private static SkinnedMeshRenderer BlendShapeOf(Transform piece, string suffix, out int index)
        {
            index = -1;
            SkinnedMeshRenderer r = piece != null ? piece.GetComponent<SkinnedMeshRenderer>() : null;
            if (r == null || r.sharedMesh == null) return null;
            for (int i = 0; i < r.sharedMesh.blendShapeCount; i++)
                if (r.sharedMesh.GetBlendShapeName(i).EndsWith(suffix)) { index = i; return r; }
            return null;
        }

        private static Transform Piece(Transform tool, string suffix)
        {
            foreach (Transform c in tool)
                if (c.name.EndsWith(suffix)) return c;
            return null;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                Transform f = FindDeep(c, name);
                if (f != null) return f;
            }
            return null;
        }

        private void OnDestroy()
        {
            if (gm == null) return;
            gm.OnEquippedToolChanged -= OnEquip;
            gm.OnWasteDeposited -= OnDeposit;
            gm.OnCargoDumped -= OnDump;
        }

        private void OnEquip(ToolDefinition tool)
        {
            if (tool == null) return;
            SetFamily(tool.Index);
            Fire(PickUpId);
        }

        private void OnDeposit(WasteClass waste, int count) { if (count > 0) Fire(PutAwayId); }
        private void OnDump(int count) { if (count > 0) Fire(DumpId); }

        public void SetFamily(int toolIndex)
        {
            grip = grips.TryGetValue(toolIndex, out Grip g) ? g : null;
            if (anim == null || anim.runtimeAnimatorController == null) return;
            family = FamilyOf(toolIndex);
            // A controller built before 7 Dec has no SerokTombak state: scoop like the other dippers instead of not at all.
            if (family == Family.PoleScoop && !anim.HasState(0, PoleTakeId)) family = Family.Scoop;
            // ... nor the capit revision takes: pinch / pump the old way.
            if (family == Family.Stab && !anim.HasState(0, StabTakeId)) family = Family.Grabber;
            if (family == Family.SnakeGrab && !anim.HasState(0, SnakeTakeId)) family = Family.Grabber;
            if (family == Family.Siphon && !anim.HasState(0, SiphonTakeId)) family = Family.Pump;
            if (family == Family.EnginePump && !anim.HasState(0, EngineTakeId)) family = Family.Pump;
            if (family == Family.Sweep && !anim.HasState(0, SweepTakeId)) family = Family.Hook;   // no GergajiSweep state yet
            anim.SetInteger(FamilyId, (int)family);
        }

        private void Fire(int trigger)
        {
            if (anim != null && anim.runtimeAnimatorController != null && isActiveAndEnabled) anim.SetTrigger(trigger);
        }
    }
}
