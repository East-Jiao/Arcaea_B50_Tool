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
        //[ObservableProperty] public partial string FileName { get; set; } = "default";
        [ObservableProperty] public partial BitmapImage? ImagePreview { get; set; }
        [ObservableProperty] public partial bool ShowImage { get; set; } = false;
        [ObservableProperty] public partial bool ShowButton { get; set; } = true;
        [ObservableProperty] public partial string? SongName { get; set; }
        [ObservableProperty] public partial string? Artist { get; set; }
        [ObservableProperty] public partial string? ChartDesigner { get; set; }
        [ObservableProperty] public partial string? Difficulty { get; set; }
        [ObservableProperty] public partial float? Level { get; set; }
        [ObservableProperty] public partial uint? Score { get; set; }

        public List<string> DifficultyList { get; } = ["Past", "Present", "Future", "Beyond", "Eternal", "Inscribed" ];

        private readonly AddInfoModel addInfo = new();

        private byte[] img = [];

        [RelayCommand]
        private void UploadImage()
        {
            //打开文件对话框选择图片
            OpenFileDialog ofd = new()
            {
                Title = "选择图片",
                Filter = "图片文件|*.jpg;*.jpeg;*.png",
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

            var songData = new SongData
            {
                SongName = SongName,
                Artist = Artist,
                ChartDesigner = ChartDesigner,
                Difficulty = Difficulty,
                Level = Level,
                Score = Score,
                ImageData = img
            };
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
    }
}
