using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;
using KaliRiverSweeper.UI;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // Playtest 2026-11-29: crosshair advice matches the pickup rules, and box pickup timing shows only at the box.
        private static void VerifyHudAdviceAndStationSheet()
        {
            VerifyTutorialSteps();

            // Tap once or hold to keep scooping.
            bool holding = false;
            bool Wants(bool pressed, bool held, bool blocked = false, bool full = false) =>
                KaliPlayerController.ScoopWanted(ref holding, pressed, held, blocked, full);
            Assert(Wants(true, true) && Wants(false, true) && !Wants(false, false) && !Wants(false, true), "A press scoops, holding repeats, release ends it");
            Assert(Wants(true, false), "A tap shorter than a frame still scoops");
            Assert(!Wants(true, true, blocked: true) && !Wants(false, true), "A press on a button never turns into scooping");
            Assert(Wants(true, true, full: true) && !Wants(false, true, full: true) && Wants(false, true), "A full bag warns on the press only and resumes once there is room");

            KaliHud baked = UnityEngine.Object.FindObjectOfType<KaliHud>();
            Assert(baked != null && baked.headingFont != null && baked.monoFont != null, "Baked scene has the KaliHud with its fonts");
            Assert(baked.toolIcons.Length == ToolCatalog.AllTools.Count && System.Array.TrueForAll(baked.toolIcons, t => t != null), "Every tool has an ink icon");
            Assert(baked.wasteIcons.Length == 4 && System.Array.TrueForAll(baked.wasteIcons, t => t != null), "All waste icons are wired");
            GameObject oldHud = GameObject.Find("Canvas_HUD");
            Assert(oldHud == null, "The old Canvas_HUD is switched off");

            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                KaliBundleField field = QaField;
                field.Clear();
                Vector3 at = QaCenter(20f);
                field.Pour(WasteClass.Medical, 1);
                Assert(field.TryFindNearest(new Vector3(0f, 0f, KaliBundleField.SourceZ), out Vector3 medical, out _, WasteClass.Medical), "A medical bundle exists");
                Vector3 player = medical + Vector3.left * 1.5f;

                gm.hotbar[1] = 0;
                gm.SelectSlot(0);
                AimAdvice none = KaliAimAdvisor.Evaluate(gm, field, medical, player, false);
                Assert(none.Show && none.Blocked && none.SwitchSlot < 0 && none.Action.Contains("Butuh Capit"), "Spoon on medical without Capit: buy one (" + none.Action + ")");

                gm.hotbar[1] = 3;
                AimAdvice swap = KaliAimAdvisor.Evaluate(gm, field, medical, player, false);
                Assert(swap.Blocked && swap.SwitchSlot == 1 && swap.Action == "Ganti ke Capit", "Spoon on medical with Capit owned: switch to slot 2");
                int before = field.Count;

                gm.SelectSlot(1);
                AimAdvice ok = KaliAimAdvisor.Evaluate(gm, field, medical, player, false);
                Assert(!ok.Blocked && ok.Action.StartsWith("Klik kiri") && ok.Detail.Contains("Risiko"), "Capit on medical: click, with the prick risk");
                Assert(field.Count == before && gm.cargoCount == 0, "Advice never moves a bundle");

                // A scoop aimed at the needle still takes a full batch of the Normal waste beside it: say so.
                gm.hotbar[0] = 2;
                gm.SelectSlot(0);
                for (int i = 0; i < 400; i++) field.Pour(WasteClass.Normal, 1);
                Vector3 mixed = medical;
                if (field.TryFindNearest(mixed, out _, out _, WasteClass.Normal, gm.ScoopRadius, false, player, gm.ScoopReach(false)))
                {
                    AimAdvice both = KaliAimAdvisor.Evaluate(gm, field, mixed, player, false);
                    Assert(!both.Show || both.Class != WasteClass.Medical || both.Detail.Contains($"maks. {ToolCatalog.GetTool(2).BatchCount}"),
                        "The fallback count matches the scoop's batch: " + both.Detail);
                }

                gm.cargoCapacity = 0;
                Assert(KaliAimAdvisor.Evaluate(gm, field, medical, player, false).Action == "Muatan penuh", "Full cargo is said first");
                gm.cargoCapacity = 40;
                Assert(!KaliAimAdvisor.Evaluate(gm, field, medical + Vector3.right * 200f, player, false).Show, "Nothing under the crosshair, no card");

                // Station sheet: pickup timing only while standing at a box that holds something.
                var host = ctx.Track(new GameObject("QA_Hud"));
                KaliHud hud = host.AddComponent<KaliHud>();
                hud.Build();
                var playerGo = ctx.Track(new GameObject("QA_HudPlayer"));
                playerGo.AddComponent<CharacterController>().enabled = false;
                KaliPlayerController who = playerGo.AddComponent<KaliPlayerController>();
                var boxes = ctx.Track(new GameObject("QA_HudBoxes")).AddComponent<KaliDropBoxManager>();
                boxes.Configure(new System.Collections.Generic.List<KaliDropBoxManager.Box>
                {
                    new KaliDropBoxManager.Box { hubName = "Kotak QA", station = DiscardStationType.BankSampah, bin = host.transform, point = host.transform }
                }, null, null, null, null);
                var instance = typeof(KaliDropBoxManager).GetProperty("Instance");
                object previous = instance.GetValue(null);
                instance.GetSetMethod(true).Invoke(null, new object[] { boxes });
                try
                {
                    field.Pour(WasteClass.Normal, 3);
                    Assert(QaPickup(gm, WasteClass.Normal, 2) && boxes.TryDeposit("Kotak QA", gm), "Put waste in the box");
                    string Pickup()
                    {
                        hud.Refresh(gm, who, 1f);
                        foreach (Text t in host.GetComponentsInChildren<Text>(true))
                            if (t.name == "Pickup") return t.gameObject.activeInHierarchy ? t.text : string.Empty;
                        return null;
                    }
                    Assert(Pickup() == string.Empty, "Away from the box, no pickup timing is shown");
                    SetProperty(who, "HasNearbyHub", true);
                    SetProperty(who, "NearbyHubName", "Kotak QA");
                    SetProperty(who, "NearbyStationType", DiscardStationType.BankSampah);
                    string shown = Pickup();
                    Assert(shown != null && shown.Contains("Petugas datang"), "At the box the sheet says when the petugas comes (" + shown + ")");
                    SetProperty(who, "NearbyHubName", "Bank Sampah Berkah");
                    Assert(Pickup() == string.Empty, "A main station shows no pickup timing");

                    var cycle = UnityEngine.Object.FindObjectOfType<KaliDayNightCycle>();
                    Assert(cycle != null, "The scene has a day cycle");
                    var day = typeof(KaliDayNightCycle).GetProperty("Instance");
                    object dayBefore = day.GetValue(null);
                    day.GetSetMethod(true).Invoke(null, new object[] { cycle });
                    hud.Refresh(gm, who, 1f);
                    Text clock = System.Array.Find(host.GetComponentsInChildren<Text>(true), t => t.name == "Clock");
                    string said = clock != null ? clock.text : null;
                    day.GetSetMethod(true).Invoke(null, new[] { dayBefore });
                    Assert(said == "JAM " + cycle.ClockText, "The HUD shows the day clock (" + said + ")");
                }
                finally
                {
                    instance.GetSetMethod(true).Invoke(null, new[] { previous });
                }

                // KaliHud.Build() must not wipe KaliTutorial.PrefKey, Pause has "Saya terjebak", Settings has "Tampilkan Tutorial Lagi".
                bool hadTutKey = PlayerPrefs.HasKey(KaliTutorial.PrefKey);
                int savedTutVal = PlayerPrefs.GetInt(KaliTutorial.PrefKey, 0);
                string tempSavePath = Path.Combine(Path.GetTempPath(), "kali_qa_startmenu_save.json");
                try
                {
                    PlayerPrefs.SetInt(KaliTutorial.PrefKey, 1);
                    var hudHost2 = ctx.Track(new GameObject("QA_HudPersist"));
                    KaliHud hud2 = hudHost2.AddComponent<KaliHud>();
                    hud2.Build();
                    Assert(PlayerPrefs.GetInt(KaliTutorial.PrefKey, 0) == 1, "KaliHud.Build() preserves already-set KaliTutorial.PrefKey");

                    bool hasStuckBtn = false, hasTutAgainBtn = false;
                    foreach (Button b in hudHost2.GetComponentsInChildren<Button>(true))
                    {
                        Text lbl = b.GetComponentInChildren<Text>(true);
                        if (lbl == null) continue;
                        if (lbl.text == "Saya terjebak") hasStuckBtn = true;
                        else if (lbl.text == "Tampilkan Tutorial Lagi") hasTutAgainBtn = true;
                    }
                    Assert(hasStuckBtn, "KaliHud Pause menu contains 'Saya terjebak' button");
                    Assert(hasTutAgainBtn, "KaliHud Settings menu contains 'Tampilkan Tutorial Lagi' button");

                    KaliTutorial.ShowAgain();
                    Assert(!PlayerPrefs.HasKey(KaliTutorial.PrefKey) && new KaliTutorial().Visible,
                        "KaliTutorial.ShowAgain() deletes PrefKey so tutorial becomes visible again");

                    // KaliStartMenuController Save v2 parity & Settings "Tampilkan Tutorial Lagi" button.
                    KaliStartMenuController sceneMenu = UnityEngine.Object.FindObjectOfType<KaliStartMenuController>(true);
                    if (sceneMenu != null)
                    {
                        GameObject menuGo = ctx.Track(UnityEngine.Object.Instantiate(sceneMenu.gameObject));
                        KaliStartMenuController menu = menuGo.GetComponent<KaliStartMenuController>();
                        KaliSave.PathOverride = tempSavePath;
                        if (File.Exists(tempSavePath)) File.Delete(tempSavePath);
                        if (File.Exists(tempSavePath + ".bak")) File.Delete(tempSavePath + ".bak");

                        Assert(KaliSave.Write(gm.CaptureSave()), "Write temp Save v2 for StartMenu QA");
                        InvokeNonPublic(menu, "Awake");
                        InvokeNonPublic(menu, "ApplyState", KaliGameState.Title);

                        FieldInfo startLblF = typeof(KaliStartMenuController).GetField("startLabel", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo saveLblF = typeof(KaliStartMenuController).GetField("saveLabel", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo newGameBtnF = typeof(KaliStartMenuController).GetField("newGameButton", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo newGameLblF = typeof(KaliStartMenuController).GetField("newGameLabel", BindingFlags.Instance | BindingFlags.NonPublic);

                        Text startLbl = startLblF?.GetValue(menu) as Text;
                        Text saveLbl = saveLblF?.GetValue(menu) as Text;
                        Button newGameBtn = newGameBtnF?.GetValue(menu) as Button;
                        Text newGameLbl = newGameLblF?.GetValue(menu) as Text;

                        Assert(startLbl != null && startLbl.text.StartsWith("Lanjutkan"), "StartMenu shows 'Lanjutkan' when save exists");
                        Assert(saveLbl != null && saveLbl.gameObject.activeSelf && saveLbl.text.StartsWith("Tersimpan "),
                            "StartMenu shows 'Tersimpan ...' subtitle when save exists");
                        Assert(newGameBtn != null && newGameBtn.gameObject.activeSelf && newGameLbl != null && newGameLbl.text == "Permainan baru",
                            "StartMenu shows 'Permainan baru' when save exists");

                        // Permainan baru asks with the Tidak / Ya dialog: Tidak keeps the save, Ya deletes it.
                        InvokeNonPublic(menu, "ConfirmNewGame");
                        Assert(KaliConfirmDialog.IsOpen && KaliSave.Read() != null,
                            "Permainan baru opens the confirm dialog without deleting save");
                        KaliConfirmDialog.AnswerForTest(false);
                        Assert(!KaliConfirmDialog.IsOpen && KaliSave.Read() != null, "Tidak closes the dialog and keeps the save");
                        InvokeNonPublic(menu, "ConfirmNewGame");
                        KaliConfirmDialog.AnswerForTest(true);
                        Assert(KaliSave.Read() == null, "Ya on Permainan baru deletes save");
                        InvokeNonPublic(menu, "RefreshTitleSave");
                        Assert(startLbl.text.StartsWith("Mulai") && !saveLbl.gameObject.activeSelf && !newGameBtn.gameObject.activeSelf,
                            "Deleting save restores 'Mulai' and hides save subtitle + Permainan baru");

                        // Settings panel has "Tampilkan Tutorial Lagi" button.
                        InvokeNonPublic(menu, "ToggleSubCard", 1, false);
                        Button tutBtn = null;
                        foreach (Button b in menuGo.GetComponentsInChildren<Button>(true))
                        {
                            Text t = b.GetComponentInChildren<Text>(true);
                            if (t != null && t.text == "Tampilkan Tutorial Lagi") { tutBtn = b; break; }
                        }
                        Assert(tutBtn != null, "StartMenu Settings panel has 'Tampilkan Tutorial Lagi' button");
                        PlayerPrefs.SetInt(KaliTutorial.PrefKey, 1);
                        tutBtn.onClick.Invoke();
                        Assert(!PlayerPrefs.HasKey(KaliTutorial.PrefKey), "StartMenu 'Tampilkan Tutorial Lagi' clears KaliTutorial.PrefKey");
                    }
                }
                finally
                {
                    KaliSave.PathOverride = null;
                    if (File.Exists(tempSavePath)) File.Delete(tempSavePath);
                    if (File.Exists(tempSavePath + ".bak")) File.Delete(tempSavePath + ".bak");
                    if (hadTutKey) PlayerPrefs.SetInt(KaliTutorial.PrefKey, savedTutVal);
                    else PlayerPrefs.DeleteKey(KaliTutorial.PrefKey);
                    PlayerPrefs.Save();
                }
            }
        }

        // Opening tutorial: the five steps in order, skip and finish both set the saved key, and a new run restarts it.
        private static void VerifyTutorialSteps()
        {
            bool hadKey = PlayerPrefs.HasKey(KaliTutorial.PrefKey);
            int saved = PlayerPrefs.GetInt(KaliTutorial.PrefKey, 0);
            try
            {
                PlayerPrefs.DeleteKey(KaliTutorial.PrefKey);
                var t = new KaliTutorial();
                Assert(t.Visible && t.Step == 0 && t.Counter == "Tutorial 1/5", "A new player starts at tutorial 1/5");
                t.Tick(2f, false, 0.1f);
                Assert(t.Step == 0, "Two metres of walking is not yet step 1");
                t.Tick(1.5f, false, 0.1f);
                Assert(t.Step == 1, "Three metres of walking completes step 1");
                t.Notify(KaliTutorial.Milestone.Grabbed);
                t.Tick(5f, false, 0.1f);
                Assert(t.Step == 1, "Walking without Shift does not complete the sprint step");
                t.Tick(3f, true, 0.1f);
                Assert(t.Step == 2 && t.Line.StartsWith("Arahkan"), "Three metres with Shift completes step 2");
                t.Notify(KaliTutorial.Milestone.Deposited);
                Assert(t.Step == 2, "A deposit before a grab does not skip ahead");
                t.Notify(KaliTutorial.Milestone.Grabbed);
                t.Notify(KaliTutorial.Milestone.Deposited);
                Assert(t.Step == 4 && t.Line.StartsWith("Beli alat"), "A grab then a deposit reaches the shop step");
                t.Notify(KaliTutorial.Milestone.Shop);
                Assert(t.Finished && t.Line == "Selesai!" && t.Counter == "Tutorial 5/5", "Opening the shop finishes the tutorial");
                Assert(PlayerPrefs.GetInt(KaliTutorial.PrefKey, 0) == 1, "Finishing saves the key at once");
                t.Tick(KaliTutorial.FinishedSeconds + 0.1f, false, KaliTutorial.FinishedSeconds + 0.1f);
                Assert(!t.Visible, "The Selesai card goes away after a few seconds");
                Assert(!new KaliTutorial().Visible, "A later session with the key set does not show the tutorial");

                PlayerPrefs.DeleteKey(KaliTutorial.PrefKey);
                var skipped = new KaliTutorial();
                skipped.Skip();
                Assert(!skipped.Visible && PlayerPrefs.GetInt(KaliTutorial.PrefKey, 0) == 1, "Backspace skips and saves the key");

                PlayerPrefs.DeleteKey(KaliTutorial.PrefKey);
                var restart = new KaliTutorial();
                restart.Notify(KaliTutorial.Milestone.Walked);
                restart.Reset();
                Assert(restart.Visible && restart.Step == 0, "A new run starts the unfinished tutorial over");
            }
            finally
            {
                if (hadKey) PlayerPrefs.SetInt(KaliTutorial.PrefKey, saved);
                else PlayerPrefs.DeleteKey(KaliTutorial.PrefKey);
                PlayerPrefs.Save();
            }
        }

        private static void SetProperty(object target, string name, object value) =>
            target.GetType().GetProperty(name).GetSetMethod(true).Invoke(target, new[] { value });
    }
}
