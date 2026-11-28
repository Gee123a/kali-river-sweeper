#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        private const string AudioDirectorPrefabPath = "Assets/_Project/Audio/Prefabs/Audio_Director.prefab";

        private static void VerifyAudio()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioDirectorPrefabPath);
            Assert(prefab != null, "Audio_Director.prefab exists");
            KaliRiverSweeper.Audio.KaliAudioDirector prefabDirector =
                prefab != null ? prefab.GetComponent<KaliRiverSweeper.Audio.KaliAudioDirector>() : null;
            Assert(prefabDirector != null, "Audio_Director prefab root has KaliAudioDirector");

            if (prefabDirector != null)
            {
                List<string> nullFields = new List<string>();
                foreach (FieldInfo field in typeof(KaliRiverSweeper.Audio.KaliAudioDirector)
                             .GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (field.FieldType != typeof(AudioClip)) continue;
                    if (field.GetValue(prefabDirector) == null) nullFields.Add(field.Name);
                }
                Assert(nullFields.Count == 0,
                    "Audio_Director has no null AudioClip fields (null: " + string.Join(", ", nullFields) + ")");
            }

            AudioListener[] listeners = UnityEngine.Object.FindObjectsOfType<AudioListener>(true);
            Assert(listeners.Length == 1, $"Baked scene has exactly one AudioListener (got {listeners.Length})");
            Assert(listeners.Length == 1 && listeners[0].GetComponent<Camera>() != null,
                "The baked AudioListener sits on a camera");
        }
    }
}
#endif
