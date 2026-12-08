using System.IO;
using Arcaea_B50_Tool.Model;
using Xunit;

namespace Arcaea_B50_Tool.Tests;

/// <summary>
/// B50 算法与快照读写。公式（README 第 3 节）：
///   分数 ≥ 1000 万：定数 + 2 + 0.2
///   980 万 ≤ 分数 &lt; 1000 万：定数 + 1 + (分数 − 980 万) / 20 万 + 0.2
///   分数 &lt; 980 万：max(0, 定数 + (分数 − 950 万) / 30 万 + 0.2)
/// 总 ptt = (Best50 总和 + Best10 总和) / 60。
/// </summary>
public class B50ServiceTests
{
    private static SongData Song(float level, uint score) => new() { Level = level, Score = score };

    // ===== SinglePtt：纯函数，边界值逐个钉死 =====

    [Theory]
    [InlineData(10_000_000, 13.2)]  // 满分：11 + 2 + 0.2
    [InlineData(10_010_000, 13.2)]  // 超过满分按一千万算
    [InlineData(9_900_000, 12.7)]   // 11 + 1 + 0.5 + 0.2
    [InlineData(9_800_000, 12.2)]   // 下边界：11 + 1 + 0 + 0.2
    [InlineData(9_650_000, 11.7)]   // 11 + 0.5 + 0.2
    [InlineData(9_500_000, 11.2)]   // 11 + 0 + 0.2
    [InlineData(9_200_000, 10.2)]   // 11 − 1 + 0.2
    public void SinglePtt_MatchesFormula(uint score, double expected)
    {
        Assert.Equal(expected, B50Service.SinglePtt(Song(11.0f, score)), 9);
    }

    [Fact]
    public void SinglePtt_LowScore_ClampsToZero()
    {
        // 定数 1、分数 0：1 − 31.67 + 0.2 < 0 → 取 0，不出负数
        Assert.Equal(0.0, B50Service.SinglePtt(Song(1.0f, 0)), 9);
    }

    [Fact]
    public void SinglePtt_NullScore_TreatedAsZero()
    {
        SongData song = Song(11.0f, 0);
        song.Score = null;
        Assert.Equal(0.0, B50Service.SinglePtt(song), 9);
    }

    [Fact]
    public void SinglePtt_NullLevel_TreatedAsZeroConstant()
    {
        // 定数缺失按 0 算：满分 = 0 + 2 + 0.2
        Assert.Equal(2.2, B50Service.SinglePtt(new SongData { Level = null, Score = 10_000_000 }), 9);
    }

    // ===== ComputeCurrent / Save / LoadAll：走真实文件 =====

    [Fact]
    public void ComputeCurrent_NoSongs_ReturnsNull()
    {
        TestData.DeleteIfExists(TestData.SongsJson);
        Assert.Null(new B50Service().ComputeCurrent());
    }

    [Fact]
    public void ComputeCurrent_RanksByPttDescending_AndComputesTotals()
    {
        string a = TestData.UniqueName("B50A");
        string b = TestData.UniqueName("B50B");
        string c = TestData.UniqueName("B50C");

        // ptt：a 最高（满分 13.2）、b 中（12.2）、c 最低（11.2）
        List<SongData> songs =
        [
            new() { SongName = a, Difficulty = "Future", Level = 11.0f, Score = 10_000_000 },
            new() { SongName = b, Difficulty = "Future", Level = 11.0f, Score = 9_800_000 },
            new() { SongName = c, Difficulty = "Past",   Level = 11.0f, Score = 9_500_000 },
        ];
        SongDataService.SaveAll(songs);

        try
        {
            B50Snapshot? snapshot = new B50Service().ComputeCurrent();
            Assert.NotNull(snapshot);
            Assert.Equal(3, snapshot!.Entries.Count);

            // 排名按 ptt 降序
            Assert.Equal([a, b, c], snapshot.Entries.Select(e => e.SongName!).ToArray());
            Assert.Equal([1, 2, 3], snapshot.Entries.Select(e => e.Rank).ToArray());

            // 总 ptt = (三首总和 + 前三总和) / 60 = (13.2 + 12.2 + 11.2) × 2 / 60
            double sum = 13.2 + 12.2 + 11.2;
            Assert.Equal(sum * 2 / 60, snapshot.TotalPtt, 9);
            Assert.Equal(sum / 3, snapshot.AvgBest50, 9);
            Assert.Equal(sum / 3, snapshot.AvgBest10, 9); // 不足 10 首时 Best10 = 全部
        }
        finally
        {
            TestData.DeleteIfExists(TestData.SongsJson);
        }
    }

    [Fact]
    public void ComputeCurrent_MoreThan50Songs_KeepsTop50()
    {
        List<SongData> songs = [];
        for (int i = 0; i < 60; i++)
        {
            songs.Add(new SongData
            {
                SongName = TestData.UniqueName("B50Top"),
                Difficulty = "Future",
                Level = 11.0f,
                Score = (uint)(9_500_000 + i * 10_000), // 分数互不相同，前 50 好认
            });
        }
        SongDataService.SaveAll(songs);

        try
        {
            B50Snapshot? snapshot = new B50Service().ComputeCurrent();
            Assert.NotNull(snapshot);
            Assert.Equal(50, snapshot!.Entries.Count);
            // 留下的必须是 ptt 最高的 50 首（分数最大的那些）
            Assert.All(snapshot.Entries, e => Assert.True(e.Score >= 9_500_000 + 10 * 10_000));
        }
        finally
        {
            TestData.DeleteIfExists(TestData.SongsJson);
        }
    }

    [Fact]
    public void Save_Then_LoadAll_RoundTrips()
    {
        TestData.DeleteIfExists(TestData.SongsJson);
        SongDataService.SaveAll(
        [
            new() { SongName = TestData.UniqueName("B50RT"), Difficulty = "Beyond", Level = 12.0f, Score = 9_900_000 },
        ]);

        try
        {
            B50Service service = new();
            B50Snapshot? snapshot = service.ComputeCurrent();
            Assert.NotNull(snapshot);

            string path = service.Save(snapshot!);
            Assert.True(File.Exists(path));
            Assert.EndsWith("B50.json", path);

            List<B50Snapshot> all = service.LoadAll();
            B50Snapshot loaded = Assert.Single(all);
            Assert.Equal(snapshot.TotalPtt, loaded.TotalPtt, 9);
            Assert.Equal(snapshot.Entries.Count, loaded.Entries.Count);
            Assert.Equal(snapshot.Entries[0].SongName, loaded.Entries[0].SongName);
        }
        finally
        {
            TestData.DeleteIfExists(TestData.SongsJson);
            // 快照按"当天日期"命名，同一天重复跑会覆盖——清掉整个目录避免残留干扰 LoadAll 断言
            if (Directory.Exists(TestData.B50Dir)) Directory.Delete(TestData.B50Dir, recursive: true);
        }
    }

    [Fact]
    public void LoadAll_CorruptedSnapshot_SkipsItWithoutThrowing()
    {
        Directory.CreateDirectory(TestData.B50Dir);
        string bad = Path.Combine(TestData.B50Dir, "2020-01-01B50.json");
        File.WriteAllText(bad, "{ not json at all");

        try
        {
            // 损坏文件被跳过，不抛异常，也不混进结果
            Assert.Empty(new B50Service().LoadAll());
        }
        finally
        {
            TestData.DeleteIfExists(bad);
        }
    }
}