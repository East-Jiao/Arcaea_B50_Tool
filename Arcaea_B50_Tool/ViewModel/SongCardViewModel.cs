using System;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Arcaea_B50_Tool.ViewModel
{
    public partial class SongCardViewModel : ObservableObject
    {
        public SongData? SongData { get; }

        public string SongName => SongData?.SongName ?? "未知曲名";
        public string Difficulty => SongData?.Difficulty ?? "未知难度";
        public string Level => SongData?.Level?.ToString("0.0") ?? "-";
        public string Score => SongData?.Score.ToString() ?? "-";
        public string PttText => SongData == null ? "-" : B50Service.SinglePtt(SongData).ToString("0.00");
        public SolidColorBrush DifficultyBrush => DifficultyPalette.For(Difficulty);

        // 先显示空白占位，图片在后台解码完成后通知界面刷新
        [ObservableProperty] public partial BitmapImage? Image { get; set; }

        /// <summary>删除按钮是否显示。两个页面共用 App.xaml 里的卡片模板，模板要绑这个属性，
        /// 海报导出才能把删除按钮藏掉。</summary>
        public bool ShowDelete => true;

        public SongCardViewModel(SongData song)
        {
            SongData = song;
            _ = LoadImageAsync();
        }

        private async Task LoadImageAsync()
        {
            Image = await CoverImageStore.LoadAsync(SongData?.SongName);
        }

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
