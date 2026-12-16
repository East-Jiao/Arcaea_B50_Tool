using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Arcaea_B50_Tool.Model
{
    /// <summary>
    /// 负责 B50 的计算、快照保存与历史读取。
    /// 所有快照合存在同一个文件 B50/snapshots.json 里（顶层是快照数组，每条自带 Date），
    /// 不再一天一个 JSON。旧版按天生成的「yyyy-MM-ddB50.json」会在首次读写时自动迁移进来。
    /// </summary>
    public class B50Service
    {
        private readonly SongDataService _songDataService = new();

        // ===== B50 算法参数：想调整规则只需改这里 =====
        public const double FullScore = 10_000_000d; // 满分，超过按一千万算
        public const double ClearBonus = 0.2d;       // 通关奖励，一律 +0.2

        public static string B50Directory => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "B50");

        /// <summary>合并快照文件：B50/snapshots.json，顶层是 B50Snapshot 数组。</summary>
        private static string SnapshotsPath => Path.Combine(B50Directory, "snapshots.json");

        /// <summary>
        /// 单曲 ptt（通关奖励一律 +0.2）：
        ///   分数 ≥ 1000 万：定数 + 2 + 0.2
        ///   980 万 ≤ 分数 < 1000 万：定数 + 1 + (分数 − 980 万) / 20 万 + 0.2
        ///   分数 < 980 万：max(0, 定数 + (分数 − 950 万) / 30 万 + 0.2)
        /// </summary>
        public static double SinglePtt(SongData song)
        {
            double constant = song.Level ?? 0;
            double score = Math.Min(song.Score ?? 0, FullScore);

            if (score >= FullScore)
                return constant + 2 + ClearBonus;

            if (score >= 9_800_000d)
                return constant + 1 + (score - 9_800_000d) / 200_000d + ClearBonus;

            return Math.Max(0, constant + (score - 9_500_000d) / 300_000d + ClearBonus);
        }

        /// <summary>根据 songs.json 里的全部成绩计算当前的 B50。</summary>
        public B50Snapshot? ComputeCurrent()
        {
            List<SongData> songs = _songDataService.LoadAllSongs();
            if (songs.Count == 0) return null;

            List<B50Entry> entries = songs
                .Select(s => new B50Entry
                {
                    SongName = s.SongName,
                    Difficulty = s.Difficulty,
                    Level = s.Level ?? 0,
                    Score = s.Score ?? 0,
                    Ptt = SinglePtt(s),
                })
                .OrderByDescending(e => e.Ptt)
                .Take(50)
                .ToList();

            for (int i = 0; i < entries.Count; i++)
                entries[i].Rank = i + 1;

            double avgBest10 = entries.Take(10).Average(e => e.Ptt);
            // 总 ptt = (Best50 总和 + Best10 总和) / 60，前 10 首有两倍权重
            double totalPtt = (entries.Sum(e => e.Ptt) + entries.Take(10).Sum(e => e.Ptt)) / 60d;

            return new B50Snapshot
            {
                Date = DateTime.Today,
                TotalPtt = totalPtt,
                AvgBest10 = avgBest10,
                AvgBest50 = entries.Average(e => e.Ptt),
                Entries = entries,
            };
        }

        /// <summary>
        /// 保存快照到合并文件：同一天重复生成会替换当天那条（一天仍只有一份快照），
        /// 其余快照原样保留，整体按日期升序写回。返回 snapshots.json 的路径。
        /// </summary>
        public string Save(B50Snapshot snapshot)
        {
            Directory.CreateDirectory(B50Directory);
            EnsureMigrated();

            List<B50Snapshot> all = LoadSnapshots(quarantineCorrupt: true);
            all.RemoveAll(s => s.Date.Date == snapshot.Date.Date);
            all.Add(snapshot);
            all.Sort((a, b) => a.Date.CompareTo(b.Date));

            WriteSnapshots(all);
            return SnapshotsPath;
        }

        /// <summary>在资源管理器里打开 B50 文件夹（不存在则先创建）。</summary>
        public static void OpenFolder()
        {
            Directory.CreateDirectory(B50Directory);
            Process.Start(new ProcessStartInfo { FileName = B50Directory, UseShellExecute = true });
        }

        /// <summary>读取全部快照，按日期升序。</summary>
        public List<B50Snapshot> LoadAll()
        {
            EnsureMigrated();
            return LoadSnapshots(quarantineCorrupt: false);
        }

        /// <summary>
        /// 读取合并快照文件。quarantineCorrupt=true（保存路径）时，文件损坏会先改名留底
        /// （snapshots.corrupt-时间戳.bak）再当作空列表——原子写已经挡住了"写一半"的损坏，
        /// 这里防的是外部因素，留底是为了万一还能手工救回；读取路径不做改名，保持只读。
        /// </summary>
        private static List<B50Snapshot> LoadSnapshots(bool quarantineCorrupt)
        {
            if (!File.Exists(SnapshotsPath)) return [];

            string json;
            try
            {
                json = File.ReadAllText(SnapshotsPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return [];
            }

            try
            {
                List<B50Snapshot> snapshots = JsonConvert.DeserializeObject<List<B50Snapshot>>(json) ?? [];
                snapshots.Sort((a, b) => a.Date.CompareTo(b.Date));
                return snapshots;
            }
            catch (JsonException)
            {
                if (quarantineCorrupt)
                {
                    try
                    {
                        File.Move(SnapshotsPath, $"{SnapshotsPath}.corrupt-{DateTime.Now:yyyyMMddHHmmss}.bak");
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                    {
                        // 留底失败就算了，不能挡住正常保存
                    }
                }
                return [];
            }
        }

        /// <summary>原子写合并快照文件：先写 .tmp 再整体替换，避免写一半崩了留下半截 JSON。</summary>
        private static void WriteSnapshots(List<B50Snapshot> snapshots)
        {
            string tempPath = SnapshotsPath + ".tmp";
            File.WriteAllText(tempPath, JsonConvert.SerializeObject(snapshots, Formatting.Indented));
            File.Move(tempPath, SnapshotsPath, overwrite: true);
        }

        /// <summary>
        /// 把旧版按天生成的快照文件（B50 目录下除 snapshots.json 外的 *.json）迁移进合并文件。
        /// 只在 snapshots.json 还不存在时执行；迁移成功的旧文件删除，损坏的留在原地不动。
        /// </summary>
        private static void EnsureMigrated()
        {
            if (File.Exists(SnapshotsPath)) return;
            if (!Directory.Exists(B50Directory)) return;

            var migrated = new List<B50Snapshot>();
            var migratedFiles = new List<string>();

            foreach (string filePath in Directory.GetFiles(B50Directory, "*.json"))
            {
                if (string.Equals(Path.GetFileName(filePath), "snapshots.json", StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    B50Snapshot? snapshot = JsonConvert.DeserializeObject<B50Snapshot>(File.ReadAllText(filePath));
                    if (snapshot == null) continue;
                    migrated.Add(snapshot);
                    migratedFiles.Add(filePath);
                }
                catch (JsonException)
                {
                    // 损坏的旧文件不迁移也不删除，留在原地由用户自行处理
                }
            }

            if (migrated.Count == 0) return;

            migrated.Sort((a, b) => a.Date.CompareTo(b.Date));
            WriteSnapshots(migrated);

            foreach (string filePath in migratedFiles)
            {
                try
                {
                    File.Delete(filePath);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // 旧文件删不掉不影响使用：合并文件已经写好，下次 LoadAll 只认合并文件
                }
            }
        }
    }
}