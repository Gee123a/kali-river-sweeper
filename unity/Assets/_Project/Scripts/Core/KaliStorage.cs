using System;

namespace KaliRiverSweeper.Core
{
    [Serializable]
    public sealed class KaliStorage
    {
        public enum Holder
        {
            Hands,
            Sack,
            Sampan,
            Excavator,
            Gerobak
        }

        private readonly int[,] counts = new int[5, 3];

        public static Holder ActiveHolder(bool hasGerobak, bool hasSack, bool hasSampan, bool hasExcavator,
            bool inBoat, bool aboardExcavator, bool excavatorBoardingImplemented = false)
        {
            if (hasExcavator && aboardExcavator) return Holder.Excavator;
            if (hasSampan && inBoat) return Holder.Sampan;
            // ponytail: Phase 2 uses the owned excavator hold until boarding is wired.
            if (hasExcavator && !excavatorBoardingImplemented) return Holder.Excavator;
            if (hasGerobak) return Holder.Gerobak;
            return hasSack ? Holder.Sack : Holder.Hands;
        }

        public static int Capacity(Holder holder) => holder switch
        {
            Holder.Hands => 100,
            Holder.Sack => 500,
            Holder.Sampan => 1200,
            Holder.Excavator => 3000,
            Holder.Gerobak => 1000,
            _ => throw new ArgumentOutOfRangeException(nameof(holder))
        };

        public static int PurchasePrice(Holder holder) => holder switch
        {
            Holder.Hands => 0,
            Holder.Sack => 3000,
            Holder.Sampan => 166000,
            Holder.Excavator => 1589000,
            Holder.Gerobak => 400000,
            _ => throw new ArgumentOutOfRangeException(nameof(holder))
        };

        public int CountOf(Holder holder, WasteClass wasteClass) => counts[(int)holder, (int)wasteClass];

        public int Free(Holder holder) => Capacity(holder)
            - CountOf(holder, WasteClass.Normal)
            - CountOf(holder, WasteClass.Medical)
            - CountOf(holder, WasteClass.Biohazard);

        public int Add(Holder holder, WasteClass wasteClass, int amount)
        {
            int added = Math.Max(0, Math.Min(amount, Free(holder)));
            counts[(int)holder, (int)wasteClass] += added;
            return added;
        }

        public int Remove(Holder holder, WasteClass wasteClass, int amount)
        {
            int removed = Math.Max(0, Math.Min(amount, CountOf(holder, wasteClass)));
            counts[(int)holder, (int)wasteClass] -= removed;
            return removed;
        }

        public static int GrabAmount(int lift, int free, int available) =>
            Math.Max(0, Math.Min(lift, Math.Min(free, available)));

        public static int PayPerBundle(WasteClass wasteClass) => wasteClass switch
        {
            WasteClass.Normal => 200,
            WasteClass.Medical => 450,
            WasteClass.Biohazard => 700,
            _ => throw new ArgumentOutOfRangeException(nameof(wasteClass))
        };

        // Keep fractional rates until the caller rounds the full delivery payout.
        public static decimal PayPerBundle(WasteClass wasteClass, int trust, bool underAudit) =>
            PayPerBundle(wasteClass) * (trust >= 70 ? 1.15m : underAudit ? 0.75m : 1m);

        public static int PengepulPayPerBundle(WasteClass wasteClass) => PayPerBundle(wasteClass) / 2;

        public static int TrustDelta(int bundleCount, bool correctStation)
        {
            if (bundleCount <= 0) return 0;
            int magnitude = Math.Min(10, Math.Max(1, bundleCount / 5));
            return correctStation ? magnitude : -magnitude;
        }

        public static int WrongStationFine(WasteClass wasteClass, int bundleCount)
        {
            int finePerBundle = wasteClass switch
            {
                WasteClass.Normal => 20,
                WasteClass.Medical => 40,
                WasteClass.Biohazard => 60,
                _ => throw new ArgumentOutOfRangeException(nameof(wasteClass))
            };
            return checked(Math.Max(0, bundleCount) * finePerBundle);
        }
    }
}
