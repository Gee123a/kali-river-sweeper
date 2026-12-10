using System;
using UnityEngine;

namespace KaliRiverSweeper.Core
{
    // Saving. Version 2 (Wesley 6 Dec) also keeps the clock, where the player stands and looks, whether they ride the
    // boat or the excavator, and where the excavator is parked. River bundles still respawn spread along the river.
    public partial class RiverGameManager
    {
        public const float AutosaveSeconds = 30f;

        private float autosaveTimer;

        /// <summary>Real time of the last successful save, for the HUD's "Tersimpan" label.</summary>
        public float LastSavedAt { get; private set; } = -100f;

        /// <summary>Saves a run in progress. Does nothing on the title screen or after an ending.</summary>
        public bool SaveNow()
        {
            if (!Application.isPlaying || State == KaliGameState.Title || activeEnding != GameEnding.None) return false;
            autosaveTimer = 0f;
            if (!KaliSave.Write(CaptureSave())) return false;
            LastSavedAt = Time.unscaledTime;
            return true;
        }

        private void TickAutosave()
        {
            if (State != KaliGameState.Playing) return;
            autosaveTimer += Time.unscaledDeltaTime;
            if (autosaveTimer >= AutosaveSeconds) SaveNow();
        }

        private void OnApplicationQuit() => SaveNow();

        public KaliSaveData CaptureSave()
        {
            StashCargo(); // the active holder lives in the cargo fields until stashed
            var data = new KaliSaveData
            {
                rupiah = rupiah, cumulativeEarnings = cumulativeEarnings, plastik = plastik, apd = apd, logam = logam,
                totalScooped = totalScooped, recycledKg = recycledKg, flushedKg = flushedKg,
                medicalWasteSecured = medicalWasteSecured, biohazardWasteSecured = biohazardWasteSecured,
                infectionIncidents = infectionIncidents, wrongDiscardCount = wrongDiscardCount,
                totalFinesPaid = totalFinesPaid, unpaidFineDebt = unpaidFineDebt, pengepulHazardDumped = pengepulHazardDumped,
                communityTrust = communityTrust, trustAudit = isTrustAuditPenaltyActive,
                playerHealth = playerHealth, swimStamina = swimStamina, biohazardExposureTimer = biohazardExposureTimer,
                extraJossSeconds = ExtraJossSecondsLeft,
                hotbar = (int[])hotbar.Clone(), activeSlot = activeSlot,
                galah = galahUnlocked, sack = sackOwned, gerobak = gerobakOwned, sampan = sampanUnlocked,
                boom = trashBoomActive, excavator = excavatorUnlocked, truk = trukOwned, bins = kampungBinsInstalled,
                crewLevel = crewLevel, crewUpkeepTimer = crewUpkeepTimer, crewUpkeepUnpaid = crewUpkeepUnpaid,
                storage = new int[18], // 6 holders x 3 classes (Truk added 9 Dec; older 15-slot saves still load)
                mountainHp = mountainHp, stockNormal = stockNormal, stockMedical = stockMedical, stockBiohazard = stockBiohazard,
                rainRiseY = rainRiseY, monsoonCountdown = monsoonCountdownRemaining, boomTimer = boomTimer,
                storm = isMonsoonStorm, stormWarned = stormWarned, stormsSurvived = stormsSurvived,
                objPickup = objPickup, objDeposit = objDeposit, objHazard = objHazard, objTool = objTool,
                objHazardTimer = objHazardTimer
            };
            for (int i = 0; i < data.storage.Length; i++)
                data.storage[i] = storage.CountOf((KaliStorage.Holder)(i / 3), (WasteClass)(i % 3));

            KaliBundleField field = BundleField;
            if (field != null)
            {
                data.riverNormal = field.CountOf(WasteClass.Normal);
                data.riverMedical = field.CountOf(WasteClass.Medical);
                data.riverBiohazard = field.CountOf(WasteClass.Biohazard);
            }
            if (KaliQuestManager.Instance != null)
            {
                data.questsDone = KaliQuestManager.Instance.CaptureDone();
                data.doneQuestIds = KaliQuestManager.Instance.CaptureDoneIds();
            }
            if (KaliDropBoxManager.Instance != null)
                KaliDropBoxManager.Instance.CapturePending(out data.boxPending, out data.boxTimeLeft);
            if (KaliDayNightCycle.Instance != null) data.clockHour = KaliDayNightCycle.Instance.CurrentHour;
            KaliRiverSweeper.Player.KaliPlayerController player = FindObjectOfType<KaliRiverSweeper.Player.KaliPlayerController>();
            if (player != null) player.CaptureSavePose(data);
            return data;
        }

