using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Arcaea_B50_Tool.ViewModel
{
    /// <summary>
    /// 牌子详情页：上方牌子图片，下方按"未完成 / 已完成"分组列出需求曲目
    /// （每首显示当前分数 / 目标分数，当前分数现查 songs.json），最下方"修改牌子"。
    /// </summary>
    public partial class MedalDetailViewModel : ObservableObject
    {
        public Medal Medal { get; }

        [ObservableProperty] public partial BitmapImage? Image { get; set; }
        [ObservableProperty] public partial ObservableCollection<MedalSongStatusViewModel> Unfinished { get; set; } = new();
        [ObservableProperty] public partial ObservableCollection<MedalSongStatusViewModel> Finished { get; set; } = new();
        [ObservableProperty] public partial string ProgressText { get; set; } = string.Empty;

        /// <summary>点"修改牌子"：请求主窗口带着这个牌子打开编辑表单。</summary>
        public event Action<Medal>? EditRequested;

        /// <summary>牌子被删除：请求主窗口回到牌子列表页。</summary>
        public event Action? Deleted;

        private readonly MedalService _medalService = new();
        private readonly SongDataService _songDataService = new();

        public MedalDetailViewModel(Medal medal)
        {
            Medal = medal;
            _ = LoadImageAsync();
            LoadStatus();
        }

        private async Task LoadImageAsync()
        {
            Image = await MedalImageStore.LoadAsync(Medal.ImageFile);
        }

        private void LoadStatus()
        {
            // 当前分数现查：songs.json 里「曲名+难度」→ 分数（和 AddInfoModel 一样的定位方式）
            var currentScores = new System.Collections.Generic.Dictionary<(string, string), uint>();
            foreach (SongData song in _songDataService.LoadAllSongs())
            {
                if (song.SongName != null && song.Difficulty != null && song.Score != null)
                {
                    currentScores[(song.SongName, song.Difficulty)] = song.Score.Value;
                }
            }

            Unfinished.Clear();
            Finished.Clear();

            foreach (MedalSong song in Medal.Songs)
            {
                (string, string) key = (song.SongName ?? string.Empty, song.Difficulty ?? string.Empty);
                uint? current = currentScores.TryGetValue(key, out uint score) ? score : null;
                var status = new MedalSongStatusViewModel(song.SongName, song.Difficulty, current, song.TargetScore);

                if (status.IsCompleted) Finished.Add(status);
                else Unfinished.Add(status);
            }

            ProgressText = $"已完成 {Finished.Count} / {Medal.Songs.Count}";
        }

        [RelayCommand]
        private void EditMedal()
        {
            EditRequested?.Invoke(Medal);
        }

        [RelayCommand]
        private void DeleteMedal()
        {
            MessageBoxResult choice = MessageBox.Show("确定删除这个牌子吗？图片和歌曲列表会一并删除。", "删除确认",
                MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (choice != MessageBoxResult.Yes) return;

            if (!_medalService.DeleteMedal(Medal))
            {
                MessageBox.Show(_medalService.LastError ?? "删除失败", "删除失败", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            Deleted?.Invoke();
        }
    }
}