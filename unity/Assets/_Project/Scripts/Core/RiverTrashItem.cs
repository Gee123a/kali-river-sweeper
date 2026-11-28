using UnityEngine;

namespace KaliRiverSweeper.Core
{
    /// <summary>
    /// Waste class tag for trash prefabs. Phase 1: river bundles are not GameObjects (KaliBundleField draws and
    /// tracks them), so this component never registers with RiverGameManager.
    /// </summary>
    public class RiverTrashItem : MonoBehaviour
    {
        public WasteClass wasteClass = WasteClass.Normal;
        public int trashUnits = 1;

        private void Awake()
        {
            if (wasteClass == WasteClass.Normal)
            {
                wasteClass = InferWasteClassFromName(gameObject.name);
            }
        }

        public static WasteClass InferWasteClassFromName(string objName)
        {
            if (string.IsNullOrEmpty(objName)) return WasteClass.Normal;
            string lower = objName.ToLowerInvariant();
            if (lower.Contains("biohazard") || lower.Contains("radioactive") || lower.Contains("toxic") || lower.Contains("drum"))
            {
                return WasteClass.Biohazard;
            }
            if (lower.Contains("medical") || lower.Contains("syringe") || lower.Contains("medis") || lower.Contains("jarum"))
            {
                return WasteClass.Medical;
            }
            return WasteClass.Normal;
        }
    }
}
