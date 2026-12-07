using System.Collections.Generic;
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
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class KaliArmsDriver : MonoBehaviour
    {
        public const string FamilyParam = "ToolFamily", PickUpTrigger = "PickUp", PutAwayTrigger = "PutAway", DumpTrigger = "Dump";
        public enum Family { Scoop = 0, RopeBucket = 1, CastNet = 2, Grabber = 3, Pump = 4, Hook = 5, Harpoon = 6, PoleScoop = 7 }

        private static readonly int FamilyId = Animator.StringToHash(FamilyParam);
        private static readonly int PickUpId = Animator.StringToHash(PickUpTrigger);
        private static readonly int PutAwayId = Animator.StringToHash(PutAwayTrigger);
        private static readonly int DumpId = Animator.StringToHash(DumpTrigger);
        private static readonly int PoleTakeId = Animator.StringToHash("SerokTombak");

        private Animator anim;
        private RiverGameManager gm;

        /// <summary>How each of the 20 tools is used in real life (ToolCatalog index).</summary>
        public static Family FamilyOf(int toolIndex)
        {
            switch (toolIndex)
            {
                case 5: case 9: case 16: return Family.RopeBucket;   // paint pails on a bail / rope, salvage magnet
                case 14: return Family.CastNet;                      // jala lempar
                case 3: case 4: case 10: return Family.Grabber;      // rice paddle pinch, hand fork, snake grabber
                case 15: case 18: case 20: return Family.Pump;       // siphon, engine pump, skimmer
                case 8: case 11: case 13: case 19: return Family.Hook;
                case 17: return Family.Harpoon;
                case 6: case 7: case 12: return Family.PoleScoop;    // pole scoops / nets: held mid-pole, stab-and-scoop
                default: return Family.Scoop;                        // spoon, dippers, hand nets, jumbo net
            }
        }

        private void Start()
        {
            anim = GetComponent<Animator>();
            holderBone = FindDeep(transform, "ToolHolder");
            loadBone = FindDeep(transform, "ToolLoad");     // missing on an arms prefab built before 7 Dec: no throw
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
            FollowLoad();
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

        // ---------------------------------------------------------------- thrown loads
        private const float NetGatheredAt = 1.5f, NetSpreadAt = 2.4f;   // metres of rope out
        private Transform holderBone, loadBone, boundTool, load, rope;
        private Matrix4x4 loadInHolder;
        private Vector3 ropePos, ropeScale, ropeDir;
        private Quaternion ropeRot;
        private float ropeLen;
        private int ropeAxis, netOpen = -1;
        private SkinnedMeshRenderer net;

        private void FollowLoad()
        {
            if (holderBone == null || loadBone == null) return;
            Transform tool = null;
            foreach (Transform c in holderBone)
                if (Piece(c, "_Load") != null) { tool = c; break; }
            if (tool != boundTool) Bind(tool);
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
            net = null;
            netOpen = -1;
            if (tool == null) return;
            load = Piece(tool, "_Load");
            rope = Piece(tool, "_Rope");
            loadInHolder = holderBone.worldToLocalMatrix * load.localToWorldMatrix;
            net = load.GetComponent<SkinnedMeshRenderer>();
            if (net != null && net.sharedMesh != null)
                for (int i = 0; i < net.sharedMesh.blendShapeCount && netOpen < 0; i++)
                    if (net.sharedMesh.GetBlendShapeName(i).EndsWith("Open")) netOpen = i;
            if (netOpen < 0) net = null;
            else net.updateWhenOffscreen = true;            // the spread net is far wider than the gathered bounds
            if (rope == null) return;
            ropePos = rope.localPosition;
            ropeRot = rope.localRotation;
            ropeScale = rope.localScale;
            ropeDir = tool.InverseTransformPoint(load.position) - ropePos;
            ropeLen = Mathf.Max(ropeDir.magnitude, 1e-4f);
            Vector3 a = Quaternion.Inverse(ropeRot) * ropeDir;      // which of the rope's own axes runs along it
            ropeAxis = Mathf.Abs(a.x) >= Mathf.Abs(a.y) && Mathf.Abs(a.x) >= Mathf.Abs(a.z) ? 0 : Mathf.Abs(a.y) >= Mathf.Abs(a.z) ? 1 : 2;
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
            if (anim == null || anim.runtimeAnimatorController == null) return;
            Family family = FamilyOf(toolIndex);
            // A controller built before 7 Dec has no SerokTombak state: scoop like the other dippers instead of not at all.
            if (family == Family.PoleScoop && !anim.HasState(0, PoleTakeId)) family = Family.Scoop;
            anim.SetInteger(FamilyId, (int)family);
        }

        private void Fire(int trigger)
        {
            if (anim != null && anim.runtimeAnimatorController != null && isActiveAndEnabled) anim.SetTrigger(trigger);
        }
    }
}
