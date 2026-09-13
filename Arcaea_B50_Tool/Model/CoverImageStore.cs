using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace Arcaea_B50_Tool.Model
{
    /// <summary>
    /// 统一负责读取曲绘：优先 Image/Base/曲名.jpg，缺失时回退到 Image/default.png。
    /// </summary>
    public static class CoverImageStore
    {
        public static BitmapImage? Load(string? songName, bool fallbackToDefault = true)
        {
            if (string.IsNullOrEmpty(songName)) return null;

            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            string imagePath = Path.Combine(baseDirectory, "Image", "Base", $"{songName}.jpg");
            if (!File.Exists(imagePath))
            {
                if (!fallbackToDefault) return null;
                imagePath = Path.Combine(baseDirectory, "Image", "default.png");
            }
            if (!File.Exists(imagePath))
                return null;

            byte[] bytes = File.ReadAllBytes(imagePath);
            if (bytes.Length == 0) return null;

            using var stream = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = stream;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
    }
}
