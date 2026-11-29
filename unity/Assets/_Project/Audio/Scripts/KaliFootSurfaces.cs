using KaliRiverSweeper.Player;
using UnityEngine;

namespace KaliRiverSweeper.Audio
{
    public enum FootSurface { Grass, Dirt, Wood, Concrete, Wading, Boat }

    /// <summary>Which footstep set a ground hit sounds like, from the names the map builders give their colliders.</summary>
    public static class KaliFootSurfaces
    {
        private const float WadeDepth = 0.03f;
        // SM_Env_RiverValleyTerrain: the grass bank is flat at y 1.40, everything below it is the concrete talud.
        private const float TaludTopY = 1.35f;

        // Checked in this order on each name: "Dermaga_Perahu" is a boat, "Rumah_Lantai" is wood, "Pos Medis_Lantai" concrete.
        private static readonly string[] BoatNames = { "Perahu", "Sampan", "Rakit", "Boat" };
        private static readonly string[] WoodNames = { "Dermaga", "Jetty", "Tangga", "Jembatan", "Bridge", "Rumah", "BaleBale" };
        private static readonly string[] ConcreteNames = { "_Lantai", "Landasan", "Halte", "Talud", "Beton", "Batu", "Pintu Air" };
        private static readonly string[] DirtNames = { "JalanSetapak", "Jalan_", "Gunung" };

        /// <param name="hit">Collider under the player; the nearest matching name up its hierarchy wins.</param>
        /// <param name="point">World position of the ground hit.</param>
        // ponytail: Transform.name allocates, fine at two steps a second; cache per collider if the profiler disagrees.
        public static FootSurface Classify(Transform hit, Vector3 point, float waterY, KaliMinimap.PathLine[] paths)
        {
            if (waterY > point.y + WadeDepth) return FootSurface.Wading;

            for (Transform t = hit; t != null; t = t.parent)
            {
                string n = t.name;
                if (HasAny(n, BoatNames)) return FootSurface.Boat;
                if (HasAny(n, WoodNames)) return FootSurface.Wood;
                if (HasAny(n, ConcreteNames)) return FootSurface.Concrete;
                if (HasAny(n, DirtNames)) return FootSurface.Dirt;
                if (point.y < TaludTopY && n.Contains("RiverValleyTerrain")) return FootSurface.Concrete;
            }

            // Terrain (and anything unnamed): dirt on a baked footpath, grass elsewhere.
            return IsOnPath(new Vector2(point.x, point.z), paths) ? FootSurface.Dirt : FootSurface.Grass;
        }

        private static bool HasAny(string name, string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                if (name.Contains(tokens[i])) return true;
            }
            return false;
        }

        private static bool IsOnPath(Vector2 p, KaliMinimap.PathLine[] paths)
        {
            if (paths == null) return false;
            for (int i = 0; i < paths.Length; i++)
            {
                Vector2 a = paths[i].a, ab = paths[i].b - a;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                if ((p - (a + ab * t)).sqrMagnitude <= paths[i].halfWidth * paths[i].halfWidth) return true;
            }
            return false;
        }
    }
}
