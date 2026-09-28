using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System.IO;
using System.Windows.Media.Imaging;
using Arcaea_B50_Tool.Model;
using System.Windows;

namespace Arcaea_B50_Tool.ViewModel
{
    public partial class AddInfoViewModel : ObservableObject
    {
        [ObservableProperty] public partial BitmapImage? ImagePreview { get; set; }
        [ObservableProperty] public partial bool ShowImage { get; set; } = false;
        [ObservableProperty] public partial bool ShowButton { get; set; } = true;
        [ObservableProperty] public partial string? SongName { get; set; }
        [ObservableProperty] public partial string? Artist { get; set; }
        [ObservableProperty] public partial string? ChartDesigner { get; set; }
        [ObservableProperty] public partial string? Difficulty { get; set; }
        [ObservableProperty] public partial float? Level { get; set; }
        [ObservableProperty] public partial uint? Score { get; set; }
        [ObservableProperty] public partial string HeaderText { get; set; } = "添加曲绘";
        [ObservableProperty] public partial string SubmitText { get; set; } = "添加";

        public List<string> DifficultyList { get; } = ["Past", "Present", "Future", "Beyond", "Eternal", "Inscribed" ];

        /// <summary>编辑模式的返回通知：修改保存成功后主窗口跳回查看信息页。</summary>
        public event Action? EditFinished;

        private readonly AddInfoModel addInfo = new();

        // 非 null 表示当前处于编辑模式，值是要修改的原记录
        private SongData? _editingSong;

        private byte[] img = [];

        /// <summary>添加模式。</summary>
        public AddInfoViewModel()
        {
        }

        /// <summary>编辑模式：把这首歌填进表单。</summary>
        public AddInfoViewModel(SongData song)
        {
            _editingSong = song;
            SongName = song.SongName;
            Artist = song.Artist;
            ChartDesigner = song.ChartDesigner;
            Difficulty = song.Difficulty;
            Level = song.Level;
            Score = song.Score;

            // 预览它自己的曲绘；没有就不显示（不拿默认图冒充），后台加载不卡界面
            _ = LoadPreviewAsync(song);

            HeaderText = "编辑曲目";
            SubmitText = "保存修改";
        }

        private async Task LoadPreviewAsync(SongData song)
        {
            BitmapImage? preview = await CoverImageStore.LoadAsync(song.SongName, fallbackToDefault: false);
            if (!ReferenceEquals(_editingSong, song)) return; // 表单已经切走就不覆盖

            ImagePreview = preview;
            ShowImage = preview != null;
            ShowButton = preview == null;
        }

        [RelayCommand]
        private void UploadImage()
        {
            //打开文件对话框选择图片
            OpenFileDialog ofd = new()
            {
                Title = "选择图片",
                // 别只放 *.jpg：曲绘常见 png/webp，过滤掉了用户会以为"这软件不让传"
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

            // 存的就是这份原始字节（落盘时按扩展名写进 Image/Base），预览只是缩小解码
            img = picked;
            ImagePreview = preview;
            ShowImage = true;
            ShowButton = false;
        }

        private void ClearForm()
        {
            if(ImagePreview != null)
            {
                ImagePreview = null;
            }
            img = [];
            SongName = null;
            Artist = null;
            ChartDesigner = null;
            Level = null;
            Difficulty = null;
            Score = null;

            _editingSong = null;
            HeaderText = "添加曲绘";
            SubmitText = "添加";

            ShowButton = true;
            ShowImage = false;
        }

        [RelayCommand]
        private void SubmitForm()
        {
            if(string.IsNullOrEmpty(SongName))
            {
                MessageBox.Show("请输入曲名!","缺少信息",MessageBoxButton.OK);
                return;
            }

            // 曲名要用作文件名，不能包含 " \ / : * ? < > | 等字符
            if(!AddInfoModel.IsSafeName(SongName))
            {
                MessageBox.Show("曲名含有不能用作文件名的字符（如 \\ / : * ? \" < > |），请换一个。", "曲名不合法", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if(Level.HasValue)
            {
                if(Level.Value < 1.0f)
                {
                    MessageBox.Show("龙币怎么打这么简单的歌？", "不要这个", MessageBoxButton.OK,MessageBoxImage.Warning);
                    return;
                }
                else if(Level.Value > 13.0f)
                {
                    MessageBox.Show("13及以上统一标13.0", "龙币啊", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }
            else
            {
                MessageBox.Show("等级需要为有效数字", "等级错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if(Score.HasValue)
            {
                if(Score.Value > 10010000)
                {
                    MessageBox.Show("如此高的物量？！", "！？高高？！", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }
            else
            {
                MessageBox.Show("分数需要为有效数字", "分数错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 没选图就留空：加载时 CoverImageStore 会回退到 Image/default.png，
            // 不必给每首歌都复制一份几 MB 的默认图（老代码就是这么干的，白白占地方）
            var songData = new SongData
            {
                SongName = SongName,
                Artist = Artist,
                ChartDesigner = ChartDesigner,
                Difficulty = Difficulty,
                Level = Level,
                Score = Score,
                Created = _editingSong?.Created,
                ImageData = img
            };

            if (_editingSong == null)
            {
                bool success = addInfo.AddInfo(songData);
                if(success == true)
                {
                    MessageBox.Show("添加成功！", "", MessageBoxButton.OK, MessageBoxImage.Information);
                    ClearForm();
                }
                else
                {
                    // 失败原因由 Model 给出（曲名重复 / 图片格式不支持 / 写盘失败），别再说"可能是重复"
                    MessageBox.Show(addInfo.LastError ?? "添加失败", "添加失败", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }
            else
            {
                bool success = addInfo.UpdateInfo(_editingSong, songData);
                if (success)
                {
                    MessageBox.Show("修改成功！", "", MessageBoxButton.OK, MessageBoxImage.Information);
                    ClearForm();
                    EditFinished?.Invoke();
                }
                else
                {
                    MessageBox.Show(addInfo.LastError ?? "修改失败", "修改失败", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }
        }
    }
}
