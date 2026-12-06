using UnityEngine;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Rigging
{
    /// <summary>
    /// Moves the SK_ExcavatorAmfibi rig (J1 / X3) without an Animator:
    /// - engine idle while the player is aboard (boom and bucket breathe on the hydraulics),
    /// - a dig (reach, curl, lift, swing aside, dump, back) each time the player scoops from the cab,
    /// - the turret turns toward where the player aims,
    /// - the pontoon track belts scroll with the machine's speed (and turn on the spot).
    /// Hydraulic cylinders re-aim Base and Rod at each other every frame, like the Damped Track pairs in Blender.
    /// Reads KaliPlayerController only; game rules stay in the controller.
    /// </summary>
    public class KaliExcavatorRig : MonoBehaviour
    {
        [Tooltip("Turret turn speed toward the aim, deg/s.")]
        public float slewSpeed = 90f;
        [Tooltip("Dig length in seconds.")]
        public float digDuration = 1.4f;
        [Tooltip("Metres of belt per texture tile (excavator_spec.TRACK_PITCH).")]
        public float trackPitch = 0.25f;
        [Tooltip("Half the distance between the two belts (m), for turning on the spot.")]
        public float trackHalfGauge = 1.8f;

        // Dig keys: time 0..1, then degrees: boom up, stick up, bucket up, extra turret slew.
        // No swing aside: the player sits in the cab on the turret, so a slew would throw the camera 1-2 m every scoop.
        private static readonly float[,] DigKeys =
        {
            { 0.00f,   0f,   0f,   0f,  0f },
            { 0.22f, -38f,  30f,  35f,  0f },   // reach out and down into the water, bucket open
            { 0.42f, -32f, -15f, -60f,  0f },   // drag in under the surface, curl the bucket
            { 0.62f,  25f, -25f, -70f,  0f },   // lift clear of the water, load held
            { 0.78f,  25f,   5f,  30f,  0f },   // dump into the hold
            { 1.00f,   0f,   0f,   0f,  0f },
        };

        private Transform turret, boom, stick, bucket;
        private Quaternion turretRest, boomRest, stickRest, bucketRest;
        private Transform[] pistonBase, pistonRod;
        private Quaternion[] baseRest, rodRest;
        private Vector3[] baseAim, rodAim;   // rest direction to the partner, in the bone's own space
        private Vector3 armForwardLocal;     // rest arm direction, flat, in this transform's space
        private Material trackMat;
        private Vector2 trackOffset;
        private bool ready;

        private float yaw, engine, digTime = -1f, lastScoopTime;
        private Vector3 lastPos;
        private float lastYaw;
        private KaliPlayerController player;

        public bool IsDigging => digTime >= 0f;
        public Vector2 TrackOffset => trackOffset;

        private void Awake()
        {
            turret = Find("B_Turret_Slew");
            boom = Find("B_Arm_Boom");
            stick = Find("B_Arm_Stick");
            bucket = Find("B_Tool_Bucket");
            if (turret == null || boom == null || stick == null || bucket == null)
            {
                Debug.LogWarning("[KaliExcavatorRig] arm bones not found under " + name + "; rig stays still.");
                enabled = false;
                return;
            }
            turretRest = turret.localRotation; boomRest = boom.localRotation;
            stickRest = stick.localRotation; bucketRest = bucket.localRotation;

            var bases = new System.Collections.Generic.List<Transform>();
            var rods = new System.Collections.Generic.List<Transform>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("B_Piston_") || !t.name.Contains("_Base")) continue;
                Transform rod = Find(t.name.Replace("_Base", "_Rod"));
                if (rod == null) continue;
                bases.Add(t); rods.Add(rod);
            }
            pistonBase = bases.ToArray(); pistonRod = rods.ToArray();
            int n = pistonBase.Length;
            baseRest = new Quaternion[n]; rodRest = new Quaternion[n]; baseAim = new Vector3[n]; rodAim = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                baseRest[i] = pistonBase[i].localRotation;
                rodRest[i] = pistonRod[i].localRotation;
                Vector3 d = pistonRod[i].position - pistonBase[i].position;
                baseAim[i] = Quaternion.Inverse(pistonBase[i].rotation) * d;
                rodAim[i] = Quaternion.Inverse(pistonRod[i].rotation) * -d;
            }

            Vector3 arm = Vector3.ProjectOnPlane(bucket.position - turret.position, transform.up);
            armForwardLocal = transform.InverseTransformDirection(arm.sqrMagnitude > 1e-4f ? arm.normalized : transform.forward);

            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length && trackMat == null; i++)
                    if (shared[i] != null && shared[i].name.Contains("Track"))
                        trackMat = r.materials[i];   // own copy, so only this machine's belts scroll
            }
            lastPos = transform.position;
            lastYaw = transform.eulerAngles.y;
            ready = true;
        }

        private void LateUpdate()
        {
            if (player == null) player = FindObjectOfType<KaliPlayerController>();
            bool aboard = player != null && player.IsAboardExcavator;
            if (aboard && player.NextScoopTime > lastScoopTime + 1e-3f) Dig();
            if (player != null) lastScoopTime = player.NextScoopTime;
            Animate(Time.deltaTime, aboard, aboard ? player.AimPoint : Vector3.zero);
        }

        /// <summary>Start a dig unless one is already playing.</summary>
        public void Dig()
        {
            if (digTime < 0f) digTime = 0f;
        }

        /// <summary>One frame of the rig. aim = Vector3.zero keeps the turret straight.</summary>
        public void Animate(float dt, bool engineOn, Vector3 aim)
        {
            if (!ready) return;
            engine = Mathf.MoveTowards(engine, engineOn ? 1f : 0f, dt * 2f);
            Vector3 up = transform.up;
            Vector3 hullArm = transform.TransformDirection(armForwardLocal);

            float targetYaw = 0f;
            if (engineOn && aim != Vector3.zero)
            {
                Vector3 to = Vector3.ProjectOnPlane(aim - turret.position, up);
                if (to.sqrMagnitude > 1f) targetYaw = Vector3.SignedAngle(hullArm, to, up);
            }
            yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, slewSpeed * dt);

            float boomUp = 0f, stickUp = 0f, bucketUp = 0f, slew = 0f;
            float t = Time.time;
            boomUp += engine * 1.5f * Mathf.Sin(t * 1.3f);
            bucketUp += engine * 4f * Mathf.Sin(t * 0.9f + 1f);
            if (digTime >= 0f)
            {
                digTime += dt / Mathf.Max(0.1f, digDuration);
                if (digTime >= 1f) digTime = -1f;
                else
                {
                    SampleDig(digTime, out float b, out float s, out float k, out float sl);
                    boomUp += b; stickUp += s; bucketUp += k; slew += sl;
                }
            }

            turret.localRotation = turretRest; boom.localRotation = boomRest;
            stick.localRotation = stickRest; bucket.localRotation = bucketRest;
            Quaternion turn = Quaternion.AngleAxis(yaw + slew, up);
            turret.rotation = turn * turret.rotation;
            Vector3 right = Vector3.Cross(up, turn * hullArm).normalized;
            // Unity is left-handed: a positive turn about `right` tips the arm down, so "up" is negative.
            boom.rotation = Quaternion.AngleAxis(-boomUp, right) * boom.rotation;
            stick.rotation = Quaternion.AngleAxis(-stickUp, right) * stick.rotation;
            bucket.rotation = Quaternion.AngleAxis(-bucketUp, right) * bucket.rotation;

            for (int i = 0; i < pistonBase.Length; i++)
            {
                Transform b = pistonBase[i], r = pistonRod[i];
                b.localRotation = baseRest[i]; r.localRotation = rodRest[i];
                Vector3 d = r.position - b.position;
                b.rotation = Quaternion.FromToRotation(b.rotation * baseAim[i], d) * b.rotation;
                r.rotation = Quaternion.FromToRotation(r.rotation * rodAim[i], -d) * r.rotation;
            }

            ScrollTracks(dt);
        }

        private void ScrollTracks(float dt)
        {
            Vector3 pos = transform.position;
            float yawNow = transform.eulerAngles.y;
            float forward = Vector3.Dot(pos - lastPos, transform.forward);
            float spin = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yawNow)) * Mathf.Deg2Rad * trackHalfGauge;
            lastPos = pos; lastYaw = yawNow;
            // One shared belt material, so turning on the spot just runs both belts forward.
            float metres = Mathf.Abs(forward) > 1e-4f ? forward : spin;
            if (metres == 0f || trackMat == null) return;
            trackOffset.y = Mathf.Repeat(trackOffset.y - metres / trackPitch, 1f);
            trackMat.SetTextureOffset("_BaseMap", trackOffset);
        }

        private static void SampleDig(float u, out float boomUp, out float stickUp, out float bucketUp, out float slew)
        {
            int k = 0;
            while (k < DigKeys.GetLength(0) - 2 && u > DigKeys[k + 1, 0]) k++;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DigKeys[k, 0], DigKeys[k + 1, 0], u));
            boomUp = Mathf.Lerp(DigKeys[k, 1], DigKeys[k + 1, 1], s);
            stickUp = Mathf.Lerp(DigKeys[k, 2], DigKeys[k + 1, 2], s);
            bucketUp = Mathf.Lerp(DigKeys[k, 3], DigKeys[k + 1, 3], s);
            slew = Mathf.Lerp(DigKeys[k, 4], DigKeys[k + 1, 4], s);
        }

        private Transform Find(string boneName)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name == boneName) return t;
            return null;
        }
    }
}
