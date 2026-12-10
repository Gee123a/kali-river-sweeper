using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Editor
{
    public static partial class KaliCoreQaTests
    {
        // Chaos bug-test (10 Dec): mashing [U] 2,140 times wrapped money to minus Rp 2.1 billion.
        private static void VerifyMoneySaturates()
        {
            using (QaContext ctx = new QaContext())
            {
                RiverGameManager gm = ctx.Manager;
                gm.rupiah = int.MaxValue - 500000;
                gm.cumulativeEarnings = int.MaxValue - 10;
                gm.GrantRupiah(1000000);
                Assert(gm.rupiah == int.MaxValue, $"money saturates at int.MaxValue instead of wrapping (got {gm.rupiah})");
                Assert(gm.cumulativeEarnings == int.MaxValue, $"lifetime earnings saturate too (got {gm.cumulativeEarnings})");
                gm.GrantRupiah(1000000);
                Assert(gm.rupiah == int.MaxValue, "another [U] at the cap keeps money at the cap");
            }
        }
    }
}
