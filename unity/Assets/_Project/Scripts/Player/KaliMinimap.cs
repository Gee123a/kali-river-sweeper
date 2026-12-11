using System;
using System.Collections.Generic;
using KaliRiverSweeper.Audio;
using UnityEngine;
using UnityEngine.UI;
using KaliRiverSweeper.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KaliRiverSweeper.Player
{
    /// <summary>
    /// Player-centred, heading-up river field sheet in the HUD's "Lembar Kalkir" style (vellum, ink contour lines,
    /// seal pins, masking tape), painted from the baked layout with no extra camera. [N] steps the small map zoom,
    /// [M] grows it into the big map where the wheel or [-]/[=] zoom. Every change is animated.
    /// </summary>
    public sealed class KaliMinimap : MonoBehaviour
    {
        public enum Kind { House, Warung, Station, Bridge, Jetty }

        [Serializable]
        public struct Footprint
        {
            public Kind kind;
            public Vector2 center, halfSize; // world XZ metres
            public float yaw;
            public Color color;
        }

        [Serializable]
        public struct PathLine
        {
            public Vector2 a, b;
            public float halfWidth;
        }

        // Baked by KaliMinimapSetup.
        public Footprint[] footprints = new Footprint[0];
        public PathLine[] paths = new PathLine[0];
        public Vector2[] mountains = new Vector2[0];
        public float gateZ = 76f;
        public Font headingFont; // Barlow Condensed
        public Font monoFont;    // IBM Plex Mono

        public static bool IsExpanded { get; private set; }

        private static readonly Rect World = new Rect(-75f, -100f, 150f, 200f);
        private const float PxPerMetre = 6f;
        private static readonly Vector2 SmallSize = new Vector2(300f, 240f), BigSize = new Vector2(1120f, 880f);
        private const float OpenSeconds = 0.35f;
        private const float MinRadius = 18f, MaxRadius = 110f;
        private static readonly float[] SmallRadii = { 30f, 50f, 85f };
        private const float SmallTilt = -0.6f;

        // HUD tokens (docs/HUD_SPEC_NIKI.md).
        private static readonly Color Ink = new Color32(0x1E, 0x1F, 0x1D, 255);
        private static readonly Color InkSoft = new Color32(0x54, 0x53, 0x4E, 255);
        private static readonly Color Vellum = new Color32(0xF4, 0xF2, 0xEC, 255);
        private static readonly Color Track = new Color32(0xDC, 0xDA, 0xD2, 255);
        private static readonly Color Teal = new Color32(0x1B, 0x8A, 0x7A, 255);
        private static readonly Color TealInk = new Color32(0x0F, 0x66, 0x5A, 255);
        private static readonly Color SealNormal = new Color32(0x15, 0x80, 0x3D, 255);
        private static readonly Color SealMedical = new Color32(0xA1, 0x4A, 0x06, 255);
        private static readonly Color SealBio = new Color32(0x7E, 0x22, 0xCE, 255);
        private static readonly Color SealPengepul = new Color32(0x8A, 0x5A, 0x12, 255);
        private static readonly Color SealKopdes = new Color32(0xB4, 0x53, 0x09, 255);

        private sealed class Pin
        {
            public RectTransform rt;
            public Vector3 world;
            public bool clamp, pulse, lettering;
        }

        private readonly List<Pin> pins = new List<Pin>();
        private readonly List<Pin> questPins = new List<Pin>();
        private readonly List<Vector3> questSpots = new List<Vector3>();
        private Pin objectivePin;
        private Canvas canvas;
        private CanvasGroup group, legend;
        private Image dim;
        private RectTransform sheet, window, pinLayer, compass, needle, hint, titleTag, openTag;
        private Text hintText, mountainText;
        private RawImage map;
        private Texture2D mapTexture;
        private Sprite disc, ring, arrow, cone, square;
        private KaliPlayerController player;
        private Camera cam;
        private int smallStep = 1;
        private float bigRadius = 65f, radius = 50f, radiusVelocity, open;
        private float nextPlayerLookup;

        private void Start()
        {
            Build();
        }

        private void OnDisable() => IsExpanded = false;

        private void OnDestroy()
        {
            if (mapTexture != null) Destroy(mapTexture);
        }

        // ---------------------------------------------------------------- painting

        /// <summary>Public so edit-mode QA can render the map without Play Mode.</summary>
        public Texture2D Paint()
        {
            int w = Mathf.RoundToInt(World.width * PxPerMetre), h = Mathf.RoundToInt(World.height * PxPerMetre);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float z = World.yMin + (y + 0.5f) / PxPerMetre;
                float mapY = z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
                float cx = (RiverMath.RiverCenterMapX(mapY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
                float hw = RiverMath.RiverHalfWidthMap(mapY) * RiverMath.MapScale;
                bool river = mapY >= 110f; // runs on past the gate and fades into the paper
                for (int x = 0; x < w; x++)
                {
                    float wx = World.xMin + (x + 0.5f) / PxPerMetre;
                    // Tracing-paper ground: fine grain over faint warm blotches.
                    float grain = (Mathf.PerlinNoise(wx * 2.7f + 40f, z * 2.7f + 17f) - 0.5f) * 0.045f;
                    float blotch = (Mathf.PerlinNoise(wx * 0.045f + 5f, z * 0.045f + 9f) - 0.5f) * 0.055f;
                    Color c = new Color(Vellum.r + grain + blotch, Vellum.g + grain + blotch * 0.85f, Vellum.b + grain + blotch * 0.55f, 1f);

                    float wobble = (Mathf.PerlinNoise(wx * 0.22f + 71f, z * 0.22f + 13f) - 0.5f) * 1.1f; // hand-drawn tremor
                    float edge = Mathf.Abs(wx - cx) + wobble * 0.55f - hw;                                 // < 0 inside the water
                    if (river && edge <= 0f)
                    {
                        float depth = Mathf.Clamp01(1f + edge / hw); // 0 mid-channel .. 1 at the bank
                        c = Mix(c, Teal, Mathf.Lerp(0.17f, 0.40f, depth * depth));
                        // Flow contours that follow the channel, like the old canal sheet.
                        float flow = Mathf.Max(Stroke(depth * hw - hw * 0.36f, 0.17f), Stroke(depth * hw - hw * 0.69f, 0.13f));
                        c = Mix(c, TealInk, flow * 0.55f);
                    }
                    else
                    {
                        if (river)
                        {
                            float bankLines = Mathf.Max(Stroke(edge - 2.6f - wobble, 0.15f) * 0.34f,
                                Mathf.Max(Stroke(edge - 6.8f - wobble * 1.8f, 0.13f) * 0.22f, Stroke(edge - 12.5f - wobble * 2.6f, 0.12f) * 0.14f));
                            c = Mix(c, Ink, bankLines);
                        }
                        float field = Mathf.PerlinNoise(wx * 0.028f + 21f, z * 0.028f + 33f) * 11f;
                        float slope = Mathf.Abs(Mathf.PerlinNoise((wx + 0.5f) * 0.028f + 21f, z * 0.028f + 33f) * 11f - field)
                                    + Mathf.Abs(Mathf.PerlinNoise(wx * 0.028f + 21f, (z + 0.5f) * 0.028f + 33f) * 11f - field);
                        float away = river ? Mathf.Clamp01((edge - 14f) / 8f) : 1f;
                        float iso = Stroke(Mathf.Abs(field - Mathf.Round(field)) / Mathf.Max(0.004f, slope * 2f), 0.12f);
                        c = Mix(c, InkSoft, iso * 0.30f * away);
                    }
                    // Calligraphic bank: one ink stroke whose width swells and thins.
                    if (river) c = Mix(c, Ink, Stroke(edge, 0.20f + Mathf.PerlinNoise(wx * 0.11f, z * 0.11f) * 0.42f) * 0.92f);
                    px[y * w + x] = c;
                }
            }

            foreach (Vector2 m in mountains) Hill(px, w, h, m, 11f);
            foreach (PathLine p in paths) Dashes(px, w, h, p.a, p.b, Mathf.Min(0.28f, p.halfWidth));
            foreach (Footprint f in footprints) Building(px, w, h, f);

            float gateY = gateZ / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
            float gx = (RiverMath.RiverCenterMapX(gateY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
            float gw = RiverMath.RiverHalfWidthMap(gateY) * RiverMath.MapScale;
            foreach (float dz in new[] { -0.75f, 0.75f }) Box(px, w, h, new Vector2(gx, gateZ + dz), new Vector2(gw + 1.2f, 0.22f), 0f, Ink);
            for (float s = -1f; s <= 1.01f; s += 0.4f) Box(px, w, h, new Vector2(gx + s * gw, gateZ), new Vector2(0.45f, 1.7f), 0f, Ink);

            // The drawing fades into blank paper, so zooming out never shows a hard texture edge.
            const float Fade = 16f * PxPerMetre;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float border = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    if (border < Fade) px[y * w + x] = Mix(Vellum, px[y * w + x], Mathf.SmoothStep(0f, 1f, border / Fade));
                }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, name = "KaliMapPaint" };
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // Coverage of a stroke of half width `half` metres at signed distance d, antialiased by one texel.
        private static float Stroke(float d, float half) => Mathf.Clamp01((half - Mathf.Abs(d)) * PxPerMetre + 0.5f);

        private static Color Mix(Color a, Color b, float t) => new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, 1f);

        private static void Blend(Color[] px, int i, Color c)
        {
            Color b = px[i];
            px[i] = new Color(Mathf.Lerp(b.r, c.r, c.a), Mathf.Lerp(b.g, c.g, c.a), Mathf.Lerp(b.b, c.b, c.a), 1f);
        }

        private static void ForPixels(int w, int h, Vector2 min, Vector2 max, Action<int, Vector2> paint)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt((min.x - World.xMin) * PxPerMetre));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt((max.x - World.xMin) * PxPerMetre));
            int y0 = Mathf.Max(0, Mathf.FloorToInt((min.y - World.yMin) * PxPerMetre));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt((max.y - World.yMin) * PxPerMetre));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    paint(y * w + x, new Vector2(World.xMin + (x + 0.5f) / PxPerMetre, World.yMin + (y + 0.5f) / PxPerMetre));
        }

        private static void Box(Color[] px, int w, int h, Vector2 center, Vector2 half, float yaw, Color color)
        {
            Local(px, w, h, center, half, yaw, (i, l) => Blend(px, i, color));
        }

        // Paints every texel inside a rotated rectangle, passing its position in the rectangle's own frame.
        private static void Local(Color[] px, int w, int h, Vector2 center, Vector2 half, float yaw, Action<int, Vector2> paint)
        {
            float rad = yaw * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            Vector2 reach = Vector2.one * half.magnitude;
            ForPixels(w, h, center - reach, center + reach, (i, p) =>
            {
                Vector2 d = p - center;
                // Unity yaw turns +Z toward +X, so this is the inverse rotation into the box frame.
                var l = new Vector2(d.x * cos - d.y * sin, d.x * sin + d.y * cos);
                if (Mathf.Abs(l.x) <= half.x && Mathf.Abs(l.y) <= half.y) paint(i, l);
            });
        }

        // Surveyor's building symbol: pale wash, inked outline, hatching for public buildings, planks for decks.
        private static void Building(Color[] px, int w, int h, Footprint f)
        {
            bool deck = f.kind == Kind.Bridge || f.kind == Kind.Jetty;
            float wash = deck ? 0.30f : f.kind == Kind.Warung ? 0.62f : f.kind == Kind.Station ? 0.10f : 0.34f;
            Color tint = f.kind == Kind.Station ? Ink : f.color;
            bool longX = f.halfSize.x >= f.halfSize.y;
            Local(px, w, h, f.center, f.halfSize, f.yaw, (i, l) =>
            {
                Color c = Mix(Mix(px[i], Track, 0.65f), tint, wash);
                float border = Mathf.Min(f.halfSize.x - Mathf.Abs(l.x), f.halfSize.y - Mathf.Abs(l.y));
                if (f.kind == Kind.Station && Stroke(Mathf.Repeat(l.x + l.y, 1.5f) - 0.75f, 0.13f) > 0f) c = Mix(c, Ink, 0.45f);
                if (deck && Stroke(Mathf.Repeat(longX ? l.x : l.y, 1.1f) - 0.55f, 0.09f) > 0f) c = Mix(c, Ink, 0.55f);
                if (f.kind == Kind.House && (longX ? Mathf.Abs(l.y) : Mathf.Abs(l.x)) < 0.14f) c = Mix(c, Ink, 0.55f); // roof ridge
                if (border < 0.32f) c = Mix(c, Ink, 0.88f);
                px[i] = c;
            });
        }

        // Footpaths as dashed ink.
        private static void Dashes(Color[] px, int w, int h, Vector2 a, Vector2 b, float half)
        {
            Vector2 ab = b - a, pad = Vector2.one * (half + 0.2f);
            float length = Mathf.Max(0.01f, ab.magnitude);
            ForPixels(w, h, Vector2.Min(a, b) - pad, Vector2.Max(a, b) + pad, (i, p) =>
            {
                float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / (length * length));
                if (Mathf.Repeat(k * length, 2.4f) > 1.45f) return;
                float on = Stroke((p - a - ab * k).magnitude, half);
                if (on > 0f) px[i] = Mix(px[i], InkSoft, on * 0.75f);
            });
        }

        // The trash mountain as a topographic hill: nested irregular rings, 45-degree load hatching, litter flecks.
        private static void Hill(Color[] px, int w, int h, Vector2 center, float r)
        {
            var random = new System.Random(Mathf.RoundToInt(center.x * 31f + center.y));
            ForPixels(w, h, center - Vector2.one * r * 1.2f, center + Vector2.one * r * 1.2f, (i, p) =>
            {
                float d = (p - center).magnitude + (Mathf.PerlinNoise(p.x * 0.3f, p.y * 0.3f) - 0.5f) * 4f;
                if (d > r) return;
                Color c = Mix(px[i], Track, 0.7f);
                if (Stroke(Mathf.Repeat(p.x + p.y, 1.4f) - 0.7f, 0.11f) > 0f) c = Mix(c, Ink, 0.42f);
                float rings = Mathf.Max(Stroke(d - r + 0.35f, 0.35f), Mathf.Max(Stroke(d - r * 0.66f, 0.2f), Stroke(d - r * 0.34f, 0.2f)));
                c = Mix(c, Ink, rings * 0.85f);
                if (random.NextDouble() < 0.018) c = Color.HSVToRGB((float)random.NextDouble(), 0.5f, 0.7f);
                px[i] = c;
            });
        }

        // ---------------------------------------------------------------- UI

        private void Build()
        {
            if (canvas != null) return;
            Kalkir.InitWoodKit(null, null, null, null, null);
            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (headingFont == null) headingFont = fallback;
            if (monoFont == null) monoFont = fallback;
            square = MakeSprite(4, (u, v) => 1f);
            disc = MakeSprite(128, (u, v) => Mathf.Clamp01((1f - new Vector2(u, v).magnitude) * 64f));
            ring = MakeSprite(128, (u, v) =>
            {
                float r = new Vector2(u, v).magnitude;
                return Mathf.Clamp01((1f - r) * 64f) * Mathf.Clamp01((r - 0.9f) * 64f);
            });
            arrow = MakeSprite(64, (u, v) => v < 0.9f && v > -0.8f && Mathf.Abs(u) < (0.9f - v) * 0.45f && v > -0.8f + (0.45f - Mathf.Abs(u)) * 0.7f ? 1f : 0f);
            cone = MakeSprite(128, (u, v) =>
            {
                float r = new Vector2(u, v).magnitude;
                return v > 0f && Mathf.Abs(u) < v * 0.62f && r < 1f ? (1f - r) : 0f; // sightline fan fading out
            });
            mapTexture = Paint();

            var go = new GameObject("Canvas_Minimap");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 11; // above the HUD, below the report and the shop
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            dim = NewImage("Dim", go.transform, null, Color.clear);
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.sizeDelta = Vector2.zero;

            // The paper sheet: soft shadow, 1.5 px ink rule, vellum margin, then the map window.
            sheet = NewSheet("Sheet", go.transform);
            Image windowImage = NewImage("Window", sheet, square, Vellum);
            windowImage.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            window = windowImage.rectTransform;
            map = new GameObject("Map", typeof(RectTransform)).AddComponent<RawImage>();
            map.transform.SetParent(window, false);
            map.texture = mapTexture;
            map.raycastTarget = false;
            NewImage("Sightline", window, cone, new Color(Teal.r, Teal.g, Teal.b, 0.75f)).rectTransform.sizeDelta = Vector2.one * 190f;
            pinLayer = new GameObject("Pins", typeof(RectTransform)).GetComponent<RectTransform>();
            pinLayer.SetParent(window, false);
            NewImage("PlayerInk", window, arrow, Ink).rectTransform.sizeDelta = Vector2.one * 40f;
            Image chevron = NewImage("Player", window, arrow, new Color32(0x06, 0xB6, 0xD4, 255));
            chevron.rectTransform.sizeDelta = Vector2.one * 28f;
            chevron.rectTransform.anchoredPosition = new Vector2(0f, -1f);
            Image rule = NewImage("InnerRule", sheet, MakeFrameSprite(), new Color(Ink.r, Ink.g, Ink.b, 0.8f));
            rule.type = Image.Type.Sliced;

            // Compass rose: a needle that always points to world north.
            compass = NewImage("Compass", sheet, disc, Ink).rectTransform;
            compass.sizeDelta = Vector2.one * 46f;
            NewImage("Face", compass, disc, Vellum).rectTransform.sizeDelta = Vector2.one * 43f;
            NewImage("Ring", compass, ring, InkSoft).rectTransform.sizeDelta = Vector2.one * 36f;
            needle = new GameObject("Needle", typeof(RectTransform)).GetComponent<RectTransform>();
            needle.SetParent(compass, false);
            Image tip = NewImage("Tip", needle, arrow, Ink);
            tip.rectTransform.sizeDelta = new Vector2(15f, 22f);
            tip.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            Text north = NewText("U", needle, headingFont, 15, Ink);
            north.text = "U";
            north.rectTransform.anchoredPosition = new Vector2(0f, -9f);

            titleTag = NewTag("TitleTag", sheet);
            titleTag.sizeDelta = new Vector2(164f, 24f);
            NewText("Label", titleTag, monoFont, 12, Ink).text = "PETA ALUR · KALI";

            openTag = NewTag("OpenTag", sheet);
            openTag.sizeDelta = new Vector2(108f, 24f);
            NewText("Label", openTag, monoFont, 12, Ink).text = "[M] Peta besar";

            Kalkir.AddPlanks(sheet, 4, 14f, 10f);
            Kalkir.Nail(sheet, 0.5f, 1f, 0f, -5f, 16f);

            hintText = NewText("Hint", go.transform, monoFont, 15, Vellum);
            Outline hintEdge = hintText.gameObject.AddComponent<Outline>(); // readable over bright signs
            hintEdge.effectColor = Color.black;
            hintEdge.effectDistance = new Vector2(1.5f, -1.5f);
            hint = hintText.rectTransform;
            hint.sizeDelta = new Vector2(420f, 24f);

            BuildLegend(go.transform);
            BuildPins();
        }

        private RectTransform NewSheet(string name, Transform parent)
        {
            var root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            Image shadow = NewImage("Shadow", root, square, new Color(0f, 0f, 0f, 0.28f));
            Stretch(shadow.rectTransform, new Vector2(4f, -9f), new Vector2(7f, -5f));
            if (Kalkir.WoodPaper != null)
            {
                Image paper = NewImage("Paper", root, Kalkir.WoodPaper, Color.white);
                paper.type = Image.Type.Sliced;
                Stretch(paper.rectTransform, Vector2.zero, Vector2.zero);
            }
            else
            {
                Image border = NewImage("Border", root, square, Ink);
                Stretch(border.rectTransform, Vector2.zero, Vector2.zero);
                Image paper = NewImage("Paper", root, square, Vellum);
                Stretch(paper.rectTransform, Vector2.one * 1.5f, Vector2.one * -1.5f);
            }
            return root;
        }

        // Crisp ink-bordered label pill for small map tags (avoids 9-slice border squish on <32 px height).
        private RectTransform NewTag(string name, Transform parent)
        {
            var root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            Image border = NewImage("Border", root, square, Ink);
            Stretch(border.rectTransform, Vector2.zero, Vector2.zero);
            Image paper = NewImage("Paper", root, square, Vellum);
            Stretch(paper.rectTransform, Vector2.one * 1.5f, Vector2.one * -1.5f);
            return root;
        }

        private static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = min;
            rt.offsetMax = max;
        }

        private void NewTape(string name, Transform parent, Vector2 corner, Vector2 offset)
        {
            Image tape = NewImage(name, parent, square, new Color(0.93f, 0.90f, 0.80f, 0.72f));
            RectTransform rt = tape.rectTransform;
            rt.anchorMin = rt.anchorMax = corner;
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(78f, 20f);
            rt.localRotation = Quaternion.Euler(0f, 0f, 40f);
        }

        // Thin ink rule around the map window (9-sliced so it stays one line at any size).
        private static Sprite MakeFrameSprite()
        {
            const int size = 12;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = x < 2 || y < 2 || x >= size - 2 || y >= size - 2 ? Color.white : Color.clear; // 2 units: no dashes when tilted
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * 3f);
        }

        private void BuildLegend(Transform parent)
        {
            RectTransform panel = NewSheet("Legend", parent);
            panel.sizeDelta = new Vector2(310f, 500f);
            panel.anchoredPosition = new Vector2(-770f, 0f);
            panel.localRotation = Quaternion.Euler(0f, 0f, -1.6f);
            Kalkir.AddPlanks(panel, 3, 14f, 10f);
            Kalkir.Nail(panel, 0.5f, 1f, 0f, -5f, 16f);
            legend = panel.gameObject.AddComponent<CanvasGroup>();
            legend.alpha = 0f;
            Text title = NewText("Title", panel, headingFont, 32, Ink);
            title.text = "PETA SUNGAI";
            title.rectTransform.anchoredPosition = new Vector2(0f, 214f);
            NewImage("Rule", panel, square, Ink).rectTransform.sizeDelta = new Vector2(262f, 1.5f);
            panel.Find("Rule").GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 188f);

            (string letter, Color color, string label)[] rows =
            {
                ("B", SealNormal, "Bank Sampah"), ("M", SealMedical, "Pos Medis B3"), ("K", SealBio, "Karantina"),
                ("P", SealPengepul, "Pengepul"), ("KD", SealKopdes, "Kopdes (toko)"), ("", SealNormal, "Kotak drop (warna kelas)"),
                ("!", SealKopdes, "Tugas warga"), ("T", Teal, "Tujuan sekarang"), ("D", TealInk, "Dermaga"), ("A", Ink, "Mesin otomatis")
            };
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 158f - i * 36f;
                Pin seal = rows[i].letter.Length == 0 ? NewDrop("Swatch", panel, rows[i].color)
                    : NewSeal("Swatch", panel, rows[i].color, rows[i].letter, 29f, rows[i].letter == "!");
                seal.rt.anchoredPosition = new Vector2(-112f, y);
                Text label = NewText("Row", panel, monoFont, 15, Ink);
                label.text = rows[i].label;
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.sizeDelta = new Vector2(220f, 28f);
                label.rectTransform.anchoredPosition = new Vector2(22f, y);
            }
            Text keys = NewText("Keys", panel, monoFont, 13, InkSoft);
            keys.text = "RODA / [-] [=]  ZOOM\n[M]  TUTUP";
            keys.rectTransform.anchoredPosition = new Vector2(0f, -205f);
        }

        private void BuildPins()
        {
            // Hand-lettered place names sit under the seals.
            foreach (float z in new[] { -30f, 32f })
            {
                float mapY = z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
                float x = (RiverMath.RiverCenterMapX(mapY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
                Lettering("K A L I   M A S", TealInk, 24, new Vector3(x, 0f, z));
            }
            if (mountains.Length > 0)
            {
                Vector2 sum = Vector2.zero;
                foreach (Vector2 m in mountains) sum += m;
                sum /= mountains.Length;
                mountainText = Lettering("GUNUNG SAMPAH", Ink, 22, new Vector3(sum.x, 0f, sum.y));
            }
            float gateY = gateZ / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
            float gx = (RiverMath.RiverCenterMapX(gateY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
            Lettering("PINTU AIR", Ink, 20, new Vector3(gx, 0f, gateZ + 5f));

            foreach (SphereCollider sphere in FindObjectsOfType<SphereCollider>())
            {
                string n = sphere.name;
                if (!n.EndsWith(KaliPlayerController.ServicePointSuffix)) continue;
                bool kopdes = n.Contains("Kopdes") || n.Contains("Koperasi");
                Color color = n.Contains("Pos Medis") ? SealMedical : n.Contains("Karantina") ? SealBio
                    : n.Contains("Pengepul") ? SealPengepul : kopdes ? SealKopdes : SealNormal;
                Pin pin;
                if (n.StartsWith("Kotak ")) pin = NewDrop(n, pinLayer, color);
                else
                {
                    string letter = n.Contains("Pos Medis") ? "M" : n.Contains("Karantina") ? "K" : n.Contains("Pengepul") ? "P" : kopdes ? "KD" : "B";
                    pin = NewSeal(n, pinLayer, color, letter, 34f, false);
                }
                pin.world = KaliPlayerController.ZoneCentre(sphere.transform);
                pins.Add(pin);
            }
            foreach (string dock in new[] { "Dermaga Awal", "Dermaga Tengah" })
            {
                GameObject d = GameObject.Find(dock);
                if (d == null) continue;
                Pin pin = NewSeal(dock, pinLayer, TealInk, "D", 28f, false);
                pin.world = d.transform.position;
                pins.Add(pin);
            }
            KaliDropBoxManager boxes = FindObjectOfType<KaliDropBoxManager>();
            if (boxes != null && boxes.trashBoomProp != null)
            {
                Pin pin = NewSeal("TrashBoom", pinLayer, Ink, "A", 30f, false);
                pin.world = boxes.trashBoomProp.position;
                pins.Add(pin);
            }
        }

        private Text Lettering(string words, Color color, int size, Vector3 world)
        {
            Text text = NewText(words, pinLayer, headingFont, size, color);
            text.text = words;
            text.fontStyle = FontStyle.Italic;
            Outline halo = text.gameObject.AddComponent<Outline>(); // paper halo keeps lettering clear of the linework
            halo.effectColor = new Color(Vellum.r, Vellum.g, Vellum.b, 0.9f);
            halo.effectDistance = new Vector2(1.6f, -1.6f);
            pins.Add(new Pin { rt = text.rectTransform, world = world, lettering = true });
            return text;
        }

        // Surveyor's seal: coloured ring, paper face, fine inner ring, letter. Quest seals are solid.
        private Pin NewSeal(string label, Transform parent, Color color, string letter, float size, bool solid)
        {
            Image outer = NewImage(label, parent, disc, solid ? Ink : color);
            outer.rectTransform.sizeDelta = Vector2.one * size;
            NewImage("Face", outer.transform, disc, solid ? new Color32(0xF5, 0x9E, 0x0B, 255) : (Color32)Vellum).rectTransform.sizeDelta = Vector2.one * (size - 5f);
            if (!solid) NewImage("Inner", outer.transform, ring, new Color(color.r, color.g, color.b, 0.55f)).rectTransform.sizeDelta = Vector2.one * (size - 8f);
            NewText("Letter", outer.transform, headingFont, letter.Length > 1 ? Mathf.RoundToInt(size * 0.44f) : Mathf.RoundToInt(size * 0.6f), solid ? Ink : color).text = letter;
            return new Pin { rt = outer.rectTransform };
        }

        // Drop boxes: a small inked diamond filled with the class colour.
        private Pin NewDrop(string label, Transform parent, Color color)
        {
            var root = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            Image edge = NewImage("Edge", root, square, Ink);
            edge.rectTransform.sizeDelta = Vector2.one * 12f;
            edge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            NewImage("Fill", edge.transform, square, color).rectTransform.sizeDelta = Vector2.one * 8f;
            return new Pin { rt = root };
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text NewText(string name, Transform parent, Font font, int size, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private static Sprite MakeSprite(int size, Func<float, float, float> alpha)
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

        // ---------------------------------------------------------------- per frame

        private void LateUpdate()
        {
            if (canvas == null) return;
            if (player == null && Time.unscaledTime >= nextPlayerLookup)
            {
                player = FindObjectOfType<KaliPlayerController>();
                nextPlayerLookup = Time.unscaledTime + 1f;
            }
            RiverGameManager gm = RiverGameManager.Instance;
            bool show = player != null && gm != null && gm.State == KaliGameState.Playing && !player.IsShopOpen && !gm.InIdleScenery;
            bool wasShown = group.alpha > 0f;
            group.alpha = show ? 1f : 0f;
            if (!show) { IsExpanded = false; open = 0f; return; }

            // The key that brought the map up (the title's second [N]) is not also a map key.
            if (wasShown) ReadKeys();
            if (cam == null) cam = Camera.main;
            float yaw = cam != null ? cam.transform.eulerAngles.y : player.transform.eulerAngles.y;
            Layout(player.transform.position, yaw, Time.unscaledDeltaTime);
        }

        private void ReadKeys()
        {
            bool toggle = false, step = false, zoomIn = false, zoomOut = false;
            float wheel = 0f;
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            if (k != null)
            {
                toggle = k.mKey.wasPressedThisFrame;
                step = k.nKey.wasPressedThisFrame;
                zoomIn = k.equalsKey.wasPressedThisFrame || k.numpadPlusKey.wasPressedThisFrame;
                zoomOut = k.minusKey.wasPressedThisFrame || k.numpadMinusKey.wasPressedThisFrame;
            }
            if (Mouse.current != null) wheel = Mouse.current.scroll.ReadValue().y;
#elif ENABLE_LEGACY_INPUT_MANAGER
            toggle = Input.GetKeyDown(KeyCode.M);
            step = Input.GetKeyDown(KeyCode.N);
            zoomIn = Input.GetKeyDown(KeyCode.Equals);
            zoomOut = Input.GetKeyDown(KeyCode.Minus);
            wheel = Input.mouseScrollDelta.y;
#endif
            if (toggle)
            {
                IsExpanded = !IsExpanded;
                KaliCues.Play(IsExpanded ? KaliCue.PaperOpen : KaliCue.PaperClose);
            }
            else if (step || zoomIn || zoomOut) KaliCues.Play(KaliCue.Tick);
            if (IsExpanded)
            {
                if (zoomIn || wheel > 0.01f) bigRadius /= 1.25f;
                if (zoomOut || wheel < -0.01f) bigRadius *= 1.25f;
                bigRadius = Mathf.Clamp(bigRadius, MinRadius, MaxRadius);
            }
            else
            {
                if (step) smallStep = (smallStep + 1) % SmallRadii.Length;
                if (zoomIn) smallStep = Mathf.Max(0, smallStep - 1);
                if (zoomOut) smallStep = Mathf.Min(SmallRadii.Length - 1, smallStep + 1);
            }
        }

        /// <summary>One frame of map layout. Public so edit-mode QA can pose it (dt large = settled).</summary>
        public void Layout(Vector3 at, float yaw, float dt)
        {
            Build();
            open = Mathf.MoveTowards(open, IsExpanded ? 1f : 0f, dt / OpenSeconds);
            float t = open * open * (3f - 2f * open);
            radius = dt >= 1f ? (IsExpanded ? bigRadius : SmallRadii[smallStep])
                : Mathf.SmoothDamp(radius, IsExpanded ? bigRadius : SmallRadii[smallStep], ref radiusVelocity, 0.14f, Mathf.Infinity, dt);

            Vector2 size = Vector2.Lerp(SmallSize, BigSize, t);
            Vector2 canvasSize = ((RectTransform)canvas.transform).rect.size;
            Vector2 corner = new Vector2(canvasSize.x * 0.5f - 36f - SmallSize.x * 0.5f, canvasSize.y * 0.5f - 32f - SmallSize.y * 0.5f);
            sheet.anchoredPosition = Vector2.Lerp(corner, new Vector2(150f, 8f), t);
            sheet.sizeDelta = size;
            sheet.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(SmallTilt, 0f, t)); // taped on askew, squared up to read
            Vector2 inner = size - Vector2.one * Mathf.Lerp(12f, 40f, t);
            window.sizeDelta = inner;
            pinLayer.sizeDelta = inner;
            ((RectTransform)sheet.Find("InnerRule")).sizeDelta = inner;
            float tagScale = Mathf.Lerp(1f, 1.35f, t);
            compass.localScale = Vector3.one * tagScale;
            compass.anchoredPosition = new Vector2(inner.x * 0.5f - Mathf.Lerp(30f, 44f, t), inner.y * 0.5f - Mathf.Lerp(30f, 44f, t));
            titleTag.localScale = Vector3.one * tagScale;
            titleTag.anchoredPosition = new Vector2(-inner.x * 0.5f + Mathf.Lerp(90f, 126f, t), -inner.y * 0.5f + Mathf.Lerp(20f, 30f, t));
            openTag.anchoredPosition = new Vector2(inner.x * 0.5f - 62f, -inner.y * 0.5f + 20f);
            openTag.gameObject.SetActive(!IsExpanded);

            float ppm = Mathf.Min(inner.x, inner.y) * 0.5f / radius;
            var rt = map.rectTransform;
            rt.pivot = new Vector2((at.x - World.xMin) / World.width, (at.z - World.yMin) / World.height);
            rt.sizeDelta = new Vector2(World.width, World.height) * ppm;
            rt.anchoredPosition = Vector2.zero;
            Quaternion spin = Quaternion.Euler(0f, 0f, yaw); // heading-up: where you look is the top of the map
            rt.localRotation = spin;

            Vector2 rim = inner * 0.5f - Vector2.one * 22f;
            if (mountainText != null && RiverGameManager.Instance != null)
                mountainText.text = $"GUNUNG SAMPAH {Mathf.CeilToInt(RiverGameManager.Instance.gunungSampahHealth * 100f)}%";
            foreach (Pin p in pins) Place(p, at, spin, ppm, rim, t);

            questSpots.Clear();
            if (KaliQuestManager.Instance != null) KaliQuestManager.Instance.GetMarkedPositions(questSpots);
            while (questPins.Count < questSpots.Count)
            {
                Pin p = NewSeal("Quest", pinLayer, SealKopdes, "!", 28f, true);
                p.clamp = p.pulse = true;
                questPins.Add(p);
            }
            for (int i = 0; i < questPins.Count; i++)
            {
                bool used = i < questSpots.Count;
                questPins[i].rt.gameObject.SetActive(used);
                if (!used) continue;
                questPins[i].world = questSpots[i];
                questPins[i].rt.SetAsLastSibling();
                Place(questPins[i], at, spin, ppm, rim, t);
            }

            // Where the running quest wants you next: one teal "T", separate from the "!" offers.
            Vector3 objective = Vector3.zero;
            bool hasObjective = KaliQuestManager.Instance != null && KaliQuestManager.Instance.TryGetObjective(out objective, out _);
            if (objectivePin == null) objectivePin = NewSeal("Objective", pinLayer, Teal, "T", 30f, false);
            objectivePin.rt.gameObject.SetActive(hasObjective);
            if (hasObjective)
            {
                objectivePin.world = objective;
                objectivePin.clamp = true;
                objectivePin.rt.SetAsLastSibling();
                Place(objectivePin, at, spin, ppm, rim, t);
            }

            needle.localRotation = spin;
            hint.anchoredPosition = sheet.anchoredPosition + new Vector2(0f, -size.y * 0.5f - 24f);
            hintText.text = "[M] TUTUP  ·  RODA / [-] [=] ZOOM";
            hintText.enabled = IsExpanded;
            dim.color = new Color(0f, 0f, 0f, 0.55f * t);
            legend.alpha = t; // Wesley 2 Dec: the legend only shows with the big map ([M]), never over the play view
        }

        private static void Place(Pin p, Vector3 at, Quaternion spin, float ppm, Vector2 rim, float big)
        {
            Vector2 offset = spin * (new Vector2(p.world.x - at.x, p.world.z - at.z) * ppm);
            bool outside = Mathf.Abs(offset.x) > rim.x || Mathf.Abs(offset.y) > rim.y;
            if (outside && p.clamp) // quests stay on the sheet's edge as a direction
                offset *= Mathf.Min(rim.x / Mathf.Max(0.01f, Mathf.Abs(offset.x)), rim.y / Mathf.Max(0.01f, Mathf.Abs(offset.y)));
            p.rt.anchoredPosition = offset;
            p.rt.gameObject.SetActive(!outside || p.clamp);
            float scale = Mathf.Lerp(p.lettering ? 0.75f : 1f, 1.35f, big);
            if (p.pulse) scale *= 1f + 0.14f * Mathf.Sin(Time.unscaledTime * 5f);
            p.rt.localScale = Vector3.one * scale;
        }
    }
}
