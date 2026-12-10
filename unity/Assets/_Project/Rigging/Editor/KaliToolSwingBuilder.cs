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
    ///   Rigging/Animation/AC_PlayerArms.controller       (Generic: Idle_Hold default, SerokanScoop / GancoHookSwing
    ///                                                     one-shots via triggers "Scoop" / "Hook", back to Idle_Hold)
    ///   Rigging/PF_PlayerArms.prefab                      (SK_PlayerArms + Animator, tools go under .../ToolHolder)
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
        private const string ArmsController = Root + "/Animation/AC_PlayerArms.controller";
        public const string ScoopTrigger = "Scoop";
        public const string HookTrigger = "Hook";
        public const string ThrustTrigger = "Thrust";

        // The controller is committed: when a pull brings new takes in SK_PlayerArms.fbx but an old controller, rebuild it
        // once on load so the new family takes play without anyone running the menu.
        [InitializeOnLoadMethod]
        private static void RebuildIfStale()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(ArmsController);
                if (ac == null || ac.layers.Length == 0) return;
                string[] states = ac.layers[0].stateMachine.states.Select(s => s.state.name).ToArray();
                // every take in the FBX: the importer's saved clip list only holds the takes of the last build
                var importer = AssetImporter.GetAtPath(ArmsFbx) as ModelImporter;
                if (importer == null) return;
                string[] clips = importer.defaultClipAnimations.Select(c => c.takeName).ToArray();
                if (FamilyTakes.Concat(new[] { "Idle_Pole", "Idle_Siphon", "Idle_PompaMesin", HoldCatTake }).Any(t => clips.Contains(t) && !states.Contains(t))) { Build(); return; }
                // 7 Dec: the FBX gained the ToolLoad (thrown loads) and ToolAction (grabber jaws) bones; the unpacked arms
                // prefab keeps the old skeleton
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ArmsFbx);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/PF_PlayerArms.prefab");
                if (fbx != null && prefab != null
                    && new[] { "ToolLoad", "ToolAction" }.Any(b => Has(fbx.transform, b) && !Has(prefab.transform, b))) Build();
            };
        }

        private static bool Has(Transform t, string name)
        {
            if (t.name == name) return true;
            foreach (Transform c in t) if (Has(c, name)) return true;
            return false;
        }

        [MenuItem("KALI/JC/Build Tool Swing Rig")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Root + "/Animation")) AssetDatabase.CreateFolder(Root, "Animation");

            bool arms = BuildOne(ArmsFbx, ArmsController, Root + "/PF_PlayerArms.prefab", hasIdle: true);

            AssetDatabase.SaveAssets();
            Debug.Log("[KALI] Tool swing rig: PF_PlayerArms=" + arms); // JC 7 Dec: the unused arm-less PF_ToolHolderRig is gone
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
            foreach (ModelImporterClipAnimation c in clips) c.loopTime = c.name.StartsWith("Idle_") || c.name.StartsWith("Grip_") || c.name == HoldCatTake;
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
            ac.AddParameter(Rigging.KaliArmsDriver.HoldCatParam, AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState rest = sm.AddState(hasIdle ? "Idle_Hold" : "Rest");
            rest.motion = idle;                       // null for the holder rig: bone stays at its rest pose
            sm.defaultState = rest;
            // Buckets, the cast net and pumps hang from the fist (Idle_Hang); their takes start and end there.
            // The serok saringan is held mid-pole like a spear (Idle_Pole), its head in the middle of the screen.
            AnimatorState hang = hasIdle ? AddIdle(sm, rest, all, "Idle_Hang", HangFamilies) : null;
            AnimatorState pole = hasIdle ? AddIdle(sm, rest, all, "Idle_Pole", PoleFamilies) : null;
            // The hand siphon hangs too, but the left hand holds its barrel (Idle_Siphon).
            AnimatorState siphon = hasIdle ? AddIdle(sm, rest, all, "Idle_Siphon", SiphonFamilies) : null;
            // The engine pump: right fist on its upright side handle, left hand on the hose wand (Idle_PompaMesin).
            AnimatorState engine = hasIdle ? AddIdle(sm, rest, all, "Idle_PompaMesin", EngineFamilies) : null;
            // One state per family take; Scoop or Hook enters the take of the current ToolFamily.
            for (int family = 0; family < FamilyTakes.Length; family++)
            {
                AnimatorState home = hang != null && System.Array.IndexOf(HangFamilies, family) >= 0 ? hang
                    : pole != null && System.Array.IndexOf(PoleFamilies, family) >= 0 ? pole
                    : siphon != null && System.Array.IndexOf(SiphonFamilies, family) >= 0 ? siphon
                    : engine != null && System.Array.IndexOf(EngineFamilies, family) >= 0 ? engine : rest;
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
                if (hang != null) Enter(hang, s, e.trigger);   // ends on Idle_Hold, which hands back to Idle_Hang / Idle_Pole
                if (pole != null) Enter(pole, s, e.trigger);
                if (siphon != null) Enter(siphon, s, e.trigger);
                if (engine != null) Enter(engine, s, e.trigger);
            }

            // JC 10 Dec: lifting the orange cat (KaliCat): from any state while HoldCat, back to Idle_Hold (which hands on
            // to the tool's own idle) when it is let go.
            AnimationClip catClip = all.FirstOrDefault(c => c.name == HoldCatTake);
            if (catClip != null)
            {
                AnimatorState cat = sm.AddState(HoldCatTake);
                cat.motion = catClip;
                AnimatorStateTransition lift = sm.AddAnyStateTransition(cat);
                lift.AddCondition(AnimatorConditionMode.If, 0f, Rigging.KaliArmsDriver.HoldCatParam);
                lift.canTransitionToSelf = false;
                lift.hasExitTime = false;
                lift.duration = 0.25f;
                AnimatorStateTransition down = cat.AddTransition(rest);
                down.AddCondition(AnimatorConditionMode.IfNot, 0f, Rigging.KaliArmsDriver.HoldCatParam);
                down.hasExitTime = false;
                down.duration = 0.25f;
            }

            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
            Animator anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // first-person: never culled
            var driver = go.GetComponent<Rigging.KaliArmsDriver>() ?? go.AddComponent<Rigging.KaliArmsDriver>();
            // JC 9 Dec: per-tool finger grips (Grip_<ToolCatalog index>), laid over every take by the driver.
            driver.gripClips = all.Where(c => c.name.StartsWith("Grip_")).OrderBy(c => c.name).ToArray();
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            return true;
        }

        // KaliArmsDriver.Family values whose tools hang from the fist: RopeBucket, CastNet, Pump.
        private static readonly int[] HangFamilies = { 1, 2, 4 };
        // KaliArmsDriver.Family values held like a spear (9 Dec v3): Harpoon, PoleScoop, SnakeGrab, Sweep.
        private static readonly int[] PoleFamilies = { 6, 7, 9, 12 };
        // KaliArmsDriver.Family.Siphon.
        private static readonly int[] SiphonFamilies = { 10 };
        // KaliArmsDriver.Family.EnginePump.
        private static readonly int[] EngineFamilies = { 11 };

        /// <summary>A second rest state for some families: entered from Idle_Hold while ToolFamily is one of them.</summary>
        private static AnimatorState AddIdle(AnimatorStateMachine sm, AnimatorState rest, AnimationClip[] all, string name, int[] families)
        {
            AnimationClip clip = all.FirstOrDefault(c => c.name == name);
            if (clip == null) return null;
            AnimatorState idle = sm.AddState(name);
            idle.motion = clip;
            foreach (int family in families)
            {
                AnimatorStateTransition to = rest.AddTransition(idle);
                to.hasExitTime = false;
                to.duration = 0.3f;
                to.AddCondition(AnimatorConditionMode.Equals, family, Rigging.KaliArmsDriver.FamilyParam);
            }
            AnimatorStateTransition back = idle.AddTransition(rest);
            back.hasExitTime = false;
            back.duration = 0.3f;
            foreach (int family in families)
                back.AddCondition(AnimatorConditionMode.NotEqual, family, Rigging.KaliArmsDriver.FamilyParam);
            return idle;
        }

        private const string HoldCatTake = "Hold_Cat";

        // Index = KaliArmsDriver.Family.
        private static readonly string[] FamilyTakes =
            { "SerokanScoop", "EmberLempar", "JalaTebar", "CapitJepit", "PompaSedot", "GancoHookSwing", "TombakThrust", "SerokTombak",
              "GarpuTusuk", "CapitUlarJepit", "PompaSiphon", "PompaMesinSedot", "GergajiSweep" };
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
