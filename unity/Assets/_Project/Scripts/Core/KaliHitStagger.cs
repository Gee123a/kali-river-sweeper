using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Wesley (playtest 30 Nov): a stagger when the player swings at a character. The whole body (Hips bone) tips
    /// away from the player and sways back upright within half a second. Kids in the water spin over several times, play
    /// on upside down for a moment, then roll back upright quickly (about 2 s). The body shifts at most 12 cm, so nobody is thrown, and the offset is undone
    /// before every animation frame, so it can never pile up and leave someone off their spot or upside down.
    /// Added on the first hit by KaliNpcInteractable.
    /// </summary>
    public sealed class KaliHitStagger : MonoBehaviour
    {
        private const float Duration = 0.5f;     // was 0.8 s: back upright quicker
        private const float PeakTime = 0.1f;
        private const float LeanDeg = 22f;
        private const float Shift = 0.12f;       // was 0.28 m and could add up: the "thrown" look

        // Kids in the water (Wesley 30 Nov, like the first version): spin over two and a half times, keep playing
        // (circling) upside down for a moment, then roll back upright quickly.
        private const float FlipIn = 0.7f;       // 900 degrees: two full turns, ending upside down
        private const float FlipHold = 1.0f;     // upside down, still circling
        private const float FlipOut = 0.35f;     // quick roll back upright
        private const float FlipDuration = FlipIn + FlipHold + FlipOut;
        private const float FlipSpins = 900f;

        private Transform hips;
        private Vector3 away = Vector3.forward;
        private float startedAt = -10f;
        private bool flip;

        // What the animation gave the hips this frame and what we wrote over it; restored in Update, before the
        // animation runs, so an animator that skips frames (culled, paused) cannot let the stagger accumulate.
        private Vector3 animatedPos, writtenPos;
        private Quaternion animatedRot, writtenRot;
        private bool wrote;

        public bool IsStaggering => Time.time - startedAt < (flip ? FlipDuration : Duration);

        /// <param name="tumble">Kids playing in the water (Wesley: "lucu"): spin over, play on upside down for 1 s,
        /// roll back upright in 0.35 s; ends exactly upright.</param>
        public void Stagger(Vector3 fromPlayer, bool tumble = false)
        {
            flip = tumble;
            fromPlayer.y = 0f;
            away = fromPlayer.sqrMagnitude > 0.0001f ? fromPlayer.normalized : transform.forward;
            startedAt = Time.time;
            if (hips == null) hips = FindDeep(transform, "Hips");
        }

        private void Update() => Undo();

        private void LateUpdate()
        {
            if (hips == null) return;
            float t = Time.time - startedAt;
            if (t >= (flip ? FlipDuration : Duration)) return;

            if (flip)
            {
                float angle;
                if (t < FlipIn) angle = FlipSpins * Mathf.SmoothStep(0f, 1f, t / FlipIn);
                else if (t < FlipIn + FlipHold) angle = FlipSpins;
                else angle = FlipSpins + 180f * Mathf.SmoothStep(0f, 1f, (t - FlipIn - FlipHold) / FlipOut);
                animatedPos = hips.localPosition;
                animatedRot = hips.localRotation;
                hips.rotation = Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, away)) * hips.rotation;
                writtenPos = hips.localPosition;
                writtenRot = hips.localRotation;
                wrote = true;
                return;
            }

            float c = t < PeakTime ? Mathf.SmoothStep(0f, 1f, t / PeakTime)
                : 1f - Mathf.SmoothStep(0f, 1f, (t - PeakTime) / (Duration - PeakTime));
            c *= 1f + 0.15f * Mathf.Sin(t * 45f) * (1f - t / Duration);   // a short wobble while it settles

            animatedPos = hips.localPosition;
            animatedRot = hips.localRotation;
            Vector3 axis = Vector3.Cross(Vector3.up, away);
            hips.position += away * (Shift * c);
            hips.rotation = Quaternion.AngleAxis(LeanDeg * c, axis) * hips.rotation;
            writtenPos = hips.localPosition;
            writtenRot = hips.localRotation;
            wrote = true;
        }

        private void OnDisable() => Undo();

        // Put the animated pose back if nothing (no animator pass) has replaced what we wrote.
        private void Undo()
        {
            if (!wrote || hips == null) return;
            if (hips.localPosition == writtenPos) hips.localPosition = animatedPos;
            if (hips.localRotation == writtenRot) hips.localRotation = animatedRot;
            wrote = false;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                Transform f = FindDeep(c, name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
