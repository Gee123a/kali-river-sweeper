using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Wesley (playtest 30 Nov): a stagger when the player swings at a character. The whole body (Hips bone) tips
    /// away from the player and sways back upright within half a second; kids in the water too (6 Dec: no more flip).
    /// The body shifts at most 12 cm, so nobody is thrown, and the offset is undone before every animation frame, so it
    /// can never pile up and leave someone off their spot.
    /// Added on the first hit by KaliNpcInteractable.
    /// </summary>
    public sealed class KaliHitStagger : MonoBehaviour
    {
        private const float Duration = 0.5f;     // was 0.8 s: back upright quicker
        private const float PeakTime = 0.1f;
        private const float LeanDeg = 22f;
        private const float Shift = 0.12f;       // was 0.28 m and could add up: the "thrown" look

        private Transform hips;
        private Vector3 away = Vector3.forward;
        private float startedAt = -10f;

        // What the animation gave the hips this frame and what we wrote over it; restored in Update, before the
        // animation runs, so an animator that skips frames (culled, paused) cannot let the stagger accumulate.
        private Vector3 animatedPos, writtenPos;
        private Quaternion animatedRot, writtenRot;
        private bool wrote;

        public bool IsStaggering => Time.time - startedAt < Duration;

        public void Stagger(Vector3 fromPlayer)
        {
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
            if (t >= Duration) return;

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
