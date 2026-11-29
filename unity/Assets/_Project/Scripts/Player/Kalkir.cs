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
        public static readonly Color Ink = new Color32(0x1E, 0x1F, 0x1D, 255);
        public static readonly Color Dim = new Color32(0x54, 0x53, 0x4E, 255);
        public static readonly Color Line = new Color32(0xAA, 0xA6, 0x9B, 255);
        public static readonly Color Paper = new Color32(0xF4, 0xF2, 0xEC, 255);
        public static readonly Color Cream = new Color32(0xFF, 0xFA, 0xF0, 255);
        public static readonly Color Track = new Color32(0xDC, 0xDA, 0xD2, 255);
        public static readonly Color Teal = new Color32(0x0F, 0x66, 0x5A, 255);
        public static readonly Color Alarm = new Color32(0xA8, 0x0D, 0x65, 255); // danger only

        private static Sprite square, disc, ring;
        private static Texture2D hatch, dash;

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

        /// <summary>Translucent vellum sheet: offset shadow, paper, ink hairline.</summary>
        public static RectTransform Sheet(string name, Transform parent, float alpha = 0.93f)
        {
            RectTransform root = Node(name, parent);
            Image shadow = Box("Shadow", root, new Color(0.12f, 0.12f, 0.11f, 0.2f));
            Stretch(shadow, 4f, 5f, -4f, -5f);
            Stretch(Box("Paper", root, Fade(Paper, alpha)));
            Border(root, Ink);
            return root;
        }

        public static Image Tape(Transform parent, float ax, float ay, float x, float y, float angle)
        {
            Image tape = Box("Tape", parent, new Color32(0xFD, 0xF8, 0xDE, 0xD0));
            RectTransform rt = tape.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(58f, 18f);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            return tape;
        }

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
