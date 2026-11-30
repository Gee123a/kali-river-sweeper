using System.Collections.Generic;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;
using UnityEngine;

namespace KaliRiverSweeper.Audio
{
    /// <summary>
    /// Event-driven audio director for KALI: Indonesian River Sweeper.
    /// Subscribes to RiverGameManager.Instance events (no per-frame gameplay polling) and drives:
    /// - BGM loop (BGM_KalimasTheme)
    /// - Calm river vs monsoon storm ambience crossfade (OnWeatherChanged)
    /// - Siaga 2/1 flood warning siren (OnStateChanged)
    /// - Accelerating Biohazard Geiger ticks while carrying biohazard cargo
    /// - Water splash, Gunung avalanche, tool unlock/equip, station pass/fine, hazard sting, ending & NPC/quest cues.
    /// - Paper foley for UI (KaliCues), putting trash away, swimming, footsteps by surface.
    /// - Boat engine, dense trash bed, village voice barks and kids laughter.
    /// </summary>
    public sealed class KaliAudioDirector : MonoBehaviour
    {
        public static KaliAudioDirector Instance { get; private set; }

        [Header("Ambience & BGM Clips")]
        public AudioClip bgmKalimasTheme;
        public AudioClip ambRiverCalm;
        public AudioClip ambMonsoonStorm;
        public AudioClip ambBoatEngine;
        public AudioClip ambTrashDense;

        [Header("Gameplay & Alert SFX")]
        public AudioClip sfxWaterSplash;
        public AudioClip sfxScoopBig;
        public AudioClip sfxGunungAvalanche;
        public AudioClip sfxSirenSiaga;
        public AudioClip sfxBiohazardGeiger;
        public AudioClip sfxMedicalPrickAlert;
        public AudioClip sfxDangerBeep;
        public AudioClip sfxDump;
        public AudioClip sfxPurchase;
        public AudioClip sfxStationPass;
        public AudioClip sfxStationFineBuzzer;
        public AudioClip sfxToolUnlockFanfare;
        public AudioClip sfxEquipClick;
        public AudioClip sfxVictorySdg;
        public AudioClip sfxEndingFail;

        [Header("Paper Foley UI (KaliCue order)")]
        public AudioClip[] cueClips;

        [Header("Swimming")]
        public AudioClip sfxSwimStroke;
        public AudioClip sfxSwimTread;
        public AudioClip sfxSwimEnter;
        public AudioClip sfxSwimExit;

        [Header("Putting Trash Away")]
        public AudioClip sfxDepositNormal;
        public AudioClip sfxDepositMedical;
        public AudioClip sfxDepositBio;
        public AudioClip sfxPayoutCoins;

        [Header("Footsteps (3 per surface)")]
        public AudioClip[] stepGrass;
        public AudioClip[] stepDirt;
        public AudioClip[] stepWood;
        public AudioClip[] stepConcrete;
        public AudioClip[] stepWading;
        public AudioClip[] stepBoat;

        [Header("Vehicles")]
        public AudioClip sfxExcavatorEngine; // generated, not wired yet
        public AudioClip sfxTruckEngine;     // generated, not wired yet

        [Header("Village, Voice & Kids")]
        public AudioClip sfxNpcTalkBlip;
        public AudioClip sfxQuestComplete;
        public AudioClip voStorm;
        public AudioClip voBark1;
        public AudioClip voBark2;
        public AudioClip voBark3;
        public AudioClip voBark4;
        public AudioClip sfxKidsLaugh;
        public AudioClip sfxKidsCheer;

        [Header("Mix Levels")]
        [Range(0f, 1f)] public float bgmVolume = 0.28f;
        [Range(0f, 1f)] public float ambienceVolume = 0.45f;
        [Range(0f, 1f)] public float sfxVolume = 0.75f;
        [Range(0f, 1f)] public float sirenVolume = 0.42f;

        private AudioSource bgmSource;
        private AudioSource calmSource;
        private AudioSource stormSource;
        private AudioSource sirenSource;
        private AudioSource sfxSource;
        private AudioSource voiceSource; // fixed pitch 1; keeps VO/jingles off the pitch-varied sfxSource
        private AudioSource boatSource;
        private AudioSource trashSource;
        private AudioSource uiSource;      // paper foley; keeps playing if the listener is paused
        private AudioSource foleySource;   // footsteps and swimming
        private AudioSource depositSource; // its count-scaled pitch must survive the same-frame receipt sound

