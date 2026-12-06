using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Drop boxes scattered along the banks. [E] puts the matching class in the box; after HoldSeconds a petugas walks
    /// over, empties it and the player is paid then. Pickup timing is only shown by KaliHud while standing at the box.
    /// Tick and TryDeposit are public for edit-mode tests.
    /// </summary>
    public sealed class KaliDropBoxManager : MonoBehaviour
    {
        public const float HoldSeconds = 15f;
        public const float WalkSeconds = 4f;   // petugas appears this long before pickup, and walks away as long
        private const float WalkDistance = 6f;

        [Serializable]
        public sealed class Box
        {
            public string hubName;             // same name as the service point's parent
            public DiscardStationType station;
            public Transform bin;              // what the petugas walks to
            public Transform point;            // where the player stands
        }

        public static KaliDropBoxManager Instance { get; private set; }

        public List<Box> boxes = new List<Box>();
        [SerializeField] private GameObject collectorPrefab;
        [SerializeField] private AnimationClip walkClip;
        [SerializeField] private GameObject carryPrefab;
        public Transform trashBoomProp;        // optional: world label for the automatic machine

        private sealed class State
        {
            public int pending;
            public float timeLeft, leaveLeft, walkTime;
            public GameObject collector;
            public PlayableGraph graph;
            public AnimationClipPlayable clip;
        }

        private State[] states;
        private RiverGameManager subscribed;

        private void Awake() => Instance = this;
        private void OnEnable() => Instance = this;

        private void Start()
        {
            subscribed = RiverGameManager.Instance;
            if (subscribed != null) subscribed.OnRunReset += ResetRun;
        }

        private void OnDestroy()
        {
            if (subscribed != null) subscribed.OnRunReset -= ResetRun;
            ResetRun();
            if (Instance == this) Instance = null;
        }

        public void Configure(List<Box> newBoxes, GameObject collector, AnimationClip walk, GameObject carry, Transform boom)
        {
            boxes = newBoxes;
            collectorPrefab = collector;
            walkClip = walk;
            carryPrefab = carry;
            trashBoomProp = boom;
            states = null;
        }

        private State StateOf(int i)
        {
            if (states == null || states.Length != boxes.Count)
            {
                states = new State[boxes.Count];
                for (int k = 0; k < states.Length; k++) states[k] = new State();
            }
            return states[i];
        }

        public int PendingAt(string hubName)
        {
            for (int i = 0; i < boxes.Count; i++)
                if (boxes[i].hubName == hubName) return StateOf(i).pending;
            return 0;
        }

        public bool IsHolding(DiscardStationType station)
        {
            for (int i = 0; i < boxes.Count; i++)
                if (boxes[i].station == station && StateOf(i).pending > 0) return true;
            return false;
        }

        // False = not a drop box, or nothing to put in: the caller then gives the normal station hint.
        public bool TryDeposit(string hubName, RiverGameManager gm)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].hubName != hubName) continue;
                int qty = gm.TakeCargoForDrop(boxes[i].station);
                if (qty <= 0) return false;
                State s = StateOf(i);
                if (s.pending == 0) s.timeLeft = HoldSeconds; // later bags ride along with the pickup already due
                s.pending += qty;
                if (KaliQuestManager.Instance != null) KaliQuestManager.Instance.OnDropDeposit(boxes[i].station, qty);
                gm.NotifyInfo($"{qty} sampah masuk kotak. Mas Bingus (petugas) datang dalam {Mathf.CeilToInt(s.timeLeft)} detik, bayaran 70% saat diangkut, tanpa poin warga.");
                return true;
            }
            return false;
        }

        private void Update()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm != null && gm.State == KaliGameState.Playing) Tick(Time.deltaTime, gm);
        }

        public void Tick(float dt, RiverGameManager gm)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                State s = StateOf(i);
                if (s.pending > 0) s.timeLeft -= dt;
                if (s.pending > 0 && s.timeLeft <= WalkSeconds)
                {
                    if (s.collector == null) Spawn(s);
                    Walk(s, boxes[i], Mathf.Clamp01(1f - s.timeLeft / WalkSeconds), false, dt);
                    if (s.timeLeft > 0f) continue;
                    int qty = s.pending;
                    s.pending = 0;
                    s.leaveLeft = WalkSeconds;
                    gm.PayDropPickup(boxes[i].station, qty);
                }
                else if (s.collector != null)
                {
                    // Walking away, also while a newer bag already waits in the box.
                    s.leaveLeft -= dt;
                    Walk(s, boxes[i], Mathf.Clamp01(s.leaveLeft / WalkSeconds), true, dt);
                    if (s.leaveLeft <= 0f) Despawn(s);
                }
            }
        }

        private void Spawn(State s)
        {
            if (collectorPrefab == null) return;
            s.collector = Instantiate(collectorPrefab, transform);
            s.collector.name = "Petugas";
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", new Color(1f, 0.62f, 0.2f)); // orange petugas uniform
            foreach (Renderer r in s.collector.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(tint);
            foreach (Collider c in s.collector.GetComponentsInChildren<Collider>()) c.enabled = false;
            var hittable = s.collector.AddComponent<KaliNpcInteractable>(); // can be hit (stagger + line), not talked to
            hittable.npcName = "Mas Bingus"; // JC 7 Dec: the petugas has a name (bubble shows it when hit)
            hittable.hitOnly = true;
            if (carryPrefab != null)
            {
                Transform socket = FindDeep(s.collector.transform, "Socket_Carry");
                if (socket != null) Instantiate(carryPrefab, socket);
            }
            if (walkClip == null) return;
            // The model has no Animator of its own (generic rig, so adding one is enough). The clip does not loop on
            // import, so Walk drives its time.
            Animator animator = s.collector.GetComponentInChildren<Animator>();
            if (animator == null) animator = s.collector.AddComponent<Animator>();
            animator.applyRootMotion = false;
            s.graph = PlayableGraph.Create("KALI_Petugas");
            s.clip = AnimationClipPlayable.Create(s.graph, walkClip);
            s.clip.SetSpeed(0.0);
            AnimationPlayableOutput.Create(s.graph, "Walk", animator).SetSourcePlayable(s.clip);
            s.walkTime = 0f;
            s.graph.Play();
        }

        /// <summary>
        /// Picks a dry-land walk direction from the drop box so officers stay on the bank instead of walking over water.
        /// </summary>
        public static Vector3 ResolveWalkDirection(Vector3 pointPos, Vector3 binPos)
        {
            Vector3 away = pointPos - binPos;
            away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : Vector3.right;
            if (IsDryPath(pointPos, away)) return away;
            if (IsDryPath(pointPos, Vector3.forward)) return Vector3.forward;
            if (IsDryPath(pointPos, Vector3.back)) return Vector3.back;
            if (IsDryPath(pointPos, -away)) return -away;
            return away;
        }

        private static bool IsDryPath(Vector3 pointPos, Vector3 dir) =>
            IsDryPoint(pointPos + dir * (WalkDistance * 0.5f)) &&
            IsDryPoint(pointPos + dir * WalkDistance);

        private static bool IsDryPoint(Vector3 p)
        {
            if (RiverMath.IsInRiver(p)) return false;
            if (KaliRiverBanks.IsBuilt)
            {
                KaliRiverBanks.GetEdges(p.z, out float l, out float r);
                if (p.x >= l && p.x <= r) return false;
            }
            return true;
        }

        // The petugas comes from a dry bank path, t = 0 far .. 1 at the box.
        private void Walk(State s, Box box, float t, bool leaving, float dt)
        {
            if (s.collector == null || box.bin == null || box.point == null) return;
            if (s.graph.IsValid() && walkClip != null)
            {
                s.walkTime += dt;
                s.clip.SetTime(s.walkTime % Mathf.Max(0.1f, walkClip.length));
            }
            Vector3 toPoint = box.point.position - box.bin.position;
            toPoint.y = 0f;
            Vector3 atDir = toPoint.sqrMagnitude > 0.001f ? toPoint.normalized : Vector3.right;
            Vector3 walkDir = ResolveWalkDirection(box.point.position, box.bin.position);
            Vector3 atBox = box.point.position - atDir * 0.7f;
            Vector3 far = box.point.position + walkDir * WalkDistance;
            s.collector.transform.position = Vector3.Lerp(far, atBox, t);
            Vector3 look = leaving ? (far - atBox) : (atBox - far);
            look.y = 0f;
            if (look.sqrMagnitude < 0.0001f) look = leaving ? walkDir : -walkDir;
            s.collector.transform.rotation = Quaternion.LookRotation(look);
        }

        private static Transform FindDeep(Transform t, string name)
        {
            foreach (Transform c in t.GetComponentsInChildren<Transform>(true))
                if (c.name == name) return c;
            return null;
        }

        private static void Despawn(State s)
        {
            if (s.graph.IsValid()) s.graph.Destroy();
            if (s.collector != null)
            {
                if (Application.isPlaying) Destroy(s.collector);
                else DestroyImmediate(s.collector);
            }
            s.collector = null;
        }

        // Bags still waiting in the boxes are paid on pickup, so a save must keep them.
        public void CapturePending(out int[] pending, out float[] timeLeft)
        {
            pending = new int[boxes.Count];
            timeLeft = new float[boxes.Count];
            for (int i = 0; i < boxes.Count; i++)
            {
                pending[i] = StateOf(i).pending;
                timeLeft[i] = StateOf(i).timeLeft;
            }
        }

        public void RestorePending(int[] pending, float[] timeLeft)
        {
            if (pending == null || timeLeft == null) return;
            for (int i = 0; i < boxes.Count && i < pending.Length && i < timeLeft.Length; i++)
            {
                StateOf(i).pending = pending[i];
                StateOf(i).timeLeft = timeLeft[i];
            }
        }

        public void ResetRun()
        {
            if (states == null) return;
            foreach (State s in states)
            {
                Despawn(s);
                s.pending = 0;
            }
        }

        /// <summary>HUD query for the box the player stands at: bags waiting and seconds until the petugas collects.</summary>
        public bool TryGetStatus(string hubName, out int pending, out float seconds)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].hubName != hubName) continue;
                State s = StateOf(i);
                pending = s.pending;
                seconds = Mathf.Max(0f, s.timeLeft);
                return pending > 0;
            }
            pending = 0;
            seconds = 0f;
            return false;
        }
    }
}
