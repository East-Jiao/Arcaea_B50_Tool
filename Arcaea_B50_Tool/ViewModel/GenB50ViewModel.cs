using System.Collections.ObjectModel;
using System.Linq;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Arcaea_B50_Tool.ViewModel
{
    public partial class GenB50ViewModel : ObservableObject
    {
        private readonly B50Service _b50Service = new();

        [ObservableProperty] public partial ObservableCollection<B50EntryViewModel> Entries { get; set; } = new();
        [ObservableProperty] public partial string TotalPttText { get; set; } = "--";
        [ObservableProperty] public partial string AvgBest10Text { get; set; } = "--";
        [ObservableProperty] public partial string AvgBest50Text { get; set; } = "--";
        [ObservableProperty] public partial string StatusMessage { get; set; } = string.Empty;

        public GenB50ViewModel()
        {
            Show(_b50Service.ComputeCurrent(), null);
        }

        [RelayCommand]
        private void GenerateAndSave()
        {
            B50Snapshot? snapshot = _b50Service.ComputeCurrent();
            if (snapshot == null)
            {
                Show(null, null);
                return;
            }

            string path = _b50Service.Save(snapshot);
            Show(snapshot, $"已保存：{path}");
        }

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
            StatusMessage = message ?? "以上为当前成绩算出的 B50，点击右上角按钮保存今日快照";
        }
    }
}
