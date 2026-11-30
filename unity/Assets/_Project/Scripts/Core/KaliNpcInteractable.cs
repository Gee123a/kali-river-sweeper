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

            speech = npcName + ": " + line;
            speechUntil = Time.unscaledTime + SpeechSeconds;
            KaliAmbientNpc ambient = GetComponent<KaliAmbientNpc>();
            if (ambient != null) ambient.PlayTalk();
            OnSpoke?.Invoke(this, line);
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
            prompt = npc.isEsTehSeller ? "[E] Beli es teh · Rp 5.000"
                : quest != null ? "[E] Terima tugas: " + quest
                : "[E] Bicara dengan " + npc.npcName;
            return true;
        }

        /// <summary>HUD query: everyone speaking right now, with the point above their head.</summary>
        public static void GetSpeech(List<(Vector3 at, string words)> into)
        {
            for (int i = 0; i < Registry.Count; i++)
                if (Registry[i].speechUntil > Time.unscaledTime) into.Add((Registry[i].transform.position + Vector3.up * 2.1f, Registry[i].speech));
        }
    }
}
