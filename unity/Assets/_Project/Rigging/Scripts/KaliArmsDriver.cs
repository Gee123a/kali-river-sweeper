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
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [DefaultExecutionOrder(100)]   // after KaliPlayerController's LateUpdate left-arm hide
    public class KaliArmsDriver : MonoBehaviour
    {
        public const string FamilyParam = "ToolFamily", PickUpTrigger = "PickUp", PutAwayTrigger = "PutAway", DumpTrigger = "Dump";
        public enum Family { Scoop = 0, RopeBucket = 1, CastNet = 2, Grabber = 3, Pump = 4, Hook = 5, Harpoon = 6, PoleScoop = 7, Stab = 8, SnakeGrab = 9, Siphon = 10, EnginePump = 11, Sweep = 12 }

        private static readonly int FamilyId = Animator.StringToHash(FamilyParam);
        private static readonly int PickUpId = Animator.StringToHash(PickUpTrigger);
        private static readonly int PutAwayId = Animator.StringToHash(PutAwayTrigger);
        private static readonly int DumpId = Animator.StringToHash(DumpTrigger);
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

        private void LateUpdate()
        {
            ApplyGrip();
            FollowLoad();
            if (family == Family.Siphon || family == Family.EnginePump)   // both hands on it: undo the -Z tool left-arm hide
            {
                if (leftArm != null) leftArm.localScale = Vector3.one;
                if (leftHand != null) leftHand.localScale = Vector3.one;
            }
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
        private static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
        private readonly Dictionary<int, Quaternion[]> grips = new Dictionary<int, Quaternion[]>();
        private Transform[] fingerBones;
        private Quaternion[] fingerRest;
        private Quaternion[] grip;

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
            AnimationClip hold = anim != null && anim.runtimeAnimatorController != null
                ? System.Array.Find(anim.runtimeAnimatorController.animationClips, c => c.name == "Idle_Hold") : null;
            if (hold != null)
            {
                hold.SampleAnimation(gameObject, 0f);
                for (int i = 0; i < fingerBones.Length; i++) fingerRest[i] = fingerBones[i].localRotation;
            }
            if (gripClips != null)
            foreach (AnimationClip clip in gripClips)
            {
                if (clip == null || !int.TryParse(clip.name.Substring(clip.name.LastIndexOf('_') + 1), out int index)) continue;
                clip.SampleAnimation(gameObject, 0f);
                var d = new Quaternion[fingerBones.Length];
                for (int i = 0; i < fingerBones.Length; i++)
                    d[i] = Quaternion.Inverse(fingerRest[i]) * fingerBones[i].localRotation;
                grips[index] = d;
            }
            for (int i = 0; i < all.Length; i++) all[i].SetLocalPositionAndRotation(pos[i], rot[i]);
            if (anim != null) anim.Rebind();
        }

        private void ApplyGrip()
        {
            if (grip == null || fingerBones == null) return;
            for (int i = 0; i < fingerBones.Length; i++)
            {
                Quaternion cur = fingerBones[i].localRotation;
                // a take that opens the hand (let go, throw) gets less of the tool's grip; the idle and swings all of it
                float w = 1f - Mathf.InverseLerp(GripFullBelow, GripGoneAbove, Quaternion.Angle(cur, fingerRest[i]));
                fingerBones[i].localRotation = cur * Quaternion.Slerp(Quaternion.identity, grip[i], w);
            }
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
            grip = grips.TryGetValue(toolIndex, out Quaternion[] g) ? g : null;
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
