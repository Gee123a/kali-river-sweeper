using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Syncs the water surface mesh Y position with RiverGameManager.currentWaterLevelY.
    /// </summary>
    public class RiverWaterSurfaceFollower : MonoBehaviour
    {
        public float verticalOffset = 0.0f;

        // Anything solid that moves needs a kinematic body, or physics treats it as scenery that jumps around.
        private void Awake()
        {
            if (GetComponentInChildren<Collider>() == null || GetComponent<Rigidbody>() != null) return;
            Rigidbody body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        private void LateUpdate()
        {
            if (RiverGameManager.Instance == null) return;
            Vector3 p = transform.position;
            p.y = RiverGameManager.Instance.currentWaterLevelY + verticalOffset;
            transform.position = p;
        }
    }
}
