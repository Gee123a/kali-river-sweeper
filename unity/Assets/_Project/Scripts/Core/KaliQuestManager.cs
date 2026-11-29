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
        public const float BallSpeed = 1.2f;      // m/s along +Z
        public const float BallFloatY = 0.06f;    // same float offset as RiverFlowBuoyancy
        public const float ReachMeters = 3f;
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
        private int stationMask;       // Belajar: one bit per station
        private int recycledSnapshot;  // RiverGameManager.recycledKg after the last receipt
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
                case Belajar: return $"{progress[i]}/{GoalOf(i)} stasiun";
                case Jarum: return stage == 0 ? $"{progress[i]}/{GoalOf(i)} medis diambil" : "antar ke Pos Medis tanpa tertusuk";
                case Kail: return $"{progress[i]}/{GoalOf(i)} diangkat";
                case Bola: return "kejar sebelum Pintu Air";
                case Gotong: return $"{progress[i]}/{GoalOf(i)} tersortir";
                default: return "dekati anak-anak di air";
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

            if (IsActive(Evakuasi) && player != null && AnyKidWithin(player.position, ReachMeters))
            {
                Complete(Evakuasi);
            }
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
            // Jarum: medis left the cargo somewhere other than Pos Medis, so the delivery is no longer possible.
            if (normalIndex == Jarum && receipt.Station != DiscardStationType.PosMedisB3 && gm.medicalCargo == 0) ResetJarum();
            if (!Playing(gm) || !receipt.IsPass) return;

            if (normalIndex == Belajar)
            {
                int bit = StationBit(receipt.Station);
                if (bit != 0)
                {
                    stationMask |= bit;
                    progress[Belajar] = BitCount(stationMask);
                    OnQuestProgress?.Invoke(ProgressText(Belajar));
                    if (progress[Belajar] >= GoalOf(Belajar)) Complete(Belajar);
                }
            }

            if (normalIndex == Jarum && stage == 1 && receipt.Station == DiscardStationType.PosMedisB3)
            {
                Complete(Jarum);
            }

            if (normalIndex == Gotong && receipt.Station != DiscardStationType.GudangPengepul && bundles > 0)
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
            if (Playing(Gm) && normalIndex == Jarum) Fail(Jarum, "Kamu tertusuk limbah medis.");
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
            if (normalIndex == Gotong) Fail(Gotong, "Badai datang sebelum 15 sampah tersortir.");
            if (CanStart(Evakuasi)) BeginQuest(Evakuasi);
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
            stationMask = 0;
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
            stationMask = 0;

            Transform giver = GiverTransform(q.GiverGroup);
            Vector3 spot = giver != null ? giver.position : Vector3.zero;
            switch (i)
            {
                case Jarum:
                    anchor = spot;
                    gm.SpawnQuestBundles(WasteClass.Medical, spot, 3);
                    break;
                case Kail:
                    anchor = spot;
                    gm.SpawnQuestBundles(WasteClass.Normal, spot, 6);
                    break;
                case Bola:
                    SpawnBall(spot);
                    break;
                case Evakuasi:
                    kids.Clear();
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
            if (q.ToolReward > 0) gm.GrantTool(q.ToolReward);
            if (q.Sampan) gm.GrantSampan();
            if (q.TrashBoom) gm.trashBoomActive = true;
            gm.NotifyInfo($"Tugas selesai: {q.Title}! +{q.TrustReward} kepercayaan warga.");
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
            float z = ball.transform.position.z + BallSpeed * dt;
            Vector3 p = ChannelPointAtZ(z, gm.currentWaterLevelY + BallFloatY);
            ball.transform.position = p;
            if (player != null && HorizontalDistance(player.position, p) <= ReachMeters)
            {
                Complete(Bola);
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
            marker.transform.position = target.position + Vector3.up * MarkerHeight;
        }

        private Transform FirstKid()
        {
            for (int i = 0; i < kids.Count; i++)
            {
                if (kids[i] != null) return kids[i];
            }
            return null;
        }

        private bool AnyKidWithin(Vector3 p, float radius)
        {
            for (int i = 0; i < kids.Count; i++)
            {
                if (kids[i] != null && HorizontalDistance(kids[i].position, p) <= radius) return true;
            }
            return false;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        private static int StationBit(DiscardStationType station)
        {
            switch (station)
            {
                case DiscardStationType.BankSampah: return 1;
                case DiscardStationType.PosMedisB3: return 2;
                case DiscardStationType.KarantinaBiohazard: return 4;
                default: return 0;
            }
        }

        private static int BitCount(int mask)
        {
            int count = 0;
            for (int m = mask; m != 0; m &= m - 1) count++;
            return count;
        }

        // Tracker on the right edge, vertically centred: the active quests, else the nearest quest on offer.
        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Playing(Gm)) return;

            float y = Screen.height * 0.5f;
            for (int i = 0; i < All.Length; i++)
            {
                if (!IsActive(i)) continue;
                string line = "TUGAS: " + All[i].Title + "  " + ProgressText(i);
                if (All[i].TimeLimit > 0f) line += "  " + Mathf.CeilToInt(timeLeft[i]) + "s";
                DrawTrackerLine(line, ref y);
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
            if (nearest != null) DrawTrackerLine($"! Tugas terdekat: {nearest}  {Mathf.RoundToInt(best)} m", ref y);
        }

        private static void DrawTrackerLine(string text, ref float y)
        {
            GUIStyle style = KaliFieldGuideOverlay.DarkStyle();
            GUIContent content = new GUIContent(text);
            float w = style.CalcSize(content).x + 20f;
            GUI.Box(new Rect(Screen.width - w - 12f, y, w, 30f), content, style);
            y += 34f;
        }
    }
}
