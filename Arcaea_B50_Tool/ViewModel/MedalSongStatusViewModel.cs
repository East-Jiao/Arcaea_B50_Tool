using System.Windows.Media;
using Arcaea_B50_Tool.Model;

namespace Arcaea_B50_Tool.ViewModel
{
    /// <summary>
    /// 详情页里牌子的一首需求曲目：当前分数 / 目标分数 + 是否完成。
    /// 当前分数从 songs.json 现查——成绩是活的，牌子记录里只存目标。
    /// </summary>
    public class MedalSongStatusViewModel
    {
        public string SongName { get; }
        public string Difficulty { get; }
        public SolidColorBrush DifficultyBrush { get; }

        /// <summary>当前分数（D8 加撇号格式）；songs.json 里还没有这首歌就是 "--"。</summary>
        public string CurrentScoreText { get; }

        /// <summary>目标分数（同格式）。</summary>
        public string TargetScoreText { get; }

        /// <summary>当前分数 ≥ 目标分数即完成；歌还没录入也算未完成。</summary>
        public bool IsCompleted { get; }

        public MedalSongStatusViewModel(string? songName, string? difficulty, uint? currentScore, uint targetScore)
        {
            SongName = songName ?? "未知曲名";
            Difficulty = difficulty ?? "未知难度";
            DifficultyBrush = DifficultyPalette.For(Difficulty);
            CurrentScoreText = currentScore.HasValue ? FormatScore(currentScore.Value) : "--";
            TargetScoreText = FormatScore(targetScore);
            IsCompleted = currentScore.HasValue && currentScore.Value >= targetScore;
        }

        /// <summary>分数显示成 09'984'058：补成 8 位再按 2-3-3 插撇号（和卡片上的格式一致）。</summary>
        private static string FormatScore(uint score)
        {
            string digits = score.ToString("D8");
            return $"{digits[..2]}'{digits[2..5]}'{digits[5..8]}";
        }
    }
}