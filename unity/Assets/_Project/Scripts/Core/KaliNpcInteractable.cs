using System.Collections.Generic;
using UnityEngine;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// [E] talk to a kampung villager. Picks a state-based line, optionally sells es teh,
    /// and draws a fallback IMGUI speech box and "[E] Bicara" prompt.
    /// ponytail: IMGUI fallback only; a real UI can subscribe to OnSpoke.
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
        private static KaliPlayerController player;
        private static float nextPlayerLookup;
        private static Camera cachedCamera;
        private static GUIStyle bubbleStyle;

        private readonly GUIContent speechContent = new GUIContent();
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

        public static string PickLine(RiverGameManager gm)
        {
            if (gm.isMonsoonStorm) return "Cepat naik! Banjir!";
            if (gm.communityTrust < 30) return "Jangan buang limbah ke Pengepul lagi ya.";
            if (gm.waterClarity < 0.4f) return "Bau sekali sungainya...";
            if (gm.communityTrust >= 70) return "Ini dia pahlawan kali kita.";
            return "Airnya mulai jernih, Nak!";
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
            else
            {
                line = PickLine(gm);
            }

            speechContent.text = npcName + ": " + line;
            speechUntil = Time.unscaledTime + SpeechSeconds;
            KaliAmbientNpc ambient = GetComponent<KaliAmbientNpc>();
            if (ambient != null) ambient.PlayTalk();
            OnSpoke?.Invoke(this, line);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || KaliMinimap.IsExpanded) return;

            if (bubbleStyle == null)
            {
                bubbleStyle = new GUIStyle(GUI.skin.box) { fontSize = 16, wordWrap = true };
                bubbleStyle.normal.textColor = Color.white;
            }

            if (speechUntil > Time.unscaledTime) DrawSpeechBubble();
            if (IsPromptTarget()) DrawPrompt();
        }

        private void DrawSpeechBubble()
        {
            Camera cam = GetCamera();
            if (cam == null) return;

            Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * 2.1f);
            if (sp.z <= 0f) return;

            float w = Mathf.Min(bubbleStyle.CalcSize(speechContent).x + 12f, 320f);
            float h = bubbleStyle.CalcHeight(speechContent, w) + 4f;
            GUI.Box(new Rect(sp.x - w * 0.5f, Screen.height - sp.y - h, w, h), speechContent, bubbleStyle);
        }

        private bool IsPromptTarget()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State != KaliGameState.Playing) return false;

            if (player == null && Time.unscaledTime >= nextPlayerLookup)
            {
                player = FindObjectOfType<KaliPlayerController>();
                nextPlayerLookup = Time.unscaledTime + 1f;
            }
            if (player == null || player.IsInBoat || player.IsSwimming || player.HasNearbyHub) return false;

            return FindNearest(player.transform) == this;
        }

        private void DrawPrompt()
        {
            KaliAmbientNpc ambient = GetComponent<KaliAmbientNpc>();
            KaliQuestManager quests = KaliQuestManager.Instance;
            string quest = !isEsTehSeller && ambient != null && quests != null ? quests.OfferTitle(ambient.groupId) : null;
            string label = isEsTehSeller ? "[E] Beli Es Teh Rp 5.000"
                : quest != null ? "[E] Terima tugas: " + quest
                : "[E] Bicara dengan " + npcName;
            KaliFieldGuideOverlay.DrawPrompt(label);
        }

        private static Camera GetCamera()
        {
            if (cachedCamera == null) cachedCamera = Camera.main;
            return cachedCamera;
        }
    }
}
