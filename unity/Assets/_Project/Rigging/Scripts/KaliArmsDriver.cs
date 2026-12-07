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
    /// - arms and tool hidden in the excavator cab: the machine scoops, not the hand-held tool.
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
