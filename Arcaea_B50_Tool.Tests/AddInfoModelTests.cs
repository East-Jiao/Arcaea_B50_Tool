using System.IO;
using Arcaea_B50_Tool.Model;
using Xunit;

namespace Arcaea_B50_Tool.Tests;

/// <summary>
/// 成绩记录的增、改、删与曲绘落盘。重点盯三条项目约定：
/// 1. 格式认魔数不认扩展名（PNG 内容存成 .jpg 也要认出来）；
/// 2. 同名曲绘是共享的——删/改名前先问"还有谁在用"；
/// 3. songs.json 损坏时写路径必须拒绝写入，不能把用户数据覆盖掉。
/// </summary>
public class AddInfoModelTests
{
    // ===== DetectExtension：魔数识别 =====

    public static TheoryData<byte[], string> KnownMagicBytes => new()
    {
        { new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x00 }, ".jpg" },
        { new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, ".png" },
        { new byte[] { 0x47, 0x49, 0x46, 0x38, 0x37, 0x61 }, ".gif" },  // GIF87a
        { new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, ".gif" },  // GIF89a
        { new byte[] { 0x42, 0x4D, 0x36, 0x00 }, ".bmp" },
        { new byte[] { 0x52, 0x49, 0x46, 0x46, 0x00, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50 }, ".webp" },
    };

    [Theory]
    [MemberData(nameof(KnownMagicBytes))]
    public void DetectExtension_KnownMagicBytes_ReturnsExtension(byte[] bytes, string expected)
    {
        Assert.Equal(expected, AddInfoModel.DetectExtension(bytes));
    }

    public static TheoryData<byte[]?> UnknownBytes => new()
    {
        { null },
        { [] },                                                                     // 空数组
        { new byte[] { 0x6E, 0x6F, 0x74, 0x20, 0x61, 0x6E, 0x20, 0x69, 0x6D, 0x61, 0x67, 0x65 } }, // "not an image"
        { new byte[] { 0xFF, 0xD8 } },                                              // 太短，凑不齐 JPEG 魔数
        { new byte[] { 0x47, 0x49, 0x46, 0x38, 0x35, 0x61 } },                      // GIF85a：不是合法版本
        { new byte[] { 0x52, 0x49, 0x46, 0x46, 0x00, 0x00, 0x00, 0x00, 0x41, 0x56, 0x49, 0x20 } }, // RIFF 但不是 WEBP
    };

    [Theory]
    [MemberData(nameof(UnknownBytes))]
    public void DetectExtension_UnknownBytes_ReturnsNull(byte[]? bytes)
    {
        // 认不出来必须返回 null，由调用方明确报失败——绝不假装成功
        Assert.Null(AddInfoModel.DetectExtension(bytes));
    }

    // ===== IsSafeName：曲名要能当文件名 =====

    [Theory]
    [InlineData("正常曲名")]
    [InlineData("Song Name 01")]
    [InlineData("GB50-仲裁")]
    public void IsSafeName_LegalNames_ReturnsTrue(string name) => Assert.True(AddInfoModel.IsSafeName(name));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"a\b")]
    [InlineData("a/b")]
    [InlineData("a:b")]
    [InlineData("a*b")]
    [InlineData("a?b")]
    [InlineData("a\"b")]
    [InlineData("a<b")]
    [InlineData("a>b")]
    [InlineData("a|b")]
    public void IsSafeName_IllegalNames_ReturnsFalse(string? name) => Assert.False(AddInfoModel.IsSafeName(name));

    // ===== AddInfo / UpdateInfo / DeleteInfo：走真实文件 =====

    [Fact]
    public void AddInfo_WritesRecord_AndSavesImageWithMagicByteExtension()
    {
        string name = TestData.UniqueName("AddPng");
        TestData.DeleteIfExists(TestData.SongsJson);

        try
        {
            AddInfoModel model = new();
            bool ok = model.AddInfo(new SongData
            {
                SongName = name,
                Difficulty = "Future",
                Level = 12.0f,
                Score = 9_900_000,
                ImageData = TestData.MakePng(), // PNG 字节
            });

            Assert.True(ok, model.LastError);
            Assert.Contains(new SongDataService().LoadAllSongs(), s => s.SongName == name);
            // 扩展名由魔数决定：PNG 字节就落 .png
            Assert.True(File.Exists(Path.Combine(TestData.ImageBaseDir, name + ".png")));
        }
        finally
        {
            Cleanup(name);
        }
    }

    [Fact]
    public void AddInfo_DuplicateNameAndDifficulty_FailsWithReason()
    {
        string name = TestData.UniqueName("AddDup");
        TestData.DeleteIfExists(TestData.SongsJson);

        try
        {
            AddInfoModel model = new();
            SongData song = new() { SongName = name, Difficulty = "Past", Level = 11.0f, Score = 9_600_000 };

            Assert.True(model.AddInfo(song), model.LastError);
            Assert.False(model.AddInfo(new SongData { SongName = name, Difficulty = "Past", Level = 11.0f, Score = 9_700_000 }));
            Assert.Contains("已经录过", model.LastError);

            // 同名不同难度不算重复
            Assert.True(model.AddInfo(new SongData { SongName = name, Difficulty = "Future", Level = 12.0f, Score = 9_800_000 }), model.LastError);
        }
        finally
        {
            Cleanup(name);
        }
    }

    [Fact]
    public void AddInfo_CorruptedSongsJson_RefusesToWrite_AndKeepsFile()
    {
        const string corrupted = "{ 这不是 json";
        Directory.CreateDirectory(TestData.DataDir);
        File.WriteAllText(TestData.SongsJson, corrupted);

        try
        {
            AddInfoModel model = new();
            bool ok = model.AddInfo(new SongData { SongName = TestData.UniqueName("Corrupt"), Difficulty = "Future", Level = 11.0f, Score = 9_600_000 });

            Assert.False(ok);
            Assert.NotNull(model.LastError);
            // 写路径遇到损坏文件必须中止，不能把用户剩下能救的数据覆盖掉
            Assert.Equal(corrupted, File.ReadAllText(TestData.SongsJson));
        }
        finally
        {
            TestData.DeleteIfExists(TestData.SongsJson);
        }
    }

    [Fact]
    public void UpdateInfo_Rename_MovesImage_WhenNoSiblingUsesIt()
    {
        string oldName = TestData.UniqueName("RenOld");
        string newName = TestData.UniqueName("RenNew");
        TestData.DeleteIfExists(TestData.SongsJson);

        try
        {
            AddInfoModel model = new();
            Assert.True(model.AddInfo(new SongData
            {
                SongName = oldName, Difficulty = "Future", Level = 12.0f, Score = 9_900_000,
                ImageData = TestData.MakePng(),
            }), model.LastError);

            SongData original = new() { SongName = oldName, Difficulty = "Future", Level = 12.0f, Score = 9_900_000 };
            SongData updated = new() { SongName = newName, Difficulty = "Future", Level = 12.5f, Score = 9_950_000 };

            Assert.True(model.UpdateInfo(original, updated), model.LastError);

            // 曲绘跟着改名：旧文件没了，新文件在
            Assert.False(File.Exists(Path.Combine(TestData.ImageBaseDir, oldName + ".png")));
            Assert.True(File.Exists(Path.Combine(TestData.ImageBaseDir, newName + ".png")));
            // 录入时间保持不变
            Assert.NotNull(updated.Created);
        }
        finally
        {
            Cleanup(oldName, newName);
        }
    }

    [Fact]
    public void UpdateInfo_Rename_CopiesImage_WhenSiblingStillUsesIt()
    {
        string shared = TestData.UniqueName("Share");
        string renamed = TestData.UniqueName("ShareRenamed");
        TestData.DeleteIfExists(TestData.SongsJson);

        try
        {
            AddInfoModel model = new();
            // 同一曲名两个难度，共享一张曲绘
            Assert.True(model.AddInfo(new SongData
            {
                SongName = shared, Difficulty = "Future", Level = 12.0f, Score = 9_900_000,
                ImageData = TestData.MakePng(),
            }), model.LastError);
            Assert.True(model.AddInfo(new SongData { SongName = shared, Difficulty = "Past", Level = 11.0f, Score = 9_600_000 }), model.LastError);

            SongData original = new() { SongName = shared, Difficulty = "Future", Level = 12.0f, Score = 9_900_000 };
            SongData updated = new() { SongName = renamed, Difficulty = "Future", Level = 12.0f, Score = 9_900_000 };

            Assert.True(model.UpdateInfo(original, updated), model.LastError);

            // 兄弟记录还在用旧曲名：图是复制不是搬走，两边都得有
            Assert.True(File.Exists(Path.Combine(TestData.ImageBaseDir, shared + ".png")), "Past 难度还指着这张图，不能被搬走");
            Assert.True(File.Exists(Path.Combine(TestData.ImageBaseDir, renamed + ".png")));
        }
        finally
        {
            Cleanup(shared, renamed);
        }
    }

    [Fact]
    public void DeleteInfo_RemovesImage_OnlyWhenNoSiblingRemains()
    {
        string name = TestData.UniqueName("DelShared");
        TestData.DeleteIfExists(TestData.SongsJson);

        try
        {
            AddInfoModel model = new();
            Assert.True(model.AddInfo(new SongData
            {
                SongName = name, Difficulty = "Future", Level = 12.0f, Score = 9_900_000,
                ImageData = TestData.MakePng(),
            }), model.LastError);
            Assert.True(model.AddInfo(new SongData { SongName = name, Difficulty = "Past", Level = 11.0f, Score = 9_600_000 }), model.LastError);

            // 删 Future：Past 还在用这个曲名，图必须留着
            Assert.True(model.DeleteInfo(new SongData { SongName = name, Difficulty = "Future" }));
            Assert.True(File.Exists(Path.Combine(TestData.ImageBaseDir, name + ".png")), "还有 Past 记录在用，曲绘不能删");

            // 再删 Past：没有记录了，曲绘跟着删
            Assert.True(model.DeleteInfo(new SongData { SongName = name, Difficulty = "Past" }));
            Assert.False(File.Exists(Path.Combine(TestData.ImageBaseDir, name + ".png")));
            Assert.DoesNotContain(name, new SongDataService().LoadAllSongs().Select(s => s.SongName));
        }
        finally
        {
            Cleanup(name);
        }
    }

    [Fact]
    public void DeleteInfo_MissingRecord_FailsWithReason()
    {
        AddInfoModel model = new();
        Assert.False(model.DeleteInfo(new SongData { SongName = TestData.UniqueName("Ghost"), Difficulty = "Future" }));
        Assert.NotNull(model.LastError);
    }

    private static void Cleanup(params string[] songNames)
    {
        foreach (string name in songNames)
        {
            foreach (string extension in CoverImageStore.Extensions)
            {
                TestData.DeleteIfExists(Path.Combine(TestData.ImageBaseDir, name + extension));
            }
            CoverImageStore.Invalidate(name);
        }
        TestData.DeleteIfExists(TestData.SongsJson);
    }
}