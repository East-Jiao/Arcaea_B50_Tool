using System.Windows.Media;
using System.Windows.Media.Imaging;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Arcaea_B50_Tool.ViewModel
{
    /// <summary>生成B50页面上的一张卡片。</summary>
    public class B50EntryViewModel(B50Entry entry) : ObservableObject
    {
        public int Rank => entry.Rank;
        public string SongName => entry.SongName ?? "未知曲名";
        public string Difficulty => entry.Difficulty ?? "未知难度";
        public string LevelText => entry.Level.ToString("0.0");
        public string PttText => entry.Ptt.ToString("0.00");
        public SolidColorBrush DifficultyBrush => DifficultyPalette.For(Difficulty);
        public BitmapImage? Image => CoverImageStore.Load(entry.SongName);

        public string ScoreText
        {
            get
            {
                string digits = entry.Score.ToString("D8");
                return $"{digits[..2]}'{digits[2..5]}'{digits[5..8]}";
            }
        }
    }
}
