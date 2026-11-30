using System.Collections.Generic;
using System.Globalization;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KaliRiverSweeper.UI
{
    /// <summary>
    /// Drives Canvas_HUD from RiverGameManager events (OnStateChanged, OnToolUnlocked, OnWeatherChanged,
    /// OnHazardOrAlert) and from KaliPlayerController.OnNearbyHubChanged for the station dock.
    /// Gameplay values are read inside handlers. The only timed work is the toast timer, the map refresh
    /// at 15 Hz, and the subscription retry (2 Hz) while the manager or player is not yet present.
    /// Child elements are found by name at Awake, so Canvas_HUD.prefab must keep the names from
    /// docs/HUD_SPEC_NIKI.md section 3. Map coordinates come from HudMapLayout.
    /// </summary>
    public sealed class KaliHudController : MonoBehaviour
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private const float MapRefreshHz = 15f;

        private static readonly Color Ink = new Color32(0x1E, 0x1F, 0x1D, 255);
        private static readonly Color Vellum = new Color32(0xF4, 0xF2, 0xEC, 255);
        private static readonly Color Zone0 = new Color32(0x11, 0x12, 0x11, 255);
        private static readonly Color Track = new Color32(0xDC, 0xDA, 0xD2, 255);
        private static readonly Color Alert = new Color32(0xB5, 0x0E, 0x6F, 255);
        private static readonly Color SiagaGreen = new Color32(0x15, 0x80, 0x3D, 255);
        private static readonly Color SiagaAmber = new Color32(0xC9, 0x7A, 0x0A, 255);
        private static readonly Color SiagaOrange = new Color32(0xEA, 0x58, 0x0C, 255);
        private static readonly Color SiagaRed = new Color32(0xE1, 0x1D, 0x8F, 255);

        private RiverGameManager manager;
        private KaliPlayerController player;
        private float mapTimer;
        private float toastTimer;
        private float alertTimer;
        private float subscribeRetryTimer;
        private readonly Queue<string> toastQueue = new Queue<string>();

        private Image[] rampCells;
        private Image filtrationDot;
        private RectTransform ruler;
        private RectTransform clarityFill;
        private RectTransform contour;
        private RectTransform chevron;
        private RectTransform damMarker;
        private RectTransform damLabelRect;
        private RectTransform pinB;
        private RectTransform pinM;
        private RectTransform pinK;
        private RectTransform pinP;
        private RectTransform pinKD;
        private TMP_Text damLabel;
        private bool nearHub;
        private DiscardStationType nearbyStation;
        private bool nearbyIsKopdes;
        private string nearbyHubName = string.Empty;
        private bool nearDermaga;
        private bool nearbyDermagaInBoat;
        private string nearbyDermagaName = string.Empty;
        private TMP_Text hpValue;
        private TMP_Text siagaLevel;
        private TMP_Text waterMeters;
        private TMP_Text gunungPercent;
        private TMP_Text clarityPercent;
        private TMP_Text monsunTimer;
        private TMP_Text monsunLabel;
        private TMP_Text clockTime;
        private int lastClockMinute = -1;
        private float clockPollTimer;
        private RectTransform gunungHatchMask;
        private GameObject biohazardStrip;
        private RectTransform biohazardHatchMask;
        private TMP_Text biohazardCountdown;
        private GameObject sellLockStrip;
        private GameObject alertStrip;
        private TMP_Text alertText;
        private TMP_Text normalCount;
        private TMP_Text medisCount;
        private TMP_Text bioCount;
        private TMP_Text kas;
        private TMP_Text muatan;
        private TMP_Text warga;
        private GameObject toast;
        private TMP_Text toastText;
        private CanvasGroup dock;
        private Image dockBadgeBg;
        private TMP_Text dockBadgeText;
        private TMP_Text dockHeader;
        private TMP_Text dockAccepted;
        private Image[] keyBg;
        private GameObject[] keyCrossHatch;
        private TMP_Text[] keyLabel;

        private void Awake()
        {
            rampCells = new Image[10];
            for (int i = 0; i < rampCells.Length; i++)
            {
                rampCells[i] = Find<Image>("TL_SurvivalFloodSheet/Row_HP/Cell_Ramp_" + i);
            }

            filtrationDot = Find<Image>("TL_SurvivalFloodSheet/Row_SiagaWater/Img_FiltrationDot");
            ruler = Find<RectTransform>("TL_SurvivalFloodSheet/Row_SiagaWater/RulerNeedle");
            clarityFill = Find<RectTransform>("TC_EcologicalHydroRail/Cell_Kejernihan/Img_ClarityFill");
            contour = Find<RectTransform>("BR_VellumHydroMap/Img_ContourCanalBase");
            chevron = Find<RectTransform>("BR_VellumHydroMap/Icon_PlayerSampan");
            damMarker = Find<RectTransform>("BR_VellumHydroMap/Img_DamChokeCrossHatch");
            damLabelRect = Find<RectTransform>("BR_VellumHydroMap/TMP_DamLabel");
            damLabel = Find<TMP_Text>("BR_VellumHydroMap/TMP_DamLabel");
            pinB = Find<RectTransform>("BR_VellumHydroMap/Pin_B");
            pinM = Find<RectTransform>("BR_VellumHydroMap/Pin_M");
            pinK = Find<RectTransform>("BR_VellumHydroMap/Pin_K");
            pinP = Find<RectTransform>("BR_VellumHydroMap/Pin_P");
            pinKD = Find<RectTransform>("BR_VellumHydroMap/Pin_KD") ?? Find<RectTransform>("BR_VellumHydroMap/Pin_T");
            GameObject legacyPinS = FindGo("BR_VellumHydroMap/Pin_S");
            if (legacyPinS != null) legacyPinS.SetActive(false);
            GameObject legacySwatchS = FindGo("BR_VellumHydroMap/Legend/Swatch_S");
            if (legacySwatchS != null) legacySwatchS.SetActive(false);
            GameObject legacyLabelS = FindGo("BR_VellumHydroMap/Legend/Label_S");
            if (legacyLabelS != null) legacyLabelS.SetActive(false);

            hpValue = Find<TMP_Text>("TL_SurvivalFloodSheet/Row_HP/TMP_HPValue");
            siagaLevel = Find<TMP_Text>("TL_SurvivalFloodSheet/Row_SiagaWater/TMP_SiagaLevel");
            waterMeters = Find<TMP_Text>("TL_SurvivalFloodSheet/Row_SiagaWater/TMP_WaterMeters");
            gunungHatchMask = Find<RectTransform>("TC_EcologicalHydroRail/Cell_GunungSampah/Mask_Hatch45");
            gunungPercent = Find<TMP_Text>("TC_EcologicalHydroRail/Cell_GunungSampah/TMP_GunungPct");
            clarityPercent = Find<TMP_Text>("TC_EcologicalHydroRail/Cell_Kejernihan/TMP_KejernihanPct");
            monsunTimer = Find<TMP_Text>("TC_EcologicalHydroRail/Cell_MonsunTimer/TMP_MonsunTimer");
            monsunLabel = Find<TMP_Text>("TC_EcologicalHydroRail/Cell_MonsunTimer/TMP_MonsunLabel");
            clockTime = Find<TMP_Text>("TC_EcologicalHydroRail/Cell_MonsunTimer/TMP_ClockTime");
            biohazardStrip = FindGo("TC_ContextualAlertRail/Strip_BiohazardTimer");
            biohazardHatchMask = Find<RectTransform>("TC_ContextualAlertRail/Strip_BiohazardTimer/Mask_CrossHatch90");
            biohazardCountdown = Find<TMP_Text>("TC_ContextualAlertRail/Strip_BiohazardTimer/TMP_BiohazardCountdown");
            sellLockStrip = FindGo("TC_ContextualAlertRail/Strip_SellLockDump");
            alertStrip = FindGo("TC_ContextualAlertRail/Strip_HazardAlert");
            alertText = Find<TMP_Text>("TC_ContextualAlertRail/Strip_HazardAlert/TMP_AlertText");
            normalCount = Find<TMP_Text>("TR_EconomyCargoLedger/Grid_Cargo3Class/Cell_Normal/TMP_NormalCount");
            medisCount = Find<TMP_Text>("TR_EconomyCargoLedger/Grid_Cargo3Class/Cell_MedisB3/TMP_MedisCount");
            bioCount = Find<TMP_Text>("TR_EconomyCargoLedger/Grid_Cargo3Class/Cell_Biohazard/TMP_BioCount");
            kas = Find<TMP_Text>("TR_EconomyCargoLedger/Row_KasRupiah/TMP_KasValue");
            muatan = Find<TMP_Text>("TR_EconomyCargoLedger/Row_MuatanHeader/TMP_MuatanValue");
            warga = Find<TMP_Text>("TR_EconomyCargoLedger/Row_WargaTrust/TMP_WargaValue");
            toast = FindGo("TL_ToolUnlockToast");
            toastText = Find<TMP_Text>("TL_ToolUnlockToast/TMP_ToastText");

            dock = Find<CanvasGroup>("BC_StationDockSheet");
            dockBadgeBg = Find<Image>("BC_StationDockSheet/Badge_Station");
            dockBadgeText = Find<TMP_Text>("BC_StationDockSheet/Badge_Station/TMP_Badge");
            dockHeader = Find<TMP_Text>("BC_StationDockSheet/Header_StationName");
            dockAccepted = Find<TMP_Text>("BC_StationDockSheet/Header_AcceptedClass");
            keyBg = new Image[4];
            keyCrossHatch = new GameObject[4];
            keyLabel = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                string slot = "BC_StationDockSheet/Row_ActionKeys/Key_" + i;
                keyBg[i] = Find<Image>(slot);
                keyCrossHatch[i] = FindGo(slot + "/Img_CrossHatch90");
                keyLabel[i] = Find<TMP_Text>(slot + "/TMP_KeyLabel");
            }

            if (toast != null) toast.SetActive(false);
            SetDockVisible(false);
            PlaceMarkers();
        }

        private void OnEnable()
        {
            TrySubscribeManager();
            TrySubscribePlayer();
        }

        // Start runs after every Awake, so RiverGameManager.Instance is set by now.
        private void Start()
        {
            TrySubscribeManager();
            TrySubscribePlayer();
        }

        private void OnDisable()
        {
            if (manager != null)
            {
                manager.OnStateChanged -= Refresh;
                manager.OnToolUnlocked -= HandleToolUnlocked;
                manager.OnWeatherChanged -= HandleWeatherChanged;
                manager.OnHazardOrAlert -= HandleHazardOrAlert;
                manager = null;
            }

            if (player != null)
            {
                player.OnNearbyHubChanged -= HandleNearbyHubChanged;
                player.OnNearbyDermagaChanged -= HandleNearbyDermagaChanged;
                player = null;
            }
        }

        private void Update()
        {
            // Subscription retry covers a manager or player spawned after the HUD. Throttled to 2 Hz so the
            // player lookup does not run every frame. Not a gameplay poll.
            subscribeRetryTimer -= Time.unscaledDeltaTime;
            if (subscribeRetryTimer <= 0f)
            {
                subscribeRetryTimer = 0.5f;
                TrySubscribeManager();
                TrySubscribePlayer();
            }

            clockPollTimer -= Time.unscaledDeltaTime;
            if (clockPollTimer <= 0f)
            {
                clockPollTimer = 0.25f;
                UpdateClock(false);
            }

            UpdateToast();
            UpdateAlert();
            UpdateMap();
        }

        private void TrySubscribeManager()
        {
            if (manager != null || RiverGameManager.Instance == null) return;

            manager = RiverGameManager.Instance;
            manager.OnStateChanged += Refresh;
            manager.OnToolUnlocked += HandleToolUnlocked;
            manager.OnWeatherChanged += HandleWeatherChanged;
            manager.OnHazardOrAlert += HandleHazardOrAlert;
            Refresh();
        }

        private void TrySubscribePlayer()
        {
            if (player != null) return;

            player = FindObjectOfType<KaliPlayerController>();
            if (player == null) return;

            player.OnNearbyHubChanged += HandleNearbyHubChanged;
            player.OnNearbyDermagaChanged += HandleNearbyDermagaChanged;

            nearHub = player.HasNearbyHub;
            nearbyStation = player.NearbyStationType;
            nearbyIsKopdes = player.NearbyIsKopdes;
            nearbyHubName = player.NearbyHubName ?? string.Empty;
            nearDermaga = player.HasNearbyDermaga;
            nearbyDermagaInBoat = player.NearbyDermagaIsInBoat;
            nearbyDermagaName = player.NearbyDermagaName ?? string.Empty;
            UpdateDockSheet();
        }

        private void HandleWeatherChanged(bool isMonsoonStorm)
        {
            Refresh();
        }

        private void HandleHazardOrAlert(string message, bool isAlert)
        {
            if (alertStrip != null && alertText != null && !string.IsNullOrEmpty(message))
            {
                SetText(alertText, message);
                alertText.color = isAlert ? Alert : Ink;
                alertStrip.SetActive(true);
                alertTimer = 4f;
            }
            Refresh();
        }

        // Shows the dock sheet only while the player is inside a hub or Dermaga port trigger.
        private void HandleNearbyHubChanged(bool near, DiscardStationType station, bool isKopdes, string hubName)
        {
            nearHub = near;
            nearbyStation = station;
            nearbyIsKopdes = isKopdes;
            nearbyHubName = hubName ?? string.Empty;
            UpdateDockSheet();
        }

        private void HandleNearbyDermagaChanged(bool near, bool isInBoat, string dermagaName)
        {
            nearDermaga = near;
            nearbyDermagaInBoat = isInBoat;
            nearbyDermagaName = dermagaName ?? string.Empty;
            UpdateDockSheet();
        }

        private void UpdateDockSheet()
        {
            if (nearHub)
            {
                SetDockVisible(true);
                bool isGudang = nearbyStation == DiscardStationType.GudangPengepul;
                bool isShop = nearbyIsKopdes;
                if (isShop)
                {
                    SetDockBadge(new Color32(0xF5, 0x9E, 0x0B, 255), Ink, "KD\nKOPDES");
                    SetText(dockHeader, string.IsNullOrEmpty(nearbyHubName) ? "KOPERASI DESA (KOPDES)" : nearbyHubName.ToUpper(Invariant));
                    SetText(dockAccepted, "Alat (hotbar 4 slot), tempat sampah kampung, karung & armada");
                }
                else
                {
                    ApplyStationBadge(nearbyStation);
                    SetText(dockHeader, "STASIUN: " + nearbyHubName.ToUpper(Invariant) + " (" + StationLetter(nearbyStation) + ")");
                    string preview = manager != null ? manager.GetDepositPreview(nearbyStation) : AcceptedLabel(nearbyStation);
                    string secondColor = isGudang ? "#B50E6F" : "#54534E";
                    SetText(dockAccepted, preview.Replace("\n", "\n<color=" + secondColor + ">") + (preview.Contains("\n") ? "</color>" : string.Empty));
                }

                // [1][2][3] discard keys are gone (spec B): only the [E] slot remains, no DENDA hatch.
                for (int i = 0; i < 4; i++)
                {
                    if (keyBg[i] != null) keyBg[i].gameObject.SetActive(i == 3);
                    if (keyCrossHatch[i] != null) keyCrossHatch[i].SetActive(false);
                }
                if (keyBg[3] != null) keyBg[3].color = Zone0;
                if (keyLabel[3] != null)
                {
                    keyLabel[3].color = Vellum;
                    keyLabel[3].text = isShop ? "[E] BUKA KOPDES" : (isGudang ? "TAHAN [E] JUAL SEMUA" : "[E] SETOR");
                }
                return;
            }

            if (nearDermaga)
            {
                SetDockVisible(true);
                SetDockBadge(new Color32(0x1B, 0x8A, 0x7A, 255), Vellum, "D\nDERMAGA");
                SetText(dockHeader, "DERMAGA: " + nearbyDermagaName.ToUpper(Invariant));
                SetText(dockAccepted, nearbyDermagaInBoat
                    ? "Pelabuhan sungai — tekan [E] untuk naik ke darat"
                    : "Pelabuhan sungai — tekan [E] untuk turun ke sungai & naik perahu");

                for (int i = 0; i < 4; i++)
                {
                    if (keyBg[i] != null) keyBg[i].gameObject.SetActive(i == 3);
                    if (i < 3) continue;
                    if (keyBg[i] != null) keyBg[i].color = Zone0;
                    if (keyCrossHatch[i] != null) keyCrossHatch[i].SetActive(false);
                    if (keyLabel[i] != null)
                    {
                        keyLabel[i].color = Vellum;
                        keyLabel[i].text = nearbyDermagaInBoat ? "[E] NAIK KE DARAT" : "[E] TURUN KE SUNGAI";
                    }
                }
                return;
            }

            SetDockVisible(false);
        }

        private void ApplyStationBadge(DiscardStationType station)
        {
            switch (station)
            {
                case DiscardStationType.BankSampah:
                    SetDockBadge(new Color32(0x22, 0xC5, 0x5E, 255), Vellum, "B\nNORMAL");
                    break;
                case DiscardStationType.PosMedisB3:
                    SetDockBadge(new Color32(0xEA, 0xB3, 0x08, 255), Ink, "M\nMEDIS B3");
                    break;
                case DiscardStationType.KarantinaBiohazard:
                    SetDockBadge(new Color32(0xA8, 0x55, 0xF7, 255), Vellum, "K\nBIOHAZARD");
                    break;
                default:
                    SetDockBadge(new Color32(0xA8, 0x70, 0x18, 255), Vellum, "P\nBORONG");
                    break;
            }
        }

        private void SetDockBadge(Color bg, Color fg, string label)
        {
            if (dockBadgeBg != null) dockBadgeBg.color = bg;
            if (dockBadgeText != null)
            {
                dockBadgeText.color = fg;
                dockBadgeText.text = label;
            }
        }

        private static string StationLetter(DiscardStationType station)
        {
            switch (station)
            {
                case DiscardStationType.BankSampah: return "B";
                case DiscardStationType.PosMedisB3: return "M";
                case DiscardStationType.KarantinaBiohazard: return "K";
                default: return "P";
            }
        }

        private static string AcceptedLabel(DiscardStationType station)
        {
            switch (station)
            {
                case DiscardStationType.BankSampah: return "Terima: Normal";
                case DiscardStationType.PosMedisB3: return "Terima: Medis B3";
                case DiscardStationType.KarantinaBiohazard: return "Terima: Biohazard";
                default: return "Terima: semua kelas (murah · turun warga)";
            }
        }

        private void SetDockVisible(bool visible)
        {
            if (dock == null) return;
            dock.alpha = visible ? 1f : 0f;
            dock.blocksRaycasts = visible;
            dock.interactable = visible;
        }

        private void UpdateToast()
        {
            if (toast == null) return;

            if (toast.activeSelf)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f) toast.SetActive(false);
            }

            if (!toast.activeSelf && toastQueue.Count > 0 && toastText != null)
            {
                SetText(toastText, toastQueue.Dequeue());
                toast.SetActive(true);
                toastTimer = 3.5f;
            }
        }

        private void UpdateAlert()
        {
            if (alertStrip == null || !alertStrip.activeSelf) return;

            alertTimer -= Time.unscaledDeltaTime;
            if (alertTimer <= 0f) alertStrip.SetActive(false);
        }

        // Throttled to MapRefreshHz. The chevron tip points along the player's heading; forward is world +Z,
        // which points down the map at yaw 0.
        private void UpdateMap()
        {
            if (chevron == null || contour == null || player == null) return;

            mapTimer -= Time.unscaledDeltaTime;
            if (mapTimer > 0f) return;
            mapTimer = 1f / Mathf.Max(1f, MapRefreshHz);

            Vector2 playerMap = HudMapLayout.WorldToMap(player.transform.position);
            chevron.anchoredPosition = MapToUi(playerMap);

            // Heading in UI space is (sin yaw, -cos yaw). The chevron's tip is up, so the angle is atan2(-x, y).
            float yaw = player.transform.eulerAngles.y * Mathf.Deg2Rad;
            float headingX = Mathf.Sin(yaw);
            float headingY = -Mathf.Cos(yaw);
            float angle = Mathf.Atan2(-headingX, headingY) * Mathf.Rad2Deg;
            chevron.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void PlaceMarkers()
        {
            if (contour == null) return;

            HudMapLayout.PlaceAt(pinB, MapToUi(HudMapLayout.BankSampahPin));
            HudMapLayout.PlaceAt(pinM, MapToUi(HudMapLayout.MedisB3Pin));
            HudMapLayout.PlaceAt(pinK, MapToUi(HudMapLayout.KarantinaPin));
            HudMapLayout.PlaceAt(pinP, MapToUi(HudMapLayout.PengepulPin));
            HudMapLayout.PlaceAt(pinKD, MapToUi(HudMapLayout.KopdesPin));

            Vector2 dam = MapToUi(HudMapLayout.DamPoint());
            HudMapLayout.PlaceAt(damMarker, dam);
            if (damLabelRect != null) damLabelRect.anchoredPosition = dam + new Vector2(-32f, -26f);
        }

        private Vector2 MapToUi(Vector2 mapPoint)
        {
            return HudMapLayout.MapToUi(mapPoint, contour.anchoredPosition, contour.sizeDelta);
        }

        private void Refresh()
        {
            if (manager == null) return;
            if (nearHub) UpdateDockSheet(); // cargo changed: keep the deposit preview truthful

            float hpRatio = manager.maxPlayerHealth > 0f ? Mathf.Clamp01(manager.playerHealth / manager.maxPlayerHealth) : 0f;
            int filled = Mathf.RoundToInt(hpRatio * rampCells.Length);
            Color filledColor = manager.playerHealth <= 40f ? Alert : Ink;
            for (int i = 0; i < rampCells.Length; i++)
            {
                if (rampCells[i] != null) rampCells[i].color = i < filled ? filledColor : Track;
            }

            SetText(hpValue, Mathf.RoundToInt(manager.playerHealth).ToString(Invariant));
            SetText(siagaLevel, "SIAGA " + manager.SiagaLevel.ToString(Invariant));
            SetText(waterMeters, FormatMeters(manager.currentWaterLevelY));
            if (filtrationDot != null) filtrationDot.color = SiagaDotColor(manager.SiagaLevel);
            if (ruler != null)
            {
                float t = Mathf.Clamp01(Mathf.InverseLerp(-0.25f, 2.45f, manager.currentWaterLevelY));
                ruler.anchoredPosition = new Vector2(200f + t * 120f, ruler.anchoredPosition.y);
            }

            float gunungRatio = Mathf.Clamp01(manager.gunungSampahHealth);
            SetText(gunungPercent, Mathf.RoundToInt(gunungRatio * 100f).ToString(Invariant) + "%");
            if (gunungHatchMask != null)
            {
                gunungHatchMask.sizeDelta = new Vector2(240f * gunungRatio, gunungHatchMask.sizeDelta.y);
            }
            SetText(clarityPercent, Mathf.RoundToInt(manager.waterClarity * 100f).ToString(Invariant) + "%");
            if (clarityFill != null)
            {
                clarityFill.sizeDelta = new Vector2(240f * Mathf.Clamp01(manager.waterClarity), clarityFill.sizeDelta.y);
            }

            SetText(monsunTimer, FormatClock(manager.monsoonCountdownRemaining));
            SetText(monsunLabel, manager.isMonsoonStorm ? "BADAI" : "MONSUN");
            UpdateClock(false);
            SetText(damLabel, "DAM " + Mathf.RoundToInt(gunungRatio * 100f).ToString(Invariant) + "%");

            bool hasBiohazard = manager.biohazardCargo > 0;
            SetActive(biohazardStrip, hasBiohazard);
            if (hasBiohazard)
            {
                string bioLabel = manager.IsBiohazardDotActive
                    ? "BIOHAZARD · PAPARAN AKTIF! KE KARANTINA (K)"
                    : "BIOHAZARD · KE KARANTINA (K) · " + Mathf.CeilToInt(manager.BiohazardGraceRemaining).ToString(Invariant) + "s";
                SetText(biohazardCountdown, bioLabel);
                if (biohazardHatchMask != null)
                {
                    float graceRatio = manager.biohazardGraceSeconds > 0f
                        ? Mathf.Clamp01(manager.BiohazardGraceRemaining / manager.biohazardGraceSeconds)
                        : 0f;
                    biohazardHatchMask.sizeDelta = new Vector2(780f * graceRatio, biohazardHatchMask.sizeDelta.y);
                }
            }

            SetActive(sellLockStrip, manager.IsSellLocked);

            SetText(normalCount, manager.normalCargo.ToString(Invariant));
            SetText(medisCount, manager.medicalCargo.ToString(Invariant));
            SetText(bioCount, manager.biohazardCargo.ToString(Invariant));
            SetText(kas, "Rp " + FormatRupiah(manager.rupiah));
            SetText(muatan, manager.cargoCount.ToString(Invariant) + " / " + manager.cargoCapacity.ToString(Invariant));
            SetText(warga, manager.communityTrust.ToString(Invariant));
        }

        private void UpdateClock(bool force)
        {
            if (clockTime == null) return;
            KaliDayNightCycle cycle = KaliDayNightCycle.Instance;
            if (cycle == null) return;
            int minute = cycle.ClockMinuteOfDay;
            if (!force && minute == lastClockMinute) return;
            lastClockMinute = minute;
            SetText(clockTime, cycle.ClockText);
        }

        private void HandleToolUnlocked(ToolDefinition tool)
        {
            if (tool == null || toast == null || toastText == null) return;

            toastQueue.Enqueue("Alat Baru: #" + tool.Index.ToString("00", Invariant) + " " + tool.DisplayName);
        }

        private static Color SiagaDotColor(int siagaLevel)
        {
            switch (siagaLevel)
            {
                case 1: return SiagaRed;
                case 2: return SiagaOrange;
                case 3: return SiagaAmber;
                default: return SiagaGreen;
            }
        }

        private static string FormatMeters(float levelY)
        {
            string sign = levelY >= 0f ? "+" : string.Empty;
            return sign + levelY.ToString("0.00", Invariant) + "m";
        }

        private static string FormatClock(float seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (total / 60).ToString("00", Invariant) + ":" + (total % 60).ToString("00", Invariant);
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

        private GameObject FindGo(string path)
        {
            Transform t = transform.Find(path);
            return t != null ? t.gameObject : null;
        }

        private static void SetText(TMP_Text target, string value)
        {
            if (target != null) target.text = value;
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active) target.SetActive(active);
        }
    }
}
