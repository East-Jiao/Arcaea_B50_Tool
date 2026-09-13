using System.Windows.Media;

namespace Arcaea_B50_Tool.Model
{
    /// <summary>
    /// 难度 → 颜色的映射
    /// </summary>
    public static class DifficultyPalette
    {
        public static SolidColorBrush For(string? difficulty)
        {
            Color color = difficulty switch
            {
                "Past" or "PST"      => Color.FromRgb(0xB1, 0xE1, 0x44), // Past 绿
                "Present" or "PRS"   => Color.FromRgb(0x4F, 0x9F, 0xD8), // Present 蓝
                "Future" or "FTR"    => Color.FromRgb(0xB9, 0x4D, 0xB0), // Future 紫
                "Beyond" or "BYD"    => Color.FromRgb(0xE8, 0x37, 0x3C), // Beyond 红
                "Eternal" or "ETR"   => Color.FromRgb(0xE0, 0xB8, 0x4D), // Eternal 金
                "Inscribed" or "INS" => Color.FromRgb(0x3C, 0xC8, 0xA0), // Inscribed 青
                _                    => Colors.Gray,
            };
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
