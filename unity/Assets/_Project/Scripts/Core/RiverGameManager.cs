using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KaliRiverSweeper.Core
{
    public enum UpgradeTier
    {
        Galah4m = 1,
        WoodenSampan = 2,
        TrashBoom = 3,
        AmphibiousExcavator = 4,
        Sack = 5,
        Gerobak = 6,
        TrukSampah = 7
    }

    // Spec I: Title -> Playing <-> Paused -> Ended. Gameplay Tick and player input run only in Playing.
    public enum KaliGameState
    {
        Title,
        Playing,
        Paused,
        Ended
    }

    public enum GameEnding
    {
        None,
        FloodFail,
        CompromisedOceanFlush,
        TrueSdgVictory,
        HealthFail,
        PartialSurvival // unreachable since the monsoon rework (storms repeat, nothing ends on a timer); kept for UI code
    }

    public readonly struct StationAuditReceipt
    {
        public readonly DiscardStationType Station;
        public readonly bool IsPass;
        public readonly string Summary;
        public readonly int RupiahDelta;
        public readonly int TrustDelta;

        public StationAuditReceipt(DiscardStationType station, bool isPass, string summary, int rupiahDelta, int trustDelta)
        {
            Station = station;
            IsPass = isPass;
            Summary = summary;
            RupiahDelta = rupiahDelta;
            TrustDelta = trustDelta;
        }
    }

    public readonly struct SdgScorecard
    {
        public readonly string Rank;
        public readonly bool Sdg63Pass;
        public readonly bool Sdg115Pass;
        public readonly bool Sdg141Pass;
        public readonly string Summary;

        public SdgScorecard(string rank, bool sdg63Pass, bool sdg115Pass, bool sdg141Pass, string summary)
        {
            Rank = rank;
            Sdg63Pass = sdg63Pass;
            Sdg115Pass = sdg115Pass;
            Sdg141Pass = sdg141Pass;
            Summary = summary;
        }
    }

    public partial class RiverGameManager : MonoBehaviour
    {
        public static RiverGameManager Instance { get; private set; }
        private static readonly int WaterClarityId = Shader.PropertyToID("_WaterClarity");

        [Header("Economy & 3-Class Cargo")]
        public int rupiah;
        public int cumulativeEarnings;
        public int cargoCount;
        public int normalCargo;
        public int medicalCargo;
        public int biohazardCargo;
        public int cargoCapacity = 40; // the cargo fields mirror the ACTIVE holder (SyncHolder)
        public int totalScooped;
        public int recycledKg;
        public int plastik, apd, logam; // recycled materials: Normal, Medical and Biohazard clean deliveries; spent by BuyTool
        public int flushedKg;
        public int medicalWasteSecured;
        public int biohazardWasteSecured;
        public int infectionIncidents;
        public int wrongDiscardCount;
        public int totalFinesPaid;
        public int unpaidFineDebt;
        public int pengepulHazardDumped;

        [Header("Player Health & Hazards")]
        public float playerHealth = 100f;
        public float maxPlayerHealth = 100f;
        // Not serialized: Main.unity still stores the old 10, which would override this.
        [System.NonSerialized] public float medicalPrickDamage = 4f;
        public float biohazardGraceSeconds = 30f;
        public float biohazardExposureTimer;
        private bool inBoat;
        // Set by KaliPlayerController. Switches to / from the sampan hold.
        public bool isPlayerInBoat
        {
            get => inBoat;
            set
            {
                if (inBoat == value) return;
                inBoat = value;
                SyncHolder();
                NotifyState();
            }
        }
        private bool aboardTruk;
        // Set by KaliPlayerController. Switches to / from the Truk Sampah hold.
        public bool isPlayerAboardTruk
        {
            get => aboardTruk;
            set
            {
                if (aboardTruk == value) return;
                aboardTruk = value;
                SyncHolder();
                NotifyState();
            }
        }
        private bool aboardExcavator;
        // Set by KaliPlayerController. Switches to / from the excavator hold.
        public bool isPlayerAboardExcavator
        {
            get => aboardExcavator;
            set
            {
                if (aboardExcavator == value) return;
                aboardExcavator = value;
                SyncHolder();
                NotifyState();
            }
        }
        private KaliStorage storage = new KaliStorage(); // loads of the holders that are not active
        public KaliStorage.Holder CargoHolder { get; private set; }

        [Header("Swim Stamina & Drowning")]
        public float swimStamina = 100f;
        public float maxSwimStamina = 100f;
        public float swimStaminaDrainPerSecond = 8f;
        public float swimSprintStaminaDrainPerSecond = 16f;
        public float swimTreadStaminaDrainPerSecond = 4f;
        public float swimStaminaRegenPerSecond = 18f;
        public float drowningDamagePerSecond = 14f;
        public bool isPlayerSwimming;
        public bool isPlayerMovingInWater;
        public bool isPlayerSprintingInWater;

        [Header("20-Tool Milestones (1..20)")]
        [Range(1, 20)] public int equippedToolIndex = 1;
        [Range(1, 20)] public int highestUnlockedToolIndex = 1;

        [Header("Linear River Water & Flood State")]
        public const float BaseWaterLevelY = 0f; // river level at run start (3000 bundles)
        // Water rises with the river fill (RecalculateWaterMetrics), plus storm rain.
        public const float MaxRainRiseY = 0.55f;
        public const float RainDecayPerSecond = 0.0275f; // 0.55 m drains to 0 in ~20 s after a storm
        public float rainRiseY;
        public float bankOverflowWaterY = 1.40f;
        public float sellLockWaterY = 1.85f;
        public float fatalFloodWaterY = 2.45f;
        // Phase 1: bundles live in KaliBundleField. Invariant: mountainHp / HpPerBundle == MountainStock + BundleField.Count.
        public const int MountainHpStart = 1000000, HpPerBundle = 20, RiverCapacity = 8000, RiverStartBundles = 3000, PourFloor = 3000;
        public const float PourPerSecond = 30f; // balance 2026-11-29: refill below the floor
        // Playtest 2026-11-29: the water rose faster than the player could get better tools. Above the floor the pour
        // now follows the scoop owned: gentle with the spoon, full pressure from a 120-lift Serok or the excavator.
        // The scales keep that pressure at 3.06/s (spoon) to 8.5/s (full) although the refill is faster.
        public const float PourStartScale = 0.102f, PourFullScale = 0.2833f;
        public const int PourFullLift = 120;

        public float PourAboveFloorScale
        {
            get
            {
                // Only the Serok (and the excavator) clear loose Normal waste in bulk; other roles take one at a time,
                // so owning them must not make the river rise faster.
                int serok = hotbar[(int)ToolRole.Serok];
                int lift = excavatorUnlocked ? PourFullLift : serok > 0 ? ToolCatalog.GetTool(serok).BatchCount : 1;
                float progress = Mathf.Clamp01(Mathf.Log(lift) / Mathf.Log(PourFullLift));
                return Mathf.Lerp(PourStartScale, PourFullScale, progress);
            }
        }
        public int mountainHp = MountainHpStart;
        public int stockNormal, stockMedical, stockBiohazard; // trash still inside the mountain
        public int MountainStock => stockNormal + stockMedical + stockBiohazard;
        public float currentWaterLevelY;
        [Range(0f, 1f)] public float waterClarity = 0.12f;
        [Range(0f, 1f)] public float floodPressure = 0.18f;
        [Range(0f, 1f)] public float gunungSampahHealth = 1f;
        [Range(0, 100)] public int communityTrust = 40;
        public bool isMonsoonStorm;

        [Header("Monsoon Storms (repeat forever)")]
        public float monsoonFirstStormDelay = 180f; // play seconds before the first storm starts
        public float monsoonStormDuration = 45f;
        public float monsoonStormPeriod = 300f;     // start to start (calm gap = period - duration)
        public int stormsSurvived;
        public float monsoonCountdownRemaining = 180f; // calm: seconds to next storm; storm: seconds left in storm

        [Header("Unlocks, Vessels & Choices")]
        public bool galahUnlocked;
        public bool sackOwned;
        public bool gerobakOwned;
        public bool sampanUnlocked;
        public bool trashBoomActive;
        public bool excavatorUnlocked;
        public bool trukOwned;
        public bool kampungBinsInstalled;
        public GameEnding activeEnding = GameEnding.None;
        public string lastStatusMessage = "Kumpulkan sampah dari sungai & jual ke stasiun yang tepat.";
        public string LastEndingDiagnosis { get; private set; } = string.Empty;

        public int TotalTrashInRiver => BundleField != null ? BundleField.Count : 0;
        public bool IsBankOverflowing => currentWaterLevelY >= bankOverflowWaterY;
        public bool IsSellLocked => currentWaterLevelY >= sellLockWaterY;
        public bool IsBiohazardDotActive => biohazardCargo > 0 && biohazardExposureTimer >= biohazardGraceSeconds;
        public float BiohazardGraceRemaining => biohazardCargo > 0 ? Mathf.Max(0f, biohazardGraceSeconds - biohazardExposureTimer) : biohazardGraceSeconds;
        public float SwimStaminaNormalized => SwimStaminaMax > 0f ? Mathf.Clamp01(swimStamina / SwimStaminaMax) : 0f;
        public bool IsSwimming => isPlayerSwimming;
        public bool IsDrowning => isPlayerSwimming && swimStamina <= 0f && activeEnding == GameEnding.None;
        public ToolDefinition EquippedTool => ToolCatalog.GetTool(equippedToolIndex);
        // Siaga follows real water metres: 1 = at the sell lock, 2 = over the bank, 3 = above 0.70 m, 4 = calm.
        public int SiagaLevel => currentWaterLevelY >= sellLockWaterY ? 1 : currentWaterLevelY >= bankOverflowWaterY ? 2 : currentWaterLevelY >= 0.70f ? 3 : 4;
        public bool IsTrustAuditPenaltyActive => isTrustAuditPenaltyActive;
        public bool IsTrustTrustedBonusActive => communityTrust >= 70;

        // Backwards-compatible events for Niki's UI & VFX
        public event Action OnStateChanged;
        public event Action<bool> OnWeatherChanged;
        public event Action<Vector3> OnWaterSplash;
        public event Action<Vector3> OnGunungTierBreached;
        public event Action OnMedicalPrick;
        public event Action<int> OnCargoDumped;                          // bundles dumped with Q
        public event Action<string> OnPurchase;                          // tool, upgrade or es teh name
        public event Action<WasteClass, int, Vector3> OnBundlesGrabbed;  // class, count, aim point
        public event Action<int, Vector3> OnCrewWorked;                  // bundles taken by Regu Warga, gate position
        public event Action<Vector3> OnCrewTake;                         // real bundle positions removed by Regu Warga
        public event Action OnRunReset;                                  // new run: quests and easter eggs restore themselves
        public event Action<GameEnding> OnEndingTriggered;

        // Extended events for 20-tool milestones & hazard/station feedback
        public event Action<ToolDefinition> OnToolUnlocked;
        public event Action<ToolDefinition> OnEquippedToolChanged;
        public event Action OnHotbarChanged;
        public event Action<string, bool> OnHazardOrAlert;
        public event Action<StationAuditReceipt> OnStationAuditReceipt;
        public event Action<WasteClass, int> OnWasteDeposited; // class and count leaving the cargo (station, Pengepul or drop box)
        public event Action<GameEnding, string> OnEndingWithDiagnosisTriggered;
        public event Action<string> OnObjectiveChanged;
        public event Action<KaliGameState> OnGameStateChanged;

        public KaliGameState State { get; private set; } = KaliGameState.Title;

        // Spec E: household plastic dominates (Normal 80 / Medical 14 / Biohazard 6), river spawns and barrier piles alike.
        public const float NormalWasteShare = 0.80f;
        public const float MedicalWasteShare = 0.14f;
        public static WasteClass RollWasteClass(float r01) =>
            r01 < NormalWasteShare ? WasteClass.Normal : (r01 < NormalWasteShare + MedicalWasteShare ? WasteClass.Medical : WasteClass.Biohazard);

        // Spec E: after the grace, 1.5 HP/s + 0.5 per extra drum, capped at 4 HP/s.
        public static float BiohazardDotPerSecond(int drums) => Mathf.Min(4f, 1.5f + 0.5f * Mathf.Max(0, drums - 1));

        // Spec F: first-run objective chain. Each step completes on a real event; the storm overrides.
        public static readonly string[] ObjectiveSteps =
        {
            "Ambil sampah di sungai — klik atau tahan kiri saat dekat (lihat tumpukan di depan)",
            "Bawa ke Bank Sampah — berdiri di depan loket, tekan [E]",
            "Sampah medis → Pos Medis, biohazard → Karantina (ikuti papan arah)",
            "Beli alat lebih baik di Kopdes [E] — pilih slot 1–3",
            "Badai datang! Serok sampah di Pintu Air agar air turun"
        };
        // ponytail: one static filler between "tool bought" and the storm, until Pak RT quests take over.
        public const string ObjectiveBeforeStorm = "Terus bersihkan sungai — jaga air tetap rendah sebelum badai berikutnya";
        public const float HazardObjectiveTimeoutSeconds = 90f;
        public string CurrentObjective { get; private set; } = ObjectiveSteps[0];
        private bool objPickup, objDeposit, objHazard, objTool;
        private float objHazardTimer;

        public const float BoomIntervalSeconds = 5f;
        public const int BoomPayoutRupiah = 1500;
        public const float StormWarningLeadSeconds = 30f;

        private float boomTimer;
        public float BoomSecondsLeft => Mathf.Max(0f, BoomIntervalSeconds - boomTimer); // Trash Boom machine countdown
        private bool stormWarned;
        private bool overflowAlerted;
        private bool stateDirty;
        private float notifyThrottleTimer;
        private bool isTrustAuditPenaltyActive;
        private float nextEmergencyTriageTime;
        private bool lowSwimStaminaWarned;
        private float drowningAlertCooldown;
        private bool lastDamageWasDrowning;
        // Hotbar: 4 carried tools (tool index per slot, 0 = empty). equippedToolIndex follows activeSlot.
        public const int HotbarSize = 3;
        public readonly int[] hotbar = { 1, 0, 0 };
        public int activeSlot;
        private const float NotifyIntervalSeconds = 0.10f; // ~10 Hz throttle for Update ticks
        private float pourAccumulator;
        private float visualFraction = 1f; // gunung visuals last pushed to the nodes

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            monsoonCountdownRemaining = monsoonFirstStormDelay;
            RecalculateWaterMetrics();
            SyncHolder();
            Shader.SetGlobalFloat(WaterClarityId, waterClarity);
            ApplyStateEffects();
        }

        private void Start()
        {
            ResetRiver();
        }

        public void SetState(KaliGameState next)
        {
            if (State == next) return;
            State = next;
            ApplyStateEffects();
            OnGameStateChanged?.Invoke(next);
            if (next == KaliGameState.Paused) SaveNow();
        }

        // Paused / Ended freeze time and free the cursor; Title keeps time running (fly-over) but Tick is gated.
        // The open Kopdes shop freezes time too (KaliPlayerController.OpenShop / CloseShop).
        private void ApplyStateEffects()
        {
            Time.timeScale = State == KaliGameState.Paused || State == KaliGameState.Ended ? 0f : 1f;
            if (!Application.isPlaying) return;
            bool free = State != KaliGameState.Playing;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        public void StartRun()
        {
            if (State != KaliGameState.Title) return;
            KaliSaveData save = Application.isPlaying ? KaliSave.Read() : null;
            if (save != null) ApplySave(save);
            SetState(KaliGameState.Playing);
            if (save != null) NotifyInfo($"Permainan dilanjutkan (tersimpan {save.savedAt}).");
            // Wesley 6 Dec: a fresh run (no save to continue) opens with the homecoming cutscene. It freezes time itself.
            else if (Application.isPlaying) OpeningCutscene?.Invoke();
        }

        public static Func<bool> OpeningCutscene;

        public void TogglePause()
        {
            if (State == KaliGameState.Playing) SetState(KaliGameState.Paused);
            else if (State == KaliGameState.Paused) SetState(KaliGameState.Playing);
        }

        public void ReturnToTitle()
        {
            SaveNow(); // before the reset, or the run is lost
            ResetRun();
            SetState(KaliGameState.Title);
            NotifyState();
        }

        private void OnDestroy()
        {
            if (Instance == this && Application.isPlaying) Time.timeScale = 1f;
        }

        [Header("Exhibition")]
        // Booth runs one long game: after this many seconds with no input the world holds still (no pour, storms,
        // drowning or damage) so a quiet booth never wakes up to a flood. 0 turns it off.
        public float idlePauseSeconds = 60f;
        private float idleTimer;
        public bool IsIdlePaused => idlePauseSeconds > 0f && idleTimer >= idlePauseSeconds;
        public bool InIdleScenery => IsIdlePaused && State == KaliGameState.Playing && activeEnding == GameEnding.None;

        private void Update()
        {
            bool wasIdle = IsIdlePaused;
            idleTimer = AnyPlayerInput() || Time.timeScale == 0f ? 0f : idleTimer + Time.unscaledDeltaTime; // frozen time (opening cutscene, pause menu) never counts as idle
            if (wasIdle && !IsIdlePaused && State == KaliGameState.Playing) RaiseAlert("Lanjut! / Resumed.", false); // KaliAttractScreen shows the pause
            if (IsIdlePaused) { if (State == KaliGameState.Playing && activeEnding == GameEnding.None) BundleField?.Step(Time.deltaTime, currentWaterLevelY, 1f); } // trash keeps drifting, nothing else ticks
            else Tick(Time.deltaTime);
            TickAutosave();
        }

        private void Tick(float dt)
        {
            if (State != KaliGameState.Playing || activeEnding != GameEnding.None) return;

            // 1. Monsoon storms repeat forever; they never end the run (only flood, health or flush do).
            // monsoonCountdownRemaining = seconds to the next storm while calm, seconds left while a storm runs.
            monsoonCountdownRemaining = Mathf.Max(0f, monsoonCountdownRemaining - dt);
            if (!stormWarned && !isMonsoonStorm && monsoonCountdownRemaining <= StormWarningLeadSeconds)
            {
                stormWarned = true;
                RaiseAlert("Awan monsun mendekat! Badai dalam 30 detik — serok sampah supaya air tidak naik.", true);
            }
            if (!isMonsoonStorm && monsoonCountdownRemaining <= 0f) StartStorm();
            if (isMonsoonStorm)
            {
                // Rain ramps 0 -> MaxRainRiseY over the storm.
                float progress = Mathf.Clamp01(1f - monsoonCountdownRemaining / monsoonStormDuration);
                rainRiseY = MaxRainRiseY * progress;
                RecalculateWaterMetrics();
                if (monsoonCountdownRemaining <= 0f) EndStorm();
            }
            else if (rainRiseY > 0f)
            {
                rainRiseY = Mathf.Max(0f, rainRiseY - RainDecayPerSecond * dt);
                RecalculateWaterMetrics();
            }
            // One alert per crossing of the bank; re-arms when the water falls back below it.
            if (IsBankOverflowing && !overflowAlerted)
            {
                overflowAlerted = true;
                RaiseAlert("Air meluap! Darah tidak pulih. Serok sampah supaya air turun.", true);
            }
            else if (!IsBankOverflowing) overflowAlerted = false;
            TickRiver(dt);
            MarkStateDirty();
            TickCrew(dt);
            if (activeEnding != GameEnding.None) return;

            if (objDeposit && !objHazard)
            {
                objHazardTimer += dt;
                if (objHazardTimer >= HazardObjectiveTimeoutSeconds) { objHazard = true; RefreshObjective(); }
            }

            // 2. Trash Boom passive income & water relief
            if (trashBoomActive)
            {
                boomTimer += dt;
                if (boomTimer >= BoomIntervalSeconds)
                {
                    boomTimer = 0f;
                    // Rupiah only: passive income must not count toward Kopdes tool milestones.
                    rupiah += BoomPayoutRupiah;
                    // Boom pulls up to 5 jammed Normal bundles at the gate; the mountain loses their HP.
                    Vector3 gate = GateCenter(currentWaterLevelY);
                    int boomed = BundleField != null ? BundleField.Grab(gate, 60f, WasteClass.Normal, 5, jammedOnly: true) : 0;
                    if (boomed > 0)
                    {
                        mountainHp -= boomed * HpPerBundle;
                        SyncMountain(gate);
                        if (activeEnding != GameEnding.None) return;
                    }
                    RecalculateWaterMetrics();
                    MarkStateDirty();
                }
            }

            // 3. Biohazard cargo Damage Over Time (DoT) & passive safe recovery
            if (biohazardCargo > 0)
            {
                // Aboard too: biohazardCargo is then the sampan hold's load (the foot holder's when no sampan is owned).
                biohazardExposureTimer += dt;
                if (biohazardExposureTimer >= biohazardGraceSeconds)
                {
                    ApplyPlayerDamage(BiohazardDotPerSecond(biohazardCargo) * dt, notifyImmediate: false);
                    if (activeEnding != GameEnding.None) return;
                }
                MarkStateDirty();
            }
            else
            {
                if (biohazardExposureTimer > 0f)
                {
                    biohazardExposureTimer = Mathf.Max(0f, biohazardExposureTimer - 3f * dt);
                    MarkStateDirty();
                }
                if (!IsBankOverflowing && !isPlayerSwimming && !IsDrowning && playerHealth < maxPlayerHealth)
                {
                    playerHealth = Mathf.Min(maxPlayerHealth, playerHealth + 0.8f * dt);
                    MarkStateDirty();
                }
            }

            if (swimStamina > SwimStaminaMax) swimStamina = SwimStaminaMax; // Extra Joss ceiling fading out
            // 3b. Surface swimming stamina & drowning damage
            if (drowningAlertCooldown > 0f) drowningAlertCooldown = Mathf.Max(0f, drowningAlertCooldown - dt);
            if (isPlayerSwimming)
            {
                float drainRate = isPlayerSprintingInWater
                    ? swimSprintStaminaDrainPerSecond
                    : (isPlayerMovingInWater ? swimStaminaDrainPerSecond : swimTreadStaminaDrainPerSecond);
                if (swimStamina > 0f)
                {
                    swimStamina = Mathf.Max(0f, swimStamina - drainRate * dt);
                    if (!lowSwimStaminaWarned && SwimStaminaNormalized <= 0.25f && swimStamina > 0f)
                    {
                        lowSwimStaminaWarned = true;
                        RaiseAlert("Stamina renang menipis! Segera naik ke darat atau Dermaga.", true);
                    }
                    if (swimStamina <= 0f)
                    {
                        drowningAlertCooldown = 2.5f;
                        RaiseAlert("Stamina renang habis — TENGGELAM! Segera ke tepi sungai atau Dermaga!", true);
                    }
                    MarkStateDirty();
                }
                else
                {
                    if (drowningAlertCooldown <= 0f)
                    {
                        drowningAlertCooldown = 2.5f;
                        RaiseAlert("TENGGELAM! Naik ke darat/Dermaga sebelum kehabisan HP!", true);
                    }
                    ApplyDamageCore(drowningDamagePerSecond * dt, notifyImmediate: false, fromDrowning: true);
                    if (activeEnding != GameEnding.None) return;
                }
            }
            else if (swimStamina < SwimStaminaMax)
            {
                swimStamina = Mathf.Min(SwimStaminaMax, swimStamina + swimStaminaRegenPerSecond * dt);
                if (SwimStaminaNormalized >= 0.35f) lowSwimStaminaWarned = false;
                MarkStateDirty();
            }

            // 4. Fatal Flood drowning check
            if (currentWaterLevelY >= fatalFloodWaterY)
            {
                RaiseAlert("Tanggul jebol! Air melampaui batas fatal — desa tenggelam!", true);
                TriggerEnding(GameEnding.FloodFail);
                return;
            }

            // 5. Throttled state broadcast (~10 Hz)
            if (stateDirty)
            {
                notifyThrottleTimer += dt;
                if (notifyThrottleTimer >= NotifyIntervalSeconds)
                {
                    NotifyState();
                }
            }
        }

        private static bool AnyPlayerInput()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            Mouse m = Mouse.current;
            if ((k != null && k.anyKey.isPressed) || (m != null && (m.leftButton.isPressed || m.rightButton.isPressed
                || m.delta.ReadValue().sqrMagnitude > 0.01f || m.scroll.ReadValue().sqrMagnitude > 0.01f))) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.anyKey || Mathf.Abs(Input.GetAxisRaw("Mouse X")) + Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > 0.01f) return true;
#endif
            return false;
        }

        // Exhibition key: skip to the last 5% of the Gunung with all of it already in the river (mountain stock 0),
        // so clearing the river wins. Keeps the invariant mountainHp / HpPerBundle == MountainStock + BundleField.Count.
        public const float EndgameFraction = 0.05f;
        public void JumpToEndgame()
        {
            KaliBundleField field = BundleField;
            if (field == null || activeEnding != GameEnding.None) return;
            int total = Mathf.RoundToInt(MountainHpStart * EndgameFraction / HpPerBundle); // 2,500 bundles
            if (mountainHp <= total * HpPerBundle) return; // already in the last 5%
            int medical = Mathf.RoundToInt(total * 0.14f), biohazard = Mathf.RoundToInt(total * 0.06f);
            field.Clear();
            field.SeedRiver(total - medical - biohazard, medical, biohazard);
            stockNormal = stockMedical = stockBiohazard = 0;
            pourAccumulator = 0f;
            mountainHp = total * HpPerBundle;
            SyncMountain(GateCenter(currentWaterLevelY));
            RecalculateWaterMetrics();
            RaiseAlert("Gunung Sampah tinggal 5%! Bersihkan sungai untuk menang. / Last 5%: clear the river to win.", false);
            MarkStateDirty();
            NotifyState();
        }

        private static KaliBundleField BundleField =>
            KaliBundleField.Instance != null ? KaliBundleField.Instance : FindObjectOfType<KaliBundleField>();

        // Reset to the start river: full mountain, 3000 bundles seeded from stock. Safe with no field present.
        public void ResetRiver()
        {
            KaliBundleField field = BundleField;
            if (field == null) return;
            field.Clear();
            mountainHp = MountainHpStart;
            // MountainHpStart / HpPerBundle = 50,000 bundles, mixed 80 / 14 / 6.
            stockNormal = 40000;
            stockMedical = 7000;
            stockBiohazard = 3000;
            field.SeedRiver(2400, 420, 180);
            stockNormal -= 2400;
            stockMedical -= 420;
            stockBiohazard -= 180;
            pourAccumulator = 0f;
            RestoreAllGunungNodes();
            visualFraction = 1f;
            gunungSampahHealth = 1f;
            RecalculateWaterMetrics();
        }

        // Pour from mountain stock while stock lasts: base rate below the floor, slower above it as the mountain empties; then drift + jam.
        private void TickRiver(float dt)
        {
            KaliBundleField field = BundleField;
            if (field == null) return;
            if (MountainStock > 0)
            {
                float hpFraction = mountainHp / (float)MountainHpStart;
                float rate = field.Count < PourFloor ? PourPerSecond : PourPerSecond * PourAboveFloorScale * (0.5f + 0.5f * hpFraction);
                if (kampungBinsInstalled) rate *= 0.8f;
                pourAccumulator += rate * dt;
                int due = Mathf.FloorToInt(pourAccumulator);
                pourAccumulator -= due;
                int units = Mathf.Min(due, MountainStock);
                int pn = 0, pm = 0, pb = 0;
                for (int i = 0; i < units; i++)
                {
                    // Class picked in proportion to the remaining stock.
                    int r = UnityEngine.Random.Range(0, MountainStock);
                    if (r < stockNormal) { stockNormal--; pn++; }
                    else if (r < stockNormal + stockMedical) { stockMedical--; pm++; }
                    else { stockBiohazard--; pb++; }
                }
                if (pn > 0) field.Pour(WasteClass.Normal, pn);
                if (pm > 0) field.Pour(WasteClass.Medical, pm);
                if (pb > 0) field.Pour(WasteClass.Biohazard, pb);
            }
            field.Step(dt, currentWaterLevelY, isMonsoonStorm ? 1.5f : 1f);
            RecalculateWaterMetrics();
        }

        // Cab scoop: the machine's boom reaches 12 m and its bucket sweeps radius 6, one swing every 0.8 s.
        public const float ExcavatorScoopReach = 12f, ExcavatorScoopRadius = 6f, ExcavatorScoopCooldown = 0.8f;
        public const int ExcavatorScoopMinLift = 300; // a swing takes max(this, the equipped tool's lift)

        public float ScoopReach(bool inBoat) => aboardExcavator ? ExcavatorScoopReach
            : EquippedTool.Reach + (excavatorUnlocked && inBoat ? 3.5f : 0f);

        // A bigger lift sweeps a wider patch so one click can actually fill it. Aim preview and grab share it.
        public static float ScoopRadiusFor(int lift) => Mathf.Clamp(1.5f + Mathf.Sqrt(lift) * 0.25f, 2f, 5f);
        public float ScoopRadius => aboardExcavator ? ExcavatorScoopRadius : ScoopRadiusFor(EquippedTool.BatchCount);

        public bool TryGetScoopTarget(Vector3 aimPoint, float radius, Vector3 player, bool inBoat,
            out WasteClass wc)
        {
            return TryGetScoopTarget(BundleField, aimPoint, radius, player, ScoopReach(inBoat), out wc);
        }

        // Serok takes Normal (loose or jammed at the gate); Capit Medical; Ganco Biohazard.
        // A role with no match in reach falls back to at most one Normal.
        private bool TryGetScoopTarget(KaliBundleField field, Vector3 aimPoint, float radius, Vector3 player, float reach,
            out WasteClass wc)
        {
            ToolRole role = EquippedTool.Role;
            wc = role == ToolRole.Capit ? WasteClass.Medical : role == ToolRole.Ganco ? WasteClass.Biohazard : WasteClass.Normal;
            if (field == null || activeEnding != GameEnding.None) return false;
            if (aboardExcavator) // the cab takes every class, so the preview shows any of them in reach
            {
                for (int i = (int)WasteClass.Normal; i <= (int)WasteClass.Biohazard; i++)
                {
                    wc = (WasteClass)i;
                    if (field.TryFindNearest(aimPoint, out _, out _, wc, radius, false, player, reach)) return true;
                }
                return false;
            }
            if (field.TryFindNearest(aimPoint, out _, out _, wc, radius, false, player, reach)) return true;
            if (role == ToolRole.Serok) return false;
            wc = WasteClass.Normal;
            return field.TryFindNearest(aimPoint, out _, out _, wc, radius, false, player, reach);
        }

        public int GrabFromRiver(Vector3 aimPoint, float radius, Vector3 player, bool inBoat = false)
        {
            KaliBundleField field = BundleField;
            if (activeEnding != GameEnding.None || field == null) return 0;
            int space = cargoCapacity - cargoCount;
            if (space <= 0)
            {
                RaiseAlert("Kargo penuh! Buang ke stasiun atau tekan [Q] di daratan tinggi.", true);
                NotifyState();
                return 0;
            }

            if (aboardExcavator) return GrabFromExcavator(field, aimPoint, radius, player, space);

            float reach = ScoopReach(inBoat);
            if (!TryGetScoopTarget(field, aimPoint, radius, player, reach, out WasteClass wc))
            {
                RaiseRoleAlert(GetScoopHazardHint(aimPoint, radius, player, inBoat));
                return 0;
            }

            ToolDefinition tool = EquippedTool;
            bool fallback = wc == WasteClass.Normal && tool.Role != ToolRole.Serok;
            int cap = KaliStorage.GrabAmount(fallback ? 1 : tool.BatchCount, space, int.MaxValue); // field.Grab limits to what is in reach
            int taken = field.Grab(aimPoint, radius, wc, cap, false, player, reach);
            mountainHp -= taken * HpPerBundle;
            ApplyCargoGainAndMedicalCheck(wc, taken);
            SyncMountain(aimPoint);
            RecalculateWaterMetrics();
            NotifyState();
            if (taken > 0) OnBundlesGrabbed?.Invoke(wc, taken, aimPoint);
            return taken;
        }

        // From the cab: Normal first, then Medical, then Biohazard, no role gate. Up to max(300, lift), limited by the hold.
        // Same HP, achievements and splash as hand scooping; the needle prick is not rolled inside the cab.
        private int GrabFromExcavator(KaliBundleField field, Vector3 aimPoint, float radius, Vector3 player, int space)
        {
            int cap = KaliStorage.GrabAmount(Math.Max(ExcavatorScoopMinLift, EquippedTool.BatchCount), space, int.MaxValue);
            int total = 0;
            for (int i = (int)WasteClass.Normal; i <= (int)WasteClass.Biohazard && total < cap; i++)
            {
                WasteClass wc = (WasteClass)i;
                int taken = field.Grab(aimPoint, radius, wc, cap - total, false, player, ExcavatorScoopReach);
                if (taken <= 0) continue;
                total += taken;
                mountainHp -= taken * HpPerBundle;
                ApplyCargoGainAndMedicalCheck(wc, taken);
                OnBundlesGrabbed?.Invoke(wc, taken, aimPoint);
            }
            SyncMountain(aimPoint);
            RecalculateWaterMetrics();
            NotifyState();
            return total;
        }

        // Regu Warga: hired in order at Kopdes. Removes Normal bundles from the river while running (not in a storm,
        // trust at or above the level's minimum, upkeep paid). Player share pays money and plastik. Hiring also costs APD
        // (consumed on hire); upkeep stays money only.
        public readonly struct CrewLevelDef
        {
            public readonly string Name;
            public readonly int Price, Upkeep, Apd, MinTrust;
            public readonly float BundlesPerSecond, PlayerShare;

            public CrewLevelDef(string name, int price, int upkeep, int apd, int minTrust, float bundlesPerSecond, float playerShare)
            {
                Name = name;
                Price = price;
                Upkeep = upkeep;
                Apd = apd;
                MinTrust = minTrust;
                BundlesPerSecond = bundlesPerSecond;
                PlayerShare = playerShare;
            }
        }

        public static readonly CrewLevelDef[] CrewLevels =
        {
            new CrewLevelDef("Ronda Kali", 150000, 20000, 0, 40, 1f, 0f),
            new CrewLevelDef("Gotong Royong", 750000, 50000, 200, 60, 3f, 0.30f),
            new CrewLevelDef("Armada Warga", 2500000, 150000, 600, 75, 6f, 0.50f)
        };

        public const float CrewUpkeepSeconds = 300f;
        public int crewLevel; // 0 = no crew; 1..3 = levels hired
        private float crewUpkeepTimer, crewWorkTimer, crewBundleCarry, crewMoneyCarry, crewPlasticCarry;
        private bool crewUpkeepUnpaid;
        private string crewBlockAlert = string.Empty; // "trust" or "upkeep" while alerted; empty when running
        private readonly Vector3[] crewTakeScratch = new Vector3[3];

        public bool CrewTrustOk => crewLevel > 0 && communityTrust >= CrewLevels[crewLevel - 1].MinTrust;
        public bool CrewActive => crewLevel > 0 && !isMonsoonStorm && CrewTrustOk && !crewUpkeepUnpaid
            && State == KaliGameState.Playing && activeEnding == GameEnding.None;

        /// <summary>Shown on the HUD as "Regu Lv N: ..." : "aktif" or "berhenti (alasan)".</summary>
        public string CrewStatusLabel
        {
            get
            {
                if (crewLevel <= 0) return string.Empty;
                if (crewUpkeepUnpaid) return "berhenti (upkeep belum dibayar)";
                if (!CrewTrustOk) return "berhenti (trust di bawah " + CrewLevels[crewLevel - 1].MinTrust + ")";
                if (isMonsoonStorm) return "berhenti (badai)";
                return "aktif";
            }
        }

        public bool BuyCrew()
        {
            if (crewLevel >= CrewLevels.Length)
            {
                RaiseAlert("Regu Warga sudah penuh (Lv 3).", false);
                return false;
            }
            CrewLevelDef next = CrewLevels[crewLevel];
            if (rupiah < next.Price)
            {
                RaiseAlert($"Regu Warga {next.Name} butuh {Rp(next.Price)} (punya {Rp(rupiah)}).", true);
                return false;
            }
            if (communityTrust < next.MinTrust)
            {
                RaiseAlert($"Regu Warga {next.Name} butuh kepercayaan warga {next.MinTrust} (sekarang {communityTrust}).", true);
                return false;
            }
            if (apd < next.Apd)
            {
                RaiseAlert($"APD kurang {next.Apd - apd} untuk merekrut {next.Name}. APD dapat dari jatah Pos Medis.", true);
                return false;
            }
            rupiah -= next.Price;
            apd -= next.Apd;
            crewLevel++;
            crewUpkeepTimer = 0f; // a hire starts a fresh upkeep period and clears an unpaid stop
            crewUpkeepUnpaid = false;
            crewBlockAlert = string.Empty;
            RaiseAlert($"Regu Warga Lv {crewLevel} {next.Name} direkrut! Upkeep {Rp(next.Upkeep)} tiap 5 menit main.", false);
            NotifyState();
            OnPurchase?.Invoke(next.Name);
            return true;
        }

        private static int TakeWhole(ref float carry, float add)
        {
            carry += add;
            int whole = Mathf.FloorToInt(carry);
            carry -= whole;
            return whole;
        }

        private void TickCrew(float dt)
        {
            if (crewLevel <= 0) return;
            CrewLevelDef def = CrewLevels[crewLevel - 1];
            if (crewUpkeepUnpaid && rupiah >= def.Upkeep && !isMonsoonStorm && communityTrust >= def.MinTrust)
            {
                // The period that came due while unpaid is settled now; the crew resumes by itself.
                rupiah -= def.Upkeep;
                crewUpkeepTimer -= CrewUpkeepSeconds;
                crewUpkeepUnpaid = false;
            }

            bool running = !isMonsoonStorm && communityTrust >= def.MinTrust && !crewUpkeepUnpaid;
            if (running)
            {
                crewUpkeepTimer += dt;
                if (crewUpkeepTimer >= CrewUpkeepSeconds)
                {
                    if (rupiah >= def.Upkeep)
                    {
                        rupiah -= def.Upkeep;
                        crewUpkeepTimer -= CrewUpkeepSeconds;
                    }
                    else
                    {
                        crewUpkeepUnpaid = true;
                        running = false;
                    }
                }
            }

            // One alert per change of trust or upkeep block. Storms are left out: they already warn the player.
            string block = communityTrust < def.MinTrust ? "trust" : crewUpkeepUnpaid ? "upkeep" : string.Empty;
            // "back at work" waits for the storm to pass: until then the block state is kept, so it is said later.
            if (block != crewBlockAlert && (block.Length > 0 || !isMonsoonStorm))
            {
                crewBlockAlert = block;
                if (block == "trust") RaiseAlert($"Regu Warga berhenti: kepercayaan warga di bawah {def.MinTrust}.", true);
                else if (block == "upkeep") RaiseAlert($"Regu Warga berhenti: upkeep {Rp(def.Upkeep)} belum terbayar. Regu lanjut sendiri kalau uang cukup.", true);
                else RaiseAlert("Regu Warga kembali bekerja.", false);
            }
            if (!running) return;

            crewBundleCarry += def.BundlesPerSecond * dt;
            crewWorkTimer += dt;
            if (crewWorkTimer < 1f) return; // whole bundles leave the river about once per second
            crewWorkTimer = 0f;
            int taken = RemoveForCrew(Mathf.FloorToInt(crewBundleCarry));
            crewBundleCarry -= Mathf.FloorToInt(crewBundleCarry);
            if (activeEnding != GameEnding.None) return; // the crew's last bundles can end the run
            if (taken <= 0) return;

            if (def.PlayerShare > 0f)
            {
                float perBundle = (float)KaliStorage.PayPerBundle(WasteClass.Normal, communityTrust, isTrustAuditPenaltyActive);
                int share = TakeWhole(ref crewMoneyCarry, def.PlayerShare * taken * perBundle);
                int debtPaid = Mathf.Min(unpaidFineDebt, share); // the fine debt comes first, as at the stations
                unpaidFineDebt -= debtPaid;
                totalFinesPaid += debtPaid;
                AddEarnings(share - debtPaid);
                plastik += TakeWhole(ref crewPlasticCarry, def.PlayerShare * taken);
            }
            MarkStateDirty();
        }

        // Same mountain HP rule as Trash Boom: jammed Normal bundles at the gate first, then the nearest anywhere.
        private int RemoveForCrew(int count)
        {
            KaliBundleField field = BundleField;
            if (field == null || count <= 0) return 0;
            Vector3 gate = GateCenter(currentWaterLevelY);
            int posCount = OnCrewTake != null
                ? field.PeekNearestPositions(gate, WasteClass.Normal, crewTakeScratch, Mathf.Min(count, crewTakeScratch.Length), jammedFirst: true)
                : 0;
            int taken = field.Grab(gate, float.PositiveInfinity, WasteClass.Normal, count, jammedOnly: true);
            if (taken < count) taken += field.Grab(gate, float.PositiveInfinity, WasteClass.Normal, count - taken);
            if (taken <= 0) return 0;
            mountainHp -= taken * HpPerBundle;
            SyncMountain(gate);
            RecalculateWaterMetrics();
            if (OnCrewTake != null)
            {
                int emit = Mathf.Min(taken, posCount);
                for (int i = 0; i < emit; i++) OnCrewTake.Invoke(crewTakeScratch[i]);
            }
            OnCrewWorked?.Invoke(taken, gate);
            return taken;
        }

        public void AddTrust(int delta)
        {
            communityTrust = Mathf.Clamp(communityTrust + delta, 0, 100);
            UpdateTrustAuditState();
            NotifyState();
        }

        // Pak Darto lends his boat for free.
        public void GrantSampan()
        {
            if (sampanUnlocked) return;
            ApplyTier(UpgradeTier.WoodenSampan);
            NotifyState();
        }

        // Moves trash from the mountain stock into the river at pos (quest spawns). HP is unchanged.
        public int SpawnQuestBundles(WasteClass wc, Vector3 pos, int count)
        {
            KaliBundleField field = BundleField;
            if (field == null) return 0;
            int have = wc == WasteClass.Medical ? stockMedical : wc == WasteClass.Biohazard ? stockBiohazard : stockNormal;
            int n = Mathf.Min(count, have);
            if (n <= 0) return 0;
            if (wc == WasteClass.Medical) stockMedical -= n;
            else if (wc == WasteClass.Biohazard) stockBiohazard -= n;
            else stockNormal -= n;
            field.AddAt(wc, pos, n);
            RecalculateWaterMetrics();
            NotifyState();
            return n;
        }

        // Quest and easter-egg tools are given, not sold. Equips unless the slot already holds a bigger lift.
        public bool GrantTool(int toolIndex)
        {
            if (toolIndex < 1 || toolIndex > 20 || IsToolOwned(toolIndex)) return false;
            ToolDefinition tool = ToolCatalog.GetTool(toolIndex);
            int slot = (int)tool.Role;
            if (hotbar[slot] > 0 && ToolCatalog.GetTool(hotbar[slot]).BatchCount >= tool.BatchCount)
            {
                // A refused treasure tool stays unnamed: the shop still shows it as "?".
                RaiseAlert(ToolCatalog.SourceOf(toolIndex) == ToolSource.EasterEgg ? "Alatmu sudah lebih besar daripada harta karun ini."
                    : $"Kamu sudah punya alat yang lebih besar daripada #{tool.Index:00} {tool.DisplayName}.", false);
                return false;
            }
            hotbar[slot] = toolIndex;
            if (tool.Tier >= 1) galahUnlocked = true;
            activeSlot = slot;
            equippedToolIndex = toolIndex;
            OnHotbarChanged?.Invoke();
            OnEquippedToolChanged?.Invoke(EquippedTool);
            RaiseAlert($"Dapat alat #{tool.Index:00} {tool.DisplayName}! (slot {slot + 1})", false);
            NotifyState();
            return true;
        }

        public string GetScoopHazardHint(Vector3 aim, float radius, Vector3 player, bool inBoat)
        {
            KaliBundleField field = BundleField;
            if (field == null || aboardExcavator) return null; // the cab has no role gate, so there is no hazard to name
            float reach = ScoopReach(inBoat);
            for (int i = (int)WasteClass.Medical; i <= (int)WasteClass.Biohazard; i++)
            {
                WasteClass hc = (WasteClass)i;
                if (CanPickup(hc)) continue;
                if (field.TryFindNearest(aim, out _, out _, hc, radius, player: player, reach: reach))
                    return RoleBlockReason(ToolCatalog.RoleFor(hc), WasteNoun(hc));
            }
            return null;
        }

        // Spec C2 pickup rules: Medical needs Capit, Biohazard needs Ganco, Normal works with any role.
        public bool CanPickup(WasteClass wasteClass) =>
            wasteClass == WasteClass.Normal || EquippedTool.Role == ToolCatalog.RoleFor(wasteClass);

        public static string WasteNoun(WasteClass wc) => wc switch
        {
            WasteClass.Medical => "limbah medis",
            WasteClass.Biohazard => "drum biohazard",
            _ => "sampah"
        };

        /// <summary>Null when the equipped role fits; otherwise the hint naming the slot to switch to or buy.</summary>
        public string RoleBlockReason(ToolRole need, string what)
        {
            if (EquippedTool.Role == need) return null;
            int slot = (int)need;
            string role = ToolCatalog.RoleName(need);
            return hotbar[slot] > 0
                ? $"Ganti ke {role} [{slot + 1}] untuk {what}"
                : $"Butuh {role} (slot {slot + 1}) untuk {what} — beli di Kopdes";
        }

        private string lastRoleAlert;
        private float nextRoleAlertTime;

        // ponytail: the same blocked-pickup hint repeats at most every 2 s (scoop spam), a different one shows at once.
        private void RaiseRoleAlert(string msg)
        {
            if (msg == null) return;
            float now = Time.realtimeSinceStartup;
            if (msg == lastRoleAlert && now < nextRoleAlertTime) return;
            lastRoleAlert = msg;
            nextRoleAlertTime = now + 2f;
            RaiseAlert(msg, true);
        }

        // Spec C2: prick risk applies only to Capit tools (per tier; #10 Capitan Ular = 0%).
        public float GetEffectiveMedicalPrickChance()
        {
            return EquippedTool.Role == ToolRole.Capit ? EquippedTool.MedicalPrickChance : 0f;
        }

        private void ApplyCargoGainAndMedicalCheck(WasteClass wasteClass, int added)
        {
            switch (wasteClass)
            {
                case WasteClass.Medical:
                    medicalCargo += added;
                    break;
                case WasteClass.Biohazard:
                    biohazardCargo += added;
                    break;
                default:
                    normalCargo += added;
                    break;
            }

            // Update cargo counts BEFORE firing alerts/damage so HUD never sees stale totals
            totalScooped += added;
            SyncCargoTotal();
            if (!objPickup) { objPickup = true; RefreshObjective(); }

            if (wasteClass == WasteClass.Medical)
            {
                // One prick roll per click, however many bundles the lift took.
                float prickChance = GetEffectiveMedicalPrickChance();
                if (added > 0 && !aboardExcavator && prickChance > 0f && UnityEngine.Random.value < prickChance)
                {
                    infectionIncidents++;
                    ApplyPlayerDamage(medicalPrickDamage, notifyImmediate: false);
                    OnMedicalPrick?.Invoke(); // before the alert, so audio skips the generic danger beep
                    RaiseAlert($"Tertusuk limbah medis! (-{medicalPrickDamage:0} HP) Beli capit yang lebih baik di Kopdes!", true);
                }
            }
            else if (wasteClass == WasteClass.Biohazard)
            {
                RaiseAlert($"Biohazard Radioaktif di kargo ({biohazardCargo})! Bawa ke Karantina sebelum DoT!", true);
            }
        }

        public bool SecureMedicalWaste(bool usingSnakeGrabber)
        {
            if (usingSnakeGrabber)
            {
                medicalWasteSecured++;
                AddEarnings(15000);
                communityTrust = Mathf.Min(100, communityTrust + 12);
                NotifyState();
                return true;
            }
            infectionIncidents++;
            communityTrust = Mathf.Max(0, communityTrust - 15);
            ApplyPlayerDamage(medicalPrickDamage, notifyImmediate: true);
            return false;
        }

        public const int EsTehPrice = 5000;
        public const int EsTehHeal = 30;

        public bool TryBuyEsTeh()
        {
            if (State != KaliGameState.Playing) return false;
            if (playerHealth >= maxPlayerHealth)
            {
                NotifyInfo("Darah sudah penuh, Es Teh belum perlu.");
                return false;
            }
            if (rupiah < EsTehPrice)
            {
                NotifyInfo($"Rupiah kurang untuk Es Teh (Rp {EsTehPrice:N0}).", true);
                return false;
            }

            rupiah -= EsTehPrice;
            playerHealth = Mathf.Min(maxPlayerHealth, playerHealth + EsTehHeal);
            NotifyInfo($"Es Teh diminum: +{EsTehHeal} HP (Rp {EsTehPrice:N0}).");
            OnPurchase?.Invoke("Es Teh");
            return true;
        }

        // Extra Joss (warung, Wesley 30 Nov): the swim stamina ceiling jumps to 150 and you start full, then the extra
        // 50 fades out evenly over 3 minutes (125 with 1:30 left, back to 100 at 0:00). Stamina above the falling
        // ceiling is trimmed with it. Cheaper than es teh because it does not heal; worth it before a long swim.
        public const int ExtraJossPrice = 4000;
        public const float ExtraJossSeconds = 180f;
        public const float ExtraJossMaxStamina = 150f;
        private float extraJossUntil = -1f;

        public bool ExtraJossActive => Time.time < extraJossUntil;
        public float ExtraJossSecondsLeft => Mathf.Max(0f, extraJossUntil - Time.time);

        /// <summary>Current swim stamina ceiling: maxSwimStamina, raised while an Extra Joss is fading out.</summary>
        public float SwimStaminaMax =>
            maxSwimStamina + Mathf.Max(0f, ExtraJossMaxStamina - maxSwimStamina) * Mathf.Clamp01(ExtraJossSecondsLeft / ExtraJossSeconds);

        public bool TryBuyExtraJoss()
        {
            if (State != KaliGameState.Playing) return false;
            if (rupiah < ExtraJossPrice)
            {
                NotifyInfo($"Rupiah kurang untuk Extra Joss (Rp {ExtraJossPrice:N0}).", true);
                return false;
            }
            rupiah -= ExtraJossPrice;
            extraJossUntil = Time.time + ExtraJossSeconds;
            swimStamina = SwimStaminaMax;
            lowSwimStaminaWarned = false;
            NotifyInfo($"Extra Joss diminum: stamina renang {ExtraJossMaxStamina:0}, turun pelan ke {maxSwimStamina:0} dalam 3 menit (Rp {ExtraJossPrice:N0}).");
            OnPurchase?.Invoke("Extra Joss");
            return true;
        }

        public bool TryEmergencyPosMedisTriage()
        {
            if (activeEnding != GameEnding.None) return false;
            if (playerHealth >= maxPlayerHealth) return false;
            if (Time.unscaledTime < nextEmergencyTriageTime) return false;

            nextEmergencyTriageTime = Time.unscaledTime + 8f;
            playerHealth = Mathf.Min(maxPlayerHealth, playerHealth + 10f);
            RaiseAlert("Triase Darurat Pos Medis B3: +10 HP (Rp 0 saat Sell-Lock).", false);
            NotifyState();
            return true;
        }

        private static WasteClass GetLegalWasteClassForStation(DiscardStationType station) => station switch
        {
            DiscardStationType.PosMedisB3 => WasteClass.Medical,
            DiscardStationType.KarantinaBiohazard => WasteClass.Biohazard,
            _ => WasteClass.Normal
        };

        // Pay, trust and bookkeeping for correctly sorted waste that has already left the cargo.
        // Map balance 2026-11-30: a drop box saves the walk, so the station keeps the better deal.
        public const float DropBoxPayShare = 0.7f;

        private void AddMaterial(WasteClass wc, int amount)
        {
            if (wc == WasteClass.Medical) apd += amount;
            else if (wc == WasteClass.Biohazard) logam += amount;
            else plastik += amount;
        }

        private static string MaterialName(WasteClass wc) => wc switch
        {
            WasteClass.Medical => "APD",
            WasteClass.Biohazard => "Logam",
            _ => "Plastik"
        };

        // Materials matter once the player holds a top-tier tool (Serok #7+, Capit #15+, Ganco #13+) or hires the crew.
        // Hotbar slots are per role, so the slot index is the role's ladder value.
        public bool MaterialsMatter => hotbar[(int)ToolRole.Serok] >= 7 || hotbar[(int)ToolRole.Capit] >= 15
            || hotbar[(int)ToolRole.Ganco] >= 13 || crewLevel > 0;

        // Names what is short for a material cost; empty when the stock covers it.
        public string MaterialShortText(int costPlastik, int costApd, int costLogam)
        {
            string s = string.Empty;
            if (plastik < costPlastik) s += "Plastik kurang " + (costPlastik - plastik);
            if (apd < costApd) s += (s.Length > 0 ? ", " : string.Empty) + "APD kurang " + (costApd - apd);
            if (logam < costLogam) s += (s.Length > 0 ? ", " : string.Empty) + "Logam kurang " + (costLogam - logam);
            return s;
        }

        private int PayCleanDelivery(DiscardStationType station, WasteClass wasteClass, int qty, bool fromBox = false)
        {
            int grossPayout = StationPayout(wasteClass, qty);
            if (fromBox) grossPayout = Mathf.RoundToInt(grossPayout * DropBoxPayShare);
            decimal rate = KaliStorage.PayPerBundle(wasteClass, communityTrust, isTrustAuditPenaltyActive);

            int debtPaid = 0;
            if (unpaidFineDebt > 0)
            {
                debtPaid = Mathf.Min(unpaidFineDebt, grossPayout);
                unpaidFineDebt -= debtPaid;
                totalFinesPaid += debtPaid;
            }
            int netPayout = grossPayout - debtPaid;
            AddEarnings(netPayout);
            recycledKg += qty * 5;
            int prevTrust = communityTrust;
            // Trust, the medical heal and the biohazard reset come only from handing waste in at a station.
            if (!fromBox) communityTrust = Mathf.Min(100, communityTrust + KaliStorage.TrustDelta(qty, true));
            UpdateTrustAuditState();

            if (wasteClass == WasteClass.Medical)
            {
                medicalWasteSecured += qty;
                if (!fromBox) playerHealth = Mathf.Min(maxPlayerHealth, playerHealth + 10f);
            }
            else if (wasteClass == WasteClass.Biohazard)
            {
                biohazardWasteSecured += qty;
                if (!fromBox) biohazardExposureTimer = 0f;
            }
            int materials = fromBox ? Mathf.FloorToInt(qty * DropBoxPayShare + 0.0001f) : qty; // epsilon: float product can land just under a whole number
            AddMaterial(wasteClass, materials);
            objDeposit = true;
            if (wasteClass != WasteClass.Normal) objHazard = true;
            RefreshObjective();

            string modTag = debtPaid > 0 ? $" (potong utang denda Rp {debtPaid:N0})" :
                (rate > KaliStorage.PayPerBundle(wasteClass) ? " (Bonus Terpercaya +15%)" : (rate < KaliStorage.PayPerBundle(wasteClass) ? " (Penalti Sidak DLH -25%)" : string.Empty));
            string msg = $"{(fromBox ? "Kotak titip diangkut" : "Setor")} {qty}x {wasteClass} bersih: +Rp {netPayout:N0}{modTag}" + (materials > 0 ? $" · +{materials} {MaterialName(wasteClass)}" : string.Empty);
            RaiseAlert(msg, false);
            OnStationAuditReceipt?.Invoke(new StationAuditReceipt(station, true, "LOLOS SORTIR", netPayout, communityTrust - prevTrust));
            NotifyState();
            return netPayout;
        }

        /// <summary>
        /// Drop box [E]: moves this station's class from cargo into the box. No pay yet. Returns 0 (nothing moved) in
        /// Sell-Lock or without that class, so the caller falls back to the normal station hints.
        /// </summary>
        public int TakeCargoForDrop(DiscardStationType station)
        {
            if (activeEnding != GameEnding.None || station == DiscardStationType.GudangPengepul || IsSellLocked) return 0;
            WasteClass wc = GetLegalWasteClassForStation(station);
            int qty = GetCargoForClass(wc);
            if (qty <= 0) return 0;
            ClearCargoForClass(wc);
            SyncCargoTotal();
            OnWasteDeposited?.Invoke(wc, qty);
            NotifyState();
            return qty;
        }

        /// <summary>The petugas empties a drop box: 70% of station pay, no trust and no healing.</summary>
        public int PayDropPickup(DiscardStationType station, int qty)
        {
            if (activeEnding != GameEnding.None || qty <= 0) return 0;
            IsPayingDrop = true;
            try { return PayCleanDelivery(station, GetLegalWasteClassForStation(station), qty, true); }
            finally { IsPayingDrop = false; }
        }

        /// <summary>True while a pickup is being paid: quests already counted that waste when it went into the box.</summary>
        public bool IsPayingDrop { get; private set; }

        /// <summary>Quest cash prize. Counts as earnings, so it also moves the Kopdes unlock milestones.</summary>
        public void GrantRupiah(int amount)
        {
            AddEarnings(amount);
            NotifyState();
        }

        /// <summary>
        /// Safe [E] station interaction: deposits ONLY the legal matching waste class at Bank Sampah / Pos Medis / Karantina
        /// with zero accidental fines. At Gudang Pengepul, sells all held cargo.
        /// </summary>
        public int DiscardLegalAtStation(DiscardStationType station)
        {
            if (activeEnding != GameEnding.None) return 0;
            // Gudang Pengepul stays open in high water, so a full load can never trap the player.
            if (station == DiscardStationType.GudangPengepul)
            {
                return SellAllAtPengepul();
            }

            if (IsSellLocked)
            {
                if (station == DiscardStationType.PosMedisB3 && TryEmergencyPosMedisTriage())
                {
                    return 0;
                }
                RaiseAlert(SellLockMessage, true);
                return 0;
            }

            WasteClass legalClass = GetLegalWasteClassForStation(station);
            int qty = GetCargoForClass(legalClass);
            if (qty <= 0)
            {
                if (station == DiscardStationType.PosMedisB3 && TryEmergencyPosMedisTriage())
                {
                    return 0;
                }

                string hint = BuildWrongStationHint(station);
                RaiseAlert(hint, cargoCount > 0);
                NotifyState();
                return 0;
            }

            return DiscardWasteAtStation(station, legalClass);
        }

        private string BuildWrongStationHint(DiscardStationType station)
        {
            if (cargoCount <= 0) return $"Kargo kosong. Serok sampah di sungai dulu untuk setor ke {StationName(station)}.";
            return GetDepositPreview(station).Replace("\n", " | ");
        }

        public static string StationName(DiscardStationType station) => station switch
        {
            DiscardStationType.BankSampah => "Bank Sampah",
            DiscardStationType.PosMedisB3 => "Pos Medis",
            DiscardStationType.KarantinaBiohazard => "Karantina",
            _ => "Gudang Pengepul"
        };

        private static string ClassName(WasteClass wc) => wc switch
        {
            WasteClass.Medical => "Medis",
            WasteClass.Biohazard => "Biohazard",
            _ => "Normal"
        };

        private const string SellLockMessage = "SELL-LOCK! Stasiun terendam banjir. Jual ke Gudang Pengepul atau tahan [Q] di daratan tinggi!";

        // Gudang Pengepul: flat Rp 100 per bundle for every class; hazardous waste also costs trust like a wrong delivery.
        private static int PengepulPayout(int normal, int medical, int biohazard) =>
            normal * KaliStorage.PengepulPayPerBundle(WasteClass.Normal)
            + medical * KaliStorage.PengepulPayPerBundle(WasteClass.Medical)
            + biohazard * KaliStorage.PengepulPayPerBundle(WasteClass.Biohazard);

        private static int PengepulTrustLoss(int hazardQty) => -KaliStorage.TrustDelta(hazardQty, false);

        // Correct station: base pay x trust multiplier, rounded once for the whole delivery.
        private int StationPayout(WasteClass wc, int qty)
        {
            UpdateTrustAuditState();
            return (int)Math.Round(qty * KaliStorage.PayPerBundle(wc, communityTrust, isTrustAuditPenaltyActive));
        }

        private static string Rp(int amount) => "Rp " + amount.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.');

        /// <summary>
        /// Truthful [E] prompt: what this station takes from current cargo and for how much (line 1),
        /// and what has to go elsewhere (line 2, may be empty).
        /// </summary>
        public string GetDepositPreview(DiscardStationType station)
        {
            if (station == DiscardStationType.GudangPengepul)
            {
                if (cargoCount <= 0) return "Gudang Pengepul borong semua kelas (harga murah). Kargo kosong.";
                int pay = PengepulPayout(normalCargo, medicalCargo, biohazardCargo);
                int trustLoss = PengepulTrustLoss(medicalCargo + biohazardCargo);
                string line1 = $"Gudang Pengepul borong semua ×{cargoCount} → {Rp(pay)} (murah)";
                return trustLoss > 0 ? line1 + $"\nMedis/Biohazard ikut dijual: -{trustLoss} Trust" : line1;
            }

            WasteClass legal = GetLegalWasteClassForStation(station);
            int qty = GetCargoForClass(legal);
            string head = $"{StationName(station)} menerima: {ClassName(legal)}";
            string first = qty > 0
                ? $"{head} ×{qty} → {Rp(StationPayout(legal, qty))}"
                : $"{head} ({Rp(KaliStorage.PayPerBundle(legal))}/item) — tidak ada di kargo";

            string rest = string.Empty;
            foreach (WasteClass wc in new[] { WasteClass.Normal, WasteClass.Medical, WasteClass.Biohazard })
            {
                int q = GetCargoForClass(wc);
                if (wc == legal || q <= 0) continue;
                DiscardStationType target = wc == WasteClass.Medical ? DiscardStationType.PosMedisB3
                    : wc == WasteClass.Biohazard ? DiscardStationType.KarantinaBiohazard : DiscardStationType.BankSampah;
                rest += (rest.Length > 0 ? " · " : string.Empty) + $"{ClassName(wc)} ×{q} → bawa ke {StationName(target)}";
            }
            return rest.Length > 0 ? first + "\n" + rest : first;
        }

        /// <summary>
        /// Discards a single waste class at the target station.
        /// Proper station yields full Rupiah & trust; wrong station incurs a Rupiah fine & trust penalty.
        /// Blocked during Sell-Lock (except Pos Medis B3 emergency triage).
        /// </summary>
        public int DiscardWasteAtStation(DiscardStationType station, WasteClass wasteClass)
        {
            if (activeEnding != GameEnding.None) return 0;
            if (station == DiscardStationType.GudangPengepul)
            {
                return DiscardSingleAtPengepul(wasteClass);
            }

            if (IsSellLocked)
            {
                if (station == DiscardStationType.PosMedisB3 && TryEmergencyPosMedisTriage())
                {
                    return 0;
                }
                RaiseAlert(SellLockMessage, true);
                return 0;
            }

            int qty = GetCargoForClass(wasteClass);
            if (qty <= 0) return 0;

            ClearCargoForClass(wasteClass);
            SyncCargoTotal();
            OnWasteDeposited?.Invoke(wasteClass, qty);

            bool isMatch =
                (station == DiscardStationType.BankSampah && wasteClass == WasteClass.Normal) ||
                (station == DiscardStationType.PosMedisB3 && wasteClass == WasteClass.Medical) ||
                (station == DiscardStationType.KarantinaBiohazard && wasteClass == WasteClass.Biohazard);

            if (isMatch) return PayCleanDelivery(station, wasteClass, qty);

            int fine = KaliStorage.WrongStationFine(wasteClass, qty);
            int paidNow = Mathf.Min(rupiah, fine);
            int shortfall = fine - paidNow;
            rupiah -= paidNow;
            totalFinesPaid += paidNow;
            unpaidFineDebt += shortfall;
            wrongDiscardCount += qty;

            int trustLoss = -KaliStorage.TrustDelta(qty, false);
            int oldTrust = communityTrust;
            communityTrust = Mathf.Max(0, communityTrust - trustLoss);
            UpdateTrustAuditState();

            if (wasteClass == WasteClass.Biohazard) biohazardExposureTimer = 0f;

            string debtNote = shortfall > 0 ? $" | Utang Denda +Rp {shortfall:N0}" : string.Empty;
            RaiseAlert($"SALAH STASIUN ({wasteClass} -> {station})! Denda Rp {fine:N0}{debtNote} (-{trustLoss} Trust)", true);
            OnStationAuditReceipt?.Invoke(new StationAuditReceipt(station, false, "PELANGGARAN B3", -paidNow, communityTrust - oldTrust));
            NotifyState();
            return -fine;
        }

        /// <summary>
        /// Discards all held waste classes at a station in one action.
        /// At Gudang Pengepul, sells everything cheaply with Trust/SDG penalties for hazardous waste.
        /// </summary>
        public int DiscardAllAtStation(DiscardStationType station)
        {
            if (activeEnding != GameEnding.None) return 0;
            if (station == DiscardStationType.GudangPengepul)
            {
                return SellAllAtPengepul();
            }
            if (IsSellLocked)
            {
                RaiseAlert(SellLockMessage, true);
                return 0;
            }
            if (cargoCount <= 0) return 0;

            int net = 0;
            if (normalCargo > 0) net += DiscardWasteAtStation(station, WasteClass.Normal);
            if (medicalCargo > 0) net += DiscardWasteAtStation(station, WasteClass.Medical);
            if (biohazardCargo > 0) net += DiscardWasteAtStation(station, WasteClass.Biohazard);
            return net;
        }

        private int DiscardSingleAtPengepul(WasteClass wasteClass)
        {
            int qty = GetCargoForClass(wasteClass);
            if (qty <= 0) return 0;

            int payout = qty * KaliStorage.PengepulPayPerBundle(wasteClass);
            ClearCargoForClass(wasteClass);
            SyncCargoTotal();
            OnWasteDeposited?.Invoke(wasteClass, qty);
            AddEarnings(payout);

            if (wasteClass != WasteClass.Normal)
            {
                int trustPenalty = PengepulTrustLoss(qty);
                pengepulHazardDumped += qty;
                int prevTrust = communityTrust;
                communityTrust = Mathf.Max(0, communityTrust - trustPenalty);
                UpdateTrustAuditState();
                if (wasteClass == WasteClass.Biohazard) biohazardExposureTimer = 0f;
                RaiseAlert($"Jual {qty}x {wasteClass} ke Pengepul: +Rp {payout:N0} (Penalti -{trustPenalty} Trust!)", true);
                OnStationAuditReceipt?.Invoke(new StationAuditReceipt(DiscardStationType.GudangPengepul, false, "PELANGGARAN B3", payout, communityTrust - prevTrust));
            }
            else
            {
                RaiseAlert($"Jual {qty}x Normal ke Pengepul: +Rp {payout:N0}", false);
                OnStationAuditReceipt?.Invoke(new StationAuditReceipt(DiscardStationType.GudangPengepul, true, "LOLOS SORTIR", payout, 0));
            }

            NotifyState();
            return payout;
        }

        public int SellAllAtPengepul()
        {
            if (activeEnding != GameEnding.None) return 0;
            if (cargoCount <= 0) return 0;

            int payout = PengepulPayout(normalCargo, medicalCargo, biohazardCargo);
            int hazardQty = medicalCargo + biohazardCargo;
            int trustPenalty = PengepulTrustLoss(hazardQty);

            int soldNormal = normalCargo, soldMedical = medicalCargo, soldBio = biohazardCargo;
            normalCargo = 0;
            medicalCargo = 0;
            biohazardCargo = 0;
            biohazardExposureTimer = 0f;
            SyncCargoTotal();
            if (soldNormal > 0) OnWasteDeposited?.Invoke(WasteClass.Normal, soldNormal);
            if (soldMedical > 0) OnWasteDeposited?.Invoke(WasteClass.Medical, soldMedical);
            if (soldBio > 0) OnWasteDeposited?.Invoke(WasteClass.Biohazard, soldBio);

            // Unpaid fines are collected here too, so debt cannot be dodged by selling to Pengepul.
            int debtPaid = Mathf.Min(unpaidFineDebt, payout);
            unpaidFineDebt -= debtPaid;
            payout -= debtPaid;
            totalFinesPaid += debtPaid;
            string debtNote = debtPaid > 0 ? $" (potong utang denda Rp {debtPaid:N0})" : string.Empty;
            AddEarnings(payout);
            if (hazardQty > 0)
            {
                pengepulHazardDumped += hazardQty;
                int prevTrust = communityTrust;
                communityTrust = Mathf.Max(0, communityTrust - trustPenalty);
                UpdateTrustAuditState();
                RaiseAlert($"Pengepul borong semua: +Rp {payout:N0}{debtNote} (Penalti -{trustPenalty} Trust karena limbah B3/Biohazard!)", true);
                OnStationAuditReceipt?.Invoke(new StationAuditReceipt(DiscardStationType.GudangPengepul, false, "PELANGGARAN B3", payout, communityTrust - prevTrust));
            }
            else
            {
                RaiseAlert($"Pengepul borong semua: +Rp {payout:N0}{debtNote} (Harga murah)", false);
                OnStationAuditReceipt?.Invoke(new StationAuditReceipt(DiscardStationType.GudangPengepul, true, "LOLOS SORTIR", payout, 0));
            }

            NotifyState();
            return payout;
        }

        /// <summary>
        /// Anti-deadlock high-ground cargo dump (Q key). Clears cargo with zero Rupiah when hubs are Sell-Locked.
        /// </summary>
        public int DumpCargoOnHighGround(Vector3? riverPoint = null)
        {
            if (activeEnding != GameEnding.None || cargoCount <= 0) return 0;

            int dropped = cargoCount;
            int hazardQty = medicalCargo + biohazardCargo;
            bool wasSellLocked = IsSellLocked;

            // Phase 1: dumped bundles go back into the river near riverPoint and the mountain regains their HP.
            KaliBundleField field = BundleField;
            if (field != null)
            {
                Vector3 at = riverPoint ?? new Vector3(0f, currentWaterLevelY, KaliBundleField.SourceZ);
                // A dump never floods: the river takes only what keeps the water below Sell-Lock, the rest goes back up the mountain.
                float fill = Mathf.Max(0f, sellLockWaterY - 0.01f - rainRiseY) / fatalFloodWaterY;
                int room = Mathf.Max(0, RiverStartBundles + Mathf.FloorToInt(fill * (RiverCapacity - RiverStartBundles)) - field.Count);
                stockNormal += DumpIntoRiver(field, WasteClass.Normal, at, normalCargo, ref room);
                stockMedical += DumpIntoRiver(field, WasteClass.Medical, at, medicalCargo, ref room);
                stockBiohazard += DumpIntoRiver(field, WasteClass.Biohazard, at, biohazardCargo, ref room);
                mountainHp += dropped * HpPerBundle;
                SyncMountain(at);
            }

            normalCargo = 0;
            medicalCargo = 0;
            biohazardCargo = 0;
            biohazardExposureTimer = 0f;
            SyncCargoTotal();

            // Dumping on high ground during Sell-Lock is an emergency anti-deadlock action (0 penalty).
            if (!wasSellLocked && hazardQty > 0)
            {
                communityTrust = Mathf.Max(0, communityTrust + KaliStorage.TrustDelta(hazardQty, false));
            }

            RecalculateWaterMetrics();
            RaiseAlert($"Dumped {dropped} cargo safely on high ground (Rp 0).", false);
            NotifyState();
            OnCargoDumped?.Invoke(dropped);
            return dropped;
        }

        // Returns how many did not fit.
        private static int DumpIntoRiver(KaliBundleField field, WasteClass wc, Vector3 at, int count, ref int room)
        {
            int n = Mathf.Min(count, room);
            if (n > 0) field.AddAt(wc, at, n);
            room -= n;
            return count - n;
        }

        // Backwards-compatible legacy Choice A wrappers
        public int DumpAtBurnPit() => SellAllAtPengepul();

        public int SellAtBankSampah()
        {
            return DiscardAllAtStation(DiscardStationType.BankSampah);
        }

        public const int KampungBinsCost = 100000;

        public static int GetUpgradeCost(UpgradeTier tier)
        {
            return tier switch
            {
                UpgradeTier.Galah4m => 20000,
                UpgradeTier.Sack => KaliStorage.PurchasePrice(KaliStorage.Holder.Sack),
                UpgradeTier.Gerobak => KaliStorage.PurchasePrice(KaliStorage.Holder.Gerobak),
                UpgradeTier.WoodenSampan => KaliStorage.PurchasePrice(KaliStorage.Holder.Sampan),
                UpgradeTier.TrashBoom => 499000,
                UpgradeTier.AmphibiousExcavator => KaliStorage.PurchasePrice(KaliStorage.Holder.Excavator),
                UpgradeTier.TrukSampah => KaliStorage.PurchasePrice(KaliStorage.Holder.Truk),
                _ => 999999
            };
        }

        public bool IsToolUnlocked(int index) =>
            index >= 1 && index <= 20 && cumulativeEarnings >= ToolCatalog.GetTool(index).UnlockRupiah;

        public bool IsToolOwned(int index) => FindHotbarSlot(index) >= 0;

        public int FindHotbarSlot(int toolIndex)
        {
            if (toolIndex < 1) return -1;
            for (int i = 0; i < HotbarSize; i++) if (hotbar[i] == toolIndex) return i;
            return -1;
        }

        public static int RoleSlot(int toolIndex) => (int)ToolCatalog.GetTool(toolIndex).Role;

        // Spec C2 auto trade-in: the tool already in the new tool's role slot is returned for 50% of its catalog price.
        public const float ToolTradeInCredit = 0.5f;

        public int GetTradeInCredit(int toolIndex)
        {
            int held = hotbar[RoleSlot(toolIndex)];
            return held > 0 && held != toolIndex ? GetCreditFor(held) : 0;
        }

        // Net price the player actually pays (catalog price minus the role slot's trade-in); negative = paid back.
        public int GetToolPrice(int toolIndex) => ToolCatalog.GetTool(toolIndex).UnlockRupiah - GetTradeInCredit(toolIndex);

        /// <summary>Buys into the tool's role slot; an occupied slot is traded in automatically for 50% credit.</summary>
        public bool BuyTool(int toolIndex)
        {
            if (toolIndex < 1 || toolIndex > 20 || IsToolOwned(toolIndex)) return false;

            ToolDefinition tool = ToolCatalog.GetTool(toolIndex);
            if (ToolCatalog.SourceOf(toolIndex) != ToolSource.Shop)
            {
                // Not named: the shop shows treasure tools as "?" until they are found.
                RaiseAlert("Alat ini tidak dijual: cari harta karun di dekat Gunung Sampah.", false);
                return false;
            }
            int slot = (int)tool.Role;
            int cost = GetToolPrice(toolIndex);
            if (rupiah < cost)
            {
                RaiseAlert($"Rupiah kurang untuk #{tool.Index:00} {tool.DisplayName}: butuh Rp {cost:N0} (punya Rp {rupiah:N0}).", true);
                return false;
            }

            var (costPlastik, costApd, costLogam) = ToolCatalog.MaterialCost(toolIndex);
            string missing = MaterialShortText(costPlastik, costApd, costLogam);
            if (missing.Length > 0)
            {
                RaiseAlert($"Bahan kurang untuk #{tool.Index:00} {tool.DisplayName}: {missing}. Untuk {ToolCatalog.MaterialReason(toolIndex)}.", true);
                return false;
            }

            int oldTool = hotbar[slot];
            rupiah -= cost;
            // Materials are consumed in full: trade-in credit covers Rupiah only.
            plastik -= costPlastik;
            apd -= costApd;
            logam -= costLogam;
            hotbar[slot] = toolIndex;
            if (tool.Tier >= 1) galahUnlocked = true;

            activeSlot = slot;
            equippedToolIndex = toolIndex;
            objTool = true;
            RefreshObjective();
            OnHotbarChanged?.Invoke();
            OnEquippedToolChanged?.Invoke(EquippedTool);
            string tradeNote = oldTool > 0 ? $" (tukar #{oldTool:00}, kredit Rp {GetCreditFor(oldTool):N0})" : string.Empty;
            RaiseAlert($"Alat #{tool.Index:00} {tool.DisplayName} dibeli & dipakai di slot {slot + 1} {ToolCatalog.RoleName(tool.Role)}!{tradeNote}", false);
            NotifyState();
            OnPurchase?.Invoke(tool.DisplayName);
            return true;
        }

        // Only shop tools trade in; quest and easter-egg tools were given for free, so they return no cash.
        private static int GetCreditFor(int toolIndex) => ToolCatalog.SourceOf(toolIndex) != ToolSource.Shop ? 0 : Mathf.RoundToInt(ToolCatalog.GetTool(toolIndex).UnlockRupiah * ToolTradeInCredit);

        public bool IsUpgradeOwned(UpgradeTier tier) => tier switch
        {
            UpgradeTier.Galah4m => galahUnlocked,
            UpgradeTier.Sack => sackOwned,
            UpgradeTier.Gerobak => gerobakOwned,
            UpgradeTier.WoodenSampan => sampanUnlocked,
            UpgradeTier.TrashBoom => trashBoomActive,
            UpgradeTier.AmphibiousExcavator => excavatorUnlocked,
            UpgradeTier.TrukSampah => trukOwned,
            _ => false
        };

        public bool BuyKampungBins()
        {
            if (kampungBinsInstalled || rupiah < KampungBinsCost) return false;
            rupiah -= KampungBinsCost;
            kampungBinsInstalled = true;
            communityTrust = Mathf.Min(100, communityTrust + 25);
            UpdateTrustAuditState();
            RaiseAlert("Tempat Sampah Kampung terpasang! Sampah masuk sungai 20% lebih pelan, selamanya. Kepercayaan warga +25.", false);
            NotifyState();
            OnPurchase?.Invoke("Tempat Sampah Kampung");
            return true;
        }

        public bool BuyUpgrade(UpgradeTier tier)
        {
            if (IsUpgradeOwned(tier)) return false;
            // The gerobak comes after the sack in the shop, so the sack has to be owned first.
            if (tier == UpgradeTier.Gerobak && !sackOwned) return false;
            int cost = GetUpgradeCost(tier);
            if (rupiah < cost) return false;
            rupiah -= cost;
            ApplyTier(tier);
            NotifyState();
            OnPurchase?.Invoke(tier.ToString());
            return true;
        }

        private void UpdateTrustAuditState()
        {
            if (communityTrust < 25) isTrustAuditPenaltyActive = true;
            else if (communityTrust >= 30) isTrustAuditPenaltyActive = false;
        }

        public bool SelectTool(int toolIndex)
        {
            int slot = FindHotbarSlot(toolIndex);
            return slot >= 0 && SelectSlot(slot);
        }

        public bool SelectSlot(int slot)
        {
            if (slot < 0 || slot >= HotbarSize) return false;
            if (hotbar[slot] == 0)
            {
                RaiseAlert($"Slot {slot + 1} {ToolCatalog.RoleName((ToolRole)slot)} kosong — beli di Kopdes.", false);
                return false;
            }
            if (slot == activeSlot && hotbar[slot] == equippedToolIndex) return false;
            activeSlot = slot;
            equippedToolIndex = hotbar[slot];
            OnHotbarChanged?.Invoke();
            OnEquippedToolChanged?.Invoke(EquippedTool);
            NotifyState();
            return true;
        }

        // Cycles non-empty hotbar slots.
        public void CycleTool(int delta)
        {
            int step = delta >= 0 ? 1 : -1;
            int slot = activeSlot;
            for (int i = 0; i < HotbarSize; i++)
            {
                slot = (slot + step + HotbarSize) % HotbarSize;
                if (hotbar[slot] != 0)
                {
                    SelectSlot(slot);
                    return;
                }
            }
        }

        public void NotifyWaterSplash(Vector3 worldPos)
        {
            OnWaterSplash?.Invoke(worldPos);
        }

        // Every mountain HP change goes through here: tier events, gunung visuals (>= 0.5% steps), clean-breach win.
        private void SyncMountain(Vector3 pos)
        {
            float prev = gunungSampahHealth;
            gunungSampahHealth = mountainHp / (float)MountainHpStart;
            if (Mathf.CeilToInt(gunungSampahHealth * 4f) < Mathf.CeilToInt(prev * 4f)) OnGunungTierBreached?.Invoke(pos);
            if (Mathf.Abs(gunungSampahHealth - visualFraction) >= 0.005f)
            {
                visualFraction = gunungSampahHealth;
                foreach (GunungNodeController node in FindObjectsOfType<GunungNodeController>(true)) node.SetFraction(gunungSampahHealth);
            }
            if (mountainHp <= 0) CompleteCleanBreach();
        }

        private void EmptyMountainAndRiver()
        {
            KaliBundleField field = BundleField;
            if (field != null) field.Clear();
            mountainHp = 0;
            stockNormal = stockMedical = stockBiohazard = 0;
            gunungSampahHealth = 0f;
        }

        private static Vector3 GateCenter(float waterY)
        {
            float mapY = KaliBundleField.BarrierZ / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
            return RiverMath.ToWorld3D(RiverMath.RiverCenterMapX(mapY), mapY, waterY);
        }

        public void NotifyInfo(string msg, bool isDanger = false)
        {
            RaiseAlert(msg, isDanger);
            NotifyState();
        }

        public bool TriggerEmergencyFlush(bool confirmed = false)
        {
            if (activeEnding != GameEnding.None) return false;
            if (!IsSellLocked)
            {
                RaiseAlert("Emergency Flush hanya aktif saat banjir mencapai Sell-Lock (>= +1.85m).", true);
                NotifyState();
                return false;
            }
            if (!confirmed)
            {
                RaiseAlert("Tahan [Shift + X] selama 1.5 detik untuk konfirmasi Emergency Flush ke laut!", true);
                NotifyState();
                return false;
            }

            flushedKg += Mathf.RoundToInt(gunungSampahHealth * 1200f) + TotalTrashInRiver * 5;
            EmptyMountainAndRiver();
            rainRiseY = 0f;
            RecalculateWaterMetrics();
            TriggerEnding(GameEnding.CompromisedOceanFlush);
            return true;
        }

        public void CompleteCleanBreach()
        {
            if (activeEnding != GameEnding.None) return;
            EmptyMountainAndRiver();
            rainRiseY = 0f;
            waterClarity = 1f;
            floodPressure = 0.05f;
            currentWaterLevelY = BaseWaterLevelY;
            foreach (GunungNodeController node in FindObjectsOfType<GunungNodeController>(true))
            {
                node.ApplyDamage(1f);
            }
            TriggerEnding(GameEnding.TrueSdgVictory);
        }

        public void SetWeather(bool monsoon)
        {
            if (isMonsoonStorm == monsoon) return;
            isMonsoonStorm = monsoon;
            OnWeatherChanged?.Invoke(isMonsoonStorm);
            RefreshObjective();
            NotifyState();
        }

        private void StartStorm()
        {
            monsoonCountdownRemaining = monsoonStormDuration;
            SetWeather(true);
            RaiseAlert("Badai monsun datang! Air naik — serok sampah di Pintu Air sekarang.", true);
        }

        private void EndStorm()
        {
            stormsSurvived++;
            stormWarned = false;
            monsoonCountdownRemaining = monsoonStormPeriod - monsoonStormDuration;
            SetWeather(false);
            RaiseAlert("Badai reda - air surut.", false);
        }

        private void RefreshObjective()
        {
            string next = isMonsoonStorm ? ObjectiveSteps[4]
                : !objPickup ? ObjectiveSteps[0]
                : !objDeposit ? ObjectiveSteps[1]
                : !objHazard ? ObjectiveSteps[2]
                : !objTool ? ObjectiveSteps[3]
                : ObjectiveBeforeStorm;
            if (next == CurrentObjective) return;
            CurrentObjective = next;
            OnObjectiveChanged?.Invoke(next);
        }

        public void UnlockSandboxDemo()
        {
            AddEarnings(Mathf.Max(0, 360000 - cumulativeEarnings));
            rupiah = Mathf.Max(rupiah, 250000);
            ApplyTier(UpgradeTier.Galah4m);
            ApplyTier(UpgradeTier.WoodenSampan);
            ApplyTier(UpgradeTier.TrashBoom);
            ApplyTier(UpgradeTier.AmphibiousExcavator);
            NotifyState();
        }

        private void AddEarnings(int amount)
        {
            if (amount <= 0) return;
            int prevCumulative = cumulativeEarnings;
            // Saturate at int.MaxValue: mashing [U] 2,140 times used to wrap money to minus Rp 2.1 billion.
            rupiah = (int)System.Math.Min((long)rupiah + amount, int.MaxValue);
            cumulativeEarnings = (int)System.Math.Min((long)cumulativeEarnings + amount, int.MaxValue);
            CheckToolMilestones(prevCumulative);
        }

        // Earnings milestones only raise an event (and the galah flag): money alone decides what can be bought.
        private void CheckToolMilestones(int prevCumulative)
        {
            highestUnlockedToolIndex = ToolCatalog.GetHighestUnlockedIndex(cumulativeEarnings);
            if (IsToolUnlocked(6)) galahUnlocked = true;

            foreach (ToolDefinition tool in ToolCatalog.AllTools)
            {
                if (tool.UnlockRupiah <= prevCumulative || tool.UnlockRupiah > cumulativeEarnings) continue;
                OnToolUnlocked?.Invoke(tool);
            }
        }

        public void SetPlayerSwimming(bool swimming, bool movingInWater = false, bool sprintingInWater = false)
        {
            bool changed = isPlayerSwimming != swimming;
            isPlayerSwimming = swimming;
            isPlayerMovingInWater = swimming && movingInWater;
            isPlayerSprintingInWater = swimming && movingInWater && sprintingInWater;
            if (!swimming) drowningAlertCooldown = 0f;
            if (changed) NotifyState();
        }

        private void ApplyPlayerDamage(float amount, bool notifyImmediate)
        {
            ApplyDamageCore(amount, notifyImmediate, fromDrowning: false);
        }

        private void ApplyDamageCore(float amount, bool notifyImmediate, bool fromDrowning)
        {
            if (amount <= 0f || activeEnding != GameEnding.None) return;
            lastDamageWasDrowning = fromDrowning;
            playerHealth = Mathf.Max(0f, playerHealth - amount);
            if (playerHealth <= 0f)
            {
                RaiseAlert(
                    fromDrowning
                        ? "HP habis! Kamu tenggelam karena kehabisan stamina renang."
                        : "HP habis! Paparan limbah B3/infeksi berakibat fatal.",
                    true);
                TriggerEnding(GameEnding.HealthFail);
                return;
            }
            if (notifyImmediate) NotifyState();
            else MarkStateDirty();
        }

        private void RecalculateWaterMetrics()
        {
            int count = TotalTrashInRiver;
            // Water rises only as the river fills past 3000 bundles (fatal 2.45 m at 8000); storm rain adds on top.
            currentWaterLevelY = fatalFloodWaterY * Mathf.Clamp01((count - RiverStartBundles) / 5000f) + rainRiseY;
            floodPressure = Mathf.Clamp01(Mathf.Max(0f, currentWaterLevelY) / fatalFloodWaterY);

            float trashClarity = Mathf.Clamp01(1f - count / (float)RiverCapacity);
            float gunungClarity = 1f - gunungSampahHealth;
            waterClarity = Mathf.Clamp(0.08f + trashClarity * 0.42f + gunungClarity * 0.50f, 0.05f, 1f);
        }

        private int GetCargoForClass(WasteClass wc) => wc switch
        {
            WasteClass.Medical => medicalCargo,
            WasteClass.Biohazard => biohazardCargo,
            _ => normalCargo
        };

        private void ClearCargoForClass(WasteClass wc)
        {
            switch (wc)
            {
                case WasteClass.Medical: medicalCargo = 0; break;
                case WasteClass.Biohazard: biohazardCargo = 0; break;
                default: normalCargo = 0; break;
            }
        }

        private void SyncCargoTotal()
        {
            cargoCount = normalCargo + medicalCargo + biohazardCargo;
        }

        private void ApplyTier(UpgradeTier tier)
        {
            StashCargo();
            switch (tier)
            {
                case UpgradeTier.Galah4m: galahUnlocked = true; break;
                // A new on-foot holder replaces the old one and takes its load, so nothing is stranded.
                case UpgradeTier.Sack: sackOwned = true; MoveLoad(KaliStorage.Holder.Hands, KaliStorage.Holder.Sack); break;
                // The gerobak replaces the sack and hands, so both loads move in.
                case UpgradeTier.Gerobak: gerobakOwned = true; MoveLoad(KaliStorage.Holder.Hands, KaliStorage.Holder.Gerobak); MoveLoad(KaliStorage.Holder.Sack, KaliStorage.Holder.Gerobak); break;
                case UpgradeTier.WoodenSampan: sampanUnlocked = true; break;
                case UpgradeTier.TrashBoom: trashBoomActive = true; break;
                // Owning the excavator does not touch the foot load; its hold starts empty and works only aboard.
                case UpgradeTier.AmphibiousExcavator: excavatorUnlocked = true; break;
                // Like the excavator, the truck bed starts empty and is the active hold only while driving.
                case UpgradeTier.TrukSampah: trukOwned = true; break;
            }
            LoadHolder();
        }

        // Call after anything that changes which holder is active.
        private void SyncHolder()
        {
            StashCargo();
            LoadHolder();
        }

        private void StashCargo()
        {
            for (int c = 0; c < 3; c++) storage.Remove(CargoHolder, (WasteClass)c, int.MaxValue);
            for (int c = 0; c < 3; c++) storage.Add(CargoHolder, (WasteClass)c, GetCargoForClass((WasteClass)c));
        }

        private void LoadHolder()
        {
            CargoHolder = KaliStorage.ActiveHolder(gerobakOwned, sackOwned, sampanUnlocked, excavatorUnlocked, inBoat, aboardExcavator, trukOwned, aboardTruk);
            normalCargo = storage.CountOf(CargoHolder, WasteClass.Normal);
            medicalCargo = storage.CountOf(CargoHolder, WasteClass.Medical);
            biohazardCargo = storage.CountOf(CargoHolder, WasteClass.Biohazard);
            cargoCapacity = KaliStorage.Capacity(CargoHolder);
            SyncCargoTotal();
        }

        private void MoveLoad(KaliStorage.Holder from, KaliStorage.Holder to)
        {
            for (int c = 0; c < 3; c++)
            {
                WasteClass wc = (WasteClass)c;
                storage.Remove(from, wc, storage.Add(to, wc, storage.CountOf(from, wc)));
            }
        }

        /// <summary>Waste waiting in the sampan hold.</summary>
        public int BoatLoad
        {
            get
            {
                if (CargoHolder == KaliStorage.Holder.Sampan) return cargoCount;
                int total = 0;
                for (int c = 0; c < 3; c++) total += storage.CountOf(KaliStorage.Holder.Sampan, (WasteClass)c);
                return total;
            }
        }

        // Load still in the parked excavator's hold (all waste classes).
        public int ExcavatorLoad =>
            storage.CountOf(KaliStorage.Holder.Excavator, WasteClass.Normal) + storage.CountOf(KaliStorage.Holder.Excavator, WasteClass.Medical)
            + storage.CountOf(KaliStorage.Holder.Excavator, WasteClass.Biohazard);

        // Truk Sampah (9 Dec): on foot, [E] at the truck tips your load into its bed; driving it, stations take the bed's load.
        public int TrukLoad =>
            storage.CountOf(KaliStorage.Holder.Truk, WasteClass.Normal) + storage.CountOf(KaliStorage.Holder.Truk, WasteClass.Medical)
            + storage.CountOf(KaliStorage.Holder.Truk, WasteClass.Biohazard);

        public bool CanLoadTruk => trukOwned && !aboardTruk && !aboardExcavator && !inBoat && cargoCount > 0
            && TrukLoad < KaliStorage.Capacity(KaliStorage.Holder.Truk);

        public int LoadTruk()
        {
            if (!CanLoadTruk || activeEnding != GameEnding.None) return 0;
            StashCargo();
            int before = TrukLoad;
            MoveLoad(CargoHolder, KaliStorage.Holder.Truk);
            LoadHolder();
            int moved = TrukLoad - before;
            if (moved <= 0) return 0;
            RaiseAlert($"Dimuat ke truk: {moved}. Bak truk {TrukLoad}/{KaliStorage.Capacity(KaliStorage.Holder.Truk)}.", false);
            NotifyState();
            return moved;
        }

        public bool CanUnloadExcavator => !aboardExcavator && cargoCount < cargoCapacity && ExcavatorLoad > 0;

        // [E] on foot at the excavator takes its load into the foot holder, as much as fits. Returns 0 when nothing moved.
        public int UnloadExcavator()
        {
            if (aboardExcavator || activeEnding != GameEnding.None) return 0;
            StashCargo();
            int before = cargoCount;
            MoveLoad(KaliStorage.Holder.Excavator, CargoHolder);
            LoadHolder();
            int moved = cargoCount - before;
            if (moved <= 0) return 0;
            RaiseAlert($"Muatan ekskavator diambil: {moved}.", false);
            NotifyState();
            return moved;
        }

        // R3-I1: [E] at a jetty carries the sampan load ashore, as much as the foot holder has room for.
        // ponytail: any jetty works; the sampan has no moored spot to walk back to.
        public int UnloadBoat()
        {
            if (isPlayerInBoat || activeEnding != GameEnding.None) return 0;
            StashCargo();
            int before = cargoCount;
            MoveLoad(KaliStorage.Holder.Sampan, CargoHolder);
            LoadHolder();
            int moved = cargoCount - before;
            if (moved <= 0) return 0;
            int left = BoatLoad;
            RaiseAlert($"Muatan sampan diambil: {moved}" + (left > 0 ? $" (masih {left} di sampan)." : "."), false);
            NotifyState();
            return moved;
        }

        private string BuildEndingDiagnosis(GameEnding ending) => ending switch
        {
            GameEnding.TrueSdgVictory => "Semua target SDG tercapai: Gunung Sampah berhasil dikeruk bersih tanpa membuang limbah ke laut. Pertahankan pemilahan di 3 stasiun!",
            GameEnding.PartialSurvival => "Badai Monsun berhasil dilewati, tetapi Gunung Sampah masih tersisa. Buka Pindad Excavator (Rp 1.589.000) atau alat #13+ untuk mengeruk Gunung Sampah hingga 0%!",
            GameEnding.CompromisedOceanFlush => "Pintu Air dibuka paksa saat krisis: desa selamat dari banjir, tetapi ribuan kg sampah mengalir ke laut. Turunkan level air lebih awal dengan Trash Boom & setoran rutin!",
            GameEnding.FloodFail => "Tinggi air sungai melampaui +2.45m karena penumpukan sampah. Pasang Trash Boom / Kampung Bins dan tahan [Q] saat Sell-Lock!",
            GameEnding.HealthFail => lastDamageWasDrowning
                ? "HP habis karena tenggelam setelah kehabisan stamina renang! Naik ke Dermaga, daratan, atau gunakan perahu untuk beristirahat."
                : $"HP habis akibat tusukan limbah medis atau paparan Biohazard >30 detik. Beli CAPIT #10 Capit Ular ({Rp(ToolCatalog.GetTool(10).UnlockRupiah)}) & segera setor ke Pos Medis B3 / Karantina!",
            _ => string.Empty
        };

        public SdgScorecard ComputeSdgScorecard()
        {
            bool sdg63 = waterClarity >= 0.55f && wrongDiscardCount <= 2 && pengepulHazardDumped == 0;
            bool sdg115 = activeEnding != GameEnding.FloodFail && activeEnding != GameEnding.HealthFail && communityTrust >= 40;
            bool sdg141 = activeEnding != GameEnding.CompromisedOceanFlush && flushedKg == 0 && gunungSampahHealth <= 0.01f;

            int score = 0;
            if (sdg63) score += 35;
            else if (waterClarity >= 0.35f) score += 15;
            if (sdg115) score += 30;
            else if (activeEnding != GameEnding.FloodFail) score += 10;
            if (sdg141) score += 35;
            else if (flushedKg == 0) score += 15;

            if (activeEnding == GameEnding.FloodFail || activeEnding == GameEnding.HealthFail) score = Mathf.Min(score, 35);
            if (activeEnding == GameEnding.CompromisedOceanFlush) score = Mathf.Min(score, 55);

            string rank = score >= 90 ? "S" : score >= 75 ? "A" : score >= 55 ? "B" : score >= 40 ? "C" : "F";
            string summary = $"Rank {rank} | SDG 6.3: {(sdg63 ? "PASS" : "FAIL")} | SDG 11.5: {(sdg115 ? "PASS" : "FAIL")} | SDG 14.1: {(sdg141 ? "PASS" : "FAIL")}";
            return new SdgScorecard(rank, sdg63, sdg115, sdg141, summary);
        }

        private void TriggerEnding(GameEnding ending)
        {
            activeEnding = ending;
            if (Application.isPlaying) KaliSave.Delete(); // a finished run is not continued
            LastEndingDiagnosis = BuildEndingDiagnosis(ending);
            // Wesley 6 Dec: a cutscene may play first (the victory medal scene). It calls FinishEnding when done.
            if (Application.isPlaying && EndingCutscene != null && EndingCutscene(ending, FinishEnding)) return;
            FinishEnding();
        }

        /// <summary>Set by a cutscene player. Return true to take over; then call the given action when the cutscene ends.</summary>
        public static Func<GameEnding, Action, bool> EndingCutscene;

        private void FinishEnding()
        {
            if (State == KaliGameState.Ended) return;
            SetState(KaliGameState.Ended);
            NotifyState();
            OnEndingTriggered?.Invoke(activeEnding);
            OnEndingWithDiagnosisTriggered?.Invoke(activeEnding, LastEndingDiagnosis);
        }

        public void RestartRun()
        {
            if (Application.isPlaying) KaliSave.Delete();
            KaliNpcDialogue.Restart();
            ResetRun();
            SetState(KaliGameState.Playing);
            RaiseAlert("Permainan diulang! Kumpulkan sampah dari sungai & setor ke stasiun yang tepat.", false);
            NotifyState();
        }

        private void ResetRun()
        {
            ResetStageState(targetCumulativeRupiah: 0, targetRupiah: 0, targetToolIdx: 1,
                galah: false, sampan: false, boom: false, bins: false, excavator: false, monsoon: false);
            monsoonCountdownRemaining = monsoonFirstStormDelay;
            ResetRiver();

            KaliRiverSweeper.Player.KaliPlayerController player = FindObjectOfType<KaliRiverSweeper.Player.KaliPlayerController>();
            if (player != null) player.ResetToInitialSpawn();
            OnRunReset?.Invoke();
        }

        private void RaiseAlert(string msg, bool isDanger)
        {
            lastStatusMessage = msg;
            OnHazardOrAlert?.Invoke(msg, isDanger);
        }

        private void MarkStateDirty()
        {
            stateDirty = true;
        }

        private void NotifyState()
        {
            stateDirty = false;
            notifyThrottleTimer = 0f;
            Shader.SetGlobalFloat(WaterClarityId, waterClarity);
            OnStateChanged?.Invoke();
        }

        private void ResetStageState(
            int targetCumulativeRupiah,
            int targetRupiah,
            int targetToolIdx,
            bool galah,
            bool sampan,
            bool boom,
            bool bins,
            bool excavator,
            bool monsoon)
        {
            activeEnding = GameEnding.None;
            LastEndingDiagnosis = string.Empty;
            SetWeather(monsoon);
            playerHealth = maxPlayerHealth;
            swimStamina = maxSwimStamina;
            extraJossUntil = -1f;
            isPlayerSwimming = false;
            isPlayerMovingInWater = false;
            isPlayerSprintingInWater = false;
            lowSwimStaminaWarned = false;
            drowningAlertCooldown = 0f;
            lastDamageWasDrowning = false;
            biohazardExposureTimer = 0f;
            rainRiseY = 0f;
            objPickup = objDeposit = objHazard = objTool = false;
            objHazardTimer = 0f;
            RefreshObjective();

            totalScooped = 0;
            plastik = apd = logam = 0;
            recycledKg = 0;
            flushedKg = 0;
            medicalWasteSecured = 0;
            biohazardWasteSecured = 0;
            infectionIncidents = 0;
            wrongDiscardCount = 0;
            totalFinesPaid = 0;
            unpaidFineDebt = 0;
            pengepulHazardDumped = 0;
            communityTrust = 40;
            isTrustAuditPenaltyActive = false;
            boomTimer = 0f;
            stormWarned = false;
            stormsSurvived = 0;
            crewLevel = 0;
            crewUpkeepTimer = crewWorkTimer = crewBundleCarry = crewMoneyCarry = crewPlasticCarry = 0f;
            crewUpkeepUnpaid = false;
            crewBlockAlert = string.Empty;
            nextEmergencyTriageTime = 0f;

            cumulativeEarnings = targetCumulativeRupiah;
            rupiah = targetRupiah;
            highestUnlockedToolIndex = ToolCatalog.GetHighestUnlockedIndex(cumulativeEarnings);
            for (int i = 0; i < HotbarSize; i++) hotbar[i] = 0;
            hotbar[0] = Mathf.Clamp(targetToolIdx, 1, 20);
            activeSlot = 0;
            equippedToolIndex = hotbar[0];
            OnHotbarChanged?.Invoke();
            galahUnlocked = galah;
            sampanUnlocked = sampan;
            trashBoomActive = boom;
            kampungBinsInstalled = bins;
            excavatorUnlocked = excavator;
            sackOwned = false;
            gerobakOwned = false;
            trukOwned = false;
            inBoat = false;
            aboardExcavator = false;
            aboardTruk = false;
            storage = new KaliStorage(); // every holder empties
            LoadHolder();
            OnEquippedToolChanged?.Invoke(EquippedTool);
        }

        private static void RestoreAllGunungNodes()
        {
            foreach (GunungNodeController node in FindObjectsOfType<GunungNodeController>(true))
            {
                node.Restore();
            }
        }
    }
}
