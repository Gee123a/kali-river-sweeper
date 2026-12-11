using KaliRiverSweeper.Core;
using UnityEngine;
using UnityEngine.UI;

namespace KaliRiverSweeper.Player
{
    // Exhibition: while the run is idle-paused the title fly-over shows the live river (KaliStartMenuController) and
    // this draws a slim paper strip over it: logo, goal, live Gunung progress and "Move to play". Any input resumes.
    public class KaliAttractScreen : MonoBehaviour
    {
        private CanvasGroup group;
        private RectTransform strip;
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

            Canvas canvas = Kalkir.NewCanvas("Canvas_KaliAttract", transform, 40);
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.alpha = 0f;

            // Bottom strip, clear of the scenery: 1500 x 170 reference units, 60 above the bottom edge.
            strip = Kalkir.At(Kalkir.Sheet("Strip", canvas.transform, 0.92f), 0.5f, 0f, 0f, 60f, 1500f, 170f);
            Text logo = Kalkir.TL(Kalkir.Text("Logo", strip, head, 84, Kalkir.Ink, TextAnchor.MiddleLeft), 40f, 20f, 260f, 130f);
            logo.text = "KALI";
            Text goal = Kalkir.TL(Kalkir.Text("Goal", strip, body, 26, Kalkir.Ink, TextAnchor.MiddleLeft, true), 300f, 22f, 680f, 80f);
            goal.text = "Bersihkan sungai sebelum kampung banjir.\nClear the river before the village floods.";
            progress = Kalkir.TL(Kalkir.Text("Progress", strip, body, 26, Kalkir.Dim, TextAnchor.MiddleLeft), 300f, 104f, 680f, 44f);
            prompt = Kalkir.TL(Kalkir.Text("Prompt", strip, head, 46, Kalkir.Teal, TextAnchor.MiddleRight, true), 980f, 20f, 480f, 130f);
            prompt.text = "Gerak untuk main\nMove to play";
        }

        private void Update()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            bool show = gm != null && gm.InIdleScenery;
            if (show && group == null) Build();
            if (group == null) return;

            shown = Mathf.MoveTowards(shown, show ? 1f : 0f, Time.unscaledDeltaTime / 0.25f);
            float eased = shown * shown * (3f - 2f * shown);
            group.alpha = eased;
            strip.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, eased); // enter from 0.97, never from 0
            if (!show) return;

            progress.text = $"Gunung Sampah: {Mathf.CeilToInt(gm.gunungSampahHealth * 100f)}% tersisa / left";
            prompt.color = Kalkir.Fade(Kalkir.Teal, 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 3f)); // slow pulse
        }
    }
}
