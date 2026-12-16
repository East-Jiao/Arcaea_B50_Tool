using System.IO;
using Arcaea_B50_Tool.Model;
using Xunit;

namespace Arcaea_B50_Tool.Tests;

/// <summary>
/// 牌子库（Data/medals.json）与牌子图片（Image/Medals/）的增删改。
/// 牌子没有名字，靠 Id 定位；图片文件名由服务生成（medal_时间戳_随机串.扩展名）。
/// 文件型测试都写在测试输出目录下并自行清理，不会碰真实数据。
/// </summary>
public class MedalServiceTests : IDisposable
{
    public MedalServiceTests()
    {
        // 每个测试从"没有任何牌子"开始，不受其它测试残留影响
        TestData.DeleteIfExists(TestData.MedalsJson);
    }

    public void Dispose()
    {
        TestData.DeleteIfExists(TestData.MedalsJson);
        // 清掉测试期间生成的牌子图片（文件名都是 medal_ 前缀，测试输出目录里只有这些）
        if (Directory.Exists(TestData.MedalsImageDir))
        {
            foreach (string file in Directory.GetFiles(TestData.MedalsImageDir, "medal_*"))
            {
                try { File.Delete(file); } catch (IOException) { }
            }
        }
    }

    private static string MedalImagePath(Medal medal)
        => Path.Combine(TestData.MedalsImageDir, medal.ImageFile!);

    [Fact]
    public void AddMedal_WritesRecordAndImageFile()
    {
        MedalService service = new();
        Medal medal = new()
        {
            ImageData = TestData.MakePng(),
            Songs = { new MedalSong { SongName = "测试曲", Difficulty = "Future", TargetScore = 9_800_000 } },
        };

        Assert.True(service.AddMedal(medal));
        Assert.Null(service.LastError);

        Medal saved = Assert.Single(service.LoadAll());
        Assert.Equal(medal.Id, saved.Id);
        Assert.NotNull(saved.ImageFile);
        Assert.EndsWith(".png", saved.ImageFile); // 扩展名按图片魔数决定
        Assert.Single(saved.Songs);
        Assert.Equal("测试曲", saved.Songs[0].SongName);
        Assert.Equal(9_800_000u, saved.Songs[0].TargetScore);

        // 图片真的落盘到了 Image/Medals/
        Assert.True(File.Exists(MedalImagePath(saved)));
    }

    [Fact]
    public void AddMedal_NoImage_Fails()
    {
        MedalService service = new();
        Medal medal = new(); // 没有 ImageData

        Assert.False(service.AddMedal(medal));
        Assert.NotNull(service.LastError);
        Assert.Empty(service.LoadAll());
    }

    [Fact]
    public void AddMedal_UnrecognizedImageFormat_Fails()
    {
        MedalService service = new();
        Medal medal = new() { ImageData = [1, 2, 3, 4, 5] }; // 不是任何已知图片格式

        Assert.False(service.AddMedal(medal));
        Assert.Contains("格式", service.LastError);
        Assert.Empty(service.LoadAll());
    }

    [Fact]
    public void UpdateMedal_KeepsIdAndCreated_ReplacesSongs()
    {
        MedalService service = new();
        Medal medal = new() { ImageData = TestData.MakePng() };
        Assert.True(service.AddMedal(medal));

        Medal original = service.LoadAll()[0];
        DateTime created = original.Created;

        // 不带新图的修改：图片文件沿用，Id / 创建时间保持不变
        Medal updated = new()
        {
            ImageFile = original.ImageFile,
            Songs = { new MedalSong { SongName = "新曲", Difficulty = "Beyond", TargetScore = 10_000_000 } },
        };

        Assert.True(service.UpdateMedal(original, updated));

        Medal saved = Assert.Single(service.LoadAll());
        Assert.Equal(original.Id, saved.Id);
        Assert.Equal(created, saved.Created);
        Assert.Equal(original.ImageFile, saved.ImageFile);
        Assert.Equal("新曲", saved.Songs[0].SongName);
        Assert.Equal(10_000_000u, saved.Songs[0].TargetScore);
    }

    [Fact]
    public void UpdateMedal_WithNewImage_ReplacesImageFile()
    {
        MedalService service = new();
        Medal medal = new() { ImageData = TestData.MakePng() };
        Assert.True(service.AddMedal(medal));

        Medal original = service.LoadAll()[0];
        string oldImagePath = MedalImagePath(original);

        Medal updated = new() { ImageData = TestData.MakePng(4, 4) }; // 换一张新图
        Assert.True(service.UpdateMedal(original, updated));

        Medal saved = Assert.Single(service.LoadAll());
        Assert.Equal(original.Id, saved.Id);
        Assert.NotEqual(original.ImageFile, saved.ImageFile);
        Assert.False(File.Exists(oldImagePath)); // 旧图被删掉，不留孤儿文件
        Assert.True(File.Exists(MedalImagePath(saved)));
    }

    [Fact]
    public void DeleteMedal_RemovesRecordAndImage()
    {
        MedalService service = new();
        Medal medal = new() { ImageData = TestData.MakePng() };
        Assert.True(service.AddMedal(medal));

        Medal saved = service.LoadAll()[0];
        string imagePath = MedalImagePath(saved);

        Assert.True(service.DeleteMedal(saved));
        Assert.Empty(service.LoadAll());
        Assert.False(File.Exists(imagePath)); // 图片文件一并删除
    }

    [Fact]
    public void UpdateMedal_MissingId_Fails()
    {
        MedalService service = new();
        Medal ghost = new(); // 从没存进库里的牌子

        Assert.False(service.UpdateMedal(ghost, new Medal()));
        Assert.NotNull(service.LastError);
    }

    [Fact]
    public void DeleteMedal_MissingId_Fails()
    {
        MedalService service = new();

        Assert.False(service.DeleteMedal(new Medal()));
        Assert.NotNull(service.LastError);
    }

    [Fact]
    public void LoadAll_CorruptedJson_ReturnsEmpty()
    {
        Directory.CreateDirectory(TestData.DataDir);
        File.WriteAllText(TestData.MedalsJson, "{ not json at all");

        // 界面读取路径：坏了当作没有，不抛异常
        Assert.Empty(new MedalService().LoadAll());
    }

    [Fact]
    public void AddMedal_CorruptedExistingFile_AbortsWithoutOverwriting()
    {
        Directory.CreateDirectory(TestData.DataDir);
        File.WriteAllText(TestData.MedalsJson, "{ not json at all");

        MedalService service = new();
        Medal medal = new() { ImageData = TestData.MakePng() };

        // 写路径：读到损坏文件就中止，不把用户剩下能救的数据一起覆盖掉
        Assert.False(service.AddMedal(medal));
        Assert.Contains("medals.json", service.LastError);
        Assert.Equal("{ not json at all", File.ReadAllText(TestData.MedalsJson));
    }
}