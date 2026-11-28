using UnityEngine;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Core
{
    // Holds the easter eggs (collected ones are inactive, so it keeps the references), grants their tool
    // on pickup and restores them on a new run. Prompt is IMGUI, no per-frame Find calls.
    public sealed class KaliEasterEggKeeper : MonoBehaviour
    {
        private const float PromptRange = 2.5f;

        public KaliEasterEgg[] eggs = new KaliEasterEgg[0];

        private RiverGameManager subscribed;
        private KaliPlayerController player;
        private GUIStyle promptStyle;

        private void OnEnable() => Subscribe();

        private void Start()
        {
            Subscribe(); // the manager may have awoken after us
            player = FindObjectOfType<KaliPlayerController>();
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

        public bool IsEggInReach(Vector3 position)
        {
            foreach (KaliEasterEgg egg in eggs)
                if (egg != null && egg.gameObject.activeInHierarchy && egg.IsInReach(position, PromptRange)) return true;
            return false;
        }

        private void OnGUI()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (player == null || gm == null || gm.State != KaliGameState.Playing) return;
            if (!IsEggInReach(player.transform.position)) return;

            promptStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(Screen.width * 0.5f - 180f, Screen.height * 0.8f, 360f, 32f), "[E] Ambil harta karun", promptStyle);
        }
    }
}
