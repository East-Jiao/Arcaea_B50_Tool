using System;
using System.Collections.Generic;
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
        public const double FullScore = 10_000_000d; // 千万
        public const double SingleBonus = 0.2d;      // 单曲 ptt 固定加成
        public const double TotalBonus = 0.2d;       // 总 ptt 固定加成

        public static string B50Directory => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "B50");

        /// <summary>单曲 ptt = 分数 / 1000万 × 定数 + 0.2</summary>
        public static double SinglePtt(SongData song)
            => (song.Score ?? 0) / FullScore * (song.Level ?? 0) + SingleBonus;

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
            // 总 ptt = (B1~B10 的平均 + B11~B50 的平均) / 2 + 0.2
            double totalPtt = entries.Count > 10
                ? (avgBest10 + entries.Skip(10).Average(e => e.Ptt)) / 2 + TotalBonus
                : avgBest10 + TotalBonus;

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
