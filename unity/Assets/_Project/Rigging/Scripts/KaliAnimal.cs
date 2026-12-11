using System.Collections.Generic;
using UnityEngine;
using KaliRiverSweeper.Audio;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Rigging
{
    /// <summary>
    /// Kampung animals wandering the two village banks (JC 11 Dec: "ayam, anjing (1 aja), kambing, dan sapi, mereka cmn
    /// muter-muter dan lebih dari 1"). SK_Ayam / SK_Anjing / SK_Kambing / SK_Sapi from blender/Scripts/kali_blender/animals.py.
    /// - JC 11 Dec: "6 kambing 7 ayam dan 3 sapi disetiap sisi lahan ... roam dan posisi acak, biar sering ditemui
    ///   player": each animal starts at its own random spot along its bank and keeps to that bank: walk somewhere
    ///   near, then stand, look round or graze (peck); after a walk its home often moves to where it stopped, so over
    ///   time every animal wanders up and down the village;
    /// - only on the village ground: never into the river, onto a roof or a house, inside a house or onto the
    ///   drawbridge (it lifts when the excavator passes);
    /// - all are solid (JC 11 Dec: "kalau nabrak player, jangan tembus"): the player walks round them;
    /// - hit with a tool swing (KaliPlayerController -> TryHitNearest): a little startled hop, then they run off away
    ///   from the player (the Walk take sped up); a chicken is knocked back a little first;
    /// - walked into by the player: a chicken is knocked away ("ayam kecil, terpental sedikit"), the others step aside;
    /// - voices (JC 11 Dec: "tambahin suara hewan"): a call now and then (Resources/AnimalSounds/SFX_{Name}_Call1/2,
    ///   from Rigging/Editor/generate_animal_sounds.py), _Alarm when hit or knocked; 3D, only within earshot.
    /// Spawned after the scene loads from Resources/PF_* (KaliAnimalBuilder), so Main.unity needs no change.
    /// </summary>
    public class KaliAnimal : MonoBehaviour
    {
        public struct Species
        {
            public string Name;
            public float Walk, Roam, Height;     // m/s the Walk take is paced for (animals.py walk speed), m, m (body)
            public int PerSide, Total;           // per bank, or Total on one random bank
            public float ColR, ColLen;           // solid body: half width and length of its box (0 = none)
            public float Hop, Flee, FleeMul;     // hit: startled hop (m), run-off distance (m), run speed / walk speed
            public bool Knock;                   // small enough to be knocked back when hit or walked into
            public float Loud, Hear, CallMin, CallMax;   // voice: loudness, heard up to (m), seconds between calls
            public float Scale;                  // FBX import scale (KaliAnimalBuilder; 0 = 1): Walk, Height, ColR,
                                                 // ColLen and Hop above are already at this size
        }

        public static readonly Species[] All =
        {
            new Species { Name = "Ayam", Walk = 0.40f, Roam = 10f, Height = 0.3f, PerSide = 7, ColR = 0.12f, ColLen = 0.32f,
                          Hop = 0.3f, Flee = 3.5f, FleeMul = 3.0f, Knock = true, Loud = 0.5f, Hear = 16f, CallMin = 5f, CallMax = 14f },
            // JC 11 Dec: "kambing besarin ukurannya, kekecilan": the kacang build (withers 0.6) at 1.3x, withers ~0.78 m
            // like the Jawarandu / Etawa crosses kept in Javanese villages; pace and body box scaled with it
            new Species { Name = "Kambing", Walk = 0.72f, Roam = 14f, Height = 0.65f, PerSide = 6, ColR = 0.21f, ColLen = 0.98f,
                          Hop = 0.23f, Flee = 4f, FleeMul = 2.6f, Loud = 0.75f, Hear = 24f, CallMin = 8f, CallMax = 22f, Scale = 1.3f },
            new Species { Name = "Sapi", Walk = 0.75f, Roam = 16f, Height = 1.0f, PerSide = 3, ColR = 0.36f, ColLen = 2.0f,
                          Hop = 0.06f, Flee = 2.5f, FleeMul = 1.6f, Loud = 1f, Hear = 32f, CallMin = 14f, CallMax = 35f },
            new Species { Name = "Anjing", Walk = 0.60f, Roam = 40f, Height = 0.4f, Total = 1, ColR = 0.14f, ColLen = 0.7f,
                          Hop = 0.15f, Flee = 6f, FleeMul = 3.2f, Loud = 0.85f, Hear = 30f, CallMin = 10f, CallMax = 28f },
        };

        public int species;

        private enum Mode { Idle, Walk, Graze, Flee }

        private const float HopTime = 0.35f, KnockTime = 0.45f, BumpGap = 0.2f;
        private const float HomeApart = 5f, HomeDrift = 0.5f;   // m between spawn spots; chance a walk moves the home

        private static readonly List<Vector3> Homes = new List<Vector3>();
        private static readonly List<KaliAnimal> Live = new List<KaliAnimal>();
        private Animator anim;
        private RiverGameManager gm;
        private KaliPlayerController player;
        private CharacterController playerBody;
        private Mode mode;
        private float modeUntil;
        private string playing;
        private Vector3 home, target;
        private int side;
        private float moveMul = 1f;                    // Walk speed and Walk take speed while running off
        private Vector3 hopFrom, hopTo, fleeDir;
        private float hopStart = -10f, hopLen, hopHeight, fleeDist, fleeMul, nextBump;
        private AudioSource voice;
        private AudioClip[] calls;
        private AudioClip alarm;
        private float nextCall, pitch = 1f;
        private Species Sp => All[species];
        private bool Hopping => Time.time - hopStart < hopLen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Homes.Clear();
            Live.Clear();
        }

        private void OnEnable() => Live.Add(this);

        private void OnDisable() => Live.Remove(this);

        /// <summary>
        /// JC 11 Dec: a tool swing at an animal within the same reach and aim as hitting a villager: it startles and
        /// runs off (a chicken is knocked back first). False when no animal was in reach.
        /// </summary>
        public static bool TryHitNearest(Transform from)
        {
            if (from == null) return false;
            Vector3 fwd = Flat(from.forward);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Flat(from.up);    // looking straight down
            fwd.Normalize();
            KaliAnimal best = null;
            float bestScore = float.MaxValue;
            foreach (KaliAnimal a in Live)
            {
                Vector3 d = a.transform.position - from.position;
                if (Mathf.Abs(d.y) > 3f) continue;
                d = Flat(d);
                float dist = d.magnitude;
                if (dist > KaliNpcInteractable.HitRange) continue;
                float dot = dist < 0.6f ? 1f : Vector3.Dot(fwd, d / dist);
                if (dot < KaliNpcInteractable.HitAimDot) continue;
                float score = (1f - dot) * 10f + dist;
                if (score < bestScore) { bestScore = score; best = a; }
            }
            if (best == null) return false;
            best.Startle(best.transform.position - from.position, best.Sp.Knock ? 1f : 0f, 1f, best.Sp.Flee, best.Sp.FleeMul);
            return true;
        }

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
                    for (int k = 0; k < n; k++)
                    {
                        if (!FindHome(s, gm.currentWaterLevelY, out Vector3 h)) continue;   // each its own random spot
                        GameObject go = Instantiate(prefab, h, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                        go.name = All[i].Name;
                        KaliAnimal a = go.GetComponent<KaliAnimal>();
                        if (a != null) { a.home = h; a.side = s; }
                    }
                }
            }
        }

        private void Awake()
        {
            anim = GetComponentInChildren<Animator>();
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;                   // heard from where it stands
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 1.5f;
            voice.maxDistance = Sp.Hear;
            voice.dopplerLevel = 0f;
        }

        private void Start()
        {
            gm = RiverGameManager.Instance != null ? RiverGameManager.Instance : FindObjectOfType<RiverGameManager>();
            player = FindObjectOfType<KaliPlayerController>();
            if (player != null) playerBody = player.GetComponent<CharacterController>();
            if (home == Vector3.zero) { home = transform.position; side = SideOf(home); }
            if (anim != null) anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            calls = new[] { Clip("Call1"), Clip("Call2") };
            alarm = Clip("Alarm");
            pitch = Random.Range(0.92f, 1.08f);         // each one its own voice
            nextCall = Time.time + Random.Range(1f, Sp.CallMax);
            SetMode(Random.value < 0.5f ? Mode.Idle : Mode.Graze, Random.Range(1f, 6f));
        }

        private void Update()
        {
            if (gm == null || gm.State != KaliGameState.Playing)
            {
                if (Hopping) { hopStart = -10f; transform.position = hopTo; }
                Play("Idle");
                Chatter(false);
                return;
            }
            if (Hopping)
            {
                float t = (Time.time - hopStart) / hopLen;
                transform.position = Vector3.Lerp(hopFrom, hopTo, t) + Vector3.up * (4f * hopHeight * t * (1f - t));
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(fleeDir), 720f * Time.deltaTime);
                return;
            }
            if (hopStart > 0f) { hopStart = -10f; transform.position = hopTo; RunOff(); }
            CheckBump();
            Chatter(mode != Mode.Flee);
            switch (mode)
            {
                case Mode.Flee:
                    Play("Walk");
                    if (!Step() || Time.time >= modeUntil) SetMode(Mode.Idle, Random.Range(2f, 5f));
                    break;
                case Mode.Walk:
                    Play("Walk");
                    if (!Step() || Time.time >= modeUntil)
                    {
                        if (Random.value < HomeDrift) home = transform.position;   // wander on along the bank
                        SetMode(Random.value < 0.5f ? Mode.Graze : Mode.Idle, Random.Range(4f, 12f));
                    }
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
            moveMul = m == Mode.Flee ? fleeMul : 1f;
            if (anim != null) anim.speed = moveMul;    // the Walk take keeps pace with the faster feet
        }

        // Startled: a hop (a chicken is thrown `knock` m away from the player), then RunOff fleeDist m at fleeMul
        // times walking pace. hopScale 0 skips the hop (only stepping aside).
        private void Startle(Vector3 away, float knock, float hopScale, float dist, float mul)
        {
            away = Flat(away);
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            fleeDir = away.normalized;
            fleeDist = dist;
            fleeMul = mul;
            Vector3 p = transform.position;
            hopFrom = hopTo = p;
            for (float d = knock; d > 0.15f; d -= 0.15f)
                if (Ground(p + fleeDir * d, out Vector3 g) && !Blocked(p, fleeDir, d)) { hopTo = g; break; }
            hopHeight = Sp.Hop * hopScale * (knock > 0f ? 1f : 0.6f);
            hopLen = hopScale <= 0f ? 0.01f : knock > 0f ? KnockTime : HopTime;
            hopStart = Time.time;
            if (anim != null) anim.speed = 1f;
            Play("Idle");
            nextCall = Time.time + Random.Range(Sp.CallMin, Sp.CallMax);
            if (hopScale > 0f) Say(alarm, 1f);                          // hit or knocked: squawk, bleat, moo, yelp
            else if (Random.value < 0.4f) Say(calls[Random.Range(0, calls.Length)], 0.8f);   // nudged aside
        }

        private AudioClip Clip(string kind) => Resources.Load<AudioClip>("AnimalSounds/SFX_" + Sp.Name + "_" + kind);

        // the timer also runs while the shift is off, so they don't all call at once when it starts
        private void Chatter(bool canCall)
        {
            if (Time.time < nextCall) return;
            nextCall = Time.time + Random.Range(Sp.CallMin, Sp.CallMax);
            if (canCall) Say(calls[Random.Range(0, calls.Length)], 1f);
        }

        private void Say(AudioClip clip, float loud)
        {
            if (clip == null || voice == null) return;
            Camera cam = Camera.main;
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > Sp.Hear * Sp.Hear) return;
            voice.pitch = pitch * Random.Range(0.96f, 1.04f);
            float sfx = KaliAudioDirector.Instance != null ? KaliAudioDirector.Instance.sfxVolume : 0.75f;
            voice.PlayOneShot(clip, sfx * Sp.Loud * loud);
        }

        private void RunOff()
        {
            for (int tries = 0; tries < 8; tries++)
            {
                Vector3 dir = Quaternion.Euler(0f, Random.Range(-35f, 35f) * (tries + 1) / 4f, 0f) * fleeDir;
                if (!Ground(transform.position + dir * fleeDist, out Vector3 g) || !ClearLine(transform.position, g)) continue;
                target = g;
                SetMode(Mode.Flee, fleeDist / (Sp.Walk * fleeMul) + 1.5f);
                return;
            }
            SetMode(Mode.Idle, Random.Range(1f, 3f));
        }

        // Walked into by the player: a chicken is knocked away, the others step aside.
        private void CheckBump()
        {
            if (player == null || Time.time < nextBump || mode == Mode.Flee) return;
            Vector3 d = Flat(transform.position - player.transform.position);
            float r = playerBody != null ? playerBody.radius : 0.4f;
            if (d.magnitude > r + Sp.ColR + BumpGap) return;
            Vector3 v = playerBody != null ? Flat(playerBody.velocity) : Vector3.zero;
            if (v.magnitude < 0.8f || Vector3.Dot(v, d) <= 0f) return;
            nextBump = Time.time + 1.5f;
            if (Sp.Knock) Startle(d.normalized + v.normalized, Mathf.Clamp(0.4f + 0.1f * v.magnitude, 0.5f, 1f), 0.8f, Sp.Flee * 0.5f, Sp.FleeMul);
            else Startle(d.normalized + v.normalized * 0.5f, 0f, 0f, 2f, 1.4f);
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
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 120f * moveMul * Time.deltaTime);
            if (Quaternion.Angle(transform.rotation, want) > 60f) return true;      // turn on the spot first
            Vector3 next = p + transform.forward * Sp.Walk * moveMul * Time.deltaTime;
            if (!Ground(next, out Vector3 g) || Blocked(p, transform.forward) || IntoPlayer(p, next)) return false;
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
            if (!Land(h, WaterY()) || SideOf(h.point) != side) return false;
            ground = h.point;
            return true;
        }

        private static bool SpawnGround(Vector3 at, float waterY, out Vector3 ground)
        {
            ground = at;
            if (!Physics.Raycast(new Vector3(at.x, waterY + 40f, at.z), Vector3.down, out RaycastHit h, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            // out under the sky, nothing in the way
            if (!Land(h, waterY) || !Open(h.point, 1.2f)) return false;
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
                foreach (Vector3 o in Homes) apart &= Flat(o - home).magnitude > HomeApart;
                if (!apart && tries < 150) continue;
                Homes.Add(home);
                return true;
            }
            home = Vector3.zero;
            return false;
        }

        // the village ground sits ~1.5 m above the water; house bodies and roofs are 3.5 m and up (11 Dec: two chickens
        // spawned on top of a house); the drawbridge lifts
        private static bool Land(RaycastHit h, float waterY) =>
            h.point.y >= waterY + 0.15f && h.point.y <= waterY + 2.2f && !RiverMath.IsInRiver(h.point)
            && h.collider.GetComponentInParent<KaliDrawbridge>() == null;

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

        private bool Blocked(Vector3 p, Vector3 dir, float extra = 0f) =>
            Physics.Raycast(p + Vector3.up * Mathf.Min(0.3f, Sp.Height * 0.5f), dir, out RaycastHit h, 0.3f + Sp.ColLen * 0.5f + extra, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && Vector3.Dot(h.normal, Vector3.up) < 0.6f;

        // the player's capsule is not a wall to the raycasts, so never step into it
        private bool IntoPlayer(Vector3 p, Vector3 next)
        {
            if (player == null) return false;
            float touch = (playerBody != null ? playerBody.radius : 0.4f) + Sp.ColR + 0.05f;
            float now = Flat(p - player.transform.position).magnitude, then = Flat(next - player.transform.position).magnitude;
            return then < touch && then < now;
        }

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
