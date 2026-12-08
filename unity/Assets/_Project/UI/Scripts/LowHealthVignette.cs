using KaliRiverSweeper.Core;
using UnityEngine;
using UnityEngine.UI;

namespace KaliRiverSweeper.UI
{
    /// <summary>
    /// Full-screen red border vignette warning when player health is critical (or taking damage).
    /// Auto-spawns at runtime inside UI/ without modifying Main.unity or Scripts/.
    /// </summary>
    public sealed class LowHealthVignette : MonoBehaviour
    {
        private const float WarningStartFraction = 0.40f;
        private const float CriticalFraction = 0.25f;
        private const float MaxBorderAlpha = 0.82f;

        private static LowHealthVignette instance;

        private RawImage vignetteImage;
        private Texture2D vignetteTexture;
        private float lastHealth = -1f;
        private float hitFlashAlpha;
        private float currentAlpha;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (instance != null) return;

            GameObject go = new GameObject("Canvas_LowHealthVignette");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LowHealthVignette>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            BuildOverlay();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (vignetteTexture != null)
            {
                Destroy(vignetteTexture);
                vignetteTexture = null;
            }
        }

        private void BuildOverlay()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15; // Above gameplay, below Canvas_SDGImpactReport (30) and KaliHud.Menus (35)

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject imgGo = new GameObject("Img_RedVignette");
            imgGo.transform.SetParent(transform, false);

            RectTransform rt = imgGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            vignetteTexture = CreateVignetteTexture(256);
            vignetteImage = imgGo.AddComponent<RawImage>();
            vignetteImage.texture = vignetteTexture;
            vignetteImage.raycastTarget = false;
            vignetteImage.color = new Color(0.86f, 0.07f, 0.14f, 0f);
        }

        private void Update()
        {
            if (vignetteImage == null) return;

            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State != KaliGameState.Playing || gm.activeEnding != GameEnding.None)
            {
                lastHealth = gm != null ? gm.playerHealth : -1f;
                hitFlashAlpha = 0f;
                currentAlpha = Mathf.MoveTowards(currentAlpha, 0f, Time.unscaledDeltaTime * 6f);
                ApplyAlpha(currentAlpha);
                return;
            }

            if (lastHealth >= 0f && gm.playerHealth < lastHealth - 0.5f)
            {
                // Brief damage flash on sharp hits (e.g., medical needle prick). ponytail: peak and decay tuned so it reads (~0.4 s).
                float drop = lastHealth - gm.playerHealth;
                hitFlashAlpha = Mathf.Max(hitFlashAlpha, Mathf.Clamp01(0.40f + drop * 0.04f));
            }
            lastHealth = gm.playerHealth;

            if (hitFlashAlpha > 0f)
            {
                hitFlashAlpha = Mathf.Max(0f, hitFlashAlpha - Time.unscaledDeltaTime * 1.6f);
            }

            float hpFrac = gm.maxPlayerHealth > 0f ? Mathf.Clamp01(gm.playerHealth / gm.maxPlayerHealth) : 1f;
            float baseDanger = 0f;

            if (hpFrac <= WarningStartFraction)
            {
                float severity = Mathf.InverseLerp(WarningStartFraction, 0.05f, hpFrac);
                baseDanger = Mathf.Lerp(0.18f, MaxBorderAlpha, severity);

                if (hpFrac <= CriticalFraction || gm.IsDrowning)
                {
                    float pulseSpeed = Mathf.Lerp(4.5f, 9.0f, severity);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
                    baseDanger = Mathf.Clamp(baseDanger + pulse * 0.22f, 0f, MaxBorderAlpha);
                }
            }
            else if (gm.IsDrowning)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f);
                baseDanger = 0.22f + pulse * 0.18f;
            }

            // The danger/pulse stays smoothed; the hit flash is added unsmoothed so the spike is instant. ponytail: no extra state.
            currentAlpha = Mathf.MoveTowards(currentAlpha, Mathf.Clamp(baseDanger, 0f, MaxBorderAlpha), Time.unscaledDeltaTime * 5f);
            ApplyAlpha(Mathf.Clamp(Mathf.Max(currentAlpha, hitFlashAlpha), 0f, MaxBorderAlpha));
        }

        private void ApplyAlpha(float alpha)
        {
            Color c = vignetteImage.color;
            c.a = alpha;
            vignetteImage.color = c;
            if (vignetteImage.enabled != alpha > 0.002f)
            {
                vignetteImage.enabled = alpha > 0.002f;
            }
        }

        private static Texture2D CreateVignetteTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "Runtime_LowHealthVignette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[size * size];
            float invHalf = 2f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float ny = y * invHalf - 1f;
                float ay = Mathf.Abs(ny);
                for (int x = 0; x < size; x++)
                {
                    float nx = x * invHalf - 1f;
                    float ax = Mathf.Abs(nx);

                    // Blend box-edge distance and radial distance so borders stay crisp on widescreen without darkening center.
                    float edge = Mathf.Max(ax, ay);
                    float radial = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny) * 0.78f);
                    float t = Mathf.Lerp(edge, radial, 0.35f);

                    float alpha = Mathf.SmoothStep(0.48f, 1.0f, t);
                    alpha = Mathf.Pow(alpha, 1.45f);

                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }
    }
}
