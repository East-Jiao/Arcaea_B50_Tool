using System.Windows.Media;
using System.Windows.Media.Imaging;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Arcaea_B50_Tool.ViewModel
{
    public class SongCardViewModel(SongData song) : ObservableObject
    {
        public SongData? SongData { get; } = song;
        public string SongName => SongData?.SongName ?? "未知曲名";
        public string Difficulty => SongData?.Difficulty ?? "未知难度";
        public string Level => SongData?.Level?.ToString("0.0") ?? "-";
        public string Score => SongData?.Score.ToString() ?? "-";
        public string PttText => SongData == null ? "-" : B50Service.SinglePtt(SongData).ToString("0.00");
        public SolidColorBrush DifficultyBrush => DifficultyPalette.For(Difficulty);
        public BitmapImage? Image { get; } = CoverImageStore.Load(song.SongName);

        public string ScoreText
        {
            get
            {
                string digits = (SongData?.Score ?? 0).ToString("D8");
                return $"{digits[..2]}'{digits[2..5]}'{digits[5..8]}";
            }
        }
    }
}
