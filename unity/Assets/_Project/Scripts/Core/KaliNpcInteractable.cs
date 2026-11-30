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

        public string npcName = "Warga";
        public bool isEsTehSeller;

        public static event System.Action<KaliNpcInteractable, string> OnSpoke;

        private static readonly List<KaliNpcInteractable> Registry = new List<KaliNpcInteractable>();

        private string speech = string.Empty;
        private float speechUntil = -1f;

        private void OnEnable()
        {
            if (!Registry.Contains(this)) Registry.Add(this);
        }

        private void OnDisable()
        {
            Registry.Remove(this);
            speechUntil = -1f;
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
        private static bool IsFacing(Transform from, Vector3 target) => Facing(from, target) >= FacingDot;

        private static float Facing(Transform from, Vector3 target)
        {
            Vector3 fwd = from.forward;
            fwd.y = 0f;
            Vector3 to = target - from.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return 1f;
            return Vector3.Dot(fwd.normalized, to.normalized);
        }

        // Hits reach any visible villager in front (dot >= 0) within TalkRange; the one most in the view direction wins.
        private static KaliNpcInteractable FindForHit(Transform from)
        {
            KaliNpcInteractable best = null;
            float bestFacing = -1f;
            for (int i = 0; i < Registry.Count; i++)
            {
                KaliNpcInteractable npc = Registry[i];
                KaliAmbientNpc body = npc.GetComponent<KaliAmbientNpc>();
                if (body != null && !body.IsShown) continue;
                Vector3 d = npc.transform.position - from.position;
                if (Mathf.Abs(d.y) > MaxVerticalGap) continue;
                d.y = 0f;
                if (d.sqrMagnitude > TalkRange * TalkRange) continue;
                float facing = Facing(from, npc.transform.position);
                if (facing < -0.01f || facing <= bestFacing) continue; // side-on still counts
                bestFacing = facing;
                best = npc;
            }
            return best;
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
        private static readonly string[] SellerHitLines =
        {
            "Aduh! Mau beli es teh, kok penjualnya yang dipukul?",
            "Eits! Aku jual es teh, bukan jual diri ke Pengepul!",
        };
        private static int lastHitLine = -1;

        /// <summary>
        /// Left click (tool swing) on the villager the player faces within TalkRange: they complain and turn to the player.
        /// Returns false when no villager was in reach, so the swing just scoops as usual.
        /// </summary>
        public static bool TryHitNearest(Transform playerTf)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State != KaliGameState.Playing || playerTf == null) return false;
            KaliNpcInteractable npc = FindForHit(playerTf);
            if (npc == null) return false;
            npc.Say(PickHitLine(npc.isEsTehSeller), notify: false); // not a talk: no quest start
            if (npc.TryGetComponent(out KaliAmbientNpc ambient)) ambient.Flinch(playerTf.position);
            return true;
        }

        /// <summary>Speech bubble from outside the talk flow (e.g. a quest reaction). Does not fire OnSpoke.</summary>
        public void Speak(string line) => Say(line, notify: false);

        public static string PickHitLine(bool seller)
        {
            string[] pool = seller ? SellerHitLines : HitLines;
            int i = Random.Range(0, pool.Length);
            if (pool.Length > 1 && i == lastHitLine) i = (i + 1) % pool.Length;
            lastHitLine = i;
            return pool[i];
        }

        private void Say(string line, bool notify = true)
        {
            speech = npcName + ": " + line;
            speechUntil = Time.unscaledTime + SpeechSeconds;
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
                line = WarungClosedLine;
            }
            else
            {
                line = PickLine(gm, npcName);
            }

            Say(line);
        }

        // [F] at a warung seller: Extra Joss. Nothing is sold during the storm.
        public static bool TryDrinkNearest(Transform playerTf)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State != KaliGameState.Playing || playerTf == null) return false;
            KaliNpcInteractable npc = FindNearest(playerTf);
            if (npc == null || !npc.isEsTehSeller) return false;

            string line;
            if (gm.isMonsoonStorm) line = WarungClosedLine;
            else if (gm.TryBuyExtraJoss()) line = "Ini Extra Joss, Nak! (-Rp 8.000, stamina penuh, +10 HP)";
            else if (gm.playerHealth >= gm.maxPlayerHealth && gm.swimStamina >= gm.maxSwimStamina) line = "Kamu masih kuat, Nak. Simpan uangmu.";
            else line = "Uangmu kurang, Extra Joss Rp 8.000.";
            npc.Say(line);
            return true;
        }

        private const string WarungClosedLine = "Warung tutup, lagi badai.";

        /// <summary>HUD query: the "[E] ..." line for the villager the player is facing, if any.</summary>
        public static bool TryGetPrompt(Transform playerTf, out string prompt)
        {
            prompt = null;
            KaliNpcInteractable npc = playerTf != null ? FindNearest(playerTf) : null;
            if (npc == null) return false;
            KaliAmbientNpc ambient = npc.GetComponent<KaliAmbientNpc>();
            KaliQuestManager quests = KaliQuestManager.Instance;
            RiverGameManager gm = RiverGameManager.Instance;
            bool sellerOpen = npc.isEsTehSeller && gm != null && !gm.isMonsoonStorm;
            string quest = !npc.isEsTehSeller && ambient != null && quests != null ? quests.OfferTitle(ambient.groupId) : null;
            prompt = sellerOpen ? "[E] Es Teh Rp 5.000 · [F] Extra Joss Rp 8.000"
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
