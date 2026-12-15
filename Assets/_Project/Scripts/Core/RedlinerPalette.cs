using UnityEngine;

namespace Redliner.Core
{
    /// <summary>
    /// Single source of truth for the Twilight Ruins / Small Magic color palette.
    /// Every material, light, fog, particle, and shader tint reads from here.
    /// </summary>
    public static class RedlinerPalette
    {
        public static readonly Color Floor = Hex("#6B7387");
        public static readonly Color Stone = Hex("#4C5366");
        public static readonly Color Trim = Hex("#33394A");
        public static readonly Color PlayerPrimary = Hex("#D9DEE8");
        public static readonly Color PlayerSecondary = Hex("#495266");
        public static readonly Color BossPrimary = Hex("#4A4F5C");
        public static readonly Color BossAccent = Hex("#E84A3A");
        public static readonly Color AccentRune = Hex("#61BDFF");
        public static readonly Color Dust = Hex("#8D95A8");

        public static readonly Color Sun = Hex("#FFE0B8");
        public static readonly Color SkyTop = Hex("#1F2A4D");
        public static readonly Color SkyEquator = Hex("#4A5D82");
        public static readonly Color SkyGround = Hex("#24293B");
        public static readonly Color Fog = Hex("#445880");

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : MagentaFallback;
        }

        private static readonly Color MagentaFallback = new Color(1f, 0f, 1f, 1f);
    }
}
