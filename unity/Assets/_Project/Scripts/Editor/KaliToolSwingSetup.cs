#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    /// Wires JC's first-person arms rig (Rigging/README.md, "SK_PlayerArms") under the player camera.
    /// Called from MapJsonImporter after the player exists. Idempotent: an existing PF_PlayerArms is reused.
    /// ctrl.toolSocket ends on ToolHolder so the equipped PF_Tool_* hangs off the animated bone.
    /// Without the prefab the socket stays a plain camera child and the procedural rock is the fallback.
    public static class KaliToolSwingSetup
    {
        private const string ArmsPrefabPath = "Assets/_Project/Rigging/PF_PlayerArms.prefab";
        private const string ArmsName = "PF_PlayerArms";
        private const string HolderPath = "PlayerArmsRig/ToolHolder";

        public static void Setup(Transform root)
        {
            if (root == null) return;
            Transform rig = FindChild(root, "Player_Rig");
            KaliPlayerController ctrl = rig != null ? rig.GetComponent<KaliPlayerController>() : null;
            if (ctrl == null) return;
            Camera cam = ctrl.GetComponentInChildren<Camera>(true);
            if (cam == null) return;

            Transform socket = cam.transform.Find("ToolSocket");
            if (socket == null)
            {
                socket = new GameObject("ToolSocket").transform;
                socket.SetParent(cam.transform, false);
                socket.localPosition = new Vector3(0.38f, -0.32f, 0.65f);
                socket.localRotation = Quaternion.identity;
            }
            ctrl.toolSocket = socket; // fallback until the arms rig is in place

            Transform arms = socket.Find(ArmsName);
            GameObject armsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArmsPrefabPath);
            if (arms == null && armsPrefab != null)
            {
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(armsPrefab, socket);
                go.name = ArmsName;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.shadowCastingMode = ShadowCastingMode.Off;
                }
                arms = go.transform;
            }

            Transform holder = arms != null ? arms.Find(HolderPath) : null;
            if (holder != null) ctrl.toolSocket = holder;
        }

        private static Transform FindChild(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }
    }
}
#endif
