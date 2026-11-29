using System;
using UnityEngine;

namespace KaliRiverSweeper.Core
{
    public sealed class KaliTruckService : MonoBehaviour
    {
        private const float PaymentSeconds = 40f;
        private const float TravelSeconds = 10f;
        private const float LoadingSeconds = 5f;

        // ponytail: one straight out-and-back route. Place both points on the same bank, off the bridge.
        public Transform startPoint;
        public Transform stopPoint;
        public Transform truckVisual;

        public bool IsBusy => pendingPayment > 0;
        public event Action<int> OnPayment;

        private Vector3 startPosition;
        private Vector3 stopPosition;
        private double elapsed;
        private int pendingPayment;

        public bool Call(int normal, int medical, int biohazard)
        {
            if (IsBusy || normal < 0 || medical < 0 || biohazard < 0) return false;

            long stationPrice = (long)normal * KaliStorage.PayPerBundle(WasteClass.Normal)
                + (long)medical * KaliStorage.PayPerBundle(WasteClass.Medical)
                + (long)biohazard * KaliStorage.PayPerBundle(WasteClass.Biohazard);
            long payment = stationPrice * 70 / 100;
            if (payment == 0 || payment > int.MaxValue) return false;

            pendingPayment = (int)payment;
            elapsed = 0d;
            startPosition = startPoint != null ? startPoint.position : transform.position;
            stopPosition = stopPoint != null ? stopPoint.position : startPosition;
            MoveVisual();
            return true;
        }

        private void Update() => Step(Time.deltaTime);

        public void Step(float dt)
        {
            if (!IsBusy || !(dt > 0f)) return;

            elapsed = Math.Min(PaymentSeconds, elapsed + dt);
            MoveVisual();
            if (elapsed < PaymentSeconds) return;

            int payment = pendingPayment;
            pendingPayment = 0;
            OnPayment?.Invoke(payment);
        }

        private void MoveVisual()
        {
            if (truckVisual == null) return;

            float departure = TravelSeconds + LoadingSeconds;
            bool leaving = elapsed >= departure;
            truckVisual.position = leaving
                ? Vector3.Lerp(stopPosition, startPosition, ((float)elapsed - departure) / TravelSeconds)
                : Vector3.Lerp(startPosition, stopPosition, (float)elapsed / TravelSeconds);

            Vector3 forward = leaving ? startPosition - stopPosition : stopPosition - startPosition;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f)
                truckVisual.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }
    }
}
