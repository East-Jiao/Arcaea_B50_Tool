using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace Arcaea_B50_Tool.Model
{
    /// <summary>
    /// 难度 → 颜色的映射。
    ///
    /// 画刷在这里一次性建好、冻结、缓存：卡片的 DifficultyBrush 是属性 getter，
    /// 每次读都会调 For()——现场 new SolidColorBrush 会让卡片墙每帧刷新都造一批垃圾对象。
    /// Frozen 之后还能跨线程共享（海报导出在线程池上排版同一批画刷）。
    /// </summary>
    public static class DifficultyPalette
    {
        private static readonly Dictionary<string, SolidColorBrush> Brushes =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["Past"]      = Frozen(Color.FromRgb(0x87, 0xCE, 0xEB)), // Past 浅蓝
                ["PST"]       = Frozen(Color.FromRgb(0x87, 0xCE, 0xEB)),
                ["Present"]   = Frozen(Color.FromRgb(0x90, 0xEE, 0x90)), // Present 浅绿
                ["PRS"]       = Frozen(Color.FromRgb(0x90, 0xEE, 0x90)),
                ["Future"]    = Frozen(Color.FromRgb(0xB9, 0x4D, 0xB0)), // Future 紫（不变）
                ["FTR"]       = Frozen(Color.FromRgb(0xB9, 0x4D, 0xB0)),
                ["Beyond"]    = Frozen(Color.FromRgb(0xE8, 0x37, 0x3C)), // Beyond 红（不变）
                ["BYD"]       = Frozen(Color.FromRgb(0xE8, 0x37, 0x3C)),
                ["Eternal"]   = Frozen(Color.FromRgb(0xD9, 0xC9, 0xF0)), // Eternal 淡白紫
                ["ETR"]       = Frozen(Color.FromRgb(0xD9, 0xC9, 0xF0)),
                ["Inscribed"] = Frozen(Color.FromRgb(0x1F, 0x4F, 0xA8)), // Inscribed 深蓝
                ["INS"]       = Frozen(Color.FromRgb(0x1F, 0x4F, 0xA8)),
            };

        private static readonly SolidColorBrush Fallback = Frozen(Colors.Gray);

        public static SolidColorBrush For(string? difficulty)
            => difficulty is not null && Brushes.TryGetValue(difficulty, out var brush)
                ? brush
                : Fallback;

        private static SolidColorBrush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}