#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace KaliRiverSweeper.Rigging.EditorTools
{
    /// <summary>
    /// JC 10 Dec: the orange kampung cat (KaliCat). Builds from SK_KucingOren.fbx (blender/Scripts/kali_blender/cat.py):
    ///   Rigging/Animation/AC_KucingOren.controller   (one state per take; KaliCat cross-fades by name)
    ///   Rigging/Resources/PF_KucingOren.prefab        (KaliCat spawns it after the scene loads; Main.unity untouched)
    /// Rebuilt on load when the prefab is missing or the FBX has a take the controller lacks.
    /// </summary>
    public static class KaliCatBuilder
    {
        private const string Root = "Assets/_Project/Rigging";
        private const string Fbx = Root + "/SK_KucingOren.fbx";
        private const string Controller = Root + "/Animation/AC_KucingOren.controller";
        private const string Prefab = Root + "/Resources/" + KaliCat.ResourceName + ".prefab";
        private static readonly string[] Loops = { "Idle", "Sit", "Walk", "Run", "Held" };

        [InitializeOnLoadMethod]
        private static void RebuildIfStale()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var importer = AssetImporter.GetAtPath(Fbx) as ModelImporter;
                if (importer == null) return;
                var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
                string[] takes = importer.defaultClipAnimations.Select(c => c.takeName).ToArray();
                string[] states = ac != null && ac.layers.Length > 0 ? ac.layers[0].stateMachine.states.Select(s => s.state.name).ToArray() : new string[0];
                if (AssetDatabase.LoadAssetAtPath<GameObject>(Prefab) == null || takes.Any(t => !states.Contains(t))) Build();
            };
        }

        [MenuItem("KALI/JC/Build Kucing Oren")]
        public static void Build()
        {
            var importer = AssetImporter.GetAtPath(Fbx) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[KALI] Missing " + Fbx);
                return;
            }
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importBlendShapes = false;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation c in clips) c.loopTime = Loops.Contains(c.name);
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            AnimationClip[] all = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            foreach (string dir in new[] { "Animation", "Resources" })
                if (!AssetDatabase.IsValidFolder(Root + "/" + dir)) AssetDatabase.CreateFolder(Root, dir);
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller) != null) AssetDatabase.DeleteAsset(Controller);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(Controller);
            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            foreach (AnimationClip clip in all.OrderBy(c => c.name != "Idle"))
            {
                AnimatorState s = sm.AddState(clip.name);
                s.motion = clip;
                if (clip.name == "Idle") sm.defaultState = s;
            }

            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = KaliCat.ResourceName;
            Animator anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            if (go.GetComponent<KaliCat>() == null) go.AddComponent<KaliCat>();
            PrefabUtility.SaveAsPrefabAsset(go, Prefab);
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            Debug.Log("[KALI] Kucing oren: " + Prefab + " (" + string.Join(", ", all.Select(c => c.name)) + ")");
        }
    }
}
#endif
