using KaliRiverSweeper.Core;
using UnityEngine;

namespace KaliRiverSweeper.Env
{
    /// <summary>
    /// Wesley (Environment, plan R1-W1): the trash jam at Pintu Air reads as clogged. Shows tier 1 (scum + a
    /// few pieces), 2 (dense mat) and 3 (wall piled against the gate) as KaliBundleField.JamCount grows, and
    /// keeps the pile floating on RiverGameManager.currentWaterLevelY. Read-only use of Ivan's API; in Edit
    /// Mode every tier stays visible so the layout can be judged.
    /// </summary>
    [DisallowMultipleComponent]
    public class EnvJamPile : MonoBehaviour
    {
        [Tooltip("Tier roots, lightest first.")]
        public GameObject[] tiers = new GameObject[0];
        [Tooltip("JamCount at which each tier appears.")]
        public int[] thresholds = { 1, 400, 1500 };
        public bool followWater = true;
        [Tooltip("Seconds between jam checks.")]
        public float interval = 0.25f;

        private float _next;

        private void Update()
        {
            if (Time.time < _next) return;
            _next = Time.time + interval;
            var field = KaliBundleField.Instance;
            int jam = field != null ? field.JamCount : 0;
            for (int i = 0; i < tiers.Length; i++)
            {
                bool on = i < thresholds.Length && jam >= thresholds[i];
                if (tiers[i] != null && tiers[i].activeSelf != on) tiers[i].SetActive(on);
            }
            if (followWater && RiverGameManager.Instance != null)
            {
                Vector3 p = transform.position;
                p.y = RiverGameManager.Instance.currentWaterLevelY;
                transform.position = p;
            }
        }
    }
}
