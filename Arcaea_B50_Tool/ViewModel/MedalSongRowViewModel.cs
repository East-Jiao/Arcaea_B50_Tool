using System;
using System.Windows.Media;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Arcaea_B50_Tool.ViewModel
{
    /// <summary>
    /// 添加/修改牌子表单里的一行需求曲目：勾选框 + 曲名 + 难度 + 目标分数。
    /// 取消勾选（IsChecked 变 false）时通过 RequestRemove 通知表单把自己移除——
    /// 行 VM 不直接持有集合，移除逻辑留在表单那边。
    /// </summary>
    public partial class MedalSongRowViewModel : ObservableObject
    {
        /// <summary>原始值（可能为 null）：匹配选歌、写回 medals.json 都用它，显示才兜底。</summary>
        public string? RawSongName { get; }
        public string? RawDifficulty { get; }

        public string SongName => RawSongName ?? "未知曲名";
        public string Difficulty => RawDifficulty ?? "未知难度";
        public SolidColorBrush DifficultyBrush => DifficultyPalette.For(Difficulty);

        /// <summary>所需达成的分数，界面按文本编辑，保存时统一校验。</summary>
        [ObservableProperty] public partial string TargetScoreText { get; set; } = string.Empty;

        [ObservableProperty] public partial bool IsChecked { get; set; } = true;

        /// <summary>取消勾选时触发：表单收到后把这一行从列表里移除。</summary>
        public event Action? RequestRemove;

        public MedalSongRowViewModel(string? songName, string? difficulty)
        {
            RawSongName = songName;
            RawDifficulty = difficulty;
        }

        partial void OnIsCheckedChanged(bool value)
        {
            if (!value) RequestRemove?.Invoke();
        }

        /// <summary>解析目标分数；不合法（空、非数字、越界）返回 false。</summary>
        public bool TryGetTargetScore(out uint score)
        {
            score = 0;
            string text = TargetScoreText?.Trim() ?? string.Empty;
            if (text.Length == 0) return false;

            // 允许用户输入带撇号的分数显示格式（09'800'000），解析时去掉
            text = text.Replace("'", string.Empty);

            if (!uint.TryParse(text, out score)) return false;
            if (score == 0 || score > 10_010_000) return false; // 和曲目分数同一套上限
            return true;
        }
    }
}