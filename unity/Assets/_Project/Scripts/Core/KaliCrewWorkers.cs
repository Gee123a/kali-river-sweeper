using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Spawns and drives runtime Regu Warga worker villagers on the river banks near Pintu Air (z 56..73 m).
    /// Clones a stripped baked villager at runtime, pools up to 6 arc-flying bundle visuals, and hides during storms.
    /// </summary>
    public sealed class KaliCrewWorkers : MonoBehaviour
    {
        public const int MaxWorkers = 6;
        public const int MaxFlights = 6;
        public const float MinStandZ = 56f;
        public const float MaxStandZ = 73f;
        public const float MinBankOffsetM = 2.40f;
        public const float MinWorkerSpacingM = 2.50f;
        public const float PatrolOffsetZ = 2.60f;
        public const float StormRetreatDistM = 4.50f;
        public const float PullDurationSec = 0.75f;
        public const float CullDistanceM = 65f;

        private const float WalkSpeed = 1.15f;
        private const float StormWalkSpeed = 2.40f;
        private const float WalkStepRate = 7.5f;
        private const float PullReverseStart = 0.65f;
        private const float PullReverseEnd = 0.05f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        // Alternating banks downstream near Pintu Air, steering around Dermaga Awal (West z ~ 61.25).
        private static readonly float[] PreferredSlotZ = { 72f, 71f, 67f, 65f, 57.5f, 59f };
        private static readonly float[] SearchZOffsets = { 0f, -1f, 1f, -2f, 2f, -3f, 3f, -4f, 4f, -5f, 5f };
        private static readonly float[] SearchBankOffsets = { 2.45f, 2.85f, 3.30f, 3.80f, 4.30f };

        private static readonly Color[] ShirtTints =
        {
            new Color(0.84f, 0.93f, 0.86f, 1f),
            new Color(0.95f, 0.90f, 0.82f, 1f),
            new Color(0.84f, 0.90f, 0.96f, 1f),
            new Color(0.94f, 0.86f, 0.84f, 1f),
            new Color(0.92f, 0.94f, 0.82f, 1f),
            new Color(0.88f, 0.86f, 0.94f, 1f),
        };

        private static readonly string[] PropBlockKeywords =
        {
            "Dermaga", "Jembatan", "Jetty", "Ponton", "Perahu", "Rumah",
            "Warung", "Bank Sampah", "Pengepul", "Kopdes", "Pos Medis",
            "Karantina", "Pintu Air", "Kotak ",
            "Batu", "Pagar", "MooredBoat", "Tanda_", "Papan_", "PumpGenerator"
        };

        private struct WorkerSlot
        {
            public GameObject go;
            public Renderer[] renderers;
            public Animator animator;
            public Transform leftUpperLeg;
            public Transform leftLowerLeg;
            public Transform rightUpperLeg;
            public Transform rightLowerLeg;
            public Transform leftUpperArm;
            public Transform rightUpperArm;
            public PlayableGraph graph;
            public AnimationClipPlayable clipPlayable;
            public AnimationClip currentClip;
            public float currentClipLen;
            public bool graphReady;

            public Vector3 standA;
            public Vector3 standB;
            public Vector3 retreatPos;
            public Quaternion faceWaterRot;
            public bool eastBank;

            public Vector3 pos;
            public Quaternion rot;
            public float patrolU;
            public bool toB;
            public float waitTimer;
            public float stormU;
            public float pullTimer;
            public Quaternion pullLookRot;
            public float animTimer;
            public float phase;
            public bool walking;
            public bool visualsEnabled;
        }

        private struct BundleFlight
        {
            public bool active;
            public Vector3 startPos;
            public Vector3 endPos;
            public float elapsed;
            public float duration;
            public float arcHeight;
            public float yaw;
            public float scale;
        }

        private static bool loggedCapsuleFallback;

        public static KaliCrewWorkers Instance { get; private set; }

        public int ActiveWorkerCount => builtWorkerCount;
        public int VisibleWorkerCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < builtWorkerCount; i++)
                {
                    if (workers[i].go != null && workers[i].visualsEnabled) n++;
                }
                return n;
            }
        }
        public int ActiveFlightCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < MaxFlights; i++)
                {
                    if (flights[i].active) n++;
                }
                return n;
            }
        }
        public int TotalPullsTriggered => totalPullsTriggered;
        public bool UsedFallbackCapsule => usedFallbackCapsule;

        private readonly WorkerSlot[] workers = new WorkerSlot[MaxWorkers];
        private readonly BundleFlight[] flights = new BundleFlight[MaxFlights];
        private readonly RaycastHit[] rayBuf = new RaycastHit[32];
        private readonly Collider[] overlapBuf = new Collider[16];

        private RiverGameManager boundGm;
        private GameObject workerTemplate;
        private MaterialPropertyBlock propBlock;
        private AnimationClip idleClip;
        private AnimationClip walkClip;
        private AnimationClip pullClip;
        private Texture2D templatePalette;
        private float templateScale = 1f;
        private bool pullPlayReverse;
        private bool usedFallbackCapsule;

        private Mesh bundleMesh;
        private Material bundleMaterial;
        private float bundleScale = 0.45f;
        private bool searchedBundleVariant;

        private int builtWorkerCount;
        private int lastEdgeVersion = -1;
        private int nextPullWorker;
        private int totalPullsTriggered;
        private bool tookPositionsThisTick;
        private bool destroying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            loggedCapsuleFallback = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AttachToScene()
        {
            if (Instance != null || FindObjectOfType<KaliCrewWorkers>() != null) return;
            RiverGameManager gm = RiverGameManager.Instance != null ? RiverGameManager.Instance : FindObjectOfType<RiverGameManager>();
            if (gm == null) return;

            GameObject go = new GameObject("KaliCrewWorkers");
            go.AddComponent<KaliCrewWorkers>();
        }

        public static int WorkerCountForLevel(int level)
        {
            return Mathf.Clamp(level, 0, 3) * 2;
        }

        public static string FormatHudLine(int level, string statusLabel)
        {
            if (level <= 0) return string.Empty;
            if (statusLabel == "aktif" && level <= RiverGameManager.CrewLevels.Length)
            {
                int rate = Mathf.RoundToInt(RiverGameManager.CrewLevels[level - 1].BundlesPerSecond);
                return $"Regu Lv {level}: {statusLabel} ({rate}/dtk)";
            }
            return $"Regu Lv {level}: {statusLabel}";
        }

        public GameObject GetWorkerObject(int index)
        {
            return index >= 0 && index < builtWorkerCount ? workers[index].go : null;
        }

        public Vector3 GetWorkerStandPoint(int index)
        {
            return index >= 0 && index < builtWorkerCount ? workers[index].standA : Vector3.zero;
        }

        public bool IsWorkerVisible(int index)
        {
            return index >= 0 && index < builtWorkerCount && workers[index].go != null && workers[index].visualsEnabled;
        }

        public void InitializeForManager(RiverGameManager manager)
        {
            BindManager(manager);
            SyncNow();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                DestroyObjectSafe(gameObject);
                return;
            }
            Instance = this;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        private void Start()
        {
            RiverGameManager gm = boundGm != null ? boundGm : (RiverGameManager.Instance != null ? RiverGameManager.Instance : FindObjectOfType<RiverGameManager>());
            BindManager(gm);
            SyncNow();
        }

        private void OnDestroy()
        {
            destroying = true;
            UnbindManager();
            ClearWorkers();
            if (workerTemplate != null)
            {
                DestroyObjectSafe(workerTemplate);
                workerTemplate = null;
            }
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            StepWorkers(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || destroying) return;
            ApplyWorkerBonePoses();
            DrawFlyingBundles();
        }

        /// <summary>
        /// Advances worker movement, storm retreat, animations, and flying bundle arcs. Public for deterministic EditMode QA tests.
        /// </summary>
        public void StepWorkers(float dt)
        {
            if (destroying) return;

            RiverGameManager gm = EnsureManagerBound();
            if (gm == null)
            {
                ClearWorkers();
                ClearFlights();
                return;
            }

            SyncIfNeeded();

            KaliGameState state = gm.State;
            if (state == KaliGameState.Paused)
            {
                return;
            }

            if (state != KaliGameState.Playing)
            {
                SetAllWorkersVisible(false);
                ClearFlights();
                return;
            }

            bool storm = gm.isMonsoonStorm;
            float waterY = gm.currentWaterLevelY;
            bool retreat = storm || waterY >= 1.35f;
            bool active = gm.CrewActive;
            float clampedDt = Mathf.Max(0f, dt);

            if (retreat || !active)
            {
                ClearFlights();
            }
            else
            {
                StepFlights(clampedDt);
            }

            Camera cam = Application.isPlaying ? Camera.main : null;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
            bool hasCam = cam != null;
            float cullSqr = CullDistanceM * CullDistanceM;

            for (int i = 0; i < builtWorkerCount; i++)
            {
                StepSingleWorker(ref workers[i], clampedDt, retreat, active, waterY, hasCam, camPos, cullSqr);
            }
        }

        private void SyncIfNeeded()
        {
            if (boundGm == null) return;
            int wanted = WorkerCountForLevel(boundGm.crewLevel);

            if (wanted != builtWorkerCount)
            {
                RebuildWorkers(wanted);
                return;
            }

            if (builtWorkerCount > 0 && KaliRiverBanks.EdgeVersion != lastEdgeVersion)
            {
                AssignAllStandPoints(resetCurrentPos: true);
            }
        }

        private void SyncNow()
        {
            if (boundGm == null)
            {
                ClearWorkers();
                return;
            }
            RebuildWorkers(WorkerCountForLevel(boundGm.crewLevel));
        }

        private RiverGameManager EnsureManagerBound()
        {
            if (boundGm != null) return boundGm;
            RiverGameManager gm = RiverGameManager.Instance != null ? RiverGameManager.Instance : FindObjectOfType<RiverGameManager>();
            if (gm != null) BindManager(gm);
            return boundGm;
        }

        private void BindManager(RiverGameManager gm)
        {
            if (boundGm == gm) return;
            UnbindManager();
            boundGm = gm;
            if (boundGm == null) return;

            boundGm.OnStateChanged += OnManagerChanged;
            boundGm.OnRunReset += OnManagerRunReset;
            boundGm.OnGameStateChanged += OnManagerGameStateChanged;
            boundGm.OnWeatherChanged += OnManagerWeatherChanged;
            boundGm.OnCrewWorked += HandleCrewWorked;
            boundGm.OnCrewTake += HandleCrewTake;
        }

        private void UnbindManager()
        {
            if (boundGm == null) return;
            boundGm.OnStateChanged -= OnManagerChanged;
            boundGm.OnRunReset -= OnManagerRunReset;
            boundGm.OnGameStateChanged -= OnManagerGameStateChanged;
            boundGm.OnWeatherChanged -= OnManagerWeatherChanged;
            boundGm.OnCrewWorked -= HandleCrewWorked;
            boundGm.OnCrewTake -= HandleCrewTake;
            boundGm = null;
        }

        private void OnManagerChanged()
        {
            // The manager announces every money, trust and crew tick: rebuild only when the crew level really changed,
            // otherwise the workers and the flying bundles would be thrown away every second.
            SyncIfNeeded();
        }

        private void OnManagerRunReset()
        {
            ClearFlights();
            totalPullsTriggered = 0;
            nextPullWorker = 0;
            SyncNow();
        }

        private void OnManagerGameStateChanged(KaliGameState state)
        {
            SyncIfNeeded();
            if (state != KaliGameState.Playing && state != KaliGameState.Paused)
            {
                SetAllWorkersVisible(false);
                ClearFlights();
            }
            else if (boundGm != null && !boundGm.isMonsoonStorm && boundGm.currentWaterLevelY < 1.35f)
            {
                SetAllWorkersVisible(true); // back from the title or a pause; a storm keeps them hidden until it ends
            }
        }

        private void OnManagerWeatherChanged(bool storm)
        {
            if (storm)
            {
                ClearFlights();
                for (int i = 0; i < builtWorkerCount; i++) workers[i].pullTimer = 0f;
            }
            else
            {
                bool show = boundGm != null && (boundGm.State == KaliGameState.Playing || boundGm.State == KaliGameState.Paused);
                SetAllWorkersVisible(show);
            }
        }

        private void HandleCrewTake(Vector3 bundleWorldPos)
        {
            if (boundGm == null || !boundGm.CrewActive || builtWorkerCount <= 0) return;
            tookPositionsThisTick = true;
            TriggerWorkerPull(bundleWorldPos);
        }

        private void HandleCrewWorked(int taken, Vector3 gatePos)
        {
            if (tookPositionsThisTick)
            {
                tookPositionsThisTick = false;
                return;
            }
            if (taken <= 0 || boundGm == null || !boundGm.CrewActive || builtWorkerCount <= 0) return;
            TriggerWorkerPull(gatePos);
        }

        private void TriggerWorkerPull(Vector3 fromPos)
        {
            if (builtWorkerCount <= 0) return;
            int idx = nextPullWorker % builtWorkerCount;
            nextPullWorker = (idx + 1) % builtWorkerCount;

            ref WorkerSlot w = ref workers[idx];
            w.pullTimer = PullDurationSec;

            Vector3 dir = fromPos - w.pos;
            dir.y = 0f;
            w.pullLookRot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : w.faceWaterRot;
            totalPullsTriggered++;

            SpawnFlight(fromPos, idx);
        }

        private void SpawnFlight(Vector3 fromPos, int workerIdx)
        {
            ref WorkerSlot w = ref workers[workerIdx];
            Vector3 fwd = w.pullLookRot * Vector3.forward;
            Vector3 handPos = w.pos + Vector3.up * 1.05f + fwd * 0.35f;

            // Reuse any inactive slot; if all 6 are full, recycle the oldest flight in slot 0..MaxFlights-1.
            int pick = 0;
            float highestElapsed = -1f;
            for (int i = 0; i < MaxFlights; i++)
            {
                if (!flights[i].active)
                {
                    pick = i;
                    break;
                }
                if (flights[i].elapsed > highestElapsed)
                {
                    highestElapsed = flights[i].elapsed;
                    pick = i;
                }
            }

            flights[pick] = new BundleFlight
            {
                active = true,
                startPos = fromPos,
                endPos = handPos,
                elapsed = 0f,
                duration = Mathf.Lerp(0.65f, 0.85f, (pick % 3) * 0.5f),
                arcHeight = Mathf.Max(1.4f, Mathf.Abs(handPos.y - fromPos.y) + 0.9f),
                yaw = (workerIdx * 67f + pick * 43f) % 360f,
                scale = bundleScale
            };
        }

        private void StepFlights(float dt)
        {
            for (int i = 0; i < MaxFlights; i++)
            {
                if (!flights[i].active) continue;
                flights[i].elapsed += dt;
                if (flights[i].elapsed >= flights[i].duration)
                {
                    flights[i].active = false;
                }
            }
        }

        private void ClearFlights()
        {
            for (int i = 0; i < MaxFlights; i++) flights[i].active = false;
        }

        private void RebuildWorkers(int targetCount)
        {
            ClearWorkers();
            ClearFlights();
            nextPullWorker = 0;

            if (targetCount <= 0)
            {
                builtWorkerCount = 0;
                return;
            }

            EnsureTemplate();
            builtWorkerCount = Mathf.Clamp(targetCount, 0, MaxWorkers);

            for (int i = 0; i < builtWorkerCount; i++)
            {
                GameObject go = Instantiate(workerTemplate, transform);
                go.name = $"Crew_Worker_{i + 1}";
                go.SetActive(true);
                go.hideFlags = HideFlags.None;

                ref WorkerSlot slot = ref workers[i];
                slot = new WorkerSlot
                {
                    go = go,
                    renderers = go.GetComponentsInChildren<Renderer>(true),
                    animator = go.GetComponentInChildren<Animator>(true),
                    phase = i * 1.37f,
                    waitTimer = 1.2f + (i % 3) * 1.1f,
                    toB = (i & 1) == 0,
                    visualsEnabled = true
                };

                Transform rig = go.transform;
                slot.leftUpperLeg = rig.Find("VillagerRig/Hips/LeftUpperLeg");
                slot.leftLowerLeg = rig.Find("VillagerRig/Hips/LeftUpperLeg/LeftLowerLeg");
                slot.rightUpperLeg = rig.Find("VillagerRig/Hips/RightUpperLeg");
                slot.rightLowerLeg = rig.Find("VillagerRig/Hips/RightUpperLeg/RightLowerLeg");
                slot.leftUpperArm = rig.Find("VillagerRig/Hips/Spine/Chest/LeftShoulder/LeftUpperArm");
                slot.rightUpperArm = rig.Find("VillagerRig/Hips/Spine/Chest/RightShoulder/RightUpperArm");

                ApplyWorkerTint(slot.renderers, go.transform.Find("VillagerRig/Hips/Spine/Chest/Neck/Head"), ShirtTints[i % ShirtTints.Length]);
                if (Application.isPlaying) SetupWorkerGraph(ref slot, idleClip);
            }

            AssignAllStandPoints(resetCurrentPos: true);

            bool shouldShow = boundGm == null || boundGm.State == KaliGameState.Playing || boundGm.State == KaliGameState.Paused;
            if (boundGm != null && (boundGm.isMonsoonStorm || boundGm.currentWaterLevelY >= 1.35f))
            {
                for (int i = 0; i < builtWorkerCount; i++)
                {
                    workers[i].stormU = 1f;
                    workers[i].pos = workers[i].retreatPos;
                    if (workers[i].go != null) workers[i].go.transform.SetPositionAndRotation(workers[i].retreatPos, workers[i].rot);
                }
                shouldShow = false;
            }
            SetAllWorkersVisible(shouldShow);
        }

        private void ClearWorkers()
        {
            for (int i = 0; i < builtWorkerCount; i++)
            {
                DestroyWorkerGraph(ref workers[i]);
                if (workers[i].go != null) DestroyObjectSafe(workers[i].go);
                workers[i] = default;
            }
            builtWorkerCount = 0;
        }

        private void AssignAllStandPoints(bool resetCurrentPos)
        {
            float waterY = boundGm != null ? boundGm.currentWaterLevelY : 0f;
            KaliRiverBanks.EnsureBuilt(waterY);
            KaliBundleObstacles.EnsureBuilt(waterY);
            lastEdgeVersion = KaliRiverBanks.EdgeVersion;

            for (int i = 0; i < builtWorkerCount; i++)
            {
                bool east = (i & 1) == 1;
                float baseZ = PreferredSlotZ[i % PreferredSlotZ.Length];
                Vector3 a = FindValidStandPoint(baseZ, east, waterY, i);

                KaliRiverBanks.GetEdges(a.z, out float leftA, out float rightA);
                float midX = 0.5f * (leftA + rightA);
                bool actualEast = a.x >= midX;

                Vector3 b = FindPatrolPoint(a, actualEast, waterY, i);
                Vector3 retreat = FindRetreatPoint(a, actualEast, waterY);

                Vector3 waterDir = new Vector3(midX - a.x, 0f, 0f);
                Quaternion faceRot = waterDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(waterDir.normalized, Vector3.up) : Quaternion.identity;

                workers[i].eastBank = actualEast;
                workers[i].standA = a;
                workers[i].standB = b;
                workers[i].retreatPos = retreat;
                workers[i].faceWaterRot = faceRot;

                if (resetCurrentPos)
                {
                    bool shouldRetreat = (boundGm != null && boundGm.isMonsoonStorm) || waterY >= 1.35f;
                    Vector3 startPos = shouldRetreat ? retreat : a;
                    workers[i].pos = startPos;
                    workers[i].rot = faceRot;
                    workers[i].patrolU = 0f;
                    workers[i].stormU = shouldRetreat ? 1f : 0f;
                    workers[i].toB = true;
                    if (workers[i].go != null) workers[i].go.transform.SetPositionAndRotation(startPos, faceRot);
                }
            }
        }

        private Vector3 FindValidStandPoint(float baseZ, bool eastBank, float waterY, int currentWorkerIndex)
        {
            for (int zi = 0; zi < SearchZOffsets.Length; zi++)
            {
                float z = Mathf.Clamp(baseZ + SearchZOffsets[zi], MinStandZ, MaxStandZ);
                for (int oi = 0; oi < SearchBankOffsets.Length; oi++)
                {
                    if (TryEvaluateBankCandidate(z, eastBank, SearchBankOffsets[oi], waterY, currentWorkerIndex, enforceSpacing: true, out Vector3 pt))
                    {
                        return pt;
                    }
                }
            }

            // Broader sweep across [56, 73] on the preferred bank, then opposite bank, before giving up.
            for (int bankPass = 0; bankPass < 2; bankPass++)
            {
                bool tryEast = bankPass == 0 ? eastBank : !eastBank;
                for (float z = MinStandZ; z <= MaxStandZ; z += 1.5f)
                {
                    for (float off = MinBankOffsetM; off <= 5.0f; off += 0.6f)
                    {
                        // Spacing stays on for the opposite bank too, so workers that cannot use their own bank never pile on one spot.
                        if (TryEvaluateBankCandidate(z, tryEast, off, waterY, currentWorkerIndex, enforceSpacing: true, out Vector3 pt))
                        {
                            return pt;
                        }
                    }
                }
            }

            KaliRiverBanks.GetEdges(baseZ, out float fbLeft, out float fbRight);
            float fbX = eastBank ? fbRight + MinBankOffsetM : fbLeft - MinBankOffsetM;
            float fbY = SampleGroundHeight(fbX, baseZ, waterY, out bool _, out bool _);
            return new Vector3(fbX, fbY, baseZ);
        }

        private Vector3 FindPatrolPoint(Vector3 standA, bool eastBank, float waterY, int workerCountUpToNow)
        {
            float dir = standA.z > 65f ? -1f : 1f;
            for (int sign = 0; sign < 2; sign++)
            {
                float d = (sign == 0 ? dir : -dir) * PatrolOffsetZ;
                float z = Mathf.Clamp(standA.z + d, MinStandZ, MaxStandZ);
                if (Mathf.Abs(z - standA.z) < 0.75f) continue;

                for (int oi = 0; oi < 3; oi++)
                {
                    if (TryEvaluateBankCandidate(z, eastBank, SearchBankOffsets[oi], waterY, workerCountUpToNow, enforceSpacing: false, out Vector3 pt))
                    {
                        return pt;
                    }
                }
            }
            return standA;
        }

        private Vector3 FindRetreatPoint(Vector3 standA, bool eastBank, float waterY)
        {
            KaliRiverBanks.GetEdges(standA.z, out float leftEdge, out float rightEdge);
            float dirX = eastBank ? 1f : -1f;
            float rx = standA.x + dirX * StormRetreatDistM;
            if (eastBank) rx = Mathf.Max(rx, rightEdge + MinBankOffsetM + 2.0f);
            else rx = Mathf.Min(rx, leftEdge - MinBankOffsetM - 2.0f);
            float ry = SampleGroundHeight(rx, standA.z, waterY, out bool hasSceneGround, out bool blocked);
            if (!hasSceneGround || blocked) ry = standA.y;
            return new Vector3(rx, ry, standA.z);
        }

        private bool TryEvaluateBankCandidate(float z, bool eastBank, float offsetFromEdge, float waterY,
            int priorWorkerCount, bool enforceSpacing, out Vector3 pos)
        {
            pos = Vector3.zero;
            KaliRiverBanks.GetEdges(z, out float leftEdge, out float rightEdge);
            float x = eastBank ? rightEdge + offsetFromEdge : leftEdge - offsetFromEdge;

            // Keep well clear of measured water and any obstacle footprint.
            if (x >= leftEdge && x <= rightEdge) return false;
            if (KaliBundleObstacles.ContainsPoint(KaliBundleField.SliceOf(z), x, z)) return false;

            if (enforceSpacing)
            {
                float minSqr = MinWorkerSpacingM * MinWorkerSpacingM;
                for (int i = 0; i < priorWorkerCount; i++)
                {
                    float dx = workers[i].standA.x - x;
                    float dz = workers[i].standA.z - z;
                    if (dx * dx + dz * dz < minSqr) return false;
                }
            }

            float y = SampleGroundHeight(x, z, waterY, out bool hasSceneGround, out bool foundFlatGround, out bool blockedProp);
            if (blockedProp) return false;
            if (hasSceneGround && !foundFlatGround) return false;
            if (hasSceneGround && y <= waterY + 0.15f) return false;

            // Check chest-height overlap against solid scene buildings/pillars when scene geometry exists.
            if (hasSceneGround)
            {
                int ov = Physics.OverlapSphereNonAlloc(new Vector3(x, y + 0.9f, z), 0.40f, overlapBuf, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < ov; i++)
                {
                    Collider c = overlapBuf[i];
                    overlapBuf[i] = null;
                    if (c == null || c.isTrigger || IsGroundCollider(c)) continue;
                    return false;
                }
            }

            pos = new Vector3(x, y, z);
            return true;
        }

        private float SampleGroundHeight(float x, float z, float waterY, out bool hasSceneGround, out bool blockedProp)
        {
            return SampleGroundHeight(x, z, waterY, out hasSceneGround, out bool _, out blockedProp);
        }

        private float SampleGroundHeight(float x, float z, float waterY, out bool hasSceneGround, out bool foundFlatGround, out bool blockedProp)
        {
            float startY = Mathf.Max(waterY + 12f, 15f);
            int hitCount = Physics.RaycastNonAlloc(new Vector3(x, startY, z), Vector3.down, rayBuf, startY + 10f, ~0, QueryTriggerInteraction.Ignore);

            hasSceneGround = false;
            foundFlatGround = false;
            blockedProp = false;
            float bestFlatY = float.NegativeInfinity;
            float bestAnyY = float.NegativeInfinity;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = rayBuf[i].collider;
                if (col == null || col.isTrigger) continue;
                if (HasBlockedHierarchyName(col.transform))
                {
                    blockedProp = true;
                    return 0f;
                }
                if (IsGroundCollider(col))
                {
                    hasSceneGround = true;
                    if (rayBuf[i].point.y > bestAnyY) bestAnyY = rayBuf[i].point.y;
                    if (rayBuf[i].normal.y >= 0.85f)
                    {
                        foundFlatGround = true;
                        if (rayBuf[i].point.y > bestFlatY) bestFlatY = rayBuf[i].point.y;
                    }
                }
            }

            if (foundFlatGround && bestFlatY > float.NegativeInfinity) return bestFlatY;
            if (hasSceneGround && bestAnyY > float.NegativeInfinity) return bestAnyY;
            return 1.40f;
        }

        private static bool HasBlockedHierarchyName(Transform t)
        {
            while (t != null)
            {
                string n = t.name;
                if (!string.IsNullOrEmpty(n))
                {
                    for (int i = 0; i < PropBlockKeywords.Length; i++)
                    {
                        if (n.IndexOf(PropBlockKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    }
                }
                t = t.parent;
            }
            return false;
        }

        private static bool IsGroundCollider(Collider col)
        {
            // TerrainCollider is matched by name: the project has no Terrain Physics module reference.
            if (col.GetType().Name == "TerrainCollider") return true;
            Transform t = col.transform;
            while (t != null)
            {
                string n = t.name;
                if (!string.IsNullOrEmpty(n))
                {
                    if (n.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    if (n.StartsWith("Ground", StringComparison.OrdinalIgnoreCase)) return true;
                    if (n.IndexOf("Talud", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    if (n.IndexOf("Tanggul", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    if (n.IndexOf("Footpath", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
                t = t.parent;
            }
            return false;
        }

        private void StepSingleWorker(ref WorkerSlot w, float dt, bool storm, bool active, float waterY, bool hasCam, Vector3 camPos, float cullSqr)
        {
            if (w.go == null) return;

            Vector3 prevPos = w.pos;
            Vector3 patrolPos = Vector3.Lerp(w.standA, w.standB, w.patrolU);
            bool walking = false;
            bool shouldShow = true;

            if (storm)
            {
                w.pullTimer = 0f;
                float retreatLen = Mathf.Max(0.5f, Vector3.Distance(patrolPos, w.retreatPos));
                w.stormU = Mathf.MoveTowards(w.stormU, 1f, dt * StormWalkSpeed / retreatLen);
                w.pos = Vector3.Lerp(patrolPos, w.retreatPos, w.stormU);
                walking = w.stormU < 0.999f;
                shouldShow = walking;
            }
            else
            {
                if (w.stormU > 0.001f)
                {
                    float retreatLen = Mathf.Max(0.5f, Vector3.Distance(patrolPos, w.retreatPos));
                    w.stormU = Mathf.MoveTowards(w.stormU, 0f, dt * StormWalkSpeed / retreatLen);
                    w.pos = Vector3.Lerp(patrolPos, w.retreatPos, w.stormU);
                    walking = w.stormU > 0.001f;
                }
                else if (!active)
                {
                    w.pullTimer = 0f;
                    w.pos = patrolPos;
                }
                else if (w.pullTimer > 0f)
                {
                    w.pullTimer = Mathf.Max(0f, w.pullTimer - dt);
                    w.pos = patrolPos;
                }
                else
                {
                    float leg = Vector3.Distance(w.standA, w.standB);
                    if (leg > 0.25f)
                    {
                        if (w.waitTimer > 0f)
                        {
                            w.waitTimer = Mathf.Max(0f, w.waitTimer - dt);
                        }
                        else
                        {
                            float targetU = w.toB ? 1f : 0f;
                            w.patrolU = Mathf.MoveTowards(w.patrolU, targetU, dt * WalkSpeed / leg);
                            walking = true;
                            if (Mathf.Approximately(w.patrolU, targetU))
                            {
                                w.toB = !w.toB;
                                w.waitTimer = 3.5f + (w.phase % 2.5f);
                            }
                        }
                    }
                    w.pos = Vector3.Lerp(w.standA, w.standB, w.patrolU);
                }
            }

            if (walking || w.stormU > 0f)
            {
                float sampledY = SampleGroundHeight(w.pos.x, w.pos.z, waterY, out bool hasGround, out bool foundFlatGround, out bool blockedProp);
                if (hasGround && foundFlatGround && !blockedProp)
                {
                    w.pos.y = sampledY;
                }
            }

            w.animTimer += dt;
            w.walking = walking;

            Vector3 renderPos = w.pos;
            if (walking && walkClip == null) renderPos.y += Mathf.Abs(Mathf.Sin(w.animTimer * WalkStepRate + w.phase)) * 0.035f;

            Quaternion targetRot;
            if (w.pullTimer > 0f)
            {
                targetRot = w.pullLookRot;
            }
            else if (walking)
            {
                Vector3 move = w.pos - prevPos;
                move.y = 0f;
                targetRot = move.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(move.normalized, Vector3.up) : w.rot;
            }
            else
            {
                targetRot = w.faceWaterRot;
            }

            w.rot = dt > 0f ? Quaternion.Slerp(w.rot, targetRot, 1f - Mathf.Exp(-10f * dt)) : targetRot;
            w.go.transform.SetPositionAndRotation(renderPos, w.rot);

            bool inCamRange = !hasCam || (camPos - w.pos).sqrMagnitude <= cullSqr;
            bool finalShow = shouldShow && inCamRange;
            SetWorkerVisible(ref w, finalShow);
            if (!finalShow || !Application.isPlaying) return;

            AnimationClip wanted = (w.pullTimer > 0f && pullClip != null)
                ? pullClip
                : ((w.walking && walkClip != null) ? walkClip : idleClip);
            if (wanted != null)
            {
                if (!w.graphReady || w.currentClip != wanted) SetupWorkerGraph(ref w, wanted);
                if (w.graphReady && w.clipPlayable.IsValid())
                {
                    double clipTime;
                    if (w.pullTimer > 0f && wanted == pullClip)
                    {
                        float p = 1f - (w.pullTimer / PullDurationSec);
                        clipTime = pullPlayReverse
                            ? Mathf.Lerp(Mathf.Min(PullReverseStart, w.currentClipLen), PullReverseEnd, p)
                            : p * w.currentClipLen;
                    }
                    else
                    {
                        clipTime = (w.animTimer + w.phase) % Mathf.Max(0.1f, w.currentClipLen);
                    }
                    w.clipPlayable.SetTime(clipTime);
                }
            }
        }

        private void ApplyWorkerBonePoses()
        {
            if (walkClip != null) return;
            for (int i = 0; i < builtWorkerCount; i++)
            {
                ref WorkerSlot w = ref workers[i];
                if (!w.visualsEnabled || !w.walking) continue;
                float phase = w.animTimer * WalkStepRate + w.phase;
                float swing = Mathf.Sin(phase) * 24f;
                if (w.leftUpperLeg != null) w.leftUpperLeg.localRotation *= Quaternion.Euler(-swing, 0f, 0f);
                if (w.rightUpperLeg != null) w.rightUpperLeg.localRotation *= Quaternion.Euler(swing, 0f, 0f);
                if (w.leftLowerLeg != null) w.leftLowerLeg.localRotation *= Quaternion.Euler(Mathf.Max(0f, swing) * 1.2f, 0f, 0f);
                if (w.rightLowerLeg != null) w.rightLowerLeg.localRotation *= Quaternion.Euler(Mathf.Max(0f, -swing) * 1.2f, 0f, 0f);
                if (w.leftUpperArm != null) w.leftUpperArm.localRotation *= Quaternion.Euler(0f, 0f, swing * 0.7f);
                if (w.rightUpperArm != null) w.rightUpperArm.localRotation *= Quaternion.Euler(0f, 0f, swing * 0.7f);
            }
        }

        private void DrawFlyingBundles()
        {
            EnsureBundleVisual();
            if (bundleMesh == null || bundleMaterial == null) return;

            for (int i = 0; i < MaxFlights; i++)
            {
                ref BundleFlight f = ref flights[i];
                if (!f.active) continue;

                float u = Mathf.Clamp01(f.elapsed / Mathf.Max(0.05f, f.duration));
                Vector3 pos = Vector3.Lerp(f.startPos, f.endPos, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * f.arcHeight;
                Quaternion rot = Quaternion.Euler(u * 220f, f.yaw + u * 180f, 0f);
                float s = f.scale * (1f - 0.35f * u * u);
                Graphics.DrawMesh(bundleMesh, Matrix4x4.TRS(pos, rot, Vector3.one * s), bundleMaterial, 0);
            }
        }

        private void EnsureBundleVisual()
        {
            if (searchedBundleVariant) return;
            KaliBundleField field = KaliBundleField.Instance != null ? KaliBundleField.Instance : FindObjectOfType<KaliBundleField>();
            if (field == null || field.variants == null) return;
            searchedBundleVariant = true;

            int pick = -1;
            for (int i = 0; i < field.variants.Length; i++)
            {
                KaliBundleField.Variant vr = field.variants[i];
                if (vr.mesh == null || vr.material == null) continue;
                if (pick < 0) pick = i;
                if (vr.wasteClass == WasteClass.Normal)
                {
                    pick = i;
                    break;
                }
            }

            if (pick >= 0)
            {
                bundleMesh = field.variants[pick].mesh;
                bundleMaterial = field.variants[pick].material;
                bundleScale = field.variants[pick].scale > 0.01f ? field.variants[pick].scale : 0.45f;
            }
        }

        private void EnsureTemplate()
        {
            if (workerTemplate != null) return;

            KaliAmbientNpc src = PickSourceVillager();
            if (src != null)
            {
                usedFallbackCapsule = false;
                idleClip = src.idleClip;
                walkClip = src.walkClip;
                pullClip = src.pullFromRiverClip != null
                    ? src.pullFromRiverClip
                    : (src.throwTrashClip != null
                        ? src.throwTrashClip
                        : (src.carryBinClip != null ? src.carryBinClip : (src.talkClip != null ? src.talkClip : src.idleClip)));
                pullPlayReverse = src.pullFromRiverClip == null && pullClip != null && pullClip == src.throwTrashClip;
                templatePalette = src.paletteTexture;
                templateScale = Mathf.Clamp(src.baseUniformScale > 0.1f ? src.baseUniformScale : 1f, 0.90f, 1.15f);

                string rodName = src.rodPivot != null ? src.rodPivot.name : null;
                string propName = src.propRoot != null ? src.propRoot.name : null;

                GameObject tpl = Instantiate(src.gameObject);
                tpl.name = "Crew_Worker_Template";
                tpl.SetActive(false);
                tpl.hideFlags = HideFlags.HideAndDontSave;
                StripTemplateComponents(tpl, rodName, propName);
                if (idleClip != null) idleClip.SampleAnimation(tpl, 0f);
                tpl.transform.localScale = Vector3.one * templateScale;
                workerTemplate = tpl;
                return;
            }

            usedFallbackCapsule = true;
            if (!loggedCapsuleFallback)
            {
                loggedCapsuleFallback = true;
                Debug.Log("[KALI] KaliCrewWorkers: no baked KaliAmbientNpc found; using capsule fallback.");
            }

            GameObject root = new GameObject("Crew_Worker_FallbackTemplate");
            root.SetActive(false);
            root.hideFlags = HideFlags.HideAndDontSave;
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            cap.name = "Body";
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            cap.transform.localScale = new Vector3(0.55f, 0.9f, 0.55f);
            Collider capCol = cap.GetComponent<Collider>();
            if (capCol != null) DestroyImmediate(capCol);
            workerTemplate = root;
        }

        private static KaliAmbientNpc PickSourceVillager()
        {
            KaliAmbientNpc[] all = FindObjectsOfType<KaliAmbientNpc>(true);
            KaliAmbientNpc best = null;
            int bestScore = -1;

            for (int i = 0; i < all.Length; i++)
            {
                KaliAmbientNpc npc = all[i];
                if (npc == null) continue;
                int score = 0;
                if (npc.subBehavior == AmbientNpcSubBehavior.Standard) score += 120;
                if (npc.role == AmbientNpcRole.Chatter) score += 100;
                else if (npc.role == AmbientNpcRole.Fisher) score += 80;
                else if (npc.role == AmbientNpcRole.Washer) score += 30;
                else if (npc.role == AmbientNpcRole.Kids) score -= 50;
                if (npc.subBehavior == AmbientNpcSubBehavior.CrouchedWasher || npc.subBehavior == AmbientNpcSubBehavior.SeatedFisher) score -= 90;
                if (npc.baseUniformScale >= 0.85f) score += 20;
                if (npc.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) score += 10;
                if (npc.pullFromRiverClip != null) score += 5;
                if (npc.throwTrashClip != null) score += 5;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = npc;
                }
            }
            return best;
        }

        // DestroyImmediate guarantees instantiated clones never inherit pending-destroy scripts or colliders.
        private static void StripTemplateComponents(GameObject tpl, string rodName, string propName)
        {
            Transform[] transforms = tpl.GetComponentsInChildren<Transform>(true);
            for (int i = transforms.Length - 1; i >= 0; i--)
            {
                Transform t = transforms[i];
                if (t == null || t == tpl.transform) continue;
                string n = t.name;
                bool isProp = (!string.IsNullOrEmpty(rodName) && n == rodName)
                    || (!string.IsNullOrEmpty(propName) && n == propName)
                    || n.StartsWith("NPC_CarryBin", StringComparison.Ordinal)
                    || n.StartsWith("Rod_", StringComparison.Ordinal)
                    || n.IndexOf("FishingRod", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isProp) DestroyImmediate(t.gameObject);
            }

            foreach (KaliAmbientNpc c in tpl.GetComponentsInChildren<KaliAmbientNpc>(true)) DestroyImmediate(c);
            foreach (KaliNpcInteractable c in tpl.GetComponentsInChildren<KaliNpcInteractable>(true)) DestroyImmediate(c);
            foreach (KaliHitStagger c in tpl.GetComponentsInChildren<KaliHitStagger>(true)) DestroyImmediate(c);
            foreach (KaliHeadLook c in tpl.GetComponentsInChildren<KaliHeadLook>(true)) DestroyImmediate(c);
            foreach (Collider c in tpl.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            foreach (Rigidbody r in tpl.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(r);

            for (int i = 0; i < tpl.transform.childCount; i++)
            {
                Transform child = tpl.transform.GetChild(i);
                if (child == null) continue;
                if (child.name.IndexOf("Rig", StringComparison.OrdinalIgnoreCase) >= 0
                    || child.name.IndexOf("Armature", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    child.localPosition = Vector3.zero;
                    child.localRotation = Quaternion.identity;
                }
            }

            foreach (Renderer r in tpl.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            foreach (Animator a in tpl.GetComponentsInChildren<Animator>(true))
            {
                a.enabled = true;
                a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                a.applyRootMotion = false;
            }
        }

        private void ApplyWorkerTint(Renderer[] renderers, Transform head, Color tint)
        {
            if (renderers == null) return;
            if (propBlock == null) propBlock = new MaterialPropertyBlock();

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                bool isBody = r is SkinnedMeshRenderer || (head != null && r.transform.IsChildOf(head));
                if (!isBody && !usedFallbackCapsule) continue;

                r.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, tint);
                propBlock.SetColor(ColorId, tint);
                if (templatePalette != null) propBlock.SetTexture(BaseMapId, templatePalette);
                r.SetPropertyBlock(propBlock);
            }
        }

        private static void SetupWorkerGraph(ref WorkerSlot w, AnimationClip clip)
        {
            DestroyWorkerGraph(ref w);
            w.currentClip = clip;
            if (w.animator == null || clip == null) return;

            w.currentClipLen = Mathf.Max(0.1f, clip.length);
            w.graph = PlayableGraph.Create("KALI_Crew_" + w.go.GetInstanceID());
            w.graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(w.graph, "CrewAnim", w.animator);
            w.clipPlayable = AnimationClipPlayable.Create(w.graph, clip);
            w.clipPlayable.SetSpeed(0.0);
            output.SetSourcePlayable(w.clipPlayable);
            w.graph.Play();
            w.graphReady = true;
        }

        private static void DestroyWorkerGraph(ref WorkerSlot w)
        {
            if (w.graph.IsValid()) w.graph.Destroy();
            w.graphReady = false;
        }

        private void SetAllWorkersVisible(bool visible)
        {
            for (int i = 0; i < builtWorkerCount; i++) SetWorkerVisible(ref workers[i], visible);
        }

        private static void SetWorkerVisible(ref WorkerSlot w, bool visible)
        {
            if (w.visualsEnabled == visible) return;
            w.visualsEnabled = visible;

            if (w.renderers != null)
            {
                for (int i = 0; i < w.renderers.Length; i++)
                {
                    if (w.renderers[i] != null) w.renderers[i].enabled = visible;
                }
            }
            if (w.animator != null) w.animator.enabled = visible;
        }

        private static void DestroyObjectSafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
