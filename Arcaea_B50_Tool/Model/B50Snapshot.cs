using System;
using System.Collections.Generic;

namespace Arcaea_B50_Tool.Model
{
    /// <summary>B50 里的一首歌。</summary>
    public class B50Entry
    {
        public int Rank { get; set; }
        public string? SongName { get; set; }
        public string? Difficulty { get; set; }
        public float Level { get; set; }   // 难度定数
        public uint Score { get; set; }
        public double Ptt { get; set; }    // 单曲 ptt
    }

    /// <summary>某一天生成的一份 B50 快照。</summary>
    public class B50Snapshot
    {
        public DateTime Date { get; set; }
        public double TotalPtt { get; set; }
        public double AvgBest10 { get; set; }
        public double AvgBest50 { get; set; }
        public List<B50Entry> Entries { get; set; } = [];
    }
}
