using System.Collections.Generic;
using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// [E] talk to a kampung villager. Picks a state-based line and optionally sells es teh;
    /// KaliHud draws the prompt and the speech bubble from the two queries below.
    /// </summary>
    public sealed class KaliNpcInteractable : MonoBehaviour
    {
        public const float TalkRange = 2.5f;
        public const float FacingDot = 0.5f; // same rule as station counters: horizontal dot(forward, toNpc) >= 0.5
        private const float MaxVerticalGap = 3f;
        private const float SpeechSeconds = 4f;
        public const string PakRtSpawnGreeting = "Nak, sampah di Tangga Cuci itu dulu ya!";
        private const float SpawnGreetingRange = 10f;
        private const float SpawnGreetingSeconds = 6f;

        public string npcName = "Warga";
        public bool isEsTehSeller;
        [Tooltip("Can be hit but not talked to (the walking drop-box petugas).")]
        public bool hitOnly;

        public const float HitRange = 4.2f;      // same as the tool reach on the HUD
        public const float HitAimDot = 0.7f;     // within about 45 degrees of where the player looks
        public const float ExcavatorHitRange = 7.5f;   // Wesley 6 Dec: the bucket reaches further than a hand tool
        private const float ExcavatorVerticalGap = 6f; // the cab sits high
        private const float ExcavatorAimDot = 0.5f;    // Wesley 7 Dec: the bucket is wide, about 60 degrees either side
        public const float ExcavatorImpactDelay = 0.3f; // the bucket comes down about 0.3 s into the dig

        public static event System.Action<KaliNpcInteractable, string> OnSpoke;

        private static readonly List<KaliNpcInteractable> Registry = new List<KaliNpcInteractable>();

        private string speech = string.Empty;
        private float speechUntil = -1f;
        private bool spawnGreeted;
        private Transform cachedPlayer;
        private float nextPlayerLookup;
        private RiverGameManager subscribedReset;

        private void OnEnable()
        {
            if (!Registry.Contains(this)) Registry.Add(this);
        }

        private void OnDisable()
        {
            if (subscribedReset != null)
            {
                subscribedReset.OnRunReset -= HandleRunReset;
                subscribedReset = null;
            }
            Registry.Remove(this);
            speechUntil = -1f;
        }

        private void HandleRunReset() => spawnGreeted = false;

        /// <summary>Resets all spawn greetings so Pak RT Agus can greet the player again on a fresh run.</summary>
        public static void ResetSpawnGreetings()
        {
            for (int i = 0; i < Registry.Count; i++)
                Registry[i].spawnGreeted = false;
        }

        /// <summary>Triggers Pak RT Agus's diegetic spawn tutorial nudge once per run before the first scoop.</summary>
        public bool TryTriggerSpawnGreeting(RiverGameManager gm)
        {
            if (gm == null || spawnGreeted || gm.State != KaliGameState.Playing || gm.totalScooped > 0)
                return false;
            spawnGreeted = true;
            Say(PakRtSpawnGreeting, SpawnGreetingSeconds);
            KaliAmbientNpc ambient = GetComponent<KaliAmbientNpc>();
            if (ambient != null) ambient.PlayTalk();
            return true;
        }

        private void Update()
        {
            if (speechUntil > 0f && Time.unscaledTime >= speechUntil)
            {
                speech = string.Empty;
                speechUntil = -1f;
            }

            if (!Application.isPlaying || hitOnly || npcName != "Pak RT Agus") return;

            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null) return;

            if (subscribedReset != gm)
            {
                if (subscribedReset != null) subscribedReset.OnRunReset -= HandleRunReset;
                subscribedReset = gm;
                subscribedReset.OnRunReset += HandleRunReset;
            }

            if (gm.State == KaliGameState.Title)
            {
                spawnGreeted = false;
                return;
            }

            if (spawnGreeted || gm.State != KaliGameState.Playing || gm.totalScooped > 0) return;

            if (cachedPlayer == null && Time.unscaledTime >= nextPlayerLookup)
            {
                nextPlayerLookup = Time.unscaledTime + 1f;
                var player = FindObjectOfType<KaliRiverSweeper.Player.KaliPlayerController>();
                if (player != null) cachedPlayer = player.transform;
            }

            if (cachedPlayer == null) return;

            float dx = cachedPlayer.position.x - transform.position.x;
            float dz = cachedPlayer.position.z - transform.position.z;
            if (dx * dx + dz * dz <= SpawnGreetingRange * SpawnGreetingRange)
                TryTriggerSpawnGreeting(gm);
        }

        /// <summary>[R] at an es teh seller: buy an Extra Joss (stamina). False when no seller is in reach.</summary>
        public static bool TryBuyExtraJossNearest(Transform playerTf)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State != KaliGameState.Playing || playerTf == null) return false;
            KaliNpcInteractable npc = FindNearest(playerTf);
            if (npc == null || !npc.isEsTehSeller) return false;
            if (gm.isMonsoonStorm)
            {
                npc.Say(KaliNpcDialogue.Pick(npc.npcName, "service", "es_teh_storm") ?? "Badai, Nak! Warung tutup dulu.");
                return true;
            }
            npc.Say(gm.TryBuyExtraJoss() ? "Ini Extra Joss-nya, biar kuat berenang! (-Rp 4.000)" : "Uangmu kurang, Extra Joss Rp 4.000.");
            return true;
        }

        /// <summary>[G] at a warung seller (JC 10 Dec): buy an ikan teri for the orange cat. False when none in reach.</summary>
        public static bool TryBuyTeriNearest(Transform playerTf)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State != KaliGameState.Playing || playerTf == null) return false;
            KaliNpcInteractable npc = FindNearest(playerTf);
            if (npc == null || !npc.isEsTehSeller || gm.isMonsoonStorm) return false;
            npc.Say(KaliRiverSweeper.Rigging.KaliCat.TryBuyTeri() ? "Ini teri buat si oren. (-Rp 1.000)" : "Uangmu kurang, teri Rp 1.000.");
            return true;
        }

        public static bool TryTalkNearest(Transform playerTf)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State != KaliGameState.Playing || playerTf == null) return false;

            KaliNpcInteractable npc = FindNearest(playerTf);
            if (npc == null) return false;

            npc.Talk(gm);
            return true;
        }

        public static string PickLine(RiverGameManager gm, string npcName = null)
        {
            // Storm first; quest lines then come before the trust and clarity states. Built-in lines are the fallback.
            if (gm.isMonsoonStorm) return KaliNpcDialogue.Pick(npcName, "state", "storm") ?? "Cepat naik! Banjir!";
            string quest = KaliNpcDialogue.PickQuest(npcName);
            if (quest != null) return quest;
            if (gm.communityTrust < 30) return KaliNpcDialogue.Pick(npcName, "state", "low_trust") ?? "Jangan buang limbah ke Pengepul lagi ya.";

            // Stage from the Gunung Sampah only; it rises with the cleanup and never with the tide of floating trash.
            string stageLine = KaliNpcDialogue.PickRiver(npcName, KaliNpcDialogue.RiverStage(gm));
            if (stageLine != null)
            {
                // A warm word now and then; otherwise the river-stage line.
                string warm = gm.communityTrust >= 70 && UnityEngine.Random.value < 1f / 3f
                    ? KaliNpcDialogue.Pick(npcName, "state", "high_trust") : null;
                return warm ?? stageLine;
            }
            // Villagers without stage lines keep the old order: clarity > high trust > calm.
            if (gm.waterClarity < 0.4f) return KaliNpcDialogue.Pick(npcName, "state", "dirty") ?? "Bau sekali sungainya...";
            if (gm.communityTrust >= 70) return KaliNpcDialogue.Pick(npcName, "state", "high_trust") ?? "Ini dia pahlawan kali kita.";
            return KaliNpcDialogue.Pick(npcName, "state", "calm") ?? "Airnya mulai jernih, Nak!";
        }

        // Nearest enabled instance within TalkRange horizontally and MaxVerticalGap vertically, that the player faces.
        private static KaliNpcInteractable FindNearest(Transform from)
        {
            KaliNpcInteractable best = null;
            float bestSqr = TalkRange * TalkRange;
            for (int i = 0; i < Registry.Count; i++)
            {
                KaliNpcInteractable npc = Registry[i];
                if (npc.hitOnly) continue;
                KaliAmbientNpc body = npc.GetComponent<KaliAmbientNpc>();
                if (body != null && !body.IsShown) continue; // inside the house for the night
                Vector3 d = npc.transform.position - from.position;
                if (Mathf.Abs(d.y) > MaxVerticalGap) continue;
                d.y = 0f;
                float sqr = d.sqrMagnitude;
                if (sqr <= bestSqr && IsFacing(from, npc.transform.position))
                {
                    bestSqr = sqr;
                    best = npc;
                }
            }
            return best;
        }

        // Back turned or side-on villagers are not talkable, so [E] falls through to the Dermaga boat.
        private static bool IsFacing(Transform from, Vector3 target)
        {
            Vector3 fwd = from.forward;
            fwd.y = 0f;
            Vector3 to = target - from.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return true;
            return Vector3.Dot(fwd.normalized, to.normalized) >= FacingDot;
        }

        // Said when the player swings a tool at a villager. Picked at random, never the same line twice in a row.
        private static readonly string[] HitLines =
        {
            "Aduh! Aku bukan sampah, Nak!",
            "Eh, eh! Yang diserok itu sampahnya, bukan orangnya!",
            "Hei! Aku warga, bukan limbah!",
            "Sakit, Nak! Sampahnya di kali, bukan di kepalaku.",
            "Aku bukan sampah, aku tetanggamu!",
            "Serokanmu salah sasaran tuh!",
            "Lho, lho! Mau dibawa ke Bank Sampah, aku?",
        };
        private static readonly string[] KidHitLines =
        {
            "Aduh! Kakak jahat! Nanti aku bilangin Ibu!",
            "Huaaa! Aku cuma main air, Kak!",
            "Ih, Kakak! Aku bukan sampah!",
            "Sakit tau! Serok sampahnya aja sana!",
        };
        private static readonly string[] PetugasHitLines =
        {
            "Woi! Aku lagi ngangkut sampahmu, lho!",
            "Eh, eh! Petugas kok dipukul, sih?",
            "Aku petugas, bukan kantong sampah!",
        };
        private static readonly string[] SellerHitLines =
        {
            "Aduh! Mau beli es teh, kok penjualnya yang dipukul?",
            "Eits! Aku jual es teh, bukan jual diri ke Pengepul!",
        };
        private static readonly string[] ExcavatorHitLines =
        {
            "Aduh! Aku jadi gepeng kayak kerupuk!",
            "Woi! Ekskavatornya buat sampah, bukan buat aku!",
            "Pipih... aku pipih...",
            "Hei! Aku bukan tanah urukan!",
        };
        private static int lastHitLine = -1;

        /// <summary>
        /// Left click (tool swing) at any character within the tool's reach that the player is aiming at: villagers,
        /// the kids in the water and the drop-box petugas. They stagger and complain. Returns false when nobody was
        /// in reach, so the swing just scoops as usual.
        /// </summary>
        public static bool TryHitNearest(Transform playerTf, bool fromExcavator = false)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State != KaliGameState.Playing || playerTf == null) return false;
            if (fromExcavator) return SquashAllUnderBucket(playerTf);
            KaliNpcInteractable npc = FindForHit(playerTf);
            if (npc == null) return false;
            KaliAmbientNpc body = npc.GetComponent<KaliAmbientNpc>();
            bool kid = body != null && body.role == AmbientNpcRole.Kids;
            npc.Say(PickHitLine(npc.hitOnly ? PetugasHitLines : kid ? KidHitLines : npc.isEsTehSeller ? SellerHitLines : HitLines),
                notify: false); // not a talk: no quest start
            if (body != null) body.PlayAngry(); // JC 7 Dec: shakes a fist at the player
            KaliHitStagger stagger = npc.GetComponent<KaliHitStagger>();
            if (stagger == null) stagger = npc.gameObject.AddComponent<KaliHitStagger>();
            stagger.Stagger(npc.transform.position - playerTf.position); // Wesley 6 Dec: kids stagger like everyone else
            return true;
        }

        // Wesley 7 Dec: the excavator bucket squashes everyone under it, not only the one in the middle: villagers,
        // kids in the water, the drop-box petugas, es teh sellers and the Regu Warga crew. Each goes flat and hops back up.
        private static bool SquashAllUnderBucket(Transform from)
        {
            Vector3 fwd = from.forward;
            fwd.y = 0f;
            fwd.Normalize();
            int hit = 0;
            for (int i = 0; i < Registry.Count; i++)
            {
                KaliNpcInteractable npc = Registry[i];
                KaliAmbientNpc body = npc.GetComponent<KaliAmbientNpc>();
                if (body != null && !body.IsShown) continue;
                if (!UnderBucket(from.position, fwd, npc.transform.position)) continue;
                npc.Say(PickHitLine(ExcavatorHitLines), notify: false);
                SquashFlat(npc.gameObject);
                hit++;
            }
            KaliCrewWorkers crew = KaliCrewWorkers.Instance;
            if (crew != null)
                for (int i = 0; i < crew.ActiveWorkerCount; i++)
                {
                    GameObject worker = crew.GetWorkerObject(i);
                    if (worker == null || !crew.IsWorkerVisible(i) || !UnderBucket(from.position, fwd, worker.transform.position)) continue;
                    SquashFlat(worker);
                    hit++;
                }
            return hit > 0;
        }

        private static bool UnderBucket(Vector3 from, Vector3 fwd, Vector3 at)
        {
            Vector3 d = at - from;
            if (Mathf.Abs(d.y) > ExcavatorVerticalGap) return false;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > ExcavatorHitRange) return false;
            return dist < 1.5f || Vector3.Dot(fwd, d / dist) >= ExcavatorAimDot;
        }

        private static void SquashFlat(GameObject who)
        {
            KaliHitStagger stagger = who.GetComponent<KaliHitStagger>();
            if (stagger == null) stagger = who.AddComponent<KaliHitStagger>();
            stagger.Squash(ExcavatorImpactDelay);
        }

        /// <summary>Speech bubble from outside the talk flow (a quest or helper reaction). Does not fire OnSpoke.</summary>
        public void Speak(string line) => Say(line, notify: false);

        // Best aimed-at character within HitRange (horizontal) and 3 m up or down, scored by angle then distance.
        private static KaliNpcInteractable FindForHit(Transform from) => FindForHit(from, HitRange, MaxVerticalGap);

        private static KaliNpcInteractable FindForHit(Transform from, float range, float verticalGap)
        {
            KaliNpcInteractable best = null;
            float bestScore = float.MaxValue;
            Vector3 fwd = from.forward;
            fwd.y = 0f;
            fwd.Normalize();
            for (int i = 0; i < Registry.Count; i++)
            {
                KaliNpcInteractable npc = Registry[i];
                KaliAmbientNpc body = npc.GetComponent<KaliAmbientNpc>();
                if (body != null && !body.IsShown) continue;
                Vector3 d = npc.transform.position - from.position;
                if (Mathf.Abs(d.y) > verticalGap) continue;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > range) continue;
                float dot = dist < 0.01f ? 1f : Vector3.Dot(fwd, d / dist);
                if (dot < HitAimDot) continue;
                float score = (1f - dot) * 10f + dist;
                if (score < bestScore) { bestScore = score; best = npc; }
            }
            return best;
        }

        private static string PickHitLine(string[] pool)
        {
            int i = Random.Range(0, pool.Length);
            if (pool.Length > 1 && i == lastHitLine) i = (i + 1) % pool.Length;
            lastHitLine = i;
            return pool[i];
        }

        /// <summary>Shows a speech bubble for a custom duration in seconds.</summary>
        public void Say(string line, float duration) => Say(line, notify: true, duration: duration);

        private void Say(string line, bool notify = true, float duration = SpeechSeconds)
        {
            speech = npcName + ": " + line;
            speechUntil = Time.unscaledTime + duration;
            KaliAmbientNpc ambient = GetComponent<KaliAmbientNpc>();
            if (ambient != null) ambient.PlayTalk();
            if (notify) OnSpoke?.Invoke(this, line);
        }

        private void Talk(RiverGameManager gm)
        {
            string line;
            if (isEsTehSeller && !gm.isMonsoonStorm)
            {
                if (gm.TryBuyEsTeh()) line = "Ini es tehnya, segar! (-Rp 5.000, +30 HP)";
                else if (gm.playerHealth >= gm.maxPlayerHealth) line = "Kamu masih segar, Nak. Simpan uangmu.";
                else line = "Uangmu kurang, es teh Rp 5.000.";
            }
            else if (isEsTehSeller)
            {
                line = KaliNpcDialogue.Pick(npcName, "service", "es_teh_storm") ?? PickLine(gm, npcName);
            }
            else
            {
                line = PickLine(gm, npcName);
            }

            Say(line);
        }

        /// <summary>HUD query: the "[E] ..." line for the villager the player is facing, if any.</summary>
        public static bool TryGetPrompt(Transform playerTf, out string prompt)
        {
            prompt = null;
            KaliNpcInteractable npc = playerTf != null ? FindNearest(playerTf) : null;
            if (npc == null) return false;
            KaliAmbientNpc ambient = npc.GetComponent<KaliAmbientNpc>();
            KaliQuestManager quests = KaliQuestManager.Instance;
            string quest = !npc.isEsTehSeller && ambient != null && quests != null ? quests.OfferTitle(ambient.groupId) : null;
            prompt = npc.isEsTehSeller
                ? $"Warung {npc.npcName}\n[E] Es Teh · Rp 5.000 · +{RiverGameManager.EsTehHeal} HP\n[R] Extra Joss · Rp 4.000 · stamina {RiverGameManager.ExtraJossMaxStamina:0} selama 3 menit\n[G] Ikan teri kucing · Rp 1.000"
                : quest != null ? "[E] Terima tugas: " + quest
                : "[E] Bicara dengan " + npc.npcName;
            return true;
        }

        private Transform headBone;

        // Just above the head (and hat), following the head bone so kids and crouching washers get it low too.
        private Vector3 BubbleAnchor()
        {
            if (headBone == null) headBone = transform.Find("VillagerRig/Hips/Spine/Chest/Neck/Head");
            float s = transform.lossyScale.y;
            return headBone != null
                ? headBone.position + Vector3.up * (0.52f * s)
                : transform.position + Vector3.up * (1.95f * s);
        }

        /// <summary>HUD query: everyone speaking right now, with the point above their head.</summary>
        public static void GetSpeech(List<(Vector3 at, string words)> into)
        {
            for (int i = 0; i < Registry.Count; i++)
                if (Registry[i].speechUntil > Time.unscaledTime) into.Add((Registry[i].BubbleAnchor(), Registry[i].speech));
        }
    }
}
