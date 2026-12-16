using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace Arcaea_B50_Tool.ViewModel
{
    /// <summary>
    /// 添加/修改牌子表单：上方一栏添加图片（落盘到 Image/Medals/），
    /// 下方是需求曲目列表（曲名 + 难度 + 目标分数）。
    /// "添加歌曲"按钮通过 PickSongsRequested 事件请求主窗口打开选歌页，
    /// 选歌页直接操作本 VM 的 Rows（ToggleSong / IsSelected），回来时列表已是最新。
    /// </summary>
    public partial class AddMedalViewModel : ObservableObject
    {
        [ObservableProperty] public partial BitmapImage? ImagePreview { get; set; }
        [ObservableProperty] public partial bool ShowImage { get; set; } = false;
        [ObservableProperty] public partial bool ShowButton { get; set; } = true;
        [ObservableProperty] public partial string HeaderText { get; set; } = "添加牌子";
        [ObservableProperty] public partial string SubmitText { get; set; } = "添加";
        [ObservableProperty] public partial ObservableCollection<MedalSongRowViewModel> Rows { get; set; } = new();
        [ObservableProperty] public partial string SongCountText { get; set; } = "已选 0 首";

        /// <summary>点"添加歌曲"：请求主窗口打开选歌页。</summary>
        public event Action? PickSongsRequested;

        /// <summary>保存成功：带上保存后的牌子和"是否编辑"，主窗口据此决定回列表页还是详情页。</summary>
        public event Action<Medal, bool>? Saved;

        private readonly MedalService _medalService = new();

        // 非 null 表示当前处于编辑模式，值是要修改的原牌子
        private Medal? _editingMedal;

        private byte[] _img = [];

        /// <summary>添加模式。</summary>
        public AddMedalViewModel()
        {
            Rows.CollectionChanged += (_, _) => UpdateSongCount();
        }

        /// <summary>编辑模式：把牌子图片和需求曲目填进表单。</summary>
        public AddMedalViewModel(Medal medal) : this()
        {
            _editingMedal = medal;
            HeaderText = "修改牌子";
            SubmitText = "保存修改";

            foreach (MedalSong song in medal.Songs)
            {
                AddRow(song.SongName, song.Difficulty, song.TargetScore);
            }

            // 预览它自己的图片；没有或损坏就不显示（露出上传按钮让用户重传）
            _ = LoadPreviewAsync(medal);
        }

        private async Task LoadPreviewAsync(Medal medal)
        {
            BitmapImage? preview = await MedalImageStore.LoadAsync(medal.ImageFile);
            if (!ReferenceEquals(_editingMedal, medal)) return; // 表单已经切走就不覆盖

            ImagePreview = preview;
            ShowImage = preview != null;
            ShowButton = preview == null;
        }

        private void AddRow(string? songName, string? difficulty, uint targetScore = 0)
        {
            var row = new MedalSongRowViewModel(songName, difficulty);
            row.RequestRemove += () => Rows.Remove(row);
            if (targetScore > 0) row.TargetScoreText = targetScore.ToString();
            Rows.Add(row);
        }

        private void UpdateSongCount() => SongCountText = $"已选 {Rows.Count} 首";

        [RelayCommand]
        private void UploadImage()
        {
            // 打开文件对话框选择图片（和添加曲目的上传逻辑同一套路）
            OpenFileDialog ofd = new()
            {
                Title = "选择牌子图片",
                Filter = $"图片文件|*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.webp|所有文件|*.*",
                Multiselect = false
            };

            bool? result = ofd.ShowDialog();
            if (result != true) return;

            byte[] picked;
            try
            {
                picked = File.ReadAllBytes(ofd.FileName);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                MessageBox.Show($"读不了这个文件：{e.Message}", "选择图片失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 这里就按魔数验一次格式：与其等保存时才失败，不如选图当场告诉用户
            string? extension = AddInfoModel.DetectExtension(picked);
            if (extension == null)
            {
                MessageBox.Show($"这张图的格式认不出来（支持 {AddInfoModel.SupportedFormats}），换一张试试。",
                    "格式不支持", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            BitmapImage? preview = CoverImageStore.DecodePreview(picked);
            if (preview == null)
            {
                MessageBox.Show("这张图解不开，可能已经损坏。", "图片损坏", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 存的就是这份原始字节（落盘时按扩展名写进 Image/Medals），预览只是缩小解码
            _img = picked;
            ImagePreview = preview;
            ShowImage = true;
            ShowButton = false;
        }

        [RelayCommand]
        private void PickSongs()
        {
            PickSongsRequested?.Invoke();
        }

        /// <summary>选歌页用：这首歌是否已被勾选。</summary>
        public bool IsSelected(SongData song)
            => Rows.Any(r => r.RawSongName == song.SongName && r.RawDifficulty == song.Difficulty);

        /// <summary>选歌页用：勾选/取消勾选一首歌（取消 = 从列表移除这一行）。</summary>
        public void ToggleSong(SongData song)
        {
            MedalSongRowViewModel? existing =
                Rows.FirstOrDefault(r => r.RawSongName == song.SongName && r.RawDifficulty == song.Difficulty);

            if (existing != null)
            {
                Rows.Remove(existing);
            }
            else
            {
                AddRow(song.SongName, song.Difficulty);
            }
        }

        [RelayCommand]
        private void SubmitForm()
        {
            // 新增必须有图（卡片就放这张图）；编辑没换图则沿用原图，不强制
            if (_editingMedal == null && _img.Length == 0)
            {
                MessageBox.Show("请先上传牌子图片！", "缺少信息", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (Rows.Count == 0)
            {
                MessageBox.Show("请至少勾选一首需求歌曲！", "缺少信息", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var songs = new List<MedalSong>();
            foreach (MedalSongRowViewModel row in Rows)
            {
                if (!row.TryGetTargetScore(out uint target))
                {
                    MessageBox.Show(
                        $"请为「{row.SongName}」（{row.Difficulty}）填写有效的目标分数（1 ~ 10,010,000）。",
                        "分数不合法", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                songs.Add(new MedalSong { SongName = row.RawSongName, Difficulty = row.RawDifficulty, TargetScore = target });
            }

            var medal = new Medal { Songs = songs, ImageData = _img };

            if (_editingMedal == null)
            {
                if (!_medalService.AddMedal(medal))
                {
                    MessageBox.Show(_medalService.LastError ?? "添加失败", "添加失败", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                Saved?.Invoke(medal, false);
            }
            else
            {
                // 没换图就把原文件名带过去，UpdateMedal 会原样保留
                medal.ImageFile = _editingMedal.ImageFile;
                if (!_medalService.UpdateMedal(_editingMedal, medal))
                {
                    MessageBox.Show(_medalService.LastError ?? "修改失败", "修改失败", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                Saved?.Invoke(medal, true);
            }
        }
    }
}