using System;
using UnityEngine;
using UnityEngine.UI;
using KaliRiverSweeper.Audio;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KaliRiverSweeper.Player
{
    /// <summary>
    /// Wesley 7 Dec: a centred "are you sure?" paper with Tidak / Ya, for choices that wipe a run (Permainan baru,
    /// Ulang dari awal). Arrow keys or A/D/W/S move between the two, Enter picks, Esc means Tidak; the mouse works too.
    /// Tidak is chosen first so a stray Enter never deletes a save. Menus behind it skip their own keys while
    /// <see cref="IsBusy"/> is true, including the frame it closes, so the same Enter is not read twice.
    /// </summary>
    public sealed class KaliConfirmDialog : MonoBehaviour
    {
        private static KaliConfirmDialog instance;
        private static int closedFrame = -1;

        private GameObject root;
        private Text titleText, bodyText;
        private Button noButton, yesButton;
        private Image noFace, yesFace;
        private Text noLabel, yesLabel;
        private bool yesChosen;
        private Action onYes;
        private int openedFrame = -1;

        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;
        public static bool IsBusy => IsOpen || Time.frameCount == closedFrame;

        public static void Show(string title, string body, Action yes)
        {
            if (instance == null)
            {
                var go = new GameObject("KaliConfirmDialog");
                go.hideFlags = HideFlags.DontSave; // edit-mode QA opens it too; it must never be saved into the scene
                instance = go.AddComponent<KaliConfirmDialog>();
                instance.Build();
            }
            instance.titleText.text = title;
            instance.bodyText.text = body;
            instance.onYes = yes;
            instance.yesChosen = false;
            instance.openedFrame = Time.frameCount;
            instance.root.SetActive(true);
            instance.Paint();
            KaliCues.Play(KaliCue.PaperOpen);
        }

        private void Build()
        {
            KaliHud hud = FindObjectOfType<KaliHud>();
            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font head = hud != null && hud.headingFont != null ? hud.headingFont : builtin;
            Font mono = hud != null && hud.monoFont != null ? hud.monoFont : builtin;

            Canvas canvas = Kalkir.NewCanvas("Canvas_Confirm", transform, 60); // above the title, pause and HUD menus
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            root = canvas.gameObject;

            Image dim = Kalkir.Box("Dim", canvas.transform, new Color(0.05f, 0.04f, 0.03f, 0.6f));
            dim.raycastTarget = true; // clicks never reach the menu behind
            Kalkir.Stretch(dim);

            const float w = 560f, h = 280f;
            RectTransform sheet = Kalkir.At(Kalkir.Sheet("Sheet", canvas.transform, 0.98f), 0.5f, 0.5f, 0f, 0f, w, h);
            Kalkir.AddPlanks(sheet, 4, 18f, 12f);
            Kalkir.Nail(sheet, 0f, 1f, 14f, -14f, 18f);
            Kalkir.Nail(sheet, 1f, 1f, -14f, -14f, 18f);

            titleText = Kalkir.TL(Kalkir.Text("Title", sheet, head, 40, Kalkir.Ink, TextAnchor.UpperCenter), 0f, 34f, w, 56f);
            bodyText = Kalkir.TL(Kalkir.Text("Body", sheet, mono, 18, Kalkir.Dim, TextAnchor.UpperCenter, true), 40f, 98f, w - 80f, 60f);

            noButton = MakeButton(sheet, "Tidak", 60f, 186f, out noFace, out noLabel, () => Close(false));
            yesButton = MakeButton(sheet, "Ya", w - 60f - 200f, 186f, out yesFace, out yesLabel, () => Close(true));
        }

        private Button MakeButton(RectTransform parent, string label, float x, float y, out Image face, out Text text, Action onClick)
        {
            face = Kalkir.Box(label, parent, Kalkir.Cream);
            face.raycastTarget = true;
            Kalkir.TL(face, x, y, 200f, 58f);
            Kalkir.Border(face.transform, Kalkir.Ink);
            text = Kalkir.Text("Label", face.transform, titleText.font, 30, Kalkir.Ink, TextAnchor.MiddleCenter);
            Kalkir.Stretch(text);
            text.text = label;
            Button button = Kalkir.Clickable(face);
            button.onClick.AddListener(() => onClick());
            return button;
        }

        private void Update()
        {
            if (!IsOpen) return;
            bool move = false, pick = false, cancel = false;
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            if (k != null)
            {
                move = k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame
                    || k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame
                    || k.aKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame
                    || k.wKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame;
                pick = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
                cancel = k.escapeKey.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            move = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow)
                || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow)
                || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.D)
                || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.Tab);
            pick = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
            cancel = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (Time.frameCount == openedFrame) return; // the press that opened it is not also an answer
            if (cancel) Close(false);
            else if (pick) Close(yesChosen);
            else if (move)
            {
                yesChosen = !yesChosen;
                KaliCues.Play(KaliCue.Tick);
                Paint();
            }
        }

        private void Paint()
        {
            noFace.color = yesChosen ? Kalkir.Cream : Kalkir.Ink;
            noLabel.color = yesChosen ? Kalkir.Ink : Kalkir.Cream;
            yesFace.color = yesChosen ? Kalkir.Ink : Kalkir.Cream;
            yesLabel.color = yesChosen ? Kalkir.Cream : Kalkir.Ink;
        }

        private void Close(bool yes)
        {
            root.SetActive(false);
            closedFrame = Time.frameCount;
            KaliCues.Play(KaliCue.PaperClose);
            Action action = onYes;
            onYes = null;
            if (yes) action?.Invoke();
        }

        /// <summary>For tests: answer the open dialog as if Ya or Tidak were pressed.</summary>
        public static void AnswerForTest(bool yes)
        {
            if (IsOpen) instance.Close(yes);
        }
    }
}
