#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace KaliRiverSweeper.Rigging.EditorTools
{
    /// <summary>
    /// JC 11 Dec: kampung animals (KaliAnimal). For each KaliAnimal.All species builds from SK_{Name}.fbx
    /// (blender/Scripts/kali_blender/animals.py):
    ///   Rigging/Animation/AC_{Name}.controller   (Idle / Walk / Graze, all looping; KaliAnimal cross-fades by name)
    ///   Rigging/Resources/PF_{Name}.prefab        (KaliAnimal spawns them after the scene loads; Main.unity untouched)
    /// Rebuilt on load when a prefab is missing or its FBX has a take the controller lacks.
    /// </summary>
    public static class KaliAnimalBuilder
    {
        private const string Root = "Assets/_Project/Rigging";

        [InitializeOnLoadMethod]
        private static void RebuildIfStale()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                for (int i = 0; i < KaliAnimal.All.Length; i++)
                {
                    string name = KaliAnimal.All[i].Name;
                    var importer = AssetImporter.GetAtPath(Fbx(name)) as ModelImporter;
                    if (importer == null) continue;
                    var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller(name));
                    string[] takes = importer.defaultClipAnimations.Select(c => c.takeName).ToArray();
                    string[] states = ac != null && ac.layers.Length > 0 ? ac.layers[0].stateMachine.states.Select(s => s.state.name).ToArray() : new string[0];
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(Prefab(name)) == null || takes.Any(t => !states.Contains(t))) Build(i);
                }
            };
        }

        private static string Fbx(string n) => Root + "/SK_" + n + ".fbx";
        private static string Controller(string n) => Root + "/Animation/AC_" + n + ".controller";
        private static string Prefab(string n) => Root + "/Resources/PF_" + n + ".prefab";

        [MenuItem("KALI/JC/Build Hewan Kampung")]
        public static void BuildAll()
        {
            for (int i = 0; i < KaliAnimal.All.Length; i++) Build(i);
        }

        private static void Build(int index)
        {
            KaliAnimal.Species sp = KaliAnimal.All[index];
            string fbx = Fbx(sp.Name), controller = Controller(sp.Name), prefab = Prefab(sp.Name);
            var importer = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[KALI] Missing " + fbx);
                return;
            }
            importer.globalScale = sp.Scale > 0f ? sp.Scale : 1f;   // 11 Dec: the goat at 1.3x (KaliAnimal.Species.Scale)
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importBlendShapes = false;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation c in clips) c.loopTime = true;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            AnimationClip[] all = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            foreach (string dir in new[] { "Animation", "Resources" })
                if (!AssetDatabase.IsValidFolder(Root + "/" + dir)) AssetDatabase.CreateFolder(Root, dir);
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controller) != null) AssetDatabase.DeleteAsset(controller);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(controller);
            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            foreach (AnimationClip clip in all.OrderBy(c => c.name != "Idle"))
            {
                AnimatorState s = sm.AddState(clip.name);
                s.motion = clip;
                if (clip.name == "Idle") sm.defaultState = s;
            }

            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "PF_" + sp.Name;
            Animator anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            if (sp.ColR > 0f)
            {
                // the player walks round it: upright sides at least 1 m tall (11 Dec: the walking capsule rode up over
                // the low round capsule of the goat and the dog); Ignore Raycast keeps it out of the animals' own
                // ground and wall checks
                float h = Mathf.Max(1f, sp.Height + sp.ColR + 0.3f);
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(sp.ColR * 2f, h, sp.ColLen);
                box.center = new Vector3(0f, 0.05f + h * 0.5f, 0f);
                go.layer = 2;
            }
            KaliAnimal a = go.GetComponent<KaliAnimal>() ?? go.AddComponent<KaliAnimal>();
            a.species = index;
            PrefabUtility.SaveAsPrefabAsset(go, prefab);
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            Debug.Log("[KALI] Hewan " + sp.Name + ": " + prefab + " (" + string.Join(", ", all.Select(c => c.name)) + ")");
        }
    }
}
#endif
