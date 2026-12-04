using System;
using System.Collections.Generic;
using UnityEngine;

namespace KaliRiverSweeper.Player
{
    /// <summary>
    /// Grid A* on the XZ plane for the guide path, so it goes around buildings instead of through them.
    /// <c>blocked</c> means the body does not fit; cells next to a blocked one are avoided while there is more room.
    /// ponytail: the game has no NavMesh; cells are tested only as the search reaches them and the caller caches them.
    /// </summary>
    public static class KaliGuideRoute
    {
        public const float Cell = 1f;
        private const int MaxExpanded = 12000;
        private const float Diagonal = 1.41421f;
        private const float TightCost = 3f;    // walking right beside something costs three times as much
        private const int GoalSearchRings = 12;

        public static Vector2Int CellOf(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell));

        private static Vector3 Point(Vector2Int c, float y) => new Vector3(c.x * Cell, y, c.y * Cell);

        /// <summary>
        /// Appends the corner points from <paramref name="from"/> to <paramref name="to"/> (both excluded and included
        /// respectively). A target that cannot be reached (inside a house, in the water) is approached as closely as the
        /// search got, then joined with a straight line.
        /// </summary>
        public static void Append(List<Vector3> route, Vector3 from, Vector3 to, Func<Vector2Int, bool> blocked)
        {
            Vector2Int start = CellOf(from), target = CellOf(to);
            // A counter or a child by a wall is itself a blocked cell: aim for the nearest cell the body fits in.
            Vector2Int goal = NearestFree(target, blocked);
            var tightCells = new Dictionary<Vector2Int, bool>();
            bool Tight(Vector2Int c)
            {
                if (tightCells.TryGetValue(c, out bool known)) return known;
                bool result = false;
                for (int dx = -1; dx <= 1 && !result; dx++)
                for (int dy = -1; dy <= 1 && !result; dy++)
                    result = blocked(new Vector2Int(c.x + dx, c.y + dy));
                tightCells[c] = result;
                return result;
            }
            var came = new Dictionary<Vector2Int, Vector2Int>();
            var cost = new Dictionary<Vector2Int, float> { [start] = 0f };
            var closed = new HashSet<Vector2Int>();
            var open = new SortedSet<(float f, int x, int y)> { (Heuristic(start, goal), start.x, start.y) };
            Vector2Int best = start;
            float bestH = Heuristic(start, goal);

            while (open.Count > 0 && closed.Count < MaxExpanded)
            {
                var top = open.Min;
                open.Remove(top);
                var at = new Vector2Int(top.x, top.y);
                if (!closed.Add(at)) continue;
                float h = Heuristic(at, goal);
                if (h < bestH) { bestH = h; best = at; }
                if (at == goal) break;

                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    var next = new Vector2Int(at.x + dx, at.y + dy);
                    if (closed.Contains(next) || blocked(next)) continue;
                    // no squeezing diagonally past a corner
                    if (dx != 0 && dy != 0 && (blocked(new Vector2Int(at.x + dx, at.y)) || blocked(new Vector2Int(at.x, at.y + dy)))) continue;
                    float g = cost[at] + (dx != 0 && dy != 0 ? Diagonal : 1f) * (Tight(next) ? TightCost : 1f);
                    if (cost.TryGetValue(next, out float old) && old <= g) continue;
                    cost[next] = g;
                    came[next] = at;
                    open.Add((g + Heuristic(next, goal), next.x, next.y));
                }
            }

            var cells = new List<Vector2Int> { best };
            while (came.TryGetValue(cells[cells.Count - 1], out Vector2Int previous)) cells.Add(previous);
            cells.Reverse();

            // Keep only the corners: skip every cell the previous corner can see with room to spare.
            int corner = 0;
            while (corner < cells.Count - 1)
            {
                int far = corner + 1;
                while (far + 1 < cells.Count && Clear(cells[corner], cells[far + 1], Tight)) far++;
                if (far < cells.Count - 1 || best != target) route.Add(Point(cells[far], from.y));
                corner = far;
            }
            route.Add(to);
        }

        private static Vector2Int NearestFree(Vector2Int c, Func<Vector2Int, bool> blocked)
        {
            for (int ring = 0; ring <= GoalSearchRings; ring++)
            {
                Vector2Int found = c;
                int bestSqr = int.MaxValue;
                for (int dx = -ring; dx <= ring; dx++)
                for (int dy = -ring; dy <= ring; dy++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != ring || dx * dx + dy * dy >= bestSqr) continue;
                    var next = new Vector2Int(c.x + dx, c.y + dy);
                    if (blocked(next)) continue;
                    found = next;
                    bestSqr = dx * dx + dy * dy;
                }
                if (bestSqr != int.MaxValue) return found;
            }
            return c;
        }

        private static float Heuristic(Vector2Int a, Vector2Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return Mathf.Max(dx, dy) + (Diagonal - 1f) * Mathf.Min(dx, dy);
        }

        // Samples the straight line eight times per cell.
        private static bool Clear(Vector2Int a, Vector2Int b, Func<Vector2Int, bool> blocked)
        {
            int steps = Mathf.CeilToInt(Vector2Int.Distance(a, b) * 8f);
            for (int i = 1; i < steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                if (blocked(new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y)))) return false;
            }
            return true;
        }
    }
}
