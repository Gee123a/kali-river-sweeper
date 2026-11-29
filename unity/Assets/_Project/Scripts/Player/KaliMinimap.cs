using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using KaliRiverSweeper.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KaliRiverSweeper.Player
{
    /// <summary>
    /// Player-centred, heading-up map drawn from the baked layout (no extra camera). [N] steps the small map zoom,
    /// [M] grows it into the big map where the wheel or [-]/[=] zoom. Every change is animated.
    /// </summary>
    public sealed class KaliMinimap : MonoBehaviour
    {
        [Serializable]
        public struct Footprint
        {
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

        public static bool IsExpanded { get; private set; }

        private static readonly Rect World = new Rect(-75f, -100f, 150f, 200f);
        private const float PxPerMetre = 6f;
        private const float SmallSize = 270f, BigSize = 900f;
        private const float OpenSeconds = 0.35f;
        private const float MinRadius = 18f, MaxRadius = 110f;
        private static readonly float[] SmallRadii = { 30f, 50f, 85f };

        private static readonly Color Ink = new Color(0.12f, 0.14f, 0.17f);
        private static readonly Color Vellum = new Color(0.957f, 0.949f, 0.925f);
        private static readonly Color Land = new Color(0.73f, 0.73f, 0.56f);

        private sealed class Pin
        {
            public RectTransform rt;
            public Vector3 world;
            public bool clamp, pulse;
        }

        private readonly List<Pin> pins = new List<Pin>();
        private readonly List<Pin> questPins = new List<Pin>();
        private readonly List<Vector3> questSpots = new List<Vector3>();
        private Canvas canvas;
        private CanvasGroup group, legend;
        private Image dim;
        private RectTransform frame, mask, pinLayer, north, hint, rimRing;
        private RawImage map;
        private Texture2D mapTexture;
        private Sprite disc, arrow;
        private Font font;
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
                bool river = mapY >= 110f && mapY <= RiverMath.WorldH;
                for (int x = 0; x < w; x++)
                {
                    float wx = World.xMin + (x + 0.5f) / PxPerMetre;
                    float noise = Mathf.PerlinNoise(wx * 0.09f + 11f, z * 0.09f + 3f);
                    Color c = Color.Lerp(new Color(0.66f, 0.70f, 0.50f), new Color(0.80f, 0.77f, 0.60f), noise);
                    float d = Mathf.Abs(wx - cx);
                    if (river && d <= hw)
                    {
                        float depth = d / hw;
                        c = Color.Lerp(new Color(0.12f, 0.40f, 0.44f), new Color(0.27f, 0.60f, 0.57f), depth * depth);
                        if (Mathf.Repeat(z + Mathf.Sin(wx * 0.9f) * 0.8f, 7f) < 0.25f && depth < 0.75f) c = Color.Lerp(c, Color.white, 0.16f); // flow ripples
                    }
                    else if (river && d <= hw + 1.4f) c = new Color(0.55f, 0.45f, 0.31f);
                    px[y * w + x] = c;
                }
            }

            foreach (Vector2 m in mountains) Blob(px, w, h, m, 11f);
            foreach (PathLine p in paths) Line(px, w, h, p.a, p.b, p.halfWidth, new Color(0.91f, 0.84f, 0.67f));
            foreach (Footprint f in footprints)
            {
                Box(px, w, h, f.center + new Vector2(0.7f, -0.7f), f.halfSize, f.yaw, new Color(0f, 0f, 0f, 0.25f)); // drop shadow
                Box(px, w, h, f.center, f.halfSize, f.yaw, new Color(f.color.r * 0.6f, f.color.g * 0.6f, f.color.b * 0.6f));
                Vector2 inner = f.halfSize - Vector2.one * 0.35f;
                if (inner.x <= 0f || inner.y <= 0f) continue;
                Box(px, w, h, f.center, inner, f.yaw, f.color);
            }

            float gateY = gateZ / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
            float gx = (RiverMath.RiverCenterMapX(gateY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
            float gw = RiverMath.RiverHalfWidthMap(gateY) * RiverMath.MapScale;
            Box(px, w, h, new Vector2(gx, gateZ), new Vector2(gw + 1f, 0.9f), 0f, new Color(0.25f, 0.28f, 0.30f));
            for (float s = -1f; s <= 1.01f; s += 0.5f) Box(px, w, h, new Vector2(gx + s * gw, gateZ), new Vector2(0.7f, 1.8f), 0f, Ink);

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, name = "KaliMapPaint" };
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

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
            float rad = yaw * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            Vector2 reach = Vector2.one * half.magnitude;
            ForPixels(w, h, center - reach, center + reach, (i, p) =>
            {
                Vector2 d = p - center;
                // Unity yaw turns +Z toward +X, so this is the inverse rotation into the box frame.
                float lx = d.x * cos - d.y * sin, lz = d.x * sin + d.y * cos;
                if (Mathf.Abs(lx) <= half.x && Mathf.Abs(lz) <= half.y) Blend(px, i, color);
            });
        }

        private static void Line(Color[] px, int w, int h, Vector2 a, Vector2 b, float half, Color color)
        {
            Vector2 pad = Vector2.one * half;
            ForPixels(w, h, Vector2.Min(a, b) - pad, Vector2.Max(a, b) + pad, (i, p) =>
            {
                Vector2 ab = b - a;
                float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                if ((p - a - ab * k).sqrMagnitude <= half * half) Blend(px, i, color);
            });
        }

        private static void Blob(Color[] px, int w, int h, Vector2 center, float r)
        {
            var random = new System.Random(Mathf.RoundToInt(center.x * 31f + center.y));
            ForPixels(w, h, center - Vector2.one * r, center + Vector2.one * r, (i, p) =>
            {
                float d = (p - center).magnitude / r;
                if (d > 0.8f + Mathf.PerlinNoise(p.x * 0.35f, p.y * 0.35f) * 0.35f) return;
                Color c = Color.Lerp(new Color(0.36f, 0.31f, 0.27f), new Color(0.56f, 0.49f, 0.40f), 1f - d);
                if (random.NextDouble() < 0.05) c = Color.HSVToRGB((float)random.NextDouble(), 0.45f, 0.85f); // litter flecks
                px[i] = c;
            });
        }

        // ---------------------------------------------------------------- UI

        private void Build()
        {
            if (canvas != null) return;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            disc = MakeSprite(128, (u, v) => Mathf.Clamp01((1f - new Vector2(u, v).magnitude) * 64f));
            arrow = MakeSprite(64, (u, v) => v < 0.9f && v > -0.8f && Mathf.Abs(u) < (0.9f - v) * 0.45f && v > -0.8f + (0.45f - Mathf.Abs(u)) * 0.7f ? 1f : 0f);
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

            frame = NewImage("Frame", go.transform, disc, Ink).rectTransform;
            NewImage("Ring", frame, disc, Vellum).rectTransform.name = "Ring";
            Image maskImage = NewImage("Mask", frame, disc, Land);
            maskImage.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            mask = maskImage.rectTransform;
            map = new GameObject("Map", typeof(RectTransform)).AddComponent<RawImage>();
            map.transform.SetParent(mask, false);
            map.texture = mapTexture;
            map.raycastTarget = false;
            pinLayer = new GameObject("Pins", typeof(RectTransform)).GetComponent<RectTransform>();
            pinLayer.SetParent(mask, false);

            // Antialiased ring over the stencil edge, which would otherwise look jagged.
            Sprite ringSprite = MakeSprite(512, (u, v) =>
            {
                float r = new Vector2(u, v).magnitude;
                return Mathf.Clamp01((1f - r) * 256f) * Mathf.Clamp01((r - 0.955f) * 256f);
            });
            rimRing = NewImage("Rim", frame, ringSprite, Vellum).rectTransform;

            Image arrowShadow = NewImage("PlayerShadow", frame, arrow, new Color(0f, 0f, 0f, 0.45f));
            arrowShadow.rectTransform.sizeDelta = Vector2.one * 40f;
            arrowShadow.rectTransform.anchoredPosition = new Vector2(2f, -2f);
            NewImage("Player", frame, arrow, new Color(1f, 0.55f, 0.1f)).rectTransform.sizeDelta = Vector2.one * 34f;

            Image northBadge = NewImage("North", frame, disc, Ink);
            north = northBadge.rectTransform;
            north.sizeDelta = Vector2.one * 28f;
            NewText("U", north, 17, Vellum).text = "U";

            Text hintText = NewText("Hint", frame, 18, Color.white);
            hintText.gameObject.AddComponent<Shadow>().effectColor = Color.black;
            hint = hintText.rectTransform;
            hint.sizeDelta = new Vector2(360f, 26f);

            var legendGo = new GameObject("Legend", typeof(RectTransform));
            legendGo.transform.SetParent(go.transform, false);
            legend = legendGo.AddComponent<CanvasGroup>();
            legend.alpha = 0f;
            Image panel = NewImage("Panel", legendGo.transform, null, new Color(0.067f, 0.071f, 0.067f, 0.88f));
            panel.rectTransform.sizeDelta = new Vector2(330f, 390f);
            panel.rectTransform.anchoredPosition = new Vector2(-760f, 0f);
            Text rows = NewText("Rows", panel.transform, 22, Vellum);
            rows.rectTransform.sizeDelta = new Vector2(290f, 360f);
            rows.alignment = TextAnchor.UpperLeft;
            rows.supportRichText = true;
            rows.text = "<b>PETA KALI</b>\n\n" +
                "<color=#3FBF6F>B</color>  Bank Sampah\n<color=#5C9BFF>M</color>  Pos Medis\n<color=#C079E8>K</color>  Karantina\n" +
                "<color=#E0A458>P</color>  Pengepul\n<color=#FF8A3D>KD</color>  Kopdes (toko)\n<color=#CFCFCF>•</color>  Kotak drop (warna kelas)\n" +
                "<color=#FFD43B>!</color>  Tugas warga\n<color=#7FE0D4>D</color>  Dermaga\n<color=#FF6B6B>A</color>  Mesin otomatis\n\nRoda / [-] [=] : zoom\n[M] : tutup";

            BuildPins();
        }

        private void BuildPins()
        {
            foreach (SphereCollider sphere in FindObjectsOfType<SphereCollider>())
            {
                string n = sphere.name;
                if (!n.EndsWith(KaliPlayerController.ServicePointSuffix)) continue;
                Color color = n.Contains("Pos Medis") ? new Color(0.20f, 0.45f, 0.90f)
                    : n.Contains("Karantina") ? new Color(0.55f, 0.25f, 0.70f)
                    : n.Contains("Pengepul") ? new Color(0.62f, 0.42f, 0.18f)
                    : n.Contains("Kopdes") || n.Contains("Koperasi") ? new Color(0.93f, 0.43f, 0.10f)
                    : new Color(0.08f, 0.55f, 0.30f);
                if (n.StartsWith("Kotak ")) { pins.Add(NewPin(n, color, string.Empty, 15f, sphere.transform.position)); continue; }
                string letter = n.Contains("Pos Medis") ? "M" : n.Contains("Karantina") ? "K" : n.Contains("Pengepul") ? "P"
                    : n.Contains("Kopdes") || n.Contains("Koperasi") ? "KD" : "B";
                pins.Add(NewPin(n, color, letter, 32f, sphere.transform.position));
            }
            foreach (string dock in new[] { "Dermaga Awal", "Dermaga Tengah" })
            {
                GameObject d = GameObject.Find(dock);
                if (d != null) pins.Add(NewPin(dock, new Color(0.06f, 0.49f, 0.48f), "D", 26f, d.transform.position));
            }
            KaliDropBoxManager boxes = FindObjectOfType<KaliDropBoxManager>();
            if (boxes != null && boxes.trashBoomProp != null)
                pins.Add(NewPin("TrashBoom", new Color(0.82f, 0.25f, 0.25f), "A", 28f, boxes.trashBoomProp.position));
        }

        private Pin NewPin(string label, Color color, string letter, float size, Vector3 world)
        {
            Image outline = NewImage(label, pinLayer, disc, Vellum);
            outline.rectTransform.sizeDelta = Vector2.one * size;
            Image fill = NewImage("Fill", outline.transform, disc, color);
            fill.rectTransform.sizeDelta = Vector2.one * (size - 5f);
            if (letter.Length > 0) NewText("Letter", fill.transform, letter.Length > 1 ? 14 : 18, Color.white).text = letter;
            return new Pin { rt = outline.rectTransform, world = world };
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

        private Text NewText(string name, Transform parent, int size, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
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
            bool show = player != null && gm != null && gm.State == KaliGameState.Playing && !player.IsShopOpen;
            group.alpha = show ? 1f : 0f;
            if (!show) { IsExpanded = false; open = 0f; return; }

            ReadKeys();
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
            if (toggle) IsExpanded = !IsExpanded;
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

            float size = Mathf.Lerp(SmallSize, BigSize, t);
            Vector2 canvasSize = ((RectTransform)canvas.transform).rect.size;
            Vector2 corner = new Vector2(canvasSize.x * 0.5f - 36f - SmallSize * 0.5f, canvasSize.y * 0.5f - 222f - SmallSize * 0.5f);
            frame.anchoredPosition = Vector2.Lerp(corner, new Vector2(Mathf.Lerp(0f, 90f, t), 0f), t);
            frame.sizeDelta = Vector2.one * size;
            ((RectTransform)frame.Find("Ring")).sizeDelta = Vector2.one * (size - 6f);
            float inner = size - 16f;
            mask.sizeDelta = Vector2.one * inner;
            pinLayer.sizeDelta = mask.sizeDelta;
            rimRing.sizeDelta = Vector2.one * (inner + 8f);

            float ppm = inner * 0.5f / radius;
            var rt = map.rectTransform;
            rt.pivot = new Vector2((at.x - World.xMin) / World.width, (at.z - World.yMin) / World.height);
            rt.sizeDelta = new Vector2(World.width, World.height) * ppm;
            rt.anchoredPosition = Vector2.zero;
            Quaternion spin = Quaternion.Euler(0f, 0f, yaw); // heading-up: where you look is the top of the map
            rt.localRotation = spin;

            float rim = inner * 0.5f - 18f;
            foreach (Pin p in pins) Place(p, at, spin, ppm, rim, t);

            questSpots.Clear();
            if (KaliQuestManager.Instance != null) KaliQuestManager.Instance.GetMarkedPositions(questSpots);
            while (questPins.Count < questSpots.Count)
            {
                Pin p = NewPin("Quest", new Color(1f, 0.80f, 0.12f), "!", 34f, Vector3.zero);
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

            Vector2 up = spin * Vector2.up;
            north.anchoredPosition = up * (size * 0.5f - 4f);
            hint.anchoredPosition = new Vector2(0f, -size * 0.5f - 30f);
            hint.GetComponent<Text>().text = IsExpanded ? "[M] tutup  ·  roda / [-] [=] zoom" : "[M] peta besar  ·  [N] zoom";
            dim.color = new Color(0f, 0f, 0f, 0.55f * t);
            legend.alpha = t;
        }

        private static void Place(Pin p, Vector3 at, Quaternion spin, float ppm, float rim, float big)
        {
            Vector2 offset = spin * (new Vector2(p.world.x - at.x, p.world.z - at.z) * ppm);
            bool outside = offset.magnitude > rim;
            if (outside && p.clamp) offset = offset.normalized * rim; // quests stay on the rim as a direction
            p.rt.anchoredPosition = offset;
            p.rt.gameObject.SetActive(!outside || p.clamp);
            float scale = Mathf.Lerp(1f, 1.35f, big);
            if (p.pulse) scale *= 1f + 0.14f * Mathf.Sin(Time.unscaledTime * 5f);
            p.rt.localScale = Vector3.one * scale;
        }
    }
}
