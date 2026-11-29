using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// Turns a humanoid villager's Neck (35%) and Head (65%) toward the player camera within 4 m.
    /// Runs in LateUpdate on top of the Animator pose (Rigging/README.md, "Head look (aimed)").
    /// Bones are resolved once by KaliHeadLook.Attach at build time, so no Find calls per frame.
    public sealed class KaliHeadLook : MonoBehaviour
    {
        public const float RangeM = 4f;
        public const float YawLimitDeg = 70f;
        public const float PitchMinDeg = -30f;
        public const float PitchMaxDeg = 40f;
        private const float NeckShare = 0.35f;
        private const float HeadShare = 0.65f;
        private const float BlendSpeed = 4f;   // in/out weight, per second
        private const float AimSpeed = 8f;     // angle smoothing, per second

        [SerializeField] private Transform neck;
        [SerializeField] private Transform head;

        public Transform Neck => neck;
        public Transform Head => head;

        private Camera viewer;
        private float weight;
        private float yaw;
        private float pitch;
        // Animator output per bone. If the bone no longer equals what we wrote, the Animator wrote it this frame.
        private Quaternion neckBase = Quaternion.identity;
        private Quaternion headBase = Quaternion.identity;
        private Quaternion neckWritten = Quaternion.identity;
        private Quaternion headWritten = Quaternion.identity;

        /// Build-time wiring (KaliNpcBuilder). Returns null when the villager has no Neck/Head (stand-ins).
        public static KaliHeadLook Attach(GameObject npc)
        {
            Transform neckBone = FindDescendant(npc.transform, "Neck");
            Transform headBone = FindDescendant(npc.transform, "Head");
            if (neckBone == null || headBone == null) return null;

            KaliHeadLook look = npc.GetComponent<KaliHeadLook>();
            if (look == null) look = npc.AddComponent<KaliHeadLook>();
            look.neck = neckBone;
            look.head = headBone;
            return look;
        }

        /// Pure. localDir is the target direction in the villager's local space (+Z forward, +X right, +Y up).
        /// Yaw turns about +Y (positive = toward +X), pitch is positive when looking down.
        public static Vector2 ClampedYawPitch(Vector3 localDir)
        {
            float flat = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
            float yawDeg = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
            float pitchDeg = Mathf.Atan2(-localDir.y, flat) * Mathf.Rad2Deg;
            return new Vector2(
                Mathf.Clamp(yawDeg, -YawLimitDeg, YawLimitDeg),
                Mathf.Clamp(pitchDeg, PitchMinDeg, PitchMaxDeg));
        }

        private void LateUpdate()
        {
            if (neck == null || head == null) return;
            if (viewer == null) viewer = Camera.main;
            if (viewer == null) return;

            float dt = Time.deltaTime;
            bool near = (viewer.transform.position - head.position).sqrMagnitude <= RangeM * RangeM;
            weight = Mathf.Lerp(weight, near ? 1f : 0f, 1f - Mathf.Exp(-BlendSpeed * dt));
            if (weight < 0.001f) return;

            Vector3 localDir = transform.InverseTransformDirection(viewer.transform.position - head.position);
            Vector2 target = ClampedYawPitch(localDir);
            float k = 1f - Mathf.Exp(-AimSpeed * dt);
            yaw = Mathf.Lerp(yaw, target.x, k);
            pitch = Mathf.Lerp(pitch, target.y, k);

            neckBase = Apply(neck, neckBase, ref neckWritten, pitch * weight * NeckShare, yaw * weight * NeckShare);
            headBase = Apply(head, headBase, ref headWritten, pitch * weight * HeadShare, yaw * weight * HeadShare);
        }

        private static Quaternion Apply(Transform bone, Quaternion lastBase, ref Quaternion lastWritten, float pitchDeg, float yawDeg)
        {
            Quaternion current = bone.localRotation;
            Quaternion animated = current != lastWritten ? current : lastBase;
            bone.localRotation = animated * Quaternion.Euler(pitchDeg, yawDeg, 0f);
            lastWritten = bone.localRotation;
            return animated;
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }
    }
}
