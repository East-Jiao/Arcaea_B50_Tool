using System.IO;
using Arcaea_B50_Tool.Model;
using Newtonsoft.Json;
using Xunit;

namespace Arcaea_B50_Tool.Tests;

/// <summary>
/// B50 算法与快照读写。公式（README 第 3 节）：
///   分数 ≥ 1000 万：定数 + 2 + 0.2
///   980 万 ≤ 分数 &lt; 1000 万：定数 + 1 + (分数 − 980 万) / 20 万 + 0.2
///   分数 &lt; 980 万：max(0, 定数 + (分数 − 950 万) / 30 万 + 0.2)
/// 总 ptt = (Best50 总和 + Best10 总和) / 60。
/// 快照合存在 B50/snapshots.json 一个文件里（顶层数组、每条自带 Date），
/// 旧版按天生成的文件在首次读写时自动迁移进来。
/// </summary>
public class B50ServiceTests
{
    private static SongData Song(float level, uint score) => new() { Level = level, Score = score };

    /// <summary>清掉 B50 目录，保证每个测试从"没有任何快照文件"开始。</summary>
    private static void CleanB50Dir()
    {
        if (Directory.Exists(TestData.B50Dir)) Directory.Delete(TestData.B50Dir, recursive: true);
    }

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

    // ===== ComputeCurrent：走真实文件 =====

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

    // ===== 合并快照文件：保存 / 读取 / 同日替换 =====

    [Fact]
    public void Save_Then_LoadAll_RoundTrips()
    {
        CleanB50Dir();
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
            // 所有快照合存在同一个文件里
            Assert.Equal(TestData.SnapshotsJson, path);

            List<B50Snapshot> all = service.LoadAll();
            B50Snapshot loaded = Assert.Single(all);
            Assert.Equal(snapshot.TotalPtt, loaded.TotalPtt, 9);
            Assert.Equal(snapshot.Entries.Count, loaded.Entries.Count);
            Assert.Equal(snapshot.Entries[0].SongName, loaded.Entries[0].SongName);
        }
        finally
        {
            TestData.DeleteIfExists(TestData.SongsJson);
            CleanB50Dir();
        }
    }

    [Fact]
    public void Save_MergesIntoSingleFile_ReplacesSameDaySnapshot()
    {
        CleanB50Dir();

        try
        {
            B50Service service = new();

            // 两天的快照分别保存
            service.Save(new B50Snapshot { Date = new DateTime(2026, 1, 1), TotalPtt = 10.0 });
            service.Save(new B50Snapshot { Date = new DateTime(2026, 1, 2), TotalPtt = 11.0 });

            List<B50Snapshot> all = service.LoadAll();
            Assert.Equal(2, all.Count);
            // 按日期升序
            Assert.Equal(new DateTime(2026, 1, 1), all[0].Date);
            Assert.Equal(new DateTime(2026, 1, 2), all[1].Date);

            // B50 目录里只有 snapshots.json 一个 JSON，不再一天一个文件
            string[] jsonFiles = Directory.GetFiles(TestData.B50Dir, "*.json");
            Assert.Single(jsonFiles);
            Assert.Equal(TestData.SnapshotsJson, jsonFiles[0]);

            // 同一天重复生成：替换当天那条，别的快照不动（一天仍只有一份）
            service.Save(new B50Snapshot { Date = new DateTime(2026, 1, 1), TotalPtt = 99.0 });
            all = service.LoadAll();
            Assert.Equal(2, all.Count);
            Assert.Equal(99.0, all[0].TotalPtt, 9);
            Assert.Equal(11.0, all[1].TotalPtt, 9);
        }
        finally
        {
            CleanB50Dir();
        }
    }

    [Fact]
    public void LoadAll_MigratesLegacyPerDayFiles_IntoCombinedFile()
    {
        CleanB50Dir();
        Directory.CreateDirectory(TestData.B50Dir);

        try
        {
            // 旧版格式：一天一个「yyyy-MM-ddB50.json」
            File.WriteAllText(Path.Combine(TestData.B50Dir, "2025-12-01B50.json"),
                JsonConvert.SerializeObject(new B50Snapshot { Date = new DateTime(2025, 12, 1), TotalPtt = 5.0 }));
            File.WriteAllText(Path.Combine(TestData.B50Dir, "2025-12-02B50.json"),
                JsonConvert.SerializeObject(new B50Snapshot { Date = new DateTime(2025, 12, 2), TotalPtt = 6.0 }));

            List<B50Snapshot> all = new B50Service().LoadAll();

            // 两份旧快照都迁移进合并文件，按日期升序
            Assert.Equal(2, all.Count);
            Assert.Equal(5.0, all[0].TotalPtt, 9);
            Assert.Equal(6.0, all[1].TotalPtt, 9);

            // 合并文件已写出，迁移成功的旧文件已删除
            Assert.True(File.Exists(TestData.SnapshotsJson));
            Assert.False(File.Exists(Path.Combine(TestData.B50Dir, "2025-12-01B50.json")));
            Assert.False(File.Exists(Path.Combine(TestData.B50Dir, "2025-12-02B50.json")));
        }
        finally
        {
            CleanB50Dir();
        }
    }

    [Fact]
    public void LoadAll_LegacyCorruptedFile_SkipsItWithoutThrowing()
    {
        CleanB50Dir();
        Directory.CreateDirectory(TestData.B50Dir);
        string bad = Path.Combine(TestData.B50Dir, "2020-01-01B50.json");
        File.WriteAllText(bad, "{ not json at all");

        try
        {
            // 损坏的旧文件被跳过：不迁移、不抛异常、也不混进结果（文件留在原地由用户处理）
            Assert.Empty(new B50Service().LoadAll());
            Assert.True(File.Exists(bad));
        }
        finally
        {
            CleanB50Dir();
        }
    }

    [Fact]
    public void LoadAll_CorruptedCombinedFile_ReturnsEmptyWithoutThrowing()
    {
        CleanB50Dir();
        Directory.CreateDirectory(TestData.B50Dir);
        File.WriteAllText(TestData.SnapshotsJson, "{ not json at all");

        try
        {
            // 合并文件损坏时当作没有快照，不抛异常
            Assert.Empty(new B50Service().LoadAll());
        }
        finally
        {
            CleanB50Dir();
        }
    }
}