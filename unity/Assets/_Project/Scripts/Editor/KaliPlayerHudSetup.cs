using UnityEditor;
using UnityEngine;
using KaliRiverSweeper.Core;
using KaliRiverSweeper.Player;

namespace KaliRiverSweeper.Editor
{
    /// <summary>Creates the KaliHud object under the world root and wires its fonts and ink icons. Idempotent.</summary>
    public static class KaliPlayerHudSetup
    {
        public const string ObjectName = "HUD_Kali";

        public static void Setup(Transform root)
        {
            if (root == null) return;
            Transform holder = root.Find(ObjectName);
            if (holder == null)
            {
                holder = new GameObject(ObjectName).transform;
                holder.SetParent(root, false);
            }
            KaliHud hud = holder.GetComponent<KaliHud>();
            if (hud == null) hud = holder.gameObject.AddComponent<KaliHud>();

            const string fonts = "Assets/_Project/UI/Fonts/";
            hud.headingFont = AssetDatabase.LoadAssetAtPath<Font>(fonts + "BarlowCondensed-Bold.ttf");
            hud.subheadFont = AssetDatabase.LoadAssetAtPath<Font>(fonts + "BarlowCondensed-SemiBold.ttf");
            hud.monoFont = AssetDatabase.LoadAssetAtPath<Font>(fonts + "IBMPlexMono-SemiBold.ttf");

            if (!System.IO.File.Exists(KaliToolIconBaker.PathFor(1))) KaliToolIconBaker.Bake();
            hud.toolIcons = new Texture2D[ToolCatalog.AllTools.Count];
            for (int i = 0; i < hud.toolIcons.Length; i++)
                hud.toolIcons[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(KaliToolIconBaker.PathFor(i + 1));
            string[] waste = { "Normal", "Medical", "Bio", "Jammed" };
            KaliShop shop = holder.GetComponent<KaliShop>();
            if (shop == null) shop = holder.gameObject.AddComponent<KaliShop>();
            // Check the last item: a newer item (the crew card) has no icon file yet while the first one exists.
            if (!System.IO.File.Exists(KaliToolIconBaker.UpgradePath(KaliShop.Items.Length - 1))) KaliToolIconBaker.BakeUpgrades();
            shop.upgradeIcons = new Texture2D[KaliShop.Items.Length];
            for (int i = 0; i < shop.upgradeIcons.Length; i++)
                shop.upgradeIcons[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(KaliToolIconBaker.UpgradePath(i));

            hud.wasteIcons = new Texture2D[waste.Length];
            for (int i = 0; i < waste.Length; i++)
                hud.wasteIcons[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/_Project/HudArt/Icon_Pickup_{waste[i]}.png");

            const string hudKit = "Assets/_Project/Branding/HUD/";
            hud.woodBoard = AssetDatabase.LoadAssetAtPath<Sprite>(hudKit + "T_HUD_Board.png");
            hud.woodPaper = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/UI/Sprites/T_HUD_Paper_Clean.png")
                ?? AssetDatabase.LoadAssetAtPath<Sprite>(hudKit + "T_HUD_Paper.png");
            hud.woodSign = AssetDatabase.LoadAssetAtPath<Sprite>(hudKit + "T_HUD_Sign.png");
            hud.woodRack = AssetDatabase.LoadAssetAtPath<Sprite>(hudKit + "T_HUD_Rack.png");
            hud.woodNail = AssetDatabase.LoadAssetAtPath<Sprite>(hudKit + "T_HUD_Nail.png");
        }
    }
}
