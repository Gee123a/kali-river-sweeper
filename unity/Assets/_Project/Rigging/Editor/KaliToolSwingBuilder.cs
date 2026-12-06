#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace KaliRiverSweeper.RiggingEditor
{
    /// <summary>
    /// Task 5C: wires the first-person tool swing.
    /// Menu: KALI > JC > Build Tool Swing Rig.
    ///   Rigging/Animation/AC_PlayerToolSwing.controller  (Generic: Idle_Hold default, SerokanScoop / GancoHookSwing
    ///                                                     one-shots via triggers "Scoop" / "Hook", back to Idle_Hold)
    ///   Rigging/PF_PlayerArms.prefab                      (SK_PlayerArms + Animator, tools go under .../ToolHolder)
    ///   Rigging/PF_ToolHolderRig.prefab                   (Anim_PlayerToolSwing without arms, same controller layout)
    /// J2 / J3: int ToolFamily (set by KaliArmsDriver from the equipped tool) picks which take a Scoop / Hook trigger plays;
    /// PickUp / PutAway / Dump play AmbilAlat / SetorMuatan / BuangMuatan. Without a family (-1) Scoop / Hook keep the
    /// old SerokanScoop / GancoHookSwing.
    /// Usage (Ivan): put the prefab under Main Camera/ToolSocket at local 0, parent the equipped PF_Tool_* under its
    /// ToolHolder at localRotation Euler(65, -8, 0), fire SetTrigger("Scoop") / SetTrigger("Hook") on use, and turn off
    /// the procedural ToolSocket rock so the two motions do not add up (see Rigging/README.md).
    /// </summary>
    public static class KaliToolSwingBuilder
    {
        private const string Root = "Assets/_Project/Rigging";
        private const string ArmsFbx = Root + "/SK_PlayerArms.fbx";
        private const string HolderFbx = Root + "/Anim_PlayerToolSwing.fbx";
        private const string ArmsController = Root + "/Animation/AC_PlayerArms.controller";
        private const string HolderController = Root + "/Animation/AC_PlayerToolSwing.controller";
        public const string ScoopTrigger = "Scoop";
        public const string HookTrigger = "Hook";
        public const string ThrustTrigger = "Thrust";

        [MenuItem("KALI/JC/Build Tool Swing Rig")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Root + "/Animation")) AssetDatabase.CreateFolder(Root, "Animation");

            bool arms = BuildOne(ArmsFbx, ArmsController, Root + "/PF_PlayerArms.prefab", hasIdle: true);
            bool holder = BuildOne(HolderFbx, HolderController, Root + "/PF_ToolHolderRig.prefab", hasIdle: false);

            AssetDatabase.SaveAssets();
            Debug.Log("[KALI] Tool swing rig: PF_PlayerArms=" + arms + ", PF_ToolHolderRig=" + holder);
        }

        private static bool BuildOne(string fbxPath, string controllerPath, string prefabPath, bool hasIdle)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[KALI] Missing " + fbxPath);
                return false;
            }

            // Generic rig, loop only the idle (README: Loop Time off for the swings).
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation c in clips) c.loopTime = c.name == "Idle_Hold" || c.name == "Idle_Hang";
            importer.clipAnimations = clips;   // defaultClipAnimations = every take in the FBX, so new takes come in
            importer.SaveAndReimport();

            AnimationClip[] all = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip idle = all.FirstOrDefault(c => c.name == "Idle_Hold");
            string[] missing = FamilyTakes.Concat(EventTakes.Select(e => e.take)).Where(n => all.All(c => c.name != n)).ToArray();
            if (missing.Length > 0 || (hasIdle && idle == null))
            {
                Debug.LogError("[KALI] " + fbxPath + " is missing clips " + string.Join(", ", missing) + " (has " + string.Join(", ", all.Select(c => c.name)) + ")");
                return false;
            }
            AnimationClip Clip(string n) => all.First(c => c.name == n);

            // Rebuilt from scratch each run (asset path kept, so the GUID survives).
            AnimatorController ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (ac != null) AssetDatabase.DeleteAsset(controllerPath);
            ac = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            ac.AddParameter(ScoopTrigger, AnimatorControllerParameterType.Trigger);
            ac.AddParameter(HookTrigger, AnimatorControllerParameterType.Trigger);
            ac.AddParameter(ThrustTrigger, AnimatorControllerParameterType.Trigger);
            ac.AddParameter(new AnimatorControllerParameter { name = Rigging.KaliArmsDriver.FamilyParam, type = AnimatorControllerParameterType.Int, defaultInt = -1 });
            foreach (var e in EventTakes) ac.AddParameter(e.trigger, AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState rest = sm.AddState(hasIdle ? "Idle_Hold" : "Rest");
            rest.motion = idle;                       // null for the holder rig: bone stays at its rest pose
            sm.defaultState = rest;
            // Buckets, the cast net and pumps hang from the fist (Idle_Hang); their takes start and end there.
            AnimationClip hangClip = all.FirstOrDefault(c => c.name == "Idle_Hang");
            AnimatorState hang = null;
            if (hasIdle && hangClip != null)
            {
                hang = sm.AddState("Idle_Hang");
                hang.motion = hangClip;
                foreach (int family in HangFamilies)
                {
                    AnimatorStateTransition toHang = rest.AddTransition(hang);
                    toHang.hasExitTime = false;
                    toHang.duration = 0.2f;
                    toHang.AddCondition(AnimatorConditionMode.Equals, family, Rigging.KaliArmsDriver.FamilyParam);
                }
                AnimatorStateTransition toHold = hang.AddTransition(rest);
                toHold.hasExitTime = false;
                toHold.duration = 0.2f;
                foreach (int family in HangFamilies)
                    toHold.AddCondition(AnimatorConditionMode.NotEqual, family, Rigging.KaliArmsDriver.FamilyParam);
            }
            // One state per family take; Scoop or Hook enters the take of the current ToolFamily.
            for (int family = 0; family < FamilyTakes.Length; family++)
            {
                AnimatorState home = hang != null && System.Array.IndexOf(HangFamilies, family) >= 0 ? hang : rest;
                AnimatorState s = AddSwing(sm, home, Clip(FamilyTakes[family]), null);
                foreach (string trig in new[] { ScoopTrigger, HookTrigger })
                    Enter(home, s, trig).AddCondition(AnimatorConditionMode.Equals, family, Rigging.KaliArmsDriver.FamilyParam);
                if (FamilyTakes[family] == "SerokanScoop" || FamilyTakes[family] == "GancoHookSwing")   // no driver: old routing
                    Enter(rest, s, FamilyTakes[family] == "SerokanScoop" ? ScoopTrigger : HookTrigger)
                        .AddCondition(AnimatorConditionMode.Less, 0f, Rigging.KaliArmsDriver.FamilyParam);
                if (FamilyTakes[family] == "TombakThrust") Enter(rest, s, ThrustTrigger);
            }
            foreach (var e in EventTakes)
            {
                AnimatorState s = AddSwing(sm, rest, Clip(e.take), e.trigger);
                if (hang != null) Enter(hang, s, e.trigger);   // ends on Idle_Hold, which hands back to Idle_Hang
            }

            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
            Animator anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // first-person: never culled
            if (go.GetComponent<Rigging.KaliArmsDriver>() == null) go.AddComponent<Rigging.KaliArmsDriver>();
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            return true;
        }

        // KaliArmsDriver.Family values whose tools hang from the fist: RopeBucket, CastNet, Pump.
        private static readonly int[] HangFamilies = { 1, 2, 4 };

        // Index = KaliArmsDriver.Family.
        private static readonly string[] FamilyTakes =
            { "SerokanScoop", "EmberLempar", "JalaTebar", "CapitJepit", "PompaSedot", "GancoHookSwing", "TombakThrust" };
        private static readonly (string trigger, string take)[] EventTakes =
        {
            (Rigging.KaliArmsDriver.PickUpTrigger, "AmbilAlat"),
            (Rigging.KaliArmsDriver.PutAwayTrigger, "SetorMuatan"),
            (Rigging.KaliArmsDriver.DumpTrigger, "BuangMuatan"),
        };

        private static AnimatorState AddSwing(AnimatorStateMachine sm, AnimatorState rest, AnimationClip clip, string trigger)
        {
            AnimatorState s = sm.AddState(clip.name);
            s.motion = clip;
            if (trigger != null) Enter(rest, s, trigger);

            AnimatorStateTransition back = s.AddTransition(rest);
            back.hasExitTime = true;
            back.exitTime = 1f;
            back.duration = 0.1f;
            return s;
        }

        private static AnimatorStateTransition Enter(AnimatorState rest, AnimatorState s, string trigger)
        {
            AnimatorStateTransition enter = rest.AddTransition(s);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.hasExitTime = false;
            enter.duration = 0.05f;
            return enter;
        }
    }
}
#endif
