using System.IO;
using Arcaea_B50_Tool.Model;
using Xunit;

namespace Arcaea_B50_Tool.Tests;

/// <summary>
/// songs.json 的读写：原子写（.tmp → 整体替换）、损坏文件只读不炸。
/// </summary>
public class SongDataServiceTests
{
    [Fact]
    public void SaveAll_Then_LoadAllSongs_RoundTrips()
    {
        TestData.DeleteIfExists(TestData.SongsJson);
        List<SongData> songs =
        [
            new() { SongName = TestData.UniqueName("RT1"), Difficulty = "Future", Level = 12.3f, Score = 9_950_000, Artist = "测试曲师" },
            new() { SongName = TestData.UniqueName("RT2"), Difficulty = "Eternal", Level = 13.0f, Score = 10_000_000 },
        ];

        try
        {
            Assert.Null(SongDataService.SaveAll(songs));

            List<SongData> loaded = new SongDataService().LoadAllSongs();
            Assert.Equal(2, loaded.Count);
            Assert.Equal("测试曲师", loaded[0].Artist);
            Assert.Equal(12.3f, loaded[0].Level);
            Assert.Equal(10_000_000u, loaded[1].Score);

            // 原子写：不允许留下 .tmp 残file
            Assert.False(File.Exists(TestData.SongsJson + ".tmp"));
        }
        finally
        {
            TestData.DeleteIfExists(TestData.SongsJson, TestData.SongsJson + ".tmp");
        }
    }

    [Fact]
    public void LoadAllSongs_MissingFile_ReturnsEmpty()
    {
        TestData.DeleteIfExists(TestData.SongsJson);
        Assert.Empty(new SongDataService().LoadAllSongs());
    }

    [Fact]
    public void LoadAllSongs_CorruptedFile_ReturnsEmptyWithoutThrowing()
    {
        Directory.CreateDirectory(TestData.DataDir);
        File.WriteAllText(TestData.SongsJson, "[{broken");

        try
        {
            // 成绩库坏了就当作没有：界面显示空列表，总好过点一下崩一下
            Assert.Empty(new SongDataService().LoadAllSongs());
        }
        finally
        {
            TestData.DeleteIfExists(TestData.SongsJson);
        }
    }

    [Fact]
    public void SaveAll_ReturnsErrorReason_WhenWriteFails()
    {
        // 把 songs.json 设成只读，模拟"写盘失败"：.tmp 能写进去，但整体替换那一步会被系统拒绝。
        // SaveAll 必须返回具体的失败原因给界面显示，而不是抛异常。
        Directory.CreateDirectory(TestData.DataDir);
        File.WriteAllText(TestData.SongsJson, "[]");
        File.SetAttributes(TestData.SongsJson, FileAttributes.ReadOnly);

        try
        {
            string? error = SongDataService.SaveAll([new SongData { SongName = "X", Difficulty = "Future" }]);
            Assert.NotNull(error);
        }
        finally
        {
            File.SetAttributes(TestData.SongsJson, FileAttributes.Normal);
            TestData.DeleteIfExists(TestData.SongsJson, TestData.SongsJson + ".tmp");
        }
    }
}