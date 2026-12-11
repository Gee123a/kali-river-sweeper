using System;
using UnityEngine;
using UnityEngine.UI;

namespace KaliRiverSweeper.Player
{
    /// <summary>
    /// "Lembar Kalkir" UI kit shared by the HUD and the map: colour tokens, vellum sheets, masking tape and the
    /// few generated sprites. All uGUI, built from code, in 1920x1080 reference units with a top-left origin.
    /// </summary>
    public static class Kalkir
    {
        public static readonly Color Ink = new Color32(0x2A, 0x1A, 0x0E, 255);      // warm wood-ink (#2A1A0E)
        public static readonly Color Dim = new Color32(0x5E, 0x4B, 0x3C, 255);
        public static readonly Color Line = new Color32(0xB5, 0xA8, 0x90, 255);
        public static readonly Color Paper = new Color32(0xE6, 0xDD, 0xC8, 255);    // aged paper (#E6DDC8)
        public static readonly Color Cream = new Color32(0xF0, 0xE8, 0xD6, 255);
        public static readonly Color WoodText = new Color32(0xF3, 0xE6, 0xC9, 255); // cream text on wood (#F3E6C9)
        public static readonly Color Track = new Color32(0x3A, 0x2B, 0x20, 255);
        public static readonly Color Teal = new Color32(0x1B, 0x6B, 0x63, 255);     // kampung teal (#1B6B63)
        public static readonly Color HpRed = new Color32(0xCE, 0x4A, 0x3E, 255);    // red HP tabs
        public static readonly Color Alarm = new Color32(0xA8, 0x0D, 0x65, 255);    // danger only

        private static Sprite square, disc, ring;
        private static Sprite woodBoard, woodPaper, woodSign, woodRack, woodNail;
        private static Texture2D hatch, dash;

        public static Sprite WoodBoard => woodBoard;
        public static Sprite WoodPaper => woodPaper;
        public static Sprite WoodSign => woodSign;
        public static Sprite WoodRack => woodRack;
        public static Sprite WoodNail => woodNail;

        public static void InitWoodKit(Sprite board, Sprite paper, Sprite sign, Sprite rack, Sprite nail)
        {
            if (board != null) woodBoard = board;
            if (paper != null) woodPaper = paper;
            if (sign != null) woodSign = sign;
            if (rack != null) woodRack = rack;
            if (nail != null) woodNail = nail;
            // ponytail: callers passing nulls (start menu, minimap) borrow KaliHud's scene-assigned sprites,
            // since the AssetDatabase fallback below only exists in the Editor, not in builds.
            if (woodBoard == null || woodPaper == null || woodSign == null || woodRack == null || woodNail == null)
            {
                KaliHud hud = UnityEngine.Object.FindObjectOfType<KaliHud>(true);
                if (hud != null)
                {
                    if (woodBoard == null) woodBoard = hud.woodBoard;
                    if (woodPaper == null) woodPaper = hud.woodPaper;
                    if (woodSign == null) woodSign = hud.woodSign;
                    if (woodRack == null) woodRack = hud.woodRack;
                    if (woodNail == null) woodNail = hud.woodNail;
                }
            }
#if UNITY_EDITOR
            const string dir = "Assets/_Project/Branding/HUD/";
            if (woodBoard == null) woodBoard = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(dir + "T_HUD_Board.png");
            if (woodPaper == null || woodPaper.name == "T_HUD_Paper")
                woodPaper = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/UI/Sprites/T_HUD_Paper_Clean.png")
                    ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(dir + "T_HUD_Paper.png");
            if (woodSign == null) woodSign = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(dir + "T_HUD_Sign.png");
            if (woodRack == null) woodRack = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(dir + "T_HUD_Rack.png");
            if (woodNail == null) woodNail = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(dir + "T_HUD_Nail.png");
#endif
        }

