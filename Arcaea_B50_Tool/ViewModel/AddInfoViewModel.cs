using System;
using System.Collections.Generic;
using System.Text;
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

            // 预览它自己的曲绘；没有就不显示（不拿默认图冒充）
            ImagePreview = CoverImageStore.Load(song.SongName, fallbackToDefault: false);
            ShowImage = ImagePreview != null;
            ShowButton = ImagePreview == null;

            HeaderText = "编辑曲目";
            SubmitText = "保存修改";
        }

        [RelayCommand]
        private void UploadImage()
        {
            //打开文件对话框选择图片
            OpenFileDialog ofd = new()
            {
                Title = "选择图片",
                Filter = "图片文件|*.jpg",
                Multiselect = false
            };

            bool? result = ofd.ShowDialog();
            if (result == true)
            {
                string filePath = ofd.FileName;
                img = File.ReadAllBytes(filePath);

                if (img != null && img.Length > 0)
                {
                    using var stream = new MemoryStream(img);
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.StreamSource = stream;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    ImagePreview = bitmap;
                    ShowImage = true;
                    ShowButton = false;
                }
            }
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

            if (img.Length == 0 && _editingSong == null)
            {
                string execPath = AppDomain.CurrentDomain.BaseDirectory;
                string defaultimgPath = Path.Combine(execPath, "Image", "default.png");
                img = File.ReadAllBytes(defaultimgPath);
            }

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
                    MessageBox.Show("添加失败，可能是曲名及难度有重复", "wu?", MessageBoxButton.OK, MessageBoxImage.Error);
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
                    MessageBox.Show("修改失败，曲名及难度可能与现有记录重复", "wu?", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }
        }
    }
}