        private RiverGameManager manager;
        private KaliPlayerController player;
        private KaliMinimap minimap;
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private float swimTimer;
        private bool wasSwimming;
        private bool wasMovingInWater;
        // Resolved in LateUpdate: a UI cue in the same frame (shop Stamp / Refuse / CardFlip) replaces these.
        private int lastCueFrame = -1;
        private bool pendingEquip;
        private bool pendingPurchase;
        private bool pendingDanger;
        private Camera cam;
        private readonly List<KaliAmbientNpc> kids = new List<KaliAmbientNpc>();
        private float subscribeRetryTimer;
        private float stormBlend;
        private float targetStormBlend;
        private bool stormActive;
        private bool sirenActive;
        private float sirenTargetVolume;
        private bool geigerActive;
        private float geigerInterval = 0.8f;
        private float geigerTimer;
        private Vector3 lastPlayerPos;
        private float playerSpeed;
        private float footstepTimer;
        private bool kidsNearCamera;
        private float kidLaughTimer = 10f;
        private float lastDangerBeepTime = -10f;
        private int lastPrickFrame = -1;
        private float pendingBarkTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            bgmSource = CreateSource("BGM_Source", loop: true, volume: bgmVolume * KaliSettings.MusicVolume);
            calmSource = CreateSource("AMB_CalmSource", loop: true, volume: ambienceVolume);
            stormSource = CreateSource("AMB_StormSource", loop: true, volume: 0f);
            sirenSource = CreateSource("SFX_SirenSource", loop: true, volume: 0f);
            sfxSource = CreateSource("SFX_OneShotSource", loop: false, volume: 1f);
            voiceSource = CreateSource("VO_VoiceSource", loop: false, volume: 1f);
            voiceSource.pitch = 1f;
            boatSource = CreateSource("AMB_BoatSource", loop: true, volume: 0f);
            trashSource = CreateSource("AMB_TrashSource", loop: true, volume: 0f);
            uiSource = CreateSource("SFX_UiSource", loop: false, volume: 1f);
            uiSource.ignoreListenerPause = true;
            foleySource = CreateSource("SFX_FoleySource", loop: false, volume: 1f);
            depositSource = CreateSource("SFX_DepositSource", loop: false, volume: 1f);

            StartLoop(bgmSource, bgmKalimasTheme);
            StartLoop(calmSource, ambRiverCalm);
            StartLoop(stormSource, ambMonsoonStorm);
            StartLoop(boatSource, ambBoatEngine);
            StartLoop(trashSource, ambTrashDense);
            if (sfxSirenSiaga != null) sirenSource.clip = sfxSirenSiaga;
        }

        // Pause menu music slider; bgmVolume stays the designed level.
        public void ApplyMusicVolume()
        {
            if (bgmSource != null) bgmSource.volume = bgmVolume * KaliSettings.MusicVolume;
        }

        private void OnEnable()
        {
            KaliNpcInteractable.OnSpoke += HandleNpcSpoke;
            KaliQuestManager.OnQuestCompleted += HandleQuestCompleted;
            TrySubscribeManager();
        }

        private void Start()
        {
            TrySubscribeManager();
        }

