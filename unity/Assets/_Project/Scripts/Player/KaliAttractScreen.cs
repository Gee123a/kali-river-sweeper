using KaliRiverSweeper.Core;
using UnityEngine;
using UnityEngine.UI;

namespace KaliRiverSweeper.Player
{
    // Exhibition: while the run is idle-paused (RiverGameManager.IsIdlePaused) a paper card invites the next visitor
    // in, with the goal, five keys and live Gunung progress. Any input resumes the run and the card fades out.
    public class KaliAttractScreen : MonoBehaviour
    {
        private CanvasGroup group;
        private RectTransform card;
        private Text progress, prompt;
        private float shown; // 0..1 eased visibility

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AttachToScene()
        {
            if (FindObjectOfType<KaliAttractScreen>() != null || FindObjectOfType<RiverGameManager>() == null) return;
            new GameObject("KaliAttractScreen").AddComponent<KaliAttractScreen>();
        }

        private void Build()
        {
            KaliHud hud = KaliHud.Instance;
            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font head = hud != null && hud.headingFont != null ? hud.headingFont : fallback;
            Font body = hud != null && hud.subheadFont != null ? hud.subheadFont : head;

            Canvas canvas = Kalkir.NewCanvas("Canvas_KaliAttract", transform, 40); // above HUD and menus
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.alpha = 0f;
            Kalkir.Stretch(Kalkir.Box("Dim", canvas.transform, Kalkir.Fade(Kalkir.Ink, 0.55f)));

            card = Kalkir.At(Kalkir.Sheet("Card", canvas.transform), 0.5f, 0.5f, 0f, 0f, 900f, 640f);
            Line(head, "KALI", 96, 40f, 100f);
            Line(body, "Indonesian River Sweeper", 34, 140f, 44f);
            Line(body, "Gunung sampah mencekik sungai desa. Serok, pilah, dan bersihkan sebelum banjir!\n" +
                       "A trash mountain is choking the village river. Scoop, sort and clear it before it floods!", 26, 200f, 80f, true);
            Line(body, "WASD  jalan / walk     Klik kiri  serok / scoop     E  jual / sell\n" +
                       "1 2 3  ganti alat / tool     M  peta / map     H  semua tombol / all keys", 26, 310f, 80f, true);
            progress = Line(head, "", 36, 420f, 50f);
            prompt = Line(head, "Gerak untuk main  ·  Move to play", 44, 520f, 60f);
            prompt.color = Kalkir.Teal;
        }

        private Text Line(Font font, string text, int size, float y, float h, bool wrap = false)
        {
            Text t = Kalkir.TL(Kalkir.Text("Line", card, font, size, Kalkir.Ink, TextAnchor.MiddleCenter, wrap), 40f, y, 820f, h);
            t.text = text;
            return t;
        }

        private void Update()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            bool show = gm != null && gm.IsIdlePaused && gm.State == KaliGameState.Playing && gm.activeEnding == GameEnding.None;
            if (show && group == null) Build();
            if (group == null) return;

            shown = Mathf.MoveTowards(shown, show ? 1f : 0f, Time.unscaledDeltaTime / 0.25f);
            float eased = shown * shown * (3f - 2f * shown);
            group.alpha = eased;
            card.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, eased); // enter from 0.97, never from 0
            if (!show) return;

            progress.text = $"Gunung Sampah: {Mathf.CeilToInt(gm.gunungSampahHealth * 100f)}% tersisa / left";
            prompt.color = Kalkir.Fade(Kalkir.Teal, 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 3f)); // slow pulse
        }
    }
}
