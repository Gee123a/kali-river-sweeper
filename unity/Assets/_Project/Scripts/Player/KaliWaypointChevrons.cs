using System;
using System.Collections.Generic;
using KaliRiverSweeper.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace KaliRiverSweeper.Player
{
    /// <summary>
    /// One dotted ground path from the player to one target: the running quest objective, else the matching station
    /// while carrying waste. The path follows the ground, goes around buildings, crosses the bridge when the target is
    /// on the other bank (walking only), and ends in one marker with a "name · distance" label. Built at Start; the importer assigns
    /// the materials (idle = path dots, active = marker).
    /// </summary>
    public sealed class KaliWaypointChevrons : MonoBehaviour
    {
        public Material idleMaterial;
        public Material activeMaterial;

        private const float MarkerHeight = 3.2f;
        private const float MarkerScale = 1.8f;
        private const float LabelOffset = 1.1f;
        private const float DotSpacing = 1.5f;
        private const float DotLift = 0.15f;
        private const float DotHalfLength = 0.35f;
        private const float DotHalfWidth = 0.18f;
        private const float ProbeHeight = 8f;
        private const float ProbeLength = 40f;
        private const float RouteInterval = 0.5f;  // the route is searched twice a second, the dots are laid every frame
        private const float BodyHeight = 1.1f;     // a cell is blocked by anything solid at this height above the ground
        private const float MaxStepUp = 1.2f;      // a dot never jumps higher than this onto a roof or an awning
        private const float BodyMargin = 0.25f;        // room beside the walking body
        private const float ExcavatorClearance = 2.6f; // the machine is 4.8 m wide
        private const float GroundWidth = 25f;     // colliders wider than this are terrain and banks, not obstacles
        private const float GroundMaxHeight = 10f; // tall perimeter/backdrop walls (> 10 m) are never walkable ground
        private const float BridgeMapY = 740f;

        // Inner clearance inside PlayBoundary_* walls (KaliMapBackdropBuilder places wall faces at +-62 X and +-84 Z).
        public const float PlayMinX = -61.5f;
        public const float PlayMaxX = 61.5f;
        public const float PlayMinZ = -83.5f;
        public const float PlayMaxZ = 83.5f;

        private static Mesh chevronMesh;
        private readonly List<Transform> targets = new List<Transform>();
        private readonly List<Vector3> path = new List<Vector3>();
        private readonly List<Vector3> dotVerts = new List<Vector3>();
        private readonly List<int> dotTris = new List<int>();
        private readonly RaycastHit[] groundHits = new RaycastHit[16];
        private readonly Collider[] cellHits = new Collider[32];
        private bool routedAboard;
        private bool hasSceneTerrain;
        private readonly Dictionary<Vector2Int, bool> blockedCells = new Dictionary<Vector2Int, bool>();
        private readonly List<Vector3> route = new List<Vector3>(); // corner points ahead of the player
        private readonly List<Vector3> dotSpots = new List<Vector3>();
        private readonly List<Vector3> dotDirs = new List<Vector3>();
        private MeshRenderer marker;
        private TextMesh label;
        private Mesh dotMesh;
        private Transform bridgeDeck;
        private KaliPlayerController player;
        private Vector3 targetPos;
        private bool hasTarget;
        private float nextRouteUpdate;
        private Vector3 routedTarget;
        private float nextPlayerSearch;

        public static string PickTargetToken(RiverGameManager gm)
        {
            if (gm == null) return null;
            string[] steps = RiverGameManager.ObjectiveSteps;
            if (gm.isMonsoonStorm) return "PintuAir";
            if (gm.biohazardCargo > 0) return "Karantina Biohazard";
            if (gm.medicalCargo > 0) return "Pos Medis";
            if (gm.cargoCount >= gm.cargoCapacity || (gm.CurrentObjective == steps[1] && gm.normalCargo > 0)) return "Bank Sampah";
            if (gm.CurrentObjective == steps[3]) return "Kopdes";
            if (gm.CurrentObjective == steps[0]) return "Trash";
            return null;
        }

        // Station the path leads to when no quest objective is running: only while carrying waste (Trash and Kopdes have no station here).
        public static string StationTokenFor(RiverGameManager gm)
        {
            string token = PickTargetToken(gm);
            return token == "Trash" || token == "Kopdes" ? null : token;
        }

        private void Start()
        {
            if (chevronMesh == null) chevronMesh = BuildChevronMesh();

            Transform[] sceneTransforms = FindObjectsOfType<Transform>();
            foreach (Transform t in sceneTransforms)
            {
                if (t.name.EndsWith("_ServicePoint")) targets.Add(t);
            }
            bridgeDeck = FindBridgeTransform(sceneTransforms);
            hasSceneTerrain = GameObject.Find("SM_Env_RiverValleyTerrain") != null || GameObject.Find("Terrain") != null;
            GameObject pile = GameObject.Find("PintuAirPile_Zone");
            if (pile != null) targets.Add(pile.transform);

            dotMesh = new Mesh { name = "KaliWaypointPath" };
            dotMesh.MarkDynamic();
            GameObject pathGo = new GameObject("PathDots");
            pathGo.transform.SetParent(transform, false);
            pathGo.AddComponent<MeshFilter>().sharedMesh = dotMesh;
            MeshRenderer pathRenderer = pathGo.AddComponent<MeshRenderer>();
            pathRenderer.shadowCastingMode = ShadowCastingMode.Off;
            pathRenderer.receiveShadows = false;
            pathRenderer.sharedMaterial = idleMaterial;

            marker = CreateChevron("TargetMarker");
            marker.sharedMaterial = activeMaterial;
            marker.transform.localScale = Vector3.one * MarkerScale;
            marker.enabled = false;

            GameObject labelGo = new GameObject("TargetLabel");
            labelGo.transform.SetParent(transform, false);
            label = labelGo.AddComponent<TextMesh>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            labelGo.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            label.fontSize = 48;
            label.characterSize = 0.3f;
            label.anchor = TextAnchor.LowerCenter;
            label.alignment = TextAlignment.Center;
            label.color = Color.white;
            labelGo.SetActive(false);
        }

        private void OnDestroy()
        {
            if (dotMesh != null) Destroy(dotMesh);
        }

        private MeshRenderer CreateChevron(string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = chevronMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sharedMaterial = idleMaterial;
            return mr;
        }

        private void LateUpdate()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            bool playing = gm != null && gm.State == KaliGameState.Playing;
            if (playing && player == null && Time.time >= nextPlayerSearch)
            {
                nextPlayerSearch = Time.time + 1f;
                player = FindObjectOfType<KaliPlayerController>();
            }
            if (!playing || player == null)
            {
                Hide();
                return;
            }
            if (!TryFindTarget(gm, out targetPos, out string name))
            {
                Hide();
                return;
            }

            if (!hasTarget)
            {
                hasTarget = true;
                marker.enabled = true;
                label.gameObject.SetActive(true);
            }
            Vector3 from = player.transform.position;
            // A different target or a different body width needs a fresh look at the cells.
            bool moved = FlatSqrDistance(routedTarget, targetPos) > 4f || routedAboard != player.IsAboardExcavator;
            routedAboard = player.IsAboardExcavator;
            if (moved) blockedCells.Clear(); // things may have been parked or taken away since
            if (moved || Time.time >= nextRouteUpdate)
            {
                nextRouteUpdate = Time.time + RouteInterval;
                routedTarget = targetPos;
                BuildRoute(from, targetPos);
                Vector3 flat = targetPos - from;
                flat.y = 0f;
                label.text = $"{name} · {Mathf.RoundToInt(flat.magnitude)} m";
            }
            // Corners the player has reached are dropped, so the path never points backwards between searches.
            while (route.Count > 1 && FlatSqrDistance(route[0], from) < 2.25f) route.RemoveAt(0);
            path.Clear();
            path.Add(from);
            path.AddRange(route);
            if (path.Count > 1) path[path.Count - 1] = targetPos; // a moving target stays attached
            BuildDots();

            Vector3 lift = Vector3.up * (MarkerHeight + Mathf.Sin(Time.time * 3f) * 0.25f);
            marker.transform.position = targetPos + lift;
            label.transform.position = targetPos + lift + Vector3.up * LabelOffset;
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 toCam = cam.transform.position - marker.transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.0001f) marker.transform.rotation = Quaternion.LookRotation(toCam);
                label.transform.rotation = cam.transform.rotation;
            }
        }

        private void Hide()
        {
            nextRouteUpdate = 0f;
            if (!hasTarget) return;
            hasTarget = false;
            dotMesh.Clear();
            marker.enabled = false;
            label.gameObject.SetActive(false);
        }

        private bool TryFindTarget(RiverGameManager gm, out Vector3 pos, out string name)
        {
            pos = Vector3.zero;
            name = null;
            if (KaliQuestManager.Instance != null && KaliQuestManager.Instance.TryGetObjective(out pos, out name)) return true;

            string token = StationTokenFor(gm);
            if (token == null) return false;
            // Several service points share a station name (drop boxes too), so take the one nearest the player.
            Vector3 from = player.transform.position;
            Transform best = null;
            float bestD = float.MaxValue;
            foreach (Transform t in targets)
            {
                if (t == null || !t.name.Contains(token)) continue;
                float d = FlatSqrDistance(KaliPlayerController.ZoneCentre(t), from);
                if (d >= bestD) continue;
                bestD = d;
                best = t;
            }
            if (best == null) return false;
            pos = KaliPlayerController.ZoneCentre(best);
            name = token == "PintuAir" ? "Pintu Air" : token;
            return true;
        }

        // Ground route: around buildings, and over the bridge deck when the ends are on opposite banks (not by boat).
        private void BuildRoute(Vector3 from, Vector3 to)
        {
            route.Clear();
            if (player.IsInBoat) { route.Add(to); return; }
            if (!player.IsAboardExcavator && bridgeDeck != null)
            {
                ComputeBridgeEnds(bridgeDeck, out Vector3 endA, out Vector3 endB);
                int fromBank = BankSide(from), toBank = BankSide(to);
                if (IsOnBridgeSpan(from, endA, endB) && RiverMath.IsInRiver(from))
                {
                    Vector3 exit = BankSide(endA) == toBank ? endA : (BankSide(endB) == toBank ? endB : (FlatSqrDistance(endA, to) <= FlatSqrDistance(endB, to) ? endA : endB));
                    route.Add(exit);
                    KaliGuideRoute.Append(route, exit, to, IsBlocked);
                    return;
                }
                if (fromBank != toBank)
                {
                    bool aMatchesFrom = BankSide(endA) == fromBank && BankSide(endB) != fromBank;
                    bool bMatchesFrom = BankSide(endB) == fromBank && BankSide(endA) != fromBank;
                    bool aNear = aMatchesFrom || (!bMatchesFrom && FlatSqrDistance(endA, from) <= FlatSqrDistance(endB, from));
                    Vector3 near = aNear ? endA : endB, far = aNear ? endB : endA;
                    KaliGuideRoute.Append(route, from, near, IsBlocked);
                    route.Add(far); // straight over the deck
                    KaliGuideRoute.Append(route, far, to, IsBlocked);
                    return;
                }
            }
            KaliGuideRoute.Append(route, from, to, IsBlocked);
        }

        private bool IsBlocked(Vector2Int cell)
        {
            if (blockedCells.TryGetValue(cell, out bool known)) return known;
            Vector3 p = new Vector3(cell.x * KaliGuideRoute.Cell, 0f, cell.y * KaliGuideRoute.Cell);
            // Perimeter PlayBoundary_* walls and off-map voids are strictly blocked.
            bool result = !IsInsidePlayableBounds(p) || (!player.IsAboardExcavator && RiverMath.IsInRiver(p));
            if (!result)
            {
                float ground = 0f;
                bool found = false;
                int n = Physics.RaycastNonAlloc(new Vector3(p.x, ProbeHeight, p.z), Vector3.down, groundHits, ProbeLength, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (!IsGroundSized(groundHits[i].collider)) continue;
                    if (!found || groundHits[i].point.y > ground) ground = groundHits[i].point.y;
                    found = true;
                }
                if (hasSceneTerrain && !found)
                {
                    result = true;
                }
                else
                {
                    float side = ExcavatorClearance;
                    if (!player.IsAboardExcavator)
                        side = (player.TryGetComponent(out CharacterController body) ? body.radius : 0.4f) + BodyMargin;
                    int count = Physics.OverlapBoxNonAlloc(p + Vector3.up * (ground + BodyHeight), new Vector3(side, 0.5f, side),
                        cellHits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < count && !result; i++) result = !IsGroundSized(cellHits[i]) && !Moves(cellHits[i]);
                }
            }
            blockedCells[cell] = result;
            return result;
        }

        public static bool IsInsidePlayableBounds(Vector3 p) =>
            p.x >= PlayMinX && p.x <= PlayMaxX && p.z >= PlayMinZ && p.z <= PlayMaxZ;

        public static bool IsBoundaryWall(Collider c)
        {
            if (c == null) return false;
            Transform t = c.transform;
            while (t != null)
            {
                if (t.name.StartsWith("PlayBoundary", StringComparison.OrdinalIgnoreCase)) return true;
                t = t.parent;
            }
            return false;
        }

        public static bool IsGroundSized(Collider c) =>
            c != null && !IsBoundaryWall(c) && c.bounds.size.y <= GroundMaxHeight
            && (c.bounds.size.x > GroundWidth || c.bounds.size.z > GroundWidth);

        public static Transform FindBridgeTransform() => FindBridgeTransform(FindObjectsOfType<Transform>());

        public static Transform FindBridgeTransform(Transform[] allTransforms)
        {
            if (allTransforms == null) return null;
            Transform deck = null;
            Transform namedBridge = null;
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                if (t.name == "Bridge_Deck" && (deck == null || Mathf.Abs(MapYOf(t.position.z) - BridgeMapY) < Mathf.Abs(MapYOf(deck.position.z) - BridgeMapY)))
                {
                    deck = t;
                }
                else if (namedBridge == null && t.name == KaliDrawbridge.BridgeName)
                {
                    namedBridge = t;
                }
            }
            return deck != null ? deck : namedBridge;
        }

        public static void ComputeBridgeEnds(Transform bridge, out Vector3 a, out Vector3 b)
        {
            if (bridge == null)
            {
                a = b = Vector3.zero;
                return;
            }

            if (bridge.TryGetComponent(out Renderer rend) && rend.enabled && (rend.bounds.size.x > 0.1f || rend.bounds.size.z > 0.1f))
            {
                Bounds wb = rend.bounds;
                bool xSpan = wb.size.x >= wb.size.z;
                Vector3 axis = xSpan ? Vector3.right : Vector3.forward;
                float half = xSpan ? wb.extents.x : wb.extents.z;
                Vector3 center = new Vector3(wb.center.x, bridge.position.y, wb.center.z);
                a = center + axis * half;
                b = center - axis * half;
                return;
            }

            if (bridge.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
            {
                Bounds lb = mf.sharedMesh.bounds;
                Vector3 scaled = Vector3.Scale(lb.size, bridge.lossyScale);
                bool xSpan = Mathf.Abs(scaled.x) >= Mathf.Abs(scaled.z);
                Vector3 axis = xSpan ? bridge.right : bridge.forward;
                float half = 0.5f * Mathf.Abs(xSpan ? scaled.x : scaled.z);
                Vector3 center = bridge.TransformPoint(new Vector3(lb.center.x, 0f, lb.center.z));
                center.y = bridge.position.y;
                a = center + axis * half;
                b = center - axis * half;
                return;
            }

            Vector3 s = bridge.lossyScale;
            Vector3 fallbackAxis = s.x >= s.z ? bridge.right : bridge.forward;
            float fallbackHalf = Mathf.Max(s.x, s.z) * 0.5f;
            a = bridge.position + fallbackAxis * fallbackHalf;
            b = bridge.position - fallbackAxis * fallbackHalf;
        }

        private static bool IsOnBridgeSpan(Vector3 p, Vector3 endA, Vector3 endB)
        {
            Vector2 ab = new Vector2(endB.x - endA.x, endB.z - endA.z);
            float lenSqr = ab.sqrMagnitude;
            if (lenSqr < 0.01f) return false;
            Vector2 ap = new Vector2(p.x - endA.x, p.z - endA.z);
            float t = Vector2.Dot(ap, ab) / lenSqr;
            if (t < 0.05f || t > 0.95f) return false;
            Vector2 proj = ab * t;
            return (ap - proj).sqrMagnitude <= 3.5f * 3.5f;
        }

        // The player (and the machine they drive), villagers and anything with a body move, so they neither block the
        // route nor lift a dot.
        private bool Moves(Collider c) => c.transform.IsChildOf(player.transform) || c.attachedRigidbody != null
            || (player.IsAboardExcavator && player.Excavator != null && c.transform.IsChildOf(player.Excavator))
            || c.GetComponentInParent<KaliAmbientNpc>() != null || c.GetComponentInParent<KaliNpcInteractable>() != null;

        // Dots are counted from the target end, so they stay put in the world while the player walks.
        private void BuildDots()
        {
            dotSpots.Clear();
            dotDirs.Clear();
            float next = DotSpacing, along = 0f; // next dot's distance from the target; current segment's start
            for (int i = path.Count - 1; i > 0; i--)
            {
                Vector3 a = path[i];
                Vector3 d = path[i - 1] - a;
                d.y = 0f;
                float len = d.magnitude;
                if (len < 0.01f) continue;
                Vector3 dir = d / len;
                for (; next <= along + len; next += DotSpacing)
                {
                    dotSpots.Add(a + dir * (next - along));
                    dotDirs.Add(-dir);
                }
                along += len;
            }
            dotVerts.Clear();
            dotTris.Clear();
            float height = GroundY(path[0], path[0].y + 0.5f);
            for (int i = dotSpots.Count - 1; i >= 0; i--) // from the player outwards, following the ground
            {
                if (FlatSqrDistance(dotSpots[i], path[0]) < 1f) continue;
                height = GroundY(dotSpots[i], height);
                AddDot(new Vector3(dotSpots[i].x, height, dotSpots[i].z), dotDirs[i]);
            }
            dotMesh.Clear();
            dotMesh.SetVertices(dotVerts);
            dotMesh.SetTriangles(dotTris, 0);
            dotMesh.RecalculateBounds();
        }

        // A flat dot lying on the ground, both windings so it shows from above whatever the culling.
        private void AddDot(Vector3 p, Vector3 dir)
        {
            p.y += DotLift;
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm != null && RiverMath.IsInRiver(p)) p.y = Mathf.Max(p.y, gm.currentWaterLevelY + DotLift);
            Vector3 along = dir * DotHalfLength;
            Vector3 across = new Vector3(-dir.z, 0f, dir.x) * DotHalfWidth;
            int i = dotVerts.Count;
            dotVerts.Add(p - along - across);
            dotVerts.Add(p + along - across);
            dotVerts.Add(p + along + across);
            dotVerts.Add(p - along + across);
            dotTris.Add(i); dotTris.Add(i + 1); dotTris.Add(i + 2); dotTris.Add(i); dotTris.Add(i + 2); dotTris.Add(i + 3);
            dotTris.Add(i); dotTris.Add(i + 2); dotTris.Add(i + 1); dotTris.Add(i); dotTris.Add(i + 3); dotTris.Add(i + 2);
        }

        // Highest still collider here that is at most one step above the previous dot.
        private float GroundY(Vector3 p, float previous)
        {
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, ProbeHeight, p.z), Vector3.down, groundHits, ProbeLength, ~0, QueryTriggerInteraction.Ignore);
            float best = 0f;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                RaycastHit hit = groundHits[i];
                if (hit.collider == null || hit.point.y > previous + MaxStepUp || Moves(hit.collider)) continue;
                if (!found || hit.point.y > best)
                {
                    best = hit.point.y;
                    found = true;
                }
            }
            return found ? best : previous;
        }

        private void GetDeckEnds(out Vector3 a, out Vector3 b) => ComputeBridgeEnds(bridgeDeck, out a, out b);

        // -1 or +1: which bank of the river channel (RiverMath centre line) a point is on.
        private static int BankSide(Vector3 p)
        {
            float mapX = p.x / RiverMath.MapScale + RiverMath.WorldW * 0.5f;
            return mapX < RiverMath.RiverCenterMapX(MapYOf(p.z)) ? -1 : 1;
        }

        private static float MapYOf(float worldZ) => worldZ / RiverMath.MapScale + RiverMath.WorldH * 0.5f;

        private static float FlatSqrDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        // Down-pointing V, 1.2 m wide, 0.8 m tall, 0.22 m arm thickness, centred on its origin. Both faces.
        private static Mesh BuildChevronMesh()
        {
            Vector3[] v =
            {
                new Vector3(-0.6f, 0.8f, 0f), new Vector3(0f, 0f, 0f), new Vector3(0.6f, 0.8f, 0f),
                new Vector3(0.435f, 0.8f, 0f), new Vector3(0f, 0.22f, 0f), new Vector3(-0.435f, 0.8f, 0f),
            };
            for (int i = 0; i < v.Length; i++) v[i].y -= 0.4f;

            int[] front = { 0, 1, 4, 0, 4, 5, 1, 2, 3, 1, 3, 4 };
            int[] tris = new int[front.Length * 2];
            for (int i = 0; i < front.Length; i += 3)
            {
                tris[i * 2] = front[i];
                tris[i * 2 + 1] = front[i + 1];
                tris[i * 2 + 2] = front[i + 2];
                tris[i * 2 + 3] = front[i];
                tris[i * 2 + 4] = front[i + 2];
                tris[i * 2 + 5] = front[i + 1];
            }

            Mesh mesh = new Mesh { name = "KaliWaypointChevron" };
            mesh.vertices = v;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
