using UnityEngine;

namespace NeonSurvivor
{
    /// <summary>
    /// Single source of truth for the Minimalist Geometric Neon color palette.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Floor = Hex("#0D111C");
        public static readonly Color ArenaGrid = Hex("#1A233A");
        public static readonly Color ArenaBorder = Hex("#2B3B63");

        public static readonly Color PlayerPrimary = Hex("#19E6FF");
        public static readonly Color PlayerSecondary = Hex("#B8FBFF");

        public static readonly Color EnemyChaser = Hex("#FF3B6B");
        public static readonly Color EnemyDasher = Hex("#FF9F1C");

        public static readonly Color Projectile = Hex("#5CF2FF");
        public static readonly Color ExpGem = Hex("#4DFF88");
        public static readonly Color AccentGold = Hex("#FFE64D");

        public static readonly Color PanelBg = new Color(0.071f, 0.094f, 0.161f, 0.88f);
        public static readonly Color CardBg = new Color(0.110f, 0.149f, 0.247f, 0.96f);
        public static readonly Color CardHover = new Color(0.165f, 0.224f, 0.369f, 1f);

        public static readonly Color TextPrimary = Hex("#F2F6FF");
        public static readonly Color TextMuted = Hex("#8C9BB8");
        public static readonly Color DamageFlash = Hex("#FFFFFF");
        public static readonly Color Abyss = Hex("#06080F");

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.magenta;
        }
    }
}
