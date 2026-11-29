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
                    if (field.FieldType == typeof(AudioClip))
                    {
                        if (field.GetValue(prefabDirector) as AudioClip == null) nullFields.Add(field.Name);
                    }
                    else if (field.FieldType == typeof(AudioClip[]))
                    {
                        // cueClips: one per KaliCue; every step set: 3 variations.
                        int expected = field.Name == "cueClips" ? System.Enum.GetValues(typeof(KaliRiverSweeper.Audio.KaliCue)).Length : 3;
                        AudioClip[] clips = field.GetValue(prefabDirector) as AudioClip[];
                        if (clips == null || clips.Length != expected || System.Array.Exists(clips, c => c == null)) nullFields.Add(field.Name);
                    }
                }
                Assert(nullFields.Count == 0,
                    "Audio_Director has no null AudioClip fields (null: " + string.Join(", ", nullFields) + ")");
            }

            VerifyFootSurfaces();
            foreach (KaliRiverSweeper.Audio.KaliCue cue in System.Enum.GetValues(typeof(KaliRiverSweeper.Audio.KaliCue)))
            {
                KaliRiverSweeper.Audio.KaliCues.Play(cue); // must not throw in edit mode
            }

            AudioListener[] listeners = UnityEngine.Object.FindObjectsOfType<AudioListener>(true);
            Assert(listeners.Length == 1, $"Baked scene has exactly one AudioListener (got {listeners.Length})");
            Assert(listeners.Length == 1 && listeners[0].GetComponent<Camera>() != null,
                "The baked AudioListener sits on a camera");
        }

        private static void VerifyFootSurfaces()
        {
            var paths = new[]
            {
                new KaliRiverSweeper.Player.KaliMinimap.PathLine { a = new Vector2(0f, 0f), b = new Vector2(10f, 0f), halfWidth = 1f }
            };
            const string terrain = "SM_Env_RiverValleyTerrain";
            Vector3 onPath = new Vector3(5f, 1.4f, 0.8f);
            Vector3 offPath = new Vector3(5f, 1.4f, 3f);

            ExpectSurface("Grass", null, terrain, offPath, 0f, paths);
            ExpectSurface("Grass", null, terrain, new Vector3(12f, 1.4f, 0f), 0f, paths); // past the path's end
            ExpectSurface("Grass", null, terrain, offPath, 0f, null);
            ExpectSurface("Dirt", null, terrain, onPath, 0f, paths);
            ExpectSurface("Concrete", null, terrain, new Vector3(5f, 0.6f, 0f), 0f, paths); // embankment slope
            ExpectSurface("Wading", null, terrain, onPath, 1.6f, paths);
            ExpectSurface("Wading", "Dermaga Tengah", "Dermaga_Lantai", onPath, 1.6f, paths);
            ExpectSurface("Wood", "Dermaga Tengah", "Dermaga_Lantai", onPath, 0f, paths);
            ExpectSurface("Wood", "Dermaga Awal", "Dermaga_Tangga", offPath, 0f, paths);
            ExpectSurface("Wood", "Kampung_Jetty_01", "Jetty_Deck", offPath, 0f, paths);
            ExpectSurface("Wood", "Jembatan Utama", "SM_Env_JembatanUtama", offPath, 0f, paths);
            ExpectSurface("Wood", "krow_west_mid_river_rumah_1", "Rumah_Lantai", offPath, 0f, paths);
            ExpectSurface("Concrete", "Bank Sampah Berkah", "Bank Sampah_Lantai", onPath, 0f, paths);
            ExpectSurface("Concrete", "Koperasi Desa (Kopdes)", "Kopdes_Lantai", offPath, 0f, paths);
            ExpectSurface("Concrete", "PF_Env_QuestLandmarks", "LandasanEkskavator_Barat", offPath, 0f, paths);
            ExpectSurface("Boat", "Dermaga Tengah", "Dermaga_Perahu", offPath, 0f, paths);
            ExpectSurface("Boat", null, "Kampung_MooredBoat_02", offPath, 0f, paths);
        }

        private static void ExpectSurface(string expected, string parentName, string hitName, Vector3 point, float waterY,
            KaliRiverSweeper.Player.KaliMinimap.PathLine[] paths)
        {
            GameObject hit = new GameObject(hitName);
            GameObject parent = parentName != null ? new GameObject(parentName) : null;
            if (parent != null) hit.transform.SetParent(parent.transform);
            string got = KaliRiverSweeper.Audio.KaliFootSurfaces.Classify(hit.transform, point, waterY, paths).ToString();
            UnityEngine.Object.DestroyImmediate(parent != null ? parent : hit);
            Assert(got == expected, $"Footstep surface for {parentName}/{hitName} at {point}, water {waterY}: {expected} (got {got})");
        }
    }
}
#endif
