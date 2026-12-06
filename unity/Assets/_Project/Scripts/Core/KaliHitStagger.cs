using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Wesley (playtest 30 Nov): a stagger when the player swings at a character. The whole body (Hips bone) tips
    /// away from the player and sways back upright within half a second; kids in the water too (6 Dec: no more flip).
    /// The body shifts at most 12 cm, so nobody is thrown, and the offset is undone before every animation frame, so it
    /// can never pile up and leave someone off their spot.
    /// Added on the first hit by KaliNpcInteractable.
    /// Wesley 6 Dec: a hit from the excavator bucket squashes the character flat instead (cartoon style): flat in a
    /// blink, a short wobble on the ground, then a springy hop back up with a little landing squish. Scale and lift use
    /// the same write-then-undo rule as the stagger, so nothing stays squashed or floating afterwards.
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

        // squash (excavator): times in seconds after the bucket lands
        private const float FlattenTime = 0.09f;
        private const float FlatHold = 0.7f;
        private const float PopTime = 0.55f;
        private const float SettleTime = 0.5f;
        private const float SquashTotal = FlattenTime + FlatHold + PopTime + SettleTime;
        private const float FlatY = 0.14f;        // height left when flat
        private const float FlatWide = 1.55f;     // how far it spreads sideways when flat
        private const float HopHeight = 0.55f;    // metres

        private float squashAt = -10f;
        private Vector3 animatedScale, writtenScale;
        private bool wroteScale;

        public bool IsSquashed { get { float t = Time.time - squashAt; return t >= 0f && t < SquashTotal; } }

        /// <summary>Flatten after 'delay' seconds (when the bucket comes down), then hop back up.</summary>
        public void Squash(float delay)
        {
            squashAt = Time.time + Mathf.Max(0f, delay);
            startedAt = -10f; // no lean on top of it
            if (hips == null) hips = FindDeep(transform, "Hips");
        }

        // Height factor and hop (metres) at time t into the squash. Width follows as 1 / sqrt(height), so the volume
        // looks about the same the whole time.
        private static void SquashCurve(float t, out float sy, out float lift)
        {
            lift = 0f;
            if (t < FlattenTime)
            {
                sy = Mathf.Lerp(1f, FlatY, Mathf.SmoothStep(0f, 1f, t / FlattenTime));
                return;
            }
            t -= FlattenTime;
            if (t < FlatHold)
            {
                float d = 1f - t / FlatHold;
                sy = FlatY + 0.035f * Mathf.Sin(t * 28f) * d * d;   // a jelly wobble on the ground, dying out
                return;
            }
            t -= FlatHold;
            if (t < PopTime)
            {
                float u = t / PopTime;
                lift = HopHeight * Mathf.Sin(Mathf.PI * u);
                sy = u < 0.4f
                    ? Mathf.Lerp(FlatY, 1.22f, Mathf.SmoothStep(0f, 1f, u / 0.4f))      // spring up tall
                    : Mathf.Lerp(1.22f, 0.88f, Mathf.SmoothStep(0f, 1f, (u - 0.4f) / 0.6f)); // round out, land squished
                return;
            }
            t -= PopTime;
            float v = Mathf.Clamp01(t / SettleTime);
            sy = 1f - 0.12f * Mathf.Cos(v * Mathf.PI * 3f) * Mathf.Exp(-3f * v) * (1f - v); // damped bounce to 1
        }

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
            if (IsSquashed) { ApplySquash(Time.time - squashAt); return; }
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

        private void ApplySquash(float t)
        {
            SquashCurve(t, out float sy, out float lift);
            float sxz = Mathf.Min(FlatWide, 1f / Mathf.Sqrt(Mathf.Max(0.05f, sy)));
            animatedScale = transform.localScale;
            transform.localScale = new Vector3(animatedScale.x * sxz, animatedScale.y * sy, animatedScale.z * sxz);
            writtenScale = transform.localScale;
            wroteScale = true;
            if (hips != null && lift > 0f)
            {
                animatedPos = hips.localPosition;
                animatedRot = hips.localRotation;
                hips.position += Vector3.up * lift;
                writtenPos = hips.localPosition;
                writtenRot = hips.localRotation;
                wrote = true;
            }
        }

        private void OnDisable() => Undo();

        // Put the animated pose back if nothing (no animator pass) has replaced what we wrote.
        private void Undo()
        {
            if (wroteScale)
            {
                if (transform.localScale == writtenScale) transform.localScale = animatedScale;
                wroteScale = false;
            }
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
