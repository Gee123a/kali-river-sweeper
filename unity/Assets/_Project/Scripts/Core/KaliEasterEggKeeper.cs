using UnityEngine;

namespace KaliRiverSweeper.Core
{
    // Holds the easter eggs (collected ones are inactive, so it keeps the references), grants their tool
    // on pickup and restores them on a new run. KaliHud shows PromptFor.
    public sealed class KaliEasterEggKeeper : MonoBehaviour
    {
        private const float PromptRange = 2.5f;
        private const float HintRange = 9f; // "something glints" before the pickup prompt, so eggs can be found

        public KaliEasterEgg[] eggs = new KaliEasterEgg[0];

        private RiverGameManager subscribed;

        private void OnEnable() => Subscribe();

        private void Start()
        {
            Subscribe(); // the manager may have awoken after us
        }

        private void OnDisable() => Unsubscribe();

        public void Subscribe()
        {
            KaliEasterEgg.OnCollected -= HandleCollected;
            KaliEasterEgg.OnCollected += HandleCollected;

            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == subscribed) return;
            Detach();
            subscribed = gm;
            if (gm == null) return;
            gm.OnRunReset += HandleRunReset;
            gm.OnHotbarChanged += RestoreTradedAway;
        }

        public void Unsubscribe()
        {
            KaliEasterEgg.OnCollected -= HandleCollected;
            Detach();
            subscribed = null;
        }

        private void Detach()
        {
            if (subscribed == null) return;
            subscribed.OnRunReset -= HandleRunReset;
            subscribed.OnHotbarChanged -= RestoreTradedAway;
        }

        /// <summary>A treasure tool swapped out at the shop goes back to its mound, so it can be dug up again.</summary>
        public void RestoreTradedAway()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null) return;
            foreach (KaliEasterEgg egg in eggs)
                if (egg != null && !egg.gameObject.activeSelf && !gm.IsToolOwned(egg.toolIndex)) egg.Restore();
        }

        public void HandleCollected(int toolIndex)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null) return;

            if (gm.GrantTool(toolIndex))
            {
                gm.NotifyInfo($"Harta karun dari Gunung Sampah: {ToolCatalog.GetTool(toolIndex).DisplayName} sudah jadi milikmu.");
                return;
            }

            // Slot already holds a bigger tool: put the egg back so it is not lost. Owned tools stay collected.
            if (gm.IsToolOwned(toolIndex)) return;
            foreach (KaliEasterEgg egg in eggs)
                if (egg != null && egg.toolIndex == toolIndex) egg.Restore();
        }

        /// <summary>After loading a save: tools already dug up do not lie in their mounds again.</summary>
        public void HideOwned()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null) return;
            foreach (KaliEasterEgg egg in eggs)
                if (egg != null && gm.IsToolOwned(egg.toolIndex)) egg.gameObject.SetActive(false);
        }

        public void HandleRunReset()
        {
            foreach (KaliEasterEgg egg in eggs)
                if (egg != null) egg.Restore();
        }

        public bool IsEggInReach(Vector3 position) => AnyEggWithin(position, PromptRange);

        private bool AnyEggWithin(Vector3 position, float range)
        {
            foreach (KaliEasterEgg egg in eggs)
                if (egg != null && egg.gameObject.activeInHierarchy && egg.IsInReach(position, range)) return true;
            return false;
        }

        /// <summary>HUD query: the pickup prompt within reach, a glint hint a bit further out, else null.</summary>
        public string PromptFor(Vector3 at) => IsEggInReach(at) ? "[E] Ambil harta karun"
            : AnyEggWithin(at, HintRange) ? "Ada yang berkilau di dekat sini..." : null;
    }
}