        public void ApplySave(KaliSaveData data)
        {
            ResetRun(); // same clean slate as a restart, then the saved values go on top

            rupiah = data.rupiah;
            cumulativeEarnings = data.cumulativeEarnings;
            highestUnlockedToolIndex = ToolCatalog.GetHighestUnlockedIndex(cumulativeEarnings);
            plastik = data.plastik; apd = data.apd; logam = data.logam;
            totalScooped = data.totalScooped; recycledKg = data.recycledKg; flushedKg = data.flushedKg;
            medicalWasteSecured = data.medicalWasteSecured; biohazardWasteSecured = data.biohazardWasteSecured;
            infectionIncidents = data.infectionIncidents; wrongDiscardCount = data.wrongDiscardCount;
            totalFinesPaid = data.totalFinesPaid; unpaidFineDebt = data.unpaidFineDebt;
            pengepulHazardDumped = data.pengepulHazardDumped;
            communityTrust = data.communityTrust; isTrustAuditPenaltyActive = data.trustAudit;
            playerHealth = Mathf.Clamp(data.playerHealth, 1f, maxPlayerHealth);
            swimStamina = data.swimStamina;
            biohazardExposureTimer = data.biohazardExposureTimer;
            extraJossUntil = data.extraJossSeconds > 0f ? Time.time + data.extraJossSeconds : -1f;

            for (int i = 0; i < HotbarSize; i++) hotbar[i] = Mathf.Clamp(data.hotbar[i], 0, 20);
            activeSlot = Mathf.Clamp(data.activeSlot, 0, HotbarSize - 1);
            if (hotbar[activeSlot] == 0) activeSlot = 0;
            equippedToolIndex = Mathf.Max(1, hotbar[activeSlot]);

            galahUnlocked = data.galah; sackOwned = data.sack; gerobakOwned = data.gerobak;
            sampanUnlocked = data.sampan; trashBoomActive = data.boom; excavatorUnlocked = data.excavator; trukOwned = data.truk;
            kampungBinsInstalled = data.bins;
            crewLevel = Mathf.Clamp(data.crewLevel, 0, CrewLevels.Length);
            crewUpkeepTimer = data.crewUpkeepTimer; crewUpkeepUnpaid = data.crewUpkeepUnpaid;

            storage = new KaliStorage();
            for (int i = 0; i < data.storage.Length; i++)
                storage.Add((KaliStorage.Holder)(i / 3), (WasteClass)(i % 3), data.storage[i]);
            LoadHolder();

            mountainHp = data.mountainHp;
            stockNormal = data.stockNormal; stockMedical = data.stockMedical; stockBiohazard = data.stockBiohazard;
            KaliBundleField field = BundleField;
            if (field != null)
            {
                // ponytail: bundle positions are not saved, so a jam at Pintu Air spreads along the river again.
                field.Clear();
                field.SeedRiver(data.riverNormal, data.riverMedical, data.riverBiohazard);
            }
            gunungSampahHealth = visualFraction = mountainHp / (float)MountainHpStart;
            foreach (GunungNodeController node in FindObjectsOfType<GunungNodeController>(true)) node.SetFraction(gunungSampahHealth);
            // Villagers adopt the restored stage silently: no greeting for a stage this run already saw.
            KaliAmbientNpc.AdoptRiverStage(KaliNpcDialogue.RiverStage(this));

            objPickup = data.objPickup; objDeposit = data.objDeposit; objHazard = data.objHazard; objTool = data.objTool;
            objHazardTimer = data.objHazardTimer;

            // Quests before weather restoration.
            if (KaliQuestManager.Instance != null) KaliQuestManager.Instance.RestoreDone(data.questsDone, data.doneQuestIds);
            if (KaliDropBoxManager.Instance != null)
                KaliDropBoxManager.Instance.RestorePending(data.boxPending, data.boxTimeLeft);

            stormsSurvived = data.stormsSurvived; stormWarned = data.stormWarned; boomTimer = data.boomTimer;
            SetWeather(data.storm);
            monsoonCountdownRemaining = data.monsoonCountdown;
            rainRiseY = data.rainRiseY;
            RecalculateWaterMetrics();

            OnHotbarChanged?.Invoke();
            OnEquippedToolChanged?.Invoke(EquippedTool);
            KaliEasterEggKeeper keeper = FindObjectOfType<KaliEasterEggKeeper>();
            if (keeper != null) keeper.HideOwned();

            if (KaliDayNightCycle.Instance != null) KaliDayNightCycle.Instance.SetHour(data.clockHour);
            KaliRiverSweeper.Player.KaliPlayerController player = FindObjectOfType<KaliRiverSweeper.Player.KaliPlayerController>();
            if (player != null) player.ApplySavePose(data); // after ResetRun put everyone back at the start
            RefreshObjective();
            NotifyState();
        }
    }
}
