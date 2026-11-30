using System.Collections.Generic;
using KaliRiverSweeper.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace KaliRiverSweeper.Player
{
    /// <summary>
    /// One dotted ground path from the player to one target: the running quest objective, else the matching station
    /// while carrying waste. The path follows the ground, crosses the bridge when the target is on the other bank
    /// (walking only), and ends in one marker with a "name · distance" label. Built at Start; the importer assigns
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
        private const float PathInterval = 0.2f;   // path rebuilt about 5 times a second
        private const float BridgeMapY = 740f;

        private static Mesh chevronMesh;
        private readonly List<Transform> targets = new List<Transform>();
        private readonly List<Vector3> path = new List<Vector3>();
        private readonly List<Vector3> dotVerts = new List<Vector3>();
        private readonly List<int> dotTris = new List<int>();
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private MeshRenderer marker;
        private TextMesh label;
        private Mesh dotMesh;
        private Transform bridgeDeck;
        private KaliPlayerController player;
        private Vector3 targetPos;
        private bool hasTarget;
        private float nextPathUpdate;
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

            foreach (Transform t in FindObjectsOfType<Transform>())
            {
                if (t.name.EndsWith("_ServicePoint")) targets.Add(t);
                else if (t.name == "Bridge_Deck" && (bridgeDeck == null || Mathf.Abs(MapYOf(t.position.z) - BridgeMapY) < Mathf.Abs(MapYOf(bridgeDeck.position.z) - BridgeMapY))) bridgeDeck = t;
            }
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
            if (Time.time >= nextPathUpdate)
            {
                nextPathUpdate = Time.time + PathInterval;
                Vector3 from = player.transform.position;
                BuildPath(from, targetPos);
                BuildDots();
                Vector3 flat = targetPos - from;
                flat.y = 0f;
                label.text = $"{name} · {Mathf.RoundToInt(flat.magnitude)} m";
            }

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
            nextPathUpdate = 0f;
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

        // Ground route: straight, or over the bridge deck when the ends are on opposite banks and the player is walking.
        private void BuildPath(Vector3 from, Vector3 to)
        {
            path.Clear();
            path.Add(from);
            if (!player.IsInBoat && bridgeDeck != null && BankSide(from) != BankSide(to))
            {
                GetDeckEnds(out Vector3 endA, out Vector3 endB);
                bool aNear = FlatSqrDistance(endA, from) <= FlatSqrDistance(endB, from);
                path.Add(aNear ? endA : endB);
                path.Add(aNear ? endB : endA);
            }
            path.Add(to);
        }

        private void BuildDots()
        {
            dotVerts.Clear();
            dotTris.Clear();
            float next = 0f, along = 0f; // next dot's distance from the start; distance of the current segment's start
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vector3 a = path[i];
                Vector3 d = path[i + 1] - a;
                d.y = 0f;
                float len = d.magnitude;
                if (len < 0.01f) continue;
                Vector3 dir = d / len;
                for (; next <= along + len; next += DotSpacing) AddDot(a + dir * (next - along), dir);
                along += len;
            }
            dotMesh.Clear();
            dotMesh.SetVertices(dotVerts);
            dotMesh.SetTriangles(dotTris, 0);
            dotMesh.RecalculateBounds();
        }

        // A flat dot lying on the ground, both windings so it shows from above whatever the culling.
        private void AddDot(Vector3 p, Vector3 dir)
        {
            p.y = GroundY(p) + DotLift;
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm != null && RiverMath.IsInRiver(p)) p.y = Mathf.Max(p.y, gm.currentWaterLevelY + DotLift);
            Vector3 along = dir * DotHalfLength;
            Vector3 across = new Vector3(-dir.z, 0f, dir.x) * DotHalfWidth;
            int i = dotVerts.Count;
            dotVerts.Add(p - along - across);
            dotVerts.Add(p + along - across);
            dotVerts.Add(p + along + across);
            dotVerts.Add(p - along + across);
            dotTris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3, i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        // Highest collider below the probe height at this spot, ignoring the player's own colliders.
        private float GroundY(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, ProbeHeight, p.z), Vector3.down, groundHits, ProbeLength, ~0, QueryTriggerInteraction.Ignore);
            float best = 0f;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                RaycastHit hit = groundHits[i];
                if (hit.collider == null || hit.transform.IsChildOf(player.transform)) continue;
                if (!found || hit.point.y > best)
                {
                    best = hit.point.y;
                    found = true;
                }
            }
            return best;
        }

        private void GetDeckEnds(out Vector3 a, out Vector3 b)
        {
            Vector3 s = bridgeDeck.lossyScale;
            Vector3 axis = s.x >= s.z ? bridgeDeck.right : bridgeDeck.forward;
            float half = Mathf.Max(s.x, s.z) * 0.5f;
            a = bridgeDeck.position + axis * half;
            b = bridgeDeck.position - axis * half;
        }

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
