using System;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Arcaea_B50_Tool.ViewModel
{
    /// <summary>生成B50页面上的一张卡片。</summary>
    public partial class B50EntryViewModel : ObservableObject
    {
        public B50Entry Entry { get; }

        public int Rank => Entry.Rank;
        public string SongName => Entry.SongName ?? "未知曲名";
        public string Difficulty => Entry.Difficulty ?? "未知难度";
        public string Level => Entry.Level.ToString("0.0");
        public string PttText => Entry.Ptt.ToString("0.00");
        public SolidColorBrush DifficultyBrush => DifficultyPalette.For(Difficulty);

        [ObservableProperty] public partial BitmapImage? Image { get; set; }

        /// <summary>删除按钮是否显示：卡片墙上要，海报导出用同一张模板时得把它藏起来。</summary>
        [ObservableProperty] public partial bool ShowDelete { get; set; } = true;

        /// <summary>曲绘的异步加载任务。海报导出前先 await 它把缓存捂热，排版时才能同步取到图。</summary>
        public Task ImageTask { get; }

        public B50EntryViewModel(B50Entry entry)
        {
            Entry = entry;
            ImageTask = LoadImageAsync();
        }

        private async Task LoadImageAsync()
        {
            Image = await CoverImageStore.LoadAsync(Entry.SongName);
        }

        /// <summary>同步取图（缓存没命中就现场解码）：海报导出要先有图才能排版。</summary>
        public void LoadImageNow()
        {
            Image = CoverImageStore.LoadNow(Entry.SongName);
        }

        public string ScoreText
        {
            get
            {
                string digits = Entry.Score.ToString("D8");
                return $"{digits[..2]}'{digits[2..5]}'{digits[5..8]}";
            }
        }
    }
}