        private void OnDisable()
        {
            KaliNpcInteractable.OnSpoke -= HandleNpcSpoke;
            KaliQuestManager.OnQuestCompleted -= HandleQuestCompleted;

            if (manager != null)
            {
                manager.OnStateChanged -= HandleStateChanged;
                manager.OnWeatherChanged -= HandleWeatherChanged;
                manager.OnWaterSplash -= HandleWaterSplash;
                manager.OnGunungTierBreached -= HandleGunungTierBreached;
                manager.OnEquippedToolChanged -= HandleEquippedToolChanged;
                manager.OnHazardOrAlert -= HandleHazardOrAlert;
                manager.OnStationAuditReceipt -= HandleStationAuditReceipt;
                manager.OnEndingTriggered -= HandleEndingTriggered;
                manager.OnMedicalPrick -= HandleMedicalPrick;
                manager.OnCargoDumped -= HandleCargoDumped;
                manager.OnPurchase -= HandlePurchase;
                manager.OnBundlesGrabbed -= HandleBundlesGrabbed;
                manager.OnWasteDeposited -= HandleWasteDeposited;
                manager.OnRunReset -= HandleRunReset;
                manager = null;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Scene lookups run at most every 0.5 s; everything else is cached.
            subscribeRetryTimer -= dt;
            if (subscribeRetryTimer <= 0f)
            {
                subscribeRetryTimer = 0.5f;
                TrySubscribeManager();
                RefreshSceneRefs();
            }

            // Smooth calm <-> monsoon storm ambience crossfade
            if (!Mathf.Approximately(stormBlend, targetStormBlend))
            {
                stormBlend = Mathf.MoveTowards(stormBlend, targetStormBlend, dt * 0.7f);
                if (calmSource != null) calmSource.volume = ambienceVolume * (1f - stormBlend * 0.65f);
                if (stormSource != null) stormSource.volume = ambienceVolume * stormBlend;
            }

            // Smooth Siaga 2/1 siren fade
            if (sirenSource != null)
            {
                float target = sirenActive ? sirenTargetVolume : 0f;
                sirenSource.volume = Mathf.MoveTowards(sirenSource.volume, target, dt * 1.5f);
                if (sirenSource.volume > 0.01f && !sirenSource.isPlaying && sirenSource.clip != null)
                {
                    sirenSource.Play();
                }
                else if (sirenSource.volume <= 0.005f && sirenSource.isPlaying)
                {
                    sirenSource.Stop();
                }
            }

            // Accelerating Biohazard Geiger clicks while carrying biohazard cargo
            if (geigerActive && sfxBiohazardGeiger != null && sfxSource != null)
            {
                geigerTimer -= Time.deltaTime;
                if (geigerTimer <= 0f)
                {
                    geigerTimer = geigerInterval;
                    sfxSource.pitch = Random.Range(0.95f, 1.08f);
                    sfxSource.PlayOneShot(sfxBiohazardGeiger, sfxVolume * 0.325f); // half of the old level
                }
            }

            UpdatePlayerMotion();
            UpdateFootsteps();
            UpdateSwimming();
            UpdateBoatAndTrash(dt);
            UpdateKidLaughter();
            UpdatePendingBark();
        }

        private void LateUpdate()
        {
            if (lastCueFrame != Time.frameCount)
            {
                // A purchase also equips the tool: one sound is enough.
                if (pendingPurchase) PlayOn(uiSource, sfxPurchase, 0.9f, Random.Range(0.96f, 1.04f));
                else if (pendingEquip) PlayOn(uiSource, sfxEquipClick, 0.7f, Random.Range(0.93f, 1.07f));
                if (pendingDanger) PlayOneShot(sfxDangerBeep, 0.8f, 1f);
            }
            pendingPurchase = pendingEquip = pendingDanger = false;
        }

        internal void PlayCue(KaliCue cue)
        {
            int index = (int)cue;
            if (cueClips == null || index < 0 || index >= cueClips.Length) return;
            lastCueFrame = Time.frameCount;
            PlayOn(uiSource, cueClips[index], cue == KaliCue.Tick ? 0.65f : 0.85f, Random.Range(0.95f, 1.05f));
        }

        public void PlayNpcTalkBlip()
        {
            PlayOneShot(sfxNpcTalkBlip, 0.7f, Random.Range(0.92f, 1.12f));
        }

        public void PlayQuestComplete()
        {
            PlayVoice(sfxQuestComplete, 0.95f);
        }

        private void TrySubscribeManager()
        {
            if (manager != null || RiverGameManager.Instance == null) return;

            manager = RiverGameManager.Instance;
            manager.OnStateChanged += HandleStateChanged;
            manager.OnWeatherChanged += HandleWeatherChanged;
            manager.OnWaterSplash += HandleWaterSplash;
            manager.OnGunungTierBreached += HandleGunungTierBreached;
            manager.OnEquippedToolChanged += HandleEquippedToolChanged;
            manager.OnHazardOrAlert += HandleHazardOrAlert;
            manager.OnStationAuditReceipt += HandleStationAuditReceipt;
            manager.OnEndingTriggered += HandleEndingTriggered;
            manager.OnMedicalPrick += HandleMedicalPrick;
            manager.OnCargoDumped += HandleCargoDumped;
            manager.OnPurchase += HandlePurchase;
            manager.OnBundlesGrabbed += HandleBundlesGrabbed;
            manager.OnWasteDeposited += HandleWasteDeposited;
            manager.OnRunReset += HandleRunReset;
            wasSwimming = manager.isPlayerSwimming;

            HandleWeatherChanged(manager.isMonsoonStorm);
            HandleStateChanged();
        }

        private void RefreshSceneRefs()
        {
            if (player == null)
            {
                player = FindObjectOfType<KaliPlayerController>();
                if (player != null) lastPlayerPos = player.transform.position;
            }
            if (cam == null) cam = Camera.main;
            if (minimap == null) minimap = FindObjectOfType<KaliMinimap>(true);
            if (kids.Count == 0)
            {
                foreach (KaliAmbientNpc npc in FindObjectsOfType<KaliAmbientNpc>())
                {
                    if (npc.role == AmbientNpcRole.Kids) kids.Add(npc);
                }
            }

            kidsNearCamera = false;
            if (cam != null)
            {
                Vector3 camPos = cam.transform.position;
                for (int i = 0; i < kids.Count; i++)
                {
                    if (kids[i] != null && (kids[i].transform.position - camPos).sqrMagnitude <= 18f * 18f)
                    {
                        kidsNearCamera = true;
                        break;
                    }
                }
            }
        }

        private void HandleStateChanged()
        {
            if (manager == null) return;

            bool ended = manager.activeEnding != GameEnding.None;
            sirenActive = !ended && manager.SiagaLevel <= 2;
            sirenTargetVolume = manager.SiagaLevel == 1 ? sirenVolume : sirenVolume * 0.55f;

            geigerActive = !ended && manager.biohazardCargo > 0;
            if (geigerActive)
            {
                float graceRatio = manager.biohazardGraceSeconds > 0f
                    ? Mathf.Clamp01(manager.BiohazardGraceRemaining / manager.biohazardGraceSeconds)
                    : 0f;
                geigerInterval = Mathf.Lerp(0.18f, 0.90f, graceRatio);
            }
        }

        // A new run pulls the player out of the water: that is not a climb-out.
        private void HandleRunReset() => wasSwimming = false;

        private void HandleWeatherChanged(bool isMonsoonStorm)
        {
            if (isMonsoonStorm && !stormActive) PlayVoice(voStorm, 0.95f);
            stormActive = isMonsoonStorm;
            targetStormBlend = isMonsoonStorm ? 1f : 0f;
        }

        private void HandleWaterSplash(Vector3 worldPos)
        {
            // Swim entry and strokes fire this at the player's own position: UpdateSwimming voices those.
            if (player != null && player.IsSwimming)
            {
                Vector3 offset = worldPos - player.transform.position;
                if (offset.x * offset.x + offset.z * offset.z < 0.25f) return;
            }
            // Fires every ~0.5 s from boat movement too, so it stays a light splash only.
            PlayOneShot(sfxWaterSplash, 0.85f, Random.Range(0.90f, 1.10f));
        }

        private void HandleBundlesGrabbed(WasteClass wasteClass, int count, Vector3 aimPoint)
        {
            if (count < 10) return;
            // Bigger scoops sound lower.
            float pitch = Mathf.Clamp(1.1f - count / 400f, 0.75f, 1.05f);
            PlayOneShot(sfxScoopBig, 0.9f, pitch);
        }

        private void HandleGunungTierBreached(Vector3 worldPos)
        {
            PlayOneShot(sfxGunungAvalanche, 1f, Random.Range(0.94f, 1.04f));
        }

        private void HandleEquippedToolChanged(ToolDefinition tool)
        {
            pendingEquip = true;
        }

        private void HandleMedicalPrick()
        {
            lastPrickFrame = Time.frameCount;
            PlayOneShot(sfxMedicalPrickAlert, 0.8f, 1f);
        }

        private void HandleHazardOrAlert(string msg, bool isDanger)
        {
            // Rate-limited beep; skipped on the same frame as a needle prick.
            if (!isDanger || Time.frameCount == lastPrickFrame) return;
            if (Time.unscaledTime - lastDangerBeepTime < 8f) return;
            lastDangerBeepTime = Time.unscaledTime;
            pendingDanger = true;
        }

        private void HandleCargoDumped(int bundles)
        {
            PlayOneShot(sfxDump, 0.9f, Random.Range(0.94f, 1.04f));
        }

        private void HandlePurchase(string purchase)
        {
            pendingPurchase = true;
        }

        private void HandleStationAuditReceipt(StationAuditReceipt receipt)
        {
            if (manager != null && manager.IsPayingDrop)
            {
                PlayOn(uiSource, sfxPayoutCoins, 0.85f, Random.Range(0.95f, 1.06f));
            }
            else if (receipt.IsPass)
            {
                PlayOn(uiSource, sfxStationPass, 0.9f, Random.Range(0.97f, 1.03f));
            }
            else
            {
                PlayOn(uiSource, sfxStationFineBuzzer, 0.95f, Random.Range(0.97f, 1.03f));
            }
        }

        private void HandleWasteDeposited(WasteClass wasteClass, int count)
        {
            AudioClip clip = wasteClass == WasteClass.Medical ? sfxDepositMedical
                : wasteClass == WasteClass.Biohazard ? sfxDepositBio : sfxDepositNormal;
            // A bigger load lands louder and lower.
            float size = Mathf.Clamp01(count / 40f);
            PlayOn(depositSource, clip, Mathf.Lerp(0.65f, 1f, size), Mathf.Lerp(1.08f, 0.9f, size) * Random.Range(0.97f, 1.03f));
        }

        private void HandleEndingTriggered(GameEnding ending)
        {
            sirenActive = false;
            geigerActive = false;

            bool goodEnding = ending == GameEnding.TrueSdgVictory || ending == GameEnding.PartialSurvival;
            PlayVoice(goodEnding ? sfxVictorySdg : sfxEndingFail, 1f);
        }

        private void HandleNpcSpoke(KaliNpcInteractable npc, string line)
        {
            PlayNpcTalkBlip();
            pendingBarkTimer = 0.3f;
        }

        private void HandleQuestCompleted(string questId)
        {
            PlayQuestComplete();
            PlayVoice(sfxKidsCheer, 0.6f);
        }

        private void UpdatePlayerMotion()
        {
            if (player == null) return;
            Vector3 pos = player.transform.position;
            float dt = Time.deltaTime;
            // Capped so a teleport (run restart) does not read as a sprint.
            Vector3 moved = pos - lastPlayerPos;
            moved.y = 0f; // a jump on the spot is not a step
            playerSpeed = dt > 0f ? Mathf.Min(moved.magnitude / dt, 12f) : 0f;
            lastPlayerPos = pos;
        }

        private void UpdateFootsteps()
        {
            bool inBoat = player != null && player.IsInBoat;
            // The river current drifts an idle boat at up to 1 m/s, so the hull only knocks above that.
            if (player == null || player.IsSwimming || player.IsFreeCam || playerSpeed < (inBoat ? 1.4f : 0.6f))
            {
                footstepTimer = 0f;
                return;
            }

            footstepTimer -= Time.deltaTime;
            if (footstepTimer > 0f) return;

            FootSurface surface = FootSurface.Boat;
            if (!inBoat && !TryGetGroundSurface(out surface)) return; // airborne: step as soon as the player lands
            footstepTimer = inBoat ? 0.85f : surface == FootSurface.Wading ? 0.55f : 0.45f;

            AudioClip[] clips = StepClips(surface);
            if (clips == null || clips.Length == 0) return;
            PlayOn(foleySource, clips[Random.Range(0, clips.Length)], Random.Range(0.4f, 0.52f), Random.Range(0.92f, 1.08f));
        }

        private bool TryGetGroundSurface(out FootSurface surface)
        {
            Transform body = player.transform;
            int count = Physics.RaycastNonAlloc(body.position, Vector3.down, groundHits, 1.6f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < count; i++)
            {
                if (groundHits[i].collider.transform.IsChildOf(body)) continue;
                if (best < 0 || groundHits[i].distance < groundHits[best].distance) best = i;
            }

            surface = FootSurface.Grass;
            if (best < 0) return false;
            surface = KaliFootSurfaces.Classify(groundHits[best].collider.transform, groundHits[best].point,
                manager != null ? manager.currentWaterLevelY : float.NegativeInfinity,
                minimap != null ? minimap.paths : null);
            return true;
        }

        private AudioClip[] StepClips(FootSurface surface)
        {
            switch (surface)
            {
                case FootSurface.Dirt: return stepDirt;
                case FootSurface.Wood: return stepWood;
                case FootSurface.Concrete: return stepConcrete;
                case FootSurface.Wading: return stepWading;
                case FootSurface.Boat: return stepBoat;
                default: return stepGrass;
            }
        }

        private void UpdateSwimming()
        {
            if (manager == null) return;

            bool swimming = manager.isPlayerSwimming;
            if (swimming != wasSwimming)
            {
                wasSwimming = swimming;
                wasMovingInWater = false;
                swimTimer = 0.55f; // let the splash finish before the first stroke
                PlayOn(foleySource, swimming ? sfxSwimEnter : sfxSwimExit, swimming ? 0.9f : 0.65f, Random.Range(0.94f, 1.06f));
            }
            if (!swimming) return;

            bool moving = manager.isPlayerMovingInWater;
            if (moving != wasMovingInWater)
            {
                wasMovingInWater = moving;
                if (moving) swimTimer = Mathf.Min(swimTimer, 0.2f);
            }

            swimTimer -= Time.deltaTime;
            if (swimTimer > 0f) return;

            bool sprinting = manager.isPlayerSprintingInWater;
            swimTimer = !moving ? 1.4f : sprinting ? 0.5f : 0.8f;
            float volume = !moving ? 0.35f : sprinting ? 0.75f : 0.6f;
            PlayOn(foleySource, moving ? sfxSwimStroke : sfxSwimTread, volume * Random.Range(0.85f, 1.05f), Random.Range(0.9f, 1.1f));
        }

        private void UpdateBoatAndTrash(float dt)
        {
            float boatTarget = 0f;
            if (manager != null && manager.isPlayerInBoat)
            {
                boatTarget = ambienceVolume * Mathf.Lerp(0.18f, 0.8f, Mathf.Clamp01(playerSpeed / 8f));
            }
            if (boatSource != null) boatSource.volume = Mathf.MoveTowards(boatSource.volume, boatTarget, dt * 1.5f);

            float trashTarget = 0f;
            if (manager != null)
            {
                float fill = Mathf.Clamp01(manager.TotalTrashInRiver / (float)RiverGameManager.RiverCapacity);
                trashTarget = ambienceVolume * 0.9f * fill;
            }
            if (trashSource != null) trashSource.volume = Mathf.MoveTowards(trashSource.volume, trashTarget, dt * 0.5f);
        }

        private void UpdateKidLaughter()
        {
            if (!kidsNearCamera || manager == null || manager.isMonsoonStorm) return;

            kidLaughTimer -= Time.deltaTime;
            if (kidLaughTimer > 0f) return;
            kidLaughTimer = Random.Range(16f, 30f);
            PlayOneShot(sfxKidsLaugh, 0.55f, Random.Range(0.95f, 1.08f));
        }

        private void UpdatePendingBark()
        {
            if (pendingBarkTimer <= 0f) return;

            pendingBarkTimer -= Time.deltaTime;
            if (pendingBarkTimer > 0f) return;
            PlayVoice(PickBark(), 0.8f);
        }

        private AudioClip PickBark()
        {
            switch (Random.Range(0, 4))
            {
                case 0: return voBark1;
                case 1: return voBark2;
                case 2: return voBark3;
                default: return voBark4;
            }
        }

        private void PlayOneShot(AudioClip clip, float scale, float pitch)
        {
            PlayOn(sfxSource, clip, scale, pitch);
        }

        private void PlayOn(AudioSource source, AudioClip clip, float scale, float pitch)
        {
            if (clip == null || source == null) return;
            source.pitch = pitch;
            source.PlayOneShot(clip, sfxVolume * scale);
        }

        private void PlayVoice(AudioClip clip, float scale)
        {
            if (clip == null || voiceSource == null) return;
            voiceSource.PlayOneShot(clip, sfxVolume * scale);
        }

        private AudioSource CreateSource(string childName, bool loop, float volume)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = volume;
            return src;
        }

        private static void StartLoop(AudioSource src, AudioClip clip)
        {
            if (src == null || clip == null) return;
            src.clip = clip;
            src.Play();
        }
    }
}
