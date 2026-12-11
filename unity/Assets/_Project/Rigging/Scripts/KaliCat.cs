using System.Collections.Generic;
using UnityEngine;
using KaliRiverSweeper.Audio;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Rigging
{
    /// <summary>
    /// The orange kampung cat (koceng oren, JC 10 Dec; SK_KucingOren from blender/Scripts/kali_blender/cat.py):
    /// - stays round the player (JC 11 Dec: "selalu berada disekitar player ... tetap roaming random"): it wanders to
    ///   random spots NearMinM-NearMaxM from the player, and when it falls more than FollowM behind it trots back;
    ///   on land and over the bridge, never into the river (cats hate water). Scratched free, it keeps ShyMinM-ShyMaxM
    ///   away for ShySeconds. Left more than CatchUpM behind (across the river, round houses) it reappears near the
    ///   player, only while both spots are off screen;
    /// - runs off scared when the drawbridge starts to lift for the excavator;
    /// - JC 11 Dec: a tool hit knocks it back KnockM (into the river from the bank edge), it runs off and keeps away a
    ///   while; the excavator bucket squashes it flat (KaliHitStagger); in the river it swims to the nearest bank
    ///   (KaliAnimal.FindShore), scrambles out and runs; the tame cat held can be thrown with a left click;
    /// - [E] lifts it with both hands under its armpits (KaliArmsDriver Hold_Cat): every tool is crossed out and no waste
    ///   can be scooped while it is held. Not tame yet, it scratches (-5 HP) and jumps free;
    /// - [G] feeds it an ikan teri (Rp 1.000, [G] at the Warung Madura seller). After 5 it is tame: lifted, it licks
    ///   the player and heals 1 HP every 3 s, and [E] puts it down again.
    /// Spawned after the scene loads from Resources/PF_KucingOren (KaliCatBuilder), so Main.unity needs no change.
    /// </summary>
    [DefaultExecutionOrder(110)]   // after KaliArmsDriver: the held cat rides the posed hands
    public class KaliCat : MonoBehaviour
    {
        public const int TeriPrice = 1000, FeedsToTame = 5;
        public const float ScratchDamage = 5f, HealEverySeconds = 3f, HealAmount = 1f, ReachM = 1.8f;
        public const string ResourceName = "PF_KucingOren";
        private static readonly string HealNote = $"Digendong, dia menjilat: +{HealAmount:0} HP tiap {HealEverySeconds:0} detik";
        // cat.py: WALK_SPEED / RUN_SPEED match the stride of the Walk / Run takes (no foot slide); SCRATCH_FRAME at 30 fps
        private const float WalkSpeed = 0.30f, RunSpeed = 2.6f, ScratchHitSeconds = 16f / 30f, ScratchSeconds = 1f;
        private const float LickSeconds = 40f / 30f, EatSeconds = 2f, LiftSeconds = 0.3f;
        private const float NearMinM = 2.5f, NearMaxM = 8f, FollowM = 12f;   // wander ring round the player; trots back past FollowM
        private const float ShyMinM = 10f, ShyMaxM = 16f, ShySeconds = 25f;
        private const float CatchUpM = 30f;                 // further than this and out of sight: it reappears behind the player
        private const float FleeFromBridgeM = 12f;
        private const float KnockM = 0.8f, ThrowM = 3.5f, SwimSpeed = 0.55f, PaddleRate = 2.2f, SwimDepth = 0.17f;

        private enum Mode { Idle, Sit, Walk, Flee, Eat, Lift, Held, Scratch, Swim }

        private static KaliCat instance;
        private static int teri;                            // ikan teri in the player's pocket

        /// <summary>The player's hands are full with the cat, the dog or a chicken: tools crossed out, no scooping.</summary>
        public static bool HandsBusy => (instance != null && instance.IsHeld) || KaliAnimal.AnyHeld;

        /// <summary>The cat when a tool swing can hit it (not held, swimming, in the air or squashed).</summary>
        internal static Transform HittableBody =>
            instance != null && !instance.IsHeld && instance.mode != Mode.Swim && !instance.Hopping && !instance.Squashed
                ? instance.transform : null;
        public static int Teri => teri;

        private Animator anim;
        private Transform socket;
        private RiverGameManager gm;
        private KaliPlayerController player;
        private KaliArmsDriver arms;
        private KaliDrawbridge bridge;
        private Vector3 bridgeA, bridgeB;                   // deck ends (ground at each foot)
        private bool hasBridge;
        private float lastOpen;
        private Mode mode = Mode.Idle;
        private float modeUntil;
        private string playing;
        private Vector3 home, pickedAt, liftFrom;
        private bool hurry;                                 // this walk is a trot back to the player
        private float shyUntil;
        private Vector3 hopFrom, hopTo, hopDir, fleeFrom, swimTo, squashFrom;   // knocked, thrown, climbing out
        private float hopStart = -10f, hopLen, hopHeight;
        private bool hopIntoWater, wasSquashed;
        private KaliHitStagger stagger;
        private Quaternion liftFromRot;
        private float modeStart, nextHeal, nextLick;
        private bool scratched;
        private int fed;
        private readonly List<Vector3> path = new List<Vector3>();
        private AudioSource voice, purr;               // JC 11 Dec: angry when it scratches, a meow when it licks, purrs held
        private bool purring;

        private bool Tame => fed >= FeedsToTame;
        private bool IsHeld => mode == Mode.Lift || mode == Mode.Held || mode == Mode.Scratch;
        private bool Hopping => Time.time - hopStart < hopLen;
        private bool Squashed => stagger != null && stagger.IsSquashed;
        private float SwimY => WaterY() - SwimDepth;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            teri = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Spawn()
        {
            if (instance != null || FindObjectOfType<RiverGameManager>() == null) return;
            GameObject prefab = Resources.Load<GameObject>(ResourceName);
            if (prefab == null) return;
            GameObject go = Instantiate(prefab);
            go.name = "Kucing Oren";
        }

        private void Awake()
        {
            instance = this;
            anim = GetComponentInChildren<Animator>();
            socket = FindDeep(transform, "Socket_Hold");
            voice = AddVoice(false);
            purr = AddVoice(true);
            purr.clip = Resources.Load<AudioClip>("AnimalSounds/SFX_Kucing_Dengkur");
        }

        private AudioSource AddVoice(bool loop)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1.5f;
            s.maxDistance = 18f;
            s.dopplerLevel = 0f;
            return s;
        }

        private static float Sfx => KaliAudioDirector.Instance != null ? KaliAudioDirector.Instance.sfxVolume : 0.75f;

        // Resources/AnimalSounds/SFX_Kucing_* from Rigging/Editor/generate_animal_sounds.py
        private void Say(string kind, float loud)
        {
            AudioClip clip = Resources.Load<AudioClip>("AnimalSounds/SFX_Kucing_" + kind);
            if (clip == null) return;
            voice.pitch = Random.Range(0.95f, 1.06f);
            voice.PlayOneShot(clip, Sfx * loud);
        }

        // purrs while the tame cat is held (own flag: isPlaying reads false while the pause menu pauses the listener)
        private void Purr(bool on)
        {
            if (on == purring || purr.clip == null) return;
            purring = on;
            if (on) { purr.volume = Sfx * 0.5f; purr.Play(); }
            else purr.Stop();
        }

        private void Start()
        {
            gm = RiverGameManager.Instance != null ? RiverGameManager.Instance : FindObjectOfType<RiverGameManager>();
            player = FindObjectOfType<KaliPlayerController>();
            bridge = FindObjectOfType<KaliDrawbridge>();
            FindBridgeEnds();
            home = HomeSpot();
            transform.SetPositionAndRotation(home, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (gm != null) gm.OnRunReset += OnRunReset;
            SetMode(Mode.Sit, 4f);
        }

        private void OnDestroy()
        {
            if (gm != null) gm.OnRunReset -= OnRunReset;
            if (instance == this) instance = null;
        }

        private void OnRunReset()
        {
            if (IsHeld) Release(false);
            fed = 0;
            teri = 0;
            path.Clear();
            hopStart = -10f;
            hopIntoWater = false;
            if (anim != null) anim.speed = 1f;
            transform.position = home;
            SetMode(Mode.Sit, 4f);
        }

        // ------------------------------------------------------------------ player actions (KaliPlayerController, KaliHud)

        /// <summary>HUD line near the cat (or while holding it).</summary>
        public static bool TryGetPrompt(Transform who, out string prompt)
        {
            prompt = null;
            KaliCat c = instance;
            bool playing = c != null && c.gm != null && c.gm.State == KaliGameState.Playing;
            if (playing && c.IsHeld)
            {
                prompt = c.mode == Mode.Held && c.Tame ? "Kucing Oren · jinak\n[E] Turunkan · [Klik kiri] Lempar\n" + HealNote : null;
                return prompt != null;
            }
            if (KaliAnimal.AnyHeld || !playing || !c.CanReach(who)) return KaliAnimal.TryGetPrompt(who, out prompt);   // the dog, a chicken
            if (c.Tame)
            {
                prompt = "Kucing Oren · jinak\n[E] Angkat kucing\n" + HealNote;
                return true;
            }
            string food = teri > 0 ? $"ikan teri {teri}" : "beli teri di Warung Madura";
            prompt = $"Kucing Oren\n[E] Angkat kucing\n[G] Kasih makan ({c.fed}/{FeedsToTame}) · {food}";
            return true;
        }

        /// <summary>[E]: lift the cat in reach, or put the tame cat down. False when there is nothing to do.</summary>
        public static bool TryInteract(Transform who)
        {
            KaliCat c = instance;
            bool playing = c != null && c.gm != null && c.gm.State == KaliGameState.Playing;
            if (playing && c.IsHeld)
            {
                if (c.mode == Mode.Held && c.Tame) c.Release(false);
                return true;                                 // an untamed cat is busy scratching: E does nothing else
            }
            if (KaliAnimal.AnyHeld || !playing || !c.CanReach(who)) return KaliAnimal.TryInteract(who);   // the dog, a chicken
            c.Lift();
            return true;
        }

        /// <summary>Left click while the hands are full: throw the tame cat, the dog or the chicken a few metres.</summary>
        public static bool TryThrowHeld()
        {
            KaliCat c = instance;
            if (c != null && c.IsHeld)
            {
                if (c.mode != Mode.Held) return false;       // an untamed cat is busy scratching
                c.Release(true, true);
                return true;
            }
            return KaliAnimal.TryThrow();
        }

        /// <summary>JC 11 Dec: hit with a tool (KaliAnimal.TryHitNearest): knocked back, into the river at the edge.</summary>
        internal static void Hit(Vector3 from)
        {
            KaliCat c = instance;
            if (c == null) return;
            Vector3 p = c.transform.position;
            Vector3 away = Flat(p - from);
            away = away.sqrMagnitude > 1e-4f ? away.normalized : -c.transform.forward;
            c.Say("Marah", 0.9f);
            for (float d = KnockM; d > 0.15f; d -= 0.15f)
            {
                if (c.Blocked(p, away)) break;
                Vector3 at = p + away * d;
                if (c.Ground(at, out Vector3 g)) { c.Hop(g, false, from, 0.4f, 0.25f); return; }
                if (KaliAnimal.WaterAt(at, c.WaterY())) { c.Hop(new Vector3(at.x, c.SwimY, at.z), true, from, 0.45f, 0.25f); return; }
            }
            c.Hop(p, false, from, 0.3f, 0.2f);                // a startled jump on the spot
        }

        /// <summary>JC 11 Dec: the excavator dig squashes the cat flat when it is under the bucket.</summary>
        internal static void SquashIfUnderBucket(Vector3 from, Vector3 fwd)
        {
            KaliCat c = instance;
            if (c == null || c.IsHeld || c.mode == Mode.Swim || !KaliAnimal.UnderBucket(from, fwd, c.transform.position)) return;
            if (c.stagger == null) c.stagger = c.GetComponent<KaliHitStagger>();
            if (c.stagger == null) c.stagger = c.gameObject.AddComponent<KaliHitStagger>();
            c.stagger.Squash(KaliNpcInteractable.ExcavatorImpactDelay);
            c.squashFrom = from;
            c.hopStart = -10f;
            c.hopIntoWater = false;
            c.path.Clear();
            c.SetMode(Mode.Idle, 2f);
            c.Say("Marah", 1f);
        }

        /// <summary>[G] near the cat: feed it one ikan teri.</summary>
        public static bool TryFeedNearest(Transform who)
        {
            KaliCat c = instance;
            if (c == null || c.gm == null || c.gm.State != KaliGameState.Playing || c.IsHeld || c.Tame || !c.CanReach(who))
                return false;
            if (teri <= 0)
            {
                c.gm.NotifyInfo($"Belum punya ikan teri. Beli di Warung Madura (Rp {TeriPrice:N0}).", true);
                return true;
            }
            teri--;
            c.fed++;
            c.Face(who.position);
            c.path.Clear();
            c.SetMode(Mode.Eat, EatSeconds);
            c.gm.NotifyInfo(c.Tame ? "Kucing oren sekarang jinak! Angkat dia untuk menambah darah."
                                   : $"Kucing makan ikan teri ({c.fed}/{FeedsToTame}).");
            return true;
        }

        /// <summary>[G] at a Warung Madura seller: buy one ikan teri for the cat.</summary>
        public static bool TryBuyTeri()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State != KaliGameState.Playing) return false;
            if (gm.rupiah < TeriPrice)
            {
                gm.NotifyInfo($"Rupiah kurang untuk ikan teri (Rp {TeriPrice:N0}).", true);
                return false;
            }
            gm.rupiah -= TeriPrice;
            teri++;
            gm.NotifyInfo($"Beli ikan teri untuk kucing (-Rp {TeriPrice:N0}). Punya {teri}.");
            return true;
        }

        private bool CanReach(Transform who)
        {
            if (who == null || player == null || player.IsAboardExcavator || player.IsInBoat || player.IsSwimming) return false;
            if (mode == Mode.Flee || mode == Mode.Swim || Hopping || Squashed) return false;
            Vector3 d = transform.position - who.position;
            d.y = 0f;
            return d.magnitude <= ReachM && Mathf.Abs(transform.position.y - who.position.y) < 1.6f;
        }

        // ------------------------------------------------------------------ holding

        private void Lift()
        {
            pickedAt = transform.position;
            liftFrom = transform.position;
            liftFromRot = transform.rotation;
            path.Clear();
            scratched = false;
            if (arms == null) arms = FindObjectOfType<KaliArmsDriver>();
            if (arms != null) arms.SetHoldingCat(true);
            nextHeal = Time.time + HealEverySeconds;
            nextLick = Time.time + 1.5f;
            SetMode(Mode.Lift, LiftSeconds);
        }

        /// <summary>Down on the ground in front of the player (or where it was picked up); flee = it bolts. Thrown: an
        /// arc a few metres ahead; thrown or put down over the river, it lands in the water and swims out.</summary>
        private void Release(bool flee, bool thrown = false)
        {
            if (arms != null) arms.SetHoldingCat(false);
            Transform p = player != null ? player.transform : null;
            Vector3 fwd = p != null ? Vector3.ProjectOnPlane(p.forward, Vector3.up).normalized : transform.forward;
            if (thrown || !flee)
            {
                Vector3 feet = p != null ? p.position : pickedAt;
                Vector3 eye = feet + Vector3.up + fwd * 0.5f;         // outside the player's capsule
                for (float d = thrown ? ThrowM : 0.9f; d >= 0.5f; d -= 0.25f)
                {
                    Vector3 at = feet + fwd * d;
                    if (Physics.Linecast(eye, at + Vector3.up, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Ground(at, out Vector3 land))
                    {
                        if (!thrown) break;                           // put down: on the ground just in front, below
                        Hop(land, false, feet, 0.6f, 0.6f);
                        return;
                    }
                    if (KaliAnimal.WaterAt(at, WaterY())) { Hop(new Vector3(at.x, SwimY, at.z), true, feet, thrown ? 0.6f : 0.35f, thrown ? 0.6f : 0.05f); return; }
                }
            }
            Vector3 drop = p != null ? p.position + fwd * 0.7f : pickedAt;
            if (!Ground(drop, out Vector3 g)) g = pickedAt;
            transform.SetPositionAndRotation(g, Quaternion.LookRotation(flee ? fwd : -fwd, Vector3.up));
            if (flee) shyUntil = Time.time + ShySeconds;
            if (flee && PlanAway(p != null ? p.position : g, 8f)) SetMode(Mode.Flee, 6f);
            else SetMode(Mode.Sit, 3f);
        }

        private void LateUpdate()
        {
            if (!IsHeld) return;
            Camera cam = Camera.main;
            if (cam == null || socket == null) return;
            Transform c = cam.transform;
            // facing the player, upright in the view; Socket_Hold (armpits) between both hands
            Quaternion rot = Quaternion.LookRotation(-c.forward, c.up);
            transform.rotation = rot;
            Vector3 heldPos = transform.position + (c.TransformPoint(KaliArmsDriver.CatSocketInCamera) - socket.position);
            float t = mode == Mode.Lift ? Mathf.SmoothStep(0f, 1f, (Time.time - modeStart) / LiftSeconds) : 1f;
            transform.SetPositionAndRotation(Vector3.Lerp(liftFrom, heldPos, t), Quaternion.Slerp(liftFromRot, rot, t));
        }

        // ------------------------------------------------------------------ behaviour

        private void Update()
        {
            Purr(gm != null && gm.State == KaliGameState.Playing && mode == Mode.Held);
            if (gm == null || gm.State != KaliGameState.Playing)
            {
                Play(IsHeld ? "Held" : mode == Mode.Sit ? "Sit" : "Idle");
                return;
            }
            if (Squashed) { Play("Idle"); wasSquashed = true; return; }
            if (wasSquashed)                                   // pops back up and bolts from the bucket
            {
                wasSquashed = false;
                shyUntil = Time.time + ShySeconds;
                if (PlanAway(squashFrom, 8f)) SetMode(Mode.Flee, 6f);
                else SetMode(Mode.Idle, 1f);
                return;
            }
            if (Hopping)
            {
                float t = (Time.time - hopStart) / hopLen;
                transform.position = Vector3.Lerp(hopFrom, hopTo, t) + Vector3.up * (4f * hopHeight * t * (1f - t));
                if (hopDir.sqrMagnitude > 1e-4f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(hopDir), 720f * Time.deltaTime);
                return;
            }
            if (hopStart > 0f) { Land(); return; }
            WatchBridge();
            switch (mode)
            {
                case Mode.Lift:
                    Play("Held");
                    if (Time.time >= modeUntil) SetMode(Tame ? Mode.Held : Mode.Scratch, Tame ? 0f : ScratchSeconds);
                    break;
                case Mode.Held:
                    if (player != null && (player.IsSwimming || player.IsAboardExcavator)) { Release(true); break; }
                    if (Time.time >= nextHeal)
                    {
                        nextHeal = Time.time + HealEverySeconds;
                        gm.playerHealth = Mathf.Min(gm.maxPlayerHealth, gm.playerHealth + HealAmount);
                    }
                    if (!licking && Time.time >= nextLick)
                    {
                        licking = true;
                        lickEnd = Time.time + LickSeconds;
                        Say(Random.value < 0.5f ? "Meong1" : "Meong2", 0.8f);   // happy
                    }
                    if (licking && Time.time >= lickEnd) { licking = false; nextLick = Time.time + Random.Range(2.5f, 4.5f); }
                    Play(licking ? "Held_Lick" : "Held");      // tongue out at the player's face now and then
                    break;
                case Mode.Scratch:
                    Play("Held_Scratch");
                    if (!scratched && Time.time - modeStart >= ScratchHitSeconds)
                    {
                        scratched = true;
                        gm.playerHealth = Mathf.Max(1f, gm.playerHealth - ScratchDamage);   // a scratch never kills
                        gm.NotifyInfo($"Aduh! Dicakar kucing (-{ScratchDamage:0} HP). Kasih makan dulu biar jinak.", true);
                    }
                    if (Time.time >= modeUntil) Release(true);
                    break;
                case Mode.Eat:
                    Play("Eat");
                    if (Time.time >= modeUntil) SetMode(Mode.Sit, Random.Range(3f, 6f));
                    break;
                case Mode.Swim:
                    Play("Walk");
                    Swim();
                    break;
                case Mode.Flee:
                    Play("Run");
                    if (!Move(RunSpeed, true) && Time.time >= modeUntil) SetMode(Mode.Idle, 2f);
                    break;
                case Mode.Walk:
                    Play(hurry ? "Run" : "Walk");
                    if (!Move(hurry ? RunSpeed : WalkSpeed, false))
                        SetMode(Random.value < 0.5f ? Mode.Sit : Mode.Idle, FarFromPlayer() ? 0.5f : Random.Range(3f, 8f));
                    break;
                default:
                    Play(mode == Mode.Sit ? "Sit" : "Idle");
                    if (Time.time >= modeUntil || (FarFromPlayer() && Time.time - modeStart > 1.5f))
                    {
                        if (CatchUp()) SetMode(Mode.Sit, Random.Range(2f, 4f));
                        else if (PlanWander()) SetMode(Mode.Walk, 0f);
                        else SetMode(Mode.Idle, 2f);
                    }
                    break;
            }
        }

        private bool licking;
        private float lickEnd;

        private void SetMode(Mode m, float seconds)
        {
            if (m == Mode.Held) licking = false;
            if (m == Mode.Scratch) Say("Marah", 1f);   // hiss, then a growl
            mode = m;
            modeStart = Time.time;
            modeUntil = Time.time + seconds;
        }

        private void WatchBridge()
        {
            if (bridge == null) return;
            float open = bridge.OpenFraction;
            bool rising = open > lastOpen + 1e-5f;
            lastOpen = open;
            if (!rising || IsHeld || mode == Mode.Flee || mode == Mode.Swim || !hasBridge) return;
            Vector3 p = transform.position;
            Vector3 on = ClosestOnBridge(p);
            if (Flat(p - on).magnitude > FleeFromBridgeM) return;
            path.Clear();
            Vector3 axis = Flat(bridgeB - bridgeA).normalized;
            if (OnBridge(p))                                      // off the lifting leaf to the nearer foot, then on
            {
                bool toA = Flat(p - bridgeA).magnitude < Flat(p - bridgeB).magnitude;
                Vector3 foot = toA ? bridgeA : bridgeB;
                path.Add(foot);
                if (Ground(foot + (toA ? -axis : axis) * 6f, out Vector3 beyond)) path.Add(beyond);
            }
            else if (!PlanAway(on, 10f)) return;
            SetMode(Mode.Flee, 4f);
        }

        private bool CatchUp()
        {
            if (player == null || Time.time < shyUntil) return false;
            Vector3 p = player.transform.position;
            Camera cam = Camera.main;
            if (Flat(p - transform.position).magnitude < CatchUpM || (cam != null && Seen(cam, transform.position))) return false;
            for (int tries = 0; tries < 20; tries++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(NearMaxM, FollowM);
                if (!Ground(new Vector3(p.x + r.x, p.y + 0.5f, p.z + r.y), out Vector3 g) || !Open(g)) continue;
                if (cam != null && Seen(cam, g)) continue;        // never pops in on screen
                path.Clear();
                transform.position = g;
                return true;
            }
            return false;
        }

        // in the camera's view cone and near enough to notice (walls not counted, so it errs on the side of "seen")
        private static bool Seen(Camera cam, Vector3 at)
        {
            Vector3 v = cam.WorldToViewportPoint(at + Vector3.up * 0.2f);
            return v.z > 0f && v.z < 40f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
        }

        private bool FarFromPlayer() =>
            player != null && Time.time >= shyUntil && Flat(player.transform.position - transform.position).magnitude > FollowM;

        private bool PlanWander()
        {
            Vector3 me = transform.position;
            Vector3 c = player != null ? player.transform.position : home;
            bool shy = Time.time < shyUntil;
            float rMin = shy ? ShyMinM : NearMinM, rMax = shy ? ShyMaxM : NearMaxM, far = Flat(c - me).magnitude;
            float y = Mathf.Max(c.y, me.y) + 0.5f;              // a swimming player is below the bank
            for (int tries = 0; tries < 18; tries++)
            {
                Vector3 at;
                if (tries < 12)                                   // a random spot in the ring round the player
                {
                    Vector2 r = Random.insideUnitCircle.normalized * Random.Range(rMin, rMax);
                    at = c + new Vector3(r.x, 0f, r.y);
                }
                else if (far > rMax)                              // nothing clear by the player: part of the way there
                    at = me + Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * Flat(c - me).normalized * Random.Range(5f, 10f);
                else break;
                if (!Ground(new Vector3(at.x, y, at.z), out Vector3 target) || !Open(target)) continue;
                if (Flat(target - me).magnitude < 2f) continue;
                path.Clear();
                if (hasBridge && Side(target) != Side(transform.position) && !OnBridge(target) && !OnBridge(transform.position))
                {
                    if (bridge != null && bridge.OpenFraction > 0.01f) continue;
                    bool aFirst = Flat(transform.position - bridgeA).magnitude < Flat(transform.position - bridgeB).magnitude;
                    path.Add(aFirst ? bridgeA : bridgeB);
                    path.Add(aFirst ? bridgeB : bridgeA);
                }
                else if (!ClearLine(transform.position, target)) continue;
                path.Add(target);
                hurry = !shy && Flat(target - me).magnitude > FollowM;
                return true;
            }
            return false;
        }

        private void Hop(Vector3 to, bool intoWater, Vector3 awayFrom, float len, float height)
        {
            path.Clear();
            hopFrom = transform.position;
            hopTo = to;
            hopIntoWater = intoWater;
            fleeFrom = awayFrom;
            hopDir = Flat(to - awayFrom);
            if (hopDir.sqrMagnitude < 1e-4f) hopDir = transform.forward;
            hopLen = len;
            hopHeight = height;
            hopStart = Time.time;
            if (anim != null) anim.speed = 1f;
            SetMode(Mode.Idle, 1f);
            Play("Idle");
        }

        // end of a hop: into the river, or away from whoever hit or threw it (it keeps away a while)
        private void Land()
        {
            hopStart = -10f;
            transform.position = hopTo;
            if (hopIntoWater) { hopIntoWater = false; EnterWater(); return; }
            shyUntil = Time.time + ShySeconds;
            if (PlanAway(fleeFrom, 8f)) SetMode(Mode.Flee, 6f);
            else SetMode(Mode.Idle, 1f);
        }

        private void EnterWater()
        {
            Vector3 p = transform.position;
            if (gm != null) gm.NotifyWaterSplash(new Vector3(p.x, WaterY(), p.z));
            Say("Marah", 1f);
            path.Clear();
            if (!KaliAnimal.FindShore(p, WaterY(), out swimTo)) swimTo = fleeFrom;
            if (anim != null) anim.speed = PaddleRate;
            SetMode(Mode.Swim, 6f);
        }

        // paddles to the bank, head up, then scrambles out and runs off (cats hate water)
        private void Swim()
        {
            Vector3 p = transform.position;
            Vector3 to = Flat(swimTo - p);
            if (to.magnitude < 0.8f)
            {
                if (gm != null) gm.NotifyWaterSplash(new Vector3(p.x, WaterY(), p.z));
                Hop(swimTo, false, p - to.normalized * 2f, 0.55f, 0.45f);
                return;
            }
            if (Time.time >= modeUntil)                        // re-aim now and then
            {
                if (KaliAnimal.FindShore(p, WaterY(), out Vector3 s)) swimTo = s;
                modeUntil = Time.time + 6f;
            }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to.normalized, Vector3.up), 200f * Time.deltaTime);
            Vector3 next = p + transform.forward * SwimSpeed * Time.deltaTime;
            next.y = Mathf.MoveTowards(p.y, SwimY, 2f * Time.deltaTime);
            transform.position = next;
        }

        /// <summary>A run of about dist metres straight away from 'from' (turning up to 90 deg to find land).</summary>
        private bool PlanAway(Vector3 from, float dist)
        {
            Vector3 away = Flat(transform.position - from);
            if (away.sqrMagnitude < 1e-4f) away = transform.forward;
            away.Normalize();
            foreach (float a in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f })
            {
                Vector3 to = transform.position + Quaternion.Euler(0f, a, 0f) * away * dist;
                if (Ground(to, out Vector3 g) && ClearLine(transform.position, g))
                {
                    path.Clear();
                    path.Add(g);
                    return true;
                }
            }
            return false;
        }

        /// <summary>One step along the path; false when it has arrived or cannot go on.</summary>
        private bool Move(float speed, bool fleeing)
        {
            if (path.Count == 0) return false;
            Vector3 p = transform.position;
            Vector3 to = Flat(path[0] - p);
            if (to.magnitude < 0.25f)
            {
                path.RemoveAt(0);
                return path.Count > 0;
            }
            Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, (fleeing ? 720f : 300f) * Time.deltaTime);
            Vector3 next = p + transform.forward * speed * Time.deltaTime;
            if (Ground(next, out Vector3 g) && !Blocked(p, transform.forward))
            {
                transform.position = g;
                return true;
            }
            if (fleeing)                                          // off a tilting leaf: keep running, drop to what is below
            {
                next.y = Physics.Raycast(next + Vector3.up * 0.3f, Vector3.down, out RaycastHit h, 10f, ~0, QueryTriggerInteraction.Ignore)
                         && h.point.y > WaterY() ? Mathf.MoveTowards(p.y, h.point.y, 6f * Time.deltaTime) : p.y;
                transform.position = next;
                return true;
            }
            path.Clear();
            return false;
        }

        private void Play(string clip)
        {
            if (anim == null || clip == playing) return;
            if (clip == "Held_Lick" || clip == "Held_Scratch" || clip == "Eat") anim.CrossFadeInFixedTime(clip, 0.12f, 0, 0f);
            else anim.CrossFadeInFixedTime(clip, 0.2f);
            playing = clip;
        }

        private void Face(Vector3 at)
        {
            Vector3 d = Flat(at - transform.position);
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        // ------------------------------------------------------------------ ground: land and bridge decks, never water

        private float WaterY() => gm != null ? gm.currentWaterLevelY : 0f;

        private bool Ground(Vector3 at, out Vector3 ground)
        {
            ground = at;
            // from just above: a step up to 0.6 m (stairs, ramps), never onto a roof or the ramp over an underpass
            if (!Physics.Raycast(at + Vector3.up * 0.6f, Vector3.down, out RaycastHit h, 2.6f, ~0, QueryTriggerInteraction.Ignore))
                return false;
            if (player != null && h.collider.transform.IsChildOf(player.transform)) return false;
            if (h.point.y < WaterY() + 0.15f) return false;
            bool deck = bridge != null && h.collider.transform.IsChildOf(bridge.transform);
            if (!deck && RiverMath.IsInRiver(h.point)) return false;
            ground = h.point;
            return true;
        }

        // out under the sky (not inside a house or the warung, not under the bridge) and not inside a wall or crate
        private static bool Open(Vector3 p) =>
            !Physics.Raycast(p + Vector3.up * 0.3f, Vector3.up, 15f, ~0, QueryTriggerInteraction.Ignore)
            && !Physics.CheckCapsule(p + Vector3.up * 0.2f, p + Vector3.up * 0.35f, 0.15f, ~0, QueryTriggerInteraction.Ignore);

        private bool Blocked(Vector3 p, Vector3 dir) =>
            Physics.Raycast(p + Vector3.up * 0.15f, dir, out RaycastHit h, 0.35f, ~0, QueryTriggerInteraction.Ignore)
            && Vector3.Dot(h.normal, Vector3.up) < 0.6f && (player == null || !h.collider.transform.IsChildOf(player.transform));

        private bool ClearLine(Vector3 a, Vector3 b)
        {
            float d = Flat(b - a).magnitude;
            for (float s = 1f; s < d; s += 1f)
                if (!Ground(Vector3.Lerp(a, b, s / d), out _)) return false;
            return true;
        }

        private void FindBridgeEnds()
        {
            if (bridge == null) return;
            Renderer[] rs = bridge.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            Vector3 axis = b.size.x >= b.size.z ? Vector3.right : Vector3.forward;     // the deck's long way
            float half = Mathf.Max(b.size.x, b.size.z) * 0.5f - 0.6f;
            hasBridge = Foot(b.center - axis * half, b.max.y, out bridgeA) && Foot(b.center + axis * half, b.max.y, out bridgeB);
        }

        private static bool Foot(Vector3 at, float top, out Vector3 foot)
        {
            foot = at;
            if (!Physics.Raycast(new Vector3(at.x, top + 1f, at.z), Vector3.down, out RaycastHit h, 60f, ~0, QueryTriggerInteraction.Ignore))
                return false;
            foot = h.point;
            return true;
        }

        private Vector3 ClosestOnBridge(Vector3 p)
        {
            Vector3 ab = Flat(bridgeB - bridgeA);
            float t = Mathf.Clamp01(Vector3.Dot(Flat(p - bridgeA), ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
            return bridgeA + (bridgeB - bridgeA) * t;
        }

        private bool OnBridge(Vector3 p)
        {
            if (!hasBridge) return false;
            Vector3 on = ClosestOnBridge(p);
            return Flat(p - on).magnitude < 3f && Flat(on - bridgeA).magnitude > 1f && Flat(on - bridgeB).magnitude > 1f;
        }

        private int Side(Vector3 p)
        {
            Vector3 mid = (bridgeA + bridgeB) * 0.5f;
            return Vector3.Dot(Flat(p - mid), Flat(bridgeB - bridgeA)) >= 0f ? 1 : -1;
        }

        private Vector3 HomeSpot()
        {
            if (player != null)                                  // starts a few metres from the player
                for (int tries = 0; tries < 40; tries++)
                {
                    Vector2 r = Random.insideUnitCircle.normalized * Random.Range(NearMinM + 1f, NearMaxM);
                    Vector3 pp = player.transform.position;
                    if (Ground(new Vector3(pp.x + r.x, pp.y + 0.5f, pp.z + r.y), out Vector3 g) && Open(g)) return g;
                }
            // else the Warung Madura nearest the main bridge (or any), the cat sits a few metres from it
            Vector3 near = bridge != null ? bridge.transform.position : Vector3.zero;
            Transform warung = null;
            foreach (Transform t in FindObjectsOfType<Transform>())
                if (t.name.Contains("warung_madura") && (warung == null || (t.position - near).sqrMagnitude < (warung.position - near).sqrMagnitude))
                    warung = t;
            Vector3 c = warung != null ? warung.position : near;
            for (int ring = 1; ring <= 6; ring++)
                for (int k = 0; k < 8; k++)
                {
                    Vector3 at = c + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * (2f + ring);
                    if (Ground(new Vector3(at.x, c.y + 0.5f, at.z), out Vector3 g) && Open(g)) return g;
                }
            return c;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                Transform f = FindDeep(c, name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
