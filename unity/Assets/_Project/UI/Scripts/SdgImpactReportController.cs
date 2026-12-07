using System.Globalization;
using KaliRiverSweeper.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KaliRiverSweeper.UI
{
    /// <summary>
    /// Shows Canvas_SDGImpactReport when RiverGameManager.OnEndingTriggered fires and auto-hides
    /// when a new run starts (activeEnding == GameEnding.None). Copy is Bahasa Indonesia.
    /// Hidden at rest. Subscription retries in Update until the manager exists; there is no per-frame gameplay poll.
    /// </summary>
    public sealed class SdgImpactReportController : MonoBehaviour
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        private RiverGameManager manager;
        private CanvasGroup group;
        private TMP_Text headline;
        private TMP_Text body;
        private TMP_Text scoreRank;
        private TMP_Text sdg63;
        private TMP_Text sdg115;
        private TMP_Text sdg141;
        private TMP_Text[] statValues;
        private Button playAgainButton;

        // Reveal state. revealElapsed < 0 means hidden; ApplyReveal(t) recomputes every element from t.
        private const int RowCount = 12;
        private const float RowStagger = 0.06f;
        private const float CountSeconds = 0.6f;
        private const float StampSeconds = 0.25f;
        private const float StampFrom = 1.25f;
        private float revealElapsed = -1f;
        private CanvasGroup[] rowGroups;
        private CanvasGroup stampGroup;
        private readonly int[] countTarget = new int[RowCount];
        private readonly bool[] countRupiah = new bool[RowCount];
        private readonly string[] countSuffix = new string[RowCount];
        private readonly bool[] counted = new bool[RowCount];

        private static float RowStart(int i) => KaliUiAnim.EntranceSeconds + i * RowStagger;
        private static float StampStart => RowStart(RowCount - 1) + CountSeconds;
        private static float RevealTotal => StampStart + StampSeconds;
        private bool IsShown => revealElapsed >= 0f;

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            headline = Find<TMP_Text>("Card/TMP_EndingHeadline");
            body = Find<TMP_Text>("Card/TMP_EndingBody");
            scoreRank = Find<TMP_Text>("Card/TMP_ScoreRank");
            sdg63 = Find<TMP_Text>("Card/TMP_Sdg63");
            sdg115 = Find<TMP_Text>("Card/TMP_Sdg115");
            sdg141 = Find<TMP_Text>("Card/TMP_Sdg141");

            statValues = new TMP_Text[RowCount];
            rowGroups = new CanvasGroup[RowCount];
            for (int i = 0; i < RowCount; i++)
            {
                statValues[i] = Find<TMP_Text>("Card/Stats/Row_" + i + "/TMP_Value");
                Transform row = transform.Find("Card/Stats/Row_" + i);
                if (row != null) rowGroups[i] = EnsureGroup(row.gameObject);
            }
            if (scoreRank != null) stampGroup = EnsureGroup(scoreRank.gameObject);

            playAgainButton = Find<Button>("Card/Btn_PlayAgain");
            if (playAgainButton != null)
            {
                playAgainButton.onClick.AddListener(OnPlayAgainClicked);
            }

            SetVisible(false);
        }

        private void OnEnable()
        {
            TrySubscribe();
        }

        private void Start()
        {
            TrySubscribe();
        }

        private void OnDisable()
        {
            if (manager == null) return;

            manager.OnEndingTriggered -= HandleEnding;
            manager.OnStateChanged -= HandleStateChanged;
            manager.OnGameStateChanged -= HandleGameStateChanged;
            manager = null;
        }

        private void Update()
        {
            if (manager == null) TrySubscribe();

            // ponytail: no skip-on-input; this controller reads no input besides the Play Again button.
            if (!IsShown || revealElapsed >= RevealTotal) return;
            revealElapsed = Mathf.Min(revealElapsed + Time.unscaledDeltaTime, RevealTotal);
            ApplyReveal(revealElapsed);
        }

        private void TrySubscribe()
        {
            if (manager != null || RiverGameManager.Instance == null) return;

            manager = RiverGameManager.Instance;
            manager.OnEndingTriggered += HandleEnding;
            manager.OnStateChanged += HandleStateChanged;
            manager.OnGameStateChanged += HandleGameStateChanged;
            HandleStateChanged();
        }

        private void HandleGameStateChanged(KaliGameState state)
        {
            if (state != KaliGameState.Ended && IsShown)
            {
                SetVisible(false);
            }
        }

        private void HandleStateChanged()
        {
            if (manager == null) return;
            if (manager.activeEnding == GameEnding.None && IsShown)
            {
                SetVisible(false);
            }
        }

        private void HandleEnding(GameEnding ending)
        {
            // Laporan SDG disabled for now; KaliHud.Menus shows the Game Over / End card instead.
            SetVisible(false);
        }

        public void OnPlayAgainClicked()
        {
            SetVisible(false);
            if (manager != null)
            {
                manager.RestartRun();
            }
        }

        private void FillCopy(GameEnding ending)
        {
            SdgScorecard scorecard = manager.ComputeSdgScorecard();
            SetText(scoreRank, "RANK " + scorecard.Rank);

            switch (ending)
            {
                case GameEnding.TrueSdgVictory:
                    SetText(headline, "SUNGAI KEMBALI BERSIH");
                    SetText(body, "Gunung Sampah berhasil dibersihkan habis tanpa membuang limbah ke laut dan tanpa banjir fatal.");
                    break;
                case GameEnding.PartialSurvival:
                    SetText(headline, "KAMPUNG BERTAHAN · GUNUNG TERSISA");
                    SetText(body, "Air sungai berhasil dijaga di bawah batas banjir fatal, tetapi tumpukan Gunung Sampah di hulu masih tersisa.");
                    break;
                case GameEnding.CompromisedOceanFlush:
                    SetText(headline, "PINTU AIR DIBUKA");
                    SetText(body, "Kampung selamat dari banjir, tapi sampah dibuang ke laut dan merusak ekosistem.");
                    break;
                case GameEnding.FloodFail:
                    SetText(headline, "KAMPUNG TERENDAM");
                    SetText(body, "Air sungai melewati batas fatal sebelum sungai sempat dibersihkan.");
                    break;
                case GameEnding.HealthFail:
                    SetText(headline, "KAMU TUMBANG");
                    SetText(body, "HP habis sebelum sungai selesai dibersihkan. Coba lagi dan jaga kesehatanmu.");
                    break;
            }

            SetText(sdg63, "SDG 6.3 · Air Bersih: " + (scorecard.Sdg63Pass ? "TERCAPAI" : "BELUM TERCAPAI"));
            SetText(sdg115, "SDG 11.5 · Banjir Terkendali: " + (scorecard.Sdg115Pass ? "TERCAPAI" : "BELUM TERCAPAI"));
            SetText(sdg141, "SDG 14.1 · Ekosistem Laut: " + (scorecard.Sdg141Pass ? "TERCAPAI" : "BELUM TERCAPAI"));
        }

        // Stat order matches the rows built in KaliHudPrefabBuilder.BuildSdgReport.
        private void FillStats()
        {
            int ownedTools = 0;
            for (int i = 1; i <= 20; i++)
            {
                if (manager.IsToolOwned(i)) ownedTools++;
            }

            int totalQuests = KaliQuestCatalog.All.Length;
            int doneQuests = 0;
            KaliQuestManager quests = KaliQuestManager.Instance;
            if (quests != null)
            {
                for (int i = 0; i < totalQuests; i++)
                {
                    if (quests.IsDone(i)) doneQuests++;
                }
            }

            SetCount(0, manager.recycledKg, false, " kg");
            SetCount(1, manager.flushedKg, false, " kg");
            SetCount(2, manager.medicalWasteSecured, false, "");
            SetCount(3, manager.biohazardWasteSecured, false, "");
            SetCount(4, manager.totalFinesPaid, true, "");
            SetCount(5, manager.pengepulHazardDumped, false, "");
            SetCount(6, manager.communityTrust, false, "");
            SetCount(7, manager.rupiah, true, "");
            SetCount(8, ownedTools, false, " / 20");
            SetCount(9, manager.infectionIncidents, false, "");
            SetCount(10, doneQuests, false, " / " + totalQuests.ToString(Invariant) + " misi");
            SetText(statValues[11], TrustTierLabel(manager.communityTrust));
        }

        // Stores the target so the reveal can count up to it; final text matches the pre-reveal format.
        private void SetCount(int row, int value, bool rupiah, string suffix)
        {
            countTarget[row] = value;
            countRupiah[row] = rupiah;
            countSuffix[row] = suffix;
            counted[row] = true;
            SetText(statValues[row], FormatCount(value, rupiah, suffix));
        }

        private static string FormatCount(int value, bool rupiah, string suffix)
        {
            return (rupiah ? "Rp " + FormatRupiah(value) : value.ToString(Invariant)) + suffix;
        }

        private static string TrustTierLabel(int trust)
        {
            if (trust >= 70) return "Terpercaya (+15% harga)";
            if (trust >= 30) return "Normal";
            return "Sidak DLH (-25% penalti)";
        }

        private void SetVisible(bool visible)
        {
            if (group == null) return;
            group.blocksRaycasts = visible;
            group.interactable = visible;
            if (visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (!IsShown)
                {
                    revealElapsed = 0f;
                    ApplyReveal(0f);
                }
            }
            else
            {
                revealElapsed = -1f; // next showing replays the reveal
                group.alpha = 0f;
            }
        }

        // Sheet fade+scale, then rows (stagger, count-up), then the rank stamp last. All driven by unscaled time.
        private void ApplyReveal(float t)
        {
            float sheetT = t / KaliUiAnim.EntranceSeconds;
            group.alpha = KaliUiAnim.EaseOutCubic(sheetT);
            transform.localScale = Vector3.one * KaliUiAnim.EntranceScaleAt(sheetT);

            for (int i = 0; i < RowCount; i++)
            {
                float local = t - RowStart(i);
                if (rowGroups[i] != null)
                {
                    float rowT = local / KaliUiAnim.EntranceSeconds;
                    rowGroups[i].alpha = KaliUiAnim.EaseOutCubic(rowT);
                    rowGroups[i].transform.localScale = Vector3.one * KaliUiAnim.EntranceScaleAt(rowT);
                }
                if (counted[i] && statValues[i] != null)
                {
                    float p = KaliUiAnim.EaseOutCubic(local / CountSeconds);
                    statValues[i].text = FormatCount(Mathf.RoundToInt(countTarget[i] * p), countRupiah[i], countSuffix[i]);
                }
            }

            // ponytail: stamp is the rank line (scoreRank); the headline is not stamped.
            if (stampGroup != null)
            {
                float s = KaliUiAnim.EaseOutCubic((t - StampStart) / StampSeconds);
                stampGroup.alpha = s;
                stampGroup.transform.localScale = Vector3.one * Mathf.LerpUnclamped(StampFrom, 1f, s);
            }
        }

        // ponytail: one CanvasGroup per animated element; added at runtime if the prefab lacks one.
        private static CanvasGroup EnsureGroup(GameObject go)
        {
            CanvasGroup cg = go.GetComponent<CanvasGroup>();
            return cg != null ? cg : go.AddComponent<CanvasGroup>();
        }

        // Indonesian thousand separator is "." (Rp 1.250.000).
        private static string FormatRupiah(int amount)
        {
            return amount.ToString("#,0", Invariant).Replace(',', '.');
        }

        private T Find<T>(string path) where T : Component
        {
            Transform t = transform.Find(path);
            return t != null ? t.GetComponent<T>() : null;
        }

        private static void SetText(TMP_Text target, string value)
        {
            if (target != null) target.text = value;
        }
    }
}
