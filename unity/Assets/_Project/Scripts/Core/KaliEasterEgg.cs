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

        public bool TryCollect(Vector3 playerPosition, float range)
        {
            if (collected || !gameObject.activeInHierarchy || !(range >= 0f)) return false;

            BoxCollider pickup = GetComponent<BoxCollider>();
            if (!pickup.enabled || (pickup.ClosestPoint(playerPosition) - playerPosition).sqrMagnitude > range * range)
                return false;

            collected = true;
            gameObject.SetActive(false);
            OnCollected?.Invoke(toolIndex);
            return true;
        }

        public void Restore()
        {
            collected = false;
            gameObject.SetActive(true);
        }
    }
}
