using System.Collections.Generic;
using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Rigging
{
    /// <summary>
    /// Kampung animals wandering the two village banks (JC 11 Dec: "ayam, anjing (1 aja), kambing, dan sapi, mereka cmn
    /// muter-muter dan lebih dari 1"). SK_Ayam / SK_Anjing / SK_Kambing / SK_Sapi from blender/Scripts/kali_blender/animals.py.
    /// - each herd keeps to its own bank round a home spot: walk somewhere near, then stand, look round or graze (peck);
    /// - only on land: never into the river, onto a roof or inside a house;
    /// - cows and goats are solid (the player walks round them), chickens and the dog are not.
    /// Spawned after the scene loads from Resources/PF_* (KaliAnimalBuilder), so Main.unity needs no change.
    /// </summary>
    public class KaliAnimal : MonoBehaviour
    {
        public struct Species
        {
            public string Name;
            public float Walk, Roam, Height;     // m/s the Walk take is paced for (animals.py walk speed), m, m (body)
            public int PerSide, Total;           // per bank, or Total on one random bank
            public float ColR, ColLen;           // solid body capsule (0 = none)
        }

        public static readonly Species[] All =
        {
            new Species { Name = "Ayam", Walk = 0.40f, Roam = 6f, Height = 0.3f, PerSide = 4 },
            new Species { Name = "Kambing", Walk = 0.55f, Roam = 9f, Height = 0.5f, PerSide = 2, ColR = 0.16f, ColLen = 0.75f },
            new Species { Name = "Sapi", Walk = 0.75f, Roam = 12f, Height = 1.0f, PerSide = 1, ColR = 0.36f, ColLen = 2.0f },
            new Species { Name = "Anjing", Walk = 0.60f, Roam = 30f, Height = 0.4f, Total = 1 },
        };

        public int species;

        private enum Mode { Idle, Walk, Graze }

        private static readonly List<Vector3> Homes = new List<Vector3>();
        private Animator anim;
        private RiverGameManager gm;
        private KaliPlayerController player;
        private Mode mode;
        private float modeUntil;
        private string playing;
        private Vector3 home, target;
        private int side;
        private Species Sp => All[species];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Homes.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void SpawnAll()
        {
            RiverGameManager gm = FindObjectOfType<RiverGameManager>();
            if (gm == null || FindObjectOfType<KaliAnimal>() != null) return;
            for (int i = 0; i < All.Length; i++)
            {
                GameObject prefab = Resources.Load<GameObject>("PF_" + All[i].Name);
                if (prefab == null) continue;
                int dogSide = Random.value < 0.5f ? -1 : 1;
                foreach (int s in new[] { -1, 1 })
                {
                    int n = All[i].Total > 0 ? (s == dogSide ? All[i].Total : 0) : All[i].PerSide;
                    if (n == 0 || !FindHome(s, gm.currentWaterLevelY, out Vector3 h)) continue;
                    for (int k = 0; k < n; k++)
                    {
                        Vector3 at = h;
                        for (int t = 0; t < 10; t++)
                        {
                            Vector2 r = Random.insideUnitCircle * 3f;
                            if (SpawnGround(h + new Vector3(r.x, 0f, r.y), gm.currentWaterLevelY, out Vector3 g)) { at = g; break; }
                        }
                        GameObject go = Instantiate(prefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                        go.name = All[i].Name;
                        KaliAnimal a = go.GetComponent<KaliAnimal>();
                        if (a != null) { a.home = h; a.side = s; }
                    }
                }
            }
        }

        private void Awake() => anim = GetComponentInChildren<Animator>();

        private void Start()
        {
            gm = RiverGameManager.Instance != null ? RiverGameManager.Instance : FindObjectOfType<RiverGameManager>();
            player = FindObjectOfType<KaliPlayerController>();
            if (home == Vector3.zero) { home = transform.position; side = SideOf(home); }
            if (anim != null) anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            SetMode(Random.value < 0.5f ? Mode.Idle : Mode.Graze, Random.Range(1f, 6f));
        }

        private void Update()
        {
            if (gm == null || gm.State != KaliGameState.Playing) { Play("Idle"); return; }
            switch (mode)
            {
                case Mode.Walk:
                    Play("Walk");
                    if (!Step() || Time.time >= modeUntil) SetMode(Random.value < 0.5f ? Mode.Graze : Mode.Idle, Random.Range(4f, 12f));
                    break;
                default:
                    Play(mode == Mode.Graze ? "Graze" : "Idle");
                    if (Time.time >= modeUntil)
                    {
                        if (PlanWalk()) SetMode(Mode.Walk, 30f);
                        else SetMode(Mode.Idle, 2f);
                    }
                    break;
            }
        }

        private void SetMode(Mode m, float seconds)
        {
            mode = m;
            modeUntil = Time.time + seconds;
        }

        private bool PlanWalk()
        {
            for (int tries = 0; tries < 10; tries++)
            {
                Vector2 r = Random.insideUnitCircle * Sp.Roam;
                if (!Ground(home + new Vector3(r.x, 0f, r.y), out Vector3 g) || !Open(g, Sp.Height)) continue;
                if (Flat(g - transform.position).magnitude < 1.5f || !ClearLine(transform.position, g)) continue;
                target = g;
                return true;
            }
            return false;
        }

        /// <summary>One step towards the target; false when there or blocked.</summary>
        private bool Step()
        {
            Vector3 p = transform.position;
            Vector3 to = Flat(target - p);
            if (to.magnitude < 0.3f) return false;
            Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 120f * Time.deltaTime);
            if (Quaternion.Angle(transform.rotation, want) > 60f) return true;      // turn on the spot first
            Vector3 next = p + transform.forward * Sp.Walk * Time.deltaTime;
            if (!Ground(next, out Vector3 g) || Blocked(p, transform.forward)) return false;
            transform.position = g;
            return true;
        }

        private void Play(string clip)
        {
            if (anim == null || clip == playing) return;
            anim.CrossFadeInFixedTime(clip, 0.25f);
            playing = clip;
        }

        // ------------------------------------------------------------------ ground: land on this bank only

        private float WaterY() => gm != null ? gm.currentWaterLevelY : 0f;

        private bool Ground(Vector3 at, out Vector3 ground)
        {
            ground = at;
            if (!Physics.Raycast(at + Vector3.up * 0.6f, Vector3.down, out RaycastHit h, 2.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (player != null && h.collider.transform.IsChildOf(player.transform)) return false;
            if (h.point.y < WaterY() + 0.15f || RiverMath.IsInRiver(h.point) || SideOf(h.point) != side) return false;
            ground = h.point;
            return true;
        }

        private static bool SpawnGround(Vector3 at, float waterY, out Vector3 ground)
        {
            ground = at;
            if (!Physics.Raycast(new Vector3(at.x, waterY + 40f, at.z), Vector3.down, out RaycastHit h, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            // land near the water's height (not a roof), out under the sky, nothing in the way
            if (h.point.y < waterY + 0.15f || h.point.y > waterY + 5f || RiverMath.IsInRiver(h.point) || !Open(h.point, 1.2f)) return false;
            ground = h.point;
            return true;
        }

        private static bool FindHome(int side, float waterY, out Vector3 home)
        {
            for (int tries = 0; tries < 200; tries++)
            {
                float z = Random.Range(RiverMath.MinWorldZ + 20f, RiverMath.MaxWorldZ - 20f);
                float mapY = z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
                float cx = (RiverMath.RiverCenterMapX(mapY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
                float hw = RiverMath.RiverHalfWidthMap(mapY) * RiverMath.MapScale;
                float x = cx + side * (hw + Random.Range(5f, 22f));
                if (!SpawnGround(new Vector3(x, 0f, z), waterY, out home)) continue;
                bool apart = true;
                foreach (Vector3 o in Homes) apart &= Flat(o - home).magnitude > 14f;
                if (!apart && tries < 150) continue;
                Homes.Add(home);
                return true;
            }
            home = Vector3.zero;
            return false;
        }

        private static int SideOf(Vector3 p)
        {
            float mapY = p.z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
            float cx = (RiverMath.RiverCenterMapX(mapY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
            return p.x >= cx ? 1 : -1;
        }

        // out under the sky (not inside a house or under a roof) and not inside a wall or crate
        private static bool Open(Vector3 p, float height) =>
            !Physics.Raycast(p + Vector3.up * 0.3f, Vector3.up, 15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !Physics.CheckCapsule(p + Vector3.up * 0.25f, p + Vector3.up * Mathf.Max(0.3f, height), 0.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        private bool Blocked(Vector3 p, Vector3 dir) =>
            Physics.Raycast(p + Vector3.up * Mathf.Min(0.3f, Sp.Height * 0.5f), dir, out RaycastHit h, 0.3f + Sp.ColLen * 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && Vector3.Dot(h.normal, Vector3.up) < 0.6f;

        private bool ClearLine(Vector3 a, Vector3 b)
        {
            float d = Flat(b - a).magnitude;
            for (float s = 1f; s < d; s += 1f)
                if (!Ground(Vector3.Lerp(a, b, s / d), out _)) return false;
            return true;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
