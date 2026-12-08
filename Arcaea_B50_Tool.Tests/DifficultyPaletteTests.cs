using System.Windows.Media;
using Arcaea_B50_Tool.Model;
using Xunit;

namespace Arcaea_B50_Tool.Tests;

/// <summary>
/// 难度配色：Past 浅蓝、Present 浅绿、Future/Beyond 不变、Eternal 淡白紫、Inscribed 深蓝。
/// 这组颜色是产品定的，改动必须有明确理由——测试就是防止"顺手调个色"把约定改了。
/// </summary>
public class DifficultyPaletteTests
{
    public static TheoryData<string, string, byte, byte, byte> KnownDifficulties => new()
    {
        // 全称, 缩写, R, G, B
        { "Past",      "PST", 0x87, 0xCE, 0xEB }, // 浅蓝
        { "Present",   "PRS", 0x90, 0xEE, 0x90 }, // 浅绿
        { "Future",    "FTR", 0xB9, 0x4D, 0xB0 }, // 紫（不变）
        { "Beyond",    "BYD", 0xE8, 0x37, 0x3C }, // 红（不变）
        { "Eternal",   "ETR", 0xD9, 0xC9, 0xF0 }, // 淡白紫
        { "Inscribed", "INS", 0x1F, 0x4F, 0xA8 }, // 深蓝
    };

    [Theory]
    [MemberData(nameof(KnownDifficulties))]
    public void For_KnownDifficulty_ReturnsExpectedColor(string fullName, string abbreviation, byte r, byte g, byte b)
    {
        Color expected = Color.FromRgb(r, g, b);
        Assert.Equal(expected, DifficultyPalette.For(fullName).Color);
        Assert.Equal(expected, DifficultyPalette.For(abbreviation).Color);
    }

    [Theory]
    [InlineData("past")]
    [InlineData("PAST")]
    [InlineData("Inscribed")]
    [InlineData("ins")]
    public void For_IsCaseInsensitive(string difficulty)
    {
        // songs.json 里的难度名大小写不受控，查表必须不区分大小写
        Assert.NotEqual(Colors.Gray, DifficultyPalette.For(difficulty).Color);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Missing")]
    [InlineData("Futuree")]
    public void For_UnknownDifficulty_ReturnsGray(string? difficulty)
    {
        Assert.Equal(Colors.Gray, DifficultyPalette.For(difficulty).Color);
    }

    [Fact]
    public void For_DifferentDifficulties_HaveDifferentColors()
    {
        // 六种难度两两不同色，否则卡片上分不清
        var colors = new[] { "Past", "Present", "Future", "Beyond", "Eternal", "Inscribed" }
            .Select(DifficultyPalette.For)
            .Select(b => b.Color)
            .ToList();
        Assert.Equal(6, colors.Distinct().Count());
    }

    [Fact]
    public void For_ReturnsCachedFrozenBrush()
    {
        // 项目约定：画刷静态缓存 + Frozen。卡片 VM 的属性 getter 每次都调 For()，
        // 现场 new 画刷会让卡片墙刷新时造一堆垃圾对象。
        SolidColorBrush first = DifficultyPalette.For("Future");
        SolidColorBrush second = DifficultyPalette.For("Future");

        Assert.Same(first, second);
        Assert.True(first.IsFrozen);
        Assert.True(DifficultyPalette.For(null).IsFrozen);
    }
}