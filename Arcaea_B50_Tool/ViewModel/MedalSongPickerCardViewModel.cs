using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Arcaea_B50_Tool.ViewModel
{
    /// <summary>
    /// 选歌页的一张卡片：和查看信息的歌曲卡片同样的信息（曲绘/曲名/难度/定数/分数/ptt），
    /// 多一个 IsSelected 勾选态——点卡片即切换，已勾选的卡片带对勾高亮。
    /// </summary>
    public partial class MedalSongPickerCardViewModel : ObservableObject
    {
        public SongData SongData { get; }

        public string SongName => SongData.SongName ?? "未知曲名";
        public string Difficulty => SongData.Difficulty ?? "未知难度";
        public string Level => SongData.Level?.ToString("0.0") ?? "-";
        public string PttText => B50Service.SinglePtt(SongData).ToString("0.00");
        public SolidColorBrush DifficultyBrush => DifficultyPalette.For(Difficulty);

        [ObservableProperty] public partial bool IsSelected { get; set; }

        // 先显示空白占位，图片在后台解码完成后通知界面刷新
        [ObservableProperty] public partial BitmapImage? Image { get; set; }

        public MedalSongPickerCardViewModel(SongData song)
        {
            SongData = song;
            _ = LoadImageAsync();
        }

        private async Task LoadImageAsync()
        {
            Image = await CoverImageStore.LoadAsync(SongData.SongName);
        }

        public string ScoreText
        {
            get
            {
                string digits = (SongData.Score ?? 0).ToString("D8");
                return $"{digits[..2]}'{digits[2..5]}'{digits[5..8]}";
            }
        }
    }
}