        public static Color Fade(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

        public static Sprite Square => square != null ? square : square = MakeSprite(4, (u, v) => 1f);
        public static Sprite Disc => disc != null ? disc : disc = MakeSprite(128, (u, v) => Mathf.Clamp01((1f - new Vector2(u, v).magnitude) * 64f));

        public static Sprite Ring => ring != null ? ring : ring = MakeSprite(128, (u, v) =>
        {
            float r = new Vector2(u, v).magnitude;
            return Mathf.Clamp01((1f - r) * 64f) * Mathf.Clamp01((r - 0.86f) * 64f);
        });

        /// <summary>Seamless 45-degree hatch, 6 px period.</summary>
        public static Texture2D Hatch => hatch != null ? hatch : hatch = Tile(6, 6, (x, y) => (x + y) % 6 < 2);

        /// <summary>Horizontal dashes, 6 px on, 4 px off.</summary>
        public static Texture2D Dash => dash != null ? dash : dash = Tile(10, 1, (x, y) => x < 6);

        private static Texture2D Tile(int w, int h, Func<int, int, bool> on)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = on(x, y) ? Color.white : Color.clear;
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        public static Sprite MakeSprite(int size, Func<float, float, float> alpha)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = new Color(1f, 1f, 1f, alpha((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f));
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Canvas NewCanvas(string name, Transform parent, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        /// <summary>Mouse-only button: it never stays selected, so Enter or WASD cannot press it again.</summary>
        public static Button Clickable(Component face)
        {
            var button = face.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        public static RectTransform Node(string name, Transform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Anchor and pivot both at (ax, ay); position and size in reference units.</summary>
        public static T At<T>(T item, float ax, float ay, float x, float y, float w, float h) where T : Component
        {
            var rt = (RectTransform)item.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(ax, ay);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return item;
        }

        /// <summary>Top-left coordinates inside a parent, y downwards (like the mockup's CSS).</summary>
        public static T TL<T>(T item, float x, float y, float w, float h) where T : Component => At(item, 0f, 1f, x, -y, w, h);

        public static void Stretch(Component item, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            var rt = (RectTransform)item.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static Image Image(string name, Transform parent, Sprite sprite, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image Box(string name, Transform parent, Color color) => Image(name, parent, Square, color);

        public static RawImage Raw(string name, Transform parent, Texture texture, Color color)
        {
            var raw = new GameObject(name, typeof(RectTransform)).AddComponent<RawImage>();
            raw.transform.SetParent(parent, false);
            raw.texture = texture;
            raw.color = color;
            raw.raycastTarget = false;
            return raw;
        }

        /// <summary>Four hairlines around the parent. Returns their root so the colour can be changed together.</summary>
        public static RectTransform Border(Transform parent, Color color, float width = 1f, float inset = 0f)
        {
            RectTransform root = Node("Border", parent);
            Stretch(root, inset, inset, inset, inset);
            for (int side = 0; side < 4; side++)
            {
                Image line = Box("Edge" + side, root, color);
                RectTransform rt = line.rectTransform;
                bool horizontal = side < 2;
                rt.anchorMin = horizontal ? new Vector2(0f, side == 0 ? 1f : 0f) : new Vector2(side == 2 ? 0f : 1f, 0f);
                rt.anchorMax = horizontal ? new Vector2(1f, side == 0 ? 1f : 0f) : new Vector2(side == 2 ? 0f : 1f, 1f);
                rt.pivot = horizontal ? new Vector2(0.5f, side == 0 ? 1f : 0f) : new Vector2(side == 2 ? 0f : 1f, 0.5f);
                rt.sizeDelta = horizontal ? new Vector2(0f, width) : new Vector2(width, 0f);
                rt.anchoredPosition = Vector2.zero;
            }
            return root;
        }

        public static void Tint(RectTransform border, Color color)
        {
            foreach (Image edge in border.GetComponentsInChildren<Image>(true)) edge.color = color;
        }

        /// <summary>Dashed outline for a box of fixed size.</summary>
        public static RectTransform DashedBorder(Transform parent, float w, float h, Color color, float width)
        {
            RectTransform root = Node("Dashed", parent);
            Stretch(root);
            for (int side = 0; side < 4; side++)
            {
                bool horizontal = side < 2;
                float length = horizontal ? w : h;
                RawImage line = Raw("Dash" + side, root, Dash, color);
                line.uvRect = new Rect(0f, 0f, length / 10f, 1f);
                float x = side == 3 ? w - width : 0f, y = side == 1 ? h - width : 0f;
                if (horizontal) TL(line, 0f, y, w, width);
                else
                {
                    TL(line, x, 0f, h, width);
                    line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                    line.rectTransform.anchoredPosition = new Vector2(x + width, 0f);
                }
            }
            return root;
        }

        public static Text Text(string name, Transform parent, Font font, int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = false)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = font;
            text.fontSize = size;
            text.alignment = anchor;
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Paper note (T_HUD_Paper sliced when loaded, or vellum fallback) with soft shadow.</summary>
        public static RectTransform Sheet(string name, Transform parent, float alpha = 0.96f)
        {
            InitWoodKit(null, null, null, null, null);
            RectTransform root = Node(name, parent);
            Image shadow = Box("Shadow", root, new Color(0.08f, 0.05f, 0.03f, 0.28f));
            Stretch(shadow, 4f, 5f, -4f, -5f);
            if (woodPaper != null)
            {
                Image paper = Image("Paper", root, woodPaper, new Color(1f, 1f, 1f, alpha));
                paper.type = UnityEngine.UI.Image.Type.Sliced;
                Stretch(paper, -10f, -8f, -10f, -8f);
            }
            else
            {
                Stretch(Box("Paper", root, Fade(Paper, alpha)));
                Border(root, Ink);
            }
            return root;
        }

        /// <summary>Stacks 1..N sliced T_HUD_Board planks behind a container (inserted at index 0).</summary>
        public static RectTransform AddPlanks(Transform parent, int count, float bleedX = 14f, float bleedY = 8f)
        {
            InitWoodKit(null, null, null, null, null);
            RectTransform holder = Node("Planks", parent);
            holder.SetAsFirstSibling();
            Stretch(holder, -bleedX, -bleedY, -bleedX, -bleedY);
            for (int i = 0; i < count; i++)
            {
                Image plank = woodBoard != null
                    ? Image("Plank" + i, holder, woodBoard, Color.white)
                    : Box("Plank" + i, holder, new Color32(0x8C, 0x60, 0x39, 255));
                if (woodBoard != null) plank.type = UnityEngine.UI.Image.Type.Sliced;
                RectTransform prt = plank.rectTransform;
                float y0 = 1f - (float)(i + 1) / count;
                float y1 = 1f - (float)i / count;
                prt.anchorMin = new Vector2(0f, y0);
                prt.anchorMax = new Vector2(1f, y1);
                prt.offsetMin = new Vector2(0f, -2f);
                prt.offsetMax = new Vector2(0f, 2f);
            }
            return holder;
        }

        /// <summary>Single hanging T_HUD_Sign wooden board.</summary>
        public static RectTransform WoodSignPanel(string name, Transform parent)
        {
            InitWoodKit(null, null, null, null, null);
            RectTransform root = Node(name, parent);
            Image img = woodSign != null
                ? Image("Sign", root, woodSign, Color.white)
                : Box("Sign", root, new Color32(0x8C, 0x60, 0x39, 255));
            Stretch(img);
            return root;
        }

        /// <summary>Spare nail pin (T_HUD_Nail) replacing masking tape.</summary>
        public static Image Nail(Transform parent, float ax, float ay, float x, float y, float size = 18f)
        {
            InitWoodKit(null, null, null, null, null);
            Image nail = woodNail != null
                ? Image("Nail", parent, woodNail, Color.white)
                : Image("Nail", parent, Disc, new Color32(0x4A, 0x48, 0x45, 255));
            RectTransform rt = nail.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(size, size);
            return nail;
        }

        public static Image Tape(Transform parent, float ax, float ay, float x, float y, float angle) =>
            Nail(parent, ax, ay, x, y, 18f);

        public static string Rp(int amount) =>
            "Rp " + amount.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.');

        public static string Metres(float value, string format = "0.00") =>
            value.ToString(format, System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{s / 60:00}:{s % 60:00}";
        }
    }
}
