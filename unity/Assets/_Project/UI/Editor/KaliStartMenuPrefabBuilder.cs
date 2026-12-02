using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace KaliRiverSweeper.UI.Editor
{
    /// <summary>
    /// Builds Assets/_Project/UI/Prefabs/Canvas_StartMenu.prefab in the Lembar Kalkir style.
    /// Run via KALI > UI > Build Canvas_StartMenu. Does not touch Main.unity.
    /// </summary>
    public static class KaliStartMenuPrefabBuilder
    {
        private const string PrefabPath = "Assets/_Project/UI/Prefabs/Canvas_StartMenu.prefab";
        private const string LogoPath = "Assets/_Project/Branding/T_Logo_KALI.png";
        private const string HeadingFontPath = "Assets/_Project/UI/Fonts/BarlowCondensed-Bold.ttf";
        private const string MonoFontPath = "Assets/_Project/UI/Fonts/IBMPlexMono-SemiBold.ttf";

        private static readonly Color Paper = new Color32(0xF4, 0xF2, 0xEC, 250);
        private static readonly Color Cream = new Color32(0xEF, 0xEC, 0xE3, 255);
        private static readonly Color Ink = new Color32(0x1E, 0x1F, 0x1D, 255);
        private static readonly Color Dim = new Color32(0x54, 0x53, 0x4E, 255);
        private static readonly Color Teal = new Color32(0x1B, 0x8A, 0x7A, 255);
        private static readonly Color Line = new Color(0.12f, 0.12f, 0.11f, 0.25f);
        private static readonly Color TapeColor = new Color(0.93f, 0.90f, 0.80f, 0.78f);

        [MenuItem("KALI/UI/Build Canvas_StartMenu")]
        public static void Build()
        {
            Font headingFont = AssetDatabase.LoadAssetAtPath<Font>(HeadingFontPath);
            Font monoFont = AssetDatabase.LoadAssetAtPath<Font>(MonoFontPath);
            Texture2D logoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(LogoPath);
            if (headingFont == null) headingFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (monoFont == null) monoFont = headingFont;

            var root = new GameObject("Canvas_StartMenu");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 14; // below KaliHud.Menus [H] guide (15)

            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            root.AddComponent<GraphicRaycaster>();
            var group = root.AddComponent<CanvasGroup>();
            var controller = root.AddComponent<KaliStartMenuController>();

            // Dedicated fly-over camera (no AudioListener; disabled when run starts)
            var camGo = new GameObject("StartMenu_FlyoverCamera");
            camGo.transform.SetParent(root.transform, false);
            var shot1Pos = new Vector3(6.6f, 4.0f, -22.0f);
            var shot1Look = new Vector3(0.6f, 10.0f, -71.3f);
            camGo.transform.position = shot1Pos;
            camGo.transform.rotation = Quaternion.LookRotation((shot1Look - shot1Pos).normalized, Vector3.up);
            var flyCam = camGo.AddComponent<Camera>();
            flyCam.clearFlags = CameraClearFlags.Skybox;
            flyCam.fieldOfView = 52f;
            flyCam.depth = 5f;
            flyCam.nearClipPlane = 0.3f;
            flyCam.farClipPlane = 500f;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.requiresDepthOption = CameraOverrideOption.On;
            camData.requiresColorOption = CameraOverrideOption.On;

            // Subtle left vignette strip so the menu card pops against bright sky/water
            Image scrim = Box("Scrim", root.transform, new Color(0.07f, 0.08f, 0.07f, 0.28f));
            scrim.raycastTarget = false;
            Stretch(scrim.rectTransform);

            // Main Lembar Kalkir card on the left (leaves river fly-over open on center/right)
            RectTransform card = Sheet("MenuCard", root.transform, 500f, 610f);
            card.anchorMin = card.anchorMax = new Vector2(0f, 0.5f);
            card.pivot = new Vector2(0f, 0.5f);
            card.anchoredPosition = new Vector2(84f, 0f);
            Tape(card, 0f, 1f, 44f, 0f, 6f);
            Tape(card, 1f, 0f, -18f, 4f, 36f);

            Text tag = Label("Tag", card, monoFont, 14, Teal, TextAnchor.UpperLeft);
            TL(tag.rectTransform, 36f, 26f, 428f, 22f);
            tag.text = "SURABAYA · SUNGAI KALIMAS";

            if (logoTex != null)
            {
                var logo = new GameObject("Logo_KALI", typeof(RectTransform)).AddComponent<RawImage>();
                logo.transform.SetParent(card, false);
                logo.texture = logoTex;
                logo.raycastTarget = false;
                float logoH = 140f;
                float logoW = logoH * logoTex.width / Mathf.Max(1f, logoTex.height);
                if (logoW > 428f)
                {
                    logoW = 428f;
                    logoH = logoW * logoTex.height / Mathf.Max(1f, logoTex.width);
                }
                TL(logo.rectTransform, 36f, 54f, logoW, logoH);
            }
            else
            {
                Text title = Label("TMP_TitlePlaceholder", card, headingFont, 112, Ink, TextAnchor.UpperLeft);
                TL(title.rectTransform, 34f, 52f, 432f, 118f);
                title.text = "KALI";
            }

            Text subtitle = Label("Subtitle", card, monoFont, 18, Dim, TextAnchor.UpperLeft);
            TL(subtitle.rectTransform, 36f, 198f, 428f, 24f);
            subtitle.text = "INDONESIAN RIVER SWEEPER";

            Image rule = Box("Rule", card, Ink);
            TL(rule.rectTransform, 36f, 230f, 428f, 1.5f);

            Button btnStart = MenuButton(card, "Btn_Start", "Mulai", headingFont, 246f, 428f, true);
            Button btnGuide = MenuButton(card, "Btn_Guide", "Panduan", headingFont, 316f, 428f, false);
            Button btnCredits = MenuButton(card, "Btn_Credits", "Kredit", headingFont, 386f, 428f, false);
            Button btnQuit = MenuButton(card, "Btn_Quit", "Keluar", headingFont, 456f, 428f, false);

            Text footer = Label("Footer", card, monoFont, 13, Dim, TextAnchor.UpperLeft);
            TL(footer.rectTransform, 36f, 548f, 428f, 40f);
            footer.text = "Tekan [Enter] untuk mulai · [H] panduan lengkap";

            // Secondary card for inline Panduan / Kredit
            RectTransform subCard = Sheet("SubCard", root.transform, 560f, 410f);
            subCard.anchorMin = subCard.anchorMax = new Vector2(0f, 0.5f);
            subCard.pivot = new Vector2(0f, 0.5f);
            subCard.anchoredPosition = new Vector2(616f, 0f);
            Tape(subCard, 0f, 1f, 44f, 0f, 6f);

            Text subTitle = Label("SubTitle", subCard, headingFont, 34, Ink, TextAnchor.UpperLeft);
            TL(subTitle.rectTransform, 28f, 24f, 380f, 44f);
            subTitle.text = "PANDUAN SINGKAT";

            Button subClose = SmallButton(subCard, "Btn_Close", "Tutup", monoFont, 412f, 26f, 120f, 36f);

            Image subRule = Box("SubRule", subCard, Line);
            TL(subRule.rectTransform, 28f, 74f, 504f, 1.5f);

            Text subBody = Label("SubBody", subCard, monoFont, 15, Ink, TextAnchor.UpperLeft, wrap: true);
            TL(subBody.rectTransform, 28f, 92f, 504f, 290f);
            subBody.lineSpacing = 1.2f;
            subCard.gameObject.SetActive(false);

            // Wire serialized references cleanly
            var so = new SerializedObject(controller);
            so.FindProperty("canvasGroup").objectReferenceValue = group;
            so.FindProperty("menuCard").objectReferenceValue = card;
            so.FindProperty("subCard").objectReferenceValue = subCard;
            so.FindProperty("subTitle").objectReferenceValue = subTitle;
            so.FindProperty("subBody").objectReferenceValue = subBody;
            so.FindProperty("flyoverCamera").objectReferenceValue = flyCam;
            so.FindProperty("startButton").objectReferenceValue = btnStart;
            so.FindProperty("guideButton").objectReferenceValue = btnGuide;
            so.FindProperty("creditsButton").objectReferenceValue = btnCredits;
            so.FindProperty("quitButton").objectReferenceValue = btnQuit;
            so.FindProperty("subCloseButton").objectReferenceValue = subClose;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Built " + PrefabPath);
        }

        private static RectTransform Sheet(string name, Transform parent, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(w, h);

            Image shadow = Box("Shadow", rt, new Color(0f, 0f, 0f, 0.25f));
            shadow.raycastTarget = false;
            Stretch(shadow.rectTransform, new Vector2(5f, -9f), new Vector2(8f, -5f));

            Image border = Box("Border", rt, Ink);
            border.raycastTarget = false;
            Stretch(border.rectTransform);

            Image paper = Box("Paper", rt, Paper);
            paper.raycastTarget = false;
            Stretch(paper.rectTransform, Vector2.one * 1.5f, Vector2.one * -1.5f);

            return rt;
        }

        private static Button MenuButton(RectTransform parent, string name, string label, Font font, float y, float w, bool primary)
        {
            Image face = Box(name, parent, primary ? Ink : Cream);
            face.raycastTarget = true;
            TL(face.rectTransform, 36f, y, w, 58f);

            Image border = Box("Border", face.transform, Ink);
            border.raycastTarget = false;
            Stretch(border.rectTransform);
            Image inner = Box("Inner", border.transform, primary ? Ink : Cream);
            inner.raycastTarget = false;
            Stretch(inner.rectTransform, Vector2.one * 1.5f, Vector2.one * -1.5f);

            Text txt = Label("Label", face.transform, font, 28, primary ? Paper : Ink, TextAnchor.MiddleCenter);
            Stretch(txt.rectTransform);
            txt.text = label;

            var btn = face.gameObject.AddComponent<Button>();
            btn.targetGraphic = face;
            var colors = btn.colors;
            colors.highlightedColor = primary ? new Color32(0x2E, 0x30, 0x2C, 255) : new Color(0.86f, 0.85f, 0.78f);
            colors.pressedColor = primary ? Teal : new Color(0.74f, 0.73f, 0.66f);
            colors.selectedColor = Color.white;
            btn.colors = colors;
            return btn;
        }

        private static Button SmallButton(RectTransform parent, string name, string label, Font font, float x, float y, float w, float h)
        {
            Image face = Box(name, parent, Cream);
            face.raycastTarget = true;
            TL(face.rectTransform, x, y, w, h);
            Text txt = Label("Label", face.transform, font, 14, Ink, TextAnchor.MiddleCenter);
            Stretch(txt.rectTransform);
            txt.text = label;
            var btn = face.gameObject.AddComponent<Button>();
            btn.targetGraphic = face;
            return btn;
        }

        private static void Tape(RectTransform parent, float ax, float ay, float x, float y, float angle)
        {
            Image tape = Box("Tape", parent, TapeColor);
            tape.raycastTarget = false;
            RectTransform rt = tape.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(76f, 20f);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private static Image Box(string name, Transform parent, Color color)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(parent, false);
            img.color = color;
            return img;
        }

        private static Text Label(string name, Transform parent, Font font, int size, Color color, TextAnchor anchor, bool wrap = false)
        {
            var txt = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            txt.transform.SetParent(parent, false);
            txt.font = font;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = anchor;
            txt.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static void TL(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void Stretch(RectTransform rt, Vector2? min = null, Vector2? max = null)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = min ?? Vector2.zero;
            rt.offsetMax = max ?? Vector2.zero;
        }
    }
}
