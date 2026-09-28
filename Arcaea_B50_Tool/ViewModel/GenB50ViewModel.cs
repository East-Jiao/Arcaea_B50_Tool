using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Arcaea_B50_Tool.ViewModel
{
    public partial class GenB50ViewModel : ObservableObject
    {
        private readonly B50Service _b50Service = new();
        private readonly SongDataService _songDataService = new();
        private readonly AddInfoModel _addInfoModel = new();

        [ObservableProperty] public partial ObservableCollection<B50EntryViewModel> Entries { get; set; } = new();
        [ObservableProperty] public partial string TotalPttText { get; set; } = "--";
        [ObservableProperty] public partial string AvgBest10Text { get; set; } = "--";
        [ObservableProperty] public partial string AvgBest50Text { get; set; } = "--";
        [ObservableProperty] public partial string StatusMessage { get; set; } = string.Empty;

        /// <summary>卡片被点击：请求主窗口带着这首歌打开编辑页。</summary>
        public event Action<SongData>? EditRequested;

        /// <summary>快照保存完成，把快照和 JSON 路径交给视图去做图片导出和弹窗提示。</summary>
        public event Action<B50Snapshot, string>? SnapshotSaved;

        public GenB50ViewModel()
        {
            Show(_b50Service.ComputeCurrent(), null);
        }

        [RelayCommand]
        private async Task GenerateAndSaveAsync()
        {
            B50Snapshot? snapshot = _b50Service.ComputeCurrent();
            if (snapshot == null)
            {
                Show(null, null);
                return;
            }

            string path = _b50Service.Save(snapshot);
            Show(snapshot, $"已保存：{path}");

            // 等卡片墙的曲绘全部就位再导出：海报是同步排版的，图还在后台解码就会导出空白卡片
            await Task.WhenAll(Entries.Select(entry => entry.ImageTask));
            SnapshotSaved?.Invoke(snapshot, path);
        }

        [RelayCommand]
        private void EditSong(B50EntryViewModel card)
        {
            SongData? song = FindSong(card);
            if (song != null)
            {
                EditRequested?.Invoke(song);
            }
        }

        [RelayCommand]
        private void DeleteSong(B50EntryViewModel card)
        {
            SongData? song = FindSong(card);
            if (song == null) return;

            MessageBoxResult choice = MessageBox.Show($"确定删除「{card.SongName}」吗？", "删除确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (choice != MessageBoxResult.Yes) return;

            _addInfoModel.DeleteInfo(song);
            Show(_b50Service.ComputeCurrent(), $"已删除「{card.SongName}」");
        }

        // 快照里只存了曲名+难度，用这对身份去 songs.json 找回原记录
        private SongData? FindSong(B50EntryViewModel card)
            => _songDataService.LoadAllSongs()
                .FirstOrDefault(s => s.SongName == card.SongName && s.Difficulty == card.Difficulty);

        private void Show(B50Snapshot? snapshot, string? message)
        {
            if (snapshot == null)
            {
                Entries.Clear();
                TotalPttText = "--";
                AvgBest10Text = "--";
                AvgBest50Text = "--";
                StatusMessage = "还没有成绩，先去「添加曲目」录入几首歌吧";
                return;
            }

            Entries.Clear();
            foreach (B50Entry entry in snapshot.Entries)
                Entries.Add(new B50EntryViewModel(entry));

            TotalPttText = snapshot.TotalPtt.ToString("0.00");
            AvgBest10Text = snapshot.AvgBest10.ToString("0.00000");
            AvgBest50Text = snapshot.AvgBest50.ToString("0.00000");
            StatusMessage = message ?? "以上为当前成绩算出的 B50，点击卡片可修改，右上角按钮保存今日快照";
        }
    }
}
