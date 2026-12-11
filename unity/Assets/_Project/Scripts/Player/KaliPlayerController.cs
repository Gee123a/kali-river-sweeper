using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using KaliRiverSweeper.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KaliRiverSweeper.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class KaliPlayerController : MonoBehaviour
    {
        [Header("Movement, Swimming & Boat")]
        public float walkSpeed = 6.5f;
        public float sprintSpeed = 10.5f;
        public float swimSpeed = 4.2f;
        public float swimSprintSpeed = 6.2f;
        public float exhaustedSwimSpeedMultiplier = 0.55f;
        public float swimSurfaceOffset = 0.25f;
        public float swimClimbVerticalSpeed = 6.5f;
        public float boatSpeed = 10.0f;
        public float boatRideHeight = 0.80f;
        public GameObject boatVisualPrefab;
        public Vector3 boatVisualEuler;
        public float boatVisualYOffset;
        public float freeCamSpeed = 18f;
        public float dockInteractRange = 8.5f;

        [Header("Tool Socket (Optional)")]
        public Transform toolSocket;
        public GameObject[] toolPrefabs;

        [Header("State")]
        public bool isInBoat;
        public bool isSwimming;
        public bool isFreeCam;
        private bool isAboardExcavator;

        public event Action<bool, DiscardStationType, bool, string> OnNearbyHubChanged;
        public event Action<bool, bool, string> OnNearbyDermagaChanged;
        public event Action OnShopRequested;
        public event Action OnShopClosed;
        public event Action<bool> OnSwimStateChanged;

        public bool IsInBoat => isInBoat;
        public bool IsAboardExcavator => isAboardExcavator;
        public Transform Excavator => ParkedExcavator();
        public bool IsSwimming => isSwimming;
        public bool IsFreeCam => isFreeCam;
        public float NextScoopTime => nextScoopTime;
        public float ScoopCooldownProgress
        {
            get
            {
                float rem = nextScoopTime - Time.time;
                if (rem <= 0f) return 1f;
                float cd = isAboardExcavator ? RiverGameManager.ExcavatorScoopCooldown
                    : RiverGameManager.Instance != null ? Mathf.Max(0.05f, RiverGameManager.Instance.EquippedTool.Cooldown) : 0.45f;
                return Mathf.Clamp01(1f - (rem / cd));
            }
        }

        public bool IsShopOpen { get; private set; }
        // Spec C2: which slot/role the aimed target needs (empty when the equipped role fits).
        public string AimHint { get; private set; } = string.Empty;
        public Vector3 AimPoint { get; private set; } // where a click would scoop

        // HUD query for the three hold actions: Q dump, Shift+X flush, [E] sell-all at Pengepul.
        public string HoldLabel => pengepulHoldTimer > 0f && !pengepulHoldDone ? "Tahan E · Jual semua"
            : flushHoldTimer > 0f ? "Tahan Shift+X · Buka pintu air" : qHoldTimer > 0f ? "Tahan Q · Buang muatan" : null;
        public bool IsSellHolding => pengepulHoldTimer > 0f && !pengepulHoldDone;
        public float HoldProgress => Mathf.Clamp01(pengepulHoldTimer > 0f ? pengepulHoldTimer / 1.0f
            : flushHoldTimer > 0f ? flushHoldTimer / 1.5f : qHoldTimer / 0.5f);
        public bool HasNearbyHub { get; private set; }
        public DiscardStationType NearbyStationType { get; private set; }
        public bool NearbyIsKopdes { get; private set; }
        public string NearbyHubName { get; private set; } = string.Empty;
        public bool HasNearbyDermaga { get; private set; }
        public bool NearbyDermagaIsInBoat { get; private set; }
        public string NearbyDermagaName { get; private set; } = string.Empty;

        private const float HubPollInterval = 0.1f;

        private CharacterController controller;
        private Camera cam;
        private Vector3 initialSpawnPos;
        public const float WorldFloorY = -10f; // below this the player has fallen out of the map (same floor as IsSane)
        private float initialYaw;
        private float yaw;
        private float pitch;
        private float verticalVel;
        private JumpState jump;
        private bool stuckToGround, wading, hopAnnounced;
        private Transform ride;
        private float rideY, footRadius;
        private float nextScoopTime;
        private bool scoopHolding; // the left button went down in the game and is still down
        public bool IsScoopHeld => scoopHolding;
        private float nextPaddleSplashTime;
        private float nextHubPollTime;
        private float climbOutAssistTimer;
        private const float SwimHopSeconds = 0.45f, SwimHopHeight = 0.4f;
        private float swimHopElapsed = SwimHopSeconds; // at or past SwimHopSeconds: no hop running
        private float qHoldTimer;
        private bool qHoldWarned;
        private float flushHoldTimer;
        private bool flushHoldWarned;
        private float pengepulHoldTimer;
        private bool pengepulHoldDone;
        private int lastEquippedVisualIndex = -1;
        private GameObject activeToolVisual;
        private Quaternion toolSocketBaseRot = Quaternion.identity;
        private float toolSwingTimer;
        private Animator toolAnimator; // JC arms rig (PF_PlayerArms / PF_ToolHolderRig); null = procedural fallback
        private static readonly int ScoopTriggerId = Animator.StringToHash("Scoop");
        private static readonly int HookTriggerId = Animator.StringToHash("Hook");
        private GameObject boatVisual;
        private Transform leftArmBone, leftHandBone; // cached at equip; LateUpdate re-zeroes them (Animator scale curves)
        private bool hideLeftArm;

        public const float StuckSecondsToUnlock = 6.0f;
        public const float StuckMaxMoveDistance = 0.25f;
        // Saya terjebak: once per minute of play (game time, so a paused menu does not count it down). Still stuck where it
        // dropped you? Press again for free within UnstuckRetrySeconds while still within UnstuckRetryRadius of that spot: each retry lands somewhere new
        // (recent spots are skipped), but always within UnstuckSearchZ of where you first got stuck, so chaining retries
        // never turns into travel. Usable while drowning (stuck in the water is real), but then it costs HP.
        public const float UnstuckCooldownSeconds = 60f, UnstuckRetryRadius = 8f, UnstuckRetrySeconds = 30f, UnstuckDrowningHpCost = 15f;
        private static readonly float[] UnstuckSearchZ = { 0f, 4f, -4f, 8f, -8f, 14f, -14f, 22f, -22f, 30f, -30f };
        private const float RecentLandingRadius = 3f;
        private float unstuckReadyAt, lastLandingTime;
        private Vector3 unstuckOrigin, lastLanding;
        private bool hasLanding;
        private readonly Vector3[] recentLandings = new Vector3[4];
        private int recentLandingCount, recentLandingNext;
        public float UnstuckSecondsLeft => Mathf.Max(0f, unstuckReadyAt - Time.time);
        public bool IsUnstuckRetry => hasLanding && Time.time - lastLandingTime < UnstuckRetrySeconds
            && FlatDistance(transform.position, lastLanding) < UnstuckRetryRadius;
        public bool CanUnstuck => UnstuckSecondsLeft <= 0f || IsUnstuckRetry;
        private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private float stuckTimer;
        private bool stuckUnlocked;
        private Vector3 stuckAnchorPos;
        private bool stuckAnchorSet;

        public bool IsStuckUnlocked => stuckUnlocked;
        public float StuckSeconds => stuckTimer;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            controller.minMoveDistance = 0f; // Unity's recommendation
            controller.slopeLimit = SlopeLimitDeg; // same limit as the ground probe (the scene still says 45)
            footRadius = controller.radius;
            cam = GetComponentInChildren<Camera>();
            if (cam != null) cam.fieldOfView = KaliSettings.FieldOfView;
            initialSpawnPos = transform.position;
            yaw = transform.eulerAngles.y;
            initialYaw = yaw;

#if !ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            Debug.LogWarning("[KALI] Neither Unity Input System nor Legacy Input Manager is active in Player Settings. Player controls will be disabled.");
#endif
        }

        public void ResetToInitialSpawn()
        {
            CloseShop();
            isInBoat = false;
            isAboardExcavator = false; // the manager's flag is cleared by RestartRun
            isAboardTruk = false;
            RestoreExcavatorPose();
            RestoreTrukPose();
            climbOutAssistTimer = 0f;
            SetSwimmingState(RiverGameManager.Instance, false, false, false);
            isFreeCam = false;
            verticalVel = 0f;
            yaw = initialYaw;
            pitch = 0f;
            qHoldTimer = 0f;
            flushHoldTimer = 0f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cam != null) cam.transform.localRotation = Quaternion.identity;
            ResetStuckMonitor();
            TeleportPlayer(initialSpawnPos);
            RefreshNearbyHub();
        }

        // ---------------- save (Wesley 6 Dec) ----------------

        /// <summary>Writes where the player stands and looks, what they ride, and where the excavator is.</summary>
        public void CaptureSavePose(KaliSaveData data)
        {
            data.hasPose = true;
            data.playerPos = transform.position;
            data.playerYaw = yaw;
            data.playerPitch = pitch;
            data.inBoat = isInBoat;
            data.aboardExcavator = isAboardExcavator;
            data.aboardTruk = isAboardTruk;
            Transform truk = ParkedTruk();
            data.hasTrukPose = truk != null;
            if (truk != null)
            {
                data.trukPos = truk.position;
                data.trukRot = truk.rotation;
            }
            Transform parked = ParkedExcavator();
            data.hasExcavatorPose = parked != null;
            if (parked != null)
            {
                data.excavatorPos = parked.position;
                data.excavatorRot = parked.rotation;
            }
        }

        /// <summary>Puts the saved pose back. Call after ResetToInitialSpawn; a missing or broken pose keeps the spawn.</summary>
        public void ApplySavePose(KaliSaveData data)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            Transform parked = ParkedExcavator();
            if (data.hasExcavatorPose && parked != null && IsSane(data.excavatorPos))
                parked.SetPositionAndRotation(data.excavatorPos, NormalisedOr(data.excavatorRot, parked.rotation));
            Transform truk = ParkedTruk();
            if (data.hasTrukPose && truk != null && IsSane(data.trukPos))
                truk.SetPositionAndRotation(data.trukPos, NormalisedOr(data.trukRot, truk.rotation));
            if (!data.hasPose || !IsSane(data.playerPos)) return;

            yaw = data.playerYaw;
            pitch = Mathf.Clamp(data.playerPitch, -85f, 85f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cam != null) cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            verticalVel = 0f;

            bool aboard = data.aboardExcavator && parked != null && gm != null && gm.excavatorUnlocked;
            bool boat = !aboard && data.inBoat && gm != null && gm.sampanUnlocked;
            bool driving = !aboard && !boat && data.aboardTruk && truk != null && gm != null && gm.trukOwned;
            isAboardExcavator = aboard;
            isInBoat = boat;
            isAboardTruk = driving;
            if (gm != null)
            {
                gm.isPlayerAboardExcavator = aboard;
                gm.isPlayerInBoat = boat;
                gm.isPlayerAboardTruk = driving;
            }
            TeleportPlayer(aboard ? ExcavatorCab(parked) : driving ? TrukCab(truk) : data.playerPos);
            ResetStuckMonitor();
            RefreshNearbyHub();
        }

        // Inside the 130 x 180 m map with a little margin, and not NaN.
        private static bool IsSane(Vector3 p) =>
            !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) &&
            Mathf.Abs(p.x) < 70f && Mathf.Abs(p.z) < 95f && p.y > -10f && p.y < 60f;

        private static Quaternion NormalisedOr(Quaternion q, Quaternion fallback)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return m < 0.5f || float.IsNaN(m) ? fallback : new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
        }

        private void Start()
        {
            if (toolSocket != null) toolSocketBaseRot = toolSocket.localRotation;
            toolAnimator = toolSocket != null ? toolSocket.GetComponentInParent<Animator>() : null;
            if (RiverGameManager.Instance != null)
            {
                RiverGameManager.Instance.OnEquippedToolChanged += OnEquippedToolChanged;
                OnEquippedToolChanged(RiverGameManager.Instance.EquippedTool);
            }
            RefreshNearbyHub();
        }

        private void OnDestroy()
        {
            if (RiverGameManager.Instance != null)
            {
                RiverGameManager.Instance.OnEquippedToolChanged -= OnEquippedToolChanged;
            }
        }

        private void Update()
        {
            SyncBoatVisual();
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm != null && (gm.State != KaliGameState.Playing || gm.activeEnding != GameEnding.None))
            {
                // Spec I: input frozen outside Playing. Title is driven by the menu; Esc resumes from Paused; [R] restarts at the end.
                if (gm.State == KaliGameState.Paused && !KaliConfirmDialog.IsBusy && WasKeyPressed(KeyAction.Escape)) gm.TogglePause();
                else if (gm.activeEnding != GameEnding.None && WasKeyPressed(KeyAction.R)) gm.RestartRun();
                scoopHolding = false;
                return;
            }

            // Fell through the world (bad teleport, physics tunnel): put the player back on the nearest bank instead of falling forever.
            if (transform.position.y < WorldFloorY && !isAboardTruk && !isAboardExcavator)
            {
                verticalVel = 0f;
                SetSwimmingState(gm, false, false, false);
                TeleportPlayer(FindUnstuckLandPoint(transform.position, gm != null ? gm.currentWaterLevelY : 0f));
                ResetStuckMonitor();
                gm?.NotifyInfo("Jatuh keluar peta. Dipindahkan ke titik aman.");
            }

            // demo only: U = +Rp 1.000.000 (counts as earnings)
            if (gm != null && WasKeyPressed(KeyAction.U)) gm.GrantRupiah(1000000);
            // exhibition: F9 = jump to the last 5% of the Gunung, all of it already in the river
            if (gm != null && WasKeyPressed(KeyAction.F9)) gm.JumpToEndgame();

            if (toolSwingTimer > 0f && toolSocket != null)
            {
                toolSwingTimer = Mathf.Max(0f, toolSwingTimer - Time.deltaTime * 4f);
                toolSocket.localRotation = toolSocketBaseRot * Quaternion.Euler(Mathf.Sin(toolSwingTimer * Mathf.PI) * 32f, 0f, 0f);
            }

            if (IsShopOpen)
            {
                // Shop UI owns the mouse; movement, look and scoop are paused. Esc / [E] closes.
                if (WasKeyPressed(KeyAction.Escape) || WasKeyPressed(KeyAction.E)) CloseShop();
            }
            else if (gm != null && !KaliConfirmDialog.IsBusy && WasKeyPressed(KeyAction.Escape))
            {
                gm.TogglePause();
                return;
            }
            else
            {
                HandleLook();
                HandleActions();
                HandleMove();
            }
            if (Time.unscaledTime >= nextHubPollTime)
            {
                nextHubPollTime = Time.unscaledTime + HubPollInterval;
                RefreshNearbyHub();
                RefreshAimTarget();
            }
        }

        public void ApplyFieldOfView()
        {
            if (cam != null) cam.fieldOfView = KaliSettings.FieldOfView;
        }

        private void HandleLook()
        {
            if (WasRightMousePressed())
            {
                Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? CursorLockMode.None : CursorLockMode.Locked;
            }

            if (Cursor.lockState == CursorLockMode.Locked || IsRightMouseHeld())
            {
                Vector2 look = GetLookDelta();
                float sensitivity = KaliSettings.MouseSensitivity;
                yaw += look.x * sensitivity;
                pitch = Mathf.Clamp(pitch - look.y * sensitivity, -80f, 80f);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (cam != null) cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }

        private void HandleMove()
        {
            // Capped so a hitch cannot make one huge step (or overshoot the swim float).
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector2 axis = GetMoveAxis();
            StepMovement(axis, IsShiftHeld(), WasKeyPressed(KeyAction.Space), dt);
            bool canMove = !isFreeCam && !isAboardExcavator && !isAboardTruk && !IsShopOpen; // a blocked vehicle is not a stuck player
            StepStuckMonitor(ref stuckTimer, ref stuckUnlocked, ref stuckAnchorPos, ref stuckAnchorSet, transform.position, axis, canMove, dt);
        }

        public static void StepStuckMonitor(ref float timer, ref bool unlocked, ref Vector3 anchorPos, ref bool anchorSet,
            Vector3 curPos, Vector2 moveAxis, bool canMove, float dt)
        {
            if (!canMove || dt <= 0f) return;
            if (!anchorSet)
            {
                anchorPos = curPos;
                anchorSet = true;
            }
            float dx = curPos.x - anchorPos.x;
            float dz = curPos.z - anchorPos.z;
            if (dx * dx + dz * dz >= StuckMaxMoveDistance * StuckMaxMoveDistance)
            {
                anchorPos = curPos;
                timer = 0f;
                unlocked = false;
                return;
            }
            if (moveAxis.sqrMagnitude > 0.04f)
            {
                timer += dt;
                if (timer >= StuckSecondsToUnlock) unlocked = true;
            }
            else if (!unlocked)
            {
                timer = 0f;
                anchorPos = curPos;
            }
        }

        private void ResetStuckMonitor()
        {
            stuckTimer = 0f;
            stuckUnlocked = false;
            stuckAnchorPos = transform.position;
            stuckAnchorSet = true;
        }

        public bool TryUnstuck()
        {
            if (!CanUnstuck || isAboardTruk || isAboardExcavator) return false; // the seat would snap the player straight back
            bool retry = IsUnstuckRetry;
            if (!retry)
            {
                unstuckReadyAt = Time.time + UnstuckCooldownSeconds;
                unstuckOrigin = transform.position;
            }
            RiverGameManager gm = RiverGameManager.Instance;
            float waterY = gm != null ? gm.currentWaterLevelY : 0f;
            bool drowning = gm != null && gm.IsDrowning;
            Vector3 target = isInBoat
                ? ChannelPointNear(new Vector3(transform.position.x, waterY + boatRideHeight, transform.position.z))
                : FindUnstuckLandPoint(unstuckOrigin, waterY);
            lastLanding = target;
            lastLandingTime = Time.time;
            hasLanding = true;
            recentLandings[recentLandingNext] = target;
            recentLandingNext = (recentLandingNext + 1) % recentLandings.Length;
            recentLandingCount = Mathf.Min(recentLandingCount + 1, recentLandings.Length);
            if (drowning) gm.playerHealth = Mathf.Max(1f, gm.playerHealth - UnstuckDrowningHpCost); // pulled out, not free
            verticalVel = 0f;
            SetSwimmingState(gm, false, false, false);
            TeleportPlayer(target);
            ResetStuckMonitor();
            RefreshNearbyHub();
            gm?.NotifyInfo((drowning ? $"Ditarik warga ke tepi (-{UnstuckDrowningHpCost:0} HP). " : "Dipindahkan ke titik aman. ")
                + "Masih terjebak? Pakai lagi sebelum menjauh dari sini.");
            return true;
        }

        private Vector3 FindUnstuckLandPoint(Vector3 from, float waterY)
        {
            RiverNavEdges(from.z, out float minX, out float maxX);
            float midX = (minX + maxX) * 0.5f;
            float[] sideOrder = from.x >= midX ? new[] { 1f, -1f } : new[] { -1f, 1f };
            foreach (float dz in UnstuckSearchZ)
            {
                float z = Mathf.Clamp(from.z + dz, RiverMath.MinWorldZ + 2f, RiverMath.MaxWorldZ - 2f);
                RiverNavEdges(z, out minX, out maxX);
                foreach (float dir in sideOrder)
                {
                    float edgeX = dir > 0f ? maxX : minX;
                    for (float offset = 2.5f; offset <= 10.5f; offset += 2f)
                    {
                        float probeX = Mathf.Clamp(edgeX + dir * offset, RiverMath.MinWorldX + 1.5f, RiverMath.MaxWorldX - 1.5f);
                        if (!GroundAt(probeX, z, out float groundY) || groundY <= waterY + 0.35f) continue;
                        Vector3 candidate = new Vector3(probeX, groundY + 1.0f, z);
                        if (RiverMath.IsInRiver(candidate) || IsPointOnBridge(candidate)) continue;
                        if (IsRecentLanding(candidate) || !CapsuleFits(candidate)) continue;
                        return candidate;
                    }
                }
            }
            return initialSpawnPos; // ponytail: nothing fits within 30 m along the bank, so go home
        }

        private static bool GroundAt(float x, float z, out float groundY)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(x, 25f, z), Vector3.down, rayHitsBuf, 40f);
            groundY = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                Collider col = rayHitsBuf[i].collider;
                if (col == null || col.isTrigger) continue;
                if (rayHitsBuf[i].point.y > groundY) groundY = rayHitsBuf[i].point.y;
            }
            return groundY > float.NegativeInfinity;
        }

        private bool IsRecentLanding(Vector3 p)
        {
            for (int i = 0; i < recentLandingCount; i++)
                if (FlatDistance(p, recentLandings[i]) < RecentLandingRadius) return true;
            return false;
        }

        // The walking capsule placed at p must not overlap anything solid (walls, fences, props), only touch the ground.
        private bool CapsuleFits(Vector3 p)
        {
            float radius = controller != null ? controller.radius : 0.4f;
            float height = controller != null ? controller.height : 1.8f;
            Vector3 center = p + (controller != null ? controller.center : Vector3.zero);
            float half = Mathf.Max(0f, height * 0.5f - radius);
            Vector3 bottom = center + Vector3.down * half + Vector3.up * 0.15f, top = center + Vector3.up * half;
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius * 0.95f, overlapBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = overlapBuf[i];
                if (c != null && !c.transform.IsChildOf(transform)) return false;
            }
            return true;
        }

        private static readonly Collider[] overlapBuf = new Collider[16];

        private static readonly RaycastHit[] rayHitsBuf = new RaycastHit[16];

        public const float Gravity = 18f, JumpSpeed = 6.5f;
        public const float CoyoteTime = 0.1f;   // still allowed to jump this long after leaving the ground
        public const float JumpBuffer = 0.15f;  // a press this long before landing still jumps
        public const float HopWindow = 0.15f;   // jump again this soon after landing to chain a bunny hop
        public const float HopStep = 0.08f, HopMax = 1.4f;
        private const float BoatRadius = 0.9f;  // the hull is far wider than the walking capsule

        public struct JumpState
        {
            public float Coyote, Buffer, Landed, Boost;
            public bool Hopping; // the current air time started with a jump
            public float Speed => Mathf.Max(1f, Boost);
        }

        /// <summary>
        /// One movement step of the jump rules; true means jump now. Chaining jumps within HopWindow of each landing
        /// (bunny hop) adds HopStep to the speed up to HopMax; standing still or staying grounded drops it.
        /// </summary>
        public static bool StepJump(ref JumpState j, bool grounded, bool pressed, bool moving, float dt)
        {
            if (grounded) { j.Coyote = CoyoteTime; j.Landed += dt; }
            else { j.Coyote -= dt; j.Landed = 0f; }
            j.Buffer = pressed ? JumpBuffer : j.Buffer - dt;
            if (!moving || (grounded && j.Landed > HopWindow)) { j.Boost = 1f; j.Hopping = false; }
            if (j.Buffer <= 0f || j.Coyote <= 0f) return false;
            bool chained = j.Hopping && grounded && moving;
            j.Boost = chained ? Mathf.Min(HopMax, j.Speed + HopStep) : 1f;
            j.Hopping = true;
            j.Buffer = j.Coyote = j.Landed = 0f;
            return true;
        }

        /// <summary>Vertical distance for one airborne step, then updates the speed. Same arc at any frame rate.</summary>
        public static float FallStep(ref float velocity, float dt)
        {
            float step = (velocity - Gravity * 0.5f * dt) * dt;
            velocity -= Gravity * dt;
            return step;
        }

        // Ground probe 8 Dec: isGrounded alone also counts the capsule's round rim resting on a ledge lip, a steep bank
        // or a wall foot as standing, so the player kept walking over contours. A sphere cast (the capsule's own width, so a rim on a lip is seen) plus
        // a centre ray now decide what is underfoot.
        // Wesley 11 Dec: the river talud is built at 45° and the curving rows come out at 45.0-45.9°, so a limit of exactly
        // 45 made every bank "steep": walking up from the water slid back down. 50 keeps the talud walkable, 60° banks still slide.
        public const float SlopeLimitDeg = 50f, GroundSnap = 0.35f, GroundStepReach = 0.65f, SlideSpeed = 4f;

        /// <summary>Not standing: nothing solid within step reach under the centre (a rim on a ledge lip), or both the
        /// sphere and the centre rest on faces steeper than the limit. A step edge over a flat tread is standing.</summary>
        public static bool IsSteepGround(float sphereDeg, bool centreHit, float centreDeg) =>
            !centreHit || (sphereDeg > SlopeLimitDeg && centreDeg > SlopeLimitDeg);

        /// <summary>Vertical part of a walking step that follows the ground down a slope; never lifts (the controller climbs on its own).</summary>
        public static float DownhillY(Vector3 step, Vector3 normal) =>
            normal.y > 0.01f ? Mathf.Min(0f, -(normal.x * step.x + normal.z * step.z) / normal.y) : 0f;

        private struct Ground { public bool Hit, Steep; public float Gap; public Vector3 Normal; }
        private static readonly RaycastHit[] groundProbeBuf = new RaycastHit[16];

        private Ground ProbeGround()
        {
            Ground g = default;
            if (controller == null || !controller.enabled) return g;
            // ponytail: assumes the player is unscaled (scale 1), as in Main.unity
            Vector3 c = transform.TransformPoint(controller.center);
            float half = controller.height * 0.5f, r = controller.radius, skin = controller.skinWidth;
            int n = Physics.SphereCastNonAlloc(c, r, Vector3.down, groundProbeBuf, half - r + skin + GroundSnap, ~0, QueryTriggerInteraction.Ignore);
            if (!NearestGround(n, out RaycastHit s)) return g;
            n = Physics.RaycastNonAlloc(c, Vector3.down, groundProbeBuf, half + skin + GroundStepReach, ~0, QueryTriggerInteraction.Ignore);
            bool centre = NearestGround(n, out RaycastHit ray);
            g.Hit = true;
            g.Gap = Mathf.Max(0f, s.distance + r - half - skin);
            g.Steep = IsSteepGround(Vector3.Angle(s.normal, Vector3.up), centre, centre ? Vector3.Angle(ray.normal, Vector3.up) : 90f);
            g.Normal = !g.Steep && centre && ray.normal.y > s.normal.y ? ray.normal : s.normal; // walk along the face, not a step edge
            Vector3 away = c - s.point;
            away.y = 0f;
            if (!centre && away.sqrMagnitude > 0.0001f) g.Normal = (away.normalized + Vector3.up).normalized; // a box edge reports a flat normal: slide off away from the lip
            return g;
        }

        private bool NearestGround(int count, out RaycastHit best)
        {
            best = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = groundProbeBuf[i];
                if (h.distance <= 0f || h.collider.transform.IsChildOf(transform)) continue; // started inside, or ourselves
                if (!found || h.distance < best.distance) { best = h; found = true; }
            }
            return found;
        }

        public static void RiverNavEdges(float worldZ, out float minX, out float maxX)
        {
            if (KaliRiverBanks.IsBuilt)
            {
                KaliRiverBanks.GetEdges(worldZ, out float leftX, out float rightX);
                float mid = (leftX + rightX) * 0.5f;
                minX = Mathf.Min(mid, leftX + 0.4f);
                maxX = Mathf.Max(mid, rightX - 0.4f);
                return;
            }
            float mapY = Mathf.Clamp(worldZ / RiverMath.MapScale + RiverMath.WorldH * 0.5f, 112f, RiverMath.WorldH - 2f);
            float cx = (RiverMath.RiverCenterMapX(mapY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
            float hw = Mathf.Max(0.5f, RiverMath.RiverHalfWidthMap(mapY) * RiverMath.MapScale - 1f);
            minX = cx - hw;
            maxX = cx + hw;
        }

        public static bool IsPointInBoatChannel(Vector3 worldPos)
        {
            if (KaliRiverBanks.IsBuilt)
            {
                float mapY = worldPos.z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
                if (mapY < 110f || mapY > RiverMath.WorldH) return false;
                KaliRiverBanks.GetEdges(worldPos.z, out float leftX, out float rightX);
                return worldPos.x >= leftX && worldPos.x <= rightX;
            }
            return RiverMath.IsInRiver(worldPos);
        }

        /// <summary>Nearest point inside the river channel, for a boat left outside it when the flood drains.</summary>
        public static Vector3 ChannelPointNear(Vector3 pos)
        {
            float z = Mathf.Clamp(pos.z, RiverMath.MinWorldZ + 2f, RiverMath.MaxWorldZ - 2f);
            float mapY = Mathf.Clamp(z / RiverMath.MapScale + RiverMath.WorldH * 0.5f, 112f, RiverMath.WorldH - 2f);
            z = (mapY - RiverMath.WorldH * 0.5f) * RiverMath.MapScale; // the channel starts north of the map edge
            RiverNavEdges(z, out float minX, out float maxX);
            return new Vector3(Mathf.Clamp(pos.x, minX, maxX), pos.y, z);
        }

        // Floating floors (pontoons) move under a CharacterController without carrying it: add their movement.
        private float RideDelta(bool standing)
        {
            if (!standing) ride = null;
            if (ride == null) return 0f;
            float y = ride.position.y, delta = y - rideY;
            rideY = y;
            return delta;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y < 0.7f) return; // only what is underfoot
            RiverWaterSurfaceFollower floating = hit.collider.GetComponentInParent<RiverWaterSurfaceFollower>();
            Transform next = floating != null ? floating.transform : null;
            if (next == ride) return;
            ride = next;
            if (ride != null) rideY = ride.position.y;
        }

        private void ResetJumpAndRide()
        {
            jump = default;
            stuckToGround = false;
            wading = false;
            ride = null;
        }

        private void StepMovement(Vector2 moveAxis, bool sprintHeld, bool jumpPressed, float dt)
        {
            if (dt <= 0f) return;
            if (controller == null) controller = GetComponent<CharacterController>();

            Vector3 dir = (transform.right * moveAxis.x + transform.forward * moveAxis.y).normalized;
            RiverGameManager gm = RiverGameManager.Instance;

            if (isFreeCam)
            {
                if (isAboardExcavator) // free cam leaves the cab; the machine stays parked
                {
                    isAboardExcavator = false;
                    if (gm != null) gm.isPlayerAboardExcavator = false;
                }
                if (isAboardTruk)
                {
                    isAboardTruk = false;
                    if (gm != null) gm.isPlayerAboardTruk = false;
                }
                SetSwimmingState(gm, false, false, false);
                ResetJumpAndRide();
                float up = (IsKeyHeld(KeyAction.E) ? 1f : 0f) - (IsKeyHeld(KeyAction.Q) ? 1f : 0f);
                Vector3 nextFree = transform.position + (dir * freeCamSpeed + Vector3.up * (up * freeCamSpeed)) * dt;
                nextFree.x = Mathf.Clamp(nextFree.x, -64f, 64f);
                nextFree.y = Mathf.Clamp(nextFree.y, 0.5f, 55f);
                nextFree.z = Mathf.Clamp(nextFree.z, -88f, 88f);
                transform.position = nextFree;
                return;
            }

            if (isAboardExcavator)
            {
                // Aboard: no walking, jumping or swimming. W/S drive and A/D turn the machine; looking and scooping still work.
                SetSwimmingState(gm, false, false, false);
                ResetJumpAndRide();
                Transform parked = ParkedExcavator();
                if (parked != null)
                {
                    DriveExcavator(parked, moveAxis, gm, dt);
                    transform.position = ExcavatorCab(parked);
                }
                return;
            }

            if (isAboardTruk)
            {
                SetSwimmingState(gm, false, false, false);
                ResetJumpAndRide();
                Transform truk = ParkedTruk();
                if (truk != null)
                {
                    DriveTruk(truk, moveAxis, gm, dt);
                    transform.position = TrukCab(truk);
                }
                return;
            }

            if (gm != null && gm.excavatorUnlocked) FloatParkedExcavator(gm, dt);

            float waterY = gm != null ? gm.currentWaterLevelY : 0f;
            float stormMult = gm != null && gm.isMonsoonStorm ? 2.2f : 1f;
            if (gm != null) gm.isPlayerInBoat = isInBoat; // ponytail: mirrored per frame, like the swim state
            float radius = isInBoat ? BoatRadius : footRadius;
            if (controller != null && footRadius > 0f && controller.radius != radius) controller.radius = radius;

            if (isInBoat)
            {
                climbOutAssistTimer = 0f;
                SetSwimmingState(gm, false, false, false);
                ResetJumpAndRide();
                if (Application.isPlaying) KaliRiverBanks.EnsureBuilt(waterY);
                float targetBoatY = waterY + boatRideHeight;
                if (gm != null && !gm.IsBankOverflowing && !IsPointInBoatChannel(transform.position))
                {
                    TeleportPlayer(ChannelPointNear(new Vector3(transform.position.x, targetBoatY, transform.position.z)));
                    gm.NotifyInfo("Air surut: perahu kembali ke alur sungai.");
                }
                verticalVel = (targetBoatY - transform.position.y) * 5.0f;
                // Feel pack 9 Dec: the sampan picks up speed and glides to a stop instead of starting and stopping dead.
                boatVel = Approach(boatVel, dir * boatSpeed, dir.sqrMagnitude > 0.05f ? BoatAccel : BoatDrag, dt);
                Vector3 rawStep = (boatVel + Vector3.forward * (0.45f * stormMult)) * dt;
                SteerBoat(dir, dt, gm);
                Vector3 horizMove = ResolvePermittedMoveInBoat(transform.position, ClampStepToWorldBounds(transform.position, rawStep), gm);
                if (horizMove.x == 0f && rawStep.x != 0f) boatVel.x = 0f; // ran into the bank: lose that speed, keep sliding along it
                if (horizMove.z == 0f && rawStep.z != 0f) boatVel.z = 0f;
                MoveController(horizMove + Vector3.up * (verticalVel * dt));
                // Wesley 7 Dec: the hull (3.7 m long, along its own heading) pushes floating trash aside.
                Vector3 hullAxis = Quaternion.Euler(0f, boatYaw, 0f) * Vector3.forward * 1.45f;
                Vector3 hullMid = new Vector3(transform.position.x, waterY, transform.position.z);
                KaliBundleField.PushFromHull(hullMid + hullAxis, hullMid - hullAxis, 0.85f);

                if (gm != null && dir.sqrMagnitude > 0.05f && Time.time >= nextPaddleSplashTime)
                {
                    nextPaddleSplashTime = Time.time + 0.45f;
                    gm.NotifyWaterSplash(new Vector3(transform.position.x, waterY, transform.position.z));
                }
                return;
            }

            // On foot or surface-only river swimming
            if (climbOutAssistTimer > 0f)
            {
                climbOutAssistTimer = Mathf.Max(0f, climbOutAssistTimer - dt);
            }

            float targetSwimY = waterY + swimSurfaceOffset;
            bool inRiverChannel = RiverMath.IsInRiver(transform.position) && !IsPointOnBridge(transform.position) && !IsPointOnDermaga(transform.position);
            bool wantsMove = dir.sqrMagnitude > 0.01f;
            bool hittingWall = controller != null && (controller.collisionFlags & CollisionFlags.Sides) != 0;
            bool movingOutward = wantsMove && IsMovingOutwardTowardShore(transform.position, dir);
            bool nextSwim = false;
            if (climbOutAssistTimer <= 0f && inRiverChannel)
            {
                float entryMargin = isSwimming ? 0.55f : 0.35f;
                nextSwim = transform.position.y <= targetSwimY + entryMargin;
            }

            if (wantsMove && !IsPointOnBridge(transform.position))
            {
                Vector3 probeAhead = transform.position + dir * 1.35f;
                // From the water, never climb onto a Dermaga: the probe ahead is on the dock or within 0.5 m of its edge.
                bool dockAhead = RiverMath.IsInRiver(transform.position) && (IsPointOnDermaga(probeAhead) || IsNearAnyDermagaEdge(probeAhead, 0.5f));
                bool probeLeavesRiver = !RiverMath.IsInRiver(probeAhead) || IsPointOnDermaga(probeAhead);
                bool nearShoreOrDock = probeLeavesRiver || (movingOutward && !RiverMath.IsInRiver(transform.position + dir * 2.0f));
                bool canClimbFromWater = !dockAhead && nextSwim && ((jumpPressed && nearShoreOrDock) || (hittingWall && (movingOutward || probeLeavesRiver)));
                bool canClimbFromSubmergedEdge = !dockAhead && !nextSwim && climbOutAssistTimer <= 0f && transform.position.y < Mathf.Max(targetSwimY + 0.1f, 1.35f) &&
                    ((hittingWall && (movingOutward || !RiverMath.IsInRiver(transform.position))) || (jumpPressed && !RiverMath.IsInRiver(transform.position) && transform.position.y < waterY + 0.35f));

                if (canClimbFromWater || canClimbFromSubmergedEdge)
                {
                    climbOutAssistTimer = 0.65f;
                    verticalVel = swimClimbVerticalSpeed;
                    nextSwim = false;
                }
            }

            bool exhausted = gm != null && gm.swimStamina <= 0f;
            SetSwimmingState(gm, nextSwim, wantsMove, wantsMove && sprintHeld && !exhausted);

            if (isSwimming)
            {
                ResetJumpAndRide();
                float speed = (wantsMove && sprintHeld && !exhausted) ? swimSprintSpeed : swimSpeed;
                if (exhausted) speed *= exhaustedSwimSpeedMultiplier;

                Vector3 rawStep = (dir * speed + Vector3.forward * (0.35f * stormMult)) * dt;
                Vector3 horizMove = ClampStepToWorldBounds(transform.position, rawStep);

                // Space hop: a sine arc over the surface target. The swim state still drops out only above targetSwimY + 0.55.
                if (jumpPressed && swimHopElapsed >= SwimHopSeconds) swimHopElapsed = 0f;
                swimHopElapsed = Mathf.Min(SwimHopSeconds, swimHopElapsed + dt);
                float hopTargetY = targetSwimY + SwimHopHeight * Mathf.Sin(Mathf.PI * swimHopElapsed / SwimHopSeconds);

                // Strictly surface-only buoyancy: keep swimmer at water surface, never underwater
                verticalVel = (hopTargetY - transform.position.y) * 10.0f;
                float minStepY = (hopTargetY - 0.05f) - transform.position.y;
                float stepY = Mathf.Max(verticalVel * dt, minStepY);
                MoveController(horizMove + Vector3.up * stepY);

                if (gm != null && wantsMove && Time.time >= nextPaddleSplashTime)
                {
                    nextPaddleSplashTime = Time.time + 0.55f;
                    gm.NotifyWaterSplash(new Vector3(transform.position.x, waterY, transform.position.z));
                }
            }
            else
            {
                bool grounded = controller != null && controller.isGrounded;
                Ground ground = ProbeGround();
                bool sliding = ground.Hit && ground.Steep;
                if (sliding || !ground.Hit) grounded = false; // rim on a ledge lip, steep bank or wall foot is not standing
                else if (!grounded && stuckToGround && verticalVel <= 0f) grounded = true; // small drop while walking: snap down
                // Flood wading is not re-judged in the air, so a jump no longer shakes off the slowdown.
                if (grounded || climbOutAssistTimer > 0f) wading = transform.position.y < waterY + 0.55f;
                bool jumped = climbOutAssistTimer <= 0f && StepJump(ref jump, grounded, jumpPressed, wantsMove, dt);
                if (wading) jump.Boost = 1f; // no bunny hop in flood water
                else if (jumped && jump.Speed >= HopMax && !hopAnnounced)
                {
                    hopAnnounced = true;
                    if (gm != null) gm.NotifyInfo("Bunny hop! Kecepatan penuh.");
                }
                if (jump.Speed <= 1f) hopAnnounced = false;
                float speed = (sprintHeld ? sprintSpeed : walkSpeed) * (wading ? 0.68f : jump.Speed);

                float rise;
                bool stick = false;
                if (climbOutAssistTimer > 0f)
                {
                    float maxClimbCenterY = Mathf.Max(2.40f, waterY + 1.15f);
                    verticalVel = transform.position.y < maxClimbCenterY ? swimClimbVerticalSpeed : 0f;
                    if (!RiverMath.IsInRiver(transform.position) && controller != null && controller.isGrounded)
                    {
                        climbOutAssistTimer = 0f;
                    }
                    rise = verticalVel * dt;
                }
                else if (jumped)
                {
                    verticalVel = JumpSpeed;
                    rise = FallStep(ref verticalVel, dt);
                }
                else if (grounded)
                {
                    // Pressed down as fast as you move (speed x tan 45, the slope limit), so ramps, jetty stairs
                    // and river banks do not lift you off the ground.
                    verticalVel = -Mathf.Max(2f, speed);
                    rise = Mathf.Min(verticalVel * dt, -ground.Gap); // close a small drop in one step
                    stick = true;
                }
                else
                {
                    if (stuckToGround) verticalVel = 0f; // walked off an edge: start falling from rest
                    rise = FallStep(ref verticalVel, dt);
                }
                stuckToGround = stick;
                float lift = RideDelta(stick);
                if (lift != 0f) MoveController(Vector3.up * lift); // separate move: a rising floor must not be cancelled out

                Vector3 rawStep = dir * (speed * dt);
                Vector3 downhill = Vector3.ProjectOnPlane(ground.Normal, Vector3.up); // points down the face, or off the ledge
                if (sliding && downhill.sqrMagnitude > 0.0001f)
                {
                    downhill.Normalize();
                    float into = Vector3.Dot(rawStep, downhill);
                    if (into < 0f) rawStep -= downhill * into; // no walking up it
                    rawStep += downhill * (SlideSpeed * dt);
                }
                else if (stick) rawStep.y = DownhillY(rawStep, ground.Normal); // follow the ground down slopes and bumps
                Vector3 horizMove = ResolvePermittedMoveOnFoot(transform.position, rawStep, gm);
                MoveController(horizMove + Vector3.up * rise);
                if (controller != null)
                {
                    if (verticalVel > 0f && (controller.collisionFlags & CollisionFlags.Above) != 0) verticalVel = 0f; // bumped the head
                    if ((controller.collisionFlags & CollisionFlags.Sides) != 0) jump.Boost = 1f; // a wall ends the hop chain
                }

                // Catch on water surface immediately if fall crosses below water surface over the river channel
                if (climbOutAssistTimer <= 0f &&
                    RiverMath.IsInRiver(transform.position) &&
                    !IsPointOnBridge(transform.position) &&
                    !IsPointOnDermaga(transform.position) &&
                    transform.position.y <= targetSwimY + 0.05f)
                {
                    if (transform.position.y < targetSwimY - 0.05f)
                    {
                        TeleportPlayer(new Vector3(transform.position.x, targetSwimY, transform.position.z));
                    }
                    SetSwimmingState(gm, true, wantsMove, wantsMove && sprintHeld && !exhausted);
                }
            }
        }

        private void MoveController(Vector3 delta)
        {
            if (controller != null && controller.enabled) controller.Move(delta);
            else transform.position += delta;
        }

        private void SetSwimmingState(RiverGameManager gm, bool swimming, bool movingInWater, bool sprintingInWater)
        {
            bool changed = isSwimming != swimming;
            isSwimming = swimming;
            if (changed)
            {
                if (swimming)
                {
                    verticalVel = Mathf.Max(verticalVel, -2.0f);
                    float waterY = gm != null ? gm.currentWaterLevelY : 0f;
                    gm?.NotifyWaterSplash(new Vector3(transform.position.x, waterY, transform.position.z));
                }
                OnSwimStateChanged?.Invoke(swimming);
            }
            gm?.SetPlayerSwimming(swimming, movingInWater, sprintingInWater);
        }

        private void HandleActions()
        {
            RiverGameManager gm = RiverGameManager.Instance;

            if (WasKeyPressed(KeyAction.F) && isFreeCam)
            {
                isFreeCam = !isFreeCam;
                gm?.NotifyInfo(isFreeCam ? "Free-Cam Demo aktif (dibatasi di area sungai)." : "Kembali ke kamera gameplay.");
            }

            // [R] at a warung seller buys an Extra Joss (R is otherwise only used on the ending screen)
            if (!isFreeCam && !isInBoat && WasKeyPressed(KeyAction.R))
            {
                KaliRiverSweeper.Core.KaliNpcInteractable.TryBuyExtraJossNearest(transform);
            }

            // [G] (JC 10 Dec): buy an ikan teri at a warung seller, or feed it to the orange cat in reach
            if (!isFreeCam && !isInBoat && WasKeyPressed(KeyAction.G)
                && !KaliRiverSweeper.Core.KaliNpcInteractable.TryBuyTeriNearest(transform))
            {
                KaliRiverSweeper.Rigging.KaliCat.TryFeedNearest(transform);
            }

            if (WasKeyPressed(KeyAction.T) && KaliDayNightCycle.Instance != null)
            {
                KaliDayNightCycle cycle = KaliDayNightCycle.Instance;
                cycle.SkipToNextPhase();
                gm?.NotifyInfo($"WAKTU: {cycle.CurrentPhaseName} ({cycle.ClockText})");
            }

            // Hotbar: keys 1-3 select a slot; scroll / [ ] cycle non-empty slots
            if (gm != null)
            {
                if (WasKeyPressed(KeyAction.Digit1)) gm.SelectSlot(0);
                else if (WasKeyPressed(KeyAction.Digit2)) gm.SelectSlot(1);
                else if (WasKeyPressed(KeyAction.Digit3)) gm.SelectSlot(2);

                float scroll = KaliMinimap.IsExpanded ? 0f : GetScrollDelta(); // the open big map owns the wheel
                if (scroll > 0.01f || WasKeyPressed(KeyAction.BracketRight))
                {
                    gm.CycleTool(1);
                }
                else if (scroll < -0.01f || WasKeyPressed(KeyAction.BracketLeft))
                {
                    gm.CycleTool(-1);
                }
            }

            // High-ground cargo dump (0.5s hold on Q) when not in Free-Cam
            if (!isFreeCam && !isAboardTruk && gm != null && IsKeyHeld(KeyAction.Q))
            {
                if (gm.cargoCount > 0)
                {
                    if (!qHoldWarned)
                    {
                        qHoldWarned = true;
                        int hazardQty = gm.medicalCargo + gm.biohazardCargo;
                        if (!gm.IsSellLocked && hazardQty > 0)
                        {
                            gm.NotifyInfo($"Tahan [Q] 0.5 detik untuk buang kargo (penalti {KaliStorage.TrustDelta(hazardQty, false)} Trust sebelum Sell-Lock)...", true);
                        }
                        else
                        {
                            gm.NotifyInfo("Tahan [Q] 0.5 detik untuk buang kargo di daratan tinggi...");
                        }
                    }
                    qHoldTimer += Time.deltaTime;
                    if (qHoldTimer >= 0.5f)
                    {
                        qHoldTimer = 0f;
                        qHoldWarned = false;
                        gm.DumpCargoOnHighGround(transform.position);
                    }
                }
            }
            else
            {
                qHoldTimer = 0f;
                qHoldWarned = false;
            }

            // Emergency Flush hotkey (1.5s hold on Shift + X) during flood Sell-Lock crisis
            if (!isFreeCam && gm != null && IsShiftHeld() && IsKeyHeld(KeyAction.X))
            {
                if (!gm.IsSellLocked)
                {
                    if (!flushHoldWarned)
                    {
                        flushHoldWarned = true;
                        gm.TriggerEmergencyFlush(confirmed: false);
                    }
                }
                else
                {
                    if (!flushHoldWarned)
                    {
                        flushHoldWarned = true;
                        gm.NotifyInfo("TAHAN [Shift + X] 1.5 detik untuk konfirmasi Emergency Flush ke laut!", true);
                    }
                    flushHoldTimer += Time.deltaTime;
                    if (flushHoldTimer >= 1.5f)
                    {
                        flushHoldTimer = 0f;
                        flushHoldWarned = false;
                        gm.TriggerEmergencyFlush(confirmed: true);
                    }
                }
            }
            else
            {
                flushHoldTimer = 0f;
                flushHoldWarned = false;
            }

            // Gudang Pengepul "jual semua" is deliberate: hold [E] for 1 s at its service point.
            bool atPengepul = gm != null && !isFreeCam && HasNearbyHub && !NearbyIsKopdes && NearbyStationType == DiscardStationType.GudangPengepul;
            if (atPengepul && IsKeyHeld(KeyAction.E))
            {
                pengepulHoldTimer += Time.deltaTime;
                if (!pengepulHoldDone && pengepulHoldTimer >= 1.0f)
                {
                    pengepulHoldDone = true;
                    gm.SellAllAtPengepul();
                }
            }
            else
            {
                pengepulHoldTimer = 0f;
                pengepulHoldDone = false;
            }

            if (WasKeyPressed(KeyAction.E) && !isFreeCam) OnInteractPressed(gm);

            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool bagFull = gm != null && gm.cargoCount >= gm.cargoCapacity;
            if (ScoopWanted(ref scoopHolding, WasLeftMousePressed(), IsLeftMouseHeld(), isFreeCam || isAboardTruk || pointerOverUi, bagFull)) // the truck is loaded on foot, not scooped into
            {
                TryScoop(); // paced by the tool's cooldown
            }
        }

        /// <summary>
        /// A tap scoops once; holding keeps scooping. A hold only counts if the press began in the game (not on a
        /// button), and it pauses on a full bag so the warning is not repeated every swing.
        /// </summary>
        public static bool ScoopWanted(ref bool holding, bool pressed, bool held, bool blocked, bool bagFull)
        {
            if (pressed) holding = !blocked;
            else if (!held) holding = false;
            return holding && !blocked && (pressed || !bagFull);
        }

        /// <summary>
        /// Refreshes nearby hub and Dermaga port proximity state, emitting change events only on transitions.
        /// </summary>
        public void RefreshNearbyHub()
        {
            bool found = TryFindNearestHub(out DiscardStationType station, out bool isKopdes, out string hubName);
            string resolvedName = found ? (hubName ?? string.Empty) : string.Empty;
            if (found != HasNearbyHub ||
                (found && (station != NearbyStationType || isKopdes != NearbyIsKopdes || resolvedName != NearbyHubName)))
            {
                HasNearbyHub = found;
                NearbyStationType = station;
                NearbyIsKopdes = isKopdes;
                NearbyHubName = resolvedName;
                OnNearbyHubChanged?.Invoke(found, station, isKopdes, resolvedName);
            }

            bool foundDock = TryFindBoardingSpot(out _, out Transform dockRoot);
            string resolvedDock = foundDock && dockRoot != null ? DockLabel(dockRoot) : string.Empty;
            if (foundDock != HasNearbyDermaga ||
                (foundDock && (isInBoat != NearbyDermagaIsInBoat || resolvedDock != NearbyDermagaName)))
            {
                HasNearbyDermaga = foundDock;
                NearbyDermagaIsInBoat = foundDock && isInBoat;
                NearbyDermagaName = resolvedDock;
                OnNearbyDermagaChanged?.Invoke(foundDock, isInBoat, resolvedDock);
            }
        }

        private static readonly (string token, DiscardStationType station, bool isShop)[] HubRules =
        {
            ("Bank Sampah", DiscardStationType.BankSampah, false),
            ("Pos Medis", DiscardStationType.PosMedisB3, false),
            ("Karantina Biohazard", DiscardStationType.KarantinaBiohazard, false),
            ("Gudang Pengepul", DiscardStationType.GudangPengepul, false),
            ("Koperasi Desa", DiscardStationType.BankSampah, true),
            ("Kopdes", DiscardStationType.BankSampah, true)
        };

        private bool TryFindNearestHub(out DiscardStationType stationType, out bool isKopdes)
        {
            return TryFindNearestHub(out stationType, out isKopdes, out _);
        }

        public const string ServicePointSuffix = "_ServicePoint";

        /// <summary>Middle of a selling circle: it can sit beside the transform, which marks where a player stands.</summary>
        public static Vector3 ZoneCentre(Transform zone) =>
            zone.TryGetComponent(out SphereCollider ring) ? zone.TransformPoint(ring.center) : zone.position;
        public const float ServicePointSlack = 0.3f;
        public const float ServicePointFacingDot = 0.5f;

        /// <summary>
        /// Spec A: valid only inside the service point (horizontal distance <= radius + 0.3, similar height),
        /// facing the counter (dot >= 0.5) and not swimming.
        /// ponytail: "facing" is measured toward the station counter (the point's parent), so standing
        /// between the point centre and the door still counts.
        /// </summary>
        public static bool IsAtServicePoint(Vector3 playerPos, Vector3 playerForward, Vector3 pointPos, float radius, Vector3 counterPos, bool swimming)
        {
            if (swimming) return false;
            Vector3 d = pointPos - playerPos;
            if (Mathf.Abs(d.y) > 2.5f) return false;
            d.y = 0f;
            if (d.magnitude > radius + ServicePointSlack) return false;

            Vector3 toCounter = counterPos - playerPos;
            toCounter.y = 0f;
            Vector3 fwd = playerForward;
            fwd.y = 0f;
            if (toCounter.sqrMagnitude < 0.0001f || fwd.sqrMagnitude < 0.0001f) return true;
            return Vector3.Dot(fwd.normalized, toCounter.normalized) >= ServicePointFacingDot;
        }

        private bool TryFindNearestHub(out DiscardStationType stationType, out bool isKopdes, out string hubName)
        {
            stationType = DiscardStationType.BankSampah;
            isKopdes = false;
            hubName = string.Empty;
            if (isFreeCam || isSwimming) return false;

            Collider[] hits = Physics.OverlapSphere(transform.position, 3.5f, ~0, QueryTriggerInteraction.Collide);
            float bestDistSq = float.MaxValue;
            bool found = false;

            foreach (Collider col in hits)
            {
                if (!(col is SphereCollider sphere) || !col.name.EndsWith(ServicePointSuffix, StringComparison.Ordinal)) continue;

                int rule = -1;
                for (int i = 0; i < HubRules.Length; i++)
                {
                    if (col.name.Contains(HubRules[i].token)) { rule = i; break; }
                }
                if (rule < 0) continue;

                Transform t = col.transform;
                Vector3 center = t.TransformPoint(sphere.center);
                float radius = sphere.radius * Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.z));
                Vector3 counter = t.parent != null ? t.parent.position : center;
                if (!IsAtServicePoint(transform.position, transform.forward, center, radius, counter, isSwimming)) continue;

                float dSq = (center - transform.position).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    stationType = HubRules[rule].station;
                    isKopdes = HubRules[rule].isShop;
                    hubName = t.parent != null ? t.parent.name : col.name.Substring(0, col.name.Length - ServicePointSuffix.Length);
                    found = true;
                }
            }

            return found;
        }

        private void OnInteractPressed(RiverGameManager gm)
        {
            // JC 10 Dec: lift the orange cat in reach, or put it down (while it is held, E does nothing else)
            if (!isInBoat && KaliRiverSweeper.Rigging.KaliCat.TryInteract(transform)) return;
            // The parked excavator's load comes off before any nearby hub, same order as the HUD prompt.
            bool unloaded = CanUnloadExcavatorHere(gm) && gm.UnloadExcavator() > 0;
            if (!unloaded && !TryInteractWithNearbyHub() && !(gm != null && gm.State == KaliGameState.Playing && KaliEasterEgg.TryCollectNearest(transform.position, 2.5f)))
            {
                if (!TryToggleTruk(gm) && !TryToggleExcavator(gm) && (isInBoat || !KaliRiverSweeper.Core.KaliNpcInteractable.TryTalkNearest(transform)))
                {
                    TryToggleBoat(gm);
                }
            }
        }

        private bool TryInteractWithNearbyHub()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null) return false;

            if (!TryFindNearestHub(out DiscardStationType station, out bool isKopdes))
            {
                return false;
            }

            if (isKopdes)
            {
                if (OnShopRequested == null)
                {
                    gm.NotifyInfo("Toko Kopdes belum terpasang di scene (Canvas_ShopBankSampah).", true);
                    return true;
                }
                IsShopOpen = true;
                Time.timeScale = 0f; // spec I: the open shop freezes time
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                OnShopRequested.Invoke();
                return true;
            }

            KaliDropBoxManager boxes = KaliDropBoxManager.Instance;
            if (boxes != null && TryFindNearestHub(out _, out _, out string hubName) && boxes.TryDeposit(hubName, gm)) return true;

            if (station == DiscardStationType.GudangPengepul)
            {
                gm.NotifyInfo("Tahan [E] 1 detik untuk jual semua ke Pengepul. " + gm.GetDepositPreview(station).Replace("\n", " | "), gm.medicalCargo + gm.biohazardCargo > 0);
                return true;
            }

            gm.DiscardLegalAtStation(station);
            return true;
        }

        public void CloseShop()
        {
            if (!IsShopOpen) return;
            IsShopOpen = false;
            scoopHolding = false;
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State == KaliGameState.Playing)
            {
                Time.timeScale = 1f;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            OnShopClosed?.Invoke();
        }

        // [E] at a jetty works only beside its moored boat (playtest 2026-11-30: anywhere within 8.5 m of the jetty was too big).
        private const float BoardReach = 1.3f; // on foot or swimming, from a Dermaga with a moored boat or a kampung moored boat
        private const float JettyReach = 2.5f; // on foot or swimming, from a kampung jetty deck (long and low)
        private const float LandReach = 5f;    // from the sampan; reaches the water spot boarding puts it in

        private bool TryFindBoardingSpot(out Collider spot, out Transform dock)
        {
            spot = null;
            dock = null;
            Vector3 pos = transform.position;
            float best = float.MaxValue;
            foreach (Collider col in Physics.OverlapCapsule(new Vector3(pos.x, -2.5f, pos.z), new Vector3(pos.x, 6.0f, pos.z),
                         isInBoat ? LandReach : JettyReach))
            {
                Transform top = FindBoardingRoot(col.transform);
                if (top == null) continue;
                if (isInBoat && top.name.Contains("Kampung_MooredBoat")) continue; // the sampan lands on a jetty, never inside a moored boat
                // ponytail: a Dermaga without a moored boat (greybox) counts as a whole.
                if (top.name.Contains("Dermaga") && !col.name.Contains("Perahu") && System.Array.Exists(top.GetComponentsInChildren<Collider>(), c => c.name.Contains("Perahu")))
                    continue;
                float reach = isInBoat ? LandReach : top.name.Contains("Kampung_Jetty") ? JettyReach : BoardReach;
                Vector3 near = SafeClosestPoint(col, new Vector3(pos.x, col.bounds.center.y, pos.z));
                float distance = new Vector2(near.x - pos.x, near.z - pos.z).sqrMagnitude;
                if (distance > reach * reach || distance >= best) continue;
                best = distance;
                spot = col;
                dock = top;
            }
            return spot != null;
        }

        // Dermaga (topmost "Dermaga" parent), kampung jetty deck, or kampung moored boat.
        private static Transform FindBoardingRoot(Transform t)
        {
            Transform dermaga = FindHierarchyMatch(t, "Dermaga");
            if (dermaga == null) return FindHierarchyMatch(t, "Kampung_Jetty") ?? FindHierarchyMatch(t, "Kampung_MooredBoat");
            while (dermaga.parent != null && dermaga.parent.name.Contains("Dermaga")) dermaga = dermaga.parent;
            return dermaga;
        }

        // Real Dermaga names stay; kampung objects read as "dermaga kampung" in player text.
        private static string DockLabel(Transform root) => root.name.Contains("Dermaga") ? root.name : "dermaga kampung";

        // Parked excavator, found by its map name; the importer parks it on the Wesley landing. Aboard, W/S drive and A/D turn it.
        private const float ExcavatorBoardReach = 2.5f;      // [E] within this many metres of the machine's collider surface
        // Above the whole model (its collider tops out 5.1 m over the pivot): at 1.2 m the camera sat inside the machine.
        private const float ExcavatorCabHeight = 6f;
        private const float ExcavatorLandSpeed = 3.5f, ExcavatorWaterSpeed = 2.5f, ExcavatorTurnSpeed = 45f; // m/s, deg/s
        private const float ExcavatorGroundClearance = 0.6f; // the collider bottom sits 0.6 m under the pivot
        private const float ExcavatorFloatOffset = 0.2f;     // pivot above the water level while floating in the channel
        private const float ExcavatorHeightRate = 8f;        // height eases toward its target at this rate (1/s)
        // The collider bottom sits on the ground, so without this every path slab or ramp seam it had not touched
        // yet counted as a wall. Anything lower than this is driven over.
        private const float ExcavatorStepHeight = 0.6f;
        private const float ExcavatorHullWidth = 3.2f, ExcavatorHullHeight = 1.9f, ExcavatorHullLength = 5.4f;
        private static readonly Vector3 ExcavatorHullCenter = new Vector3(0f, 1.15f, 0.25f);
        private static readonly string[] ExcavatorPassableKeywords =
        {
            "Terrain", "Ground", "Water",
            "LandasanEkskavator", "JalanSetapak", "Footpath", "Talud", "Tanggul", "Jembatan_Kolong",
            "PF_Env_KampungDressing", "LampuJalan", "Semak", "Batu", "Pagar", "Pohon", "Bambu",
            "Papan_Collider", "Tanda_", "Panah_", "Trash Boom", "SpillBarrierFloat", "Kampung_Bin",
            "TongSampah", "Kotak ", "DropBox", "NPC_", "CrewWorker", "Rumah_Jemuran", "Rumah_Drum",
            "Kursi", "Krat", "EasterEgg"
        };
        private const float ExcavatorBlockedNoticeSeconds = 3f;
        private float nextBlockedNotice;
        private const float ExcavatorRayTop = 3f, ExcavatorRayDepth = 12f; // height probe starts this far above the pivot
        // Ground follow alone rode up the trash mound, hills and wall tops. Ground this far past the pivot (just beyond the nose)
        // rising steeper than ExcavatorMaxClimbDeg stops the drive; slab seams under ExcavatorStepHeight stay drivable.
        public const float ExcavatorSlopeProbe = 3.5f, ExcavatorMaxClimbDeg = 30f;
        private const float ExcavatorRoofHeight = 5.1f; // collider top over the pivot
        private Transform parkedExcavator;
        private Vector3 parkedStartPos;
        private Quaternion parkedStartRot;
        private bool parkedPoseSaved;
        // Reused by the per-frame machine checks so they allocate nothing. ponytail: 32 is plenty for a player-sized capsule.
        private static Collider[] machineNow = new Collider[64], machineNext = new Collider[64], exitHits = new Collider[32];
        private static RaycastHit[] groundHits = new RaycastHit[16];

        private Transform ParkedExcavator()
        {
            if (parkedExcavator == null)
            {
                GameObject found = GameObject.Find("Landasan Ekskavator");
                parkedExcavator = found != null ? found.transform : null;
                if (parkedExcavator != null && !parkedPoseSaved)
                {
                    parkedStartPos = parkedExcavator.position;
                    parkedStartRot = parkedExcavator.rotation;
                    parkedPoseSaved = true;
                }
            }
            return parkedExcavator;
        }

        // Restart and return to title put the machine back where the map parked it.
        private void RestoreExcavatorPose()
        {
            Transform parked = ParkedExcavator();
            if (parked != null && parkedPoseSaved) parked.SetPositionAndRotation(parkedStartPos, parkedStartRot);
        }

        // Seated in the cab: camera at eye height over JC's seat bone (it turns with the turret). Rigs without the bone: on top.
        private const string CabSeatBone = "B_Cab_Seat";
        private const float CabEyeAboveSeat = 0.78f;       // excavator_spec.CAB_EYE_ABOVE_SEAT
        private Transform cabSeat, cabSeatOwner;

        private Vector3 ExcavatorCab(Transform parked)
        {
            if (cabSeatOwner != parked)
            {
                cabSeatOwner = parked;
                cabSeat = null;
                if (parked != null)
                    foreach (Transform t in parked.GetComponentsInChildren<Transform>(true))
                        if (t.name == CabSeatBone) { cabSeat = t; break; }
            }
            if (cabSeat == null) return parked.position + Vector3.up * ExcavatorCabHeight;
            float camY = cam != null ? cam.transform.localPosition.y : 0f;
            return cabSeat.position + Vector3.up * (CabEyeAboveSeat - camY);
        }

        /// <summary>One drive step along the machine's flat forward. Pure, so the QA tests can check speed and direction.</summary>
        public static Vector3 ExcavatorDriveStep(Vector3 flatForward, float throttle, bool afloat, float dt) =>
            flatForward * (throttle * (afloat ? ExcavatorWaterSpeed : ExcavatorLandSpeed) * dt);

        /// <summary>True when the pivot would have to climb steeper than ExcavatorMaxClimbDeg to reach the ground probed ExcavatorSlopeProbe ahead.</summary>
        public static bool ExcavatorTooSteep(float pivotY, float groundAheadY) =>
            groundAheadY + ExcavatorGroundClearance - pivotY > ExcavatorSlopeProbe * Mathf.Tan(ExcavatorMaxClimbDeg * Mathf.Deg2Rad);

        // Feel pack 9 Dec (1/s for Approach): tracks spin up in ~0.4 s and brake hard on land; afloat it drifts.
        public const float ExcavatorAccel = 2.5f, ExcavatorBrakeLand = 5f, ExcavatorBrakeWater = 1.2f, ExcavatorTurnResponse = 5f;
        private float excavatorSpeed, excavatorTurnRate;

        /// <summary>Ease rate toward the target speed: accelerate, or brake (slowing down or reversing) harder on land than afloat.</summary>
        public static float ExcavatorSpeedRate(float speed, float target, bool afloat) =>
            Mathf.Abs(target) > Mathf.Abs(speed) && target * speed >= 0f ? ExcavatorAccel : afloat ? ExcavatorBrakeWater : ExcavatorBrakeLand;

        /// <summary>Yaw change for one frame; positive turns right (D).</summary>
        public static float ExcavatorTurnStep(float turn, float dt) => turn * ExcavatorTurnSpeed * dt;

        /// <summary>W steering: turn the hull toward the view yaw at the A/D turn rate, never past it.</summary>
        public static float ExcavatorLookTurn(float hullYaw, float viewYaw, float dt)
        {
            float max = ExcavatorTurnSpeed * dt;
            return Mathf.Clamp(Mathf.DeltaAngle(hullYaw, viewYaw), -max, max);
        }

        /// <summary>W throttle while steering: full when lined up, none at 90 deg or more (the hull pivots in place first).</summary>
        public static float ExcavatorLookThrottle(float hullYaw, float viewYaw) =>
            Mathf.Clamp01(Mathf.Cos(Mathf.DeltaAngle(hullYaw, viewYaw) * Mathf.Deg2Rad));

        /// <summary>
        /// The overlap rule: a pose is blocked only by a collider it does not already touch, so a machine that starts
        /// inside something can still drive out of it.
        /// </summary>
        public static bool HasNewBlocker(Collider[] before, int beforeCount, Collider[] after, int afterCount)
        {
            for (int i = 0; i < afterCount; i++)
            {
                bool known = false;
                for (int j = 0; j < beforeCount && !known; j++) known = before[j] == after[i];
                if (!known) return true;
            }
            return false;
        }

        // The machine's own parts and the player never block it or count as ground.
        private bool IsSelfOrPlayer(Collider c, Transform parked) =>
            c.isTrigger || c.transform.IsChildOf(parked) || c.transform.IsChildOf(transform);

        // Terrain, ground, water, ramps, paths, and small props/foliage/NPCs are passable by the excavator hull.
        // TerrainCollider is matched by name: the project has no Terrain Physics module reference.
        private static bool IsGroundOrWater(Collider c) =>
            c.GetType().Name == "TerrainCollider" || c.name.Contains("Terrain") || c.name.Contains("Ground") || c.name.Contains("Water");

        public static bool IsExcavatorPassable(Collider c)
        {
            if (c == null) return false;
            if (c.GetType().Name == "TerrainCollider") return true;
            for (Transform t = c.transform; t != null; t = t.parent)
            {
                string n = t.name;
                for (int i = 0; i < ExcavatorPassableKeywords.Length; i++)
                {
                    if (n.IndexOf(ExcavatorPassableKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        // Non-allocating hull footprint query at a pose; returns how many solid colliders it touches.
        private int CollectMachineBlockers(ref Collider[] buf, Transform parked, BoxCollider box, Vector3 pivot, Quaternion rot)
        {
            Vector3 scale = parked.lossyScale;
            Vector3 centre = pivot + rot * Vector3.Scale(ExcavatorHullCenter, scale);
            Vector3 half = Vector3.Scale(new Vector3(ExcavatorHullWidth, ExcavatorHullHeight, ExcavatorHullLength), scale) * 0.5f;
            centre += Vector3.up * (ExcavatorStepHeight * 0.5f); // lift the underside, keep the roof where it is
            half.y -= ExcavatorStepHeight * 0.5f;
            int count;
            while ((count = Physics.OverlapBoxNonAlloc(centre, half, buf, rot, ~0, QueryTriggerInteraction.Ignore)) == buf.Length)
                buf = new Collider[count * 2];
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                Collider c = buf[i];
                if (IsSelfOrPlayer(c, parked) || IsExcavatorPassable(c)) continue;
                buf[kept++] = c;
            }
            return kept;
        }

        // Machine pose blocked by a collider it does not touch now (machineNow holds the blockers at the frame's start).
        private bool PoseBlocked(Transform parked, BoxCollider box, Vector3 pivot, Quaternion rot, int nowCount)
        {
            int nextCount = CollectMachineBlockers(ref machineNext, parked, box, pivot, rot);
            return HasNewBlocker(machineNow, nowCount, machineNext, nextCount);
        }

        // Highest surface under p, probed from ExcavatorRayTop above it. The machine's own parts, the player and water are skipped.
        private bool TryGroundBelow(Transform parked, Vector3 p, out float groundY)
        {
            groundY = 0f;
            int count;
            Vector3 origin = p + Vector3.up * ExcavatorRayTop;
            while ((count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, ExcavatorRayTop + ExcavatorRayDepth, ~0, QueryTriggerInteraction.Ignore)) == groundHits.Length)
                groundHits = new RaycastHit[count * 2];
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Collider c = groundHits[i].collider;
                if (IsSelfOrPlayer(c, parked) || c.name.Contains("Water")) continue;
                if (!found || groundHits[i].point.y > groundY) groundY = groundHits[i].point.y;
                found = true;
            }
            return found;
        }

        // Ground follow on land. In the channel the hull floats at the water level when the bed is deeper. Returns the pivot height.
        private float ExcavatorTargetY(Transform parked, Vector3 pos, float waterY, out bool afloat)
        {
            bool inRiver = RiverMath.IsInRiver(pos);
            float groundTarget;
            if (TryGroundBelow(parked, pos, out float groundY)) groundTarget = groundY + ExcavatorGroundClearance;
            else groundTarget = inRiver ? float.NegativeInfinity : pos.y; // no bed under it: a river has no floor, so it floats
            float floatTarget = waterY + ExcavatorFloatOffset;
            afloat = inRiver && floatTarget >= groundTarget;
            return inRiver ? Mathf.Max(groundTarget, floatTarget) : groundTarget;
        }

        // Aboard: A/D turn the machine (and the view with it), W/S drive it along its nose. Turns and moves obey the overlap rule.
        private void DriveExcavator(Transform parked, Vector2 axis, RiverGameManager gm, float dt)
        {
            BoxCollider box = parked.GetComponent<BoxCollider>();
            float waterY = gm != null ? gm.currentWaterLevelY : 0f;
            Vector3 pos = parked.position;
            Quaternion rot = parked.rotation;
            float targetY = ExcavatorTargetY(parked, pos, waterY, out bool afloat);
            int nowCount = box != null ? CollectMachineBlockers(ref machineNow, parked, box, pos, rot) : 0;

            // Drive where you look: W alone steers the hull toward the view and eases the throttle until it lines up.
            // A/D still turn the hull (and the view with it); S reverses along the hull.
            float hullYaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(rot * Vector3.forward, Vector3.up)).eulerAngles.y;
            bool lookSteer = axis.y > 0.01f && Mathf.Abs(axis.x) < 0.01f;
            float turnWant = lookSteer ? ExcavatorLookTurn(hullYaw, yaw, dt) : ExcavatorTurnStep(axis.x, dt);
            if (lookSteer) axis.y *= ExcavatorLookThrottle(hullYaw, yaw);
            // Feel pack 9 Dec: the machine winds its turn and speed up and down instead of jumping to them.
            excavatorTurnRate = Approach(excavatorTurnRate, turnWant / dt, ExcavatorTurnResponse, dt);
            float turn = excavatorTurnRate * dt;
            if (lookSteer) turn = Mathf.Clamp(turn, -Mathf.Abs(Mathf.DeltaAngle(hullYaw, yaw)), Mathf.Abs(Mathf.DeltaAngle(hullYaw, yaw))); // never past the view
            if (Mathf.Abs(turn) < 0.0001f) turn = 0f;
            float targetSpeed = ExcavatorDriveStep(Vector3.forward, axis.y, afloat, 1f).z;
            excavatorSpeed = Approach(excavatorSpeed, targetSpeed, ExcavatorSpeedRate(excavatorSpeed, targetSpeed, afloat), dt);
            bool blocked = false;
            if (turn != 0f)
            {
                Quaternion turned = Quaternion.AngleAxis(turn, Vector3.up) * rot;
                if (box == null || !PoseBlocked(parked, box, pos, turned, nowCount))
                {
                    rot = turned;
                    if (!lookSteer) yaw += turn;
                    transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                }
                else { blocked = true; excavatorTurnRate = 0f; }
            }

            Vector3 flatForward = Vector3.ProjectOnPlane(rot * Vector3.forward, Vector3.up).normalized;
            Vector3 step = ClampStepToWorldBounds(pos, flatForward * (excavatorSpeed * dt));
            bool steep = false;
            if (box != null && step.sqrMagnitude > 0f && PoseBlocked(parked, box, pos + step, rot, nowCount))
            {
                step = Vector3.zero;
                blocked = true;
            }
            else if (step.sqrMagnitude > 0f && SteepAhead(parked, pos, pos + step.normalized * ExcavatorSlopeProbe))
            {
                step = Vector3.zero;
                blocked = steep = true;
            }
            if (blocked && step == Vector3.zero) excavatorSpeed = 0f;
            if (blocked && gm != null && Time.time >= nextBlockedNotice)
            {
                nextBlockedNotice = Time.time + ExcavatorBlockedNoticeSeconds;
                gm.NotifyInfo(steep ? "Terlalu curam untuk ekskavator. Mundur atau belok." : "Ekskavator terhalang. Mundur atau belok.", true);
            }

            float y = Mathf.Lerp(pos.y, targetY, 1f - Mathf.Exp(-ExcavatorHeightRate * dt));
            parked.SetPositionAndRotation(new Vector3(pos.x + step.x, y, pos.z + step.z), rot);
        }

        // Amphibious: climbing out of the channel onto the bank is always allowed. Inside the channel (the trash mound
        // at its end) and on land, ground rising steeper than ExcavatorMaxClimbDeg ahead stops the drive.
        private bool SteepAhead(Transform parked, Vector3 pos, Vector3 probe)
        {
            if (RiverMath.IsInRiver(pos) && !RiverMath.IsInRiver(probe)) return false;
            // Probe from roof height: from ExcavatorRayTop a face taller than 3 m starts the ray inside the mound and is missed.
            probe.y += ExcavatorRoofHeight - ExcavatorRayTop;
            return TryGroundBelow(parked, probe, out float aheadY) && ExcavatorTooSteep(pos.y, aheadY);
        }

        // Left in the channel, the machine keeps floating: the water rises in a storm and drains afterwards.
        private void FloatParkedExcavator(RiverGameManager gm, float dt)
        {
            Transform parked = ParkedExcavator();
            if (parked == null || !RiverMath.IsInRiver(parked.position)) return;
            float targetY = ExcavatorTargetY(parked, parked.position, gm.currentWaterLevelY, out _);
            Vector3 pos = parked.position;
            pos.y = Mathf.Lerp(pos.y, targetY, 1f - Mathf.Exp(-ExcavatorHeightRate * dt));
            parked.position = pos;
        }

        // Leaving tries left, right, back, then front of the collider; the first spot with ground or water and free room for the player wins.
        private bool TryFindExitSpot(Transform parked, out Vector3 spot, bool landOnly = false)
        {
            spot = default;
            BoxCollider box = parked.GetComponent<BoxCollider>();
            Vector3 half = box != null ? Vector3.Scale(box.size, parked.lossyScale) * 0.5f : new Vector3(2.4f, 2.8f, 4.7f);
            Vector3 centre = box != null ? parked.position + parked.rotation * Vector3.Scale(box.center, parked.lossyScale) : parked.position;
            Vector3 right = Vector3.ProjectOnPlane(parked.right, Vector3.up).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(parked.forward, Vector3.up).normalized;
            float waterY = RiverGameManager.Instance != null ? RiverGameManager.Instance.currentWaterLevelY : 0f;
            float height = controller != null ? controller.height : 1.8f;
            Vector3[] sides = { -right, right, -forward, forward };
            foreach (Vector3 side in sides)
            {
                float reach = Mathf.Abs(Vector3.Dot(side, right)) * half.x + Mathf.Abs(Vector3.Dot(side, forward)) * half.z + footRadius + 0.8f;
                Vector3 candidate = centre + side * reach;
                bool water = RiverMath.IsInRiver(candidate);
                if (landOnly && water) continue; // the truck lets you out on land only
                bool ground = TryGroundBelow(parked, new Vector3(candidate.x, parked.position.y, candidate.z), out float groundY);
                if (!ground && !water) continue;
                float baseY = ground && (!water || groundY > waterY) ? groundY : waterY;
                Vector3 stand = new Vector3(candidate.x, baseY + 1f, candidate.z);
                if (!PlayerRoomFree(stand, height)) continue;
                spot = stand;
                return true;
            }
            return false;
        }

        // Free room for the player's capsule around the spot it will stand at (the capsule is centred on the transform).
        // Ground and water do not count; the machine does.
        private bool PlayerRoomFree(Vector3 centre, float height)
        {
            Vector3 half = Vector3.up * Mathf.Max(0f, height * 0.5f - footRadius);
            int count = Physics.OverlapCapsuleNonAlloc(centre - half, centre + half, footRadius, exitHits);
            for (int i = 0; i < count; i++)
            {
                if (!exitHits[i].transform.IsChildOf(transform) && !IsGroundOrWater(exitHits[i])) return false;
            }
            return true;
        }

        public bool CanBoardExcavator(RiverGameManager gm)
        {
            Transform parked = ParkedExcavator();
            return gm != null && gm.excavatorUnlocked && !isAboardExcavator && !isAboardTruk && !isInBoat && !isFreeCam
                && parked != null && DistanceToMachine(parked) <= ExcavatorBoardReach;
        }

        public bool CanUnloadExcavatorHere(RiverGameManager gm) => CanBoardExcavator(gm) && gm.CanUnloadExcavator;

        // Feet to the machine's collider surface; the pivot sits deep inside the hull, so it is no measure.
        private float DistanceToMachine(Transform parked)
        {
            BoxCollider box = parked.GetComponent<BoxCollider>();
            if (box == null) return Vector3.Distance(transform.position, parked.position);
            return Vector3.Distance(transform.position, SafeClosestPoint(box, transform.position));
        }

        // Aboard: [E] steps off (or says so and stays). On foot: [E] empties the machine into your own holder first, then boards.
        private bool TryToggleExcavator(RiverGameManager gm)
        {
            if (isAboardExcavator)
            {
                Transform parkedOut = ParkedExcavator();
                if (parkedOut == null || !TryFindExitSpot(parkedOut, out Vector3 exit))
                {
                    gm.NotifyInfo("Tidak ada tempat turun di sekeliling ekskavator. Tetap di kabin.", true);
                    return true;
                }
                isAboardExcavator = false;
                gm.isPlayerAboardExcavator = false;
                verticalVel = 0f;
                TeleportPlayer(exit);
                RefreshNearbyHub();
                gm.NotifyInfo("Turun dari ekskavator.");
                return true;
            }

            if (gm != null && !gm.excavatorUnlocked && !isInBoat)
            {
                Transform forSale = ParkedExcavator();
                if (forSale != null && DistanceToMachine(forSale) <= ExcavatorBoardReach)
                {
                    gm.NotifyInfo("Ekskavator ini belum milikmu. Beli dulu di Kopdes.");
                    return true;
                }
            }
            if (!CanBoardExcavator(gm)) return false;
            if (gm.UnloadExcavator() > 0) return true; // the load comes off first; once nothing more fits, [E] boards

            SetSwimmingState(gm, false, false, false);
            climbOutAssistTimer = 0f;
            isAboardExcavator = true;
            excavatorSpeed = excavatorTurnRate = 0f;
            gm.isPlayerAboardExcavator = true;
            verticalVel = 0f;
            TeleportPlayer(ExcavatorCab(ParkedExcavator()));
            RefreshNearbyHub();
            gm.NotifyInfo(gm.ExcavatorLoad > 0 ? "Muatanmu penuh, setor dulu. Naik ekskavator." : "Naik ekskavator. Serok bisa dipakai dari kabin.");
            return true;
        }

        // ---------------- Truk Sampah (9 Dec) ----------------
        // JC's three-wheeled garbage cart, placed by MapJsonImporter as "Truk Sampah Parkir" (origin at ground, forward +Z).
        // On foot, [E] tips your load into its 2,000 bed; once you carry nothing (or the bed is full) [E] gets in.
        // Driving it, the bed is the active hold, so stations take its load. Land only: it never drives into the river.
        private const float TrukBoardReach = 2.5f, TrukSpeed = 7f, TrukReverseSpeed = 3f, TrukTurnSpeed = 70f;
        public const float TrukAccel = 1.8f, TrukBrake = 4f, TrukTurnResponse = 6f;
        public const float TrukMaxRise = 0.6f, TrukProbe = 2.2f; // a rise of more than 0.6 m within 2.2 m ahead (~15°) stops it
        private static readonly Vector3 TrukEyeLocal = new Vector3(0f, 1.55f, 0.75f); // rider's eye over the front seat
        private Transform trukParked;
        private float nextTrukSearch, trukSpeed, trukTurnRate;
        private bool isAboardTruk, trukPoseSaved;
        private Vector3 trukStartPos;
        private Quaternion trukStartRot;
        public bool IsAboardTruk => isAboardTruk;

        private Transform ParkedTruk()
        {
            if (trukParked == null && Time.unscaledTime >= nextTrukSearch)
            {
                nextTrukSearch = Time.unscaledTime + 1f; // ponytail: a scene without the truck costs one Find per second
                GameObject found = GameObject.Find("Truk Sampah Parkir");
                trukParked = found != null ? found.transform : null;
                if (trukParked != null && !trukPoseSaved)
                {
                    trukStartPos = trukParked.position;
                    trukStartRot = trukParked.rotation;
                    trukPoseSaved = true;
                }
            }
            return trukParked;
        }

        private Vector3 TrukCab(Transform t)
        {
            float camY = cam != null ? cam.transform.localPosition.y : 0f;
            return t.TransformPoint(TrukEyeLocal) - Vector3.up * camY;
        }

        /// <summary>Signed truck speed eased toward the throttle: accelerate, or brake (slowing or reversing) harder.</summary>
        public static float TrukSpeedRate(float speed, float target) =>
            Mathf.Abs(target) > Mathf.Abs(speed) && target * speed >= 0f ? TrukAccel : TrukBrake;

        /// <summary>Steering authority: none standing still, full from half speed, mirrored when reversing (like a real cart).</summary>
        public static float TrukSteerAuthority(float speed) => Mathf.Clamp(speed / (TrukSpeed * 0.5f), -1f, 1f);

        /// <summary>The ground ahead stops the truck: water (no deck or bank above it) or a rise steeper than TrukMaxRise over TrukProbe.</summary>
        public static bool TrukGroundBlocks(bool groundFound, float groundAheadY, float groundHereY, float waterY) =>
            !groundFound || groundAheadY < waterY + 0.2f || groundAheadY - groundHereY > TrukMaxRise;

        public bool NearTruk(RiverGameManager gm)
        {
            Transform t = ParkedTruk();
            return gm != null && t != null && !isAboardTruk && !isAboardExcavator && !isInBoat && !isFreeCam && !isSwimming
                && DistanceToMachine(t) <= TrukBoardReach;
        }

        public string TrukPrompt(RiverGameManager gm)
        {
            if (!NearTruk(gm)) return null;
            int cap = KaliStorage.Capacity(KaliStorage.Holder.Truk);
            if (!gm.trukOwned) return "Truk Sampah: beli di Kopdes";
            if (gm.CanLoadTruk) return $"[E] Muat ke truk ({gm.TrukLoad}/{cap})";
            return gm.TrukLoad > 0 ? $"[E] Naik truk (bak {gm.TrukLoad}/{cap})" : "[E] Naik truk";
        }

        private bool TryToggleTruk(RiverGameManager gm)
        {
            if (gm == null) return false;
            if (isAboardTruk)
            {
                Transform t = ParkedTruk();
                if (t == null || !TryFindExitSpot(t, out Vector3 exit, landOnly: true))
                {
                    gm.NotifyInfo("Tidak ada tempat turun di sekeliling truk. Tetap di jok.", true);
                    return true;
                }
                isAboardTruk = false;
                gm.isPlayerAboardTruk = false;
                verticalVel = 0f;
                TeleportPlayer(exit);
                RefreshNearbyHub();
                gm.NotifyInfo(gm.TrukLoad > 0 ? $"Turun dari truk. Bak masih berisi {gm.TrukLoad}." : "Turun dari truk.");
                return true;
            }
            if (!NearTruk(gm)) return false;
            if (!gm.trukOwned) { gm.NotifyInfo("Truk sampah ini belum milikmu. Beli dulu di Kopdes."); return true; }
            if (gm.LoadTruk() > 0) return true; // the load goes into the bed first; once you carry nothing, [E] gets in

            SetSwimmingState(gm, false, false, false);
            climbOutAssistTimer = 0f;
            ResetJumpAndRide();
            isAboardTruk = true;
            trukSpeed = trukTurnRate = 0f;
            gm.isPlayerAboardTruk = true;
            verticalVel = 0f;
            Transform seat = ParkedTruk();
            yaw = seat.eulerAngles.y; // face down the road
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            TeleportPlayer(TrukCab(seat));
            RefreshNearbyHub();
            gm.NotifyInfo(gm.cargoCount > 0 ? $"Naik truk. Bak {gm.cargoCount}/{gm.cargoCapacity}: setor di stasiun." : "Naik truk. W/S gas-mundur, A/D belok, [E] turun.");
            return true;
        }

        private void RestoreTrukPose()
        {
            Transform t = ParkedTruk();
            if (t != null && trukPoseSaved) t.SetPositionAndRotation(trukStartPos, trukStartRot);
        }

        private int CollectTrukBlockers(ref Collider[] buf, Transform t, BoxCollider box, Vector3 pivot, Quaternion rot)
        {
            Vector3 scale = t.lossyScale;
            Vector3 half = Vector3.Scale(box.size, scale) * 0.5f;
            Vector3 centre = pivot + rot * Vector3.Scale(box.center, scale) + Vector3.up * 0.15f; // lift the underside over kerbs
            half.y -= 0.15f;
            int count;
            while ((count = Physics.OverlapBoxNonAlloc(centre, half, buf, rot, ~0, QueryTriggerInteraction.Ignore)) == buf.Length)
                buf = new Collider[count * 2];
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                Collider c = buf[i];
                if (IsSelfOrPlayer(c, t) || IsExcavatorPassable(c)) continue;
                buf[kept++] = c;
            }
            return kept;
        }

        // Nearest surface under p from 1.2 m above it (below awnings and branches, above any kerb it may climb).
        private bool TrukGroundBelow(Transform t, Vector3 p, out float groundY)
        {
            groundY = 0f;
            int count;
            while ((count = Physics.RaycastNonAlloc(p + Vector3.up * 1.2f, Vector3.down, groundHits, 5f, ~0, QueryTriggerInteraction.Ignore)) == groundHits.Length)
                groundHits = new RaycastHit[count * 2];
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider c = groundHits[i].collider;
                if (IsSelfOrPlayer(c, t) || c.name.Contains("Water") || groundHits[i].distance >= best) continue;
                best = groundHits[i].distance;
                groundY = groundHits[i].point.y;
            }
            return best < float.MaxValue;
        }

        private void DriveTruk(Transform t, Vector2 axis, RiverGameManager gm, float dt)
        {
            BoxCollider box = t.GetComponent<BoxCollider>();
            float waterY = gm != null ? gm.currentWaterLevelY : 0f;
            Vector3 pos = t.position;
            Quaternion rot = t.rotation;
            int nowCount = box != null ? CollectTrukBlockers(ref machineNow, t, box, pos, rot) : 0;

            float target = axis.y * (axis.y >= 0f ? TrukSpeed : TrukReverseSpeed);
            trukSpeed = Approach(trukSpeed, target, TrukSpeedRate(trukSpeed, target), dt);
            trukTurnRate = Approach(trukTurnRate, axis.x * TrukTurnSpeed * TrukSteerAuthority(trukSpeed), TrukTurnResponse, dt);
            float turn = trukTurnRate * dt;
            bool blocked = false;
            if (Mathf.Abs(turn) > 0.0001f)
            {
                Quaternion turned = Quaternion.AngleAxis(turn, Vector3.up) * rot;
                int nextCount = box != null ? CollectTrukBlockers(ref machineNext, t, box, pos, turned) : 0;
                if (box == null || !HasNewBlocker(machineNow, nowCount, machineNext, nextCount))
                {
                    rot = turned;
                    yaw += turn; // the view turns with the cart
                    transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                }
                else { blocked = true; trukTurnRate = 0f; }
            }

            Vector3 flatForward = Vector3.ProjectOnPlane(rot * Vector3.forward, Vector3.up).normalized;
            Vector3 step = ClampStepToWorldBounds(pos, flatForward * (trukSpeed * dt));
            bool groundHere = TrukGroundBelow(t, pos, out float hereY);
            if (!groundHere) hereY = pos.y;
            if (step.sqrMagnitude > 0f)
            {
                float half = box != null ? box.size.z * t.lossyScale.z * 0.5f : 1.5f;
                Vector3 nose = pos + step.normalized * (half + TrukProbe * 0.5f);
                bool aheadFound = TrukGroundBelow(t, nose, out float aheadY);
                int nextCount = box != null ? CollectTrukBlockers(ref machineNext, t, box, pos + step, rot) : 0;
                if ((box != null && HasNewBlocker(machineNow, nowCount, machineNext, nextCount)) || TrukGroundBlocks(aheadFound, aheadY, hereY, waterY))
                {
                    step = Vector3.zero;
                    trukSpeed = 0f;
                    blocked = true;
                }
            }
            if (blocked && gm != null && Time.time >= nextBlockedNotice)
            {
                nextBlockedNotice = Time.time + ExcavatorBlockedNoticeSeconds;
                gm.NotifyInfo("Truk terhalang (tepi sungai, tanjakan atau bangunan). Mundur atau belok.", true);
            }

            Vector3 next = pos + step;
            float y = TrukGroundBelow(t, next, out float groundY) ? groundY : pos.y;
            next.y = Mathf.Lerp(pos.y, y, 1f - Mathf.Exp(-12f * dt)); // origin sits on the ground
            t.SetPositionAndRotation(next, rot);
        }

        private bool TryToggleBoat(RiverGameManager gm)
        {
            if (!TryFindBoardingSpot(out Collider dockCol, out Transform dockRoot))
            {
                gm?.NotifyInfo("Dekati dermaga untuk naik atau turun perahu.", true);
                return false;
            }

            // On foot at a jetty, a loaded sampan is emptied first; once nothing more fits, [E] boards it.
            if (!isInBoat && gm != null && gm.UnloadBoat() > 0) return true;

            float waterY = gm != null ? gm.currentWaterLevelY : 0f;
            Bounds dockBounds = dockCol.bounds;
            float dockMapX = dockBounds.center.x / RiverMath.MapScale + RiverMath.WorldW * 0.5f;
            float dockMapY = Mathf.Clamp(dockBounds.center.z / RiverMath.MapScale + RiverMath.WorldH * 0.5f, 110f, RiverMath.WorldH);
            float cx = RiverMath.RiverCenterMapX(dockMapY);
            float hw = RiverMath.RiverHalfWidthMap(dockMapY);
            float cxWorld = (cx - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
            float hwWorld = hw * RiverMath.MapScale;
            bool dockOnEastSide = dockMapX >= cx;

            if (!isInBoat)
            {
                // 4 m out from the whole dock footprint (was 1.6 from the nearest pile, which landed under the deck). Still clamped to the river below.
                Bounds footprint = DermagaFootprint(dockCol.transform);
                float waterX = dockOnEastSide ? footprint.min.x - 4.0f : footprint.max.x + 4.0f;
                if (Application.isPlaying) KaliRiverBanks.EnsureBuilt(waterY);
                RiverNavEdges(dockBounds.center.z, out float minRiverX, out float maxRiverX);
                waterX = Mathf.Clamp(waterX, minRiverX, maxRiverX);

                climbOutAssistTimer = 0f;
                SetSwimmingState(gm, false, false, false);
                isInBoat = true;
                if (gm != null) gm.isPlayerInBoat = true; // switch to the sampan hold at once
                verticalVel = 0f;
                TeleportPlayer(new Vector3(waterX, waterY + boatRideHeight, dockBounds.center.z));
                RefreshNearbyHub();
                gm?.NotifyInfo($"Naik perahu dari {DockLabel(dockRoot)}.");
                return true;
            }

            // Land along the middle of the jetty, not beside the moored boat where the gate posts stand.
            dockBounds.center = new Vector3(dockBounds.center.x, dockBounds.center.y, DermagaFootprint(dockCol.transform).center.z);
            float bankEdgeWorldX = dockOnEastSide ? (cxWorld + hwWorld + 1.2f) : (cxWorld - hwWorld - 1.2f);
            float landX = dockOnEastSide
                ? Mathf.Max(dockBounds.center.x + 1.5f, bankEdgeWorldX)
                : Mathf.Min(dockBounds.center.x - 1.5f, bankEdgeWorldX);
            float bankSurfaceY = Mathf.Max(dockBounds.max.y, 1.60f, waterY) + 1.0f;

            isInBoat = false;
            if (gm != null) gm.isPlayerInBoat = false; // the load stays in the boat
            verticalVel = 0f;
            TeleportPlayer(new Vector3(landX, bankSurfaceY, dockBounds.center.z));
            RefreshNearbyHub();
            gm?.NotifyInfo($"Naik ke darat lewat {DockLabel(dockRoot)}.");
            return true;
        }

        private Vector3 ResolvePermittedMoveOnFoot(Vector3 curPos, Vector3 rawStep, RiverGameManager gm)
        {
            if (rawStep.sqrMagnitude < 0.000001f) return rawStep;
            return ClampStepToWorldBounds(curPos, rawStep);
        }

        private static Vector3 ClampStepToWorldBounds(Vector3 curPos, Vector3 rawStep)
        {
            float nextX = Mathf.Clamp(curPos.x + rawStep.x, RiverMath.MinWorldX + 1.0f, RiverMath.MaxWorldX - 1.0f);
            float nextZ = Mathf.Clamp(curPos.z + rawStep.z, RiverMath.MinWorldZ + 2.0f, RiverMath.MaxWorldZ - 2.0f);
            return new Vector3(nextX - curPos.x, rawStep.y, nextZ - curPos.z);
        }

        private static bool IsMovingOutwardTowardShore(Vector3 pos, Vector3 dir)
        {
            float curMapX = pos.x / RiverMath.MapScale + RiverMath.WorldW * 0.5f;
            float curMapY = pos.z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
            float nextMapX = (pos.x + dir.x) / RiverMath.MapScale + RiverMath.WorldW * 0.5f;
            float nextMapY = (pos.z + dir.z) / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
            return Mathf.Abs(nextMapX - RiverMath.RiverCenterMapX(nextMapY)) > Mathf.Abs(curMapX - RiverMath.RiverCenterMapX(curMapY));
        }

        private static bool IsNearAnyDermagaEdge(Vector3 pos, float range)
        {
            return TryFindNearestDermaga(pos, range, out _, out _);
        }

        // Wesley 7 Dec: the sampan floats only on water. Eleven points on the hull outline must each be
        // in the channel (unless the bank overflows) and have nothing solid between the water surface and 1.5 m above it:
        // the washing steps, a bank, a jetty floor. Flood water over the steps or a yard makes them water again.
        // A move is allowed when it touches no more blocked points than now, so a boat already touching land can back out.
        private const float BoatClearance = 1.5f, BoatTurnSpeed = 110f;
        // Feel pack 9 Dec (rates are 1/s for Approach): ~0.5 s to pick up speed, ~6 m glide from full speed.
        public const float BoatAccel = 2f, BoatDrag = 1.5f, BoatTurnGain = 3f, BoatTurnResponse = 5f, BoatMinTurnAuthority = 0.4f;
        public const float BoatReverseOn = 110f, BoatReverseOff = 70f;
        private Vector3 boatVel;
        private float boatTurnRate;
        private bool boatReverse;
        private Vector2 boatLean; // x pitch, y roll (deg), eased

        /// <summary>Frame-rate independent ease toward a target: the same curve at 20 or 300 fps.</summary>
        public static float Approach(float value, float target, float rate, float dt) =>
            Mathf.Lerp(value, target, 1f - Mathf.Exp(-rate * dt));
        public static Vector3 Approach(Vector3 value, Vector3 target, float rate, float dt) =>
            Vector3.Lerp(value, target, 1f - Mathf.Exp(-rate * dt));

        /// <summary>Reverse when the wanted heading is more than BoatReverseOn off the bow, back to forward under BoatReverseOff.</summary>
        public static bool BoatReverse(bool wasReverse, float offBowDeg) =>
            wasReverse ? offBowDeg > BoatReverseOff : offBowDeg > BoatReverseOn;
        // Hull outline in boat space (side, along): keel line bow to stern plus both gunwales. The sampan is 3.7 x 1.2 m.
        private static readonly Vector2[] HullPoints =
        {
            new Vector2(0f, 0f), new Vector2(0f, 1.8f), new Vector2(0f, -1.8f), new Vector2(0f, 0.95f), new Vector2(0f, -0.95f),
            new Vector2(0.6f, 0.9f), new Vector2(-0.6f, 0.9f), new Vector2(0.6f, -0.9f), new Vector2(-0.6f, -0.9f),
            new Vector2(0.62f, 0f), new Vector2(-0.62f, 0f),
        };
        private float boatYaw;
        private bool boatYawSet;

        // Turn the hull toward where it is going, but never into land.
        private void SteerBoat(Vector3 dir, float dt, RiverGameManager gm)
        {
            if (!boatYawSet) { boatYaw = transform.eulerAngles.y; boatYawSet = true; }
            float targetRate = 0f;
            if (dir.sqrMagnitude >= 0.05f)
            {
                float want = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                // a sampan goes backwards as happily as forwards: aim whichever end is closer, with a dead band so the bow does not flicker
                boatReverse = BoatReverse(boatReverse, Mathf.Abs(Mathf.DeltaAngle(boatYaw, want)));
                if (boatReverse) want += 180f;
                // Feel pack 9 Dec: a slow hull turns slowly; the turn rate eases in and out instead of a fixed 110 deg/s.
                float max = BoatTurnSpeed * Mathf.Lerp(BoatMinTurnAuthority, 1f, Mathf.Clamp01(boatVel.magnitude / boatSpeed));
                targetRate = Mathf.Clamp(Mathf.DeltaAngle(boatYaw, want) * BoatTurnGain, -max, max);
            }
            boatTurnRate = Approach(boatTurnRate, targetRate, BoatTurnResponse, dt);
            if (Mathf.Abs(boatTurnRate) < 0.01f) return;
            float next = boatYaw + boatTurnRate * dt;
            float waterY = gm != null ? gm.currentWaterLevelY : 0f;
            bool flooded = gm != null && gm.IsBankOverflowing;
            if (BoatHullScore(transform.position, next, waterY, flooded) <= BoatHullScore(transform.position, boatYaw, waterY, flooded) + 0.0001f)
                boatYaw = next;
            else boatTurnRate = 0f;
        }
        private static readonly RaycastHit[] landHits = new RaycastHit[16];

        private Vector3 ResolvePermittedMoveInBoat(Vector3 curPos, Vector3 rawStep, RiverGameManager gm)
        {
            if (rawStep.sqrMagnitude < 0.000001f) return rawStep;
            float waterY = gm != null ? gm.currentWaterLevelY : 0f;
            bool flooded = gm != null && gm.IsBankOverflowing;
            float now = BoatHullScore(curPos, boatYaw, waterY, flooded) + 0.0001f;

            if (BoatHullScore(curPos + new Vector3(rawStep.x, 0f, rawStep.z), boatYaw, waterY, flooded) <= now) return rawStep;
            // Slide along the shore: keep whichever axis still floats.
            if (BoatHullScore(curPos + new Vector3(rawStep.x, 0f, 0f), boatYaw, waterY, flooded) <= now) return new Vector3(rawStep.x, 0f, 0f);
            if (BoatHullScore(curPos + new Vector3(0f, 0f, rawStep.z), boatYaw, waterY, flooded) <= now) return new Vector3(0f, 0f, rawStep.z);
            return Vector3.zero;
        }

        // How stuck a hull pose is: blocked outline points (banks, channel edge) weigh most, then how deep a hull-sized box
        // (from just under the waterline to 1.5 m above) sinks into anything solid: moored boats, pontoons, steps, piles.
        // Points alone let thin things slip between them; the box catches those. Lower is better; a move may not raise it.
        private static readonly Vector3 HullBox = new Vector3(1.15f, 1.55f, 3.6f);
        private static readonly Collider[] hullHits = new Collider[32];
        private BoxCollider hullProbe;

        private float BoatHullScore(Vector3 centre, float yaw, float waterY, bool flooded)
        {
            float score = BoatBlockedPoints(centre, yaw, waterY, flooded) * 100f;
            if (hullProbe == null)
            {
                var go = new GameObject("BoatHullProbe");
                go.hideFlags = HideFlags.HideAndDontSave;
                hullProbe = go.AddComponent<BoxCollider>();
                hullProbe.isTrigger = true;
                hullProbe.size = HullBox;
                // Only a shape for ComputePenetration (which ignores inactive colliders): an active trigger parked far below
                // the map on Ignore Raycast, so nothing touches or hits it.
                go.layer = 2;
                go.transform.position = new Vector3(0f, -5000f, 0f);
            }
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 mid = new Vector3(centre.x, waterY - 0.08f + HullBox.y * 0.5f, centre.z);
            int n = Physics.OverlapBoxNonAlloc(mid, HullBox * 0.5f, hullHits, turn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = hullHits[i];
                if (c == null || (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) || c is CharacterController || c.transform.IsChildOf(transform)) continue;
                if (Physics.ComputePenetration(hullProbe, mid, turn, c, c.transform.position, c.transform.rotation, out _, out float depth))
                    score += depth;
            }
            return score;
        }

        private int BoatBlockedPoints(Vector3 centre, float yaw, float waterY, bool flooded)
        {
            int blocked = 0;
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            foreach (Vector2 h in HullPoints)
            {
                Vector3 p = centre + turn * new Vector3(h.x, 0f, h.y);
                if ((!flooded && !IsPointInBoatChannel(p)) || IsLandUnder(p, waterY)) blocked++;
            }
            return blocked;
        }

        private bool IsLandUnder(Vector3 p, float waterY)
        {
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, waterY + 40f, p.z), Vector3.down, landHits, 80f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = landHits[i].collider;
                if (c == null || (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) || c is CharacterController || c.transform.IsChildOf(transform)) continue;
                float y = landHits[i].point.y;
                if (y < waterY - 0.05f) continue; // under water: the boat floats over it
                if (y <= waterY + BoatClearance || c.name.Contains("Terrain")) return true; // a bridge deck high above is fine
            }
            return false;
        }

        // Reused by the per-frame dock and bridge probes so they allocate nothing.
        private static Collider[] probeHits = new Collider[128];

        private static int Probe(Vector3 from, Vector3 to, float radius)
        {
            int count;
            while ((count = Physics.OverlapCapsuleNonAlloc(from, to, radius, probeHits)) == probeHits.Length)
                probeHits = new Collider[count * 2];
            return count;
        }

        private static bool IsPointOnBridge(Vector3 pos)
        {
            if (pos.y < 1.8f) return false;
            int count = Probe(
                new Vector3(pos.x, pos.y - 3.0f, pos.z),
                new Vector3(pos.x, pos.y + 1.5f, pos.z),
                0.6f);
            Collider[] hits = probeHits;
            for (int i = 0; i < count; i++)
            {
                if (hits[i] != null && (HasHierarchyName(hits[i].transform, "Jembatan") || HasHierarchyName(hits[i].transform, "Bridge")))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsPointOnDermaga(Vector3 pos)
        {
            int count = Probe(
                new Vector3(pos.x, -2.0f, pos.z),
                new Vector3(pos.x, 5.0f, pos.z),
                0.45f);
            Collider[] hits = probeHits;
            for (int i = 0; i < count; i++)
            {
                if (hits[i] != null && HasHierarchyName(hits[i].transform, "Dermaga") && pos.y >= hits[i].bounds.max.y - 0.35f)
                {
                    return true;
                }
            }
            return false;
        }

        // Bounds of the whole dock: colliders under the topmost "Dermaga" ancestor of a piece.
        private static Bounds DermagaFootprint(Transform piece)
        {
            Transform top = piece;
            while (top.parent != null && top.parent.name.Contains("Dermaga")) top = top.parent;
            Collider[] cols = top.GetComponentsInChildren<Collider>();
            Bounds b = cols[0].bounds;
            for (int i = 1; i < cols.Length; i++) b.Encapsulate(cols[i].bounds);
            return b;
        }

        private static bool TryFindNearestDermaga(Vector3 pos, float range, out Collider bestCol, out Transform bestRoot)
        {
            bestCol = null;
            bestRoot = null;

            int count = Probe(
                new Vector3(pos.x, -2.5f, pos.z),
                new Vector3(pos.x, 6.0f, pos.z),
                range);
            Collider[] hits = probeHits;

            float bestDistSq = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider col = hits[i];
                if (col == null) continue;
                Transform match = FindHierarchyMatch(col.transform, "Dermaga");
                if (match == null) continue;

                Vector3 cp = SafeClosestPoint(col, new Vector3(pos.x, col.bounds.center.y, pos.z));
                float dx = cp.x - pos.x;
                float dz = cp.z - pos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestCol = col;
                    bestRoot = match;
                }
            }

            return bestCol != null;
        }

        private static Vector3 SafeClosestPoint(Collider col, Vector3 point)
        {
            if (col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex))
            {
                return col.ClosestPoint(point);
            }
            return col.bounds.ClosestPoint(point);
        }

        // ponytail: one sync per frame; instance is created lazily and hidden via SetActive, never destroyed.
        private void SyncBoatVisual()
        {
            if (boatVisual == null && isInBoat && boatVisualPrefab != null)
            {
                boatVisual = Instantiate(boatVisualPrefab, transform);
                foreach (Collider col in boatVisual.GetComponentsInChildren<Collider>(true)) Destroy(col);
                foreach (Rigidbody body in boatVisual.GetComponentsInChildren<Rigidbody>(true)) Destroy(body);
                // Player pivot sits boatRideHeight above water, so the hull lands at waterY + offset.
                boatVisual.transform.localPosition = new Vector3(0f, boatVisualYOffset - boatRideHeight, 0f);
                boatVisual.transform.localRotation = Quaternion.Euler(boatVisualEuler);
            }
            if (boatVisual != null && boatVisual.activeSelf != isInBoat) boatVisual.SetActive(isInBoat);
            if (!isInBoat) { boatYawSet = false; boatVel = Vector3.zero; boatTurnRate = 0f; boatLean = Vector2.zero; }
            else if (!boatYawSet) { boatYaw = transform.eulerAngles.y; boatYawSet = true; }
            // Wesley 7 Dec: the hull keeps its own heading, so looking around never swings the bow into the steps.
            if (boatVisual != null && isInBoat)
            {
                // Feel pack 9 Dec: the hull model (not the camera) leans into turns, lifts its bow with speed and rocks on the water.
                Quaternion heading = Quaternion.Euler(0f, boatYaw, 0f);
                float forwardSpeed = Vector3.Dot(heading * Vector3.forward, boatVel);
                Vector2 lean = new Vector2(-Mathf.Clamp(forwardSpeed * 0.3f, -3f, 3f), Mathf.Clamp(-boatTurnRate * 0.06f, -7f, 7f));
                boatLean = Approach(boatLean, lean, 4f, Time.deltaTime);
                float t = Time.time;
                float pitch = boatLean.x + Mathf.Sin(t * 0.9f + 1f) * 0.8f, roll = boatLean.y + Mathf.Sin(t * 1.3f) * 1.2f;
                boatVisual.transform.rotation = heading * Quaternion.Euler(pitch, 0f, roll) * Quaternion.Euler(boatVisualEuler);
                boatVisual.transform.localPosition = new Vector3(0f, boatVisualYOffset - boatRideHeight + Mathf.Sin(t * 1.7f) * 0.04f, 0f);
            }
        }

        private void TeleportPlayer(Vector3 worldPos)
        {
            climbOutAssistTimer = 0f;
            ResetJumpAndRide();
            if (controller != null) controller.enabled = false;
            transform.position = worldPos;
            if (controller != null) controller.enabled = true;
        }

        private void TryScoop()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || Time.time < nextScoopTime) return;
            if (KaliRiverSweeper.Rigging.KaliCat.HandsBusy)   // JC 10 Dec: both hands hold the cat (11 Dec: or the dog, a chicken)
            {
                if (KaliRiverSweeper.Rigging.KaliCat.TryThrowHeld()) nextScoopTime = Time.time + 0.6f;   // JC 11 Dec: left click throws it
                return;
            }

            ToolDefinition tool = gm.EquippedTool;
            nextScoopTime = Time.time + (isAboardExcavator ? RiverGameManager.ExcavatorScoopCooldown : tool.Cooldown);
            if (toolAnimator != null && toolAnimator.runtimeAnimatorController != null)
            {
                // README: Ganco (hooks, sickle, saw) uses GancoHookSwing; Serok and Capit use SerokanScoop.
                bool hook = tool.Role == ToolRole.Ganco;
                toolAnimator.SetTrigger(hook ? HookTriggerId : ScoopTriggerId);
            }
            else
            {
                toolSwingTimer = 1f; // fallback: procedural rock when no arms rig is wired
            }

            // A swing at anyone in reach (also kids in the water, from the bank or the boat) gets a stagger and a
            // complaint ("Aku bukan sampah!"); the scoop still happens.
            Transform hitFrom = cam != null ? cam.transform : transform;
            if (!KaliRiverSweeper.Core.KaliNpcInteractable.TryHitNearest(hitFrom, isAboardExcavator) && !isAboardExcavator)
                KaliRiverSweeper.Rigging.KaliAnimal.TryHitNearest(hitFrom);   // JC 11 Dec: the animals startle and run off
            if (isAboardExcavator) KaliRiverSweeper.Rigging.KaliAnimal.SquashUnderBucket(hitFrom);   // JC 11 Dec: animals go flat too

            Vector3 aim = AimPointOnWater(gm, gm.ScoopReach(isInBoat));
            if (gm.GrabFromRiver(aim, gm.ScoopRadius, transform.position, isInBoat) > 0) gm.NotifyWaterSplash(aim);
        }

        // Camera ray hit on the water plane, clamped to tool reach. Looking at the sky aims at reach ahead.
        private Vector3 AimPointOnWater(RiverGameManager gm, float reach)
        {
            Vector3 origin = cam != null ? cam.transform.position : transform.position + Vector3.up * 0.7f;
            Vector3 forward = cam != null ? cam.transform.forward : transform.forward;
            float waterY = gm.currentWaterLevelY;
            Vector3 flat = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-6f) flat = transform.forward; // ponytail: looking straight up or down
            float t = forward.y < -0.001f ? (waterY - origin.y) / forward.y : -1f;
            Vector3 aim = t > 0f ? origin + forward * t : transform.position + flat.normalized * reach;
            Vector3 offset = aim - transform.position;
            offset.y = 0f;
            if (offset.magnitude > reach) offset = offset.normalized * reach;
            return new Vector3(transform.position.x + offset.x, waterY, transform.position.z + offset.z);
        }

        private void OnEquippedToolChanged(ToolDefinition tool)
        {
            if (tool == null || tool.Index == lastEquippedVisualIndex) return;
            lastEquippedVisualIndex = tool.Index;

            if (activeToolVisual != null)
            {
                Destroy(activeToolVisual);
                activeToolVisual = null;
            }

            if (toolSocket == null) return;

            GameObject prefab = null;
            int arrIdx = tool.Index - 1;
            if (toolPrefabs != null && arrIdx >= 0 && arrIdx < toolPrefabs.Length)
            {
                prefab = toolPrefabs[arrIdx];
            }
#if UNITY_EDITOR
            if (prefab == null)
            {
                string prefabPath = $"Assets/_Project/Props/Tools/Prefabs/{tool.PrefabName}.prefab";
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            }
#endif
            if (prefab != null)
            {
                activeToolVisual = Instantiate(prefab, toolSocket);
                activeToolVisual.transform.localPosition = Vector3.zero;
                // JC 7 Dec: +Z tools also turn -90 deg round their handle: the palm-out grip turned the hand round the
                // shaft, this keeps every tool facing as before (tool_swing.TOOL_ROLL).
                activeToolVisual.transform.localRotation = tool.HeadDir == "-Z"
                    ? Quaternion.Euler(-18f, -8f, 0f)
                    : Quaternion.Euler(65f, -8f, 0f) * Quaternion.Euler(0f, -90f, 0f);

                // Ensure equipped PF_Tool_* BoxCollider never collides with player CharacterController or raycasts
                foreach (Collider col in activeToolVisual.GetComponentsInChildren<Collider>(true))
                {
                    col.isTrigger = true;
                    col.enabled = false;
                }
            }

            // README step 3: buckets (-Z) and tools too short to reach the left fist have no shaft to hold.
            bool shortTool = activeToolVisual != null && !ReachesShaft(activeToolVisual.transform);
            SetLeftArmHidden(tool.HeadDir == "-Z" || shortTool);

            // Spoon-sized tools are modelled around the grip and vanish inside the fist: enlarge and slide them out.
            if (shortTool && tool.HeadDir != "-Z")
            {
                Transform held = activeToolVisual.transform;
                held.localScale *= ShortToolScale;
                held.localPosition = held.localRotation * new Vector3(0f, ShortToolLift, 0f);
            }
        }

        // Equip-time only (no per-frame Find). Sibling L_Arm of ToolHolder and its L_Hand; no-op without the arms rig.
        private void SetLeftArmHidden(bool hidden)
        {
            hideLeftArm = hidden;
            Vector3 scale = hidden ? Vector3.zero : Vector3.one;
            leftArmBone = toolSocket.parent != null ? toolSocket.parent.Find("L_Arm") : null;
            leftHandBone = toolSocket.Find("L_Hand");
            if (leftArmBone != null) leftArmBone.localScale = scale;
            if (leftHandBone != null) leftHandBone.localScale = scale;
        }

        // The arms Animator keys scale on these bones, so re-zero them after animation while hidden.
        private void LateUpdate()
        {
            if (!hideLeftArm) return;
            if (leftArmBone != null) leftArmBone.localScale = Vector3.zero;
            if (leftHandBone != null) leftHandBone.localScale = Vector3.zero;
        }

        private const float ShortToolScale = 1.5f, ShortToolLift = 0.055f; // JC 7 Dec: handle runs through the fist, not pinched at its end
        public const float ShaftReachM = 0.30f; // lowered from 0.40: the left fist now rests 0.18 m up the shaft (player_arms.py LEFT_ON_SHAFT, slides 0.16-0.60 m), not 0.42 m. Short tools top out at 0.224 m, poles start at 1.135 m, so 0.30 keeps #1-#4 one-handed and all poles two-handed

        // ponytail: mesh AABB corners in the tool root's local space; the shaft runs along local +Y (measured in Unity).
        public static bool ReachesShaft(Transform tool)
        {
            float maxY = float.NegativeInfinity;
            foreach (MeshFilter mf in tool.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    float y = tool.InverseTransformPoint(mf.transform.TransformPoint(corner)).y;
                    if (y > maxY) maxY = y;
                }
            }
            return maxY >= ShaftReachM;
        }

        private static bool HasHierarchyName(Transform t, string token) => FindHierarchyMatch(t, token) != null;

        private static Transform FindHierarchyMatch(Transform t, string token)
        {
            while (t != null)
            {
                // Drop-off kiosks such as "DropOffB3_DermagaTengah" are named after the dock they stand beside: never a dock.
                if (t.name.Contains(token) && !(token == "Dermaga" && t.name.StartsWith("DropOff", StringComparison.Ordinal))) return t;
                t = t.parent;
            }
            return null;
        }

        private void RefreshAimTarget()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null) return;

            Vector3 aim = AimPointOnWater(gm, gm.ScoopReach(isInBoat));
            AimPoint = aim;

            bool hasTarget = gm.TryGetScoopTarget(aim, gm.ScoopRadius, transform.position, isInBoat, out WasteClass targetClass);
            AimHint = !hasTarget ? gm.GetScoopHazardHint(aim, gm.ScoopRadius, transform.position, isInBoat) ?? string.Empty
                : !isAboardExcavator && targetClass == WasteClass.Normal && gm.EquippedTool.Role != ToolRole.Serok
                    ? "Sampah biasa: 1 per serok — SEROK [1] lebih cepat" : string.Empty;
        }

        private enum KeyAction { E, Q, F, R, T, X, Space, Digit1, Digit2, Digit3, BracketLeft, BracketRight, Escape, U, G, F9 }

        private static Vector2 GetMoveAxis()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                float x = (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed ? 1f : 0f)
                        - (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed ? 1f : 0f);
                float y = (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed ? 1f : 0f)
                        - (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed ? 1f : 0f);
                return new Vector2(x, y);
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#else
            return Vector2.zero;
