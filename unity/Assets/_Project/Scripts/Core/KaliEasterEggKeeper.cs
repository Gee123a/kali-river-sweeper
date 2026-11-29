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
            if (subscribed != null) subscribed.OnRunReset -= HandleRunReset;
            subscribed = gm;
            if (gm != null) gm.OnRunReset += HandleRunReset;
        }

        public void Unsubscribe()
        {
            KaliEasterEgg.OnCollected -= HandleCollected;
            if (subscribed != null) subscribed.OnRunReset -= HandleRunReset;
            subscribed = null;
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
