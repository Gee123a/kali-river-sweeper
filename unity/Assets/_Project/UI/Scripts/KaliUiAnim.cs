using UnityEngine;

namespace KaliRiverSweeper.UI
{
    /// <summary>Shared HUD motion numbers (house UI rules): entrances from 0.97 + fade, 360 ms error shake, 150 ms press.</summary>
    public static class KaliUiAnim
    {
        public const float EntranceSeconds = 0.22f;
        public const float EntranceScale = 0.97f;
        public const float ShakeSeconds = 0.36f;
        public const float PressSeconds = 0.15f;
        public const float PressScale = 0.97f;

        private static readonly float[] ShakeKeys = { 0f, -10f, 10f, -6f, 6f, -3f, 0f };

        /// <summary>The object's CanvasGroup, added if missing. Explicit == null: `??` skips Unity's fake-null check in the Editor.</summary>
        public static CanvasGroup Group(Component c)
        {
            CanvasGroup g = c.GetComponent<CanvasGroup>();
            if (g == null) g = c.gameObject.AddComponent<CanvasGroup>();
            return g;
        }

        public static float EaseOutCubic(float t) { t = Mathf.Clamp01(t); float u = 1f - t; return 1f - u * u * u; }

        /// <summary>Entrance progress 0..1 to scale (0.97 to 1).</summary>
        public static float EntranceScaleAt(float t) => Mathf.LerpUnclamped(EntranceScale, 1f, EaseOutCubic(t));

        /// <summary>Horizontal shake offset in px, elapsed seconds since the shake started (0 after ShakeSeconds).</summary>
        public static float ShakeX(float elapsed)
        {
            if (elapsed <= 0f || elapsed >= ShakeSeconds) return 0f;
            float f = elapsed / ShakeSeconds * (ShakeKeys.Length - 1);
            int i = Mathf.FloorToInt(f);
            return Mathf.Lerp(ShakeKeys[i], ShakeKeys[i + 1], f - i);
        }
    }
}