#endif
        }

        private static Vector2 GetLookDelta()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                return Mouse.current.delta.ReadValue() * 0.08f;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#else
            return Vector2.zero;
#endif
        }

        private static float GetScrollDelta()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                return Mouse.current.scroll.ReadValue().y;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetAxis("Mouse ScrollWheel");
#else
            return 0f;
#endif
        }

        private static bool WasLeftMousePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(0)) return true;
#endif
            return false;
        }

        private static bool IsLeftMouseHeld()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButton(0)) return true;
#endif
            return false;
        }

        private static bool WasRightMousePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(1)) return true;
#endif
            return false;
        }

        private static bool IsRightMouseHeld()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.rightButton.isPressed) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButton(1)) return true;
#endif
            return false;
        }

        private static bool IsShiftHeld()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) return true;
#endif
            return false;
        }

        private static bool IsKeyHeld(KeyAction action)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                bool held = action switch
                {
                    KeyAction.E => Keyboard.current.eKey.isPressed,
                    KeyAction.Q => Keyboard.current.qKey.isPressed,
                    _ => false
                };
                if (held) return true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            KeyCode kc = action switch
            {
                KeyAction.E => KeyCode.E,
                KeyAction.Q => KeyCode.Q,
                _ => KeyCode.None
            };
            if (kc != KeyCode.None && Input.GetKey(kc)) return true;
