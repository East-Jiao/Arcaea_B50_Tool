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
    /// </summary>
    public class B50Service
    {
        private readonly SongDataService _songDataService = new();

        // ===== B50 算法参数：想调整规则只需改这里 =====
        public const double FullScore = 10_000_000d; // 满分，超过按一千万算
        public const double ClearBonus = 0.2d;       // 通关奖励，一律 +0.2

        public static string B50Directory => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "B50");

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

        /// <summary>保存快照到 B50 目录，文件名为“日期B50.json”，同一天重复生成会覆盖。</summary>
        public string Save(B50Snapshot snapshot)
        {
            Directory.CreateDirectory(B50Directory);
            string filePath = Path.Combine(B50Directory, $"{snapshot.Date:yyyy-MM-dd}B50.json");
            File.WriteAllText(filePath, JsonConvert.SerializeObject(snapshot, Formatting.Indented));
            return filePath;
        }

        /// <summary>在资源管理器里打开 B50 文件夹（不存在则先创建）。</summary>
        public static void OpenFolder()
        {
            Directory.CreateDirectory(B50Directory);
            Process.Start(new ProcessStartInfo { FileName = B50Directory, UseShellExecute = true });
        }

        /// <summary>读取 B50 目录下所有快照，按日期升序。</summary>
        public List<B50Snapshot> LoadAll()
        {
            var snapshots = new List<B50Snapshot>();
            if (!Directory.Exists(B50Directory)) return snapshots;

            foreach (string filePath in Directory.GetFiles(B50Directory, "*.json"))
            {
                try
                {
                    var snapshot = JsonConvert.DeserializeObject<B50Snapshot>(File.ReadAllText(filePath));
                    if (snapshot != null) snapshots.Add(snapshot);
                }
                catch (JsonException)
                {
                    // 单个文件损坏时跳过，不影响其它快照
                }
            }
            return snapshots.OrderBy(s => s.Date).ToList();
        }
    }
}
