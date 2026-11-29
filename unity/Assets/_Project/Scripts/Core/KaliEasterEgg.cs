using System;
using UnityEngine;

namespace KaliRiverSweeper.Core
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class KaliEasterEgg : MonoBehaviour
    {
        public int toolIndex;
        public static event Action<int> OnCollected;

        private bool collected;

        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        public bool IsInReach(Vector3 playerPosition, float range)
        {
            BoxCollider pickup = GetComponent<BoxCollider>();
            return pickup.enabled && (pickup.ClosestPoint(playerPosition) - playerPosition).sqrMagnitude <= range * range;
        }

        public bool TryCollect(Vector3 playerPosition, float range)
        {
            if (collected || !gameObject.activeInHierarchy || !(range >= 0f)) return false;
            if (!IsInReach(playerPosition, range)) return false;

            collected = true;
            gameObject.SetActive(false);
            OnCollected?.Invoke(toolIndex);
            return true;
        }

        // [E] hook used by the player controller.
        public static bool TryCollectNearest(Vector3 playerPosition, float range)
        {
            foreach (KaliEasterEgg egg in FindObjectsOfType<KaliEasterEgg>())
                if (egg.TryCollect(playerPosition, range)) return true;
            return false;
        }

        public void Restore()
        {
            collected = false;
            gameObject.SetActive(true);
        }
    }
}
