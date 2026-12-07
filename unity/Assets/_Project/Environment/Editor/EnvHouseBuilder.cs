using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using B = KaliRiverSweeper.EnvEditor.EnvDressingBuilder;

namespace KaliRiverSweeper.EnvEditor
{
    /// <summary>
    /// Wesley (Environment, village remodel 2026-11-30): KALI > Environment > Build Kampung House Variants.
    ///   PF_Env_RumahPanggung_B / _C   two more stilt-house models for the riverside row.
    ///   PF_Env_RumahBiasa_A / _B      ordinary ground houses for the inner rows.
    /// Same contract as PF_Env_RumahPanggung (pivot bottom centre, front +X, stilts from -0.5, solid Rumah_*
    /// colliders on floor and stairs), so KaliKampungBuilder can mix them. Meshes and collider boxes come
    /// from blender/Scripts/wesley_env/rumah_varian.py (SM_Env_RumahVarian.fbx + Data/rumah_varian.json).
    /// Also makes M_Env_TembokRumah (plaster walls, tinted per house) and M_Env_JalanKampung (village lanes).
    /// </summary>
    public static class EnvHouseBuilder
    {
        private const string Env = "Assets/_Project/Environment/";
        private const string Fbx = Env + "Meshes/SM_Env_RumahVarian.fbx";
        private const string Json = Env + "Data/rumah_varian.json";

        [Serializable] private class Box { public string name; public float[] c; public float[] s; }
        [Serializable] private class Lamp { public float[] p; public float yaw; public float ground; }
        [Serializable] private class House { public string mesh; public Box[] colliders; public Lamp[] lamps; }
        [Serializable] private class Data { public House[] houses; }

        [MenuItem("KALI/Environment/Build Kampung House Variants")]
        public static void BuildAll()
        {
            B.Weathered("M_Env_TembokRumah", "T_Env_BetonKotor", new Color(0.95f, 0.93f, 0.88f), 0.12f, 0.25f);
            // Lanes are bare packed dirt in the bank soil colour (Wesley's footpath photo), no grass.
            B.Weathered("M_Env_JalanKampung", "T_Env_JalanTanah", Color.white, 0.05f, 0f);
            var lane = AssetDatabase.LoadAssetAtPath<Material>(Env + "Materials/M_Env_JalanKampung.mat");
            var nrmPath = Env + "Textures/T_Env_JalanTanah_N.png";
            if (AssetImporter.GetAtPath(nrmPath) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            lane.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath));
            lane.SetFloat("_BumpScale", 0.8f);
            lane.SetFloat("_WetHeight", 0f);                       // lanes sit on the bank top, never wet-darkened
            EditorUtility.SetDirty(lane);
            B.RemapFbx(Fbx);
            var bohlam = AssetDatabase.LoadAssetAtPath<GameObject>(Env + "Prefabs/PF_Env_LampuBohlam.prefab");
            var data = JsonUtility.FromJson<Data>(File.ReadAllText(Json));
            int n = 0;
            foreach (var h in data.houses)
            {
                var root = new GameObject(h.mesh.Replace("SM_", "PF_"));
                var mesh = B.MeshObject(Fbx, h.mesh, h.mesh);
                mesh.transform.SetParent(root.transform, false);
                foreach (var b in h.colliders)
                {
                    var go = new GameObject(b.name);
                    go.transform.SetParent(root.transform, false);
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = new Vector3(b.c[0], b.c[1], b.c[2]);
                    bc.size = new Vector3(b.s[0], b.s[1], b.s[2]);
                }
                if (bohlam != null)
                {
                    for (int i = 0; i < h.lamps.Length; i++)
                    {
                        var l = h.lamps[i];
                        B.AddBohlam(root, bohlam, new Vector3(l.p[0], l.p[1], l.p[2]), l.yaw, l.ground);
                    }
                    int bulb = 0, pool = 0;
                    foreach (Transform c in root.transform)
                    {
                        if (c.name == "LampuBohlam") c.name = $"LampuBohlam_{++bulb}";
                        else if (c.name == "CahayaTanah") c.name = $"CahayaTanah_{++pool}";
                    }
                }
                B.Save(root, root.name);
                n++;
            }
            AssetDatabase.SaveAssets();
            EnvSolidColliders.Run();   // keep the space under the stilts solid after a rebuild
            Debug.Log($"[EnvHouseBuilder] {n} house variants built.");
        }
    }
}