#endif
            return false;
        }

        private static bool WasKeyPressed(KeyAction action)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                bool hit = action switch
                {
                    KeyAction.E => Keyboard.current.eKey.wasPressedThisFrame,
                    KeyAction.Q => Keyboard.current.qKey.wasPressedThisFrame,
                    KeyAction.F => Keyboard.current.fKey.wasPressedThisFrame,
                    KeyAction.R => Keyboard.current.rKey.wasPressedThisFrame,
                    KeyAction.G => Keyboard.current.gKey.wasPressedThisFrame,
                    KeyAction.T => Keyboard.current.tKey.wasPressedThisFrame,
                    KeyAction.X => Keyboard.current.xKey.wasPressedThisFrame,
                    KeyAction.Space => Keyboard.current.spaceKey.wasPressedThisFrame,
                    KeyAction.Digit1 => Keyboard.current.digit1Key.wasPressedThisFrame,
                    KeyAction.Digit2 => Keyboard.current.digit2Key.wasPressedThisFrame,
                    KeyAction.Digit3 => Keyboard.current.digit3Key.wasPressedThisFrame,
                    KeyAction.BracketLeft => Keyboard.current.leftBracketKey.wasPressedThisFrame,
                    KeyAction.BracketRight => Keyboard.current.rightBracketKey.wasPressedThisFrame,
                    KeyAction.Escape => Keyboard.current.escapeKey.wasPressedThisFrame,
                    KeyAction.U => Keyboard.current.uKey.wasPressedThisFrame,
                    KeyAction.F9 => Keyboard.current.f9Key.wasPressedThisFrame,
                    _ => false
                };
                if (hit) return true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            KeyCode kc = action switch
            {
                KeyAction.E => KeyCode.E,
                KeyAction.Q => KeyCode.Q,
                KeyAction.F => KeyCode.F,
                KeyAction.R => KeyCode.R,
                KeyAction.G => KeyCode.G,
                KeyAction.T => KeyCode.T,
                KeyAction.X => KeyCode.X,
                KeyAction.Space => KeyCode.Space,
                KeyAction.Digit1 => KeyCode.Alpha1,
                KeyAction.Digit2 => KeyCode.Alpha2,
                KeyAction.Digit3 => KeyCode.Alpha3,
                KeyAction.BracketLeft => KeyCode.LeftBracket,
                KeyAction.BracketRight => KeyCode.RightBracket,
                KeyAction.Escape => KeyCode.Escape,
                KeyAction.U => KeyCode.U,
                KeyAction.F9 => KeyCode.F9,
                _ => KeyCode.None
            };
            if (kc != KeyCode.None && Input.GetKeyDown(kc)) return true;
#endif
            return false;
        }
    }
}
