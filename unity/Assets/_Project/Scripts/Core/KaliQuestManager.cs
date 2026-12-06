using System;
using System.Collections.Generic;
using UnityEngine;
using KaliRiverSweeper.Player;
using static KaliRiverSweeper.Core.KaliQuestCatalog;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Mini quests (PROGRESSION_REDESIGN section 5). Handlers and Tick are public so edit-mode tests can drive them.
    /// Nothing acts unless gm.State is Playing. At most one normal quest plus the storm quest are active.
    /// </summary>
    public sealed class KaliQuestManager : MonoBehaviour
    {
        public const float BallSpeed = 2.0f;      // m/s along +Z for the first ball
        public const float BallSpeedStep = 0.5f;  // each further ball is this much faster
        public const float BallFloatY = 0.06f;    // same float offset as RiverFlowBuoyancy
        public const float ReachMeters = 3f;
        public const float RescueSeconds = 3f;  // Evakuasi: stay with a child this long to get them out
        public const float CallMeters = 10f;    // Evakuasi: a child calls out to a player this close
        public const string CallLine = "Tolong! Dekati aku!";
        public const float BallLeadMeters = 12f; // the next ball appears this far downstream of the player
        public const float GrabRadius = 8f;
        public const float MarkerHeight = 2.6f;
        private const float PlayerLookupSeconds = 1f;

        public static KaliQuestManager Instance { get; private set; }
        public static event Action<string> OnQuestStarted, OnQuestProgress, OnQuestCompleted, OnQuestFailed;

        // Set by KaliQuestSetup (serialized so they survive scene save).
        [SerializeField] private string[] giverGroupIds = new string[0];
        [SerializeField] private Transform[] giverTransforms = new Transform[0];
        [SerializeField] private GameObject questMarker;

        public Transform player; // resolved lazily in Tick; tests assign it

        private readonly bool[] done = new bool[All.Length];
        private readonly float[] timeLeft = new float[All.Length];
        private readonly int[] progress = new int[All.Length];
        private readonly List<Transform> kids = new List<Transform>(); // Evakuasi targets
        private int normalIndex = -1, stormIndex = -1;
        private int stage;             // Jarum: 0 grab medis, 1 deliver
        private readonly int[] stationCount = new int[3]; // Belajar: clean bundles per station (B, M, K)
        private int pricks;            // Jarum
        private readonly List<Transform> reachedKids = new List<Transform>(); // Evakuasi
        private float rescueTimer;
        private int rescueCountdown;                                         // whole seconds last announced
        private readonly HashSet<Transform> calledKids = new HashSet<Transform>(); // kids that already called out
        private int recycledSnapshot;  // RiverGameManager.recycledKg after the last receipt
        private Transform rescueKid;   // Evakuasi: the child the dwell timer is running for
        private Vector3 anchor;        // Jarum / Kail spawn point
        private GameObject ball;       // Bola Hanyut
        private float lookupCooldown;
        private RiverGameManager subscribed;
        private readonly List<GameObject> extraMarkers = new List<GameObject>(); // one "!" per further giver

        public GameObject Ball => ball;
        public GameObject Marker => questMarker;
        public bool IsActive(int index) => normalIndex == index || stormIndex == index;
        public bool IsDone(int index) => done[index];

        private static RiverGameManager Gm => RiverGameManager.Instance;
        private static bool Playing(RiverGameManager gm) => gm != null && gm.State == KaliGameState.Playing;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            subscribed = RiverGameManager.Instance;
            if (subscribed != null)
            {
                subscribed.OnStationAuditReceipt += OnReceipt;
                subscribed.OnBundlesGrabbed += OnGrabbed;
                subscribed.OnMedicalPrick += OnMedicalPrick;
                subscribed.OnWeatherChanged += OnWeather;
                subscribed.OnRunReset += ResetRun;
                subscribed.OnCargoDumped += OnDumped;
                recycledSnapshot = subscribed.recycledKg;
            }
            KaliNpcInteractable.OnSpoke += OnNpcSpoke;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (subscribed != null)
            {
                subscribed.OnStationAuditReceipt -= OnReceipt;
                subscribed.OnBundlesGrabbed -= OnGrabbed;
                subscribed.OnMedicalPrick -= OnMedicalPrick;
                subscribed.OnWeatherChanged -= OnWeather;
                subscribed.OnRunReset -= ResetRun;
                subscribed.OnCargoDumped -= OnDumped;
            }
            KaliNpcInteractable.OnSpoke -= OnNpcSpoke;
            if (Instance == this) Instance = null;
            ClearBall();
        }

        public void Configure(string[] groups, Transform[] anchors, GameObject marker)
        {
            giverGroupIds = groups;
            giverTransforms = anchors;
            questMarker = marker;
        }

        public Transform GiverTransform(string groupId)
        {
            for (int i = 0; i < giverGroupIds.Length && i < giverTransforms.Length; i++)
            {
                if (giverGroupIds[i] == groupId) return giverTransforms[i];
            }
            return null;
        }

        public string ProgressText(int i)
        {
            switch (i)
            {
                case Belajar: return $"Bank {stationCount[0]}  Medis {stationCount[1]}  Karantina {stationCount[2]}  (min {BelajarPerStation})";
                case Jarum: return (stage == 0 ? $"{progress[i]}/{GoalOf(i)} medis diambil" : "antar ke Pos Medis") + $"  tertusuk {pricks}/{JarumAllowedPricks}";
                case Kail: return $"{progress[i]}/{GoalOf(i)} diangkat";
                case Bola: return $"{progress[i]}/{GoalOf(i)} bola";
                case Gotong: return $"{progress[i]}/{GoalOf(i)} tersortir";
                default: return $"{progress[i]}/{GoalOf(i)} anak" + (rescueTimer > 0f ? $"  menolong {Mathf.CeilToInt(RescueSeconds - rescueTimer)}s" : "");
            }
        }

        public void Tick(float dt)
        {
            RiverGameManager gm = Gm;
            if (!Playing(gm))
            {
                RefreshMarker(false);
                return;
            }
            RefreshMarker(true);

            if (player == null && (lookupCooldown -= dt) <= 0f)
            {
                lookupCooldown = PlayerLookupSeconds;
                KaliPlayerController found = FindObjectOfType<KaliPlayerController>();
                if (found != null) player = found.transform;
            }

            for (int i = 0; i < All.Length; i++)
            {
                if (!IsActive(i) || All[i].TimeLimit <= 0f) continue;
                timeLeft[i] -= dt;
                if (timeLeft[i] <= 0f) Fail(i, "Waktu habis.");
            }

            if (ball != null) MoveBall(gm, dt);

            if (IsActive(Evakuasi) && player != null) ReachKids(player.position, dt);
        }

        // [E] on a giver starts its quest if it is available. Es teh seller is not a giver.
        public void OnNpcSpoke(KaliNpcInteractable npc, string line)
        {
            if (npc == null || npc.isEsTehSeller || !Playing(Gm)) return;
            KaliAmbientNpc ambient = npc.GetComponent<KaliAmbientNpc>();
            if (ambient == null) return;

            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Trigger == KaliQuestTrigger.Talk && All[i].GiverGroup == ambient.groupId && CanStart(i))
                {
                    BeginQuest(i);
                    return;
                }
            }
        }

        // Each clean pass adds 5 kg per bundle to recycledKg before its receipt fires, so the delta is the bundle count.
        // ponytail: reuses that bookkeeping instead of changing RiverGameManager to pass a count.
        public void OnReceipt(StationAuditReceipt receipt)
        {
            RiverGameManager gm = Gm;
            if (gm == null) return;
            int bundles = (gm.recycledKg - recycledSnapshot) / 5;
            recycledSnapshot = gm.recycledKg;
            if (gm.IsPayingDrop) return; // counted by OnDropDeposit
            CountDelivery(receipt.Station, bundles, receipt.IsPass);
        }

        // Waste put in a drop box counts right away, so a pickup arriving after a deadline cannot fail a quest.
        public void OnDropDeposit(DiscardStationType station, int bundles)
        {
            if (Gm != null && bundles > 0) CountDelivery(station, bundles, true);
        }

        private void CountDelivery(DiscardStationType station, int bundles, bool pass)
        {
            RiverGameManager gm = Gm;
            // Jarum: medis left the cargo somewhere other than Pos Medis, so the delivery is no longer possible.
            if (normalIndex == Jarum && station != DiscardStationType.PosMedisB3 && gm.medicalCargo == 0) ResetJarum();
            if (!Playing(gm) || !pass) return;

            if (normalIndex == Belajar)
            {
                int slot = StationSlot(station);
                if (slot >= 0 && bundles > 0)
                {
                    stationCount[slot] += bundles;
                    int total = 0;
                    foreach (int c in stationCount) total += Mathf.Min(c, BelajarPerStation);
                    progress[Belajar] = total;
                    OnQuestProgress?.Invoke(ProgressText(Belajar));
                    if (total >= GoalOf(Belajar)) Complete(Belajar);
                }
            }

            if (normalIndex == Jarum && stage == 1 && station == DiscardStationType.PosMedisB3)
            {
                Complete(Jarum);
            }

            if (normalIndex == Gotong && station != DiscardStationType.GudangPengepul && bundles > 0)
            {
                progress[Gotong] = Mathf.Min(GoalOf(Gotong), progress[Gotong] + bundles);
                OnQuestProgress?.Invoke(ProgressText(Gotong));
                if (progress[Gotong] >= GoalOf(Gotong)) Complete(Gotong);
            }
        }

        public void OnGrabbed(WasteClass wasteClass, int count, Vector3 aim)
        {
            if (count <= 0 || !Playing(Gm)) return;

            if (normalIndex == Jarum && stage == 0 && wasteClass == WasteClass.Medical && HorizontalDistance(aim, anchor) <= GrabRadius)
            {
                progress[Jarum] = Mathf.Min(GoalOf(Jarum), progress[Jarum] + count);
                OnQuestProgress?.Invoke(ProgressText(Jarum));
                if (progress[Jarum] >= GoalOf(Jarum))
                {
                    stage = 1;
                    Gm.NotifyInfo("Medis sudah di tangan. Antar ke Pos Medis tanpa tertusuk.");
                }
            }

            if (normalIndex == Kail && wasteClass == WasteClass.Normal && HorizontalDistance(aim, anchor) <= GrabRadius)
            {
                progress[Kail] = Mathf.Min(GoalOf(Kail), progress[Kail] + count);
                OnQuestProgress?.Invoke(ProgressText(Kail));
                if (progress[Kail] >= GoalOf(Kail)) Complete(Kail);
            }
        }

        public void OnMedicalPrick()
        {
            if (!Playing(Gm) || normalIndex != Jarum) return;
            if (++pricks > JarumAllowedPricks) Fail(Jarum, "Kamu tertusuk dua kali.");
            else Gm.NotifyInfo("Tertusuk sekali. Sekali lagi, tugas gagal.", true);
        }

        // Q dump removes all cargo, so Jarum's medis are gone and must be grabbed again.
        public void OnDumped(int dropped)
        {
            if (normalIndex == Jarum) ResetJarum();
        }

        private void ResetJarum()
        {
            stage = 0;
            progress[Jarum] = 0;
        }

        // True while the group has an active quest or a talk quest that can start now. Used by NPC visibility.
        public bool KeepVisible(string groupId)
        {
            bool playing = Playing(Gm);
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].GiverGroup != groupId) continue;
                if (IsActive(i)) return true;
                if (playing && All[i].Trigger == KaliQuestTrigger.Talk && CanStart(i)) return true;
            }
            return false;
        }

        public void OnWeather(bool storm)
        {
            if (!storm || !Playing(Gm)) return;
            if (normalIndex == Gotong) Fail(Gotong, $"Badai datang sebelum {GoalOf(Gotong)} sampah tersortir.");
            if (CanStart(Evakuasi)) BeginQuest(Evakuasi);
        }

        public bool[] CaptureDone() => (bool[])done.Clone();

        // Loaded run: finished quests stay finished; a quest that was in progress starts over.
        public void RestoreDone(bool[] saved)
        {
            for (int i = 0; saved != null && i < done.Length && i < saved.Length; i++) done[i] = saved[i];
            recycledSnapshot = Gm != null ? Gm.recycledKg : 0;
            RefreshMarker(Playing(Gm));
        }

        // New run: everything is available again and no ball or kids are left over.
        public void ResetRun()
        {
            Array.Clear(done, 0, done.Length);
            Array.Clear(timeLeft, 0, timeLeft.Length);
            Array.Clear(progress, 0, progress.Length);
            normalIndex = -1;
            stormIndex = -1;
            stage = 0;
            pricks = 0;
            Array.Clear(stationCount, 0, stationCount.Length);
            reachedKids.Clear();
            rescueTimer = 0f;
            recycledSnapshot = 0;
            kids.Clear();
            ClearBall();
            RefreshMarker(Playing(Gm));
        }

        private bool CanStart(int i)
        {
            KaliQuestDef q = All[i];
            if (done[i]) return false;
            if (q.Trigger == KaliQuestTrigger.Storm) return stormIndex < 0;
            if (normalIndex >= 0) return false;
            if (q.Prerequisite >= 0 && !done[q.Prerequisite]) return false;
            if (i == Gotong && Gm != null && Gm.isMonsoonStorm) return false; // Gotong must finish before the storm
            return true;
        }

        private void BeginQuest(int i)
        {
            RiverGameManager gm = Gm;
            KaliQuestDef q = All[i];
            if (q.Trigger == KaliQuestTrigger.Storm) stormIndex = i;
            else normalIndex = i;
            progress[i] = 0;
            timeLeft[i] = q.TimeLimit;
            stage = 0;
            pricks = 0;
            Array.Clear(stationCount, 0, stationCount.Length);
            reachedKids.Clear();
            rescueTimer = 0f;

            Transform giver = GiverTransform(q.GiverGroup);
            Vector3 spot = giver != null ? giver.position : Vector3.zero;
            switch (i)
            {
                case Jarum:
                    anchor = spot;
                    gm.SpawnQuestBundles(WasteClass.Medical, spot, 20);
                    break;
                case Kail:
                    anchor = spot;
                    gm.SpawnQuestBundles(WasteClass.Normal, spot, 60);
                    break;
                case Bola:
                    SpawnBall(spot);
                    break;
                case Evakuasi:
                    kids.Clear();
                    calledKids.Clear();
                    foreach (KaliAmbientNpc npc in FindObjectsOfType<KaliAmbientNpc>())
                    {
                        if (npc.groupId == q.GiverGroup) kids.Add(npc.transform);
                    }
                    break;
            }

            gm.NotifyInfo($"{q.Title}: {q.Ask}");
            OnQuestStarted?.Invoke(q.Title);
        }

        private void Complete(int i)
        {
            KaliQuestDef q = All[i];
            RiverGameManager gm = Gm;
            done[i] = true;
            End(i);
            gm.AddTrust(q.TrustReward);
            gm.GrantRupiah(q.RupiahReward);
            gm.plastik += q.PlastikReward;
            gm.apd += q.ApdReward;
            gm.logam += q.LogamReward;
            gm.NotifyInfo($"Tugas selesai: {q.Title}! +Rp {q.RupiahReward:N0}{MaterialPrize(q)}, +{q.TrustReward} kepercayaan warga.");
            OnQuestCompleted?.Invoke(q.Title);
        }

        // Failed quests are not marked done, so talking to the giver (or the next storm) retries them.
        private void Fail(int i, string reason)
        {
            KaliQuestDef q = All[i];
            End(i);
            if (q.TrustFail != 0) Gm.AddTrust(q.TrustFail);
            Gm.NotifyInfo($"Tugas gagal: {q.Title}. {reason}", true);
            OnQuestFailed?.Invoke(q.Title);
        }

        private void End(int i)
        {
            if (normalIndex == i) normalIndex = -1;
            if (stormIndex == i) stormIndex = -1;
            if (i == Bola) ClearBall();
            if (i == Evakuasi) kids.Clear();
        }

        private int GoalOf(int i) => All[i].Goal;

        public static string MaterialPrize(KaliQuestDef q) =>
            (q.LogamReward > 0 ? $", +{q.LogamReward} Logam" : "") + (q.PlastikReward > 0 ? $", +{q.PlastikReward} Plastik" : "")
            + (q.ApdReward > 0 ? $", +{q.ApdReward} APD" : "");

        private void SpawnBall(Vector3 spot)
        {
            ClearBall();
            float z = Mathf.Min(spot.z + 2f, KaliBundleField.BarrierZ - 10f);
            ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Bola_Hanyut";
            UnityEngine.Object.DestroyImmediate(ball.GetComponent<Collider>());
            ball.transform.localScale = Vector3.one * 0.6f;
            ball.transform.position = ChannelPointAtZ(z, Gm.currentWaterLevelY + BallFloatY);
        }

        private void MoveBall(RiverGameManager gm, float dt)
        {
            float z = ball.transform.position.z + (BallSpeed + BallSpeedStep * progress[Bola]) * dt;
            Vector3 p = ChannelPointAtZ(z, gm.currentWaterLevelY + BallFloatY);
            ball.transform.position = p;
            if (player != null && HorizontalDistance(player.position, p) <= ReachMeters)
            {
                progress[Bola]++;
                if (progress[Bola] >= GoalOf(Bola)) Complete(Bola);
                else
                {
                    // Downstream of the player to be chased; with no room before the gate, back to the kids upstream.
                    Transform kidsSpot = GiverTransform(All[Bola].GiverGroup);
                    float ahead = player.position.z + BallLeadMeters;
                    bool room = ahead <= KaliBundleField.BarrierZ - 10f || kidsSpot == null;
                    SpawnBall(room ? new Vector3(p.x, p.y, ahead - 2f) : kidsSpot.position);
                    OnQuestProgress?.Invoke(ProgressText(Bola));
                    gm.NotifyInfo($"Bola {progress[Bola]}/{GoalOf(Bola)} tertangkap! Yang berikutnya lebih cepat.");
                }
                return;
            }
            if (z >= KaliBundleField.BarrierZ) Fail(Bola, "Bola sudah sampai Pintu Air.");
        }

        private void ClearBall()
        {
            if (ball == null) return;
            if (Application.isPlaying) Destroy(ball);
            else UnityEngine.Object.DestroyImmediate(ball);
            ball = null;
        }

        // Point on the river channel centre line at world Z (channel follows RiverMath, same as KaliBundleField).
        private static Vector3 ChannelPointAtZ(float z, float y)
        {
            float mapY = z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
            return RiverMath.ToWorld3D(RiverMath.RiverCenterMapX(mapY), mapY, y);
        }

        // Title of the quest [E] would start at this giver right now, or null.
        public string OfferTitle(string groupId)
        {
            if (!Playing(Gm)) return null;
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Trigger == KaliQuestTrigger.Talk && All[i].GiverGroup == groupId && CanStart(i)) return All[i].Title;
            }
            return null;
        }

        // Where the running quest wants the player next: the path and the minimap "T" pin use this first.
        public bool TryGetObjective(out Vector3 position, out string label)
        {
            position = Vector3.zero;
            label = null;
            if (!Playing(Gm)) return false;
            // Evacuation wins while a child is still outside; with no child left, the other quests take over.
            if (IsActive(Evakuasi))
            {
                Transform kid = FirstKid();
                if (kid != null)
                {
                    position = kid.position;
                    label = "Anak di air";
                    return true;
                }
            }
            if (normalIndex == Jarum)
            {
                if (stage == 0)
                {
                    position = anchor;
                    label = "Tangga Cuci";
                    return true;
                }
                label = "Pos Medis";
                return TryFindServicePoint(label, out position);
            }
            if (normalIndex == Belajar || normalIndex == Gotong)
            {
                label = QuestStationFor(Gm);
                if (label != null) return TryFindServicePoint(label, out position);
            }
            if (normalIndex == Kail)
            {
                position = anchor;
                label = "Dermaga 2";
                return true;
            }
            if (normalIndex == Bola && ball != null)
            {
                position = ball.transform.position;
                label = "Bola Hanyut";
                return true;
            }
            return false;
        }

        private readonly Dictionary<string, List<Transform>> servicePoints = new Dictionary<string, List<Transform>>();

        // Belajar / Gotong: the station for what the player carries (B3 first, as the path does);
        // Belajar skips a station that already has its share. Empty-handed: null, the usual path takes over.
        private string QuestStationFor(RiverGameManager gm)
        {
            bool belajar = normalIndex == Belajar;
            if (gm.biohazardCargo > 0 && !(belajar && stationCount[2] >= BelajarPerStation)) return "Karantina Biohazard";
            if (gm.medicalCargo > 0 && !(belajar && stationCount[1] >= BelajarPerStation)) return "Pos Medis";
            if (gm.normalCargo > 0 && !(belajar && stationCount[0] >= BelajarPerStation)) return "Bank Sampah";
            return null;
        }

        // A station's service point, looked up once per scene (same "_ServicePoint" naming the minimap uses).
        // Drop boxes share the station names, so the candidate nearest the player wins.
        private bool TryFindServicePoint(string station, out Vector3 position)
        {
            if (!servicePoints.TryGetValue(station, out List<Transform> candidates))
            {
                candidates = new List<Transform>();
                foreach (SphereCollider sphere in FindObjectsOfType<SphereCollider>())
                {
                    if (sphere.name.EndsWith(KaliPlayerController.ServicePointSuffix) && sphere.name.Contains(station))
                        candidates.Add(sphere.transform);
                }
                servicePoints[station] = candidates;
            }
            Transform best = null;
            float bestD = float.MaxValue;
            Vector3 from = player != null ? player.position : Vector3.zero;
            foreach (Transform t in candidates)
            {
                if (t == null) continue;
                Vector3 c = KaliPlayerController.ZoneCentre(t);
                float d = (c.x - from.x) * (c.x - from.x) + (c.z - from.z) * (c.z - from.z);
                if (best != null && d >= bestD) continue;
                bestD = d;
                best = t;
            }
            position = best != null ? KaliPlayerController.ZoneCentre(best) : Vector3.zero;
            return best != null;
        }

        // World positions currently carrying a "!" (the minimap pins them).
        public void GetMarkedPositions(List<Vector3> into)
        {
            if (questMarker != null && questMarker.activeSelf) into.Add(questMarker.transform.position);
            foreach (GameObject marker in extraMarkers)
                if (marker != null && marker.activeSelf) into.Add(marker.transform.position);
        }

        // A "!" over every giver with a quest on offer; during Evakuasi only the kid to reach is marked.
        private void RefreshMarker(bool playing)
        {
            if (questMarker == null) return;
            int shown = 0;
            if (playing && IsActive(Evakuasi))
            {
                Transform kid = FirstKid();
                if (kid != null) ShowMarker(shown++, kid);
            }
            else if (playing)
            {
                for (int i = 0; i < All.Length; i++)
                {
                    if (All[i].Trigger != KaliQuestTrigger.Talk || !CanStart(i)) continue;
                    Transform giver = GiverTransform(All[i].GiverGroup);
                    if (giver != null) ShowMarker(shown++, giver);
                }
            }
            if (shown == 0 && questMarker.activeSelf) questMarker.SetActive(false);
            for (int e = Mathf.Max(0, shown - 1); e < extraMarkers.Count; e++)
            {
                if (extraMarkers[e] != null && extraMarkers[e].activeSelf) extraMarkers[e].SetActive(false);
            }
        }

        private void ShowMarker(int slot, Transform target)
        {
            GameObject marker = questMarker;
            if (slot > 0)
            {
                if (extraMarkers.Count < slot) extraMarkers.Add(Instantiate(questMarker, questMarker.transform.parent));
                marker = extraMarkers[slot - 1];
            }
            if (!marker.activeSelf) marker.SetActive(true);
            EnsureFloatingExclamation(marker);
            marker.transform.position = target.position + Vector3.up * MarkerHeight;
            // The "!" is a flat board: turn it to the player's camera (yaw only) so it reads from every side (30 Nov).
            Camera cam = Camera.main;
            if (cam != null)
            {
                // The marker's front is its +Z side: point +Z at the camera (pointing it away showed the back).
                Vector3 toCamera = cam.transform.position - marker.transform.position;
                toCamera.y = 0f;
                if (toCamera.sqrMagnitude > 0.01f) marker.transform.rotation = Quaternion.LookRotation(toCamera, Vector3.up);
            }
        }

        private static Mesh floatingExclamationMesh;
        private static Material floatingExclamationMat;

        private static void EnsureFloatingExclamation(GameObject marker)
        {
            if (marker == null) return;
            if (marker.TryGetComponent(out MeshFilter mf))
            {
                if (floatingExclamationMesh == null) floatingExclamationMesh = BuildExclamationMesh();
                if (mf.sharedMesh != floatingExclamationMesh) mf.sharedMesh = floatingExclamationMesh;
            }
            if (marker.TryGetComponent(out MeshRenderer mr))
            {
                if (floatingExclamationMat == null) floatingExclamationMat = BuildExclamationMaterial(mr.sharedMaterial);
                if (floatingExclamationMat != null && mr.sharedMaterial != floatingExclamationMat) mr.sharedMaterial = floatingExclamationMat;
            }
        }

        private static Mesh BuildExclamationMesh()
        {
            var mesh = new Mesh { name = "FloatingExclamation" };
            var verts = new List<Vector3>(48);
            var tris = new List<int>(72);

            void AddTaperedBox(float y0, float y1, float hw0, float hw1, float hd)
            {
                int b = verts.Count;
                Vector3[] p =
                {
                    new Vector3(-hw0, y0, -hd), new Vector3(hw0, y0, -hd), new Vector3(hw1, y1, -hd), new Vector3(-hw1, y1, -hd),
                    new Vector3(-hw0, y0,  hd), new Vector3(hw0, y0,  hd), new Vector3(hw1, y1,  hd), new Vector3(-hw1, y1,  hd)
                };
                int[][] faces =
                {
                    new[] { 0, 3, 2, 1 }, // -Z
                    new[] { 4, 5, 6, 7 }, // +Z
                    new[] { 0, 4, 7, 3 }, // -X
                    new[] { 1, 2, 6, 5 }, // +X
                    new[] { 3, 7, 6, 2 }, // +Y
                    new[] { 0, 1, 5, 4 }  // -Y
                };
                foreach (int[] f in faces)
                {
                    int v0 = verts.Count;
                    verts.Add(p[f[0]]); verts.Add(p[f[1]]); verts.Add(p[f[2]]); verts.Add(p[f[3]]);
                    tris.Add(v0); tris.Add(v0 + 1); tris.Add(v0 + 2);
                    tris.Add(v0); tris.Add(v0 + 2); tris.Add(v0 + 3);
                }
            }

            AddTaperedBox(0.02f, 0.10f, 0.042f, 0.042f, 0.03f); // dot
            AddTaperedBox(0.15f, 0.48f, 0.030f, 0.052f, 0.03f); // tapered bar
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material BuildExclamationMaterial(Material template)
        {
            Shader shader = template != null ? template.shader : Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return null;
            var mat = new Material(shader) { name = "M_FloatingExclamation" };
            Color gold = new Color(0.98f, 0.85f, 0.22f, 1f);
            Color glow = new Color(0.42f, 0.34f, 0.05f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", gold);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", gold);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", glow);
            }
            return mat;
        }

        // A child still out in the water: not rescued yet and not already inside a house.
        private bool IsOutside(Transform kid)
        {
            if (kid == null || reachedKids.Contains(kid)) return false;
            KaliAmbientNpc npc = kid.GetComponent<KaliAmbientNpc>();
            return npc == null || npc.IsShown;
        }

        private Transform FirstKid()
        {
            for (int i = 0; i < kids.Count; i++)
            {
                if (IsOutside(kids[i])) return kids[i];
            }
            return null;
        }

        // Evakuasi: stand near the nearest child for RescueSeconds; moving to another child restarts the timer.
        private void ReachKids(Vector3 p, float dt)
        {
            Transform near = null;
            float best = ReachMeters;
            foreach (Transform kid in kids)
            {
                if (!IsOutside(kid)) continue;
                float d = HorizontalDistance(kid.position, p);
                if (d <= CallMeters && calledKids.Add(kid) && kid.TryGetComponent(out KaliNpcInteractable caller)) caller.Speak(CallLine);
                if (d > best) continue;
                best = d;
                near = kid;
            }
            if (near != rescueKid)
            {
                rescueKid = near;
                rescueTimer = 0f;
                rescueCountdown = 0;
            }
            if (near == null) return;
            rescueTimer += dt;
            int left = Mathf.CeilToInt(RescueSeconds - rescueTimer);
            if (left > 0 && left != rescueCountdown)
            {
                rescueCountdown = left; // say the seconds out loud and refresh the quest line
                if (near.TryGetComponent(out KaliNpcInteractable counter)) counter.Speak($"Bertahan di sini… {left}");
                OnQuestProgress?.Invoke(ProgressText(Evakuasi));
            }
            if (rescueTimer < RescueSeconds) return;
            rescueTimer = 0f;
            rescueKid = null;
            reachedKids.Add(near);
            progress[Evakuasi] = reachedKids.Count;
            if (near.TryGetComponent(out KaliAmbientNpc walker)) walker.WalkHomeAfterRescue();
            if (near.TryGetComponent(out KaliNpcInteractable talker)) talker.Speak("Makasih, Kak!");
            OnQuestProgress?.Invoke(ProgressText(Evakuasi));
            if (reachedKids.Count >= Mathf.Min(GoalOf(Evakuasi), kids.Count))
            {
                Complete(Evakuasi);
                return;
            }
            Gm.NotifyInfo($"Anak diselamatkan {reachedKids.Count}/{GoalOf(Evakuasi)}. Cari anak berikutnya.");
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        private static int StationSlot(DiscardStationType station)
        {
            switch (station)
            {
                case DiscardStationType.BankSampah: return 0;
                case DiscardStationType.PosMedisB3: return 1;
                case DiscardStationType.KarantinaBiohazard: return 2;
                default: return -1;
            }
        }

        public struct QuestStatus
        {
            public string Title, Detail;
            public float Seconds; // -1 = no time limit
            public bool Offer;    // not accepted yet: where to find it
        }

        /// <summary>HUD query: the running quests, else the nearest quest on offer.</summary>
        public void GetStatus(List<QuestStatus> into)
        {
            if (!Playing(Gm)) return;
            for (int i = 0; i < All.Length; i++)
            {
                if (!IsActive(i)) continue;
                into.Add(new QuestStatus { Title = All[i].Title, Detail = ProgressText(i), Seconds = All[i].TimeLimit > 0f ? timeLeft[i] : -1f });
            }
            if (normalIndex >= 0 || stormIndex >= 0 || player == null) return;

            string nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Trigger != KaliQuestTrigger.Talk || !CanStart(i)) continue;
                Transform giver = GiverTransform(All[i].GiverGroup);
                if (giver == null) continue;
                float d = HorizontalDistance(player.position, giver.position);
                if (d < best) { best = d; nearest = All[i].Title; }
            }
            if (nearest != null)
                into.Add(new QuestStatus { Title = nearest, Detail = $"Cari tanda ! · {Mathf.RoundToInt(best)} m", Seconds = -1f, Offer = true });
        }
    }
}
