using UnityEditor;
using UnityEngine;

namespace KaliRiverSweeper.Audio.Editor
{
    /// <summary>
    /// Builds Assets/_Project/Audio/Prefabs/Audio_Director.prefab with all generated WAV clips wired.
    /// Run from menu: KALI > Audio > Build Audio_Director.
    /// </summary>
    public static class KaliAudioPrefabBuilder
    {
        private const string ClipFolder = "Assets/_Project/Audio/Clips/";
        private const string PrefabFolder = "Assets/_Project/Audio/Prefabs";
        private const string PrefabPath = PrefabFolder + "/Audio_Director.prefab";

        [MenuItem("KALI/Audio/Build Audio_Director")]
        public static void Build()
        {
            AssetDatabase.Refresh(); // import freshly generated WAVs before loading them
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Audio", "Prefabs");
            }

            GameObject root = new GameObject("Audio_Director", typeof(KaliAudioDirector));
            KaliAudioDirector director = root.GetComponent<KaliAudioDirector>();

            director.bgmKalimasTheme = LoadClip("BGM_KalimasTheme.wav");
            director.ambRiverCalm = LoadClip("AMB_RiverCalm.wav");
            director.ambMonsoonStorm = LoadClip("AMB_MonsoonStorm.wav");
            director.ambBoatEngine = LoadClip("AMB_BoatEngine.wav");
            director.ambTrashDense = LoadClip("AMB_TrashDense.wav");
            director.sfxWaterSplash = LoadClip("SFX_WaterSplashMuddy.wav");
            director.sfxScoopBig = LoadClip("SFX_ScoopBig.wav");
            director.sfxGunungAvalanche = LoadClip("SFX_GunungAvalanche.wav");
            director.sfxSirenSiaga = LoadClip("SFX_SirenSiaga.wav");
            director.sfxBiohazardGeiger = LoadClip("SFX_BiohazardGeiger.wav");
            director.sfxMedicalPrickAlert = LoadClip("SFX_MedicalPrickAlert.wav");
            director.sfxDangerBeep = LoadClip("SFX_DangerBeep.wav");
            director.sfxDump = LoadClip("SFX_Dump.wav");
            director.sfxPurchase = LoadClip("SFX_Purchase.wav");
            director.sfxStationPass = LoadClip("SFX_StationPass.wav");
            director.sfxStationFineBuzzer = LoadClip("SFX_StationFineBuzzer.wav");
            director.sfxToolUnlockFanfare = LoadClip("SFX_ToolUnlockFanfare.wav");
            director.sfxEquipClick = LoadClip("SFX_EquipClick.wav");
            director.sfxVictorySdg = LoadClip("SFX_VictorySdg.wav");
            director.sfxEndingFail = LoadClip("SFX_EndingFail.wav");
            director.cueClips = System.Array.ConvertAll(System.Enum.GetNames(typeof(KaliCue)), n => LoadClip($"SFX_UI_{n}.wav"));
            director.sfxSwimStroke = LoadClip("SFX_SwimStroke.wav");
            director.sfxSwimTread = LoadClip("SFX_SwimTread.wav");
            director.sfxSwimEnter = LoadClip("SFX_SwimEnter.wav");
            director.sfxSwimExit = LoadClip("SFX_SwimExit.wav");
            director.sfxDepositNormal = LoadClip("SFX_DepositNormal.wav");
            director.sfxDepositMedical = LoadClip("SFX_DepositMedical.wav");
            director.sfxDepositBio = LoadClip("SFX_DepositBio.wav");
            director.sfxPayoutCoins = LoadClip("SFX_PayoutCoins.wav");
            director.stepGrass = LoadSteps("SFX_Step_Grass");
            director.stepDirt = LoadSteps("SFX_Footstep");
            director.stepWood = LoadSteps("SFX_Step_Wood");
            director.stepConcrete = LoadSteps("SFX_Step_Concrete");
            director.stepWading = LoadSteps("SFX_Step_Wading");
            director.stepBoat = LoadSteps("SFX_Step_Boat");
            director.sfxExcavatorEngine = LoadClip("SFX_ExcavatorEngine.wav");
            director.sfxTruckEngine = LoadClip("SFX_TruckEngine.wav");
            director.sfxNpcTalkBlip = LoadClip("SFX_NpcTalkBlip.wav");
            director.sfxQuestComplete = LoadClip("SFX_QuestComplete.wav");
            director.voStorm = LoadClip("VO_Storm.wav");
            director.voBark1 = LoadClip("VO_Bark1.wav");
            director.voBark2 = LoadClip("VO_Bark2.wav");
            director.voBark3 = LoadClip("VO_Bark3.wav");
            director.voBark4 = LoadClip("VO_Bark4.wav");
            director.sfxKidsLaugh = LoadClip("SFX_KidsLaugh.wav");
            director.sfxKidsCheer = LoadClip("SFX_KidsCheer.wav");

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.Refresh();
            Debug.Log("Audio_Director prefab written to " + PrefabPath);
        }

        private static AudioClip[] LoadSteps(string prefix)
        {
            return new[] { LoadClip(prefix + "1.wav"), LoadClip(prefix + "2.wav"), LoadClip(prefix + "3.wav") };
        }

        private static AudioClip LoadClip(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<AudioClip>(ClipFolder + fileName);
        }
    }
}
